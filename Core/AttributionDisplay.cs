// SPDX-License-Identifier: MPL-2.0

using System.Runtime.CompilerServices;
using STS2RitsuMetrics.Api;

namespace STS2RitsuMetrics.Core
{
    internal static class AttributionDisplay
    {
        internal const string DirectPrefix = "view.direct.";
        internal const string ChildrenPrefix = "view.children.";
        internal const string ModeParameter = "linked_attribution";
        internal const string ComparisonPrefix = "view.comparison.";

        private static readonly string[] ComparisonMetrics =
        [
            MetricIds.DamageDealt, MetricIds.DamageContribution,
            MetricIds.EffectiveHpDamageDealt, MetricIds.Overkill, MetricIds.DamageAmplified,
        ];

        private static readonly ConditionalWeakTable<CombatSnapshot, CombatSnapshot> LinkedProjections = new();
        private static readonly ConditionalWeakTable<CombatSnapshot, CombatSnapshot> DirectProjections = new();

        private static readonly ConditionalWeakTable<PlayerMetricSnapshot,
                Dictionary<string, Dictionary<string, IReadOnlyList<SourceMetricSnapshot>>>>
            ChildrenIndexCache = new();

        internal static bool Includes(IReadOnlySet<string> metrics, string key) => metrics.Contains(key) ||
            key.StartsWith(DirectPrefix, StringComparison.Ordinal) && metrics.Contains(key[DirectPrefix.Length..]) ||
            key.StartsWith(ChildrenPrefix, StringComparison.Ordinal) && metrics.Contains(key[ChildrenPrefix.Length..]);

        internal static CombatSnapshot Project(CombatSnapshot snapshot, bool linked)
        {
            var table = linked ? LinkedProjections : DirectProjections;
            return table.GetValue(snapshot, linked ? ProjectLinkedSnapshot : ProjectDirectSnapshot);
        }

        private static CombatSnapshot ProjectLinkedSnapshot(CombatSnapshot snapshot)
        {
            return ProjectCore(snapshot, true);
        }

        private static CombatSnapshot ProjectDirectSnapshot(CombatSnapshot snapshot)
        {
            return ProjectCore(snapshot, false);
        }

        private static CombatSnapshot ProjectCore(CombatSnapshot snapshot, bool linked)
        {
            PlayerMetricSnapshot[]? projectedPlayers = null;
            for (var index = 0; index < snapshot.Players.Count; index++)
            {
                var current = snapshot.Players[index];
                var projected = Project(current, linked);
                if (ReferenceEquals(projected, current) && projectedPlayers == null)
                    continue;
                projectedPlayers ??= snapshot.Players.ToArray();
                projectedPlayers[index] = projected;
            }

            IReadOnlyList<MetricObservation> projectedEvents = snapshot.Events;
            if (!linked && snapshot.Events.Count > 0)
            {
                MetricObservation[]? events = null;
                for (var index = 0; index < snapshot.Events.Count; index++)
                {
                    var observation = snapshot.Events[index];
                    if (!observation.Tags.TryGetValue("view.direct.key", out var key))
                        continue;
                    var kind = Enum.TryParse<AnalyticsSourceKind>(
                        observation.Tags.GetValueOrDefault("view.direct.kind"),
                        out var parsedKind)
                        ? parsedKind
                        : AnalyticsSourceKind.Unknown;
                    events ??= snapshot.Events.ToArray();
                    events[index] = observation with
                    {
                        Source = new(key, kind,
                            observation.Tags.GetValueOrDefault("view.direct.model", string.Empty),
                            observation.Tags.GetValueOrDefault("view.direct.name", key)),
                    };
                }

                if (events != null)
                    projectedEvents = events;
            }

            return projectedPlayers == null && ReferenceEquals(projectedEvents, snapshot.Events)
                ? snapshot
                : snapshot with
                {
                    Players = projectedPlayers ?? snapshot.Players,
                    Events = projectedEvents,
                };
        }

        internal static IReadOnlyDictionary<string, string> Tags(IReadOnlyDictionary<string, string> tags,
            SourceDescriptor direct, SourceDescriptor effect, string? detail = null)
        {
            var result = new Dictionary<string, string>(tags, StringComparer.Ordinal)
            {
                ["view.direct.key"] = direct.Key,
                ["view.direct.kind"] = direct.Kind.ToString(),
                ["view.direct.model"] = direct.ModelId,
                ["view.direct.name"] = direct.DisplayName,
                ["view.effect.key"] = effect.Key + (detail == null ? "" : "\u001f" + detail),
                ["view.effect.name"] = detail == null ? effect.DisplayName : $"{effect.DisplayName} → {detail}",
            };
            return result;
        }

        internal static PlayerMetricSnapshot Project(PlayerMetricSnapshot player, bool linked)
        {
            Dictionary<string, IReadOnlyList<SourceMetricSnapshot>>? sources = null;
            foreach (var metric in ComparisonMetrics)
                if (!player.Sources.ContainsKey(ComparisonPrefix + metric))
                {
                    var key = metric is MetricIds.DamageDealt or MetricIds.EffectiveHpDamageDealt
                              && player.Sources.ContainsKey(DirectPrefix + metric)
                        ? DirectPrefix + metric
                        : metric;
                    if (player.Sources.TryGetValue(key, out var values))
                    {
                        sources ??= new(player.Sources, StringComparer.Ordinal);
                        sources[ComparisonPrefix + metric] = values;
                    }
                }

            if (!linked)
                foreach (var (key, value) in player.Sources)
                    if (key.StartsWith(DirectPrefix, StringComparison.Ordinal))
                    {
                        sources ??= new(player.Sources, StringComparer.Ordinal);
                        sources[key[DirectPrefix.Length..]] = value;
                    }

            return sources == null ? player : player with { Sources = sources };
        }

        internal static IReadOnlyList<SourceMetricSnapshot> Children(PlayerMetricSnapshot player, string metric,
            string source)
        {
            var byMetric = ChildrenIndexCache.GetValue(player, BuildChildrenIndex);
            if (byMetric.TryGetValue(metric, out var bySource) &&
                bySource.TryGetValue(source, out var children))
                return children;
            return [];
        }

        private static Dictionary<string, Dictionary<string, IReadOnlyList<SourceMetricSnapshot>>> BuildChildrenIndex(
            PlayerMetricSnapshot player)
        {
            var result = new Dictionary<string, Dictionary<string, IReadOnlyList<SourceMetricSnapshot>>>(
                StringComparer.Ordinal);
            foreach (var (key, values) in player.Sources)
            {
                if (!key.StartsWith(ChildrenPrefix, StringComparison.Ordinal) || values.Count == 0)
                    continue;
                var metric = key[ChildrenPrefix.Length..];
                var grouped = new Dictionary<string, List<SourceMetricSnapshot>>(StringComparer.Ordinal);
                foreach (var child in values)
                {
                    var separator = child.SourceKey.IndexOf('\u001f');
                    if (separator <= 0)
                        continue;
                    var parentKey = child.SourceKey[..separator];
                    if (!grouped.TryGetValue(parentKey, out var list))
                    {
                        list = [];
                        grouped[parentKey] = list;
                    }

                    list.Add(child);
                }

                var finalized = new Dictionary<string, IReadOnlyList<SourceMetricSnapshot>>(
                    grouped.Count, StringComparer.Ordinal);
                foreach (var (parentKey, list) in grouped)
                {
                    list.Sort(static (left, right) => right.Value.CompareTo(left.Value));
                    finalized[parentKey] = list;
                }

                result[metric] = finalized;
            }

            return result;
        }

        internal static bool Supports(string metric) => metric is MetricIds.DamageDealt or MetricIds.DamageContribution
            or
            MetricIds.EffectiveHpDamageDealt or MetricIds.EffectiveHpDamageContribution or MetricIds.DamageAmplified or
            MetricIds.BlockGained or MetricIds.BlockProvided or MetricIds.DefenseContribution
            or MetricIds.DamagePrevented or
            MetricIds.DamageMitigated or MetricIds.HealingContribution;
    }
}
