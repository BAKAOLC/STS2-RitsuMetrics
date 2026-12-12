// SPDX-License-Identifier: MPL-2.0

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Godot;
using STS2RitsuLib.Ui.Shell.Theme;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Data;
using STS2RitsuMetrics.Localization;

namespace STS2RitsuMetrics.Ui
{
    internal static class RitsuMetricsThemeRuntime
    {
        internal const string DefaultThemeId = "ritsumetrics";
        internal const string FollowShellThemeId = RitsuShellThemeScope.FollowShellThemeId;
        private const string ThemeResourcePrefix = "STS2RitsuMetrics.Themes.";

        private static readonly string[] BuiltInModuleThemeOrder =
        [
            "ritsumetrics",
            "ritsumetrics-rounded",
            "ritsumetrics-slate",
            "ritsumetrics-glass",
            "ritsumetrics-ember",
            "ritsumetrics-emerald",
            "ritsumetrics-abyss",
            "ritsumetrics-parchment",
        ];

        private static readonly ConditionalWeakTable<RitsuShellTheme, DashboardStyleDefinition> StyleCache = new();
        private static readonly ConditionalWeakTable<RitsuShellTheme, RitsuMetricsUiPalette> PaletteCache = new();
        private static readonly Lock InitGate = new();
        private static bool _initialized;
        private static IDisposable? _registrationLease;

        internal static RitsuShellThemeScope? Scope { get; private set; }

        internal static RitsuShellTheme Current => Scope?.Current ?? RitsuShellTheme.Current;

        internal static DashboardStyleDefinition CurrentDashboardStyle => ToDashboardStyle(Current);

        internal static RitsuMetricsUiPalette CurrentPalette => ToUiPalette(Current);

        internal static event Action? ThemeChanged;

        internal static void Initialize()
        {
            lock (InitGate)
            {
                if (_initialized)
                    return;

                _registrationLease = RitsuShellThemeCatalog.RegisterModuleEmbeddedThemes(
                    ModConstants.ModId,
                    Assembly.GetExecutingAssembly(),
                    ThemeResourcePrefix,
                    ownerModId: ModConstants.ModId);
                Scope = RitsuShellThemeRuntime.GetOrCreateModuleScope(ModConstants.ModId, DefaultThemeId);
                Scope.ThemeChanged += OnScopeThemeChanged;
                _initialized = true;
            }

            ApplyThemeId(ModData.Settings.ThemeId);
        }

        internal static void ApplyThemeId(string? themeId)
        {
            var normalized = MigrateLegacyStyleId(themeId);
            if (Scope == null)
                return;

            Scope.ApplyThemeId(normalized);
        }

        internal static string MigrateLegacyStyleId(string? styleId)
        {
            if (string.IsNullOrWhiteSpace(styleId))
                return DefaultThemeId;

            var trimmed = styleId.Trim().ToLowerInvariant();
            return trimmed switch
            {
                "ritsumetrics.compact" => "ritsumetrics",
                "ritsumetrics.dark" => "ritsumetrics-slate",
                "ritsumetrics.glass" => "ritsumetrics-glass",
                "ritsumetrics.rounded" => "ritsumetrics-rounded",
                FollowShellThemeId => FollowShellThemeId,
                _ => trimmed,
            };
        }

        internal static string MigrateWindowStyleId(string? styleId)
        {
            if (string.IsNullOrWhiteSpace(styleId))
                return DefaultThemeId;

            var trimmed = styleId.Trim();
            if (trimmed.Equals("ritsumetrics.compact", StringComparison.OrdinalIgnoreCase))
                return "ritsumetrics";
            if (trimmed.Equals("ritsumetrics.dark", StringComparison.OrdinalIgnoreCase))
                return "ritsumetrics-slate";
            if (trimmed.Equals("ritsumetrics.glass", StringComparison.OrdinalIgnoreCase))
                return "ritsumetrics-glass";
            if (trimmed.Equals("ritsumetrics.rounded", StringComparison.OrdinalIgnoreCase))
                return "ritsumetrics-rounded";

            return trimmed;
        }

        internal static IReadOnlyList<(string Id, string DisplayName)> GetSelectableThemeOptions()
        {
            var options = new List<(string Id, string DisplayName)>
            {
                (FollowShellThemeId, ModLocalization.Get("theme.followShell", "Follow RitsuLib theme")),
            };

            var descriptors = RitsuShellThemeCatalog.GetModuleThemes(ModConstants.ModId, includeGlobalThemes: true);
            var moduleThemes = descriptors
                .Where(static d => d.IsModuleTheme)
                .OrderBy(static d =>
                {
                    var idx = Array.IndexOf(BuiltInModuleThemeOrder, d.Id);
                    return idx < 0 ? int.MaxValue : idx;
                })
                .ThenBy(static d => d.Id, StringComparer.Ordinal)
                .ToArray();
            var moduleIdSet = moduleThemes.Select(static d => d.Id).ToHashSet(StringComparer.Ordinal);

            foreach (var descriptor in moduleThemes)
            {
                var label = ResolveModuleThemeDisplayName(descriptor);
                options.Add((descriptor.Id, label));
            }

            foreach (var descriptor in descriptors.Where(static d => !d.IsModuleTheme))
            {
                var id = moduleIdSet.Contains(descriptor.Id) ? descriptor.QualifiedId : descriptor.Id;
                var baseName = string.IsNullOrWhiteSpace(descriptor.DisplayName) ? descriptor.Id : descriptor.DisplayName;
                var prefix = ModLocalization.Get("theme.shellPrefix", "Shell");
                options.Add((id, $"{prefix}: {baseName}"));
            }

            return options;
        }

        internal static DashboardStyleDefinition ToDashboardStyle(RitsuShellTheme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            return StyleCache.GetValue(theme, BuildDashboardStyle);
        }

        internal static RitsuMetricsUiPalette ToUiPalette(RitsuShellTheme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            return PaletteCache.GetValue(theme, BuildUiPalette);
        }

        private static RitsuMetricsUiPalette BuildUiPalette(RitsuShellTheme theme)
        {
            var style = ToDashboardStyle(theme);
            var cornerRadius = theme.Id.Contains("rounded", StringComparison.OrdinalIgnoreCase) ? 8 : 5;
            Dictionary<string, string>? controlOverrides = null;
            if (theme.TryGetExtension("ritsumetrics", out var ext) && ext.ValueKind == JsonValueKind.Object)
            {
                cornerRadius = ReadInt(ext, "cornerRadius", cornerRadius);
                controlOverrides = RitsuMetricsUiPalette.ParseControlOverrides(ext);
            }

            string P(string key, Color fallback) => ToHexRgba(ResolveColor(theme, $"palette.{key}", fallback));

            var input = new RitsuMetricsPaletteInput(
                theme.Id,
                string.IsNullOrWhiteSpace(theme.DisplayName) ? theme.Id : theme.DisplayName,
                cornerRadius,
                Canvas: P("canvas", theme.Surface.Content),
                Sidebar: P("sidebar", theme.Surface.Sidebar),
                Inset: P("inset", theme.Surface.Inset.Bg),
                Panel: P("panel", theme.Surface.Entry.Bg),
                Raised: P("raised", theme.Component.TextButton.Neutral.Bg),
                Hover: P("hover", theme.Component.TextButton.Neutral.BgHover),
                Overlay: P("overlay", theme.Surface.Content),
                Selected: P("selected", theme.Component.TextButton.Accent.Bg),
                SelectedHover: P("selectedHover", theme.Component.TextButton.Accent.BgHover),
                Pressed: P("pressed", theme.Component.TextButton.Accent.BgHover),
                Primary: P("primary", theme.Text.RichTitle),
                Body: P("body", theme.Text.LabelPrimary),
                Secondary: P("secondary", theme.Text.LabelSecondary),
                Muted: P("muted", theme.Text.Hint),
                Focus: P("focus", theme.Component.TextButton.Accent.Fg),
                Accent: P("accent", theme.Component.TextButton.Accent.Fg),
                AccentHover: P("accentHover", theme.Text.HoverHighlight),
                Border: P("border", theme.Surface.Framed.Border),
                Divider: P("divider", theme.Color.Divider),
                Disabled: P("disabled", theme.Surface.Inset.Bg),
                DisabledBorder: P("disabledBorder", theme.Surface.Inset.Border),
                Track: P("track", theme.Surface.Inset.Bg),
                Thumb: P("thumb", theme.Surface.Entry.Border),
                ThumbHover: P("thumbHover", theme.Component.TextButton.Accent.Fg),
                ThumbPressed: P("thumbPressed", theme.Text.HoverHighlight),
                Success: P("success", new("5BD27FFF")),
                Danger: P("danger", theme.Component.TextButton.Danger.Fg),
                DangerBg: P("dangerBg", theme.Component.TextButton.Danger.Bg),
                DangerHover: P("dangerHover", theme.Component.TextButton.Danger.BgHover),
                Info: P("info", new("42A8E8FF")),
                Warning: P("warning", new("E8C65AFF")),
                ModalBackdrop: P("modalBackdrop", new("03070DCC")),
                DashboardStyle: style,
                ControlOverrides: controlOverrides);
            return RitsuMetricsUiPalette.Build(input);
        }

        internal static string ToHexRgba(Color color)
        {
            var r = (byte)Math.Clamp((int)MathF.Round(color.R * 255f), 0, 255);
            var g = (byte)Math.Clamp((int)MathF.Round(color.G * 255f), 0, 255);
            var b = (byte)Math.Clamp((int)MathF.Round(color.B * 255f), 0, 255);
            var a = (byte)Math.Clamp((int)MathF.Round(color.A * 255f), 0, 255);
            return $"{r:X2}{g:X2}{b:X2}{a:X2}";
        }

        internal static Color ResolveColor(RitsuShellTheme theme, string tokenPath, Color fallback)
        {
            return theme.TryGetColor(tokenPath, out var color) ? color : fallback;
        }

        internal static Color AccentColor(RitsuShellTheme theme)
        {
            return ResolveColor(theme, "palette.accent", theme.Component.TextButton.Accent.Fg);
        }

        internal static Color FocusRingColor(RitsuShellTheme theme)
        {
            return ResolveColor(theme, "palette.focus", AccentColor(theme));
        }

        internal static Color HoverBgColor(RitsuShellTheme theme)
        {
            return ResolveColor(theme, "palette.hover", theme.Component.TextButton.Neutral.BgHover);
        }

        internal static Color SelectedBgColor(RitsuShellTheme theme)
        {
            return ResolveColor(theme, "palette.selected", theme.Component.TextButton.Accent.Bg);
        }

        internal static Color DisabledBgColor(RitsuShellTheme theme)
        {
            return ResolveColor(theme, "palette.disabled", theme.Surface.Inset.Bg);
        }

        internal static Color DisabledBorderColor(RitsuShellTheme theme)
        {
            return ResolveColor(theme, "palette.disabledBorder", theme.Surface.Inset.Border);
        }

        internal static Color DisabledTextColor(RitsuShellTheme theme)
        {
            return ResolveColor(theme, "palette.muted", theme.Text.LabelSecondary with { A = 0.65f });
        }

        private static DashboardStyleDefinition BuildDashboardStyle(RitsuShellTheme theme)
        {
            var background = ToHexRgba(theme.Surface.Content with { A = Math.Clamp(theme.Surface.Content.A, 0.88f, 0.96f) });
            var header = ToHexRgba(theme.Surface.Sidebar with { A = Math.Clamp(theme.Surface.Sidebar.A, 0.92f, 0.98f) });
            var surface = ToHexRgba(theme.Surface.Entry.Bg with { A = Math.Clamp(theme.Surface.Entry.Bg.A, 0.84f, 0.94f) });
            var track = ToHexRgba(theme.Surface.Inset.Bg with { A = Math.Clamp(theme.Surface.Inset.Bg.A, 0.88f, 0.96f) });
            var border = ToHexRgba(theme.Surface.Framed.Border with { A = Math.Clamp(theme.Surface.Framed.Border.A, 0.78f, 0.95f) });
            var text = ToHexRgba(theme.Text.LabelPrimary);
            var secondaryText = ToHexRgba(theme.Text.LabelSecondary);
            var positive = ToHexRgba(ResolveColor(theme, "palette.success", new("5BD27FFF")));
            var negative = ToHexRgba(ResolveColor(theme, "palette.danger", theme.Component.TextButton.Danger.Fg));
            var warning = ToHexRgba(ResolveColor(theme, "palette.warning", new("E8C65AFF")));
            var accent = ToHexRgba(AccentColor(theme));
            var info = ToHexRgba(ResolveColor(theme, "palette.info", new("42A8E8FF")));
            string[] accents =
            [
                negative,
                accent,
                positive,
                warning,
                info,
                ToHexRgba(theme.Text.HoverHighlight),
            ];
            var rowHeight = 34;
            var fontSize = 15;

            if (theme.TryGetExtension("ritsumetrics", out var ext) && ext.ValueKind == JsonValueKind.Object)
            {
                background = ReadString(ext, "backgroundColor", background);
                header = ReadString(ext, "headerColor", header);
                surface = ReadString(ext, "surfaceColor", surface);
                track = ReadString(ext, "trackColor", track);
                border = ReadString(ext, "borderColor", border);
                text = ReadString(ext, "textColor", text);
                secondaryText = ReadString(ext, "secondaryTextColor", secondaryText);
                positive = ReadString(ext, "positiveColor", positive);
                negative = ReadString(ext, "negativeColor", negative);
                warning = ReadString(ext, "warningColor", warning);
                rowHeight = ReadInt(ext, "rowHeight", rowHeight);
                fontSize = ReadInt(ext, "fontSize", fontSize);
                if (ext.TryGetProperty("accentColors", out var accentsProp) &&
                    accentsProp.ValueKind == JsonValueKind.Array)
                {
                    var parsed = new List<string>();
                    foreach (var item in accentsProp.EnumerateArray())
                        if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                            parsed.Add(item.GetString()!);
                    if (parsed.Count > 0)
                        accents = [.. parsed];
                }
            }

            return new()
            {
                Id = theme.Id,
                Name = string.IsNullOrWhiteSpace(theme.DisplayName) ? theme.Id : theme.DisplayName,
                BackgroundColor = background,
                HeaderColor = header,
                SurfaceColor = surface,
                TrackColor = track,
                BorderColor = border,
                TextColor = text,
                SecondaryTextColor = secondaryText,
                PositiveColor = positive,
                NegativeColor = negative,
                WarningColor = warning,
                AccentColors = accents,
                RowHeight = rowHeight,
                FontSize = fontSize,
            };
        }

        private static string ResolveModuleThemeDisplayName(RitsuShellThemeDescriptor descriptor)
        {
            var fallback = string.IsNullOrWhiteSpace(descriptor.DisplayName) ? descriptor.Id : descriptor.DisplayName;
            return ModLocalization.Get($"theme.module.{descriptor.Id}", fallback);
        }

        private static string ReadString(JsonElement obj, string name, string fallback)
        {
            return obj.TryGetProperty(name, out var prop) &&
                   prop.ValueKind == JsonValueKind.String &&
                   !string.IsNullOrWhiteSpace(prop.GetString())
                ? prop.GetString()!
                : fallback;
        }

        private static int ReadInt(JsonElement obj, string name, int fallback)
        {
            return obj.TryGetProperty(name, out var prop) &&
                   prop.ValueKind == JsonValueKind.Number &&
                   prop.TryGetInt32(out var value) &&
                   value > 0
                ? value
                : fallback;
        }

        private static void OnScopeThemeChanged()
        {
            ThemeChanged?.Invoke();
        }
    }
}
