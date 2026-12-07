// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuMetrics.Api;

namespace STS2RitsuMetrics.Core
{
    internal enum ResolvedRunGameMode
    {
        Unknown,
        Standard,
        Daily,
        Dread,
        Blitz,
        Custom,
    }

    internal readonly record struct ResolvedRunMode(
        ResolvedRunGameMode GameMode,
        bool IsMultiplayer,
        bool IsCustom,
        string? ModeName = null);

    internal static class RunModeResolver
    {
        private const int DreadAscensionLevel = 10;
        private static readonly ParsedGameVersion DreadAddedVersion = new(0, 113, 0, false, 5);
        private static readonly ParsedGameVersion CustomSplitVersion = new(0, 113, 0, false, 8);

        internal static string? ResolveRuntimeGameModeName(int gameModeValue)
        {
            try
            {
                var name = Enum.GetName(typeof(GameMode), gameModeValue);
                return string.IsNullOrWhiteSpace(name) ||
                       string.Equals(name, "None", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : name;
            }
            catch
            {
                return null;
            }
        }

        internal static ResolvedRunMode Resolve(
            RunSnapshot run,
            Func<int, string?>? runtimeGameModeNameResolver = null)
        {
            ArgumentNullException.ThrowIfNull(run);
            var identity = run.Identity;
            if (identity == null)
                return new(
                    run.IsDaily ? ResolvedRunGameMode.Daily : ResolvedRunGameMode.Standard,
                    run.IsMultiplayer,
                    false);

            var hasModifiers = identity.ModifierIds.Count > 0;
            if (!string.IsNullOrWhiteSpace(identity.GameModeName))
            {
                var trimmedName = identity.GameModeName.Trim();
                if (!string.Equals(trimmedName, "None", StringComparison.OrdinalIgnoreCase))
                {
                    var namedMode = ParseModeName(trimmedName);
                    if (namedMode == ResolvedRunGameMode.Custom)
                        return new(ResolvedRunGameMode.Custom, run.IsMultiplayer, true);

                    var custom = identity.IsCustomGame ?? false;
                    return namedMode != ResolvedRunGameMode.Unknown
                        ? new(namedMode, run.IsMultiplayer, custom)
                        : new(ResolvedRunGameMode.Unknown, run.IsMultiplayer, custom, trimmedName);
                }
            }

            if (run.IsDaily || identity.GameMode == 2)
                return new(ResolvedRunGameMode.Daily, run.IsMultiplayer, identity.IsCustomGame ?? false);

            if (identity.GameMode is 0 or 1)
                return new(ResolvedRunGameMode.Standard, run.IsMultiplayer,
                    identity.IsCustomGame ?? hasModifiers);

            if (TryResolveModeFromGameVersion(identity.GameVersion, identity.GameMode, out var versionedMode))
                return versionedMode == ResolvedRunGameMode.Custom
                    ? new(ResolvedRunGameMode.Custom, run.IsMultiplayer, true)
                    : new(versionedMode, run.IsMultiplayer, identity.IsCustomGame ?? hasModifiers);

            var runtimeName = (runtimeGameModeNameResolver ?? ResolveRuntimeGameModeName)(identity.GameMode);
            if (!string.IsNullOrWhiteSpace(runtimeName) &&
                !string.Equals(runtimeName, "None", StringComparison.OrdinalIgnoreCase))
            {
                var parsed = ParseModeName(runtimeName);
                if (parsed == ResolvedRunGameMode.Custom)
                    return new(ResolvedRunGameMode.Custom, run.IsMultiplayer, true);

                // Legacy pre-0.113.0-rc.8 history stored Custom as integer 3, which later became Dread.
                // Dread runs always run at ascension 10, so a legacy mode-3 record with modifiers at any
                // other ascension level cannot be Dread.
                if (parsed == ResolvedRunGameMode.Dread &&
                    identity.GameMode == 3 &&
                    identity.IsCustomGame == null &&
                    hasModifiers &&
                    identity.AscensionLevel != DreadAscensionLevel)
                    return new(ResolvedRunGameMode.Custom, run.IsMultiplayer, true);

                var custom = identity.IsCustomGame ?? hasModifiers;
                return parsed != ResolvedRunGameMode.Unknown
                    ? new(parsed, run.IsMultiplayer, custom)
                    : new(ResolvedRunGameMode.Unknown, run.IsMultiplayer, custom, runtimeName.Trim());
            }

            var inferredCustom = identity.IsCustomGame ?? hasModifiers;
            return identity.GameMode switch
            {
                4 => new(ResolvedRunGameMode.Blitz, run.IsMultiplayer, inferredCustom),
                5 => new(ResolvedRunGameMode.Blitz, run.IsMultiplayer, inferredCustom),
                _ => new(ResolvedRunGameMode.Unknown, run.IsMultiplayer, inferredCustom),
            };
        }

        internal static string FormatDisplay(
            RunSnapshot run,
            Func<string, string, string> localize,
            Func<int, string?>? runtimeGameModeNameResolver = null)
        {
            ArgumentNullException.ThrowIfNull(localize);
            var resolved = Resolve(run, runtimeGameModeNameResolver);
            var parts = new List<string>(3);
            if (resolved.IsMultiplayer)
                parts.Add(localize("analysis.runMode.multiplayer", "Multiplayer"));

            switch (resolved.GameMode)
            {
                case ResolvedRunGameMode.Standard:
                    if (resolved.IsCustom)
                        parts.Add(localize("analysis.runMode.custom", "Custom"));
                    else if (!resolved.IsMultiplayer)
                        parts.Add(localize("analysis.runMode.standard", "Standard"));
                    break;
                case ResolvedRunGameMode.Custom:
                    parts.Add(localize("analysis.runMode.custom", "Custom"));
                    break;
                case ResolvedRunGameMode.Daily:
                    parts.Add(localize("analysis.runMode.daily", "Daily"));
                    if (resolved.IsCustom)
                        parts.Add(localize("analysis.runMode.custom", "Custom"));
                    break;
                case ResolvedRunGameMode.Dread:
                    parts.Add(localize("analysis.runMode.dread", "Dread"));
                    if (resolved.IsCustom)
                        parts.Add(localize("analysis.runMode.custom", "Custom"));
                    break;
                case ResolvedRunGameMode.Blitz:
                    parts.Add(localize("analysis.runMode.blitz", "Blitz"));
                    if (resolved.IsCustom)
                        parts.Add(localize("analysis.runMode.custom", "Custom"));
                    break;
                default:
                    if (!string.IsNullOrWhiteSpace(resolved.ModeName) && !IsUnknownPlaceholder(resolved.ModeName))
                        parts.Add(resolved.ModeName);
                    if (resolved.IsCustom)
                        parts.Add(localize("analysis.runMode.custom", "Custom"));
                    break;
            }

            return string.Join(" · ", parts);
        }

        internal static string? FormatGameVersion(RunSnapshot run)
        {
            ArgumentNullException.ThrowIfNull(run);
            return FormatVersionLabel(run.Identity?.GameVersion);
        }

        internal static string? FormatVersionLabel(string? version)
        {
            var normalized = NormalizeKnownValue(version);
            if (normalized == null)
                return null;
            return normalized.Length > 0 && char.IsDigit(normalized[0])
                ? $"v{normalized}"
                : normalized;
        }

        internal static string? NormalizeKnownValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            var trimmed = value.Trim();
            return IsUnknownPlaceholder(trimmed) ? null : trimmed;
        }

        internal static string SearchTokens(
            RunSnapshot run,
            Func<int, string?>? runtimeGameModeNameResolver = null)
        {
            var resolved = Resolve(run, runtimeGameModeNameResolver);
            var tokens = new List<string>(8);
            if (resolved.IsMultiplayer)
                tokens.Add("Multiplayer");

            var modeToken = resolved.GameMode switch
            {
                ResolvedRunGameMode.Standard => "Standard",
                ResolvedRunGameMode.Daily => "Daily",
                ResolvedRunGameMode.Dread => "Dread",
                ResolvedRunGameMode.Blitz => "Blitz",
                ResolvedRunGameMode.Custom => "Custom",
                _ => NormalizeKnownValue(resolved.ModeName),
            };
            if (!string.IsNullOrWhiteSpace(modeToken))
                tokens.Add(modeToken);
            if (resolved.IsCustom && resolved.GameMode != ResolvedRunGameMode.Custom)
                tokens.Add("Custom");

            var identity = run.Identity;
            if (identity != null)
            {
                AddVersionTokens(tokens, identity.GameVersion);
                var branch = NormalizeKnownValue(identity.GameBranch);
                if (branch != null &&
                    !string.Equals(branch, identity.GameVersion, StringComparison.OrdinalIgnoreCase))
                    tokens.Add(branch);
                var commit = NormalizeKnownValue(identity.GameCommit);
                if (commit != null)
                    tokens.Add(commit);
                AddVersionTokens(tokens, identity.ModVersion);
                if (!string.IsNullOrWhiteSpace(identity.Seed))
                    tokens.Add(identity.Seed.Trim());
            }

            return string.Join(' ', tokens);
        }

        internal static bool AreCompatibleIdentities(RunIdentitySnapshot left, RunIdentitySnapshot right)
        {
            ArgumentNullException.ThrowIfNull(left);
            ArgumentNullException.ThrowIfNull(right);
            if (left.GameMode != right.GameMode)
                return false;
            if (!string.IsNullOrWhiteSpace(left.GameModeName) &&
                !string.IsNullOrWhiteSpace(right.GameModeName) &&
                !string.Equals(left.GameModeName.Trim(), right.GameModeName.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                return false;
            return !left.IsCustomGame.HasValue || !right.IsCustomGame.HasValue ||
                   left.IsCustomGame.Value == right.IsCustomGame.Value;
        }

        internal static RunIdentitySnapshot? MergeIdentities(
            RunIdentitySnapshot? target,
            RunIdentitySnapshot? source)
        {
            if (target == null)
                return source;
            if (source == null)
                return target;
            var gameModeName = PreferNonEmpty(target.GameModeName, source.GameModeName);
            var isCustomGame = target.IsCustomGame ?? source.IsCustomGame;
            var gameVersion = PreferNonEmpty(target.GameVersion, source.GameVersion);
            var gameBranch = PreferNonEmpty(target.GameBranch, source.GameBranch);
            var gameCommit = PreferNonEmpty(target.GameCommit, source.GameCommit);
            var modVersion = PreferNonEmpty(target.ModVersion, source.ModVersion);
            return string.Equals(gameModeName, target.GameModeName, StringComparison.Ordinal) &&
                   isCustomGame == target.IsCustomGame &&
                   string.Equals(gameVersion, target.GameVersion, StringComparison.Ordinal) &&
                   string.Equals(gameBranch, target.GameBranch, StringComparison.Ordinal) &&
                   string.Equals(gameCommit, target.GameCommit, StringComparison.Ordinal) &&
                   string.Equals(modVersion, target.ModVersion, StringComparison.Ordinal)
                ? target
                : target with
                {
                    GameModeName = gameModeName,
                    IsCustomGame = isCustomGame,
                    GameVersion = gameVersion,
                    GameBranch = gameBranch,
                    GameCommit = gameCommit,
                    ModVersion = modVersion,
                };
        }

        private static string? PreferNonEmpty(string? preferred, string? fallback)
        {
            return !string.IsNullOrWhiteSpace(preferred) ? preferred : fallback;
        }

        private static void AddVersionTokens(List<string> tokens, string? rawVersion)
        {
            var trimmed = NormalizeKnownValue(rawVersion);
            if (trimmed == null)
                return;
            tokens.Add(trimmed);
            var stripped = trimmed.StartsWith('v') || trimmed.StartsWith('V')
                ? trimmed[1..]
                : trimmed;
            if (!string.IsNullOrWhiteSpace(stripped) &&
                !string.Equals(stripped, trimmed, StringComparison.OrdinalIgnoreCase))
                tokens.Add(stripped);
            else if (stripped.Length > 0 && char.IsDigit(stripped[0]))
                tokens.Add($"v{stripped}");
        }

        private static bool IsUnknownPlaceholder(string value)
        {
            return string.Equals(value, "unknown", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "none", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "null", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "n/a", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "NON-RELEASE-VERSION", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryResolveModeFromGameVersion(
            string? gameVersion,
            int gameModeValue,
            out ResolvedRunGameMode mode)
        {
            mode = ResolvedRunGameMode.Unknown;
            if (!TryParseGameVersion(gameVersion, out var parsed))
                return false;

            if (parsed.CompareTo(DreadAddedVersion) < 0)
            {
                if (gameModeValue != 3)
                    return false;
                mode = ResolvedRunGameMode.Custom;
                return true;
            }

            if (parsed.CompareTo(CustomSplitVersion) < 0)
            {
                mode = gameModeValue switch
                {
                    3 => ResolvedRunGameMode.Custom,
                    4 => ResolvedRunGameMode.Dread,
                    5 => ResolvedRunGameMode.Blitz,
                    _ => ResolvedRunGameMode.Unknown,
                };
                return mode != ResolvedRunGameMode.Unknown;
            }

            mode = gameModeValue switch
            {
                3 => ResolvedRunGameMode.Dread,
                4 => ResolvedRunGameMode.Blitz,
                _ => ResolvedRunGameMode.Unknown,
            };
            return mode != ResolvedRunGameMode.Unknown;
        }

        private static bool TryParseGameVersion(string? version, out ParsedGameVersion parsed)
        {
            parsed = default;
            if (string.IsNullOrWhiteSpace(version))
                return false;
            var text = version.Trim();
            if (text.StartsWith('v') || text.StartsWith('V'))
                text = text[1..];
            var plusIndex = text.IndexOf('+');
            if (plusIndex >= 0)
                text = text[..plusIndex];

            string? prerelease = null;
            var dashIndex = text.IndexOf('-');
            if (dashIndex >= 0)
            {
                prerelease = text[(dashIndex + 1)..];
                text = text[..dashIndex];
            }

            var coreParts = text.Split('.');
            if (coreParts.Length != 3 ||
                !int.TryParse(coreParts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) ||
                !int.TryParse(coreParts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor) ||
                !int.TryParse(coreParts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var patch))
                return false;

            if (string.IsNullOrWhiteSpace(prerelease))
            {
                parsed = new(major, minor, patch, true, null);
                return true;
            }

            int? rcNumber = null;
            if (prerelease.StartsWith("rc.", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(prerelease[3..], NumberStyles.None, CultureInfo.InvariantCulture, out var parsedRc))
                rcNumber = parsedRc;

            parsed = new(major, minor, patch, false, rcNumber);
            return true;
        }

        private static ResolvedRunGameMode ParseModeName(string name)
        {
            if (string.Equals(name, "Standard", StringComparison.OrdinalIgnoreCase))
                return ResolvedRunGameMode.Standard;
            if (string.Equals(name, "Daily", StringComparison.OrdinalIgnoreCase))
                return ResolvedRunGameMode.Daily;
            if (string.Equals(name, "Dread", StringComparison.OrdinalIgnoreCase))
                return ResolvedRunGameMode.Dread;
            if (string.Equals(name, "Blitz", StringComparison.OrdinalIgnoreCase))
                return ResolvedRunGameMode.Blitz;
            if (string.Equals(name, "Custom", StringComparison.OrdinalIgnoreCase))
                return ResolvedRunGameMode.Custom;
            return ResolvedRunGameMode.Unknown;
        }

        private readonly record struct ParsedGameVersion(
            int Major,
            int Minor,
            int Patch,
            bool IsRelease,
            int? RcNumber) : IComparable<ParsedGameVersion>
        {
            public int CompareTo(ParsedGameVersion other)
            {
                var major = Major.CompareTo(other.Major);
                if (major != 0)
                    return major;
                var minor = Minor.CompareTo(other.Minor);
                if (minor != 0)
                    return minor;
                var patch = Patch.CompareTo(other.Patch);
                if (patch != 0)
                    return patch;
                if (IsRelease != other.IsRelease)
                    return IsRelease ? 1 : -1;
                if (IsRelease)
                    return 0;
                return (RcNumber ?? int.MinValue).CompareTo(other.RcNumber ?? int.MinValue);
            }
        }
    }
}
