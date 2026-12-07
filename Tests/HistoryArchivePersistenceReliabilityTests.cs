// SPDX-License-Identifier: MPL-2.0

using System.Text.Json;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Core;
using STS2RitsuMetrics.Data.Models;

namespace STS2RitsuMetrics.Tests
{
    public sealed class HistoryArchivePersistenceReliabilityTests
    {
        [Fact]
        public void MissingCombatFileInExistingArchiveDoesNotBlockSavingNewRuns()
        {
            var options = new JsonSerializerOptions
            {
                Converters = { new HistoryArchiveJsonConverter() },
            };
            var directory = Path.Combine(Path.GetTempPath(), $"ritsumetrics-missing-bin-{Guid.NewGuid():N}");
            try
            {
                var firstRun = Run("run-old", DateTimeOffset.FromUnixTimeSeconds(1_700_000_000),
                    Combat("run-old", "combat-old", 1));
                var initial = new HistoryArchive { Runs = [firstRun] };
                HistoryArchiveJsonConverter.PrepareForWrite(initial, options, directory);
                string initialIndex;
                using (HistoryArchiveJsonConverter.BeginWriteScope(directory))
                {
                    initialIndex = JsonSerializer.Serialize(initial, options);
                }

                // Simulate a missing .bin file for the previously persisted combat.
                foreach (var binFile in Directory.EnumerateFiles(directory, "*.bin"))
                    File.Delete(binFile);

                var reopened = HistoryArchiveJsonConverter.ReadFileArchive(initialIndex, options, directory);
                var secondRun = Run("run-new", DateTimeOffset.FromUnixTimeSeconds(1_700_003_600),
                    Combat("run-new", "combat-new", 2));
                reopened.ApplyMutation(archive => archive.Runs.Add(secondRun));

                var snapshot = reopened.CreatePersistenceSnapshot();
                HistoryArchiveJsonConverter.PrepareForWrite(snapshot, options, directory);
                string updatedIndex;
                using (HistoryArchiveJsonConverter.BeginWriteScope(directory))
                {
                    updatedIndex = JsonSerializer.Serialize(snapshot, options);
                }

                var finalArchive = HistoryArchiveJsonConverter.ReadFileArchive(updatedIndex, options, directory);
                Assert.Equal(2, finalArchive.Runs.Count);
                var loadedNewRun = finalArchive.MaterializeRun("run-new", true, true);
                Assert.NotNull(loadedNewRun);
                Assert.Single(loadedNewRun!.Combats);
                Assert.Equal("combat-new", loadedNewRun.Combats[0].CombatId);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        [Fact]
        public void CrossProfileArchivesWithSameRunAndCombatIdsDoNotCollideInCache()
        {
            var options = new JsonSerializerOptions
            {
                Converters = { new HistoryArchiveJsonConverter() },
            };
            var profile1Dir = Path.Combine(Path.GetTempPath(), $"ritsumetrics-profile1-{Guid.NewGuid():N}");
            var profile3Dir = Path.Combine(Path.GetTempPath(), $"ritsumetrics-profile3-{Guid.NewGuid():N}");
            try
            {
                var sharedRun = Run("shared-run", DateTimeOffset.FromUnixTimeSeconds(1_700_000_000),
                    Combat("shared-run", "shared-combat", 1));
                var profile1 = new HistoryArchive { Runs = [sharedRun] };
                HistoryArchiveJsonConverter.PrepareForWrite(profile1, options, profile1Dir);
                string profile1Index;
                using (HistoryArchiveJsonConverter.BeginWriteScope(profile1Dir))
                {
                    profile1Index = JsonSerializer.Serialize(profile1, options);
                }

                // Reopening profile 1 caches the stub with Payload = null for profile1Dir.
                var reopenedProfile1 = HistoryArchiveJsonConverter.ReadFileArchive(profile1Index, options, profile1Dir);
                var materializedForTransfer = reopenedProfile1.MaterializeRun("shared-run", true, true)!;

                // Persisting the same run into profile 3 must still write its .bin file into profile3Dir.
                var profile3 = new HistoryArchive { Runs = [materializedForTransfer] };
                HistoryArchiveJsonConverter.PrepareForWrite(profile3, options, profile3Dir);
                string profile3Index;
                using (HistoryArchiveJsonConverter.BeginWriteScope(profile3Dir))
                {
                    profile3Index = JsonSerializer.Serialize(profile3, options);
                }

                var reopenedProfile3 = HistoryArchiveJsonConverter.ReadFileArchive(profile3Index, options, profile3Dir);
                var loadedProfile3 = reopenedProfile3.MaterializeRun("shared-run", true, true);
                Assert.NotNull(loadedProfile3);
                Assert.Single(loadedProfile3!.Combats);
                Assert.Equal("shared-combat", loadedProfile3.Combats[0].CombatId);
                Assert.Single(Directory.EnumerateFiles(profile3Dir, "*.bin"));
            }
            finally
            {
                if (Directory.Exists(profile1Dir))
                    Directory.Delete(profile1Dir, true);
                if (Directory.Exists(profile3Dir))
                    Directory.Delete(profile3Dir, true);
            }
        }

        [Fact]
        public void ApplyMutationDoesNotThrowWhenArchiveContainsDuplicateRunIds()
        {
            var first = Run("dup-run", DateTimeOffset.FromUnixTimeSeconds(1_700_000_000),
                Combat("dup-run", "c1", 1));
            var second = Run("dup-run", DateTimeOffset.FromUnixTimeSeconds(1_700_000_100),
                Combat("dup-run", "c2", 2));
            var archive = new HistoryArchive { Runs = [first, second] };

            var next = Run("new-run", DateTimeOffset.FromUnixTimeSeconds(1_700_000_200),
                Combat("new-run", "c3", 1));
            archive.ApplyMutation(target => target.Runs.Add(next));

            Assert.Contains(archive.Runs, run => run.RunId == "new-run");
        }

        [Fact]
        public void TrimToCombatLimitProtectsJustSavedOlderRunAndTrimsLeastRecentlyActiveRunsFirst()
        {
            var olderStartedJustFinished = Run(
                "resumed-old-run",
                DateTimeOffset.FromUnixTimeSeconds(1_700_000_000),
                Combat("resumed-old-run", "old-1", 1),
                Combat("resumed-old-run", "old-2", 2),
                Combat("resumed-old-run", "old-3", 3)) with
            {
                EndedAtUtc = DateTimeOffset.FromUnixTimeSeconds(1_700_900_000),
            };
            var middleRun = Run(
                "middle-run",
                DateTimeOffset.FromUnixTimeSeconds(1_700_100_000),
                Enumerable.Range(1, 10)
                    .Select(index => Combat("middle-run", $"mid-{index}", index))
                    .ToArray());

            var runs = new List<RunSnapshot> { olderStartedJustFinished, middleRun };
            var trim = MetricsRepository.TrimToCombatLimit(runs, 10, olderStartedJustFinished.RunId);

            Assert.Equal(3, trim.RemovedCombats);
            var preserved = Assert.Single(runs, run => run.RunId == "resumed-old-run");
            Assert.Equal(3, preserved.Combats.Count);
            var trimmedMiddle = Assert.Single(runs, run => run.RunId == "middle-run");
            Assert.Equal(7, trimmedMiddle.Combats.Count);
        }

        private static RunSnapshot Run(string runId, DateTimeOffset startedAt, params CombatSnapshot[] combats)
        {
            return new(runId, startedAt, null, false, false, null, null, combats);
        }

        private static CombatSnapshot Combat(string runId, string combatId, int floor)
        {
            var startedAt = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000 + floor * 60);
            return new(
                runId,
                combatId,
                0,
                floor,
                $"encounter-{floor}",
                $"Encounter {floor}",
                startedAt,
                startedAt.AddMinutes(1),
                true,
                1,
                [
                    new(
                        "player:1",
                        1,
                        "Player",
                        "ironclad",
                        new Dictionary<string, decimal> { [MetricIds.DamageDealt] = 25m },
                        new Dictionary<string, IReadOnlyList<SourceMetricSnapshot>>()),
                ],
                [],
                []);
        }
    }
}
