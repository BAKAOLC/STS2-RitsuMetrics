// SPDX-License-Identifier: MPL-2.0

using Godot;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Core;
using STS2RitsuMetrics.Data;
using STS2RitsuMetrics.Localization;

namespace STS2RitsuMetrics.Ui
{
    internal sealed partial class AnalysisCenter
    {
        private readonly List<Label> _selectorLabels = [];
        private Button _attribution = null!;
        private Button _exportCsv = null!;
        private Button _exportJson = null!;
        private HBoxContainer _header = null!;
        private ColorRect _headerAccent = null!;
        private Label _headerSubtitle = null!;
        private PanelContainer _headerSurface = null!;
        private Label _headerTitle = null!;
        private PanelContainer _historyPanel = null!;
        private DashboardScrollContainer _historyScroll = null!;
        private Label _historyTitle = null!;
        private Button _refresh = null!;
        private HSplitContainer _split = null!;

        private void BuildUi()
        {
            MouseFilter = MouseFilterEnum.Stop;
            AddThemeStyleboxOverride("panel", ShellStyle());
            var root = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                ClipContents = true,
            };
            root.AddThemeConstantOverride("separation", 0);
            AddChild(root);

            BuildHeader(root);
            var content = new MarginContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                ClipContents = true,
            };
            content.AddThemeConstantOverride("margin_left", 12);
            content.AddThemeConstantOverride("margin_top", 8);
            content.AddThemeConstantOverride("margin_right", 12);
            content.AddThemeConstantOverride("margin_bottom", 9);
            root.AddChild(content);
            var body = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            };
            body.AddThemeConstantOverride("separation", 7);
            content.AddChild(body);
            BuildSelectors(body);
            BuildMainArea(body);

            _dialogs = new();
            AddChild(_dialogs);
            ApplyChromeTheme();
        }

        private void BuildHeader(VBoxContainer root)
        {
            _headerSurface = new();
            root.AddChild(_headerSurface);
            _header = new()
            {
                CustomMinimumSize = new(0, 60),
                MouseFilter = MouseFilterEnum.Pass,
            };
            _header.AddThemeConstantOverride("separation", 7);
            _headerSurface.AddChild(_header);
            _headerAccent = new()
            {
                CustomMinimumSize = new(4, 0),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _header.AddChild(_headerAccent);
            var titles = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
                ClipContents = true,
            };
            titles.AddThemeConstantOverride("separation", -3);
            _headerTitle = new()
            {
                Text = ModLocalization.Get("analysis.title", "Analytics center"),
                MouseFilter = MouseFilterEnum.Ignore,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            _headerTitle.AddThemeFontSizeOverride("font_size", DashboardControlTheme.SectionTitleFontSize);
            titles.AddChild(_headerTitle);
            _headerSubtitle = new()
            {
                Text = ModLocalization.Get("analysis.subtitle", "Runs, combats, attribution and causal timelines"),
                MouseFilter = MouseFilterEnum.Ignore,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            _headerSubtitle.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            titles.AddChild(_headerSubtitle);
            _header.AddChild(titles);

            _attribution = HeaderButton(string.Empty, string.Empty, DashboardButtonKind.Subtle, 72f);
            _attribution.ToggleMode = true;
            _attribution.SetPressedNoSignal(ModData.Settings.AttributeTriggeredEffects);
            _parameters.TryAdd(AttributionDisplay.ModeParameter, _attribution.ButtonPressed ? "true" : "false");
            UpdateAttributionButtonVisual(_attribution.ButtonPressed);
            _attribution.Toggled += linked =>
            {
                UpdateAttributionButtonVisual(linked);
                SetParameter(AttributionDisplay.ModeParameter, linked ? "true" : "false");
            };
            _header.AddChild(_attribution);

            _refresh = HeaderIconButton(DashboardIcon.Refresh,
                ModLocalization.Get("analysis.refresh", "Refresh history"),
                DashboardButtonKind.Subtle);
            _refresh.Pressed += ReloadRuns;
            _header.AddChild(_refresh);

            _exportJson = HeaderButton("JSON",
                ModLocalization.Get("analysis.exportJson", "Export selection as JSON"), DashboardButtonKind.Standard,
                56f);
            _exportJson.Pressed += () => ExportSelection(MetricsExportFormat.Json);
            _header.AddChild(_exportJson);

            _exportCsv = HeaderButton("CSV", ModLocalization.Get("analysis.exportCsv", "Export selection as CSV"),
                DashboardButtonKind.Standard, 52f);
            _exportCsv.Pressed += () => ExportSelection(MetricsExportFormat.Csv);
            _header.AddChild(_exportCsv);

            _close = HeaderIconButton(DashboardIcon.Close, ModLocalization.Get("overlay.close", "Close"),
                DashboardButtonKind.Danger);
            _close.Pressed += Close;
            _header.AddChild(_close);
        }

        private void UpdateAttributionButtonVisual(bool linked)
        {
            _attribution.Text = ModLocalization.Get(linked ? "attribution.linked" : "attribution.direct",
                linked ? "Synergy" : "Direct");
            DashboardControlTheme.ApplyButton(_attribution,
                linked ? DashboardButtonKind.Primary : DashboardButtonKind.Subtle);
        }

        private void BuildSelectors(VBoxContainer body)
        {
            var selectors = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            selectors.AddThemeConstantOverride("separation", 8);
            body.AddChild(selectors);
            _dashboard = Selector(ModLocalization.Get("analysis.page", "Analysis page"));
            _dashboard.ItemSelected += _ =>
            {
                ReplaceRenderer();
                UpdateMetricVisibility();
                MarkDirty();
            };
            selectors.AddChild(SelectorField(ModLocalization.Get("analysis.page", "Analysis page"), _dashboard,
                1.45f));
            _scope = Selector(ModLocalization.Get("analysis.range", "Selected combat or whole run"));
            _scope.AddLocalizedItem("analysis.selectedCombat", "Selected combat");
            _scope.AddLocalizedItem("analysis.wholeRun", "Whole run");
            _scope.ItemSelected += _ =>
            {
                _historyHash = 0;
                MarkDirty();
            };
            selectors.AddChild(SelectorField(ModLocalization.Get("analysis.range", "Selected combat or whole run"),
                _scope));
            _metric = Selector(ModLocalization.Get("dashboard.metric", "Metric"));
            _metric.ItemSelected += _ => MarkDirty();
            _metricField = SelectorField(ModLocalization.Get("dashboard.metric", "Metric"), _metric);
            selectors.AddChild(_metricField);
        }

        private VBoxContainer SelectorField(string title, DashboardDropdown option, float stretch = 1f)
        {
            var content = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsStretchRatio = stretch,
            };
            content.AddThemeConstantOverride("separation", 3);
            var label = new Label { Text = title };
            DashboardControlTheme.ApplyFieldLabel(label);
            _selectorLabels.Add(label);
            content.AddChild(label);
            content.AddChild(option);
            return content;
        }

        private void BuildMainArea(VBoxContainer body)
        {
            _split = new()
            {
                SplitOffset = 420,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            };
            body.AddChild(_split);
            _historyPanel = new() { CustomMinimumSize = new(260, 0) };
            _split.AddChild(_historyPanel);
            var historyRoot = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            };
            historyRoot.AddThemeConstantOverride("separation", 7);
            _historyPanel.AddChild(historyRoot);
            var historyHeading = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            historyHeading.AddThemeConstantOverride("separation", 8);
            _historyTitle = new()
            {
                Text = ModLocalization.Get("analysis.history", "Run history"),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            _historyTitle.AddThemeFontSizeOverride("font_size", DashboardControlTheme.BodyFontSize);
            historyHeading.AddChild(_historyTitle);
            _historySummary = new()
            {
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            _historySummary.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            historyHeading.AddChild(_historySummary);
            historyRoot.AddChild(historyHeading);
            _search = new()
            {
                PlaceholderText = ModLocalization.Get("analysis.search",
                    "Search run, encounter, floor, player or mode"),
                ClearButtonEnabled = true,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            DashboardControlTheme.ApplySearch(_search);
            _search.TextChanged += _ => ScheduleSearch();
            historyRoot.AddChild(_search);
            _historyScroll = new();
            historyRoot.AddChild(_historyScroll);
            _historyRows = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _historyRows.AddThemeConstantOverride("separation", 4);
            _historyScroll.SetContent(_historyRows);

            var detail = new VBoxContainer
            {
                CustomMinimumSize = new(540, 0),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                ClipContents = true,
            };
            detail.AddThemeConstantOverride("separation", 7);
            _split.AddChild(detail);
            var selectionHeader = new HBoxContainer { ClipContents = true };
            selectionHeader.AddThemeConstantOverride("separation", 10);
            var selectionIdentity = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipContents = true,
            };
            selectionIdentity.AddThemeConstantOverride("separation", -2);
            _selectionTitle = new()
            {
                Text = ModLocalization.Get("analysis.noData", "No analytics data yet"),
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            _selectionTitle.AddThemeFontSizeOverride("font_size", DashboardControlTheme.SectionTitleFontSize);
            selectionIdentity.AddChild(_selectionTitle);
            _selectionMeta = new()
            {
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            _selectionMeta.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            selectionIdentity.AddChild(_selectionMeta);
            selectionHeader.AddChild(selectionIdentity);
            _copyRun = new()
            {
                Text = ModLocalization.Get("analysis.copyRun", "Copy run"),
                CustomMinimumSize = new(96f, 44f),
                FocusMode = FocusModeEnum.None,
                Visible = false,
            };
            DashboardControlTheme.ApplyButton(_copyRun);
            _copyRun.Pressed += CopySelectedRun;
            selectionHeader.AddChild(_copyRun);
            _mergeRun = new()
            {
                Text = ModLocalization.Get("analysis.mergeRun", "Merge copied"),
                CustomMinimumSize = new(116f, 44f),
                FocusMode = FocusModeEnum.None,
                Visible = false,
            };
            DashboardControlTheme.ApplyButton(_mergeRun, DashboardButtonKind.Primary);
            _mergeRun.Pressed += RequestMergeCopiedRun;
            selectionHeader.AddChild(_mergeRun);
            _deleteRun = new()
            {
                Text = ModLocalization.Get("analysis.deleteRun", "Delete run"),
                CustomMinimumSize = new(104f, 44f),
                FocusMode = FocusModeEnum.None,
                Visible = false,
            };
            DashboardControlTheme.ApplyButton(_deleteRun, DashboardButtonKind.Danger);
            _deleteRun.Pressed += RequestDeleteSelectedRun;
            selectionHeader.AddChild(_deleteRun);
            detail.AddChild(selectionHeader);
            _rendererHost = new()
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                ClipContents = true,
            };
            _rendererHost.AddThemeConstantOverride("margin_top", 2);
            detail.AddChild(_rendererHost);
            _status = new()
            {
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            _status.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            detail.AddChild(_status);
        }

        private void ApplyChromeTheme()
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var style = RitsuMetricsThemeRuntime.CurrentDashboardStyle;
            AddThemeStyleboxOverride("panel", ShellStyle());
            _headerSurface.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new(style.HeaderColor),
                BorderColor = new(palette.Separator),
                BorderWidthBottom = 1,
                ContentMarginLeft = 13f,
                ContentMarginTop = 8f,
                ContentMarginRight = 9f,
                ContentMarginBottom = 8f,
            });
            _headerAccent.Color = new(palette.TooltipAccent);
            _headerTitle.AddThemeColorOverride("font_color", new(palette.TitleText));
            _headerSubtitle.AddThemeColorOverride("font_color", new(palette.SecondaryText));
            UpdateAttributionButtonVisual(_attribution.ButtonPressed);
            DashboardControlTheme.ApplyIconButton(_refresh, DashboardButtonKind.Subtle);
            DashboardControlTheme.ApplyButton(_exportJson, DashboardButtonKind.Standard);
            DashboardControlTheme.ApplyButton(_exportCsv, DashboardButtonKind.Standard);
            DashboardControlTheme.ApplyIconButton(_close, DashboardButtonKind.Danger);

            foreach (var label in _selectorLabels)
                DashboardControlTheme.ApplyFieldLabel(label);
            _dashboard.ApplyStyle();
            _scope.ApplyStyle();
            _metric.ApplyStyle();

            _historyPanel.AddThemeStyleboxOverride("panel",
                CardStyle(palette.HistoryPanelBg, palette.HistoryPanelBorder, 8));
            _historyTitle.AddThemeColorOverride("font_color", new(palette.PrimaryText));
            _historySummary.AddThemeColorOverride("font_color", new(palette.MutedText));
            DashboardControlTheme.ApplySearch(_search);
            DashboardControlTheme.ApplyScrollContainer(_historyScroll);

            _selectionTitle.AddThemeColorOverride("font_color", new(palette.TitleText));
            _selectionMeta.AddThemeColorOverride("font_color", new(palette.SecondaryText));
            _status.AddThemeColorOverride("font_color", new(palette.MutedText));
            DashboardControlTheme.ApplyButton(_copyRun, DashboardButtonKind.Standard);
            DashboardControlTheme.ApplyButton(_mergeRun, DashboardButtonKind.Primary);
            DashboardControlTheme.ApplyButton(_deleteRun, DashboardButtonKind.Danger);
        }

        private static PanelContainer HistoryRunGroup(bool selected)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var group = new PanelContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            group.AddThemeStyleboxOverride("panel", CardStyle(
                selected ? palette.HistoryGroupSelectedBg : palette.HistoryGroupBg,
                selected ? palette.HistoryGroupSelectedBorder : palette.HistoryGroupBorder, 2));
            return group;
        }

        private static Button HistoryRunButton(RunSnapshot run, bool expanded, bool selected, bool active)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var rowBg = selected ? palette.PrimaryNormal : palette.SubtleNormal;
            var mode = RunMode(run);
            var version = RunVersion(run);
            var tooltip = ModLocalization.Format("analysis.runTooltip",
                "{0:g} · {1} · {2} combats", run.StartedAtUtc.ToLocalTime(), RunPlayers(run),
                run.Combats.Count);
            if (!string.IsNullOrWhiteSpace(mode))
                tooltip += $" · {mode}";
            if (!string.IsNullOrWhiteSpace(version))
                tooltip += $" · {version}";
            var button = new Button
            {
                CustomMinimumSize = new(0, 50),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.None,
                TooltipText = tooltip,
            };
            DashboardControlTheme.ApplyButton(button,
                selected ? DashboardButtonKind.Primary : DashboardButtonKind.Subtle, true);
            ClearButtonThemePadding(button);
            var margin = ButtonContent(button, 7, 2, 7, 2);
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 8);
            margin.AddChild(row);
            var chevronColor = selected
                ? RitsuMetricsUiPalette.EnsureReadableText(palette.AccentText, rowBg, 4.5d)
                : palette.SecondaryText;
            var chevron = DashboardIcons.View(expanded ? DashboardIcon.Collapse : DashboardIcon.Expand, 18f,
                new(chevronColor));
            row.AddChild(chevron);
            var identity = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            identity.AddThemeConstantOverride("separation", -4);
            var title = new HBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipContents = true,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            title.AddThemeConstantOverride("separation", 4);
            var primaryFg = selected ? palette.PrimaryTextColor : palette.PrimaryText;
            var secondaryFg = selected
                ? RitsuMetricsUiPalette.EnsureReadableText(palette.SecondaryText, rowBg, 4.5d)
                : palette.SecondaryText;
            var mutedFg = selected
                ? RitsuMetricsUiPalette.EnsureReadableText(palette.MutedText, rowBg, 4.5d)
                : palette.MutedText;

            var date = new Label
            {
                Text = $"{run.StartedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm} ·",
                MouseFilter = MouseFilterEnum.Ignore,
            };
            date.AddThemeFontSizeOverride("font_size", DashboardControlTheme.BodyFontSize);
            date.AddThemeColorOverride("font_color", new(primaryFg));
            title.AddChild(date);
            var players = RunPlayerSnapshots(run);
            var playerColors = RunPlayerColors(players, selected);
            if (players.Length == 0)
                title.AddChild(HistoryPlayerLabel(
                    ModLocalization.Get("analysis.unknownPlayers", "Unknown party"),
                    secondaryFg,
                    true));
            else
                for (var index = 0; index < players.Length; index++)
                {
                    var player = players[index];
                    if (index > 0)
                        title.AddChild(HistoryPlayerLabel("/", mutedFg));
                    title.AddChild(HistoryPlayerLabel(
                        string.IsNullOrWhiteSpace(player.DisplayName)
                            ? player.CharacterId
                            : player.DisplayName,
                        playerColors[player.PlayerKey],
                        true));
                }

            if (!string.IsNullOrWhiteSpace(version))
            {
                var versionLabel = new Label
                {
                    Text = version,
                    SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
                    SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                versionLabel.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
                versionLabel.AddThemeColorOverride("font_color", new(mutedFg));
                title.AddChild(versionLabel);
            }

            identity.AddChild(title);
            var highestFloor = run.Combats.Count == 0 ? 0 : run.Combats.Max(combat => combat.Floor);
            var summaryText = string.IsNullOrWhiteSpace(mode)
                ? ModLocalization.Format("analysis.runSummaryNoMode", "{0} · {1} combats · floor {2}",
                    RunStatus(run, active), run.Combats.Count, highestFloor)
                : ModLocalization.Format("analysis.runSummary", "{0} · {1} · {2} combats · floor {3}",
                    RunStatus(run, active), mode, run.Combats.Count, highestFloor);
            var summary = new Label
            {
                Text = summaryText,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            summary.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            summary.AddThemeColorOverride("font_color", RunStatusColor(run, active, rowBg));
            identity.AddChild(summary);
            row.AddChild(identity);
            return button;
        }

        private static Label HistoryPlayerLabel(string text, string color, bool clip = false)
        {
            var label = new Label
            {
                Text = text,
                ClipText = clip,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                SizeFlagsHorizontal = clip ? SizeFlags.ExpandFill : SizeFlags.ShrinkBegin,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            label.AddThemeFontSizeOverride("font_size", DashboardControlTheme.BodyFontSize);
            label.AddThemeColorOverride("font_color", new(color));
            label.AddThemeConstantOverride("outline_size", 0);
            return label;
        }

        private static Button HistoryCombatButton(CombatSnapshot combat, int number, bool selected)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var rowBg = selected ? palette.PrimaryNormal : palette.SubtleNormal;
            var hasSummary = combat.Players.Count > 0;
            var totalDamage = combat.Players.Sum(player =>
                player.Totals.GetValueOrDefault(MetricIds.DamageDealt));
            var damageText = hasSummary ? Format(totalDamage) : "—";
            var encounter = string.IsNullOrWhiteSpace(combat.EncounterName)
                ? combat.EncounterId
                : combat.EncounterName;
            var button = new Button
            {
                CustomMinimumSize = new(0, 46),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.None,
                TooltipText = ModLocalization.Format("analysis.combatTooltip",
                    "Combat {0} · Act {1}, floor {2} · {3} rounds · {4} damage", number,
                    combat.ActIndex + 1, combat.Floor, combat.RoundCount, damageText),
            };
            DashboardControlTheme.ApplyButton(button,
                selected ? DashboardButtonKind.Primary : DashboardButtonKind.Subtle, true);
            ClearButtonThemePadding(button);
            var margin = ButtonContent(button, 7, 1, 7, 1);
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 8);
            margin.AddChild(row);
            var branch = new ColorRect
            {
                Color = new(selected ? palette.HistoryBranchSelected : palette.HistoryBranchIdle),
                CustomMinimumSize = new(3, 0),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            row.AddChild(branch);

            var primaryFg = selected ? palette.PrimaryTextColor : palette.PrimaryText;
            var mutedFg = selected
                ? RitsuMetricsUiPalette.EnsureReadableText(palette.MutedText, rowBg, 4.5d)
                : palette.MutedText;
            var indexFg = selected
                ? RitsuMetricsUiPalette.EnsureReadableText(palette.AccentText, rowBg, 4.5d)
                : palette.SecondaryText;
            var damageFg = RitsuMetricsUiPalette.EnsureReadableText(palette.DamageValueText, rowBg, 4.5d);

            var index = new Label
            {
                Text = $"#{number}",
                CustomMinimumSize = new(39, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            index.AddThemeFontSizeOverride("font_size", DashboardControlTheme.SecondaryFontSize);
            index.AddThemeColorOverride("font_color", new(indexFg));
            row.AddChild(index);
            var identity = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            identity.AddThemeConstantOverride("separation", -4);
            var title = new Label
            {
                Text = encounter,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            title.AddThemeFontSizeOverride("font_size", DashboardControlTheme.BodyFontSize);
            title.AddThemeColorOverride("font_color", new(primaryFg));
            identity.AddChild(title);
            var meta = new Label
            {
                Text = ModLocalization.Format("analysis.combatSummary", "Act {0} · Floor {1} · {2} rounds",
                    combat.ActIndex + 1, combat.Floor, combat.RoundCount),
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            meta.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            meta.AddThemeColorOverride("font_color", new(mutedFg));
            identity.AddChild(meta);
            row.AddChild(identity);
            var amount = new VBoxContainer
            {
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            amount.AddThemeConstantOverride("separation", -5);
            var value = new Label
            {
                Text = damageText,
                HorizontalAlignment = HorizontalAlignment.Right,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            value.AddThemeFontSizeOverride("font_size", DashboardControlTheme.BodyFontSize);
            value.AddThemeColorOverride("font_color", new(damageFg));
            amount.AddChild(value);
            var unit = new Label
            {
                Text = ModLocalization.Get("analysis.damageUnit", "damage"),
                HorizontalAlignment = HorizontalAlignment.Right,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            unit.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            unit.AddThemeColorOverride("font_color", new(mutedFg));
            amount.AddChild(unit);
            row.AddChild(amount);
            return button;
        }

        private static MarginContainer ButtonContent(Button button, int left, int top, int right, int bottom)
        {
            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            button.AddChild(margin);
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", left);
            margin.AddThemeConstantOverride("margin_top", top);
            margin.AddThemeConstantOverride("margin_right", right);
            margin.AddThemeConstantOverride("margin_bottom", bottom);
            return margin;
        }

        private static void ClearButtonThemePadding(Button button)
        {
            ClearStyleContentMargins(button, "normal");
            ClearStyleContentMargins(button, "hover");
            ClearStyleContentMargins(button, "pressed");
            ClearStyleContentMargins(button, "focus");
            ClearStyleContentMargins(button, "disabled");
        }

        private static void ClearStyleContentMargins(Button button, string state)
        {
            if (button.GetThemeStylebox(state) is not StyleBoxFlat style)
                return;
            style.ContentMarginLeft = 0f;
            style.ContentMarginTop = 0f;
            style.ContentMarginRight = 0f;
            style.ContentMarginBottom = 0f;
        }

        private static Color RunStatusColor(RunSnapshot run, bool active, string backgroundHex)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var candidate = active
                ? palette.StatusActive
                : run.IsVictory == true
                    ? palette.StatusVictory
                    : run.IsVictory == false || run.IsAbandoned == true
                        ? palette.StatusDefeat
                        : palette.StatusIncomplete;
            return new(RitsuMetricsUiPalette.EnsureReadableText(candidate, backgroundHex, 4.5d));
        }

        private static Button HistoryDeleteButton(bool disabled)
        {
            var button = new Button
            {
                CustomMinimumSize = new(42, 44),
                FocusMode = FocusModeEnum.None,
                Disabled = disabled,
                TooltipText = disabled
                    ? ModLocalization.Get("analysis.deleteRun.active",
                        "The current run cannot be deleted while active.")
                    : ModLocalization.Get("analysis.deleteRun", "Delete run"),
            };
            DashboardControlTheme.ApplyIconButton(button, DashboardButtonKind.Danger, compact: true);
            DashboardIcons.ApplyIconOnly(button, DashboardIcon.Delete);
            return button;
        }

        private static DashboardDropdown Selector(string tooltip)
        {
            var option = new DashboardDropdown
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new(0, 44),
                TooltipText = tooltip,
            };
            option.ApplyStyle();
            return option;
        }

        private static Button HeaderButton(string text, string tooltip, DashboardButtonKind kind, float width = 38f)
        {
            var button = new Button
            {
                Text = text,
                TooltipText = tooltip,
                CustomMinimumSize = new(width, 38),
                FocusMode = FocusModeEnum.None,
            };
            DashboardControlTheme.ApplyButton(button, kind);
            return button;
        }

        private static Button HeaderIconButton(DashboardIcon icon, string tooltip, DashboardButtonKind kind,
            float width = 38f)
        {
            var button = new Button
            {
                TooltipText = tooltip,
                CustomMinimumSize = new(width, 38),
                FocusMode = FocusModeEnum.None,
            };
            DashboardControlTheme.ApplyIconButton(button, kind);
            DashboardIcons.ApplyIconOnly(button, icon);
            return button;
        }

        private static StyleBoxFlat ShellStyle()
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var radius = Math.Max(6, palette.CornerRadius + 2);
            return new()
            {
                BgColor = new(palette.PanelBg),
                BorderColor = new(palette.PanelBorder),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ShadowColor = new(0f, 0f, 0f, palette.IsLight ? 0.28f : 0.72f),
                ShadowSize = 10,
            };
        }

        private static StyleBoxFlat CardStyle(string background, string border, int padding)
        {
            var radius = RitsuMetricsThemeRuntime.CurrentPalette.CornerRadius;
            return new()
            {
                BgColor = new(background),
                BorderColor = new(border),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ContentMarginLeft = padding,
                ContentMarginTop = padding,
                ContentMarginRight = padding,
                ContentMarginBottom = padding,
            };
        }

        private void OnViewportSizeChanged()
        {
            if (!Visible)
                return;
            Callable.From(ApplyFullscreenGeometry).CallDeferred();
        }

        private void ApplyFullscreenGeometry()
        {
            if (!IsInsideTree())
                return;
            var viewport = GetViewport().GetVisibleRect();
            Position = viewport.Position;
            Size = viewport.Size;
            if (IsInstanceValid(_split))
                _split.SplitOffset = Math.Clamp((int)(viewport.Size.X * 0.28f), 320, 480);
        }
    }
}
