// SPDX-License-Identifier: MPL-2.0

using System.Text.Json;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Core;
using STS2RitsuMetrics.Data.Models;

namespace STS2RitsuMetrics.Tests
{
    public sealed class RunModeResolverTests
    {
        private static readonly Dictionary<string, string> ZhsLocalization = new(StringComparer.Ordinal)
        {
            ["analysis.runMode.standard"] = "标准",
            ["analysis.runMode.multiplayer"] = "多人",
            ["analysis.runMode.daily"] = "每日挑战",
            ["analysis.runMode.dread"] = "恐惧",
            ["analysis.runMode.blitz"] = "极速",
            ["analysis.runMode.custom"] = "自定义",
            ["analysis.runMode.unknown"] = "未知",
        };

        [Fact]
        public void ExplicitModeNameResolvesDreadAndBlitzAcrossAllGameVersions()
        {
            var dread = Run(
                identity: Identity(3, 10, gameModeName: "Dread", isCustomGame: false, gameVersion: "v0.114.0"));
            var blitz = Run(
                identity: Identity(4, 5, gameModeName: "Blitz", isCustomGame: false, gameVersion: "0.114.0"));
            var customDread = Run(
                isMultiplayer: true,
                identity: Identity(3, 10, ["DRAFT"], "Dread", true, "v0.115.0-rc.3", "private-beta", "f14513b9",
                    "0.1.45"));

            Assert.Equal("Dread", RunModeResolver.FormatDisplay(dread, FallbackLocalize, Resolve0107));
            Assert.Equal("恐惧", RunModeResolver.FormatDisplay(dread, ZhsLocalize, Resolve0107));
            Assert.Equal("v0.114.0", RunModeResolver.FormatGameVersion(dread));
            Assert.Equal("v0.114.0", RunModeResolver.FormatGameVersion(blitz));
            Assert.Contains("Dread", RunModeResolver.SearchTokens(dread, Resolve0107));
            Assert.Contains("0.114.0", RunModeResolver.SearchTokens(dread, Resolve0107));
            Assert.Contains("v0.114.0", RunModeResolver.SearchTokens(dread, Resolve0107));

            Assert.Equal("Blitz", RunModeResolver.FormatDisplay(blitz, FallbackLocalize, Resolve0107));
            Assert.Equal("极速", RunModeResolver.FormatDisplay(blitz, ZhsLocalize, Resolve0107));

            Assert.Equal("Multiplayer · Dread · Custom",
                RunModeResolver.FormatDisplay(customDread, FallbackLocalize, Resolve0107));
            Assert.Equal("多人 · 恐惧 · 自定义",
                RunModeResolver.FormatDisplay(customDread, ZhsLocalize, Resolve0107));
            var tokens = RunModeResolver.SearchTokens(customDread, Resolve0107);
            Assert.Contains("Multiplayer", tokens);
            Assert.Contains("Dread", tokens);
            Assert.Contains("Custom", tokens);
            Assert.Contains("v0.115.0-rc.3", tokens);
            Assert.Contains("0.115.0-rc.3", tokens);
            Assert.Contains("private-beta", tokens);
            Assert.Contains("f14513b9", tokens);
            Assert.Contains("0.1.45", tokens);
            Assert.Contains("SEED123", tokens);
        }

        [Fact]
        public void RecordedGameVersionDisambiguatesEnumValuesRegardlessOfRuntimeVersion()
        {
            var custom0107 = Run(identity: Identity(3, 10, gameVersion: "v0.107.1"));
            var dreadRc5 = Run(identity: Identity(4, 10, gameVersion: "v0.113.0-rc.5"));
            var blitzRc5 = Run(identity: Identity(5, 0, gameVersion: "v0.113.0-rc.7"));
            var dreadRc8 = Run(identity: Identity(3, 10, gameVersion: "v0.113.0-rc.8"));
            var dread0114 = Run(identity: Identity(3, 10, gameVersion: "v0.114.0"));
            var blitz0114 = Run(identity: Identity(4, 0, gameVersion: "v0.114.0"));

            Assert.Equal("Custom", RunModeResolver.FormatDisplay(custom0107, FallbackLocalize, Resolve0113));
            Assert.Equal("Dread", RunModeResolver.FormatDisplay(dreadRc5, FallbackLocalize, Resolve0113));
            Assert.Equal("Blitz", RunModeResolver.FormatDisplay(blitzRc5, FallbackLocalize, Resolve0113));
            Assert.Equal("Dread", RunModeResolver.FormatDisplay(dreadRc8, FallbackLocalize, Resolve0107));
            Assert.Equal("Dread", RunModeResolver.FormatDisplay(dread0114, FallbackLocalize, Resolve0107));
            Assert.Equal("Blitz", RunModeResolver.FormatDisplay(blitz0114, FallbackLocalize, Resolve0107));
        }

        [Fact]
        public void LegacyHistoryRecordWithModeThreeResolvesAsDreadOn0113AndLater()
        {
            var legacyDread = Run(identity: Identity(3, 10));
            var legacyMultiplayerDread = Run(isMultiplayer: true, identity: Identity(3, 10));
            var legacyBlitz = Run(identity: Identity(4, 2));

            Assert.Equal("Dread", RunModeResolver.FormatDisplay(legacyDread, FallbackLocalize, Resolve0113));
            Assert.Equal("恐惧", RunModeResolver.FormatDisplay(legacyDread, ZhsLocalize, Resolve0113));
            Assert.Equal("Multiplayer · Dread",
                RunModeResolver.FormatDisplay(legacyMultiplayerDread, FallbackLocalize, Resolve0113));
            Assert.Equal("多人 · 恐惧",
                RunModeResolver.FormatDisplay(legacyMultiplayerDread, ZhsLocalize, Resolve0113));
            Assert.Equal("Blitz", RunModeResolver.FormatDisplay(legacyBlitz, FallbackLocalize, Resolve0113));
            Assert.Equal("极速", RunModeResolver.FormatDisplay(legacyBlitz, ZhsLocalize, Resolve0113));
        }

        [Fact]
        public void LegacyHistoryRecordWithModeThreeResolvesAsCustomOn0107AndForNonAscension10ModifiedRuns()
        {
            var pre0113Custom = Run(identity: Identity(3, 0, ["DRAFT"]));
            var pre0113SeedOnlyCustom = Run(identity: Identity(3, 0));

            Assert.Equal("Custom", RunModeResolver.FormatDisplay(pre0113Custom, FallbackLocalize, Resolve0107));
            Assert.Equal("自定义", RunModeResolver.FormatDisplay(pre0113Custom, ZhsLocalize, Resolve0107));
            Assert.Equal("Custom", RunModeResolver.FormatDisplay(pre0113SeedOnlyCustom, FallbackLocalize, Resolve0107));

            // Even when opened on 0.113+, a legacy mode-3 record with modifiers at ascension != 10
            // cannot be Dread and remains classified as Custom.
            Assert.Equal("Custom", RunModeResolver.FormatDisplay(pre0113Custom, FallbackLocalize, Resolve0113));
            Assert.Equal("自定义", RunModeResolver.FormatDisplay(pre0113Custom, ZhsLocalize, Resolve0113));
        }

        [Fact]
        public void StandardCustomDailyAndMultiplayerModesFormatConcisely()
        {
            var standard = Run(identity: Identity(1, 0, gameModeName: "Standard", isCustomGame: false));
            var customStandard = Run(identity: Identity(1, 0, ["DRAFT"], "Standard", true));
            var legacyCustomStandard = Run(identity: Identity(1, 0, ["DRAFT"]));
            var multiplayerStandard = Run(isMultiplayer: true,
                identity: Identity(1, 0, gameModeName: "Standard", isCustomGame: false));
            var multiplayerDaily = Run(isMultiplayer: true, isDaily: true,
                identity: Identity(2, 0, ["DRAFT"], "Daily", false));
            var legacyNoIdentity = Run();

            Assert.Equal("Standard", RunModeResolver.FormatDisplay(standard, FallbackLocalize, Resolve0113));
            Assert.Equal("Custom", RunModeResolver.FormatDisplay(customStandard, FallbackLocalize, Resolve0113));
            Assert.Equal("Custom", RunModeResolver.FormatDisplay(legacyCustomStandard, FallbackLocalize, Resolve0113));
            Assert.Equal("Multiplayer", RunModeResolver.FormatDisplay(multiplayerStandard, FallbackLocalize, Resolve0113));
            Assert.Equal("Multiplayer · Daily",
                RunModeResolver.FormatDisplay(multiplayerDaily, FallbackLocalize, Resolve0113));
            Assert.Equal("Standard", RunModeResolver.FormatDisplay(legacyNoIdentity, FallbackLocalize, Resolve0113));
        }

        [Fact]
        public void UnknownFutureOrModdedModeNameIsPreservedInsteadOfStandard()
        {
            var modded = Run(isMultiplayer: true,
                identity: Identity(99, 0, gameModeName: "Chaos", isCustomGame: false));

            Assert.Equal("Multiplayer · Chaos", RunModeResolver.FormatDisplay(modded, FallbackLocalize, Resolve0113));
            Assert.Contains("Multiplayer Chaos", RunModeResolver.SearchTokens(modded, Resolve0113));
        }

        [Fact]
        public void UnknownOrMissingModeAndVersionFieldsAreOmitted()
        {
            var unknownSingle = Run(identity: Identity(99, 0, gameVersion: "NON-RELEASE-VERSION"));
            var unknownMultiplayer = Run(isMultiplayer: true, identity: Identity(99, 0, gameVersion: "unknown"));
            var missingVersion = Run(identity: Identity(3, 10, gameModeName: "Dread", gameVersion: null));

            Assert.Equal(string.Empty, RunModeResolver.FormatDisplay(unknownSingle, FallbackLocalize, Resolve0113));
            Assert.Equal("Multiplayer", RunModeResolver.FormatDisplay(unknownMultiplayer, FallbackLocalize, Resolve0113));
            Assert.Null(RunModeResolver.FormatGameVersion(unknownSingle));
            Assert.Null(RunModeResolver.FormatGameVersion(unknownMultiplayer));
            Assert.Null(RunModeResolver.FormatGameVersion(missingVersion));
            Assert.DoesNotContain("Unknown", RunModeResolver.SearchTokens(unknownSingle, Resolve0113));
            Assert.DoesNotContain("NON-RELEASE-VERSION", RunModeResolver.SearchTokens(unknownSingle, Resolve0113));
        }

        [Fact]
        public void FileArchiveRoundTripsModeAndVersionMetadata()
        {
            var run = Run(
                isMultiplayer: true,
                identity: Identity(3, 10, ["DRAFT"], "Dread", true, "v0.114.0", "v0.114.0", "a7b9a9c0", "0.1.45"));
            var archive = new HistoryArchive { Runs = [run] };
            var options = new JsonSerializerOptions
            {
                Converters = { new HistoryArchiveJsonConverter() },
            };
            var directory = Path.Combine(Path.GetTempPath(), $"ritsumetrics-mode-test-{Guid.NewGuid():N}");
            try
            {
                HistoryArchiveJsonConverter.PrepareForWrite(archive, options, directory);
                string indexJson;
                using (HistoryArchiveJsonConverter.BeginWriteScope(directory))
                {
                    indexJson = JsonSerializer.Serialize(archive, options);
                }

                var reopened = HistoryArchiveJsonConverter.ReadFileArchive(indexJson, options, directory);
                var restored = Assert.Single(reopened.Runs);

                Assert.NotNull(restored.Identity);
                Assert.Equal(3, restored.Identity!.GameMode);
                Assert.Equal("Dread", restored.Identity.GameModeName);
                Assert.True(restored.Identity.IsCustomGame);
                Assert.Equal("v0.114.0", restored.Identity.GameVersion);
                Assert.Equal("v0.114.0", restored.Identity.GameBranch);
                Assert.Equal("a7b9a9c0", restored.Identity.GameCommit);
                Assert.Equal("0.1.45", restored.Identity.ModVersion);
                Assert.Equal("多人 · 恐惧 · 自定义",
                    RunModeResolver.FormatDisplay(restored, ZhsLocalize, Resolve0107));
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static string? Resolve0107(int value)
        {
            return value switch
            {
                1 => "Standard",
                2 => "Daily",
                3 => "Custom",
                _ => null,
            };
        }

        private static string? Resolve0113(int value)
        {
            return value switch
            {
                1 => "Standard",
                2 => "Daily",
                3 => "Dread",
                4 => "Blitz",
                _ => null,
            };
        }

        private static string FallbackLocalize(string _, string fallback)
        {
            return fallback;
        }

        private static string ZhsLocalize(string key, string fallback)
        {
            return ZhsLocalization.GetValueOrDefault(key, fallback);
        }

        private static RunSnapshot Run(
            bool isMultiplayer = false,
            bool isDaily = false,
            RunIdentitySnapshot? identity = null)
        {
            return new(
                "run-1",
                DateTimeOffset.FromUnixTimeSeconds(1_700_000_000),
                null,
                isMultiplayer,
                isDaily,
                null,
                null,
                [])
            {
                Identity = identity,
            };
        }

        private static RunIdentitySnapshot Identity(
            int gameMode,
            int ascension = 0,
            IReadOnlyList<string>? modifierIds = null,
            string? gameModeName = null,
            bool? isCustomGame = null,
            string? gameVersion = null,
            string? gameBranch = null,
            string? gameCommit = null,
            string? modVersion = null)
        {
            return new(
                1_700_000_000,
                "SEED123",
                gameMode,
                ascension,
                null,
                [new(1, "ironclad")],
                modifierIds ?? [])
            {
                GameModeName = gameModeName,
                IsCustomGame = isCustomGame,
                GameVersion = gameVersion,
                GameBranch = gameBranch,
                GameCommit = gameCommit,
                ModVersion = modVersion,
            };
        }
    }
}
