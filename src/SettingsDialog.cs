using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ShortcutLauncher
{
    /// <summary>
    /// Settings modal for Shortcut Launcher preferences, default display mode, and Chromium browser detection.
    /// </summary>
    public class SettingsDialog : Window
    {
        private readonly AppConfig _config;
        private CheckBox _startupCheck;
        private CheckBox _keepOpenCheck;
        private CheckBox _disableVisualsCheck;
        private ComboBox _viewModeCombo;
        private TextBox _chromePathBox;
        private StackPanel _browsersListPanel;

        public SettingsDialog(AppConfig config)
        {
            _config = config;

            Title = "Shortcut Launcher Settings";
            Width = 560;
            MaxHeight = 760;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;

            BuildUi();
            PopulateDetectedBrowsers();
        }

        private void BuildUi()
        {
            Border outer = new Border
            {
                Background = UiHelpers.Brush("#1E293B"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(20),
                Margin = new Thickness(10)
            };

            StackPanel root = new StackPanel();

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            };

            TextBlock titleLbl = new TextBlock
            {
                Text = "Shortcut Launcher Settings",
                Foreground = UiHelpers.Brush("#F8FAFC"),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(titleLbl, Dock.Left);
            header.Children.Add(titleLbl);

            Button closeBtn = UiHelpers.CreateStyledButton("✕", "#334155", "#475569", "#E2E8F0", 9, 4);
            closeBtn.Click += delegate { DialogResult = false; Close(); };
            DockPanel.SetDock(closeBtn, Dock.Right);
            header.Children.Add(closeBtn);
            root.Children.Add(header);

            _startupCheck = new CheckBox
            {
                Content = "Start with Windows (minimized to tray so Ctrl+E is always ready)",
                IsChecked = StartupManager.IsEnabled(),
                Foreground = UiHelpers.Brush("#E2E8F0"),
                FontSize = 12.5,
                Margin = new Thickness(0, 4, 0, 7)
            };
            root.Children.Add(_startupCheck);

            _keepOpenCheck = new CheckBox
            {
                Content = "Keep launcher window open after opening a shortcut",
                IsChecked = _config.KeepOpenAfterLaunch,
                Foreground = UiHelpers.Brush("#E2E8F0"),
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 7)
            };
            root.Children.Add(_keepOpenCheck);

            _disableVisualsCheck = new CheckBox
            {
                Content = "Disable icons & thumbnails when viewing the full shortcut list",
                IsChecked = _config.DisableVisualsInList,
                Foreground = UiHelpers.Brush("#E2E8F0"),
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 10)
            };
            root.Children.Add(_disableVisualsCheck);

            root.Children.Add(UiHelpers.CreateFieldLabel("Default Display Mode"));
            _viewModeCombo = new ComboBox
            {
                Margin = new Thickness(0, 0, 0, 8),
                FontSize = 12.5,
                Padding = new Thickness(8, 5, 8, 5)
            };
            _viewModeCombo.Items.Add(new ComboBoxItem { Content = "Icon View", Tag = LauncherViewModes.Icon });
            _viewModeCombo.Items.Add(new ComboBoxItem { Content = "Thumbnail / Large Icon View", Tag = LauncherViewModes.Thumbnail });
            _viewModeCombo.Items.Add(new ComboBoxItem { Content = "Simple Name (Text List Only)", Tag = LauncherViewModes.Simple });
            SelectViewModeCombo(_config.ViewMode);
            root.Children.Add(_viewModeCombo);

            root.Children.Add(UiHelpers.CreateFieldLabel("Default Fallback Browser Executable (leave blank for auto-detect)"));
            Grid chromeRow = new Grid();
            chromeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            chromeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            chromeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _chromePathBox = UiHelpers.CreateDarkTextBox(_config.ChromeExePath ?? "", 12);
            Grid.SetColumn(_chromePathBox, 0);
            chromeRow.Children.Add(_chromePathBox);

            Button browseBtn = UiHelpers.CreateStyledButton("Browse...", "#334155", "#475569", "#F8FAFC", 12, 7);
            browseBtn.Click += OnBrowseChrome;
            Grid.SetColumn(browseBtn, 2);
            chromeRow.Children.Add(browseBtn);
            root.Children.Add(chromeRow);

            // Detected Chromium Browsers panel
            DockPanel detHeader = new DockPanel { Margin = new Thickness(0, 10, 0, 4) };
            TextBlock detTitle = new TextBlock
            {
                Text = "Detected Chromium Browsers & Profiles",
                Foreground = UiHelpers.Brush("#CBD5E1"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(detTitle, Dock.Left);
            detHeader.Children.Add(detTitle);

            Button refreshBtn = UiHelpers.CreateStyledButton("Re-scan", "#334155", "#475569", "#E2E8F0", 9, 3);
            refreshBtn.FontSize = 11;
            refreshBtn.HorizontalAlignment = HorizontalAlignment.Right;
            refreshBtn.Click += delegate { PopulateDetectedBrowsers(); };
            DockPanel.SetDock(refreshBtn, Dock.Right);
            detHeader.Children.Add(refreshBtn);
            root.Children.Add(detHeader);

            Border browsersBox = new Border
            {
                Background = UiHelpers.Brush("#0F172A"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8),
                MaxHeight = 165,
                Margin = new Thickness(0, 0, 0, 10)
            };
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _browsersListPanel = new StackPanel();
            sv.Content = _browsersListPanel;
            browsersBox.Child = sv;
            root.Children.Add(browsersBox);

            string cfgPath = ConfigStore.GetConfigPath();
            TextBlock cfgLbl = new TextBlock
            {
                Text = "Saved shortcuts file: " + cfgPath,
                Foreground = UiHelpers.Brush("#64748B"),
                FontSize = 11,
                Margin = new Thickness(0, 0, 0, 10),
                TextWrapping = TextWrapping.Wrap
            };
            root.Children.Add(cfgLbl);

            DockPanel actions = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            Button openFolderBtn = UiHelpers.CreateStyledButton("Open Config Folder", "#334155", "#475569", "#E2E8F0", 12, 7);
            openFolderBtn.Click += delegate
            {
                string dir = Path.GetDirectoryName(cfgPath);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    Process.Start("explorer.exe", dir);
                }
            };
            DockPanel.SetDock(openFolderBtn, Dock.Left);
            actions.Children.Add(openFolderBtn);

            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancelBtn = UiHelpers.CreateStyledButton("Cancel", "#334155", "#475569", "#E2E8F0", 14, 7);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += delegate { DialogResult = false; Close(); };
            rightBtns.Children.Add(cancelBtn);

            Button saveBtn = UiHelpers.CreateStyledButton("Save Settings", "#2563EB", "#3B82F6", "#FFFFFF", 16, 7);
            saveBtn.Click += OnSave;
            rightBtns.Children.Add(saveBtn);

            actions.Children.Add(rightBtns);
            root.Children.Add(actions);

            outer.Child = root;
            Content = outer;

            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    DialogResult = false;
                    Close();
                    e.Handled = true;
                }
            };
        }

        private void SelectViewModeCombo(string mode)
        {
            string normalized = LauncherViewModes.Normalize(mode);
            foreach (object obj in _viewModeCombo.Items)
            {
                ComboBoxItem item = obj as ComboBoxItem;
                if (item != null && string.Equals(item.Tag as string, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    _viewModeCombo.SelectedItem = item;
                    return;
                }
            }
            _viewModeCombo.SelectedIndex = 0;
        }

        private void PopulateDetectedBrowsers()
        {
            _browsersListPanel.Children.Clear();
            List<DetectedBrowser> browsers = ChromeLauncher.DetectBrowsers();
            if (browsers.Count == 0)
            {
                _browsersListPanel.Children.Add(new TextBlock
                {
                    Text = "No Chromium browsers detected automatically.",
                    Foreground = UiHelpers.Brush("#F87171"),
                    FontSize = 11.5
                });
                return;
            }

            foreach (DetectedBrowser b in browsers)
            {
                DetectedBrowser captured = b;
                DockPanel row = new DockPanel { Margin = new Thickness(0, 3, 0, 5) };

                Button useBtn = UiHelpers.CreateStyledButton("Set Default", "#334155", "#2563EB", "#E2E8F0", 8, 3);
                useBtn.FontSize = 10.5;
                useBtn.VerticalAlignment = VerticalAlignment.Center;
                useBtn.Click += delegate { _chromePathBox.Text = captured.ExePath; };
                DockPanel.SetDock(useBtn, Dock.Right);
                row.Children.Add(useBtn);

                StackPanel info = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
                int profCount = captured.Profiles != null ? captured.Profiles.Count : 0;
                info.Children.Add(new TextBlock
                {
                    Text = string.Format("{0}  ({1} profile{2})", captured.Name, profCount, profCount == 1 ? "" : "s"),
                    Foreground = UiHelpers.Brush("#F8FAFC"),
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold
                });
                info.Children.Add(new TextBlock
                {
                    Text = captured.ExePath,
                    Foreground = UiHelpers.Brush("#94A3B8"),
                    FontSize = 10.5,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = captured.ExePath
                });
                if (!string.IsNullOrEmpty(captured.DefaultUserDataDir))
                {
                    info.Children.Add(new TextBlock
                    {
                        Text = "Profiles: " + captured.DefaultUserDataDir,
                        Foreground = UiHelpers.Brush("#64748B"),
                        FontSize = 10,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        ToolTip = captured.DefaultUserDataDir
                    });
                }

                row.Children.Add(info);
                _browsersListPanel.Children.Add(row);
            }
        }

        private void OnBrowseChrome(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Browser Executable (*.exe)|*.exe|All Files (*.*)|*.*",
                Title = "Select Default Chromium Browser Executable"
            };
            if (dlg.ShowDialog() == true)
            {
                _chromePathBox.Text = dlg.FileName;
            }
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            StartupManager.SetEnabled(_startupCheck.IsChecked == true);
            _config.KeepOpenAfterLaunch = (_keepOpenCheck.IsChecked == true);
            _config.DisableVisualsInList = (_disableVisualsCheck.IsChecked == true);
            _config.ChromeExePath = _chromePathBox.Text.Trim();

            ComboBoxItem sel = _viewModeCombo.SelectedItem as ComboBoxItem;
            if (sel != null && sel.Tag is string)
            {
                _config.ViewMode = LauncherViewModes.Normalize((string)sel.Tag);
            }

            ConfigStore.Save(_config);
            DialogResult = true;
            Close();
        }
    }
}
