// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using Godot;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Core;
using STS2RitsuMetrics.Data;
using STS2RitsuMetrics.Localization;

namespace STS2RitsuMetrics.Ui
{
    internal sealed partial class AnalysisCenter : PanelContainer
    {
        private const double SearchDelaySeconds = 0.18d;

        private readonly Dictionary<(string RunId, string CombatId), string> _combatSearchText = [];
        private readonly HashSet<string> _expandedRunIds = new(StringComparer.Ordinal);

        private readonly Dictionary<string, string> _parameters = new(StringComparer.Ordinal)
        {
            ["metric_id"] = MetricIds.DamageContribution,
            [DashboardPresentation.HostParameter] = DashboardPresentation.AnalysisCenterHost,
        };

        private readonly RunAggregateCache _selectedRunAggregateCache = new();

        private string? _activeRunId;
        private string[] _appliedSearchTerms = [];
        private string _appliedSearchText = string.Empty;

        private Button _close = null!;
        private Button _copyRun = null!;
        private DashboardDropdown _dashboard = null!;
        private string[] _dashboardIds = [];
        private Button _deleteRun = null!;
        private DashboardDialogController _dialogs = null!;
        private int _historyHash;
        private long _historyLoadRevision;
        private int _historyRevision;
        private VBoxContainer _historyRows = null!;
        private Label _historySummary = null!;
        private int _liveHistorySignature;
        private Button _mergeRun = null!;
        private DashboardDropdown _metric = null!;
        private Control _metricField = null!;
        private string[] _metricIds = [];
        private bool _refreshScheduled;
        private DashboardRegistry _registry = null!;
        private IDashboardRenderer? _renderer;
        private DashboardDefinition? _rendererDefinition;
        private MarginContainer _rendererHost = null!;
        private RunSnapshot[] _runs = [];
        private DashboardDropdown _scope = null!;
        private LineEdit _search = null!;
        private int _searchRevision;
        private string? _selectedCombatId;
        private RunSnapshot? _selectedRunData;
        private SelectedRunDataKey? _selectedRunDataKey;
        private string? _selectedRunId;
        private CancellationTokenSource? _selectedRunLoadCancellation;
        private SelectedRunDataKey? _selectedRunLoadKey;
        private int _selectedRunLoadRevision;
        private CancellationTokenSource? _selectedRunSummaryCancellation;
        private SelectedRunSummaryKey? _selectedRunSummaryKey;
        private int _selectedRunSummaryRevision;
        private Label _selectionMeta = null!;
        private Label _selectionTitle = null!;
        private Label _status = null!;

        internal void Initialize(DashboardRegistry registry)
        {
            _registry = registry;
        }

        public override void _Ready()
        {
            BuildUi();
            RebuildOptions();
            ApplyFullscreenGeometry();
            GetViewport().SizeChanged += OnViewportSizeChanged;
            Hide();
        }

        public override void _ExitTree()
        {
            var viewport = GetViewport();
            if (viewport != null)
                viewport.SizeChanged -= OnViewportSizeChanged;
            InvalidateSelectedRunData();
            CancelSelectedRunSummaryLoad();
            DisposeRenderer();
        }

        private void RefreshIfNeeded()
        {
            _refreshScheduled = false;
            if (!Visible || !IsInsideTree())
                return;
            MergeLiveRun();
            RefreshHistoryIfNeeded();
            RefreshRenderer();
        }

        internal void Toggle()
        {
            if (Visible)
            {
                Close();
                return;
            }

            ReloadRuns();
            if (_renderer == null)
                ReplaceRenderer();
            ApplyFullscreenGeometry();
            Show();
            MoveToFront();
            MarkDirty();
        }

        internal void Close()
        {
            Hide();
            DisposeRenderer();
            InvalidateSelectedRunData();
            CancelSelectedRunSummaryLoad();
        }

        internal void RefreshTheme()
        {
            if (!IsInsideTree())
                return;
            ApplyChromeTheme();
            _dialogs.RefreshTheme();
            _historyHash = 0;
            if (Visible)
            {
                RefreshHistoryIfNeeded();
                RefreshRenderer();
            }
            else
            {
                MarkDirty();
            }
        }

        internal void OpenCurrentRunOverview()
        {
            ReloadRuns();
            var liveRun = Main.Repository.GetLiveRunSummary();
            var currentRun = liveRun ?? (_runs.Length > 0 ? _runs[0] : null);
            if (currentRun != null)
            {
                _selectedRunId = currentRun.RunId;
                InvalidateSelectedRunData();
                _selectedCombatId = currentRun.Combats.Count == 0
                    ? null
                    : currentRun.Combats[^1].CombatId;
                _expandedRunIds.Add(currentRun.RunId);
                _scope.Select(1);
            }

            Select(_dashboard, _dashboardIds, BuiltInDashboardIds.Overview);
            ReplaceRenderer();
            UpdateMetricVisibility();
            _historyHash = 0;
            ApplyFullscreenGeometry();
            Show();
            MoveToFront();
            MarkDirty();
        }

        internal bool ContainsScreenPoint(Vector2 point)
        {
            return Visible && GetGlobalRect().HasPoint(point);
        }

        internal void MarkDirty()
        {
            if (_refreshScheduled || !Visible || !IsInsideTree())
                return;
            _refreshScheduled = true;
            Callable.From(RefreshIfNeeded).CallDeferred();
        }

        internal void MarkDirty(MetricsChange change)
        {
            if (!Visible || !change.Kind.HasFlag(MetricsChangeKind.RunStructure))
                return;
            InvalidateSelectedRunData();
            MarkDirty();
        }

        internal void HistoryLoaded()
        {
            _historyLoadRevision = ModData.HistoryLoadRevision;
            InvalidateSelectedRunData();
            CancelSelectedRunSummaryLoad();
            if (Visible)
            {
                ReloadRuns();
                return;
            }

            _runs = [];
            _activeRunId = null;
            _selectedRunId = null;
            _selectedCombatId = null;
            _expandedRunIds.Clear();
            _combatSearchText.Clear();
        }

        internal void DisposeRenderer()
        {
            if (_renderer == null)
                return;
            _renderer.Dispose();
            if (IsInstanceValid(_renderer.View))
            {
                if (ReferenceEquals(_renderer.View.GetParent(), _rendererHost))
                    _rendererHost.RemoveChild(_renderer.View);
                _renderer.View.QueueFree();
            }

            _renderer = null;
            _rendererDefinition = null;
        }

        internal void RebuildOptions()
        {
            if (!IsInstanceValid(_dashboard))
                return;
            var selectedDashboard = Selected(_dashboard, _dashboardIds) ?? BuiltInDashboardIds.Overview;
            var order = new[]
            {
                BuiltInDashboardIds.Overview,
                BuiltInDashboardIds.PlayerPerformance,
                BuiltInDashboardIds.ReceivedDamage,
                BuiltInDashboardIds.SourceAnalysis,
                BuiltInDashboardIds.DefenseResources,
                BuiltInDashboardIds.CardsAndEffects,
                BuiltInDashboardIds.ContributionAnalysis,
                BuiltInDashboardIds.TurnAnalysis,
                BuiltInDashboardIds.RunTrends,
                BuiltInDashboardIds.CombatRecords,
                BuiltInDashboardIds.DamageDealt,
                BuiltInDashboardIds.DamageContribution,
                BuiltInDashboardIds.EffectiveHpDamageDealt,
                BuiltInDashboardIds.EffectiveHpDamageContribution,
                BuiltInDashboardIds.DefenseContribution,
                BuiltInDashboardIds.Meter,
                BuiltInDashboardIds.CardLog,
                BuiltInDashboardIds.Timeline,
                BuiltInDashboardIds.DamageBreakdown,
            };
            var definitions = _registry.Definitions.OrderBy(definition =>
            {
                var index = Array.IndexOf(order, definition.Id);
                return index < 0 ? int.MaxValue : index;
            }).ThenBy(definition => definition.Id, StringComparer.Ordinal).ToArray();
            _dashboardIds = [.. definitions.Select(definition => definition.Id)];
            _dashboard.Clear();
            foreach (var definition in definitions)
                _dashboard.AddLocalizedItem(definition.TitleLocalizationKey, definition.FallbackTitle);
            Select(_dashboard, _dashboardIds, selectedDashboard);

            var selectedMetric = Selected(_metric, _metricIds) ?? MetricIds.DamageContribution;
            var metrics = Main.Api.MetricDefinitions.OrderBy(metric => DashboardPresentation.MetricOrder(metric.Id))
                .ThenBy(metric => metric.Category, StringComparer.Ordinal)
                .ThenBy(metric => ModLocalization.Get(metric.NameLocalizationKey, metric.FallbackName),
                    StringComparer.CurrentCulture)
                .ToArray();
            _metricIds = [.. metrics.Select(metric => metric.Id)];
            _metric.Clear();
            foreach (var metric in metrics)
                _metric.AddLocalizedItem(metric.NameLocalizationKey, metric.FallbackName);
            Select(_metric, _metricIds, selectedMetric);

            _historyRevision++;
            RebuildSearchIndex();
            ReplaceRenderer();
            UpdateMetricVisibility();
            MarkDirty();
        }

        private void ReloadRuns()
        {
            _historyLoadRevision = ModData.HistoryLoadRevision;
            var live = Main.Repository.GetLiveRunSummary();
            var runs = MetricsRepository.GetSavedRunSummaries()
                .Select(LocalizedSnapshotResolver.Resolve)
                .ToList();
            if (live != null)
            {
                var index = runs.FindIndex(run => run.RunId == live.RunId);
                if (index < 0)
                    runs.Add(live);
                else
                    runs[index] = live;
            }

            _runs = [.. runs.OrderByDescending(run => run.StartedAtUtc)];
            _activeRunId = live?.RunId;
            _liveHistorySignature = live == null ? 0 : HistoryStructureSignature(live);
            _historyRevision++;
            RebuildSearchIndex();
            EnsureSelection();
            InvalidateSelectedRunData();
            _historyHash = 0;
            RefreshHistoryIfNeeded();
            MarkDirty();
        }

        private void MergeLiveRun()
        {
            var live = Main.Repository.GetLiveRunSummary();
            if (live == null)
            {
                if (_activeRunId == null)
                    return;
                _activeRunId = null;
                _historyRevision++;
                RebuildSearchIndex();
                return;
            }

            _activeRunId = live.RunId;
            if (_selectedRunId == live.RunId)
                InvalidateSelectedRunData();

            var runs = _runs;
            var index = Array.FindIndex(runs, run => run.RunId == live.RunId);
            if (index < 0)
            {
                _runs = [live, .. runs];
                _liveHistorySignature = HistoryStructureSignature(live);
                _historyRevision++;
                RebuildSearchIndex();
            }
            else
            {
                runs[index] = live;
                _runs = runs;
                var signature = HistoryStructureSignature(live);
                if (signature != _liveHistorySignature)
                {
                    _liveHistorySignature = signature;
                    _historyRevision++;
                    RebuildSearchIndex();
                }
            }

            EnsureSelection();
        }

        private void EnsureSelection()
        {
            if (_runs.Length == 0)
            {
                _selectedRunId = null;
                _selectedCombatId = null;
                return;
            }

            var run = _runs.FirstOrDefault(candidate => candidate.RunId == _selectedRunId) ?? _runs[0];
            _selectedRunId = run.RunId;
            _expandedRunIds.Add(run.RunId);
            if (run.Combats.Count == 0)
            {
                _selectedCombatId = null;
                _scope.Select(1);
                return;
            }

            if (run.Combats.All(combat => combat.CombatId != _selectedCombatId))
                _selectedCombatId = run.Combats.MaxBy(combat => combat.StartedAtUtc)?.CombatId;
        }

        private void RefreshHistoryIfNeeded()
        {
            var hash = HistoryHash();
            if (hash == _historyHash)
                return;
            _historyHash = hash;
            RebuildHistoryRows();
        }

        private int HistoryHash()
        {
            var hash = new HashCode();
            hash.Add(_selectedRunId, StringComparer.Ordinal);
            hash.Add(_selectedCombatId, StringComparer.Ordinal);
            hash.Add(_scope.Selected);
            hash.Add(_appliedSearchText, StringComparer.OrdinalIgnoreCase);
            hash.Add(_historyRevision);
            foreach (var runId in _expandedRunIds.Order(StringComparer.Ordinal))
                hash.Add(runId, StringComparer.Ordinal);

            return hash.ToHashCode();
        }

        private void RebuildHistoryRows()
        {
            Clear(_historyRows);
            var search = _appliedSearchText;
            var visibleCombats = 0;
            var matchedRuns = 0;
            foreach (var run in _runs)
            {
                var orderedCombats = run.Combats.OrderByDescending(combat => combat.StartedAtUtc).ToArray();
                var matchingCombats = search.Length == 0
                    ? orderedCombats
                    : [.. orderedCombats.Where(combat => MatchesSearch(combat, search))];
                if (matchingCombats.Length == 0 && search.Length > 0)
                    continue;
                matchedRuns++;
                var expanded = search.Length > 0 || _expandedRunIds.Contains(run.RunId);
                var selectedRun = run.RunId == _selectedRunId;
                var group = HistoryRunGroup(selectedRun);
                var groupRows = new VBoxContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    SizeFlagsVertical = SizeFlags.ShrinkBegin,
                };
                groupRows.AddThemeConstantOverride("separation", 2);
                group.AddChild(groupRows);
                var header = new HBoxContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    SizeFlagsVertical = SizeFlags.ShrinkBegin,
                };
                header.AddThemeConstantOverride("separation", 4);
                var runButton = HistoryRunButton(run, expanded, selectedRun && _scope.Selected == 1,
                    run.RunId == _activeRunId);
                runButton.Pressed += () => SelectRun(run.RunId, true);
                header.AddChild(runButton);
                var delete = HistoryDeleteButton(run.RunId == _activeRunId);
                delete.Pressed += () => RequestDeleteRun(run);
                header.AddChild(delete);
                groupRows.AddChild(header);
                _historyRows.AddChild(group);
                if (!expanded)
                    continue;

                var chronological = run.Combats.OrderBy(combat => combat.StartedAtUtc)
                    .Select((combat, index) => (combat.CombatId, Number: index + 1))
                    .ToDictionary(item => item.CombatId, item => item.Number, StringComparer.Ordinal);
                foreach (var combat in matchingCombats)
                {
                    var combatButton = HistoryCombatButton(combat, chronological[combat.CombatId],
                        selectedRun && combat.CombatId == _selectedCombatId && _scope.Selected == 0);
                    combatButton.Pressed += () => SelectCombat(run.RunId, combat.CombatId);
                    groupRows.AddChild(combatButton);
                    visibleCombats++;
                }
            }

            if (_historyRows.GetChildCount() == 0)
            {
                var empty = new Label
                {
                    Text = ModLocalization.Get("analysis.noHistory", "No matching combat history"),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                };
                empty.AddThemeColorOverride("font_color", new(RitsuMetricsThemeRuntime.CurrentPalette.MutedText));
                _historyRows.AddChild(empty);
            }
            _historySummary.Text = search.Length == 0
                ? ModLocalization.Format("analysis.historySummary", "{0} runs · {1} combats", _runs.Length,
                    _runs.Sum(run => run.Combats.Count))
                : ModLocalization.Format("analysis.searchSummary", "{0} runs · {1} matching combats",
                    matchedRuns, visibleCombats);
        }

        private bool MatchesSearch(CombatSnapshot combat, string search)
        {
            if (!_combatSearchText.TryGetValue((combat.RunId, combat.CombatId), out var text))
                return false;
            return _appliedSearchTerms.Length == 0
                ? text.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                : _appliedSearchTerms.All(term =>
                    text.Contains(term, StringComparison.CurrentCultureIgnoreCase));
        }

        private async void ScheduleSearch()
        {
            var revision = ++_searchRevision;
            await ToSignal(GetTree().CreateTimer(SearchDelaySeconds), SceneTreeTimer.SignalName.Timeout);
            if (!IsInsideTree() || revision != _searchRevision)
                return;
            var search = _search.Text.Trim();
            if (string.Equals(search, _appliedSearchText, StringComparison.Ordinal))
                return;
            _appliedSearchText = search;
            _appliedSearchTerms = search.Split((char[]?)null,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            _historyHash = 0;
            RefreshHistoryIfNeeded();
        }

        private void RebuildSearchIndex()
        {
            _combatSearchText.Clear();
            foreach (var run in _runs)
            {
                var players = RunPlayers(run);
                var runText = string.Join(' ', run.RunId,
                    run.StartedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                    run.StartedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture),
                    RunStatus(run, run.RunId == _activeRunId), RunMode(run), RunModeResolver.SearchTokens(run),
                    players);
                foreach (var combat in run.Combats)
                {
                    var combatPlayers = string.Join(' ', combat.Players.Select(player =>
                        $"{player.DisplayName} {player.CharacterId}"));
                    _combatSearchText[(run.RunId, combat.CombatId)] = string.Join(' ', runText, combat.CombatId,
                        combat.EncounterId, combat.EncounterName, combat.ActIndex + 1, combat.Floor,
                        combat.RoundCount, combat.StartedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                        combatPlayers);
                }
            }
        }

        private static int HistoryStructureSignature(RunSnapshot run)
        {
            var hash = new HashCode();
            hash.Add(run.RunId, StringComparer.Ordinal);
            hash.Add(run.EndedAtUtc);
            hash.Add(run.IsVictory);
            hash.Add(run.IsAbandoned);
            hash.Add(run.IsMultiplayer);
            hash.Add(run.IsDaily);
            hash.Add(run.Identity?.GameMode);
            hash.Add(run.Identity?.GameModeName, StringComparer.Ordinal);
            hash.Add(run.Identity?.IsCustomGame);
            hash.Add(run.Identity?.GameVersion, StringComparer.Ordinal);
            hash.Add(run.Identity?.GameBranch, StringComparer.Ordinal);
            hash.Add(run.Identity?.ModVersion, StringComparer.Ordinal);
            hash.Add(run.Combats.Count);
            foreach (var combat in run.Combats)
            {
                hash.Add(combat.CombatId, StringComparer.Ordinal);
                hash.Add(combat.Completed);
                hash.Add(combat.EncounterId, StringComparer.Ordinal);
                hash.Add(combat.EncounterName, StringComparer.CurrentCulture);
                hash.Add(combat.ActIndex);
                hash.Add(combat.Floor);
                hash.Add(combat.RoundCount);
                foreach (var player in combat.Players)
                {
                    hash.Add(player.PlayerKey, StringComparer.Ordinal);
                    hash.Add(player.DisplayName, StringComparer.CurrentCulture);
                    hash.Add(player.CharacterId, StringComparer.Ordinal);
                    hash.Add(player.IdentityColor, StringComparer.Ordinal);
                }
            }

            return hash.ToHashCode();
        }

        private static string RunPlayers(RunSnapshot run)
        {
            var players = RunPlayerSnapshots(run)
                .Select(player => string.IsNullOrWhiteSpace(player.DisplayName)
                    ? player.CharacterId
                    : player.DisplayName)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.CurrentCulture)
                .ToArray();
            return players.Length == 0
                ? ModLocalization.Get("analysis.unknownPlayers", "Unknown party")
                : string.Join(" / ", players);
        }

        private static PlayerMetricSnapshot[] RunPlayerSnapshots(RunSnapshot run)
        {
            return
            [
                .. run.Combats.SelectMany(combat => combat.Players)
                    .GroupBy(player => player.PlayerKey, StringComparer.Ordinal)
                    .Select(group => group.LastOrDefault(player =>
                                         !string.IsNullOrWhiteSpace(player.IdentityColor)) ??
                                     group.Last())
                    .OrderBy(player => player.PlayerNetId.HasValue ? 0 : 1)
                    .ThenBy(player => player.PlayerNetId)
                    .ThenBy(player => player.PlayerKey, StringComparer.Ordinal),
            ];
        }

        private static IReadOnlyDictionary<string, string> RunPlayerColors(
            IReadOnlyList<PlayerMetricSnapshot> players,
            bool selected)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var rowBg = selected ? palette.PrimaryNormal : palette.SubtleNormal;
            var style = new DashboardStyleDefinition
            {
                Id = "ritsumetrics.analysis-history",
                Name = "Analysis history",
                SurfaceColor = rowBg,
            };
            var resolved = PlayerColorPalette.Resolve(
                players.Select(player => new PlayerColorIdentity(
                    player.PlayerKey,
                    player.PlayerNetId,
                    player.CharacterId,
                    player.IdentityColor)),
                style,
                CharacterPortraitCache.GetNameColor);
            var adjusted = new Dictionary<string, string>(resolved.Count, StringComparer.Ordinal);
            foreach (var (key, color) in resolved)
                adjusted[key] = RitsuMetricsUiPalette.EnsureReadableText(color, rowBg, 4.5d);
            return adjusted;
        }

        private static string RunStatus(RunSnapshot run, bool active)
        {
            if (active)
                return ModLocalization.Get("analysis.runStatus.active", "Active");
            if (run.IsVictory == true)
                return ModLocalization.Get("analysis.runStatus.victory", "Victory");
            if (run.IsAbandoned == true)
                return ModLocalization.Get("analysis.runStatus.abandoned", "Abandoned");
            return run.IsVictory == false
                ? ModLocalization.Get("analysis.runStatus.defeat", "Defeat")
                : ModLocalization.Get("analysis.runStatus.incomplete", "Incomplete");
        }

        private static string RunMode(RunSnapshot run)
        {
            return RunModeResolver.FormatDisplay(run, ModLocalization.Get);
        }

        private static string? RunVersion(RunSnapshot run)
        {
            return RunModeResolver.FormatGameVersion(run);
        }

        private void SelectRun(string runId, bool toggleExpansion = false)
        {
            CancelSelectedRunSummaryLoad(runId);
            var alreadySelected = runId == _selectedRunId && _scope.Selected == 1;
            _selectedRunId = runId;
            if (toggleExpansion && alreadySelected && _expandedRunIds.Remove(runId))
            {
                _historyHash = 0;
                MarkDirty();
                return;
            }

            _expandedRunIds.Clear();
            _expandedRunIds.Add(runId);
            var run = _runs.FirstOrDefault(candidate => candidate.RunId == runId);
            _selectedCombatId = run?.Combats.MaxBy(combat => combat.StartedAtUtc)?.CombatId;
            _scope.Select(1);
            InvalidateSelectedRunData();
            _historyHash = 0;
            MarkDirty();
        }

        private void SelectCombat(string runId, string combatId)
        {
            CancelSelectedRunSummaryLoad(runId);
            _selectedRunId = runId;
            _selectedCombatId = combatId;
            _expandedRunIds.Clear();
            _expandedRunIds.Add(runId);
            _scope.Select(0);
            InvalidateSelectedRunData();
            _historyHash = 0;
            MarkDirty();
        }

        private void RequestDeleteRun(RunSnapshot run)
        {
            if (Main.Repository.GetLiveRun(false)?.RunId == run.RunId)
                return;
            var runId = run.RunId;
            _dialogs.ShowConfirmation(
                ModLocalization.Get("analysis.deleteRun.title", "Delete this run?"),
                ModLocalization.Format("analysis.deleteRun.message",
                    "Permanently delete the run started {0:g} and all {1} combats? This cannot be undone.",
                    run.StartedAtUtc.ToLocalTime(), run.Combats.Count),
                ModLocalization.Get("analysis.deleteRun.confirm", "Delete"),
                ModLocalization.Get("dialog.cancel", "Cancel"),
                () => DeleteRun(runId));
        }

        private void RequestDeleteSelectedRun()
        {
            var run = SelectedRun();
            if (run != null)
                RequestDeleteRun(run);
        }

        private void CopySelectedRun()
        {
            var run = SelectedRawRun();
            if (run == null)
                return;
            try
            {
                DisplayServer.ClipboardSet(RunTransferService.Serialize(run));
                _status.Text = ModLocalization.Format("analysis.copyRun.success",
                    "Copied the complete run with {0} combats.", run.Combats.Count);
            }
            catch (Exception exception)
            {
                _dialogs.ShowMessage(
                    ModLocalization.Get("analysis.copyRun.failedTitle", "Could not copy run"),
                    ModLocalization.Format("analysis.copyRun.failed", "Failed to copy the run: {0}",
                        exception.Message),
                    ModLocalization.Get("dialog.close", "Close"));
            }
        }

        private void RequestMergeCopiedRun()
        {
            var target = SelectedRawRun();
            if (target == null || target.RunId == _activeRunId)
                return;
            if (!RunTransferService.TryDeserialize(DisplayServer.ClipboardGet(), out var source, out var error))
            {
                _dialogs.ShowMessage(
                    ModLocalization.Get("analysis.mergeRun.invalidTitle", "Cannot read copied run"),
                    ModLocalization.Format("analysis.mergeRun.invalid", "The clipboard run is invalid: {0}", error),
                    ModLocalization.Get("dialog.close", "Close"));
                return;
            }

            var analysis = RunMergeService.Analyze(target, source);
            if (!analysis.Success)
            {
                ShowMergeFailure(analysis.Failure);
                return;
            }

            var sourceRun = source!;
            var targetRunId = target.RunId;
            _dialogs.ShowConfirmation(
                ModLocalization.Get("analysis.mergeRun.title", "Merge copied run?"),
                ModLocalization.Format("analysis.mergeRun.message",
                    "Identity verified. Add {0} combat(s) from the copied run to the selected run. " +
                    "{1} overlapping combat(s) will be deduplicated. The copied profile is not changed.",
                    analysis.AddedCombats, analysis.OverlappingCombats),
                ModLocalization.Get("analysis.mergeRun.confirm", "Merge"),
                ModLocalization.Get("dialog.cancel", "Cancel"),
                () => MergeCopiedRun(targetRunId, sourceRun));
        }

        private void MergeCopiedRun(string targetRunId, RunSnapshot source)
        {
            var result = MetricsRepository.MergeSavedRun(targetRunId, source);
            if (!result.Success)
            {
                ShowMergeFailure(result.Failure);
                return;
            }

            _selectedRunId = targetRunId;
            InvalidateSelectedRunData();
            ReloadRuns();
            Main.Collectors.NotifyChanged();
            _status.Text = ModLocalization.Format("analysis.mergeRun.success",
                "Merged {0} combat(s). The run now contains {1} combats.",
                result.AddedCombats, result.MergedRun!.Combats.Count);
        }

        private void ShowMergeFailure(RunMergeFailure failure)
        {
            var message = failure switch
            {
                RunMergeFailure.EmptyRun => ModLocalization.Get("analysis.mergeRun.empty",
                    "Both runs must contain at least one combat."),
                RunMergeFailure.ModeMismatch => ModLocalization.Get("analysis.mergeRun.modeMismatch",
                    "The run modes do not match."),
                RunMergeFailure.SeedMismatch => ModLocalization.Get("analysis.mergeRun.seedMismatch",
                    "The run seeds do not match."),
                RunMergeFailure.IdentityMismatch => ModLocalization.Get("analysis.mergeRun.identityMismatch",
                    "The start time, ascension, players, modifiers, or other run identity data do not match."),
                RunMergeFailure.UnverifiableLegacyIdentity => ModLocalization.Get(
                    "analysis.mergeRun.unverifiableLegacy",
                    "These legacy records do not contain seed metadata and their complete run IDs differ, " +
                    "so they cannot be safely merged."),
                RunMergeFailure.PlayerMismatch => ModLocalization.Get("analysis.mergeRun.playerMismatch",
                    "The recorded player rosters do not match."),
                RunMergeFailure.CombatConflict => ModLocalization.Get("analysis.mergeRun.combatConflict",
                    "The runs contain conflicting battles on the same floor."),
                RunMergeFailure.NothingToMerge => ModLocalization.Get("analysis.mergeRun.nothing",
                    "The copied run contains no additional battles."),
                _ => ModLocalization.Get("analysis.mergeRun.missing",
                    "The selected or copied run is no longer available."),
            };
            _dialogs.ShowMessage(
                ModLocalization.Get("analysis.mergeRun.failedTitle", "Runs cannot be merged"),
                message,
                ModLocalization.Get("dialog.close", "Close"));
        }

        private void DeleteRun(string runId)
        {
            if (!MetricsRepository.DeleteRun(runId))
            {
                _dialogs.ShowMessage(
                    ModLocalization.Get("analysis.deleteRun.failedTitle", "Could not delete run"),
                    ModLocalization.Get("analysis.deleteRun.failed", "Failed to delete the run."),
                    ModLocalization.Get("dialog.close", "Close"));
                return;
            }

            _expandedRunIds.Remove(runId);
            _selectedRunId = null;
            _selectedCombatId = null;
            InvalidateSelectedRunData();
            ReloadRuns();
            Main.Collectors.NotifyChanged();
        }

        private RunSnapshot? SelectedRawRun()
        {
            if (_selectedRunId == null)
                return null;
            return _selectedRunId == _activeRunId
                ? Main.Repository.GetLiveRun(true)
                : MetricsRepository.GetSavedRun(_selectedRunId);
        }

        private RunSnapshot? SelectedRun()
        {
            if (_selectedRunId == null)
                return null;
            var requirements = CurrentDataRequirements();
            var metricIds = MetricSelection(requirements);
            var metricSelectionKey = metricIds == null
                ? "*"
                : string.Join('\u001f', metricIds.Order(StringComparer.Ordinal));
            var key = new SelectedRunDataKey(
                _selectedRunId,
                _selectedCombatId,
                _scope.Selected,
                requirements.Components,
                metricSelectionKey,
                ModData.HistoryGeneration,
                _historyLoadRevision,
                ModLocalization.CurrentLanguage);
            if (_selectedRunDataKey == key)
                return _selectedRunData;

            var includeEvents = requirements.Components.HasFlag(DashboardDataComponents.Events);
            var includeTimeline = requirements.Components.HasFlag(DashboardDataComponents.Timeline);
            var scope = _scope.Selected == 1
                ? DashboardDataScope.CurrentRun
                : DashboardDataScope.CurrentCombat;
            var selectedCombatId = scope == DashboardDataScope.CurrentRun ||
                                   requirements.Components.HasFlag(DashboardDataComponents.RunCombats)
                ? null
                : _selectedCombatId;
            var includeCompletedCombats = scope == DashboardDataScope.CurrentRun ||
                                          requirements.Components.HasFlag(DashboardDataComponents.RunCombats);
            if (_selectedRunId != _activeRunId)
            {
                BeginSelectedRunLoad(
                    key,
                    requirements,
                    metricIds,
                    scope,
                    includeEvents,
                    includeTimeline,
                    selectedCombatId);
                return null;
            }

            var run = Main.Repository.GetLiveRunForDashboard(
                includeEvents,
                includeTimeline,
                includeCompletedCombats,
                true,
                metricIds,
                selectedCombatId);
            if (run != null)
            {
                run = AnalysisSnapshotSelector.Select(
                    run,
                    scope,
                    requirements.Components,
                    _selectedCombatId);
                run = DashboardSnapshotProjector.Project(run, metricIds)!;
                _selectedRunData = run;
            }
            else
            {
                _selectedRunData = _runs.FirstOrDefault(candidate => candidate.RunId == _selectedRunId);
            }

            _selectedRunDataKey = key;
            return _selectedRunData;
        }

        private async void BeginSelectedRunLoad(
            SelectedRunDataKey key,
            DashboardDataRequirements requirements,
            HashSet<string>? metricIds,
            DashboardDataScope scope,
            bool includeEvents,
            bool includeTimeline,
            string? selectedCombatId)
        {
            if (_selectedRunLoadKey == key)
                return;

            var revision = ++_selectedRunLoadRevision;
            var previousCancellation = _selectedRunLoadCancellation;
            // ReSharper disable once MethodHasAsyncOverload
            previousCancellation?.Cancel();
            previousCancellation?.Dispose();
            var cancellation = new CancellationTokenSource();
            _selectedRunLoadCancellation = cancellation;
            _selectedRunLoadKey = key;
            _selectedRunData = null;
            _selectedRunDataKey = null;
            _status.Text = ModLocalization.Get("analysis.loadingHistory", "Loading selected combat history…");
            try
            {
                var run = await MetricsRepository.GetSavedRunAsync(
                    key.RunId,
                    includeEvents,
                    includeTimeline,
                    selectedCombatId,
                    cancellation.Token);
                if (!IsInsideTree() || !Visible || revision != _selectedRunLoadRevision ||
                    _selectedRunLoadKey != key || key.HistoryGeneration != ModData.HistoryGeneration ||
                    key.HistoryLoadRevision != _historyLoadRevision)
                    return;

                var prepared = run == null
                    ? null
                    : await Task.Run(() =>
                    {
                        var selected = AnalysisSnapshotSelector.Select(
                            run,
                            scope,
                            requirements.Components,
                            key.CombatId);
                        var projected = DashboardSnapshotProjector.Project(selected, metricIds);
                        return projected == null ? null : LocalizedSnapshotResolver.Resolve(projected);
                    }, cancellation.Token);
                if (!IsInsideTree() || !Visible || revision != _selectedRunLoadRevision ||
                    _selectedRunLoadKey != key || key.HistoryGeneration != ModData.HistoryGeneration ||
                    key.HistoryLoadRevision != _historyLoadRevision ||
                    !string.Equals(key.Language, ModLocalization.CurrentLanguage, StringComparison.Ordinal))
                    return;

                _selectedRunLoadKey = null;
                _selectedRunLoadCancellation?.Dispose();
                _selectedRunLoadCancellation = null;
                _selectedRunData = prepared;
                _selectedRunDataKey = key;
                if (_selectedRunData != null)
                {
                    MergeLoadedSummary(_selectedRunData);
                    BeginSelectedRunSummaryLoad(key.RunId, key.HistoryGeneration);
                }

                _selectedRunAggregateCache.Reset();
                _status.Text = prepared == null
                    ? ModLocalization.Get("analysis.loadHistoryFailed", "Could not load the selected combat history.")
                    : string.Empty;
                MarkDirty();
            }
            catch (OperationCanceledException)
            {
                // A newer selection superseded this read.
            }
            catch (Exception exception)
            {
                if (!IsInsideTree() || revision != _selectedRunLoadRevision || _selectedRunLoadKey != key)
                    return;
                _selectedRunLoadKey = null;
                _selectedRunLoadCancellation?.Dispose();
                _selectedRunLoadCancellation = null;
                _selectedRunDataKey = key;
                _status.Text = ModLocalization.Get("analysis.loadHistoryFailed",
                    "Could not load the selected combat history.");
                Main.Logger.Error($"Analysis center could not load selected history: {exception}");
                MarkDirty();
            }
        }

        private void InvalidateSelectedRunData()
        {
            _selectedRunData = null;
            _selectedRunDataKey = null;
            _selectedRunLoadCancellation?.Cancel();
            _selectedRunLoadCancellation?.Dispose();
            _selectedRunLoadCancellation = null;
            _selectedRunLoadKey = null;
            _selectedRunLoadRevision++;
            _selectedRunAggregateCache.Reset();
        }

        private void MergeLoadedSummary(RunSnapshot loaded)
        {
            var runIndex = Array.FindIndex(_runs, run => run.RunId == loaded.RunId);
            if (runIndex < 0 || loaded.Combats.Count == 0)
                return;

            var summaries = loaded.Combats
                .Select(AnalysisSnapshotSelector.SummarizeCombat)
                .ToDictionary(combat => combat.CombatId, StringComparer.Ordinal);
            var existing = _runs[runIndex];
            var changed = false;
            var combats = existing.Combats.Select(combat =>
            {
                if (!summaries.TryGetValue(combat.CombatId, out var summary))
                    return combat;
                changed |= combat.Players.Count == 0 && summary.Players.Count > 0;
                return summary;
            }).ToArray();
            if (!changed)
                return;

            _runs[runIndex] = existing with { Combats = combats };
            _historyRevision++;
            RebuildSearchIndex();
            _historyHash = 0;
        }

        private async void BeginSelectedRunSummaryLoad(string runId, long historyGeneration)
        {
            var run = _runs.FirstOrDefault(candidate => candidate.RunId == runId);
            if (run == null || run.Combats.All(combat => combat.Players.Count > 0))
                return;

            var key = new SelectedRunSummaryKey(runId, historyGeneration);
            if (_selectedRunSummaryKey == key)
                return;

            var revision = ++_selectedRunSummaryRevision;
            // ReSharper disable once MethodHasAsyncOverload
            _selectedRunSummaryCancellation?.Cancel();
            _selectedRunSummaryCancellation?.Dispose();
            var cancellation = new CancellationTokenSource();
            _selectedRunSummaryCancellation = cancellation;
            _selectedRunSummaryKey = key;
            try
            {
                var summaries = await MetricsRepository.GetSavedRunSummaryAsync(runId, cancellation.Token);
                if (!IsInsideTree() || !Visible || revision != _selectedRunSummaryRevision ||
                    _selectedRunSummaryKey != key || historyGeneration != ModData.HistoryGeneration)
                    return;

                _selectedRunSummaryKey = null;
                _selectedRunSummaryCancellation?.Dispose();
                _selectedRunSummaryCancellation = null;
                if (summaries == null)
                    return;

                MergeLoadedSummary(LocalizedSnapshotResolver.Resolve(summaries));
                RefreshHistoryIfNeeded();
            }
            catch (OperationCanceledException)
            {
                // A different run or history profile superseded this sidebar read.
            }
            catch (Exception exception)
            {
                if (revision != _selectedRunSummaryRevision || _selectedRunSummaryKey != key)
                    return;
                _selectedRunSummaryKey = null;
                _selectedRunSummaryCancellation?.Dispose();
                _selectedRunSummaryCancellation = null;
                Main.Logger.Error($"Analysis center could not load run sidebar summaries: {exception}");
            }
        }

        private void CancelSelectedRunSummaryLoad(string? retainedRunId = null)
        {
            if (retainedRunId != null && _selectedRunSummaryKey is { RunId: var runId } &&
                string.Equals(runId, retainedRunId, StringComparison.Ordinal))
                return;
            _selectedRunSummaryCancellation?.Cancel();
            _selectedRunSummaryCancellation?.Dispose();
            _selectedRunSummaryCancellation = null;
            _selectedRunSummaryKey = null;
            _selectedRunSummaryRevision++;
        }

        private CombatSnapshot? SelectedSnapshot()
        {
            var run = SelectedRun();
            if (run == null)
                return null;
            if (_scope.Selected != 1)
                return run.Combats.FirstOrDefault(combat => combat.CombatId == _selectedCombatId);

            var requirements = CurrentDataRequirements();
            var metricIds = MetricSelection(requirements);
            var metricSelectionKey = metricIds == null
                ? "*"
                : string.Join('\u001f', metricIds.Order(StringComparer.Ordinal));
            return _selectedRunAggregateCache.Combine(
                run,
                requirements.Components,
                metricIds,
                metricSelectionKey,
                true) is { } combined
                ? combined with
                {
                    EncounterName = ModLocalization.Get("analysis.runTotal", "Run total"),
                }
                : null;
        }

        private DashboardDataRequirements CurrentDataRequirements()
        {
            _parameters["metric_id"] = Selected(_metric, _metricIds) ?? MetricIds.DamageContribution;
            var scope = _scope.Selected == 1
                ? DashboardDataScope.CurrentRun
                : DashboardDataScope.CurrentCombat;
            return _renderer is IDashboardDataConsumer consumer
                ? consumer.GetDataRequirements(scope, _parameters)
                : DashboardDataRequirements.All;
        }

        private static HashSet<string>? MetricSelection(DashboardDataRequirements requirements)
        {
            if (!requirements.Components.HasFlag(DashboardDataComponents.Metrics))
                return new(StringComparer.Ordinal);
            return requirements.MetricIds is { Count: > 0 } metricIds
                ? new HashSet<string>(metricIds, StringComparer.Ordinal)
                : null;
        }

        private void ReplaceRenderer()
        {
            DisposeRenderer();
            var dashboardId = Selected(_dashboard, _dashboardIds);
            if (dashboardId == null || !_registry.TryGetProvider(dashboardId, out var provider))
                return;
            try
            {
                _rendererDefinition = provider.Definition;
                _renderer = provider.CreateRenderer();
                _rendererHost.AddChild(_renderer.View);
            }
            catch (Exception exception)
            {
                _renderer = null;
                _rendererDefinition = null;
                _status.Text = ModLocalization.Format("analysis.rendererFailed", "Renderer failed: {0}",
                    exception.Message);
                Main.Logger.Error($"Analysis center could not create renderer '{dashboardId}': {exception}");
            }
        }

        private void RefreshRenderer()
        {
            if (_renderer == null || _rendererDefinition == null)
                return;
            var run = SelectedRun();
            var snapshot = SelectedSnapshot();
            var style = RitsuMetricsThemeRuntime.CurrentDashboardStyle;
            _parameters["metric_id"] = Selected(_metric, _metricIds) ?? MetricIds.DamageContribution;
            try
            {
                _renderer.Refresh(new(
                    snapshot,
                    run,
                    _scope.Selected == 1 ? DashboardDataScope.CurrentRun : DashboardDataScope.CurrentCombat,
                    style,
                    _parameters,
                    ModData.Settings.ShowPercentages,
                    SetParameter));
                UpdateSelectionText(run, snapshot);
                if (_renderer is not IDashboardRendererPresentation presentation)
                    return;
                if (!string.IsNullOrWhiteSpace(presentation.Title))
                    _selectionTitle.Text = presentation.Title;
                if (!string.IsNullOrWhiteSpace(presentation.Subtitle))
                    _selectionMeta.Text += $"  ·  {presentation.Subtitle}";
            }
            catch (Exception exception)
            {
                _status.Text = ModLocalization.Format("analysis.rendererFailed", "Renderer failed: {0}",
                    exception.Message);
                Main.Logger.Error($"Analysis center renderer '{_rendererDefinition.Id}' failed: {exception}");
            }
        }

        private void UpdateSelectionText(RunSnapshot? run, CombatSnapshot? snapshot)
        {
            if (run == null)
            {
                _copyRun.Visible = false;
                _deleteRun.Visible = false;
                _mergeRun.Visible = false;
                _selectionTitle.Text = ModLocalization.Get("analysis.noData", "No analytics data yet");
                _selectionMeta.Text = ModLocalization.Get("analysis.noDataHint",
                    "Complete a combat or select a saved run when history becomes available.");
                return;
            }

            _copyRun.Visible = true;
            _deleteRun.Visible = true;
            _mergeRun.Visible = true;
            var isActive = _activeRunId == run.RunId;
            _deleteRun.Disabled = isActive;
            _mergeRun.Disabled = isActive;
            _deleteRun.TooltipText = _deleteRun.Disabled
                ? ModLocalization.Get("analysis.deleteRun.active", "The current run cannot be deleted while active.")
                : ModLocalization.Get("analysis.deleteRun", "Delete run");
            _mergeRun.TooltipText = _mergeRun.Disabled
                ? ModLocalization.Get("analysis.mergeRun.active",
                    "The current run cannot be replaced while it is active.")
                : ModLocalization.Get("analysis.mergeRun", "Merge copied run");
            if (snapshot == null)
            {
                _selectionTitle.Text = ModLocalization.Get("analysis.noData", "No analytics data yet");
                var runMeta = ModLocalization.Format("analysis.run",
                    "Run · {0:yyyy-MM-dd HH:mm} · {1} combats", run.StartedAtUtc.ToLocalTime(), run.Combats.Count);
                var runMode = RunMode(run);
                if (!string.IsNullOrWhiteSpace(runMode))
                    runMeta += $" · {runMode}";
                var runVersion = RunVersion(run);
                if (!string.IsNullOrWhiteSpace(runVersion))
                    runMeta += $" · {runVersion}";
                _selectionMeta.Text = runMeta;
                return;
            }

            _selectionTitle.Text = snapshot.EncounterName;
            var meta = _scope.Selected == 1
                ? ModLocalization.Format("analysis.runMeta", "{0} combats · {1} rounds · started {2:g}",
                    run.Combats.Count, snapshot.RoundCount, run.StartedAtUtc.ToLocalTime())
                : ModLocalization.Format("analysis.combatMeta", "Act {0} · Floor {1} · {2} rounds · {3:g}",
                    snapshot.ActIndex + 1, snapshot.Floor, snapshot.RoundCount, snapshot.StartedAtUtc.ToLocalTime());
            var mode = RunMode(run);
            if (!string.IsNullOrWhiteSpace(mode))
                meta += $" · {mode}";
            var version = RunVersion(run);
            if (!string.IsNullOrWhiteSpace(version))
                meta += $" · {version}";
            _selectionMeta.Text = meta;
        }

        private void SetParameter(string key, string? value)
        {
            if (value == null)
                _parameters.Remove(key);
            else
                _parameters[key] = value;
            MarkDirty();
        }

        private void ExportSelection(MetricsExportFormat format)
        {
            var result = Main.Api.Export(new()
            {
                Format = format,
                Query = new()
                {
                    RunId = _selectedRunId,
                    CombatId = _scope.Selected == 0 ? _selectedCombatId : null,
                    IncludeEvents = true,
                    IncludeTimeline = true,
                    Limit = 5000,
                },
            });
            _status.Text = result.Success
                ? ModLocalization.Format("analysis.exported", "Exported {0} combat(s) to {1}", result.CombatCount,
                    result.Path)
                : ModLocalization.Format("overlay.exportFailed", "Export failed: {0}", result.Error ?? string.Empty);
        }

        private void UpdateMetricVisibility()
        {
            _metricField.Visible = Selected(_dashboard, _dashboardIds) == BuiltInDashboardIds.Meter;
        }

        private static string Format(decimal value)
        {
            return value == decimal.Truncate(value)
                ? value.ToString("N0", CultureInfo.CurrentCulture)
                : value.ToString("N1", CultureInfo.CurrentCulture);
        }

        private static string? Selected(DashboardDropdown option, string[] ids)
        {
            return option.Selected >= 0 && option.Selected < ids.Length ? ids[option.Selected] : null;
        }

        private static void Select(DashboardDropdown option, string[] ids, string id)
        {
            var index = Array.IndexOf(ids, id);
            option.Select(index < 0 ? 0 : index);
        }

        private static void Clear(Node node)
        {
            foreach (var child in node.GetChildren())
            {
                node.RemoveChild(child);
                child.QueueFree();
            }
        }

        private readonly record struct SelectedRunDataKey(
            string RunId,
            string? CombatId,
            int Scope,
            DashboardDataComponents Components,
            string MetricSelectionKey,
            long HistoryGeneration,
            long HistoryLoadRevision,
            string Language);

        private readonly record struct SelectedRunSummaryKey(string RunId, long HistoryGeneration);
    }
}
