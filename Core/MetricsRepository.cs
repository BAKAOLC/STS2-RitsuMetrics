// SPDX-License-Identifier: MPL-2.0

using System.Diagnostics;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Data;
using STS2RitsuMetrics.Data.Models;
using STS2RitsuMetrics.Domain;

namespace STS2RitsuMetrics.Core
{
    internal sealed class MetricsRepository
    {
        private static readonly SemaphoreSlim SavedRunReadGate = new(1, 1);
        private static readonly Lock SummaryMigrationGate = new();
        private static CancellationTokenSource? _summaryMigrationCancellation;
        private static int _historyReadFailureLogged;
        private readonly Lock _gate = new();
        private MutableRunSession? _liveRun;
        private CombatSnapshot? _retainedCombat;

        internal MutableRunSession? LiveRun
        {
            get
            {
                lock (_gate)
                {
                    return _liveRun;
                }
            }
        }

        internal bool HasLiveCombat
        {
            get
            {
                lock (_gate)
                {
                    return _liveRun?.GetActiveCombat() != null || _retainedCombat != null;
                }
            }
        }

        internal bool HasLiveRunCombat
        {
            get
            {
                lock (_gate)
                {
                    return _liveRun?.HasAnyCombat() == true;
                }
            }
        }

        internal void SetLiveRun(MutableRunSession? run)
        {
            lock (_gate)
            {
                _liveRun = run;
            }
        }

        internal CombatSnapshot? GetLiveCombat(bool includeEvents)
        {
            lock (_gate)
            {
                var active = _liveRun?.GetActiveCombat();
                return active != null
                    ? active.Snapshot(includeEvents)
                    : _retainedCombat == null
                        ? null
                        : SnapshotCloner.Clone(_retainedCombat, includeEvents);
            }
        }

        internal void RetainCompletedCombat(CombatSnapshot combat)
        {
            lock (_gate)
            {
                _retainedCombat = SnapshotCloner.Clone(combat, true);
            }
        }

        internal bool ClearRetainedCombat()
        {
            lock (_gate)
            {
                if (_retainedCombat == null)
                    return false;
                _retainedCombat = null;
                return true;
            }
        }

        internal RunSnapshot? GetLiveRun(bool includeEvents)
        {
            lock (_gate)
            {
                return _liveRun?.Snapshot(includeEvents);
            }
        }

        internal RunSnapshot? GetLiveRunForDashboard(
            bool includeEvents,
            bool includeTimeline,
            bool includeCompletedCombats,
            bool projectCompletedCombats,
            IReadOnlySet<string>? metricIds,
            string? selectedCombatId = null)
        {
            lock (_gate)
            {
                return _liveRun?.SnapshotForLiveView(includeEvents, includeTimeline, includeCompletedCombats,
                    projectCompletedCombats, metricIds, selectedCombatId);
            }
        }

        internal RunSnapshot? GetLiveRunSummary()
        {
            RunSnapshot? run;
            lock (_gate)
            {
                run = _liveRun?.SnapshotForLiveView(
                    false,
                    false,
                    true,
                    false,
                    AnalysisSnapshotSelector.SummaryMetricIds);
            }

            return run == null ? null : AnalysisSnapshotSelector.Summarize(run);
        }

        internal IReadOnlyList<RunSnapshot> GetAvailableRuns(bool includeEvents)
        {
            var runs = GetSavedRuns().ToList();
            var live = GetLiveRun(includeEvents);
            // ReSharper disable once InvertIf
            if (live != null)
            {
                var index = runs.FindIndex(run => run.RunId == live.RunId);
                if (index < 0)
                    runs.Add(live);
                else
                    runs[index] = live;
            }

            return runs.Select(run => SnapshotCloner.Clone(run, includeEvents))
                .OrderByDescending(run => run.StartedAtUtc).ToArray();
        }

        internal static IReadOnlyList<RunSnapshot> GetSavedRuns(bool includeEvents = true,
            bool includeTimeline = true)
        {
            try
            {
                var history = ModData.History;
                var runs = history.Runs
                    .Select(run => history.MaterializeRun(run.RunId, includeEvents, includeTimeline))
                    .OfType<RunSnapshot>()
                    .ToArray();
                Volatile.Write(ref _historyReadFailureLogged, 0);
                return runs;
            }
            catch (Exception exception)
            {
                LogHistoryReadFailure(exception);
                return [];
            }
        }

        internal static IReadOnlyList<RunSnapshot> GetSavedRunSummaries()
        {
            try
            {
                var runs = ModData.History.Runs.Select(AnalysisSnapshotSelector.Summarize).ToArray();
                Volatile.Write(ref _historyReadFailureLogged, 0);
                return runs;
            }
            catch (Exception exception)
            {
                LogHistoryReadFailure(exception);
                return [];
            }
        }

        internal static RunSnapshot? GetSavedRun(
            string runId,
            bool includeEvents = true,
            bool includeTimeline = true,
            string? selectedCombatId = null)
        {
            return ReadSavedRun(ModData.History, runId, includeEvents, includeTimeline, selectedCombatId);
        }

        internal static async Task<RunSnapshot?> GetSavedRunAsync(
            string runId,
            bool includeEvents,
            bool includeTimeline,
            string? selectedCombatId,
            CancellationToken cancellationToken)
        {
            var history = ModData.History;
            var stopwatch = Stopwatch.StartNew();
            Main.Logger.Debug(
                $"Loading analytics history selection: run='{LogId(runId)}', " +
                $"combat='{(selectedCombatId == null ? "<all>" : LogId(selectedCombatId))}', " +
                $"events={includeEvents}, timeline={includeTimeline}.");
            await SavedRunReadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var run = await Task.Run(() =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var run = ReadSavedRun(
                        history,
                        runId,
                        includeEvents,
                        includeTimeline,
                        selectedCombatId,
                        cancellationToken);
                    if (run != null)
                        SnapshotAnalysisCache.Precompute(run.Combats);
                    cancellationToken.ThrowIfCancellationRequested();
                    return run;
                }, cancellationToken).ConfigureAwait(false);
                stopwatch.Stop();
                var message =
                    $"Loaded analytics history selection: run='{LogId(runId)}', combats={run?.Combats.Count ?? 0}, " +
                    $"elapsed_ms={stopwatch.ElapsedMilliseconds}.";
                if (stopwatch.ElapsedMilliseconds >= 1000)
                    Main.Logger.Info(message);
                else
                    Main.Logger.Debug(message);
                return run;
            }
            finally
            {
                SavedRunReadGate.Release();
            }
        }

        internal static async Task<RunSnapshot?> GetSavedRunSummaryAsync(
            string runId,
            CancellationToken cancellationToken)
        {
            var history = ModData.History;
            var stopwatch = Stopwatch.StartNew();
            await SavedRunReadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var cacheChanged = false;
                var run = await Task.Run(
                    () => history.MaterializeRunSummary(runId, out cacheChanged, cancellationToken),
                    cancellationToken).ConfigureAwait(false);
                if (cacheChanged)
                    ModData.QueueHistoryCacheWrite(history, "sidebar summary cache");
                stopwatch.Stop();
                var message =
                    $"Loaded analytics sidebar summaries: run='{LogId(runId)}', " +
                    $"combats={run?.Combats.Count ?? 0}, elapsed_ms={stopwatch.ElapsedMilliseconds}.";
                if (stopwatch.ElapsedMilliseconds >= 1000)
                    Main.Logger.Info(message);
                else
                    Main.Logger.Debug(message);
                return run;
            }
            finally
            {
                SavedRunReadGate.Release();
            }
        }

        internal static void QueueHistorySummaryMigration()
        {
            var history = ModData.History;
            var runIds = history.GetRunIdsMissingSummaries();
            lock (SummaryMigrationGate)
            {
                _summaryMigrationCancellation?.Cancel();
                _summaryMigrationCancellation = null;
                if (runIds.Count == 0)
                    return;

                var cancellation = new CancellationTokenSource();
                _summaryMigrationCancellation = cancellation;
                var worker = new Thread(() => MigrateHistorySummaries(history, runIds, cancellation))
                {
                    IsBackground = true,
                    Name = "RitsuMetrics history summary migration",
                };
                try
                {
                    worker.Priority = ThreadPriority.BelowNormal;
                }
                catch (Exception)
                {
                    // Some mobile runtimes do not expose thread priorities.
                }

                worker.Start();
            }
        }

        private static void MigrateHistorySummaries(
            HistoryArchive history,
            IReadOnlyList<string> runIds,
            CancellationTokenSource cancellation)
        {
            var convertedRuns = 0;
            var token = cancellation.Token;
            try
            {
                Main.Logger.Debug(
                    $"Background analytics sidebar migration started: runs={runIds.Count}.");
                foreach (var runId in runIds)
                {
                    token.ThrowIfCancellationRequested();
                    SavedRunReadGate.Wait(token);
                    try
                    {
                        history.MaterializeRunSummary(runId, out var changed, token);
                        if (changed)
                            convertedRuns++;
                    }
                    finally
                    {
                        SavedRunReadGate.Release();
                    }

                    Thread.Yield();
                }

                if (convertedRuns > 0)
                    Main.Logger.Info(
                        $"Background analytics sidebar migration completed: runs={convertedRuns}.");
            }
            catch (OperationCanceledException)
            {
                Main.Logger.Debug(
                    $"Background analytics sidebar migration stopped after {convertedRuns} run(s).");
            }
            catch (Exception exception)
            {
                Main.Logger.Error(
                    $"Background analytics sidebar migration failed after {convertedRuns} run(s): {exception}");
            }
            finally
            {
                if (convertedRuns > 0)
                    ModData.QueueHistoryCacheWrite(history, "background sidebar summary migration");
                lock (SummaryMigrationGate)
                {
                    if (ReferenceEquals(_summaryMigrationCancellation, cancellation))
                        _summaryMigrationCancellation = null;
                }

                cancellation.Dispose();
            }
        }

        private static RunSnapshot? ReadSavedRun(
            HistoryArchive history,
            string runId,
            bool includeEvents,
            bool includeTimeline,
            string? selectedCombatId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var run = history.MaterializeRun(
                    runId,
                    includeEvents,
                    includeTimeline,
                    selectedCombatId,
                    cancellationToken);
                Volatile.Write(ref _historyReadFailureLogged, 0);
                return run;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                LogHistoryReadFailure(exception);
                return null;
            }
        }

        internal static void SaveRunSnapshot(RunSnapshot run)
        {
            try
            {
                var trim = default(HistoryTrimResult);
                ModData.ModifyHistory(archive =>
                {
                    var index = archive.Runs.FindIndex(existing => existing.RunId == run.RunId);
                    if (index >= 0)
                        archive.Runs[index] = run;
                    else
                        archive.Runs.Add(run);

                    trim = TrimToCombatLimit(archive.Runs, ModData.Settings.HistoryCombatLimit, run.RunId);
                }, operation: "run checkpoint");
                if (trim.RemovedCombats > 0)
                    Main.Logger.Info(
                        $"History retention removed {trim.RemovedCombats} old combat(s), including " +
                        $"{trim.RemovedRuns} complete run record(s), to enforce the {trim.CombatLimit}-combat limit.");
            }
            catch (Exception exception)
            {
                Main.Logger.Error($"Failed to persist analytics history: {exception}");
            }
        }

        internal static void ClearHistory()
        {
            try
            {
                ModData.ClearHistory();
                Main.Logger.Info("Analytics history cleared.");
            }
            catch (Exception exception)
            {
                Main.Logger.Error($"Failed to clear analytics history: {exception}");
            }
        }

        internal static bool DeleteRun(string runId)
        {
            if (string.IsNullOrWhiteSpace(runId))
                return false;
            try
            {
                var removed = false;
                ModData.ModifyHistory(archive => { removed = archive.Runs.RemoveAll(run => run.RunId == runId) > 0; },
                    operation: "delete run");
                if (removed)
                    Main.Logger.Info($"Deleted analytics run '{LogId(runId)}'.");
                else
                    Main.Logger.Debug($"Analytics run '{LogId(runId)}' was not found for deletion.");
                return removed;
            }
            catch (Exception exception)
            {
                Main.Logger.Error($"Failed to delete analytics run '{runId}': {exception}");
                return false;
            }
        }

        internal static RunMergeResult MergeSavedRun(string targetRunId, RunSnapshot source)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(targetRunId);
            ArgumentNullException.ThrowIfNull(source);
            var result = new RunMergeResult(null, RunMergeFailure.MissingRun);
            try
            {
                var target = GetSavedRun(targetRunId);
                ModData.ModifyHistory(archive =>
                {
                    var targetIndex = archive.Runs.FindIndex(run => run.RunId == targetRunId);
                    if (targetIndex < 0 || target == null)
                        return;
                    result = RunMergeService.Analyze(target, source);
                    if (!result.Success)
                        return;

                    archive.Runs[targetIndex] = result.MergedRun!;
                    if (!string.Equals(source.RunId, targetRunId, StringComparison.Ordinal))
                        archive.Runs.RemoveAll(run => run.RunId == source.RunId);
                    _ = TrimToCombatLimit(archive.Runs, ModData.Settings.HistoryCombatLimit, targetRunId);
                }, operation: "merge run");
                if (result.Success)
                    Main.Logger.Info(
                        $"Merged {result.AddedCombats} combat(s) into analytics run '{LogId(targetRunId)}'.");
                return result;
            }
            catch (Exception exception)
            {
                Main.Logger.Error($"Failed to merge analytics run '{LogId(targetRunId)}': {exception}");
                return new(null, RunMergeFailure.MissingRun);
            }
        }

        internal static void ReconcileLegacyMultiplayerRuns()
        {
            try
            {
                var runs = ModData.History.Runs.ToList();
                var mergedCount = 0;
                while (TryMergeLegacyMultiplayerPair(runs, out var merged, out var leftId, out var rightId))
                {
                    runs.RemoveAll(run => run.RunId == leftId || run.RunId == rightId);
                    runs.Add(merged);
                    mergedCount++;
                }

                if (mergedCount == 0)
                    return;
                ModData.ModifyHistory(archive =>
                {
                    archive.Runs.Clear();
                    archive.Runs.AddRange(runs.OrderBy(run => run.StartedAtUtc));
                }, operation: "multiplayer run identity reconciliation");
                Main.Logger.Info($"Reconciled {mergedCount} legacy multiplayer run split(s).");
            }
            catch (Exception exception)
            {
                Main.Logger.Error($"Failed to reconcile legacy multiplayer run identities: {exception}");
            }
        }

        private static bool TryMergeLegacyMultiplayerPair(
            IReadOnlyList<RunSnapshot> runs,
            out RunSnapshot merged,
            out string leftId,
            out string rightId)
        {
            var candidates = runs.Where(run => run.IsMultiplayer &&
                                               run.RunId.StartsWith("sts2-v1-", StringComparison.Ordinal) &&
                                               run.Combats.Count > 0)
                .OrderBy(FirstActivity)
                .ToArray();
            for (var leftIndex = 0; leftIndex < candidates.Length - 1; leftIndex++)
            {
                var left = candidates[leftIndex];
                for (var rightIndex = leftIndex + 1; rightIndex < candidates.Length; rightIndex++)
                {
                    var right = candidates[rightIndex];
                    if (!AreContinuousLegacySegments(left, right))
                        continue;
                    var materializedLeft = GetSavedRun(left.RunId) ?? left;
                    var materializedRight = GetSavedRun(right.RunId) ?? right;
                    merged = MergeRuns(materializedLeft, materializedRight);
                    leftId = left.RunId;
                    rightId = right.RunId;
                    return true;
                }
            }

            merged = null!;
            leftId = string.Empty;
            rightId = string.Empty;
            return false;
        }

        private static bool AreContinuousLegacySegments(RunSnapshot left, RunSnapshot right)
        {
            if (left.IsDaily != right.IsDaily ||
                (left.Identity != null && right.Identity != null &&
                 !RunModeResolver.AreCompatibleIdentities(left.Identity, right.Identity)) ||
                !SamePlayerRoster(left, right))
                return false;
            var leftLast = left.Combats.MaxBy(combat => combat.EndedAtUtc ?? combat.StartedAtUtc)!;
            var leftFirstFloor = left.Combats.Min(combat => combat.Floor);
            var rightFirst = right.Combats.MinBy(combat => combat.StartedAtUtc)!;
            var gap = rightFirst.StartedAtUtc - (leftLast.EndedAtUtc ?? leftLast.StartedAtUtc);
            return gap >= TimeSpan.Zero && gap <= TimeSpan.FromMinutes(30) &&
                   rightFirst.ActIndex >= leftLast.ActIndex && rightFirst.ActIndex <= leftLast.ActIndex + 1 &&
                   rightFirst.Floor > leftFirstFloor && rightFirst.Floor <= leftLast.Floor + 10;
        }

        private static bool SamePlayerRoster(RunSnapshot left, RunSnapshot right)
        {
            var leftPlayers = RecordedPlayers(left);
            var rightPlayers = RecordedPlayers(right);
            return leftPlayers.Count >= 2 && leftPlayers.Count == rightPlayers.Count &&
                   leftPlayers.All(player => rightPlayers.TryGetValue(player.Key, out var characterId) &&
                                             string.Equals(player.Value, characterId, StringComparison.Ordinal));
        }

        private static Dictionary<ulong, string> RecordedPlayers(RunSnapshot run)
        {
            if (run.Identity?.Players is { Count: > 0 } identities)
                return identities
                    .GroupBy(player => player.PlayerNetId)
                    .ToDictionary(group => group.Key,
                        group => group.Select(player => player.CharacterId)
                            .FirstOrDefault(characterId => !string.IsNullOrEmpty(characterId)) ?? string.Empty);
            return run.Combats.SelectMany(combat => combat.Players)
                .Where(player => player.PlayerNetId.HasValue)
                .GroupBy(player => player.PlayerNetId!.Value)
                .ToDictionary(group => group.Key,
                    group => group.Select(player => player.CharacterId)
                        .FirstOrDefault(characterId => !string.IsNullOrEmpty(characterId)) ?? string.Empty);
        }

        private static RunSnapshot MergeRuns(RunSnapshot left, RunSnapshot right)
        {
            var runId = right.RunId;
            var combats = left.Combats.Concat(right.Combats)
                .GroupBy(combat => combat.CombatId, StringComparer.Ordinal)
                .Select(group => RebindRunId(group.OrderByDescending(combat => combat.Timeline?.Count ?? 0).First(),
                    runId))
                .OrderBy(combat => combat.StartedAtUtc)
                .ToArray();
            return right with
            {
                StartedAtUtc = left.StartedAtUtc < right.StartedAtUtc ? left.StartedAtUtc : right.StartedAtUtc,
                Combats = combats,
                Identity = RunModeResolver.MergeIdentities(right.Identity, left.Identity),
            };
        }

        private static CombatSnapshot RebindRunId(CombatSnapshot combat, string runId)
        {
            return combat with
            {
                RunId = runId,
                Events = combat.Events.Select(observation => observation with { RunId = runId }).ToArray(),
                Timeline = combat.Timeline?.Select(timelineEvent => timelineEvent with { RunId = runId }).ToArray(),
            };
        }

        private static DateTimeOffset FirstActivity(RunSnapshot run)
        {
            return run.Combats.Select(combat => combat.StartedAtUtc).DefaultIfEmpty(run.StartedAtUtc).Min();
        }

        internal static HistoryTrimResult TrimToCombatLimit(
            List<RunSnapshot> runs,
            int combatLimit,
            string? protectedRunId = null)
        {
            var limit = Math.Clamp(combatLimit, 10, 500);
            var originalRunCount = runs.Count;
            runs.Sort((left, right) =>
            {
                var leftProtected = protectedRunId != null &&
                                    string.Equals(left.RunId, protectedRunId, StringComparison.Ordinal);
                var rightProtected = protectedRunId != null &&
                                     string.Equals(right.RunId, protectedRunId, StringComparison.Ordinal);
                if (leftProtected != rightProtected)
                    return leftProtected ? 1 : -1;
                var activityComparison = LastActivity(left).CompareTo(LastActivity(right));
                return activityComparison != 0
                    ? activityComparison
                    : left.StartedAtUtc.CompareTo(right.StartedAtUtc);
            });
            var total = runs.Sum(run => run.Combats.Count);
            var originalCombatCount = total;
            while (total > limit && runs.Count > 0)
            {
                if (runs[0].Combats.Count <= total - limit)
                {
                    total -= runs[0].Combats.Count;
                    runs.RemoveAt(0);
                    continue;
                }

                var removeCount = total - limit;
                var first = runs[0];
                runs[0] = first with { Combats = first.Combats.Skip(removeCount).ToArray() };
                total -= removeCount;
            }

            runs.Sort((left, right) => left.StartedAtUtc.CompareTo(right.StartedAtUtc));
            return new(originalRunCount - runs.Count, originalCombatCount - total, limit);
        }

        private static DateTimeOffset LastActivity(RunSnapshot run)
        {
            var latestCombat = run.Combats
                .Select(combat => combat.EndedAtUtc ?? combat.StartedAtUtc)
                .DefaultIfEmpty(run.StartedAtUtc)
                .Max();
            var latest = run.EndedAtUtc is { } ended && ended > latestCombat ? ended : latestCombat;
            return latest > run.StartedAtUtc ? latest : run.StartedAtUtc;
        }

        private static void LogHistoryReadFailure(Exception exception)
        {
            if (Interlocked.Exchange(ref _historyReadFailureLogged, 1) == 0)
                Main.Logger.Error(
                    $"Failed to read analytics history; further repeated failures are suppressed: {exception}");
        }

        private static string LogId(string id)
        {
            return id.Length <= 20 ? id : $"{id[..10]}...{id[^7..]}";
        }

        internal readonly record struct HistoryTrimResult(int RemovedRuns, int RemovedCombats, int CombatLimit);
    }
}
