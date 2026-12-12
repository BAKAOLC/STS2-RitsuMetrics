// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using System.Text.Json;
using STS2RitsuMetrics.Api;

namespace STS2RitsuMetrics.Ui
{
    internal sealed record RitsuMetricsPaletteInput(
        string Id,
        string DisplayName,
        int CornerRadius,
        string Canvas,
        string Sidebar,
        string Inset,
        string Panel,
        string Raised,
        string Hover,
        string Overlay,
        string Selected,
        string SelectedHover,
        string Pressed,
        string Primary,
        string Body,
        string Secondary,
        string Muted,
        string Focus,
        string Accent,
        string AccentHover,
        string Border,
        string Divider,
        string Disabled,
        string DisabledBorder,
        string Track,
        string Thumb,
        string ThumbHover,
        string ThumbPressed,
        string Success,
        string Danger,
        string DangerBg,
        string DangerHover,
        string Info,
        string Warning,
        string ModalBackdrop,
        DashboardStyleDefinition DashboardStyle,
        IReadOnlyDictionary<string, string>? ControlOverrides = null);

    internal sealed record RitsuMetricsUiPalette(
        bool IsLight,
        int CornerRadius,
        string PanelBg,
        string PanelBorder,
        string CardBg,
        string CardBorder,
        string HistoryPanelBg,
        string HistoryPanelBorder,
        string HistoryGroupBg,
        string HistoryGroupBorder,
        string HistoryGroupSelectedBg,
        string HistoryGroupSelectedBorder,
        string HistoryBranchIdle,
        string HistoryBranchSelected,
        string DialogBg,
        string DialogBorder,
        string DialogScrim,
        string Separator,
        string TitleText,
        string PrimaryText,
        string FieldLabelText,
        string SecondaryText,
        string MutedText,
        string DisabledText,
        string GripTint,
        string ErrorText,
        string AccentText,
        string DamageValueText,
        string StatusActive,
        string StatusVictory,
        string StatusDefeat,
        string StatusIncomplete,
        string PrimaryNormal,
        string PrimaryBorder,
        string PrimaryHover,
        string PrimaryPressed,
        string PrimaryHoverBorder,
        string PrimaryTextColor,
        string PrimaryHoverText,
        string DangerNormal,
        string DangerBorder,
        string DangerHover,
        string DangerPressed,
        string DangerHoverBorder,
        string DangerTextColor,
        string DangerHoverText,
        string StandardNormal,
        string StandardBorder,
        string StandardHover,
        string StandardPressed,
        string StandardHoverBorder,
        string StandardTextColor,
        string StandardHoverText,
        string SubtleNormal,
        string SubtleBorder,
        string SubtleHover,
        string SubtlePressed,
        string SubtleHoverBorder,
        string SubtleTextColor,
        string SubtleHoverText,
        string FocusBorder,
        string DisabledBg,
        string DisabledBorder,
        string SelectorHoverBg,
        string SelectorHoverBorder,
        string SelectorPressedBg,
        string SelectorPressedBorder,
        string SelectorFocusBg,
        string SelectorFocusBorder,
        string SelectorDisabledBg,
        string SelectorDisabledBorder,
        string SelectorHoverText,
        string SelectorPressedText,
        string SearchFocusBg,
        string SearchFocusBorder,
        string SearchPlaceholder,
        string SearchCaret,
        string SearchSelection,
        string ScrollTrackBg,
        string ScrollTrackBorder,
        string ScrollTrackFocusBg,
        string ScrollTrackFocusBorder,
        string ScrollGrabberBg,
        string ScrollGrabberBorder,
        string ScrollGrabberHoverBg,
        string ScrollGrabberHoverBorder,
        string ScrollGrabberPressedBg,
        string ScrollGrabberPressedBorder,
        string SliderTrackBg,
        string SliderTrackBorder,
        string SliderFillBg,
        string SliderFillBorder,
        string SliderFillHoverBg,
        string SliderFillHoverBorder,
        string SliderFocusBg,
        string SliderFocusBorder,
        string SliderGrabberFill,
        string SliderGrabberBorder,
        string SliderGrabberHoverFill,
        string SliderGrabberHoverBorder,
        string SliderValueBg,
        string SliderValueBorder,
        string SliderValueText,
        string TooltipBg,
        string TooltipBorder,
        string TooltipAccent,
        string TooltipTitle,
        string TooltipText,
        string TooltipMeta,
        string ChartText,
        string ChartSecondary,
        string ChartTrack,
        string ChartHover,
        string ChartGrid,
        string ChartCrosshair,
        string ChartPointHalo,
        string ChartFallbackAccent)
    {
        internal static RitsuMetricsUiPalette Build(RitsuMetricsPaletteInput input)
        {
            ArgumentNullException.ThrowIfNull(input);
            var synthesized = BuildSynthesized(input);
            return ApplyOverrides(synthesized, input.ControlOverrides);
        }

        internal static Dictionary<string, string>? ParseControlOverrides(JsonElement extensionObj)
        {
            if (!extensionObj.TryGetProperty("controls", out var controlsProp) ||
                controlsProp.ValueKind != JsonValueKind.Object)
                return null;

            Dictionary<string, string>? overrides = null;
            foreach (var prop in controlsProp.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.String)
                    continue;
                var raw = prop.Value.GetString();
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                var normalized = NormalizeHex(raw, string.Empty);
                if (normalized.Length != 8)
                    continue;
                overrides ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                overrides[prop.Name] = normalized;
            }

            return overrides;
        }

        internal static RitsuMetricsPaletteInput ParseThemeJson(string json, RitsuMetricsPaletteInput? fallback = null)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var id = ReadString(root, "id", fallback?.Id ?? "custom");
            var displayName = ReadString(root, "displayName", fallback?.DisplayName ?? id);
            var hasPalette = root.TryGetProperty("palette", out var pal) && pal.ValueKind == JsonValueKind.Object;

            string P(string key, string fb) =>
                hasPalette ? NormalizeHex(ReadString(pal, key, fb), fb) : NormalizeHex(fb, fb);

            var canvas = P("canvas", fallback?.Canvas ?? "151B25FF");
            var sidebar = P("sidebar", fallback?.Sidebar ?? "111720FF");
            var inset = P("inset", fallback?.Inset ?? "0D121AFF");
            var panel = P("panel", fallback?.Panel ?? "1D2633FF");
            var raised = P("raised", fallback?.Raised ?? "263242FF");
            var hover = P("hover", fallback?.Hover ?? "304055FF");
            var overlay = P("overlay", fallback?.Overlay ?? "253143FF");
            var selected = P("selected", fallback?.Selected ?? "203B54FF");
            var selectedHover = P("selectedHover", fallback?.SelectedHover ?? "294B68FF");
            var pressed = P("pressed", fallback?.Pressed ?? "315A7BFF");
            var primary = P("primary", fallback?.Primary ?? "F2F5FAFF");
            var body = P("body", fallback?.Body ?? "DCE4EFFF");
            var secondary = P("secondary", fallback?.Secondary ?? "BBC8D9FF");
            var muted = P("muted", fallback?.Muted ?? "A0AEC2FF");
            var focus = P("focus", fallback?.Focus ?? "D8EEFFFF");
            var accent = P("accent", fallback?.Accent ?? "8AC8F2FF");
            var accentHover = P("accentHover", fallback?.AccentHover ?? "B5DFFFFF");
            var border = P("border", fallback?.Border ?? "4A5D76FF");
            var divider = P("divider", fallback?.Divider ?? "35445AFF");
            var disabled = P("disabled", fallback?.Disabled ?? "1A222EFF");
            var disabledBorder = P("disabledBorder", fallback?.DisabledBorder ?? "3B4A60FF");
            var track = P("track", fallback?.Track ?? "465A73FF");
            var thumb = P("thumb", fallback?.Thumb ?? "3B6A8BFF");
            var thumbHover = P("thumbHover", fallback?.ThumbHover ?? "497EA1FF");
            var thumbPressed = P("thumbPressed", fallback?.ThumbPressed ?? "5591B8FF");
            var success = P("success", fallback?.Success ?? "5BD27FFF");
            var danger = P("danger", fallback?.Danger ?? "FF5968FF");
            var dangerBg = P("dangerBg", fallback?.DangerBg ?? "45272CFF");
            var dangerHover = P("dangerHover", fallback?.DangerHover ?? "5C3339FF");
            var info = P("info", fallback?.Info ?? "42A8E8FF");
            var warning = P("warning", fallback?.Warning ?? "E8C65AFF");
            var modalBackdrop = P("modalBackdrop", fallback?.ModalBackdrop ?? "0000009E");

            var cornerRadius = id.Contains("rounded", StringComparison.OrdinalIgnoreCase) ? 8 : 5;
            var bgHex = WithAlpha(canvas, 0.94f);
            var headerHex = WithAlpha(sidebar, 0.97f);
            var surfaceHex = WithAlpha(panel, 0.90f);
            var trackHex = WithAlpha(inset, 0.94f);
            var borderHex = WithAlpha(border, 0.90f);
            var textHex = primary;
            var secondaryHex = secondary;
            var positiveHex = success;
            var negativeHex = danger;
            var warningHex = warning;
            string[] accents = [negativeHex, accent, positiveHex, warningHex, info, accentHover];
            var rowHeight = 34;
            var fontSize = 15;
            Dictionary<string, string>? controlOverrides = null;

            if (root.TryGetProperty("extensions", out var extensions) &&
                extensions.ValueKind == JsonValueKind.Object &&
                extensions.TryGetProperty("ritsumetrics", out var ext) &&
                ext.ValueKind == JsonValueKind.Object)
            {
                cornerRadius = ReadInt(ext, "cornerRadius", cornerRadius);
                bgHex = NormalizeHex(ReadString(ext, "backgroundColor", bgHex), bgHex);
                headerHex = NormalizeHex(ReadString(ext, "headerColor", headerHex), headerHex);
                surfaceHex = NormalizeHex(ReadString(ext, "surfaceColor", surfaceHex), surfaceHex);
                trackHex = NormalizeHex(ReadString(ext, "trackColor", trackHex), trackHex);
                borderHex = NormalizeHex(ReadString(ext, "borderColor", borderHex), borderHex);
                textHex = NormalizeHex(ReadString(ext, "textColor", textHex), textHex);
                secondaryHex = NormalizeHex(ReadString(ext, "secondaryTextColor", secondaryHex), secondaryHex);
                positiveHex = NormalizeHex(ReadString(ext, "positiveColor", positiveHex), positiveHex);
                negativeHex = NormalizeHex(ReadString(ext, "negativeColor", negativeHex), negativeHex);
                warningHex = NormalizeHex(ReadString(ext, "warningColor", warningHex), warningHex);
                rowHeight = ReadInt(ext, "rowHeight", rowHeight);
                fontSize = ReadInt(ext, "fontSize", fontSize);
                if (ext.TryGetProperty("accentColors", out var accentsProp) &&
                    accentsProp.ValueKind == JsonValueKind.Array)
                {
                    var parsed = new List<string>();
                    foreach (var item in accentsProp.EnumerateArray())
                        if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                            parsed.Add(NormalizeHex(item.GetString()!, accent));
                    if (parsed.Count > 0)
                        accents = [.. parsed];
                }

                controlOverrides = ParseControlOverrides(ext);
            }

            var style = new DashboardStyleDefinition
            {
                Id = id,
                Name = displayName,
                BackgroundColor = bgHex,
                HeaderColor = headerHex,
                SurfaceColor = surfaceHex,
                TrackColor = trackHex,
                BorderColor = borderHex,
                TextColor = textHex,
                SecondaryTextColor = secondaryHex,
                PositiveColor = positiveHex,
                NegativeColor = negativeHex,
                WarningColor = warningHex,
                AccentColors = accents,
                RowHeight = rowHeight,
                FontSize = fontSize,
            };

            return new(
                id, displayName, cornerRadius,
                canvas, sidebar, inset, panel, raised, hover, overlay, selected, selectedHover, pressed,
                primary, body, secondary, muted, focus, accent, accentHover, border, divider,
                disabled, disabledBorder, track, thumb, thumbHover, thumbPressed,
                success, danger, dangerBg, dangerHover, info, warning, modalBackdrop, style, controlOverrides);
        }

        private static RitsuMetricsUiPalette ApplyOverrides(
            RitsuMetricsUiPalette p,
            IReadOnlyDictionary<string, string>? overrides)
        {
            if (overrides is not { Count: > 0 })
                return p;

            string O(string key, string current) =>
                overrides.TryGetValue(key, out var raw) ? NormalizeHex(raw, current) : current;

            return p with
            {
                PanelBg = O("panelBg", p.PanelBg),
                PanelBorder = O("panelBorder", p.PanelBorder),
                CardBg = O("cardBg", p.CardBg),
                CardBorder = O("cardBorder", p.CardBorder),
                HistoryPanelBg = O("historyPanelBg", p.HistoryPanelBg),
                HistoryPanelBorder = O("historyPanelBorder", p.HistoryPanelBorder),
                HistoryGroupBg = O("historyGroupBg", p.HistoryGroupBg),
                HistoryGroupBorder = O("historyGroupBorder", p.HistoryGroupBorder),
                HistoryGroupSelectedBg = O("historyGroupSelectedBg", p.HistoryGroupSelectedBg),
                HistoryGroupSelectedBorder = O("historyGroupSelectedBorder", p.HistoryGroupSelectedBorder),
                HistoryBranchIdle = O("historyBranchIdle", p.HistoryBranchIdle),
                HistoryBranchSelected = O("historyBranchSelected", p.HistoryBranchSelected),
                DialogBg = O("dialogBg", p.DialogBg),
                DialogBorder = O("dialogBorder", p.DialogBorder),
                DialogScrim = O("dialogScrim", p.DialogScrim),
                Separator = O("separator", p.Separator),
                TitleText = O("titleText", p.TitleText),
                PrimaryText = O("primaryText", p.PrimaryText),
                FieldLabelText = O("fieldLabelText", p.FieldLabelText),
                SecondaryText = O("secondaryText", p.SecondaryText),
                MutedText = O("mutedText", p.MutedText),
                DisabledText = O("disabledText", p.DisabledText),
                GripTint = O("gripTint", p.GripTint),
                ErrorText = O("errorText", p.ErrorText),
                AccentText = O("accentText", p.AccentText),
                DamageValueText = O("damageValueText", p.DamageValueText),
                StatusActive = O("statusActive", p.StatusActive),
                StatusVictory = O("statusVictory", p.StatusVictory),
                StatusDefeat = O("statusDefeat", p.StatusDefeat),
                StatusIncomplete = O("statusIncomplete", p.StatusIncomplete),
                PrimaryNormal = O("primaryNormal", p.PrimaryNormal),
                PrimaryBorder = O("primaryBorder", p.PrimaryBorder),
                PrimaryHover = O("primaryHover", p.PrimaryHover),
                PrimaryPressed = O("primaryPressed", p.PrimaryPressed),
                PrimaryHoverBorder = O("primaryHoverBorder", p.PrimaryHoverBorder),
                PrimaryTextColor = O("primaryTextColor", p.PrimaryTextColor),
                PrimaryHoverText = O("primaryHoverText", p.PrimaryHoverText),
                DangerNormal = O("dangerNormal", p.DangerNormal),
                DangerBorder = O("dangerBorder", p.DangerBorder),
                DangerHover = O("dangerHover", p.DangerHover),
                DangerPressed = O("dangerPressed", p.DangerPressed),
                DangerHoverBorder = O("dangerHoverBorder", p.DangerHoverBorder),
                DangerTextColor = O("dangerTextColor", p.DangerTextColor),
                DangerHoverText = O("dangerHoverText", p.DangerHoverText),
                StandardNormal = O("standardNormal", p.StandardNormal),
                StandardBorder = O("standardBorder", p.StandardBorder),
                StandardHover = O("standardHover", p.StandardHover),
                StandardPressed = O("standardPressed", p.StandardPressed),
                StandardHoverBorder = O("standardHoverBorder", p.StandardHoverBorder),
                StandardTextColor = O("standardTextColor", p.StandardTextColor),
                StandardHoverText = O("standardHoverText", p.StandardHoverText),
                SubtleNormal = O("subtleNormal", p.SubtleNormal),
                SubtleBorder = O("subtleBorder", p.SubtleBorder),
                SubtleHover = O("subtleHover", p.SubtleHover),
                SubtlePressed = O("subtlePressed", p.SubtlePressed),
                SubtleHoverBorder = O("subtleHoverBorder", p.SubtleHoverBorder),
                SubtleTextColor = O("subtleTextColor", p.SubtleTextColor),
                SubtleHoverText = O("subtleHoverText", p.SubtleHoverText),
                FocusBorder = O("focusBorder", p.FocusBorder),
                DisabledBg = O("disabledBg", p.DisabledBg),
                DisabledBorder = O("disabledBorder", p.DisabledBorder),
                SelectorHoverBg = O("selectorHoverBg", p.SelectorHoverBg),
                SelectorHoverBorder = O("selectorHoverBorder", p.SelectorHoverBorder),
                SelectorPressedBg = O("selectorPressedBg", p.SelectorPressedBg),
                SelectorPressedBorder = O("selectorPressedBorder", p.SelectorPressedBorder),
                SelectorFocusBg = O("selectorFocusBg", p.SelectorFocusBg),
                SelectorFocusBorder = O("selectorFocusBorder", p.SelectorFocusBorder),
                SelectorDisabledBg = O("selectorDisabledBg", p.SelectorDisabledBg),
                SelectorDisabledBorder = O("selectorDisabledBorder", p.SelectorDisabledBorder),
                SelectorHoverText = O("selectorHoverText", p.SelectorHoverText),
                SelectorPressedText = O("selectorPressedText", p.SelectorPressedText),
                SearchFocusBg = O("searchFocusBg", p.SearchFocusBg),
                SearchFocusBorder = O("searchFocusBorder", p.SearchFocusBorder),
                SearchPlaceholder = O("searchPlaceholder", p.SearchPlaceholder),
                SearchCaret = O("searchCaret", p.SearchCaret),
                SearchSelection = O("searchSelection", p.SearchSelection),
                ScrollTrackBg = O("scrollTrackBg", p.ScrollTrackBg),
                ScrollTrackBorder = O("scrollTrackBorder", p.ScrollTrackBorder),
                ScrollTrackFocusBg = O("scrollTrackFocusBg", p.ScrollTrackFocusBg),
                ScrollTrackFocusBorder = O("scrollTrackFocusBorder", p.ScrollTrackFocusBorder),
                ScrollGrabberBg = O("scrollGrabberBg", p.ScrollGrabberBg),
                ScrollGrabberBorder = O("scrollGrabberBorder", p.ScrollGrabberBorder),
                ScrollGrabberHoverBg = O("scrollGrabberHoverBg", p.ScrollGrabberHoverBg),
                ScrollGrabberHoverBorder = O("scrollGrabberHoverBorder", p.ScrollGrabberHoverBorder),
                ScrollGrabberPressedBg = O("scrollGrabberPressedBg", p.ScrollGrabberPressedBg),
                ScrollGrabberPressedBorder = O("scrollGrabberPressedBorder", p.ScrollGrabberPressedBorder),
                SliderTrackBg = O("sliderTrackBg", p.SliderTrackBg),
                SliderTrackBorder = O("sliderTrackBorder", p.SliderTrackBorder),
                SliderFillBg = O("sliderFillBg", p.SliderFillBg),
                SliderFillBorder = O("sliderFillBorder", p.SliderFillBorder),
                SliderFillHoverBg = O("sliderFillHoverBg", p.SliderFillHoverBg),
                SliderFillHoverBorder = O("sliderFillHoverBorder", p.SliderFillHoverBorder),
                SliderFocusBg = O("sliderFocusBg", p.SliderFocusBg),
                SliderFocusBorder = O("sliderFocusBorder", p.SliderFocusBorder),
                SliderGrabberFill = O("sliderGrabberFill", p.SliderGrabberFill),
                SliderGrabberBorder = O("sliderGrabberBorder", p.SliderGrabberBorder),
                SliderGrabberHoverFill = O("sliderGrabberHoverFill", p.SliderGrabberHoverFill),
                SliderGrabberHoverBorder = O("sliderGrabberHoverBorder", p.SliderGrabberHoverBorder),
                SliderValueBg = O("sliderValueBg", p.SliderValueBg),
                SliderValueBorder = O("sliderValueBorder", p.SliderValueBorder),
                SliderValueText = O("sliderValueText", p.SliderValueText),
                TooltipBg = O("tooltipBg", p.TooltipBg),
                TooltipBorder = O("tooltipBorder", p.TooltipBorder),
                TooltipAccent = O("tooltipAccent", p.TooltipAccent),
                TooltipTitle = O("tooltipTitle", p.TooltipTitle),
                TooltipText = O("tooltipText", p.TooltipText),
                TooltipMeta = O("tooltipMeta", p.TooltipMeta),
                ChartText = O("chartText", p.ChartText),
                ChartSecondary = O("chartSecondary", p.ChartSecondary),
                ChartTrack = O("chartTrack", p.ChartTrack),
                ChartHover = O("chartHover", p.ChartHover),
                ChartGrid = O("chartGrid", p.ChartGrid),
                ChartCrosshair = O("chartCrosshair", p.ChartCrosshair),
                ChartPointHalo = O("chartPointHalo", p.ChartPointHalo),
                ChartFallbackAccent = O("chartFallbackAccent", p.ChartFallbackAccent),
            };
        }

        private static RitsuMetricsUiPalette BuildSynthesized(RitsuMetricsPaletteInput input)
        {
            var style = input.DashboardStyle;
            var canvasOpaque = WithAlpha(input.Canvas, 1f);
            var isLight = RelativeLuminance(canvasOpaque) >= 0.42d;

            // High-opacity structural surfaces (remain solid and crisp even when floating windows are translucent)
            var panelBg = WithAlpha(Blend(input.Canvas, input.Overlay, 0.25f), 0.97f);
            var panelBorder = WithAlpha(input.Border, 0.90f);
            var cardBg = WithAlpha(input.Panel, 0.94f);
            var cardBorder = WithAlpha(Blend(input.Border, input.Divider, 0.45f), 0.85f);
            var historyPanelBg = WithAlpha(Blend(input.Canvas, input.Panel, 0.45f), 0.96f);
            var historyPanelBorder = WithAlpha(Blend(input.Border, input.Divider, 0.40f), 0.88f);
            var historyGroupBg = WithAlpha(Blend(input.Canvas, input.Sidebar, 0.55f), 0.92f);
            var historyGroupBorder = WithAlpha(input.Divider, 0.85f);
            var historyGroupSelBg = isLight
                ? WithAlpha(Blend(input.Panel, input.Selected, 0.55f), 0.96f)
                : WithAlpha(Blend(input.Canvas, input.Selected, 0.65f), 0.95f);
            var historyGroupSelBorder = WithAlpha(input.Accent, 0.90f);

            var dialogBg = WithAlpha(Blend(input.Overlay, input.Canvas, 0.35f), 0.99f);
            var dialogBorder = WithAlpha(Blend(input.Border, input.Accent, 0.25f), 0.96f);
            var dialogScrim = isLight ? "14120F80" : "03070DCC";
            var separator = WithAlpha(input.Divider, 0.82f);

            // Text colors with guaranteed contrast against canvas/panel/dialog
            var baseSurface = CompositeOver(cardBg, canvasOpaque);
            var titleText = EnsureReadableText(input.Primary, baseSurface, 7.0d);
            var primaryText = EnsureReadableText(input.Body, baseSurface, 6.0d);
            var fieldLabelText = EnsureReadableText(Blend(input.Body, input.Secondary, 0.45f), baseSurface, 5.0d);
            var secondaryText = EnsureReadableText(input.Secondary, baseSurface, 4.6d);
            var mutedText = EnsureReadableText(input.Muted, baseSurface, 4.5d);
            var disabledSurface = CompositeOver(WithAlpha(input.Disabled, 0.92f), canvasOpaque);
            var disabledText = EnsureReadableText(input.Muted, disabledSurface, 3.2d);
            var gripTint = EnsureReadableText(Blend(input.Secondary, input.Muted, 0.35f),
                CompositeOver(WithAlpha(input.Sidebar, 0.96f), canvasOpaque), 4.0d);
            var errorText = EnsureReadableText(input.Danger, baseSurface, 4.6d);
            var accentText = EnsureReadableText(input.Accent, baseSurface, 4.6d);
            var damageValueText = EnsureReadableText(style.NegativeColor, baseSurface, 4.5d);

            var statusActive = EnsureReadableText(input.Info, historyGroupBg, 4.5d);
            var statusVictory = EnsureReadableText(input.Success, historyGroupBg, 4.5d);
            var statusDefeat = EnsureReadableText(input.Danger, historyGroupBg, 4.5d);
            var statusIncomplete = EnsureReadableText(input.Secondary, historyGroupBg, 4.5d);

            // Primary button: crisp, unmistakably filled, >= 6.0:1 text contrast on both dark & light themes
            string primaryNormal, primaryBorder, primaryHover, primaryPressed, primaryHoverBorder, primaryTextColor,
                primaryHoverText;
            if (isLight)
            {
                var deepFill = AdjustForContrastAgainstWhite(input.Accent, 5.6d);
                primaryNormal = WithAlpha(deepFill, 0.98f);
                primaryBorder = WithAlpha(ShiftLightness(deepFill, -0.06f), 1f);
                primaryHover = WithAlpha(ShiftLightness(deepFill, -0.08f), 1f);
                primaryPressed = WithAlpha(ShiftLightness(deepFill, -0.14f), 1f);
                primaryHoverBorder = WithAlpha(ShiftLightness(deepFill, -0.18f), 1f);
                primaryTextColor = "FFFFFFFF";
                primaryHoverText = "FFFFFFFF";
            }
            else
            {
                var baseFill = Blend(input.Selected, input.Accent, 0.16f);
                baseFill = CapLuminance(baseFill, 0.085d);
                var hoverFill = CapLuminance(Blend(input.SelectedHover, input.Accent, 0.22f), 0.125d);
                var pressedFill = CapLuminance(Blend(baseFill, input.Inset, 0.18f), 0.065d);
                primaryNormal = WithAlpha(baseFill, 0.98f);
                primaryBorder = WithAlpha(Blend(input.Accent, baseFill, 0.22f), 1f);
                primaryHover = WithAlpha(hoverFill, 1f);
                primaryPressed = WithAlpha(pressedFill, 1f);
                primaryHoverBorder = WithAlpha(input.AccentHover, 1f);
                primaryTextColor = EnsureReadableText(Blend("FFFFFFFF", input.Primary, 0.35f), primaryNormal, 7.5d);
                primaryHoverText = EnsureReadableText("FFFFFFFF", primaryHover, 7.0d);
            }

            // Danger button: crisp rich crimson fill with guaranteed contrast
            string dangerNormal, dangerBorder, dangerHover, dangerPressed, dangerHoverBorder, dangerTextColor,
                dangerHoverText;
            if (isLight)
            {
                var deepDanger = AdjustForContrastAgainstWhite(input.Danger, 5.6d);
                dangerNormal = WithAlpha(deepDanger, 0.98f);
                dangerBorder = WithAlpha(ShiftLightness(deepDanger, -0.06f), 1f);
                dangerHover = WithAlpha(ShiftLightness(deepDanger, -0.08f), 1f);
                dangerPressed = WithAlpha(ShiftLightness(deepDanger, -0.14f), 1f);
                dangerHoverBorder = WithAlpha(ShiftLightness(deepDanger, -0.18f), 1f);
                dangerTextColor = "FFFFFFFF";
                dangerHoverText = "FFFFFFFF";
            }
            else
            {
                var baseDanger = CapLuminance(input.DangerBg, 0.065d);
                var hoverDanger = CapLuminance(input.DangerHover, 0.105d);
                var pressedDanger = CapLuminance(Blend(baseDanger, input.Inset, 0.25f), 0.05d);
                dangerNormal = WithAlpha(baseDanger, 0.96f);
                dangerBorder = WithAlpha(Blend(input.Danger, baseDanger, 0.35f), 1f);
                dangerHover = WithAlpha(hoverDanger, 1f);
                dangerPressed = WithAlpha(pressedDanger, 0.98f);
                dangerHoverBorder = WithAlpha(input.Danger, 1f);
                dangerTextColor = EnsureReadableText("FFE6ECFF", dangerNormal, 7.5d);
                dangerHoverText = EnsureReadableText("FFFFFFFF", dangerHover, 7.0d);
            }

            // Standard & Subtle buttons
            var stdNormal = WithAlpha(input.Raised, 0.95f);
            var stdBorder = WithAlpha(Blend(input.Border, input.Divider, 0.25f), 0.92f);
            var stdHover = WithAlpha(input.Hover, 0.98f);
            var stdPressed = WithAlpha(isLight ? input.Pressed : input.Inset, 0.98f);
            var stdHoverBorder = WithAlpha(input.Accent, 0.96f);
            var stdText = EnsureReadableText(input.Primary, CompositeOver(stdNormal, canvasOpaque), 6.0d);
            var stdHoverText = EnsureReadableText(isLight ? input.Primary : "FFFFFFFF",
                CompositeOver(stdHover, canvasOpaque), 6.0d);

            var subNormal = WithAlpha(input.Sidebar, 0.93f);
            var subBorder = WithAlpha(Blend(input.Border, input.Divider, 0.45f), 0.88f);
            var subHover = WithAlpha(input.Hover, 0.96f);
            var subPressed = WithAlpha(isLight ? input.Pressed : input.Inset, 0.96f);
            var subHoverBorder = WithAlpha(Blend(input.Accent, input.Border, 0.25f), 0.94f);
            var subText = EnsureReadableText(Blend(input.Body, input.Secondary, 0.30f),
                CompositeOver(subNormal, canvasOpaque), 5.2d);
            var subHoverText = EnsureReadableText(isLight ? input.Primary : "FFFFFFFF",
                CompositeOver(subHover, canvasOpaque), 5.8d);

            var focusBorder = WithAlpha(input.Focus, 1f);
            var disabledBg = WithAlpha(input.Disabled, 0.82f);
            var disabledBorder = WithAlpha(input.DisabledBorder, 0.72f);

            // Selector & Search
            var selHoverBg = WithAlpha(input.Hover, 0.97f);
            var selHoverBorder = WithAlpha(input.Accent, 0.94f);
            var selPressedBg = WithAlpha(isLight ? input.Pressed : Blend(input.Hover, input.Selected, 0.45f), 0.98f);
            var selPressedBorder = WithAlpha(input.AccentHover, 1f);
            var selFocusBg = WithAlpha(Blend(input.Inset, input.Hover, 0.35f), 0.96f);
            var selFocusBorder = WithAlpha(input.Focus, 1f);
            var selDisabledBg = WithAlpha(input.Disabled, 0.86f);
            var selDisabledBorder = WithAlpha(input.DisabledBorder, 0.75f);
            var selHoverText = EnsureReadableText(isLight ? input.Primary : "FFFFFFFF",
                CompositeOver(selHoverBg, canvasOpaque), 6.0d);
            var selPressedText = EnsureReadableText(isLight ? input.Primary : "FFFFFFFF",
                CompositeOver(selPressedBg, canvasOpaque), 6.0d);

            var searchFocusBg = WithAlpha(Blend(input.Inset, input.Panel, 0.30f), 0.98f);
            var searchFocusBorder = WithAlpha(input.Focus, 1f);
            var searchPlaceholder = EnsureReadableText(input.Muted,
                CompositeOver(WithAlpha(input.Inset, 0.94f), canvasOpaque), 3.6d);
            var searchCaret = WithAlpha(input.Accent, 1f);
            var searchSelection = WithAlpha(input.Selected, 0.85f);

            // ScrollBars
            var scrollTrackBg = WithAlpha(input.Track, 0.85f);
            var scrollTrackBorder = WithAlpha(input.Divider, 0.88f);
            var scrollTrackFocusBg = WithAlpha(Blend(input.Track, input.Hover, 0.35f), 0.92f);
            var scrollTrackFocusBorder = WithAlpha(input.Accent, 0.92f);
            var scrollGrabberBg = WithAlpha(input.Thumb, 0.90f);
            var scrollGrabberBorder = WithAlpha(Blend(input.Thumb, input.Border, 0.35f), 0.95f);
            var scrollGrabberHoverBg = WithAlpha(input.ThumbHover, 0.96f);
            var scrollGrabberHoverBorder = WithAlpha(input.Accent, 1f);
            var scrollGrabberPressedBg = WithAlpha(input.ThumbPressed, 1f);
            var scrollGrabberPressedBorder = WithAlpha(input.AccentHover, 1f);

            // Sliders
            var sliderTrackBg = WithAlpha(input.Inset, 0.95f);
            var sliderTrackBorder = WithAlpha(input.Border, 0.88f);
            var sliderFillBg = isLight
                ? WithAlpha(Blend(input.Accent, input.Selected, 0.25f), 0.95f)
                : WithAlpha(Blend(input.Selected, input.Accent, 0.38f), 0.96f);
            var sliderFillBorder = WithAlpha(input.Accent, 0.95f);
            var sliderFillHoverBg = isLight
                ? WithAlpha(input.AccentHover, 0.98f)
                : WithAlpha(Blend(input.SelectedHover, input.Accent, 0.48f), 0.98f);
            var sliderFillHoverBorder = WithAlpha(input.AccentHover, 1f);
            var sliderFocusBg = WithAlpha(Blend(input.Inset, input.Selected, 0.35f), 0.95f);
            var sliderFocusBorder = WithAlpha(input.Focus, 1f);
            var sliderGrabberFill = WithAlpha(input.Accent, 1f);
            var sliderGrabberBorder = isLight ? WithAlpha(input.Panel, 1f) : "FFFFFFFF";
            var sliderGrabberHoverFill = WithAlpha(input.AccentHover, 1f);
            var sliderGrabberHoverBorder = isLight ? WithAlpha(input.Primary, 1f) : "FFFFFFFF";
            var sliderValueBg = WithAlpha(input.Inset, 0.96f);
            var sliderValueBorder = WithAlpha(input.Border, 0.90f);
            var sliderValueText = EnsureReadableText(input.Primary,
                CompositeOver(sliderValueBg, canvasOpaque), 6.0d);

            // Unified Line-Chart-Style Tooltips (crisp high-opacity card + 2px accent top stripe)
            var tooltipBg = WithAlpha(Blend(input.Overlay, input.Canvas, isLight ? 0.15f : 0.45f), 0.97f);
            var tooltipOpaque = CompositeOver(tooltipBg, canvasOpaque);
            var tooltipBorder = WithAlpha(Blend(input.Border, input.Divider, 0.30f), 0.92f);
            var tooltipAccent = WithAlpha(input.Accent, 1f);
            var tooltipTitle = EnsureReadableText(Blend(input.Body, input.Secondary, 0.35f), tooltipOpaque, 5.2d);
            var tooltipText = EnsureReadableText(input.Primary, tooltipOpaque, 7.0d);
            var tooltipMeta = EnsureReadableText(input.Secondary, tooltipOpaque, 4.6d);

            // Charts
            var chartText = EnsureReadableText(input.Primary, baseSurface, 6.0d);
            var chartSecondary = EnsureReadableText(input.Secondary, baseSurface, 4.6d);
            var chartTrack = WithAlpha(input.Inset, isLight ? 0.92f : 0.90f);
            var chartHover = WithAlpha(input.Accent, isLight ? 0.18f : 0.24f);
            var chartGrid = WithAlpha(input.Divider, isLight ? 0.65f : 0.48f);
            var chartCrosshair = WithAlpha(input.Primary, 0.65f);
            var chartPointHalo = WithAlpha(input.Panel, 0.96f);
            var chartFallbackAccent = WithAlpha(input.Accent, 1f);

            var historyBranchIdle = WithAlpha(input.Divider, 0.90f);
            var historyBranchSelected = WithAlpha(input.Accent, 1f);

            return new(
                isLight,
                input.CornerRadius,
                panelBg, panelBorder,
                cardBg, cardBorder,
                historyPanelBg, historyPanelBorder,
                historyGroupBg, historyGroupBorder,
                historyGroupSelBg, historyGroupSelBorder,
                historyBranchIdle, historyBranchSelected,
                dialogBg, dialogBorder, dialogScrim,
                separator,
                titleText, primaryText, fieldLabelText, secondaryText, mutedText, disabledText,
                gripTint, errorText, accentText, damageValueText,
                statusActive, statusVictory, statusDefeat, statusIncomplete,
                primaryNormal, primaryBorder, primaryHover, primaryPressed, primaryHoverBorder,
                primaryTextColor, primaryHoverText,
                dangerNormal, dangerBorder, dangerHover, dangerPressed, dangerHoverBorder,
                dangerTextColor, dangerHoverText,
                stdNormal, stdBorder, stdHover, stdPressed, stdHoverBorder, stdText, stdHoverText,
                subNormal, subBorder, subHover, subPressed, subHoverBorder, subText, subHoverText,
                focusBorder, disabledBg, disabledBorder,
                selHoverBg, selHoverBorder, selPressedBg, selPressedBorder,
                selFocusBg, selFocusBorder, selDisabledBg, selDisabledBorder,
                selHoverText, selPressedText,
                searchFocusBg, searchFocusBorder, searchPlaceholder, searchCaret, searchSelection,
                scrollTrackBg, scrollTrackBorder, scrollTrackFocusBg, scrollTrackFocusBorder,
                scrollGrabberBg, scrollGrabberBorder, scrollGrabberHoverBg, scrollGrabberHoverBorder,
                scrollGrabberPressedBg, scrollGrabberPressedBorder,
                sliderTrackBg, sliderTrackBorder, sliderFillBg, sliderFillBorder,
                sliderFillHoverBg, sliderFillHoverBorder, sliderFocusBg, sliderFocusBorder,
                sliderGrabberFill, sliderGrabberBorder, sliderGrabberHoverFill, sliderGrabberHoverBorder,
                sliderValueBg, sliderValueBorder, sliderValueText,
                tooltipBg, tooltipBorder, tooltipAccent, tooltipTitle, tooltipText, tooltipMeta,
                chartText, chartSecondary, chartTrack, chartHover, chartGrid, chartCrosshair,
                chartPointHalo, chartFallbackAccent);
        }

        internal static double ContrastRatio(string foregroundHex, string backgroundHex)
        {
            var bg = ParseRgba(backgroundHex);
            var fg = CompositeRgba(ParseRgba(foregroundHex), bg);
            var l1 = RelativeLuminance(fg);
            var l2 = RelativeLuminance(bg);
            var lighter = Math.Max(l1, l2);
            var darker = Math.Min(l1, l2);
            return (lighter + 0.05d) / (darker + 0.05d);
        }

        internal static double RelativeLuminance(string hex)
        {
            return RelativeLuminance(ParseRgba(hex));
        }

        internal static string CompositeOver(string foregroundHex, string backgroundHex)
        {
            return FormatRgba(CompositeRgba(ParseRgba(foregroundHex), ParseRgba(backgroundHex)));
        }

        internal static string EnsureReadableText(string candidateHex, string backgroundHex, double minRatio)
        {
            var bg = ParseRgba(backgroundHex);
            var cand = ParseRgba(candidateHex) with { A = 1f };
            if (ContrastRatio(cand, bg) >= minRatio)
                return FormatRgba(cand);

            var bgLum = RelativeLuminance(bg);
            var target = bgLum < 0.42d
                ? new Rgba(1f, 1f, 1f, 1f)
                : new Rgba(0.08f, 0.07f, 0.06f, 1f);

            var lo = 0f;
            var hi = 1f;
            var best = target;
            for (var step = 0; step < 10; step++)
            {
                var mid = (lo + hi) * 0.5f;
                var mixed = Lerp(cand, target, mid);
                if (ContrastRatio(mixed, bg) >= minRatio)
                {
                    best = mixed;
                    hi = mid;
                }
                else
                {
                    lo = mid;
                }
            }

            return FormatRgba(best);
        }

        internal static string WithAlpha(string hex, float alpha)
        {
            var c = ParseRgba(hex);
            return FormatRgba(c with { A = Math.Clamp(alpha, 0f, 1f) });
        }

        internal static string Blend(string aHex, string bHex, float t)
        {
            return FormatRgba(Lerp(ParseRgba(aHex), ParseRgba(bHex), Math.Clamp(t, 0f, 1f)));
        }

        internal static string NormalizeHex(string? raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return fallback;
            var s = raw.Trim();
            if (s.StartsWith('#'))
                s = s[1..];
            if (s.Length == 6 && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
                return s.ToUpperInvariant() + "FF";
            if (s.Length == 8 && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
                return s.ToUpperInvariant();
            return fallback;
        }

        private static string CapLuminance(string hex, double maxLuminance)
        {
            var c = ParseRgba(hex) with { A = 1f };
            var lum = RelativeLuminance(c);
            if (lum <= maxLuminance)
                return FormatRgba(c);

            var lo = 0f;
            var hi = 1f;
            var best = new Rgba(0f, 0f, 0f, 1f);
            for (var step = 0; step < 10; step++)
            {
                var mid = (lo + hi) * 0.5f;
                var scaled = new Rgba(c.R * mid, c.G * mid, c.B * mid, 1f);
                if (RelativeLuminance(scaled) <= maxLuminance)
                {
                    best = scaled;
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            return FormatRgba(best);
        }

        private static string AdjustForContrastAgainstWhite(string hex, double minRatio)
        {
            var c = ParseRgba(hex) with { A = 1f };
            var white = new Rgba(1f, 1f, 1f, 1f);
            if (ContrastRatio(white, c) >= minRatio)
                return FormatRgba(c);

            var lo = 0f;
            var hi = 1f;
            var best = new Rgba(0.12f, 0.12f, 0.12f, 1f);
            for (var step = 0; step < 10; step++)
            {
                var mid = (lo + hi) * 0.5f;
                var darkened = new Rgba(c.R * mid, c.G * mid, c.B * mid, 1f);
                if (ContrastRatio(white, darkened) >= minRatio)
                {
                    best = darkened;
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            return FormatRgba(best);
        }

        private static string ShiftLightness(string hex, float delta)
        {
            var c = ParseRgba(hex);
            var target = delta >= 0f ? new Rgba(1f, 1f, 1f, c.A) : new Rgba(0f, 0f, 0f, c.A);
            return FormatRgba(Lerp(c, target, Math.Clamp(MathF.Abs(delta), 0f, 1f)));
        }

        private static double ContrastRatio(Rgba fg, Rgba bg)
        {
            var composite = CompositeRgba(fg, bg);
            var l1 = RelativeLuminance(composite);
            var l2 = RelativeLuminance(bg);
            return (Math.Max(l1, l2) + 0.05d) / (Math.Min(l1, l2) + 0.05d);
        }

        private static Rgba CompositeRgba(Rgba fg, Rgba bg)
        {
            var a = Math.Clamp(fg.A, 0f, 1f);
            return new(
                fg.R * a + bg.R * (1f - a),
                fg.G * a + bg.G * (1f - a),
                fg.B * a + bg.B * (1f - a),
                1f);
        }

        private static double RelativeLuminance(Rgba c)
        {
            return 0.2126d * Linearize(c.R) + 0.7152d * Linearize(c.G) + 0.0722d * Linearize(c.B);

            static double Linearize(float channel)
            {
                return channel <= 0.03928f ? channel / 12.92d : Math.Pow((channel + 0.055d) / 1.055d, 2.4d);
            }
        }

        private static Rgba Lerp(Rgba a, Rgba b, float t)
        {
            return new(
                a.R + (b.R - a.R) * t,
                a.G + (b.G - a.G) * t,
                a.B + (b.B - a.B) * t,
                a.A + (b.A - a.A) * t);
        }

        private static Rgba ParseRgba(string hex)
        {
            var norm = NormalizeHex(hex, "FFFFFFFF");
            var r = byte.Parse(norm[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
            var g = byte.Parse(norm[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
            var b = byte.Parse(norm[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
            var a = byte.Parse(norm[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
            return new(r, g, b, a);
        }

        private static string FormatRgba(Rgba c)
        {
            var r = (byte)Math.Clamp((int)MathF.Round(c.R * 255f), 0, 255);
            var g = (byte)Math.Clamp((int)MathF.Round(c.G * 255f), 0, 255);
            var b = (byte)Math.Clamp((int)MathF.Round(c.B * 255f), 0, 255);
            var a = (byte)Math.Clamp((int)MathF.Round(c.A * 255f), 0, 255);
            return $"{r:X2}{g:X2}{b:X2}{a:X2}";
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

        private readonly record struct Rgba(float R, float G, float B, float A);
    }
}
