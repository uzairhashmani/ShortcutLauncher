using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ShortcutLauncher
{
    /// <summary>
    /// Main Shortcut Launcher window supporting global Ctrl+E activation, Ctrl+1..99 launch,
    /// Link & App shortcuts, 3 display modes (Icon / Thumbnail / Simple Name), icon toggle, and Full Screen / Normal window mode.
    /// </summary>
    public class MainWindow : Window
    {
        private AppConfig _config;
        private readonly HotkeyManager _hotkeyManager = new HotkeyManager();
        private System.Windows.Forms.NotifyIcon _trayIcon;
        private bool _isExiting;

        // Filter state ("All", "Link", "App")
        private string _typeFilter = "All";

        // Window mode state
        private bool _isFullScreen;
        private double _normalWidth = 920;
        private double _normalHeight = 620;
        private double _normalLeft = double.NaN;
        private double _normalTop = double.NaN;

        // UI elements
        private Border _shellBorder;
        private Border _headerBar;
        private Border _footerBar;
        private TextBox _searchBox;
        private ScrollViewer _scroller;
        private WrapPanel _cardsPanel;
        private StackPanel _simplePanel;
        private Border _emptyStatePanel;
        private Border _hudBanner;
        private TextBlock _hudText;
        private Border _hotkeyBadge;
        private TextBlock _hotkeyBadgeText;
        private TextBlock _countText;

        // View switcher & window mode controls
        private Border _viewSwitcherBorder;
        private Button _modeIconBtn;
        private Button _modeThumbBtn;
        private Button _modeSimpleBtn;
        private Button _visualsToggleBtn;
        private Button _fullScreenBtn;

        // Type filter buttons
        private Button _filterAllBtn;
        private Button _filterLinksBtn;
        private Button _filterAppsBtn;

        // Rendered card borders by number for chord highlighting
        private readonly Dictionary<int, Border> _renderedCardBorders = new Dictionary<int, Border>();

        // Ctrl + 1..99 chord state
        private string _digitBuffer = string.Empty;
        private readonly DispatcherTimer _chordTimer;
        private readonly DispatcherTimer _statusResetTimer;

        public MainWindow(bool startMinimized)
        {
            _config = ConfigStore.Load();

            Title = "Shortcut Launcher";
            Width = _normalWidth;
            Height = _normalHeight;
            MinWidth = 660;
            MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Icon = AppIcon.CreateWpfIcon();

            _chordTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
            _chordTimer.Tick += OnChordTimeout;

            _statusResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _statusResetTimer.Tick += delegate
            {
                _statusResetTimer.Stop();
                ResetHudToDefault();
            };

            BuildUi();
            SetupTrayIcon();
            UpdateViewSwitcherUi();
            UpdateTypeFilterUi();
            RefreshCardsGrid();

            new WindowInteropHelper(this).EnsureHandle();
            bool registered = _hotkeyManager.RegisterCtrlE(this, OnGlobalCtrlE);
            UpdateHotkeyBadge(registered);

            Loaded += delegate
            {
                if (_config.IsFullScreen && !_isFullScreen)
                {
                    ApplyFullScreenState(true, false);
                }
            };

            PreviewKeyDown += OnWindowPreviewKeyDown;
            PreviewKeyUp += OnWindowPreviewKeyUp;
            Deactivated += delegate
            {
                ClearChordState();
                SetCtrlHighlight(false);
            };
            Closing += OnWindowClosing;

            if (startMinimized)
            {
                Hide();
                ShowInTaskbar = false;
            }
        }

        private void BuildUi()
        {
            _shellBorder = new Border
            {
                Background = UiHelpers.Brush("#0F172A"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(10)
            };

            Grid mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search + Filters + HUD
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Content
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // 1. Header Bar (draggable + double-click toggles full screen)
            _headerBar = new Border
            {
                Background = UiHelpers.Brush("#1E293B"),
                CornerRadius = new CornerRadius(14, 14, 0, 0),
                Padding = new Thickness(16, 11, 14, 11),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            _headerBar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2)
                {
                    ToggleFullScreen();
                    return;
                }
                if (!_isFullScreen && e.ButtonState == MouseButtonState.Pressed)
                {
                    DragMove();
                }
            };

            DockPanel headerDock = new DockPanel();

            // Left title + hotkey badge
            StackPanel leftHeader = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Image appImg = new Image
            {
                Source = AppIcon.CreateWpfIcon(),
                Width = 24,
                Height = 24,
                Margin = new Thickness(0, 0, 9, 0)
            };
            leftHeader.Children.Add(appImg);

            TextBlock titleText = new TextBlock
            {
                Text = "Shortcut Launcher",
                Foreground = UiHelpers.Brush("#F8FAFC"),
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            leftHeader.Children.Add(titleText);

            _hotkeyBadge = new Border
            {
                Background = UiHelpers.Brush("#065F46"),
                BorderBrush = UiHelpers.Brush("#10B981"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _hotkeyBadgeText = new TextBlock
            {
                Text = "Ctrl + E Ready",
                Foreground = UiHelpers.Brush("#A7F3D0"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            _hotkeyBadge.Child = _hotkeyBadgeText;
            leftHeader.Children.Add(_hotkeyBadge);

            DockPanel.SetDock(leftHeader, Dock.Left);
            headerDock.Children.Add(leftHeader);

            // Right header buttons + Display Mode Switcher + Full Screen toggle
            StackPanel rightHeader = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

            _viewSwitcherBorder = new Border
            {
                Background = UiHelpers.Brush("#0F172A"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 6, 0),
                ToolTip = "Switch display version (Ctrl+Tab)"
            };
            StackPanel viewRow = new StackPanel { Orientation = Orientation.Horizontal };

            _modeIconBtn = UiHelpers.CreateStyledButton("Icon", "#2563EB", "#3B82F6", "#FFFFFF", 9, 4);
            _modeIconBtn.FontSize = 11.5;
            _modeIconBtn.Margin = new Thickness(0, 0, 2, 0);
            _modeIconBtn.Click += delegate { SetViewMode(LauncherViewModes.Icon); };
            viewRow.Children.Add(_modeIconBtn);

            _modeThumbBtn = UiHelpers.CreateStyledButton("Thumbnail", "#1E293B", "#334155", "#CBD5E1", 9, 4);
            _modeThumbBtn.FontSize = 11.5;
            _modeThumbBtn.Margin = new Thickness(0, 0, 2, 0);
            _modeThumbBtn.Click += delegate { SetViewMode(LauncherViewModes.Thumbnail); };
            viewRow.Children.Add(_modeThumbBtn);

            _modeSimpleBtn = UiHelpers.CreateStyledButton("Simple Name", "#1E293B", "#334155", "#CBD5E1", 9, 4);
            _modeSimpleBtn.FontSize = 11.5;
            _modeSimpleBtn.Click += delegate { SetViewMode(LauncherViewModes.Simple); };
            viewRow.Children.Add(_modeSimpleBtn);

            _viewSwitcherBorder.Child = viewRow;
            rightHeader.Children.Add(_viewSwitcherBorder);

            _visualsToggleBtn = UiHelpers.CreateStyledButton("Icons: On", "#334155", "#475569", "#E2E8F0", 9, 5);
            _visualsToggleBtn.FontSize = 11.5;
            _visualsToggleBtn.Margin = new Thickness(0, 0, 6, 0);
            _visualsToggleBtn.ToolTip = "Enable or disable icons & thumbnails while seeing all shortcuts (Ctrl+I)";
            _visualsToggleBtn.Click += delegate { ToggleVisualsInList(); };
            rightHeader.Children.Add(_visualsToggleBtn);

            Button addBtn = UiHelpers.CreateStyledButton("+ Add", "#2563EB", "#3B82F6", "#FFFFFF", 11, 5);
            addBtn.Margin = new Thickness(0, 0, 6, 0);
            addBtn.Click += delegate { OpenAddCardDialog(); };
            rightHeader.Children.Add(addBtn);

            Button settingsBtn = UiHelpers.CreateStyledButton("Settings", "#334155", "#475569", "#E2E8F0", 10, 5);
            settingsBtn.Margin = new Thickness(0, 0, 6, 0);
            settingsBtn.Click += delegate { OpenSettingsDialog(); };
            rightHeader.Children.Add(settingsBtn);

            _fullScreenBtn = UiHelpers.CreateStyledButton("Full Screen", "#334155", "#475569", "#E2E8F0", 9, 5);
            _fullScreenBtn.FontSize = 11.5;
            _fullScreenBtn.ToolTip = "Toggle Full Screen / Normal Window (F11)";
            _fullScreenBtn.Margin = new Thickness(0, 0, 6, 0);
            _fullScreenBtn.Click += delegate { ToggleFullScreen(); };
            rightHeader.Children.Add(_fullScreenBtn);

            Button hideBtn = UiHelpers.CreateStyledButton("Hide", "#334155", "#475569", "#CBD5E1", 10, 5);
            hideBtn.ToolTip = "Hide to System Tray (Esc) — Ctrl+E stays active";
            hideBtn.Margin = new Thickness(0, 0, 6, 0);
            hideBtn.Click += delegate { HideToTray(); };
            rightHeader.Children.Add(hideBtn);

            Button quitBtn = UiHelpers.CreateStyledButton("✕", "#7F1D1D", "#991B1B", "#FECACA", 9, 5);
            quitBtn.ToolTip = "Quit Application Completely";
            quitBtn.Click += delegate { ExitApplication(); };
            rightHeader.Children.Add(quitBtn);

            headerDock.Children.Add(rightHeader);
            _headerBar.Child = headerDock;
            Grid.SetRow(_headerBar, 0);
            mainGrid.Children.Add(_headerBar);

            // 2. Search + Type Filters + Shortcut HUD row
            StackPanel topBand = new StackPanel { Margin = new Thickness(18, 11, 18, 6) };

            Grid searchRow = new Grid();
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _searchBox = UiHelpers.CreateDarkTextBox("", 13);
            _searchBox.TextChanged += delegate { RefreshCardsGrid(); };
            Grid.SetColumn(_searchBox, 0);
            searchRow.Children.Add(_searchBox);

            TextBlock searchPlaceholder = new TextBlock
            {
                Text = "Filter shortcuts by name, link/app, browser, profile, or #...",
                Foreground = UiHelpers.Brush("#64748B"),
                FontSize = 12.5,
                Margin = new Thickness(13, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            _searchBox.TextChanged += delegate
            {
                searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            };
            Grid.SetColumn(searchPlaceholder, 0);
            searchRow.Children.Add(searchPlaceholder);

            StackPanel filterRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            _filterAllBtn = UiHelpers.CreateStyledButton("All", "#2563EB", "#3B82F6", "#FFFFFF", 10, 5);
            _filterAllBtn.FontSize = 11.5;
            _filterAllBtn.Margin = new Thickness(0, 0, 4, 0);
            _filterAllBtn.Click += delegate { _typeFilter = "All"; UpdateTypeFilterUi(); RefreshCardsGrid(); };
            filterRow.Children.Add(_filterAllBtn);

            _filterLinksBtn = UiHelpers.CreateStyledButton("Links", "#1E293B", "#334155", "#CBD5E1", 10, 5);
            _filterLinksBtn.FontSize = 11.5;
            _filterLinksBtn.Margin = new Thickness(0, 0, 4, 0);
            _filterLinksBtn.Click += delegate { _typeFilter = "Link"; UpdateTypeFilterUi(); RefreshCardsGrid(); };
            filterRow.Children.Add(_filterLinksBtn);

            _filterAppsBtn = UiHelpers.CreateStyledButton("Apps", "#1E293B", "#334155", "#CBD5E1", 10, 5);
            _filterAppsBtn.FontSize = 11.5;
            _filterAppsBtn.Click += delegate { _typeFilter = "App"; UpdateTypeFilterUi(); RefreshCardsGrid(); };
            filterRow.Children.Add(_filterAppsBtn);

            Grid.SetColumn(filterRow, 1);
            searchRow.Children.Add(filterRow);

            _countText = new TextBlock
            {
                Foreground = UiHelpers.Brush("#94A3B8"),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(_countText, 2);
            searchRow.Children.Add(_countText);
            topBand.Children.Add(searchRow);

            _hudBanner = new Border
            {
                Background = UiHelpers.Brush("#1E293B"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(12, 7, 12, 7),
                Margin = new Thickness(0, 8, 0, 0)
            };
            _hudText = new TextBlock
            {
                Foreground = UiHelpers.Brush("#94A3B8"),
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _hudBanner.Child = _hudText;
            topBand.Children.Add(_hudBanner);
            ResetHudToDefault();

            Grid.SetRow(topBand, 1);
            mainGrid.Children.Add(topBand);

            // 3. Shortcuts Content + Empty State
            Grid contentArea = new Grid { Margin = new Thickness(14, 4, 14, 8) };

            _scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _cardsPanel = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(2)
            };
            _simplePanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(4, 2, 4, 2)
            };
            _scroller.Content = _cardsPanel;
            contentArea.Children.Add(_scroller);

            _emptyStatePanel = BuildEmptyStatePanel();
            contentArea.Children.Add(_emptyStatePanel);

            Grid.SetRow(contentArea, 2);
            mainGrid.Children.Add(contentArea);

            // 4. Footer
            _footerBar = new Border
            {
                Background = UiHelpers.Brush("#1E293B"),
                CornerRadius = new CornerRadius(0, 0, 14, 14),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(18, 8, 18, 8)
            };
            DockPanel footerDock = new DockPanel();
            TextBlock footerHint = new TextBlock
            {
                Text = "Ctrl+E toggle  •  Ctrl+1..99 launch (hold Ctrl for 2 digits)  •  Ctrl+Tab display view  •  Ctrl+I icons  •  F11 full screen  •  Ctrl+N add  •  Esc hide",
                Foreground = UiHelpers.Brush("#64748B"),
                FontSize = 11.2,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(footerHint, Dock.Left);
            footerDock.Children.Add(footerHint);

            _footerBar.Child = footerDock;
            Grid.SetRow(_footerBar, 3);
            mainGrid.Children.Add(_footerBar);

            _shellBorder.Child = mainGrid;
            Content = _shellBorder;
        }

        private Border BuildEmptyStatePanel()
        {
            Border box = new Border
            {
                Background = UiHelpers.Brush("#1E293B"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(32),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 500,
                Visibility = Visibility.Collapsed
            };

            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = "No Shortcuts Yet",
                Foreground = UiHelpers.Brush("#F8FAFC"),
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            });
            sp.Children.Add(new TextBlock
            {
                Text = "Add Website Links (with any Chromium browser & profile) or Local Apps with shortcut numbers (1–99). Press Ctrl+E anytime to summon Shortcut Launcher.",
                Foreground = UiHelpers.Brush("#94A3B8"),
                FontSize = 13,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            });

            Button addFirst = UiHelpers.CreateStyledButton("+ Add Your First Shortcut", "#2563EB", "#3B82F6", "#FFFFFF", 18, 9);
            addFirst.HorizontalAlignment = HorizontalAlignment.Center;
            addFirst.Click += delegate { OpenAddCardDialog(); };
            sp.Children.Add(addFirst);

            box.Child = sp;
            return box;
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = AppIcon.CreateTrayIcon(),
                Text = "Shortcut Launcher (Ctrl+E)",
                Visible = true
            };

            System.Windows.Forms.ContextMenuStrip menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Open Shortcut Launcher (Ctrl+E)", null, delegate { Dispatcher.BeginInvoke(new Action(ShowFromTray)); });
            menu.Items.Add("Add Shortcut...", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    ShowFromTray();
                    OpenAddCardDialog();
                }));
            });
            menu.Items.Add("Toggle Full Screen / Normal", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    ShowFromTray();
                    ToggleFullScreen();
                }));
            });
            menu.Items.Add("Settings...", null, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    ShowFromTray();
                    OpenSettingsDialog();
                }));
            });
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Dispatcher.BeginInvoke(new Action(ExitApplication)); });

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.MouseClick += delegate(object s, System.Windows.Forms.MouseEventArgs e)
            {
                if (e.Button == System.Windows.Forms.MouseButtons.Left)
                {
                    Dispatcher.BeginInvoke(new Action(ToggleLauncherVisibility));
                }
            };
        }

        private void ToggleFullScreen()
        {
            ApplyFullScreenState(!_isFullScreen, true);
        }

        private void ApplyFullScreenState(bool fullScreen, bool saveConfig)
        {
            if (fullScreen == _isFullScreen) return;
            _isFullScreen = fullScreen;

            if (fullScreen)
            {
                _normalLeft = Left;
                _normalTop = Top;
                _normalWidth = Width > 100 ? Width : 920;
                _normalHeight = Height > 100 ? Height : 620;

                IntPtr hwnd = new WindowInteropHelper(this).EnsureHandle();
                System.Windows.Forms.Screen screen = System.Windows.Forms.Screen.FromHandle(hwnd);
                System.Drawing.Rectangle area = screen.WorkingArea;

                Matrix transform = Matrix.Identity;
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    transform = src.CompositionTarget.TransformFromDevice;
                }

                Point topLeft = transform.Transform(new Point(area.Left, area.Top));
                Point bottomRight = transform.Transform(new Point(area.Right, area.Bottom));

                _shellBorder.Margin = new Thickness(0);
                _shellBorder.CornerRadius = new CornerRadius(0);
                _headerBar.CornerRadius = new CornerRadius(0);
                _footerBar.CornerRadius = new CornerRadius(0);

                Left = topLeft.X;
                Top = topLeft.Y;
                Width = Math.Max(MinWidth, bottomRight.X - topLeft.X);
                Height = Math.Max(MinHeight, bottomRight.Y - topLeft.Y);

                _fullScreenBtn.Content = "Normal";
                _fullScreenBtn.Background = UiHelpers.Brush("#0284C7");
                _fullScreenBtn.Foreground = UiHelpers.Brush("#FFFFFF");
            }
            else
            {
                _shellBorder.Margin = new Thickness(10);
                _shellBorder.CornerRadius = new CornerRadius(14);
                _headerBar.CornerRadius = new CornerRadius(14, 14, 0, 0);
                _footerBar.CornerRadius = new CornerRadius(0, 0, 14, 14);

                Width = _normalWidth;
                Height = _normalHeight;
                if (!double.IsNaN(_normalLeft) && !double.IsNaN(_normalTop))
                {
                    Left = _normalLeft;
                    Top = _normalTop;
                }
                else
                {
                    Rect wa = SystemParameters.WorkArea;
                    Left = wa.Left + (wa.Width - Width) / 2;
                    Top = wa.Top + (wa.Height - Height) / 2;
                }

                _fullScreenBtn.Content = "Full Screen";
                _fullScreenBtn.Background = UiHelpers.Brush("#334155");
                _fullScreenBtn.Foreground = UiHelpers.Brush("#E2E8F0");
            }

            if (saveConfig)
            {
                _config.IsFullScreen = _isFullScreen;
                ConfigStore.Save(_config);
            }
        }

        private void UpdateHotkeyBadge(bool registered)
        {
            if (registered)
            {
                _hotkeyBadge.Background = UiHelpers.Brush("#065F46");
                _hotkeyBadge.BorderBrush = UiHelpers.Brush("#10B981");
                _hotkeyBadgeText.Text = "Ctrl + E Ready";
                _hotkeyBadgeText.Foreground = UiHelpers.Brush("#A7F3D0");
                _hotkeyBadge.ToolTip = "Global hotkey Ctrl+E is registered";
            }
            else
            {
                _hotkeyBadge.Background = UiHelpers.Brush("#78350F");
                _hotkeyBadge.BorderBrush = UiHelpers.Brush("#F59E0B");
                _hotkeyBadgeText.Text = "Ctrl + E Busy";
                _hotkeyBadgeText.Foreground = UiHelpers.Brush("#FDE68A");
                _hotkeyBadge.ToolTip = "Another app already registered Ctrl+E globally. Click the tray icon or close the conflicting app.";
            }
        }

        private void SetViewMode(string mode)
        {
            _config.ViewMode = LauncherViewModes.Normalize(mode);
            ConfigStore.Save(_config);
            UpdateViewSwitcherUi();
            RefreshCardsGrid();
        }

        private void CycleViewMode()
        {
            string cur = LauncherViewModes.Normalize(_config.ViewMode);
            string next = LauncherViewModes.Icon;
            if (cur == LauncherViewModes.Icon) next = LauncherViewModes.Thumbnail;
            else if (cur == LauncherViewModes.Thumbnail) next = LauncherViewModes.Simple;
            else next = LauncherViewModes.Icon;

            SetViewMode(next);
            ShowHudStatus("Display view: " + FormatViewModeLabel(next), false);
        }

        private static string FormatViewModeLabel(string mode)
        {
            if (mode == LauncherViewModes.Thumbnail) return "Thumbnail / Large Icon";
            if (mode == LauncherViewModes.Simple) return "Simple Name (No Icons)";
            return "Icon View";
        }

        private void ToggleVisualsInList()
        {
            _config.DisableVisualsInList = !_config.DisableVisualsInList;
            ConfigStore.Save(_config);
            UpdateViewSwitcherUi();
            RefreshCardsGrid();
            ShowHudStatus(_config.DisableVisualsInList ? "Icons & thumbnails disabled in list." : "Icons & thumbnails enabled.", false);
        }

        private void UpdateViewSwitcherUi()
        {
            string mode = LauncherViewModes.Normalize(_config.ViewMode);
            ApplyToggleStyle(_modeIconBtn, mode == LauncherViewModes.Icon, "#2563EB");
            ApplyToggleStyle(_modeThumbBtn, mode == LauncherViewModes.Thumbnail, "#2563EB");
            ApplyToggleStyle(_modeSimpleBtn, mode == LauncherViewModes.Simple, "#2563EB");

            if (_config.DisableVisualsInList)
            {
                _visualsToggleBtn.Content = "Icons: Off";
                _visualsToggleBtn.Background = UiHelpers.Brush("#7F1D1D");
                _visualsToggleBtn.Foreground = UiHelpers.Brush("#FECACA");
            }
            else
            {
                _visualsToggleBtn.Content = "Icons: On";
                _visualsToggleBtn.Background = UiHelpers.Brush("#334155");
                _visualsToggleBtn.Foreground = UiHelpers.Brush("#E2E8F0");
            }
        }

        private void UpdateTypeFilterUi()
        {
            ApplyToggleStyle(_filterAllBtn, _typeFilter == "All", "#2563EB");
            ApplyToggleStyle(_filterLinksBtn, _typeFilter == "Link", "#0284C7");
            ApplyToggleStyle(_filterAppsBtn, _typeFilter == "App", "#059669");
        }

        private static void ApplyToggleStyle(Button btn, bool active, string activeHex)
        {
            if (btn == null) return;
            if (active)
            {
                btn.Background = UiHelpers.Brush(activeHex);
                btn.Foreground = UiHelpers.Brush("#FFFFFF");
            }
            else
            {
                btn.Background = UiHelpers.Brush("#1E293B");
                btn.Foreground = UiHelpers.Brush("#CBD5E1");
            }
        }

        private void SetCtrlHighlight(bool ctrlActive)
        {
            if (_viewSwitcherBorder == null) return;
            _viewSwitcherBorder.BorderBrush = UiHelpers.Brush(ctrlActive ? "#38BDF8" : "#334155");
        }

        private void OnGlobalCtrlE()
        {
            ToggleLauncherVisibility();
        }

        public void ToggleLauncherVisibility()
        {
            if (IsVisible && IsActive)
            {
                HideToTray();
            }
            else
            {
                ShowFromTray();
            }
        }

        public void ShowFromTray()
        {
            ClearChordState();
            ShowInTaskbar = true;
            if (!IsVisible)
            {
                Show();
            }
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            if (_config.IsFullScreen)
            {
                ApplyFullScreenState(true, false);
            }
            Topmost = true;
            Activate();
            HotkeyManager.ForceForeground(this);
            Topmost = false;
            Focus();
        }

        private void HideToTray()
        {
            ClearChordState();
            SetCtrlHighlight(false);
            Hide();
            ShowInTaskbar = false;
        }

        private void RefreshCardsGrid()
        {
            _cardsPanel.Children.Clear();
            _simplePanel.Children.Clear();
            _renderedCardBorders.Clear();

            string query = _searchBox != null ? _searchBox.Text.Trim() : string.Empty;

            List<LauncherCard> filtered = new List<LauncherCard>();
            foreach (LauncherCard card in _config.Cards)
            {
                if (_typeFilter == "Link" && card.IsApp) continue;
                if (_typeFilter == "App" && !card.IsApp) continue;
                if (string.IsNullOrEmpty(query) || MatchesFilter(card, query))
                {
                    filtered.Add(card);
                }
            }

            _countText.Text = string.Format("{0} / 99 shortcuts", _config.Cards.Count);

            if (_config.Cards.Count == 0)
            {
                _emptyStatePanel.Visibility = Visibility.Visible;
                return;
            }

            _emptyStatePanel.Visibility = Visibility.Collapsed;

            string mode = LauncherViewModes.Normalize(_config.ViewMode);
            if (mode == LauncherViewModes.Simple)
            {
                _scroller.Content = _simplePanel;
                foreach (LauncherCard card in filtered)
                {
                    _simplePanel.Children.Add(BuildSimpleRowElement(card));
                }
            }
            else
            {
                _scroller.Content = _cardsPanel;
                foreach (LauncherCard card in filtered)
                {
                    if (mode == LauncherViewModes.Thumbnail)
                    {
                        _cardsPanel.Children.Add(BuildThumbnailCardElement(card));
                    }
                    else
                    {
                        _cardsPanel.Children.Add(BuildIconCardElement(card));
                    }
                }
            }
        }

        private static bool MatchesFilter(LauncherCard card, string query)
        {
            string q = query.ToLowerInvariant();
            if (card.Number.ToString().Contains(q)) return true;
            string typeLabel = card.IsApp ? "app" : "link";
            if (typeLabel.Contains(q)) return true;
            if (!string.IsNullOrEmpty(card.Title) && card.Title.ToLowerInvariant().Contains(q)) return true;
            if (!string.IsNullOrEmpty(card.Url) && card.Url.ToLowerInvariant().Contains(q)) return true;
            if (!string.IsNullOrEmpty(card.ProfileInput) && card.ProfileInput.ToLowerInvariant().Contains(q)) return true;
            if (!string.IsNullOrEmpty(card.BrowserExePath) && card.BrowserExePath.ToLowerInvariant().Contains(q)) return true;
            if (!string.IsNullOrEmpty(card.AppPath) && card.AppPath.ToLowerInvariant().Contains(q)) return true;
            return false;
        }

        private Border CreateTypeBadge(LauncherCard card)
        {
            if (card.IsApp)
            {
                return UiHelpers.CreatePillBadge("APP", "#064E3B", "#10B981", "#6EE7B7", 10);
            }
            return UiHelpers.CreatePillBadge("LINK", "#1E3A8A", "#3B82F6", "#93C5FD", 10);
        }

        private string GetPrimaryTitle(LauncherCard card)
        {
            if (!string.IsNullOrEmpty(card.Title)) return card.Title;
            return card.IsApp ? card.AppPath : card.Url;
        }

        private string GetSubtitle(LauncherCard card)
        {
            if (card.IsApp)
            {
                return string.IsNullOrEmpty(card.AppPath) ? "(No app path)" : card.AppPath;
            }
            return string.IsNullOrEmpty(card.Url) ? "(No URL)" : card.Url;
        }

        private string GetBottomMeta(LauncherCard card)
        {
            if (card.IsApp)
            {
                string file = string.IsNullOrEmpty(card.AppPath) ? "App" : Path.GetFileName(card.AppPath.Trim('"'));
                return "App: " + (string.IsNullOrEmpty(file) ? card.AppPath : file);
            }
            string browser = ChromeLauncher.FormatBrowserShortName(card, _config.ChromeExePath);
            string profile = ChromeLauncher.FormatProfileBadge(card.ProfileInput);
            return string.Format("{0} • {1}", browser, profile);
        }

        private UIElement BuildIconBox(LauncherCard card, int boxSize, int imgSize, double fallbackFontSize)
        {
            string accentHex = string.IsNullOrEmpty(card.AccentColor) ? "#3B82F6" : card.AccentColor;
            LauncherCard captured = card;

            Border box = new Border
            {
                Width = boxSize,
                Height = boxSize,
                CornerRadius = new CornerRadius(boxSize >= 48 ? 12 : 8),
                Background = UiHelpers.Brush(accentHex, 0.18),
                BorderBrush = UiHelpers.Brush(accentHex, 0.50),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };

            Grid g = new Grid();
            string title = GetPrimaryTitle(card);
            string fallbackGlyph = !string.IsNullOrEmpty(title)
                ? title.Substring(0, 1).ToUpperInvariant()
                : (card.IsApp ? "A" : "L");

            TextBlock fallbackText = new TextBlock
            {
                Text = fallbackGlyph,
                Foreground = UiHelpers.Brush("#F8FAFC"),
                FontSize = fallbackFontSize,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            g.Children.Add(fallbackText);

            Image iconImg = new Image
            {
                Width = imgSize,
                Height = imgSize,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(iconImg, BitmapScalingMode.HighQuality);

            ImageSource loaded = IconService.GetCardIcon(card, delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    ImageSource fresh = IconService.GetCardIcon(captured, null);
                    if (fresh != null)
                    {
                        iconImg.Source = fresh;
                        fallbackText.Visibility = Visibility.Collapsed;
                    }
                }));
            });

            if (loaded != null)
            {
                iconImg.Source = loaded;
                fallbackText.Visibility = Visibility.Collapsed;
            }

            g.Children.Add(iconImg);
            box.Child = g;
            return box;
        }

        private UIElement BuildIconCardElement(LauncherCard card)
        {
            LauncherCard captured = card;
            string accentHex = string.IsNullOrEmpty(card.AccentColor) ? "#3B82F6" : card.AccentColor;
            bool showVisuals = !_config.DisableVisualsInList;

            Border cardBorder = new Border
            {
                Width = 272,
                Height = 134,
                Margin = new Thickness(5),
                Background = UiHelpers.Brush("#1E293B"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Cursor = Cursors.Hand,
                ClipToBounds = true
            };

            Grid cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border stripe = new Border { Background = UiHelpers.Brush(accentHex) };
            Grid.SetRow(stripe, 0);
            cardGrid.Children.Add(stripe);

            Grid body = new Grid { Margin = new Thickness(12, 9, 12, 9) };
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel topRow = new DockPanel();
            StackPanel leftBadges = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Border numBadge = UiHelpers.CreatePillBadge(
                string.Format("Ctrl + {0}", card.Number),
                "#1E293B",
                accentHex,
                "#F8FAFC",
                11);
            numBadge.Background = UiHelpers.Brush(accentHex, 0.22);
            numBadge.Margin = new Thickness(0, 0, 5, 0);
            leftBadges.Children.Add(numBadge);
            leftBadges.Children.Add(CreateTypeBadge(card));

            DockPanel.SetDock(leftBadges, Dock.Left);
            topRow.Children.Add(leftBadges);

            topRow.Children.Add(BuildMiniCardActions(captured));
            Grid.SetRow(topRow, 0);
            body.Children.Add(topRow);

            Grid midGrid = new Grid { Margin = new Thickness(0, 6, 0, 4), VerticalAlignment = VerticalAlignment.Center };
            if (showVisuals)
            {
                midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                UIElement iconBox = BuildIconBox(card, 38, 26, 15);
                Grid.SetColumn(iconBox, 0);
                midGrid.Children.Add(iconBox);
            }
            else
            {
                midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textCol.Children.Add(new TextBlock
            {
                Text = GetPrimaryTitle(card),
                Foreground = UiHelpers.Brush("#F8FAFC"),
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            textCol.Children.Add(new TextBlock
            {
                Text = GetSubtitle(card),
                Foreground = UiHelpers.Brush(card.IsApp ? "#6EE7B7" : "#38BDF8"),
                FontSize = 11.2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0),
                ToolTip = GetSubtitle(card)
            });
            Grid.SetColumn(textCol, showVisuals ? 2 : 0);
            midGrid.Children.Add(textCol);

            Grid.SetRow(midGrid, 1);
            body.Children.Add(midGrid);

            Border metaPill = CreateMetaPill(card);
            Grid.SetRow(metaPill, 2);
            body.Children.Add(metaPill);

            Grid.SetRow(body, 1);
            cardGrid.Children.Add(body);
            cardBorder.Child = cardGrid;

            _renderedCardBorders[card.Number] = cardBorder;
            AttachCardMouseBehavior(cardBorder, captured, accentHex);
            return cardBorder;
        }

        private UIElement BuildThumbnailCardElement(LauncherCard card)
        {
            LauncherCard captured = card;
            string accentHex = string.IsNullOrEmpty(card.AccentColor) ? "#3B82F6" : card.AccentColor;
            bool showVisuals = !_config.DisableVisualsInList;

            Border cardBorder = new Border
            {
                Width = 272,
                Height = showVisuals ? 196 : 134,
                Margin = new Thickness(5),
                Background = UiHelpers.Brush("#1E293B"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Cursor = Cursors.Hand,
                ClipToBounds = true
            };

            Grid cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(showVisuals ? 92 : 34) });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border banner = new Border
            {
                Background = new LinearGradientBrush(
                    UiHelpers.ParseColor(accentHex, "#3B82F6"),
                    UiHelpers.ParseColor("#0F172A", "#0F172A"),
                    45)
                { Opacity = 0.35 },
                ClipToBounds = true
            };

            Grid bannerGrid = new Grid();
            if (showVisuals)
            {
                ImageSource thumbImg = IconService.GetCardThumbnail(card);
                if (thumbImg != null)
                {
                    Image bgThumb = new Image
                    {
                        Source = thumbImg,
                        Stretch = Stretch.UniformToFill,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    RenderOptions.SetBitmapScalingMode(bgThumb, BitmapScalingMode.HighQuality);
                    bannerGrid.Children.Add(bgThumb);

                    Border scrim = new Border
                    {
                        Background = new LinearGradientBrush(
                            Color.FromArgb(175, 15, 23, 42),
                            Color.FromArgb(40, 15, 23, 42),
                            90)
                    };
                    bannerGrid.Children.Add(scrim);
                }
                else
                {
                    Border tintBg = new Border { Background = UiHelpers.Brush(accentHex, 0.16) };
                    bannerGrid.Children.Add(tintBg);

                    UIElement bigIcon = BuildIconBox(card, 54, 38, 22);
                    ((FrameworkElement)bigIcon).HorizontalAlignment = HorizontalAlignment.Center;
                    ((FrameworkElement)bigIcon).VerticalAlignment = VerticalAlignment.Center;
                    ((FrameworkElement)bigIcon).Margin = new Thickness(0, 16, 0, 0);
                    bannerGrid.Children.Add(bigIcon);
                }
            }

            DockPanel overlayTop = new DockPanel
            {
                Margin = new Thickness(9, 7, 9, 0),
                VerticalAlignment = VerticalAlignment.Top
            };
            StackPanel leftBadges = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border numBadge = UiHelpers.CreatePillBadge(
                string.Format("Ctrl + {0}", card.Number),
                "#0F172A",
                accentHex,
                "#F8FAFC",
                11);
            numBadge.Margin = new Thickness(0, 0, 5, 0);
            leftBadges.Children.Add(numBadge);
            leftBadges.Children.Add(CreateTypeBadge(card));
            DockPanel.SetDock(leftBadges, Dock.Left);
            overlayTop.Children.Add(leftBadges);

            overlayTop.Children.Add(BuildMiniCardActions(captured));
            bannerGrid.Children.Add(overlayTop);

            banner.Child = bannerGrid;
            Grid.SetRow(banner, 0);
            cardGrid.Children.Add(banner);

            Grid body = new Grid { Margin = new Thickness(12, 8, 12, 9) };
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock
            {
                Text = GetPrimaryTitle(card),
                Foreground = UiHelpers.Brush("#F8FAFC"),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            mid.Children.Add(new TextBlock
            {
                Text = GetSubtitle(card),
                Foreground = UiHelpers.Brush(card.IsApp ? "#6EE7B7" : "#38BDF8"),
                FontSize = 11.2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0),
                ToolTip = GetSubtitle(card)
            });
            Grid.SetRow(mid, 0);
            body.Children.Add(mid);

            Border metaPill = CreateMetaPill(card);
            Grid.SetRow(metaPill, 1);
            body.Children.Add(metaPill);

            Grid.SetRow(body, 1);
            cardGrid.Children.Add(body);
            cardBorder.Child = cardGrid;

            _renderedCardBorders[card.Number] = cardBorder;
            AttachCardMouseBehavior(cardBorder, captured, accentHex);
            return cardBorder;
        }

        private UIElement BuildSimpleRowElement(LauncherCard card)
        {
            LauncherCard captured = card;
            string accentHex = string.IsNullOrEmpty(card.AccentColor) ? "#3B82F6" : card.AccentColor;

            Border rowBorder = new Border
            {
                Height = 42,
                Margin = new Thickness(2, 3, 2, 3),
                Padding = new Thickness(10, 0, 10, 0),
                Background = UiHelpers.Brush("#1E293B"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Cursor = Cursors.Hand
            };

            DockPanel dock = new DockPanel { LastChildFill = true };

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border numBadge = UiHelpers.CreatePillBadge(
                string.Format("Ctrl + {0}", card.Number),
                "#0F172A",
                accentHex,
                "#F8FAFC",
                11);
            numBadge.MinWidth = 64;
            numBadge.Margin = new Thickness(0, 0, 8, 0);
            left.Children.Add(numBadge);

            Border typeBadge = CreateTypeBadge(card);
            typeBadge.MinWidth = 42;
            typeBadge.Margin = new Thickness(0, 0, 10, 0);
            left.Children.Add(typeBadge);

            DockPanel.SetDock(left, Dock.Left);
            dock.Children.Add(left);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBlock metaText = new TextBlock
            {
                Text = GetBottomMeta(card),
                Foreground = UiHelpers.Brush("#94A3B8"),
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 10, 0),
                MaxWidth = 260,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = GetSubtitle(card)
            };
            right.Children.Add(metaText);
            right.Children.Add(BuildMiniCardActions(captured));

            DockPanel.SetDock(right, Dock.Right);
            dock.Children.Add(right);

            TextBlock nameText = new TextBlock
            {
                Text = GetPrimaryTitle(card),
                Foreground = UiHelpers.Brush("#F8FAFC"),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = GetSubtitle(card)
            };
            dock.Children.Add(nameText);

            rowBorder.Child = dock;
            _renderedCardBorders[card.Number] = rowBorder;
            AttachCardMouseBehavior(rowBorder, captured, accentHex);
            return rowBorder;
        }

        private StackPanel BuildMiniCardActions(LauncherCard captured)
        {
            StackPanel miniActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Button editBtn = UiHelpers.CreateStyledButton("Edit", "#334155", "#475569", "#E2E8F0", 7, 2);
            editBtn.FontSize = 10.5;
            editBtn.Margin = new Thickness(0, 0, 4, 0);
            editBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                OpenEditCardDialog(captured);
            };
            miniActions.Children.Add(editBtn);

            Button delBtn = UiHelpers.CreateStyledButton("✕", "#334155", "#991B1B", "#FCA5A5", 6, 2);
            delBtn.FontSize = 10.5;
            delBtn.ToolTip = "Delete Shortcut";
            delBtn.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                DeleteCard(captured);
            };
            miniActions.Children.Add(delBtn);
            return miniActions;
        }

        private Border CreateMetaPill(LauncherCard card)
        {
            string toolTip = card.IsApp
                ? (card.AppPath ?? "")
                : (string.IsNullOrEmpty(card.ProfileInput) ? "Default Profile" : card.ProfileInput);

            Border pill = new Border
            {
                Background = UiHelpers.Brush("#0F172A"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 3, 7, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                MaxWidth = 244,
                ToolTip = toolTip
            };
            pill.Child = new TextBlock
            {
                Text = GetBottomMeta(card),
                Foreground = UiHelpers.Brush("#CBD5E1"),
                FontSize = 11,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            return pill;
        }

        private void AttachCardMouseBehavior(Border element, LauncherCard captured, string accentHex)
        {
            element.MouseEnter += delegate
            {
                element.Background = UiHelpers.Brush("#263449");
                element.BorderBrush = UiHelpers.Brush(accentHex);
            };
            element.MouseLeave += delegate
            {
                element.Background = UiHelpers.Brush("#1E293B");
                element.BorderBrush = UiHelpers.Brush("#334155");
            };
            element.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource is DependencyObject)
                {
                    LaunchCard(captured);
                }
            };
        }

        private void HighlightChordPrefixMatches(int prefixDigit)
        {
            int min = prefixDigit == 0 ? 1 : prefixDigit * 10;
            int max = prefixDigit == 0 ? 9 : prefixDigit * 10 + 9;

            foreach (KeyValuePair<int, Border> kv in _renderedCardBorders)
            {
                int num = kv.Key;
                Border b = kv.Value;
                if (num == prefixDigit || (num >= min && num <= max))
                {
                    b.BorderBrush = UiHelpers.Brush("#38BDF8");
                    b.Background = UiHelpers.Brush("#1E3A8A");
                }
                else
                {
                    b.BorderBrush = UiHelpers.Brush("#334155");
                    b.Background = UiHelpers.Brush("#1E293B");
                }
            }
        }

        private void ClearChordCardHighlights()
        {
            foreach (Border b in _renderedCardBorders.Values)
            {
                b.BorderBrush = UiHelpers.Brush("#334155");
                b.Background = UiHelpers.Brush("#1E293B");
            }
        }

        private void OpenAddCardDialog()
        {
            int nextNum = ConfigStore.GetNextAvailableNumber(_config.Cards);
            if (nextNum < 1)
            {
                ShowHudStatus("Maximum of 99 shortcuts reached. Edit or delete an existing shortcut first.", true);
                return;
            }

            CardEditorDialog dlg = new CardEditorDialog(null, _config.Cards, _config.ChromeExePath, nextNum)
            {
                Owner = this
            };
            if (dlg.ShowDialog() == true && dlg.ResultCard != null)
            {
                UpsertCard(dlg.ResultCard, -1);
                ConfigStore.Save(_config);
                RefreshCardsGrid();
                ShowHudStatus(string.Format("Added #{0}: {1}", dlg.ResultCard.Number, dlg.ResultCard.Title), false);
            }
        }

        private void OpenEditCardDialog(LauncherCard existing)
        {
            int oldNum = existing.Number;
            CardEditorDialog dlg = new CardEditorDialog(existing, _config.Cards, _config.ChromeExePath, existing.Number)
            {
                Owner = this
            };
            if (dlg.ShowDialog() == true && dlg.ResultCard != null)
            {
                UpsertCard(dlg.ResultCard, oldNum);
                ConfigStore.Save(_config);
                RefreshCardsGrid();
                ShowHudStatus(string.Format("Updated #{0}: {1}", dlg.ResultCard.Number, dlg.ResultCard.Title), false);
            }
        }

        private void UpsertCard(LauncherCard updated, int previousNumber)
        {
            LauncherCard existingById = null;
            LauncherCard conflict = null;

            foreach (LauncherCard c in _config.Cards)
            {
                if (c.Id == updated.Id) existingById = c;
                else if (c.Number == updated.Number) conflict = c;
            }

            if (conflict != null)
            {
                if (previousNumber >= 1 && previousNumber <= 99 && previousNumber != updated.Number)
                {
                    conflict.Number = previousNumber;
                }
                else
                {
                    int freeNum = ConfigStore.GetNextAvailableNumber(_config.Cards);
                    if (freeNum >= 1)
                    {
                        conflict.Number = freeNum;
                    }
                }
            }

            if (existingById != null)
            {
                _config.Cards.Remove(existingById);
            }
            _config.Cards.Add(updated);
        }

        private void DeleteCard(LauncherCard card)
        {
            MessageBoxResult res = MessageBox.Show(
                this,
                string.Format("Delete shortcut #{0} ({1})?", card.Number, card.Title),
                "Delete Shortcut",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (res == MessageBoxResult.Yes)
            {
                _config.Cards.Remove(card);
                ConfigStore.Save(_config);
                RefreshCardsGrid();
                ShowHudStatus(string.Format("Deleted shortcut #{0}.", card.Number), false);
            }
        }

        private void OpenSettingsDialog()
        {
            SettingsDialog dlg = new SettingsDialog(_config) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                UpdateViewSwitcherUi();
                RefreshCardsGrid();
            }
        }

        // ---------------- Ctrl + 1..99, Display, & Full Screen Shortcuts ----------------

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            Key actualKey = (e.Key == Key.ImeProcessed) ? e.ImeProcessedKey : e.Key;

            if (actualKey == Key.Escape)
            {
                if (!string.IsNullOrEmpty(_digitBuffer))
                {
                    ClearChordState();
                }
                else if (_isFullScreen)
                {
                    ApplyFullScreenState(false, true);
                }
                else
                {
                    HideToTray();
                }
                e.Handled = true;
                return;
            }

            if (actualKey == Key.F11 && !e.IsRepeat)
            {
                e.Handled = true;
                ToggleFullScreen();
                return;
            }

            bool ctrlDown = (Keyboard.Modifiers & ModifierKeys.Control) != 0 ||
                            Keyboard.IsKeyDown(Key.LeftCtrl) ||
                            Keyboard.IsKeyDown(Key.RightCtrl);

            if (!ctrlDown)
            {
                // If chord is waiting and user presses Enter or Space, commit single digit immediately
                if (_digitBuffer.Length == 1 && (actualKey == Key.Return || actualKey == Key.Space))
                {
                    e.Handled = true;
                    CommitSingleDigitBuffer();
                }
                return;
            }

            SetCtrlHighlight(true);
            if (string.IsNullOrEmpty(_digitBuffer) && (actualKey == Key.LeftCtrl || actualKey == Key.RightCtrl))
            {
                _hudBanner.Background = UiHelpers.Brush("#172554");
                _hudBanner.BorderBrush = UiHelpers.Brush("#38BDF8");
                _hudText.Foreground = UiHelpers.Brush("#E0F2FE");
                _hudText.Text = "Ctrl held: Press 1..99 to launch (keep Ctrl held for 2-digit like 11)  •  Tab view  •  I icons  •  N add";
            }

            if (actualKey == Key.Tab && !e.IsRepeat)
            {
                e.Handled = true;
                CycleViewMode();
                return;
            }

            if (actualKey == Key.I && !e.IsRepeat)
            {
                e.Handled = true;
                ToggleVisualsInList();
                return;
            }

            if (actualKey == Key.F && (Keyboard.Modifiers & ModifierKeys.Shift) != 0 && !e.IsRepeat)
            {
                e.Handled = true;
                ToggleFullScreen();
                return;
            }

            if (actualKey == Key.N && !e.IsRepeat)
            {
                e.Handled = true;
                OpenAddCardDialog();
                return;
            }

            if (actualKey == Key.F && !e.IsRepeat)
            {
                e.Handled = true;
                _searchBox.Focus();
                return;
            }

            if (actualKey == Key.E && !e.IsRepeat && !_hotkeyManager.IsRegistered)
            {
                e.Handled = true;
                HideToTray();
                return;
            }

            int digit = ExtractDigit(actualKey);
            if (digit >= 0)
            {
                e.Handled = true;
                if (e.IsRepeat) return;

                HandleCtrlDigit(digit);
                return;
            }

            if ((actualKey == Key.Return || actualKey == Key.Space) && _digitBuffer.Length == 1)
            {
                e.Handled = true;
                CommitSingleDigitBuffer();
            }
        }

        private void OnWindowPreviewKeyUp(object sender, KeyEventArgs e)
        {
            bool ctrlStillDown = (Keyboard.Modifiers & ModifierKeys.Control) != 0 &&
                                 (Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl));

            if (!ctrlStillDown)
            {
                SetCtrlHighlight(false);
                if (_digitBuffer.Length == 1)
                {
                    CommitSingleDigitBuffer();
                }
                else if (string.IsNullOrEmpty(_digitBuffer) && !_statusResetTimer.IsEnabled)
                {
                    ResetHudToDefault();
                }
            }
        }

        private void HandleCtrlDigit(int digit)
        {
            _chordTimer.Stop();
            _statusResetTimer.Stop();
            _digitBuffer += digit.ToString();

            if (_digitBuffer.Length >= 2)
            {
                int twoDigitNum;
                bool ok = int.TryParse(_digitBuffer, out twoDigitNum);
                _digitBuffer = string.Empty;
                ClearChordCardHighlights();
                ResetHudToDefault();

                if (ok && twoDigitNum >= 1 && twoDigitNum <= 99)
                {
                    LaunchByNumber(twoDigitNum);
                }
                else
                {
                    ShowHudStatus("Shortcut number must be between 1 and 99.", true);
                }
                return;
            }

            if (!HasTwoDigitCardWithPrefix(digit) && digit >= 1)
            {
                _digitBuffer = string.Empty;
                ClearChordCardHighlights();
                ResetHudToDefault();
                LaunchByNumber(digit);
                return;
            }

            // Two-digit cards exist with this prefix (e.g., #11 when #1 is pressed)
            HighlightChordPrefixMatches(digit);
            _hudBanner.Background = UiHelpers.Brush("#1E3A8A");
            _hudBanner.BorderBrush = UiHelpers.Brush("#38BDF8");
            _hudText.Foreground = UiHelpers.Brush("#F8FAFC");

            if (digit >= 1)
            {
                string singleLabel = DescribeCardNumber(digit);
                string twoDigitHint = BuildTwoDigitHint(digit);
                _hudText.Text = string.Format(
                    "Ctrl + {0}_  →  Release Ctrl / Enter for {1}   |   Keep Ctrl + press digit for {2}",
                    digit,
                    singleLabel,
                    twoDigitHint);
            }
            else
            {
                _hudText.Text = "Ctrl + 0_  →  Press 1–9 for #1–#9";
            }

            _chordTimer.Start();
        }

        private string DescribeCardNumber(int num)
        {
            foreach (LauncherCard c in _config.Cards)
            {
                if (c.Number == num)
                {
                    return string.Format("#{0} ({1})", num, GetPrimaryTitle(c));
                }
            }
            return "#" + num;
        }

        private string BuildTwoDigitHint(int prefixDigit)
        {
            int min = prefixDigit * 10;
            int max = prefixDigit * 10 + 9;
            List<string> items = new List<string>();
            foreach (LauncherCard c in _config.Cards)
            {
                if (c.Number >= min && c.Number <= max)
                {
                    items.Add(string.Format("#{0} ({1})", c.Number, GetPrimaryTitle(c)));
                    if (items.Count >= 3) break;
                }
            }
            return items.Count > 0 ? string.Join(", ", items.ToArray()) : string.Format("#{0}0–#{0}9", prefixDigit);
        }

        private bool HasTwoDigitCardWithPrefix(int firstDigit)
        {
            int min = firstDigit == 0 ? 1 : firstDigit * 10;
            int max = firstDigit == 0 ? 9 : firstDigit * 10 + 9;
            foreach (LauncherCard c in _config.Cards)
            {
                if (c.Number >= min && c.Number <= max)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnChordTimeout(object sender, EventArgs e)
        {
            _chordTimer.Stop();
            CommitSingleDigitBuffer();
        }

        private void CommitSingleDigitBuffer()
        {
            _chordTimer.Stop();
            ClearChordCardHighlights();
            if (_digitBuffer.Length != 1)
            {
                _digitBuffer = string.Empty;
                ResetHudToDefault();
                return;
            }

            int num;
            bool ok = int.TryParse(_digitBuffer, out num);
            _digitBuffer = string.Empty;
            ResetHudToDefault();

            if (ok && num >= 1 && num <= 99)
            {
                LaunchByNumber(num);
            }
        }

        private void ClearChordState()
        {
            _chordTimer.Stop();
            _digitBuffer = string.Empty;
            ClearChordCardHighlights();
            ResetHudToDefault();
        }

        private static int ExtractDigit(Key key)
        {
            if (key >= Key.D0 && key <= Key.D9) return (int)(key - Key.D0);
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return (int)(key - Key.NumPad0);
            return -1;
        }

        private void LaunchByNumber(int number)
        {
            LauncherCard target = null;
            foreach (LauncherCard c in _config.Cards)
            {
                if (c.Number == number)
                {
                    target = c;
                    break;
                }
            }

            if (target == null)
            {
                ShowHudStatus(string.Format("No shortcut assigned to Ctrl + {0}.", number), true);
                return;
            }

            LaunchCard(target);
        }

        private void LaunchCard(LauncherCard card)
        {
            string err;
            ChromeLauncher.Launch(card, _config.ChromeExePath, out err);
            if (!string.IsNullOrEmpty(err))
            {
                ShowHudStatus(err, true);
                return;
            }

            ShowHudStatus(string.Format("Launched #{0} ({1})", card.Number, card.Title), false);
            if (!_config.KeepOpenAfterLaunch)
            {
                HideToTray();
            }
        }

        private void ResetHudToDefault()
        {
            if (_hudBanner == null || _hudText == null) return;
            _hudBanner.Background = UiHelpers.Brush("#1E293B");
            _hudBanner.BorderBrush = UiHelpers.Brush("#334155");
            _hudText.Foreground = UiHelpers.Brush("#94A3B8");
            _hudText.Text = "Ready: Press Ctrl + 1..99 to launch  •  Ctrl + Tab switch display (Icon / Thumbnail / Simple)  •  F11 Full Screen";
        }

        private void ShowHudStatus(string message, bool isError)
        {
            _statusResetTimer.Stop();
            _hudBanner.Background = UiHelpers.Brush(isError ? "#7F1D1D" : "#064E3B");
            _hudBanner.BorderBrush = UiHelpers.Brush(isError ? "#EF4444" : "#10B981");
            _hudText.Foreground = UiHelpers.Brush(isError ? "#FECACA" : "#A7F3D0");
            _hudText.Text = message;
            _statusResetTimer.Start();
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isExiting)
            {
                e.Cancel = true;
                HideToTray();
            }
        }

        public void ExitApplication()
        {
            _isExiting = true;
            _chordTimer.Stop();
            _statusResetTimer.Stop();
            _hotkeyManager.Dispose();

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }

            if (Application.Current != null)
            {
                Application.Current.Shutdown();
            }
        }
    }
}
