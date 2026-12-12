// SPDX-License-Identifier: MPL-2.0

using System.Reflection;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Capture;
using STS2RitsuMetrics.Core;
using STS2RitsuMetrics.Ui;

namespace STS2RitsuMetrics.Tests
{
    [Collection(CaptureBridgeTestCollection.Name)]
    public sealed class PostLoadAndThemeTests
    {
        [Theory]
        [InlineData(null, "ritsumetrics")]
        [InlineData("", "ritsumetrics")]
        [InlineData("   ", "ritsumetrics")]
        [InlineData("ritsumetrics.compact", "ritsumetrics")]
        [InlineData("ritsumetrics.dark", "ritsumetrics-slate")]
        [InlineData("ritsumetrics.glass", "ritsumetrics-glass")]
        [InlineData("ritsumetrics.rounded", "ritsumetrics-rounded")]
        [InlineData("follow-shell", "follow-shell")]
        [InlineData("global:amethyst", "global:amethyst")]
        [InlineData("RitsuMetrics-Ember", "ritsumetrics-ember")]
        public void MigrateLegacyStyleIdMapsKnownLegacyAndModernIds(string? input, string expected)
        {
            Assert.Equal(expected, RitsuMetricsThemeRuntime.MigrateLegacyStyleId(input));
        }

        [Theory]
        [InlineData("ritsumetrics.compact", "ritsumetrics")]
        [InlineData("ritsumetrics.dark", "ritsumetrics-slate")]
        [InlineData("ritsumetrics.glass", "ritsumetrics-glass")]
        [InlineData("Vendor.CustomStyle", "Vendor.CustomStyle")]
        public void MigrateWindowStyleIdPreservesThirdPartyStyleCasing(string input, string expected)
        {
            Assert.Equal(expected, RitsuMetricsThemeRuntime.MigrateWindowStyleId(input));
        }

        [Fact]
        public void AttributionDisplayProjectCachesSnapshotReferenceAndIndexesChildren()
        {
            var children = new List<SourceMetricSnapshot>
            {
                new("card:strike\u001fpower:strength", AnalyticsSourceKind.Card, "strike", "Strike → Strength", 3m, 1),
                new("card:strike\u001fpower:vulnerable", AnalyticsSourceKind.Card, "strike", "Strike → Vulnerable", 9m, 1),
                new("card:bash\u001fpower:vulnerable", AnalyticsSourceKind.Card, "bash", "Bash → Vulnerable", 4m, 1),
            };
            var player = new PlayerMetricSnapshot(
                "player:1",
                1UL,
                "IRONCLAD",
                "Ironclad",
                new Dictionary<string, decimal>(StringComparer.Ordinal) { [MetricIds.DamageDealt] = 12m },
                new Dictionary<string, IReadOnlyList<SourceMetricSnapshot>>(StringComparer.Ordinal)
                {
                    [MetricIds.DamageDealt] =
                    [
                        new("card:strike", AnalyticsSourceKind.Card, "strike", "Strike", 12m, 1),
                    ],
                    [AttributionDisplay.ChildrenPrefix + MetricIds.DamageDealt] = children,
                });
            var snapshot = new CombatSnapshot(
                "run-1",
                "combat-1",
                0,
                1,
                "encounter-1",
                "Jaw Worm",
                DateTimeOffset.UtcNow,
                null,
                false,
                1,
                [player],
                [],
                []);

            var firstLinked = AttributionDisplay.Project(snapshot, true);
            var secondLinked = AttributionDisplay.Project(snapshot, true);
            var firstDirect = AttributionDisplay.Project(snapshot, false);
            var secondDirect = AttributionDisplay.Project(snapshot, false);

            Assert.Same(firstLinked, secondLinked);
            Assert.Same(firstDirect, secondDirect);

            var strikeChildren = AttributionDisplay.Children(firstLinked.Players[0], MetricIds.DamageDealt, "card:strike");
            Assert.Equal(2, strikeChildren.Count);
            Assert.Equal(9m, strikeChildren[0].Value);
            Assert.Equal(3m, strikeChildren[1].Value);
            Assert.Empty(AttributionDisplay.Children(firstLinked.Players[0], MetricIds.DamageDealt, "card:missing"));
        }

        [Fact]
        public void LocalizedSnapshotResolverPreservesDamageProvidersReferenceWhenUnchanged()
        {
            var contributor = new EntityDescriptor("player:1", AnalyticsEntityKind.Player, 1UL, "IRONCLAD", "Ironclad");
            var source = new SourceDescriptor("card:strike", AnalyticsSourceKind.Card, "strike", "Strike");
            var provider = new DamageAttributionShare(contributor, source, 1m, 6m, AttributionConfidence.Exact);
            var contribution = new DamageContribution(
                source,
                DamageContributionStage.Base,
                6m,
                6m,
                6m,
                6m,
                null,
                AttributionConfidence.Exact)
            {
                Providers = [provider],
            };
            var damage = new DamageBreakdown(6m, 6m, 0m, 6m, 0m, 6m, "Move", [contribution], [provider]);
            var timelineEvent = new CombatTimelineEvent(
                1L,
                "evt-1",
                null,
                "run-1",
                "combat-1",
                DateTimeOffset.UtcNow,
                1,
                1,
                TimelineTurnSide.Player,
                false,
                CombatTimelineKind.Damage,
                TimelineEventPhase.Completed,
                "damage",
                "Strike",
                contributor,
                contributor,
                source,
                6m,
                new Dictionary<string, string>(StringComparer.Ordinal),
                damage);
            var snapshot = new CombatSnapshot(
                "run-1",
                "combat-1",
                0,
                1,
                string.Empty,
                "Unknown Encounter",
                DateTimeOffset.UtcNow,
                null,
                false,
                1,
                [],
                [],
                [timelineEvent]);

            var resolved = LocalizedSnapshotResolver.Resolve(snapshot, localizePlayers: false);
            Assert.Same(snapshot, resolved);
            Assert.NotNull(resolved);
            var resolvedDamage = resolved.Timeline[0].Damage;
            Assert.NotNull(resolvedDamage);
            Assert.Same(contribution.Providers, resolvedDamage.Contributions[0].Providers);
        }

        [Fact]
        public void MetricsChangeMergePreservesEventMetricIds()
        {
            var eventChange = new MetricsChange(MetricsChangeKind.Events, MetricIds.DamageDealt);
            var timelineChange = new MetricsChange(MetricsChangeKind.Timeline);
            var merged = timelineChange.Merge(eventChange);

            Assert.True(merged.Kind.HasFlag(MetricsChangeKind.Events));
            Assert.True(merged.Kind.HasFlag(MetricsChangeKind.Timeline));
            Assert.NotNull(merged.MetricIds);
            Assert.Contains(MetricIds.DamageDealt, merged.MetricIds);

            var secondEvent = new MetricsChange(MetricsChangeKind.Events, MetricIds.BlockGained);
            var combined = merged.Merge(secondEvent);
            Assert.NotNull(combined.MetricIds);
            Assert.Contains(MetricIds.DamageDealt, combined.MetricIds);
            Assert.Contains(MetricIds.BlockGained, combined.MetricIds);
        }

        [Fact]
        public void CausalScopeRuntimeBlocksReentrantSameModelHook()
        {
            var previousActive = CaptureBridge.IsCombatActive;
            try
            {
                CaptureBridge.IsCombatActive = () => true;
                var model = new DummyModel();
                var source = new SourceDescriptor("power:dummy", AnalyticsSourceKind.Power, "dummy", "Dummy");

                var outer = CausalScopeRuntime.EnterModel(model, "AfterDamageGiven", source);
                Assert.NotNull(outer);

                var reentrant = CausalScopeRuntime.EnterModel(model, "AfterDamageGiven", source);
                Assert.Null(reentrant);

                var nestedDifferentHook = CausalScopeRuntime.EnterModel(model, "AfterCardPlayed", source);
                Assert.NotNull(nestedDifferentHook);

                CausalScopeRuntime.Restore(nestedDifferentHook);
                CausalScopeRuntime.Restore(outer);

                var afterRestore = CausalScopeRuntime.EnterModel(model, "AfterDamageGiven", source);
                Assert.NotNull(afterRestore);
                CausalScopeRuntime.Restore(afterRestore);
            }
            finally
            {
                CaptureBridge.IsCombatActive = previousActive;
            }
        }

        [Fact]
        public void DamageCaptureHubPreventsReentrantBaseOverrideDoubleCounting()
        {
            var previousActive = CaptureBridge.IsCombatActive;
            try
            {
                CaptureBridge.IsCombatActive = () => true;
                var model = new DummyModel();
                var dummyRequestMethod = typeof(PostLoadAndThemeTests).GetMethod(
                    nameof(DummyDamageRequest), BindingFlags.NonPublic | BindingFlags.Static)!;
                var dummyCalcMethod = typeof(PostLoadAndThemeTests).GetMethod(
                    nameof(DummyDamageCalc), BindingFlags.NonPublic | BindingFlags.Static)!;
                var dummyModifierMethod = typeof(DummyModel).GetMethod(
                    nameof(DummyModel.ModifyDamageAdditive),
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)!;

                var reqState = DamageCaptureHub.BeginRequest(dummyRequestMethod, [10m]);
                var calcState = DamageCaptureHub.BeginCalculation(dummyCalcMethod, [10m]);
                Assert.NotNull(reqState);
                Assert.NotNull(calcState);

                var outerMod = DamageCaptureHub.BeginModifier(model, dummyModifierMethod);
                Assert.NotNull(outerMod);

                // Simulates Derived.ModifyDamageAdditive calling base.ModifyDamageAdditive on the same instance.
                var innerBaseMod = DamageCaptureHub.BeginModifier(model, dummyModifierMethod);
                Assert.Null(innerBaseMod);

                var source = new SourceDescriptor("power:dummy", AnalyticsSourceKind.Power, "dummy", "Dummy");
                DamageCaptureHub.CompleteModifier(outerMod, 5m, source);
                Assert.Single(calcState!.Calculation.Modifiers);
                Assert.Equal(5m, calcState.Calculation.Modifiers[0].RawContribution);

                // Verify release on skipped/aborted modifier allows subsequent calls on the same model.
                var abortedMod = DamageCaptureHub.BeginModifier(model, dummyModifierMethod);
                Assert.NotNull(abortedMod);
                DamageCaptureHub.ReleaseModifier(abortedMod);

                var nextMod = DamageCaptureHub.BeginModifier(model, dummyModifierMethod);
                Assert.NotNull(nextMod);
                DamageCaptureHub.ReleaseModifier(nextMod);

                DamageCaptureHub.RestoreCalculation(calcState);
                DamageCaptureHub.RestoreRequest(reqState);
            }
            finally
            {
                CaptureBridge.IsCombatActive = previousActive;
            }
        }

        private static void DummyDamageRequest(decimal amount)
        {
        }

        private static void DummyDamageCalc(decimal damage)
        {
        }

        private sealed class DummyModel : AbstractModel
        {
            public override bool ShouldReceiveCombatHooks => true;

            public decimal ModifyDamageAdditive()
            {
                return 5m;
            }
        }
    }
}
