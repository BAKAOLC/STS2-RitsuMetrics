// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using System.Runtime.CompilerServices;
using Godot;
using STS2RitsuLib.Ui;
using STS2RitsuMetrics.Localization;

namespace STS2RitsuMetrics.Ui
{
    internal static class DashboardTooltip
    {
        private const string FallbackLayerName = "RitsuMetricsTooltipLayer";
        private static readonly ConditionalWeakTable<Control, TooltipState> States = new();

        internal static void SetValue(
            Control control,
            string title,
            decimal value,
            decimal? total = null,
            string? detail = null)
        {
            var lines = new List<string>(4)
            {
                title,
                $"{ModLocalization.Get("dashboard.tooltip.value", "Value")}: {Format(value)}",
            };
            if (total > 0m)
                lines.Add($"{ModLocalization.Get("dashboard.tooltip.share", "Share")}: {value / total:P1}");
            if (!string.IsNullOrWhiteSpace(detail))
                lines.Add(detail);
            Set(control, lines);
        }

        internal static void Set(Control control, IEnumerable<string> lines, string? badge = null)
        {
            var text = string.Join('\n', lines.Where(line => !string.IsNullOrWhiteSpace(line)));
            control.TooltipText = string.Empty;
            if (control.MouseFilter == Control.MouseFilterEnum.Ignore)
                control.MouseFilter = Control.MouseFilterEnum.Pass;
            var state = States.GetOrCreateValue(control);
            state.Text = text;
            state.Badge = badge;
            if (control.IsInsideTree()) FindCard(control)?.UpdateFor(control, text, badge);
            if (state.Bound)
                return;
            state.Bound = true;
            control.MouseEntered += () => ShowImmediate(control, state.Text, state.Badge);
            control.MouseExited += () => HideImmediate(control);
            control.TreeExiting += () => HideImmediate(control);
            control.GuiInput += input =>
            {
                if (input is not InputEventScreenTouch touch)
                    return;
                if (touch.Pressed)
                    ShowImmediate(control, state.Text, state.Badge);
                else
                    HideImmediate(control);
            };
        }

        internal static void SetRow(Control control, IEnumerable<string> lines, string? badge = null)
        {
            foreach (var child in control.GetChildren().OfType<Control>())
                ClearChild(child);
            Set(control, lines, badge);
            return;

            static void ClearChild(Control child)
            {
                child.TooltipText = string.Empty;
                if (States.TryGetValue(child, out var state)) state.Text = string.Empty;
                if (child.IsInsideTree()) HideImmediate(child);
                child.MouseFilter = Control.MouseFilterEnum.Ignore;
                foreach (var descendant in child.GetChildren().OfType<Control>()) ClearChild(descendant);
            }
        }

        internal static void ShowImmediate(Control control, string text, string? badge = null)
        {
            if (string.IsNullOrWhiteSpace(text) || !control.IsInsideTree())
                return;
            FindOrCreateCard(control).ShowFor(control, text, badge);
        }

        internal static void HideImmediate(Control control)
        {
            FindCard(control)?.HideFor(control);
        }

        internal static string Value(string title, decimal value, decimal? total = null, string? detail = null)
        {
            var lines = new List<string>(4)
            {
                title,
                $"{ModLocalization.Get("dashboard.tooltip.value", "Value")}: {Format(value)}",
            };
            if (total > 0m)
                lines.Add($"{ModLocalization.Get("dashboard.tooltip.share", "Share")}: {value / total:P1}");
            if (!string.IsNullOrWhiteSpace(detail))
                lines.Add(detail);
            return string.Join('\n', lines);
        }

        private static string Format(decimal value)
        {
            return value == decimal.Truncate(value)
                ? value.ToString("N0", CultureInfo.CurrentCulture)
                : value.ToString("N1", CultureInfo.CurrentCulture);
        }

        private static DashboardTooltipCard FindOrCreateCard(Control control)
        {
            var layer = FindCanvasLayer(control) ?? FindOrCreateFallbackLayer(control);
            if (layer.GetNodeOrNull<DashboardTooltipCard>(DashboardTooltipCard.NodeName) is { } existing)
                return existing;
            var card = new DashboardTooltipCard { Name = DashboardTooltipCard.NodeName };
            layer.AddChild(card);
            return card;
        }

        private static DashboardTooltipCard? FindCard(Control control)
        {
            var layer = FindCanvasLayer(control) ??
                        control.GetTree().Root.GetNodeOrNull<CanvasLayer>(FallbackLayerName);
            return layer?.GetNodeOrNull<DashboardTooltipCard>(DashboardTooltipCard.NodeName);
        }

        private static CanvasLayer? FindCanvasLayer(Node node)
        {
            for (var current = node.GetParent(); current != null; current = current.GetParent())
                if (current is CanvasLayer layer)
                    return layer;

            return null;
        }

        private static CanvasLayer FindOrCreateFallbackLayer(Node node)
        {
            if (node.GetTree().Root.GetNodeOrNull<CanvasLayer>(FallbackLayerName) is { } existing)
                return existing;
            var fallback = new CanvasLayer { Name = FallbackLayerName, Layer = RitsuUiLayer.Tooltip };
            node.GetTree().Root.AddChild(fallback);
            return fallback;
        }

        private sealed class TooltipState
        {
            internal bool Bound;
            internal string Text = string.Empty;
            internal string? Badge;
        }
    }

    internal sealed partial class DashboardTooltipCard : PanelContainer
    {
        internal const string NodeName = "RitsuMetricsImmediateTooltip";
        private const float Gap = 9f;
        private const float HorizontalContentMargin = 11f;
        private const float TooltipWidth = 280f;
        private readonly ColorRect _accentStripe;
        private readonly VBoxContainer _body;
        private readonly List<(Control Owner, string Text, string? Badge)> _hovered = [];
        private readonly Label _title;
        private readonly Label _badge;
        private readonly ScrollContainer _scroll;
        private double _leaveElapsed;
        private float _currentWidth = TooltipWidth;
        private int _showRevision;
        private Control? _displayedOwner;
        private float _bodyHeight;
        private string? _displayedText;
        private string? _displayedBadge;
        private Rect2 _anchor;
        private Vector2 _viewport;
        private float _maximumHeight;

        internal DashboardTooltipCard()
        {
            Visible = false;
            ZIndex = 900;
            MouseFilter = MouseFilterEnum.Stop;
            SetProcess(false);
            CustomMinimumSize = new(TooltipWidth, 0f);
            Size = new(TooltipWidth, 1f);
            var shell = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            shell.AddThemeConstantOverride("separation", 0);
            _accentStripe = new()
            {
                CustomMinimumSize = new(0f, 2f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            shell.AddChild(_accentStripe);
            var padding = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            padding.AddThemeConstantOverride("margin_left", (int)HorizontalContentMargin);
            padding.AddThemeConstantOverride("margin_top", 8);
            padding.AddThemeConstantOverride("margin_right", (int)HorizontalContentMargin);
            padding.AddThemeConstantOverride("margin_bottom", 8);
            padding.SizeFlagsVertical = SizeFlags.ExpandFill;
            shell.AddChild(padding);
            var content = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            content.AddThemeConstantOverride("separation", 9);
            var heading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            heading.AddThemeConstantOverride("separation", 12);
            _title = new()
            {
                MouseFilter = MouseFilterEnum.Ignore,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            _title.AddThemeFontOverride("font", DashboardControlTheme.EmphasisFont);
            _title.AddThemeFontSizeOverride("font_size", DashboardControlTheme.SecondaryFontSize);
            heading.AddChild(_title);
            _badge = TextLabel(string.Empty, false);
            _badge.AutowrapMode = TextServer.AutowrapMode.Off;
            _badge.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            heading.AddChild(_badge);
            content.AddChild(heading);
            _body = new()
            {
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _body.AddThemeConstantOverride("separation", 7);
            _scroll = new()
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            };
            _body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _scroll.AddChild(_body);
            content.AddChild(_scroll);
            padding.AddChild(content);
            AddChild(shell);
            ApplyActiveTheme();
        }

        public override void _Ready()
        {
            RitsuMetricsThemeRuntime.ThemeChanged += OnThemeChanged;
            ApplyActiveTheme();
        }

        public override void _ExitTree()
        {
            RitsuMetricsThemeRuntime.ThemeChanged -= OnThemeChanged;
        }

        private void OnThemeChanged()
        {
            if (!IsInsideTree())
                return;
            ApplyActiveTheme();
            if (Visible && _displayedOwner != null && _displayedText != null)
            {
                BuildBody(_displayedText);
            }
        }

        internal void ShowFor(Control owner, string text, string? badge = null)
        {
            _leaveElapsed = 0d;
            _hovered.RemoveAll(item => ReferenceEquals(item.Owner, owner));
            _hovered.Add((owner, text, badge));
            ShowCurrent();
        }

        internal void HideFor(Control owner)
        {
            if (_hovered.RemoveAll(item => ReferenceEquals(item.Owner, owner)) == 0) return;
            ShowCurrent();
        }

        internal void UpdateFor(Control owner, string text, string? badge = null)
        {
            var index = _hovered.FindIndex(item => ReferenceEquals(item.Owner, owner));
            if (index < 0)
            {
                if (Visible && ReferenceEquals(_displayedOwner, owner)) ShowContent(owner, text, badge);
                return;
            }

            if (_hovered[index].Text == text && _hovered[index].Badge == badge) return;
            _hovered[index] = (owner, text, badge);
            if (index == _hovered.Count - 1) ShowCurrent();
        }

        private void ShowCurrent()
        {
            _hovered.RemoveAll(item => !IsInstanceValid(item.Owner) || !item.Owner.IsInsideTree() ||
                                       !item.Owner.IsVisibleInTree());
            if (_hovered.Count == 0)
            {
                _leaveElapsed = 0d;
                return;
            }

            var (owner, text, badge) = _hovered[^1];
            ShowContent(owner, text, badge);
        }

        public override void _Process(double delta)
        {
            if (!Visible) return;
            if (_displayedOwner == null || !IsInstanceValid(_displayedOwner) ||
                !_displayedOwner.IsInsideTree() || !_displayedOwner.IsVisibleInTree())
            {
                Close();
                return;
            }

            if (_hovered.Count == 0 || ReferenceEquals(_hovered[^1].Owner, _displayedOwner))
                ShowContent(_displayedOwner, _displayedText!, _displayedBadge);
            // Rect hit testing includes the scroll area and grabber, unlike parent MouseExited signals.
            var pointer = GetGlobalMousePosition();
            if (GetGlobalRect().HasPoint(pointer) ||
                _hovered.Any(item =>
                    IsInstanceValid(item.Owner) && item.Owner.IsVisibleInTree() &&
                    item.Owner.GetGlobalRect().HasPoint(pointer)))
            {
                _leaveElapsed = 0d;
                return;
            }

            _leaveElapsed += delta;
            if (_leaveElapsed >= 0.4d) Close();
        }

        private void Close()
        {
            _showRevision++;
            _displayedOwner = null;
            _hovered.Clear();
            Hide();
            SetProcess(false);
        }

        private void ShowContent(Control owner, string text, string? badge)
        {
            ApplyActiveTheme();
            var anchor = PlacementAnchor(owner);
            var viewport = owner.GetViewportRect().Size;
            if (Visible && ReferenceEquals(_displayedOwner, owner) &&
                _displayedText == text && _displayedBadge == badge &&
                _anchor == anchor && _viewport == viewport) return;
            _anchor = anchor;
            _viewport = viewport;
            var scrollOffset = ReferenceEquals(_displayedOwner, owner) ? _scroll.ScrollVertical : 0;
            var lines = text.Split('\n', 2, StringSplitOptions.TrimEntries);
            _title.Text = lines[0];
            _badge.Text = badge ?? string.Empty;
            _badge.Visible = !string.IsNullOrEmpty(badge);
            var bodyText = lines.Length > 1 ? lines[1] : string.Empty;
            var naturalWidth = bodyText.Split('\n').Select(line => MeasureWidth(line.Replace("：", ": "), false))
                .DefaultIfEmpty(0f).Max() + HorizontalContentMargin * 2 + 32f;
            _currentWidth = Math.Min(Math.Max(TooltipWidth, naturalWidth), Math.Min(560f, viewport.X - Gap * 2));
            var bounds = TooltipBounds(anchor, new(_currentWidth, Math.Min(520f, viewport.Y * 0.65f)), viewport);
            _currentWidth = Math.Max(1f, bounds.Size.X);
            _maximumHeight = bounds.Size.Y;
            CustomMinimumSize = new(_currentWidth, 0f);
            BuildBody(bodyText);
            _body.Visible = _body.GetChildCount() > 0;
            _body.CustomMinimumSize = new(_currentWidth - HorizontalContentMargin * 2 - 16f, 0f);
            if (!ReferenceEquals(_displayedOwner, owner)) _scroll.ScrollVertical = 0;
            Size = new(_currentWidth, Visible ? Size.Y : 1f);
            _title.UpdateMinimumSize();
            _body.UpdateMinimumSize();
            UpdateMinimumSize();
            var revision = ++_showRevision;
            Callable.From(() => FinishShow(owner, text, revision, scrollOffset)).CallDeferred();
        }

        private void FinishShow(Control owner, string text, int revision, int scrollOffset)
        {
            if (revision != _showRevision ||
                !IsInstanceValid(owner) || !owner.IsInsideTree() || !owner.IsVisibleInTree())
                return;
            Size = new(_currentWidth, Math.Min(_maximumHeight,
                Math.Max(1f, _bodyHeight + _title.GetCombinedMinimumSize().Y + 34f)));
            Position = TooltipBounds(PlacementAnchor(owner), Size, owner.GetViewportRect().Size).Position;
            _scroll.ScrollVertical = scrollOffset;
            _displayedOwner = owner;
            _displayedText = text;
            _displayedBadge = _badge.Visible ? _badge.Text : null;
            GetParent().MoveChild(this, -1);
            Show();
            SetProcess(true);
        }

        private void BuildBody(string text)
        {
            foreach (var child in _body.GetChildren())
            {
                _body.RemoveChild(child);
                child.QueueFree();
            }

            _bodyHeight = 0f;
            var width = _currentWidth - HorizontalContentMargin * 2 - 16f;
            var index = 0;
            foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var separator = line.IndexOfAny([':', '：']);
                if (separator < 0)
                {
                    var section = TextLabel(line, false);
                    section.AddThemeColorOverride("font_color",
                        new(RitsuMetricsThemeRuntime.CurrentPalette.TooltipAccent));
                    Add(section, SizeLabel(section, width));
                    continue;
                }

                var name = line[..separator].Trim();
                var value = line[(separator + 1)..].Trim();
                var fields = value.Split(" · ");
                if (fields.Length > 2)
                {
                    var heading = TextLabel(name, false);
                    Add(heading, SizeLabel(heading, width));
                    for (var i = 0; i < fields.Length; i += 2)
                        AddPair(fields[i], i + 1 < fields.Length ? fields[i + 1] : string.Empty, false);
                }
                else
                {
                    AddPair(name, value, index == 0);
                }

                index++;
            }

            return;

            void Add(Control control, float height)
            {
                if (_body.GetChildCount() > 0) _bodyHeight += 8f;
                _bodyHeight += height;
                _body.AddChild(control);
            }

            void AddPair(string name, string value, bool emphasized)
            {
                var available = Math.Max(1f, width - 16f);
                var leftNatural = MeasureWidth(name, false);
                var rightNatural = MeasureWidth(value, emphasized);
                var (leftWidth, rightWidth) = TooltipColumnWidths(available, leftNatural, rightNatural);
                var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                row.AddThemeConstantOverride("separation", 16);
                var label = TextLabel(name, false);
                var amount = TextLabel(value, emphasized);
                amount.HorizontalAlignment = HorizontalAlignment.Right;
                var height = Math.Max(SizeLabel(label, leftWidth), SizeLabel(amount, rightWidth));
                row.AddChild(label);
                row.AddChild(amount);
                Add(row, height);
            }
        }

        internal static (float Left, float Right) TooltipColumnWidths(float available, float left, float right)
        {
            var rightWidth = left + right <= available ? right : available * right / Math.Max(1f, left + right);
            rightWidth = Math.Clamp(MathF.Ceiling(rightWidth), 1f, Math.Max(1f, available - 1f));
            return (available - rightWidth, rightWidth);
        }

        private static float MeasureWidth(string text, bool emphasized)
        {
            var font = emphasized ? DashboardControlTheme.EmphasisFont : DashboardControlTheme.BodyFont;
            var size = emphasized ? DashboardControlTheme.SecondaryFontSize + 3 : DashboardControlTheme.CaptionFontSize;
            return MathF.Ceiling(font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X) + 2f;
        }

        private static float SizeLabel(Label label, float width)
        {
            var font = label.GetThemeFont("font");
            var size = label.GetThemeFontSize("font_size");
            var height =
                MathF.Ceiling(font.GetMultilineStringSize(label.Text, HorizontalAlignment.Left, width, size).Y);
            label.SizeFlagsHorizontal = SizeFlags.Fill;
            label.CustomMinimumSize = new(width, height);
            return height;
        }

        private static Label TextLabel(string text, bool emphasized)
        {
            var label = new Label
            {
                Text = text, MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            label.AddThemeFontOverride("font",
                emphasized ? DashboardControlTheme.EmphasisFont : DashboardControlTheme.BodyFont);
            label.AddThemeFontSizeOverride("font_size",
                emphasized ? DashboardControlTheme.SecondaryFontSize + 3 : DashboardControlTheme.CaptionFontSize);
            label.AddThemeColorOverride("font_color", new(emphasized ? palette.TooltipText : palette.TooltipMeta));
            return label;
        }

        private void ApplyActiveTheme()
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            AddThemeStyleboxOverride("panel", TooltipStyle());
            _accentStripe.Color = new(palette.TooltipAccent);
            _title.AddThemeFontOverride("font", DashboardControlTheme.EmphasisFont);
            _title.AddThemeColorOverride("font_color", new(palette.TooltipTitle));
            _badge.AddThemeColorOverride("font_color", new(palette.TooltipMeta));
            DashboardControlTheme.ApplyScrollContainer(_scroll);
        }

        private static Rect2 PlacementAnchor(Control owner)
        {
            for (Node? node = owner; node != null; node = node.GetParent())
                if (node is DashboardWindow window)
                    return window.GetGlobalRect();
            return owner.GetGlobalRect();
        }

        internal static Rect2 TooltipBounds(Rect2 anchor, Vector2 size, Vector2 viewport)
        {
            var placeRight = anchor.GetCenter().X <= viewport.X / 2f;
            var usableWidth = Math.Max(0f, viewport.X - Gap * 2);
            var usableHeight = Math.Max(0f, viewport.Y - Gap * 2);
            var left = new Rect2(Gap, Gap, Math.Max(0f, anchor.Position.X - Gap * 2), usableHeight);
            var right = new Rect2(anchor.End.X + Gap, Gap,
                Math.Max(0f, viewport.X - anchor.End.X - Gap * 2), usableHeight);
            var below = new Rect2(Gap, anchor.End.Y + Gap, usableWidth,
                Math.Max(0f, viewport.Y - anchor.End.Y - Gap * 2));
            var above = new Rect2(Gap, Gap, usableWidth, Math.Max(0f, anchor.Position.Y - Gap * 2));
            var areas = placeRight ? new[] { right, left, below, above } : [left, right, below, above];
            var area = areas.MaxBy(candidate =>
                Math.Min(size.X, candidate.Size.X) * Math.Min(size.Y, candidate.Size.Y));
            var fitted = new Vector2(Math.Min(size.X, area.Size.X), Math.Min(size.Y, area.Size.Y));
            var x = area == left ? area.End.X - fitted.X :
                area == right ? area.Position.X : anchor.GetCenter().X - fitted.X / 2f;
            var y = area == above ? area.End.Y - fitted.Y : area == below ? area.Position.Y : anchor.Position.Y;
            return new(new(Math.Clamp(x, area.Position.X, area.End.X - fitted.X),
                Math.Clamp(y, area.Position.Y, area.End.Y - fitted.Y)), fitted);
        }

        private static StyleBoxFlat TooltipStyle()
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var radius = Math.Min(6, Math.Max(4, palette.CornerRadius));
            return new()
            {
                BgColor = new(palette.TooltipBg),
                BorderColor = new(palette.TooltipBorder),
                BorderWidthTop = 1,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ContentMarginLeft = 0f,
                ContentMarginTop = 0f,
                ContentMarginRight = 0f,
                ContentMarginBottom = 0f,
                ShadowColor = new(0f, 0f, 0f, palette.IsLight ? 0.26f : 0.68f),
                ShadowSize = 8,
            };
        }
    }
}
