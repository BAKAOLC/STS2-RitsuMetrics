// SPDX-License-Identifier: MPL-2.0

using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Core;
using STS2RitsuMetrics.Data.Models;
using System.Text.Json;

namespace STS2RitsuMetrics.Tests
{
    public sealed class HistoricalDamageCorrectionTests
    {
        [Fact]
        public void WuppyInitializationIsRemovedFromDamageWhileKeepingRealDamageAndDefense()
        {
            var player = Player();
            var corrected = HistoricalDamageCorrection.Correct(player);

            Assert.Equal(115m, corrected.Totals[MetricIds.DamageDealt]);
            Assert.Equal(104.333333333334m, corrected.Totals[MetricIds.DamageContribution]);
            Assert.Equal(85m, corrected.Totals[MetricIds.EffectiveHpDamageDealt]);
            Assert.Equal(74.333333333334m, corrected.Totals[MetricIds.EffectiveHpDamageContribution]);
            Assert.Equal(12m, corrected.Totals[MetricIds.SummonDamageTaken]);
            Assert.Single(corrected.Sources[MetricIds.SummonDamageTaken]);
            foreach (var (metric, sources) in corrected.Sources.Where(pair => pair.Key != MetricIds.SummonDamageTaken))
            {
                Assert.DoesNotContain(sources, source => source.ModelId == "WUPPY");
                Assert.Equal(corrected.Totals[metric], sources.Sum(source => source.Value));
            }

            Assert.Same(corrected, HistoricalDamageCorrection.Correct(corrected));
            Assert.Equal(122m, player.Totals[MetricIds.DamageDealt]);
        }

        [Fact]
        public void HistorySelectionCorrectsMetricsBeforeDiscardingEventDetails()
        {
            var combat = new CombatSnapshot("run", "combat", 1, 1, "encounter", "Encounter",
                DateTimeOffset.UnixEpoch, null, true, 1, [Player()], []);
            var archive = new HistoryArchive
            {
                Runs = [new("run", DateTimeOffset.UnixEpoch, null, true, false, null, null, [combat])],
            };
            var result = archive.MaterializeRun("run", false, false)!;

            Assert.Equal(115m, result.Combats.Single().Players.Single().Totals[MetricIds.DamageDealt]);
            Assert.Empty(result.Combats.Single().Events);
            Assert.Equal(122m, archive.Runs.Single().Combats.Single().Players.Single().Totals[MetricIds.DamageDealt]);
        }

        [Fact]
        public void CorrectedSummarySurvivesSavingAndReopeningOriginalCombat()
        {
            var combat = new CombatSnapshot("run", "combat", 1, 1, "encounter", "Encounter",
                DateTimeOffset.UnixEpoch, null, true, 1, [Player()], []);
            var archive = new HistoryArchive
            {
                Runs = [new("run", DateTimeOffset.UnixEpoch, null, true, false, null, null, [combat])],
            };
            Assert.Equal(115m, archive.MaterializeRunSummary("run")!.Combats.Single().Players.Single()
                .Totals[MetricIds.DamageDealt]);

            var directory = Path.Combine(Path.GetTempPath(), nameof(HistoricalDamageCorrectionTests));
            Directory.CreateDirectory(directory);
            try
            {
                var options = new JsonSerializerOptions();
                var persistence = archive.CreatePersistenceSnapshot();
                HistoryArchiveJsonConverter.PrepareForWrite(persistence, options, directory);
                var reopened = HistoryArchiveJsonConverter.ReadFileArchive(
                    JsonSerializer.Serialize(persistence, options), options, directory);

                Assert.Equal(115m, reopened.Runs.Single().Combats.Single().Players.Single()
                    .Totals[MetricIds.DamageDealt]);
                Assert.Equal(104.333333333334m, reopened.MaterializeRun("run", true, true)!
                    .Combats.Single().Players.Single().Totals[MetricIds.DamageContribution]);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        private static PlayerMetricSnapshot Player()
        {
            var values = new Dictionary<string, decimal>
            {
                [MetricIds.DamageDealt] = 115m,
                [MetricIds.DamageContribution] = 104.333333333334m,
                [MetricIds.EffectiveHpDamageDealt] = 85m,
                [MetricIds.EffectiveHpDamageContribution] = 74.333333333334m,
            };
            var sources = values.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<SourceMetricSnapshot>)
            [
                new("card:attack", AnalyticsSourceKind.Card, "ATTACK", "Attack", pair.Value, 1),
                new("relic:WUPPY", AnalyticsSourceKind.Relic, "WUPPY", "Wuppy", 7m, 1),
            ]);
            var totals = values.ToDictionary(pair => pair.Key, pair => pair.Value + 7m);
            totals[MetricIds.SummonDamageTaken] = 12m;
            sources[MetricIds.SummonDamageTaken] =
                [new("relic:WUPPY", AnalyticsSourceKind.Relic, "WUPPY", "Wuppy", 12m, 1)];
            return new("player", 1, "Player", "FOOL", totals, sources);
        }
    }
}
