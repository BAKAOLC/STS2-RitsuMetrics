// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using Godot;

namespace STS2RitsuMetrics.Ui
{
    public sealed partial class DashboardPercentageSlider : HBoxContainer
    {
        private static readonly Dictionary<(string Fill, string Border), ImageTexture> GrabberCache = [];
        private readonly HSlider _slider;
        private readonly Label _valueLabel;
        private readonly PanelContainer _valuePanel;
        private bool _suppressChanges;

        public DashboardPercentageSlider()
        {
            CustomMinimumSize = new(260f, 40f);
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            AddThemeConstantOverride("separation", 9);
            _slider = new()
            {
                MinValue = 0d,
                MaxValue = 100d,
                Step = 5d,
                Value = 100d,
                CustomMinimumSize = new(170f, 40f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.All,
            };
            _slider.ValueChanged += OnValueChanged;
            _slider.DragEnded += _ => _slider.ReleaseFocus();
            AddChild(_slider);

            _valuePanel = new() { CustomMinimumSize = new(62f, 40f) };
            _valueLabel = new()
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _valueLabel.AddThemeFontSizeOverride("font_size", DashboardControlTheme.SecondaryFontSize);
            _valuePanel.AddChild(_valueLabel);
            AddChild(_valuePanel);
            RefreshTheme();
            RefreshValueLabel();
        }

        public int Value => (int)Math.Round(_slider.Value, MidpointRounding.AwayFromZero);

        public event Action<int>? ValueChanged;

        public override void _Ready()
        {
            RitsuMetricsThemeRuntime.ThemeChanged += OnThemeChanged;
            RefreshTheme();
        }

        public override void _ExitTree()
        {
            RitsuMetricsThemeRuntime.ThemeChanged -= OnThemeChanged;
        }

        public void RefreshTheme()
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var radius = palette.CornerRadius;
            ApplySliderStyle(_slider, palette);
            _valuePanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new(palette.SliderValueBg),
                BorderColor = new(palette.SliderValueBorder),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
            });
            _valueLabel.AddThemeColorOverride("font_color", new(palette.SliderValueText));
        }

        public void Configure(int minimum, int maximum, int step)
        {
            _slider.MinValue = minimum;
            _slider.MaxValue = maximum;
            _slider.Step = step;
            SetValue(Value);
        }

        public void SetValue(int value)
        {
            _suppressChanges = true;
            _slider.Value = Math.Clamp(value, (int)_slider.MinValue, (int)_slider.MaxValue);
            _suppressChanges = false;
            RefreshValueLabel();
        }

        private void OnThemeChanged()
        {
            if (IsInsideTree())
                RefreshTheme();
        }

        private void OnValueChanged(double _)
        {
            RefreshValueLabel();
            if (!_suppressChanges)
                ValueChanged?.Invoke(Value);
        }

        private void RefreshValueLabel()
        {
            _valueLabel.Text = Value.ToString(CultureInfo.CurrentCulture) + "%";
        }

        private static void ApplySliderStyle(HSlider slider, RitsuMetricsUiPalette palette)
        {
            slider.AddThemeStyleboxOverride("slider", Track(palette.SliderTrackBg, palette.SliderTrackBorder));
            slider.AddThemeStyleboxOverride("grabber_area", Track(palette.SliderFillBg, palette.SliderFillBorder));
            slider.AddThemeStyleboxOverride("grabber_area_highlight",
                Track(palette.SliderFillHoverBg, palette.SliderFillHoverBorder));
            slider.AddThemeStyleboxOverride("focus", Track(palette.SliderFocusBg, palette.SliderFocusBorder, 2));
            var grabber = GetOrMakeGrabber(palette.SliderGrabberFill, palette.SliderGrabberBorder);
            var grabberHighlight = GetOrMakeGrabber(palette.SliderGrabberHoverFill, palette.SliderGrabberHoverBorder);
            slider.AddThemeIconOverride("grabber", grabber);
            slider.AddThemeIconOverride("grabber_highlight", grabberHighlight);
            slider.AddThemeIconOverride("grabber_disabled", grabber);
        }

        private static StyleBoxFlat Track(string background, string border, int borderWidth = 1)
        {
            return new()
            {
                BgColor = new(background),
                BorderColor = new(border),
                BorderWidthLeft = borderWidth,
                BorderWidthTop = borderWidth,
                BorderWidthRight = borderWidth,
                BorderWidthBottom = borderWidth,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6,
                ContentMarginLeft = 8f,
                ContentMarginTop = 8f,
                ContentMarginRight = 8f,
                ContentMarginBottom = 8f,
            };
        }

        private static ImageTexture GetOrMakeGrabber(string fillValue, string borderValue)
        {
            var key = (fillValue, borderValue);
            if (GrabberCache.TryGetValue(key, out var cached))
                return cached;
            var created = MakeGrabber(fillValue, borderValue);
            GrabberCache[key] = created;
            return created;
        }

        private static ImageTexture MakeGrabber(string fillValue, string borderValue)
        {
            const int size = 24;
            var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            var fill = new Color(fillValue);
            var border = new Color(borderValue);
            const float center = (size - 1) / 2f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var distance = new Vector2(x - center, y - center).Length();
                var color = distance <= 8.5f ? fill : distance <= 10.5f ? border : Colors.Transparent;
                if (distance is > 10.5f and < 11.5f)
                    color = border with { A = border.A * (11.5f - distance) };
                image.SetPixel(x, y, color);
            }

            return ImageTexture.CreateFromImage(image);
        }
    }
}
