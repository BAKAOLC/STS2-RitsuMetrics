// SPDX-License-Identifier: MPL-2.0

using Godot;
using STS2RitsuMetrics.Api;

namespace STS2RitsuMetrics.Ui
{
    public enum DashboardButtonKind
    {
        Standard,
        Primary,
        Subtle,
        Danger,
    }

    public enum DashboardControlDensity
    {
        Comfortable,
        Compact,
    }

    public static class DashboardControlTheme
    {
        private const string StyledMeta = "ritsumetrics_control_styled";
        public static int CaptionFontSize => 15;
        public static int SecondaryFontSize => 16;
        public static int BodyFontSize => 17;
        public static int SelectionItemFontSize => BodyFontSize;
        public static int WindowTitleFontSize => 19;
        public static int SectionTitleFontSize => 21;
        public static int DialogTitleFontSize => 23;
        public static float CompactControlHeight => 40f;
        public static float StandardControlHeight => 46f;
        public static float TouchControlHeight => 44f;
        public static float ScrollBarThickness => 9f;
        public static Font BodyFont => RitsuMetricsThemeRuntime.Current.Font.Body;
        public static Font EmphasisFont => RitsuMetricsThemeRuntime.Current.Font.BodyBold;
        public static Font ButtonFont => RitsuMetricsThemeRuntime.Current.Font.Button;

        public static bool IsStyled(Control control)
        {
            return control.HasMeta(StyledMeta);
        }

        public static Theme CreateTypographyTheme()
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var theme = new Theme
            {
                DefaultFont = BodyFont,
                DefaultFontSize = BodyFontSize,
            };
            theme.SetFont("font", "Label", BodyFont);
            theme.SetFont("font", "LineEdit", BodyFont);
            theme.SetFont("font", "TextEdit", BodyFont);
            theme.SetFont("font", "TooltipLabel", BodyFont);
            theme.SetFont("normal_font", "RichTextLabel", BodyFont);
            theme.SetFont("italics_font", "RichTextLabel", BodyFont);
            theme.SetFont("mono_font", "RichTextLabel", BodyFont);
            theme.SetFont("bold_font", "RichTextLabel", EmphasisFont);
            theme.SetFont("bold_italics_font", "RichTextLabel", EmphasisFont);
            theme.SetFont("font", "Button", ButtonFont);
            theme.SetFont("font", "CheckButton", ButtonFont);
            theme.SetFont("font", "CheckBox", ButtonFont);
            theme.SetFont("font", "MenuButton", ButtonFont);
            theme.SetFontSize("font_size", "Button", BodyFontSize + 1);
            theme.SetFontSize("font_size", "CheckButton", BodyFontSize + 1);
            theme.SetFontSize("font_size", "CheckBox", BodyFontSize + 1);
            theme.SetFontSize("font_size", "MenuButton", BodyFontSize + 1);
            theme.SetFontSize("font_size", "TooltipLabel", CaptionFontSize);
            theme.SetFontSize("normal_font_size", "RichTextLabel", BodyFontSize);
            theme.SetFontSize("bold_font_size", "RichTextLabel", BodyFontSize);
            theme.SetColor("font_color", "Label", new(palette.PrimaryText));
            theme.SetColor("default_color", "RichTextLabel", new(palette.PrimaryText));
            theme.SetColor("font_color", "TooltipLabel", new(palette.TooltipText));
            theme.SetStylebox("panel", "TooltipPanel", TooltipStyle());
            return theme;
        }

        public static void ApplyTypography(Control root, Theme theme)
        {
            root.Theme = theme;
        }

        public static void ApplySelector(Button button, DashboardStyleDefinition? dashboardStyle = null,
            DashboardControlDensity density = DashboardControlDensity.Comfortable)
        {
            button.SetMeta(StyledMeta, true);
            button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            var compact = density != DashboardControlDensity.Comfortable;
            var height = compact ? CompactControlHeight : StandardControlHeight;
            button.CustomMinimumSize = new(button.CustomMinimumSize.X,
                Math.Max(height, button.CustomMinimumSize.Y));
            button.Alignment = HorizontalAlignment.Left;
            button.IconAlignment = HorizontalAlignment.Right;
            button.Icon = DashboardIcons.Texture(DashboardIcon.Collapse, 16);
            button.ExpandIcon = false;
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var activeStyle = dashboardStyle ?? RitsuMetricsThemeRuntime.CurrentDashboardStyle;
            var radius = palette.CornerRadius;
            var normalFg = Color(activeStyle.TextColor, palette.PrimaryText);
            var hoverFg = new Color(palette.SelectorHoverText);
            var pressedFg = new Color(palette.SelectorPressedText);
            var disabledFg = new Color(palette.DisabledText);
            button.AddThemeFontSizeOverride("font_size", compact ? SecondaryFontSize : BodyFontSize + 1);
            button.AddThemeColorOverride("font_color", normalFg);
            button.AddThemeColorOverride("font_hover_color", hoverFg);
            button.AddThemeColorOverride("font_pressed_color", pressedFg);
            button.AddThemeColorOverride("font_focus_color", pressedFg);
            button.AddThemeColorOverride("font_disabled_color", disabledFg);
            button.AddThemeColorOverride("icon_normal_color", normalFg);
            button.AddThemeColorOverride("icon_hover_color", hoverFg);
            button.AddThemeColorOverride("icon_pressed_color", pressedFg);
            button.AddThemeColorOverride("icon_focus_color", pressedFg);
            button.AddThemeColorOverride("icon_disabled_color", disabledFg);
            button.AddThemeStyleboxOverride("normal", Box(activeStyle.TrackColor, activeStyle.BorderColor, 1, radius));
            button.AddThemeStyleboxOverride("hover", Box(palette.SelectorHoverBg, palette.SelectorHoverBorder, 1, radius));
            button.AddThemeStyleboxOverride("pressed", Box(palette.SelectorPressedBg, palette.SelectorPressedBorder, 1, radius));
            button.AddThemeStyleboxOverride("focus", Box(palette.SelectorFocusBg, palette.SelectorFocusBorder, 2, radius));
            button.AddThemeStyleboxOverride("disabled", Box(palette.SelectorDisabledBg, palette.SelectorDisabledBorder, 1, radius));
        }

        public static void ApplySelectionPopup(PanelContainer popup,
            DashboardStyleDefinition? dashboardStyle = null)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var panel = Box(palette.DialogBg, dashboardStyle?.BorderColor ?? palette.PanelBorder, 1,
                Math.Max(6, palette.CornerRadius + 1));
            panel.ContentMarginLeft = 0f;
            panel.ContentMarginTop = 0f;
            panel.ContentMarginRight = 0f;
            panel.ContentMarginBottom = 0f;
            panel.ShadowColor = new(0f, 0f, 0f, palette.IsLight ? 0.28f : 0.65f);
            panel.ShadowSize = 10;
            popup.AddThemeStyleboxOverride("panel", panel);
        }

        public static void ApplySelectionItem(Button button, bool selected,
            DashboardStyleDefinition? dashboardStyle = null)
        {
            ApplyButton(button, selected ? DashboardButtonKind.Primary : DashboardButtonKind.Subtle, true,
                dashboardStyle);
            button.AddThemeFontOverride("font", ButtonFont);
            button.AddThemeFontSizeOverride("font_size", SelectionItemFontSize);
            button.Alignment = HorizontalAlignment.Left;
            button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            button.ClipText = true;
        }

        public static void ApplySearch(LineEdit search, DashboardStyleDefinition? dashboardStyle = null,
            DashboardControlDensity density = DashboardControlDensity.Comfortable)
        {
            search.SetMeta(StyledMeta, true);
            var compact = density != DashboardControlDensity.Comfortable;
            var height = compact ? CompactControlHeight : TouchControlHeight;
            search.CustomMinimumSize = new(search.CustomMinimumSize.X,
                Math.Max(height, search.CustomMinimumSize.Y));
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var activeStyle = dashboardStyle ?? RitsuMetricsThemeRuntime.CurrentDashboardStyle;
            var radius = palette.CornerRadius;
            search.AddThemeFontSizeOverride("font_size", compact ? SecondaryFontSize : BodyFontSize);
            search.AddThemeColorOverride("font_color", Color(activeStyle.TextColor, palette.PrimaryText));
            search.AddThemeColorOverride("font_placeholder_color", new(palette.SearchPlaceholder));
            search.AddThemeColorOverride("caret_color", new(palette.SearchCaret));
            search.AddThemeColorOverride("selection_color", new(palette.SearchSelection));
            search.AddThemeStyleboxOverride("normal", Box(activeStyle.TrackColor, activeStyle.BorderColor, 1, radius));
            search.AddThemeStyleboxOverride("focus", Box(palette.SearchFocusBg, palette.SearchFocusBorder, 2, radius));
        }

        public static void ApplyButton(Button button, DashboardButtonKind kind = DashboardButtonKind.Standard,
            bool compact = false, DashboardStyleDefinition? dashboardStyle = null)
        {
            ApplyButton(button, kind,
                compact ? DashboardControlDensity.Compact : DashboardControlDensity.Comfortable, dashboardStyle);
        }

        public static void ApplyButton(Button button, DashboardButtonKind kind, DashboardControlDensity density,
            DashboardStyleDefinition? dashboardStyle = null)
        {
            button.SetMeta(StyledMeta, true);
            button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            var compact = density != DashboardControlDensity.Comfortable;
            var minimumHeight = compact ? CompactControlHeight : StandardControlHeight;
            button.CustomMinimumSize = new(button.CustomMinimumSize.X,
                Math.Max(minimumHeight, button.CustomMinimumSize.Y));
            button.AddThemeFontSizeOverride("font_size", compact ? BodyFontSize : BodyFontSize + 1);
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var radius = palette.CornerRadius;
            var colors = ColorsFor(kind, dashboardStyle, palette);
            var normalFg = new Color(colors.Text);
            var hoverFg = new Color(colors.HoverText);
            var disabledFg = new Color(palette.DisabledText);
            button.AddThemeColorOverride("font_color", normalFg);
            button.AddThemeColorOverride("font_hover_color", hoverFg);
            button.AddThemeColorOverride("font_pressed_color", hoverFg);
            button.AddThemeColorOverride("font_focus_color", hoverFg);
            button.AddThemeColorOverride("font_disabled_color", disabledFg);
            button.AddThemeColorOverride("icon_normal_color", normalFg);
            button.AddThemeColorOverride("icon_hover_color", hoverFg);
            button.AddThemeColorOverride("icon_pressed_color", hoverFg);
            button.AddThemeColorOverride("icon_focus_color", hoverFg);
            button.AddThemeColorOverride("icon_disabled_color", disabledFg);
            button.AddThemeStyleboxOverride("normal", Box(colors.Normal, colors.Border, 1, radius));
            button.AddThemeStyleboxOverride("hover", Box(colors.Hover, colors.HoverBorder, 1, radius));
            button.AddThemeStyleboxOverride("pressed", Box(colors.Pressed, colors.HoverBorder, 1, radius));
            button.AddThemeStyleboxOverride("focus", Box(colors.Hover, palette.FocusBorder, 2, radius));
            button.AddThemeStyleboxOverride("disabled", Box(palette.DisabledBg, palette.DisabledBorder, 1, radius));
            DashboardIcons.RefreshButtonIcons(button, normalFg, disabledFg);
        }

        public static void ApplyIconButton(Button button, DashboardButtonKind kind = DashboardButtonKind.Subtle,
            DashboardStyleDefinition? dashboardStyle = null, bool compact = false)
        {
            var size = compact ? CompactControlHeight : StandardControlHeight;
            button.CustomMinimumSize = new(Math.Max(size, button.CustomMinimumSize.X),
                Math.Max(size, button.CustomMinimumSize.Y));
            ApplyButton(button, kind, compact, dashboardStyle);
            button.AddThemeFontSizeOverride("font_size", compact ? WindowTitleFontSize : SectionTitleFontSize);
        }

        public static void ApplyScrollContainer(ScrollContainer scroll)
        {
            scroll.VerticalScrollMode = ScrollContainer.ScrollMode.Auto;
            var vertical = scroll.GetVScrollBar();
            vertical.CustomMinimumSize = new(ScrollBarThickness, 0f);
            ApplyScrollBar(vertical);
            var horizontal = scroll.GetHScrollBar();
            horizontal.CustomMinimumSize = new(0f, ScrollBarThickness);
            ApplyScrollBar(horizontal);
        }

        public static HSeparator Separator()
        {
            var separator = new HSeparator { CustomMinimumSize = new(0f, 9f) };
            ApplySeparator(separator);
            return separator;
        }

        public static void ApplySeparator(HSeparator separator)
        {
            separator.AddThemeStyleboxOverride("separator", new StyleBoxLine
            {
                Color = new(RitsuMetricsThemeRuntime.CurrentPalette.Separator),
                Thickness = 1,
            });
        }

        public static StyleBoxFlat DialogStyle(float padding = 20f)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var style = Box(palette.DialogBg, palette.DialogBorder, 1, Math.Max(7, palette.CornerRadius + 2));
            style.ContentMarginLeft = padding;
            style.ContentMarginTop = padding - 2f;
            style.ContentMarginRight = padding;
            style.ContentMarginBottom = padding - 2f;
            style.ShadowColor = new(0f, 0f, 0f, palette.IsLight ? 0.30f : 0.80f);
            style.ShadowSize = 16;
            return style;
        }

        public static StyleBoxFlat TooltipStyle(Color? accentOverride = null, float horizontalMargin = 10f,
            float verticalMargin = 7f)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var accent = accentOverride ?? new Color(palette.TooltipAccent);
            var radius = Math.Min(6, Math.Max(4, palette.CornerRadius));
            return new()
            {
                BgColor = new(palette.TooltipBg),
                BorderColor = accent with { A = 0.92f },
                BorderWidthTop = 2,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ContentMarginLeft = horizontalMargin,
                ContentMarginTop = verticalMargin,
                ContentMarginRight = horizontalMargin,
                ContentMarginBottom = verticalMargin,
                ShadowColor = new(0f, 0f, 0f, palette.IsLight ? 0.24f : 0.68f),
                ShadowSize = 8,
            };
        }

        public static void ApplyDialogTitle(Label label)
        {
            label.AddThemeFontSizeOverride("font_size", DialogTitleFontSize);
            label.AddThemeColorOverride("font_color", new(RitsuMetricsThemeRuntime.CurrentPalette.TitleText));
        }

        public static void ApplyFieldLabel(Label label)
        {
            label.AddThemeFontSizeOverride("font_size", CaptionFontSize);
            label.AddThemeColorOverride("font_color", new(RitsuMetricsThemeRuntime.CurrentPalette.FieldLabelText));
        }

        public static void ApplySecondaryText(Label label)
        {
            label.AddThemeFontSizeOverride("font_size", SecondaryFontSize);
            label.AddThemeColorOverride("font_color", new(RitsuMetricsThemeRuntime.CurrentPalette.SecondaryText));
        }

        private static void ApplyScrollBar(ScrollBar scrollBar)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            scrollBar.AddThemeStyleboxOverride("scroll", ScrollBox(palette.ScrollTrackBg, palette.ScrollTrackBorder));
            scrollBar.AddThemeStyleboxOverride("scroll_focus",
                ScrollBox(palette.ScrollTrackFocusBg, palette.ScrollTrackFocusBorder));
            scrollBar.AddThemeStyleboxOverride("grabber",
                GrabberBox(palette.ScrollGrabberBg, palette.ScrollGrabberBorder, scrollBar));
            scrollBar.AddThemeStyleboxOverride("grabber_highlight",
                GrabberBox(palette.ScrollGrabberHoverBg, palette.ScrollGrabberHoverBorder, scrollBar));
            scrollBar.AddThemeStyleboxOverride("grabber_pressed",
                GrabberBox(palette.ScrollGrabberPressedBg, palette.ScrollGrabberPressedBorder, scrollBar));
        }

        private static StyleBoxFlat GrabberBox(string background, string border, ScrollBar scrollBar)
        {
            var box = ScrollBox(background, border);
            const float halfMinimumLength = 12f;
            if (scrollBar is VScrollBar)
            {
                box.ContentMarginTop = halfMinimumLength;
                box.ContentMarginBottom = halfMinimumLength;
            }
            else
            {
                box.ContentMarginLeft = halfMinimumLength;
                box.ContentMarginRight = halfMinimumLength;
            }

            return box;
        }

        private static ButtonColors ColorsFor(
            DashboardButtonKind kind,
            DashboardStyleDefinition? style,
            RitsuMetricsUiPalette palette)
        {
            return kind switch
            {
                DashboardButtonKind.Primary => new(
                    palette.PrimaryNormal, palette.PrimaryBorder, palette.PrimaryHover,
                    palette.PrimaryPressed, palette.PrimaryHoverBorder, palette.PrimaryTextColor,
                    palette.PrimaryHoverText),
                DashboardButtonKind.Danger => new(
                    palette.DangerNormal, palette.DangerBorder, palette.DangerHover,
                    palette.DangerPressed, palette.DangerHoverBorder, palette.DangerTextColor,
                    palette.DangerHoverText),
                DashboardButtonKind.Subtle => new(
                    style?.HeaderColor ?? palette.SubtleNormal,
                    palette.SubtleBorder,
                    palette.SubtleHover,
                    style?.TrackColor ?? palette.SubtlePressed,
                    palette.SubtleHoverBorder,
                    style?.SecondaryTextColor ?? palette.SubtleTextColor,
                    palette.SubtleHoverText),
                _ => new(
                    style?.SurfaceColor ?? palette.StandardNormal,
                    palette.StandardBorder,
                    palette.StandardHover,
                    style?.TrackColor ?? palette.StandardPressed,
                    palette.StandardHoverBorder,
                    style?.TextColor ?? palette.StandardTextColor,
                    palette.StandardHoverText),
            };
        }

        private static Color Color(string? value, string fallback)
        {
            return new(value ?? fallback);
        }

        private static StyleBoxFlat Box(string background, string border, int borderWidth, int radius = 5)
        {
            return new()
            {
                BgColor = new(background),
                BorderColor = new(border),
                BorderWidthLeft = borderWidth,
                BorderWidthTop = borderWidth,
                BorderWidthRight = borderWidth,
                BorderWidthBottom = borderWidth,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ContentMarginLeft = 9f,
                ContentMarginTop = 5f,
                ContentMarginRight = 9f,
                ContentMarginBottom = 5f,
            };
        }

        private static StyleBoxFlat ScrollBox(string background, string border)
        {
            return new()
            {
                BgColor = new(background),
                BorderColor = new(border),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 5,
                CornerRadiusTopRight = 5,
                CornerRadiusBottomLeft = 5,
                CornerRadiusBottomRight = 5,
            };
        }

        private sealed record ButtonColors(
            string Normal,
            string Border,
            string Hover,
            string Pressed,
            string HoverBorder,
            string Text,
            string HoverText);
    }
}
