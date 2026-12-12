// SPDX-License-Identifier: MPL-2.0

using System.Globalization;
using Godot;
using STS2RitsuLib.Settings;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Core;
using STS2RitsuMetrics.Localization;

namespace STS2RitsuMetrics.Ui
{
    internal sealed partial class DashboardManagerPanel : PanelContainer
    {
        private static readonly Vector2 ManagerSize = new(600f, 560f);
        private readonly List<HSeparator> _separators = [];
        private Button _analysisButton = null!;
        private Button _closeButton = null!;
        private DashboardConfigurationDialog _configuration = null!;
        private Label _count = null!;
        private Button _createButton = null!;
        private Vector2 _dragOffset;
        private bool _dragging;
        private DashboardHost _host = null!;
        private Label _listTitle = null!;
        private DashboardRegistry _registry = null!;
        private DashboardScrollContainer _scroll = null!;
        private Button _settingsButton = null!;
        private Label _title = null!;
        private VBoxContainer _windows = null!;

        internal void Initialize(DashboardHost host, DashboardRegistry registry)
        {
            _host = host;
            _registry = registry;
        }

        public override void _Ready()
        {
            Hide();
            LayerSetup();
            BuildUi();
            RebuildOptions();
            RefreshWindows();
        }

        internal void Toggle()
        {
            if (Visible)
            {
                _configuration.Dismiss();
                Hide();
                return;
            }

            RebuildOptions();
            RefreshWindows();
            CenterInViewport();
            Show();
            MoveToFront();
        }

        internal bool ContainsScreenPoint(Vector2 point)
        {
            return Visible && GetGlobalRect().HasPoint(point);
        }

        internal void HideForSystemMenu()
        {
            if (!Visible)
                return;
            _configuration.Dismiss();
            Hide();
        }

        internal void RebuildOptions()
        {
            if (IsInstanceValid(_configuration))
                _configuration.RebuildOptions();
        }

        internal void RefreshTheme()
        {
            if (!IsInsideTree())
                return;
            ApplyPanelStyle();
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            _title.AddThemeColorOverride("font_color", new(palette.TitleText));
            _listTitle.AddThemeColorOverride("font_color", new(palette.PrimaryText));
            _count.AddThemeColorOverride("font_color", new(palette.MutedText));
            DashboardControlTheme.ApplyIconButton(_settingsButton, DashboardButtonKind.Subtle, compact: true);
            _settingsButton.CustomMinimumSize = new(38f, 38f);
            DashboardControlTheme.ApplyIconButton(_closeButton, DashboardButtonKind.Danger, compact: true);
            _closeButton.CustomMinimumSize = new(38f, 38f);
            DashboardControlTheme.ApplyButton(_analysisButton, DashboardButtonKind.Standard);
            DashboardControlTheme.ApplyButton(_createButton, DashboardButtonKind.Primary);
            DashboardControlTheme.ApplyScrollContainer(_scroll);
            foreach (var separator in _separators)
                DashboardControlTheme.ApplySeparator(separator);
            _configuration.RefreshTheme();
            RefreshWindows();
        }

        internal void RefreshWindows()
        {
            if (!IsInstanceValid(_windows))
                return;
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            _count.Text = _host.WindowInfos.Count.ToString(CultureInfo.InvariantCulture);
            Clear(_windows);
            if (_host.WindowInfos.Count == 0)
            {
                var empty = new Label
                {
                    Text = ModLocalization.Get("dashboard.noOpenWindows", "No floating dashboards are open"),
                    CustomMinimumSize = new(0f, 90f),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                empty.AddThemeFontSizeOverride("font_size", DashboardControlTheme.SecondaryFontSize);
                empty.AddThemeColorOverride("font_color", new(palette.MutedText));
                _windows.AddChild(empty);
                return;
            }

            foreach (var info in _host.WindowInfos)
                _windows.AddChild(WindowCard(info));
        }

        private void LayerSetup()
        {
            CustomMinimumSize = ManagerSize;
            Size = ManagerSize;
            MouseFilter = MouseFilterEnum.Stop;
            ApplyPanelStyle();
        }

        private void ApplyPanelStyle()
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var radius = Math.Max(6, palette.CornerRadius + 2);
            AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new(palette.PanelBg),
                BorderColor = new(palette.PanelBorder),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ContentMarginLeft = 14f,
                ContentMarginTop = 11f,
                ContentMarginRight = 14f,
                ContentMarginBottom = 14f,
                ShadowColor = new(0f, 0f, 0f, palette.IsLight ? 0.28f : 0.65f),
                ShadowSize = 10,
            });
        }

        private void BuildUi()
        {
            _configuration = new();
            _configuration.Initialize(_registry, ApplyConfiguration, _host.PreviewWindowParameters,
                _host.RestoreWindowParameters);

            var root = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
            };
            root.AddThemeConstantOverride("separation", 9);
            AddChild(root);

            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var header = new HBoxContainer
            {
                CustomMinimumSize = new(0f, 42f),
                MouseFilter = MouseFilterEnum.Stop,
            };
            header.GuiInput += OnHeaderInput;
            _title = new()
            {
                Text = ModLocalization.Get("dashboard.manager", "Dashboard manager"),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _title.AddThemeFontSizeOverride("font_size", DashboardControlTheme.SectionTitleFontSize);
            _title.AddThemeColorOverride("font_color", new(palette.TitleText));
            header.AddChild(_title);
            _settingsButton = SmallButton(DashboardIcon.Settings,
                ModLocalization.Get("dashboard.openSettings", "Open RitsuMetrics settings"));
            _settingsButton.Pressed += OpenSettings;
            header.AddChild(_settingsButton);
            _closeButton = SmallButton(DashboardIcon.Close, ModLocalization.Get("dialog.close", "Close"),
                DashboardButtonKind.Danger);
            _closeButton.Pressed += () =>
            {
                _configuration.Dismiss();
                Hide();
            };
            header.AddChild(_closeButton);
            root.AddChild(header);
            var topSeparator = DashboardControlTheme.Separator();
            _separators.Add(topSeparator);
            root.AddChild(topSeparator);

            _analysisButton = new()
            {
                Text = ModLocalization.Get("analysis.open", "Open analytics center"),
                CustomMinimumSize = new(0f, 44f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            DashboardControlTheme.ApplyButton(_analysisButton, DashboardButtonKind.Standard);
            _analysisButton.Pressed += _host.ToggleAnalysisCenter;
            root.AddChild(_analysisButton);

            var listHeader = new HBoxContainer();
            _listTitle = new()
            {
                Text = ModLocalization.Get("dashboard.currentWindows", "Current floating dashboards"),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _listTitle.AddThemeFontSizeOverride("font_size", DashboardControlTheme.BodyFontSize);
            _listTitle.AddThemeColorOverride("font_color", new(palette.PrimaryText));
            listHeader.AddChild(_listTitle);
            _count = new()
            {
                Text = _host.WindowInfos.Count.ToString(CultureInfo.InvariantCulture),
            };
            _count.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            _count.AddThemeColorOverride("font_color", new(palette.MutedText));
            listHeader.AddChild(_count);
            root.AddChild(listHeader);

            _scroll = new();
            _windows = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _windows.AddThemeConstantOverride("separation", 7);
            _scroll.SetContent(_windows);
            root.AddChild(_scroll);
            var bottomSeparator = DashboardControlTheme.Separator();
            _separators.Add(bottomSeparator);
            root.AddChild(bottomSeparator);

            _createButton = new()
            {
                Text = ModLocalization.Get("dashboard.new", "New floating dashboard"),
                CustomMinimumSize = new(0f, 44f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            DashboardControlTheme.ApplyButton(_createButton, DashboardButtonKind.Primary);
            _createButton.Pressed += _configuration.OpenCreate;
            root.AddChild(_createButton);

            AddChild(_configuration);
        }

        private void OpenSettings()
        {
            var result = ModSettingsNavigator.RequestOpenByIds(ModConstants.ModId, null, null, null);
            if (result.Success)
                HideForSystemMenu();
            else
                Main.Logger.Warn($"Could not open RitsuMetrics settings: {result.Code}: {result.Message}");
        }

        private PanelContainer WindowCard(DashboardWindowInfo info)
        {
            var palette = RitsuMetricsThemeRuntime.CurrentPalette;
            var radius = palette.CornerRadius;
            var definition = _registry.Definitions.FirstOrDefault(item => item.Id == info.DashboardId);
            var panel = new PanelContainer { CustomMinimumSize = new(0f, 70f) };
            panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new(palette.CardBg),
                BorderColor = new(palette.CardBorder),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = radius,
                CornerRadiusTopRight = radius,
                CornerRadiusBottomLeft = radius,
                CornerRadiusBottomRight = radius,
                ContentMarginLeft = 10f,
                ContentMarginTop = 7f,
                ContentMarginRight = 8f,
                ContentMarginBottom = 7f,
            });
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 5);
            panel.AddChild(row);
            var identity = new VBoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipContents = true,
            };
            identity.AddThemeConstantOverride("separation", -2);
            var name = new Label
            {
                Text = WindowName(info, definition),
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            name.AddThemeFontSizeOverride("font_size", DashboardControlTheme.BodyFontSize);
            name.AddThemeColorOverride("font_color", new(palette.PrimaryText));
            identity.AddChild(name);
            var status = new Label
            {
                Text = WindowStatus(info),
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            status.AddThemeFontSizeOverride("font_size", DashboardControlTheme.CaptionFontSize);
            status.AddThemeColorOverride("font_color", new(palette.SecondaryText));
            identity.AddChild(status);
            row.AddChild(identity);

            var focus = SmallButton(DashboardIcon.Focus, ModLocalization.Get("dashboard.focus", "Focus"));
            focus.Pressed += () => _host.FocusWindow(info.InstanceId);
            row.AddChild(focus);
            var configure = SmallButton(DashboardIcon.Configure,
                ModLocalization.Get("dashboard.configure", "Configure"));
            configure.Pressed += () => _configuration.OpenEdit(info);
            row.AddChild(configure);
            var reset = SmallButton(DashboardIcon.ResetGeometry,
                ModLocalization.Get("dashboard.resetWindowGeometry", "Reset position and size"));
            reset.Pressed += () => _host.ResetWindowGeometry(info.InstanceId);
            row.AddChild(reset);
            var lockButton = SmallButton(info.IsLocked ? DashboardIcon.Unlock : DashboardIcon.Lock,
                info.IsLocked
                    ? ModLocalization.Get("overlay.unlock", "Unlock position and size")
                    : ModLocalization.Get("overlay.lock", "Lock position and size"));
            lockButton.Pressed += () => _host.ToggleWindowLock(info.InstanceId);
            row.AddChild(lockButton);
            var duplicate = SmallButton(DashboardIcon.Duplicate,
                ModLocalization.Get("dashboard.duplicate", "Duplicate"));
            duplicate.Pressed += () =>
            {
                var instanceId = _host.OpenWindow(info.DashboardId, new()
                {
                    Scope = info.Scope,
                    StyleId = info.StyleId,
                    Parameters = info.Parameters,
                });
                if (instanceId != null)
                    _host.FocusWindow(instanceId);
            };
            row.AddChild(duplicate);
            var close = SmallButton(DashboardIcon.Close, ModLocalization.Get("dialog.close", "Close"),
                DashboardButtonKind.Danger);
            close.Pressed += () => _host.CloseWindow(info.InstanceId);
            row.AddChild(close);
            return panel;
        }

        private void ApplyConfiguration(DashboardConfiguration configuration)
        {
            if (configuration.InstanceId != null)
            {
                _host.ConfigureWindow(configuration.InstanceId, configuration.Scope, configuration.StyleId,
                    configuration.Parameters);
                _host.FocusWindow(configuration.InstanceId);
            }
            else
            {
                var instanceId = _host.OpenWindow(configuration.DashboardId, new()
                {
                    Scope = configuration.Scope,
                    StyleId = configuration.StyleId,
                    Parameters = configuration.Parameters,
                });
                if (instanceId != null)
                    _host.FocusWindow(instanceId);
            }

            RefreshWindows();
            MoveToFront();
        }

        private static string WindowName(DashboardWindowInfo info, DashboardDefinition? definition)
        {
            if (info.DashboardId != BuiltInDashboardIds.Meter ||
                !info.Parameters.TryGetValue("metric_id", out var metricId) ||
                Main.Api.MetricDefinitions.FirstOrDefault(item => item.Id == metricId) is not { } metric)
                return definition == null
                    ? info.DashboardId
                    : ModLocalization.Get(definition.TitleLocalizationKey, definition.FallbackTitle);
            return ModLocalization.Get(metric.NameLocalizationKey, metric.FallbackName);
        }

        private static string WindowStatus(DashboardWindowInfo info)
        {
            var scope = info.Scope == DashboardDataScope.CurrentRun
                ? ModLocalization.Get("overlay.currentRun", "Current run")
                : ModLocalization.Get("overlay.currentCombat", "Current combat");
            return info.IsLocked
                ? $"{scope} · {ModLocalization.Get("dashboard.locked", "Locked")}"
                : scope;
        }

        private void CenterInViewport()
        {
            Size = ManagerSize;
            var viewport = GetViewport().GetVisibleRect().Size;
            Position = new(Math.Max(12f, (viewport.X - ManagerSize.X) / 2f),
                Math.Max(12f, (viewport.Y - ManagerSize.Y) / 2f));
        }

        private void OnHeaderInput(InputEvent input)
        {
            switch (input)
            {
                case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mouse:
                    _dragging = true;
                    _dragOffset = mouse.GlobalPosition - Position;
                    break;
                case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                    _dragging = false;
                    break;
                case InputEventMouseMotion motion when _dragging:
                    var viewport = GetViewport().GetVisibleRect().Size;
                    var next = motion.GlobalPosition - _dragOffset;
                    Position = new(Math.Clamp(next.X, 0f, Math.Max(0f, viewport.X - Size.X)),
                        Math.Clamp(next.Y, 0f, Math.Max(0f, viewport.Y - 36f)));
                    break;
            }
        }

        private static Button SmallButton(DashboardIcon icon, string tooltip,
            DashboardButtonKind kind = DashboardButtonKind.Subtle)
        {
            var button = new Button
            {
                TooltipText = tooltip,
                CustomMinimumSize = new(38f, 38f),
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.None,
            };
            DashboardControlTheme.ApplyIconButton(button, kind, compact: true);
            DashboardIcons.ApplyIconOnly(button, icon);
            return button;
        }

        private static void Clear(Node node)
        {
            foreach (var child in node.GetChildren())
            {
                node.RemoveChild(child);
                child.QueueFree();
            }
        }
    }
}
