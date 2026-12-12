// SPDX-License-Identifier: MPL-2.0

using System.Text.Json;
using STS2RitsuMetrics.Ui;
using Xunit;

namespace STS2RitsuMetrics.Tests
{
    public sealed class ThemePaletteTests
    {
        private static readonly string RepoRoot = FindRepoRoot();

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "STS2-RitsuMetrics.csproj")))
                    return dir.FullName;
                dir = dir.Parent;
            }

            throw new InvalidOperationException("Could not locate STS2-RitsuMetrics repository root.");
        }

        [Fact]
        public void DefaultTheme_PreservesOriginalPre020ControlColors()
        {
            var json = File.ReadAllText(Path.Combine(RepoRoot, "Themes", "ritsumetrics.theme.json"));
            var input = RitsuMetricsUiPalette.ParseThemeJson(json);
            var palette = RitsuMetricsUiPalette.Build(input);

            Assert.NotNull(input.ControlOverrides);
            Assert.False(palette.IsLight);
            Assert.Equal("0B0E14F2", input.DashboardStyle.BackgroundColor);
            Assert.Equal("101923FA", input.DashboardStyle.HeaderColor);
            Assert.Equal("121B24E8", input.DashboardStyle.SurfaceColor);
            Assert.Equal("070A0FF0", input.DashboardStyle.TrackColor);
            Assert.Equal("568794F2", input.DashboardStyle.BorderColor);

            // Exact original Primary & Danger button palette
            Assert.Equal("173A54FA", palette.PrimaryNormal);
            Assert.Equal("327DB0FF", palette.PrimaryBorder);
            Assert.Equal("215273FF", palette.PrimaryHover);
            Assert.Equal("193E5BFF", palette.PrimaryPressed);
            Assert.Equal("68BCEFFF", palette.PrimaryHoverBorder);
            Assert.Equal("F4FAFFFF", palette.PrimaryTextColor);

            Assert.Equal("351923F4", palette.DangerNormal);
            Assert.Equal("7E394AFF", palette.DangerBorder);
            Assert.Equal("512331FF", palette.DangerHover);
            Assert.Equal("2D151DF8", palette.DangerPressed);
            Assert.Equal("D95D75FF", palette.DangerHoverBorder);
            Assert.Equal("FFDCE4FF", palette.DangerTextColor);

            // Exact original scrollbar, dialog, manager & separator palette
            Assert.Equal("101925D9", palette.ScrollTrackBg);
            Assert.Equal("49647FD9", palette.ScrollGrabberBg);
            Assert.Equal("0D1622FE", palette.DialogBg);
            Assert.Equal("6686A8FF", palette.DialogBorder);
            Assert.Equal("0C121CFB", palette.PanelBg);
            Assert.Equal("59718CEB", palette.PanelBorder);
            Assert.Equal("344A62C8", palette.Separator);
        }

        [Fact]
        public void ExplicitControlOverrides_ApplySelectivelyOverSynthesizedPalette()
        {
            const string json = """
                                {
                                  "id": "custom-override-test",
                                  "displayName": "Custom Override",
                                  "palette": {
                                    "canvas": "#0E131D",
                                    "panel": "#182130",
                                    "accent": "#4EB2F0",
                                    "primary": "#F0F5FA",
                                    "body": "#DCE6F4"
                                  },
                                  "extensions": {
                                    "ritsumetrics": {
                                      "controls": {
                                        "primaryNormal": "#123456FA",
                                        "tooltipAccent": "#FFAA33"
                                      }
                                    }
                                  }
                                }
                                """;
            var input = RitsuMetricsUiPalette.ParseThemeJson(json);
            var palette = RitsuMetricsUiPalette.Build(input);

            Assert.Equal("123456FA", palette.PrimaryNormal);
            Assert.Equal("FFAA33FF", palette.TooltipAccent);
            Assert.False(string.IsNullOrWhiteSpace(palette.DangerNormal));
            Assert.False(palette.IsLight);
        }

        [Fact]
        public void ModuleThemeNames_DoNotContainRedundantModPrefix()
        {
            var themeFiles = Directory.GetFiles(Path.Combine(RepoRoot, "Themes"), "*.theme.json");
            Assert.Equal(8, themeFiles.Length);

            foreach (var file in themeFiles)
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var displayName = doc.RootElement.GetProperty("displayName").GetString()!;
                Assert.DoesNotContain("RitsuMetrics", displayName, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("律析", displayName, StringComparison.Ordinal);
            }

            foreach (var lang in new[] { "eng.json", "zhs.json", "zht.json" })
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "Localization", lang)));
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (!prop.Name.StartsWith("theme.module.", StringComparison.Ordinal))
                        continue;
                    var value = prop.Value.GetString()!;
                    Assert.DoesNotContain("RitsuMetrics", value, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("律析", value, StringComparison.Ordinal);
                }
            }
        }

        [Fact]
        public void AllModuleThemes_PassStrictContrastAndReadabilityChecks()
        {
            var themeFiles = Directory.GetFiles(Path.Combine(RepoRoot, "Themes"), "*.theme.json")
                .OrderBy(static p => p, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(8, themeFiles.Length);

            foreach (var file in themeFiles)
            {
                var input = RitsuMetricsUiPalette.ParseThemeJson(File.ReadAllText(file));
                var palette = RitsuMetricsUiPalette.Build(input);
                AssertPaletteReadability(input.Id, input, palette);
            }
        }

        [Fact]
        public void AllRitsuLibGlobalThemes_WhenPresent_PassStrictContrastChecks()
        {
            var ritsuLibThemesDir = Path.GetFullPath(Path.Combine(RepoRoot, "..", "sts-2-ritsulib", "assets", "themes"));
            if (!Directory.Exists(ritsuLibThemesDir))
                return;

            var themeFiles = Directory.GetFiles(ritsuLibThemesDir, "*.theme.json")
                .OrderBy(static p => p, StringComparer.Ordinal)
                .ToArray();
            Assert.NotEmpty(themeFiles);

            var rawById = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in themeFiles)
            {
                var json = File.ReadAllText(file);
                using var doc = JsonDocument.Parse(json);
                rawById[doc.RootElement.GetProperty("id").GetString()!] = json;
            }

            var resolved = new Dictionary<string, RitsuMetricsPaletteInput>(StringComparer.Ordinal);
            RitsuMetricsPaletteInput Resolve(string id)
            {
                if (resolved.TryGetValue(id, out var cached))
                    return cached;
                var json = rawById[id];
                RitsuMetricsPaletteInput? parent = null;
                using (var doc = JsonDocument.Parse(json))
                {
                    if (doc.RootElement.TryGetProperty("inherits", out var inh) &&
                        inh.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(inh.GetString()) &&
                        rawById.ContainsKey(inh.GetString()!))
                        parent = Resolve(inh.GetString()!);
                }

                var input = RitsuMetricsUiPalette.ParseThemeJson(json, parent);
                resolved[id] = input;
                return input;
            }

            foreach (var id in rawById.Keys.OrderBy(static k => k, StringComparer.Ordinal))
            {
                var input = Resolve(id);
                var palette = RitsuMetricsUiPalette.Build(input);
                AssertPaletteReadability($"global:{input.Id}", input, palette);
            }
        }

        private static void AssertPaletteReadability(
            string themeName,
            RitsuMetricsPaletteInput input,
            RitsuMetricsUiPalette p)
        {
            var canvas = RitsuMetricsUiPalette.WithAlpha(input.Canvas, 1f);
            var panel = RitsuMetricsUiPalette.CompositeOver(p.PanelBg, canvas);
            var card = RitsuMetricsUiPalette.CompositeOver(p.CardBg, panel);
            var dialog = RitsuMetricsUiPalette.CompositeOver(p.DialogBg, canvas);
            var tooltip = RitsuMetricsUiPalette.CompositeOver(p.TooltipBg, canvas);

            AssertRatio(themeName, "Title on Panel", p.TitleText, panel, 6.0);
            AssertRatio(themeName, "PrimaryText on Card", p.PrimaryText, card, 5.0);
            AssertRatio(themeName, "SecondaryText on Card", p.SecondaryText, card, 4.2);
            AssertRatio(themeName, "MutedText on Panel", p.MutedText, panel, 4.0);
            AssertRatio(themeName, "FieldLabel on Dialog", p.FieldLabelText, dialog, 4.5);

            // Buttons: normal & hover text must be cleanly legible
            AssertRatio(themeName, "PrimaryButton text", p.PrimaryTextColor,
                RitsuMetricsUiPalette.CompositeOver(p.PrimaryNormal, panel), 5.0);
            AssertRatio(themeName, "PrimaryButton hover text", p.PrimaryHoverText,
                RitsuMetricsUiPalette.CompositeOver(p.PrimaryHover, panel), 5.0);
            AssertRatio(themeName, "DangerButton text", p.DangerTextColor,
                RitsuMetricsUiPalette.CompositeOver(p.DangerNormal, panel), 5.0);
            AssertRatio(themeName, "DangerButton hover text", p.DangerHoverText,
                RitsuMetricsUiPalette.CompositeOver(p.DangerHover, panel), 5.0);
            AssertRatio(themeName, "StandardButton text", p.StandardTextColor,
                RitsuMetricsUiPalette.CompositeOver(p.StandardNormal, panel), 5.0);
            AssertRatio(themeName, "StandardButton hover text", p.StandardHoverText,
                RitsuMetricsUiPalette.CompositeOver(p.StandardHover, panel), 5.0);
            AssertRatio(themeName, "SubtleButton text", p.SubtleTextColor,
                RitsuMetricsUiPalette.CompositeOver(p.SubtleNormal, panel), 4.5);
            AssertRatio(themeName, "SubtleButton hover text", p.SubtleHoverText,
                RitsuMetricsUiPalette.CompositeOver(p.SubtleHover, panel), 5.0);

            // Unified Tooltips
            AssertRatio(themeName, "TooltipTitle on TooltipBg", p.TooltipTitle, tooltip, 4.5);
            AssertRatio(themeName, "TooltipText on TooltipBg", p.TooltipText, tooltip, 6.0);
            AssertRatio(themeName, "TooltipMeta on TooltipBg", p.TooltipMeta, tooltip, 4.2);

            // Charts
            AssertRatio(themeName, "ChartText on Card", p.ChartText, card, 5.0);
            AssertRatio(themeName, "ChartSecondary on Card", p.ChartSecondary, card, 4.2);

            // Slider value badge
            AssertRatio(themeName, "SliderValueText on SliderValueBg", p.SliderValueText,
                RitsuMetricsUiPalette.CompositeOver(p.SliderValueBg, dialog), 5.0);

            // Parchment & Paper MUST be recognized as Light themes
            if (themeName.Contains("parchment", StringComparison.OrdinalIgnoreCase) ||
                themeName.Contains("paper", StringComparison.OrdinalIgnoreCase))
                Assert.True(p.IsLight, $"Expected '{themeName}' to be detected as a light theme.");
            else
                Assert.False(p.IsLight, $"Expected '{themeName}' to be detected as a dark theme.");
        }

        private static void AssertRatio(string theme, string label, string fg, string bg, double minRatio)
        {
            var ratio = RitsuMetricsUiPalette.ContrastRatio(fg, bg);
            Assert.True(ratio >= minRatio,
                $"[{theme}] {label}: contrast {ratio:F2}:1 < {minRatio:F1}:1 (fg=#{fg}, bg=#{bg})");
        }
    }
}
