// SPDX-License-Identifier: MPL-2.0

using STS2RitsuMetrics.Api;

namespace STS2RitsuMetrics.Core
{
    internal static class HistoricalDamageCorrection
    {
        internal const int SummaryRevision = 1;

        private static bool IsOffensiveMetric(string metric) => metric is MetricIds.DamageDealt or
            MetricIds.DamageContribution or MetricIds.EffectiveHpDamageDealt or
            MetricIds.EffectiveHpDamageContribution;

        private static bool IsWuppy(SourceMetricSnapshot source) =>
            source.ModelId == "WUPPY" || source.SourceKey == "relic:WUPPY" ||
            source.SourceKey.StartsWith("relic:WUPPY\u001f", StringComparison.Ordinal);

        internal static PlayerMetricSnapshot Correct(PlayerMetricSnapshot player)
        {
            var invalid = player.Sources.Where(pair => IsOffensiveMetric(pair.Key))
                .Select(pair => (Metric: pair.Key, Sources: pair.Value.Where(IsWuppy).ToArray()))
                .Where(pair => pair.Sources.Length > 0).ToArray();
            if (invalid.Length == 0) return player;
            var totals = new Dictionary<string, decimal>(player.Totals, StringComparer.Ordinal);
            var sources =
                new Dictionary<string, IReadOnlyList<SourceMetricSnapshot>>(player.Sources, StringComparer.Ordinal);
            foreach (var (metric, entries) in invalid)
            {
                if (totals.TryGetValue(metric, out var total))
                    totals[metric] = total - entries.Sum(entry => entry.Value);
                sources[metric] = [.. sources[metric].Where(source => !IsWuppy(source))];
                foreach (var prefix in new[]
                         {
                             AttributionDisplay.DirectPrefix, AttributionDisplay.ChildrenPrefix,
                             AttributionDisplay.ComparisonPrefix,
                         })
                    if (sources.TryGetValue(prefix + metric, out var view))
                        sources[prefix + metric] = [.. view.Where(source => !IsWuppy(source))];
            }

            return player with { Totals = totals, Sources = sources };
        }

        internal static CombatSnapshot Correct(CombatSnapshot combat)
        {
            var players = combat.Players.Select(Correct).ToArray();
            if (!players.Where((player, index) => !ReferenceEquals(player, combat.Players[index])).Any())
                return combat;
            return combat with
            {
                Players = players,
                Events =
                [
                    .. combat.Events.Where(observation =>
                        !(IsOffensiveMetric(observation.MetricId) && observation.Source.ModelId == "WUPPY")),
                ],
                Timeline =
                [
                    .. (combat.Timeline ?? []).Where(item =>
                        !(item.Source?.ModelId == "WUPPY" && item.Target?.ModelId == "WUPPY" &&
                          item.Kind is CombatTimelineKind.HpLoss or CombatTimelineKind.Execution)),
                ],
            };
        }
    }
}
