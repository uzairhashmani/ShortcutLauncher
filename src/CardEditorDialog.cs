using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ShortcutLauncher
{
    /// <summary>
    /// Modal dialog to add or edit a Shortcut card (Website Link or Local App) with icon, thumbnail, and Chromium profile options.
    /// </summary>
    public class CardEditorDialog : Window
    {
        private static readonly string[] SwatchColors = new string[]
        {
            "#3B82F6", "#10B981", "#F59E0B", "#EC4899", "#8B5CF6", "#06B6D4"
        };

        private readonly List<LauncherCard> _existingCards;
        private readonly string _editingId;
        private readonly string _globalBrowserPath;

        private string _cardType;
        private Button _linkTypeBtn;
        private Button _appTypeBtn;
        private StackPanel _linkSection;
        private StackPanel _appSection;

        private TextBox _numberBox;
        private TextBox _titleBox;
        private TextBox _urlBox;
        private TextBox _profileBox;
        private TextBox _browserExeBox;
        private TextBox _appPathBox;
        private TextBox _appArgsBox;
        private TextBox _iconPathBox;
        private TextBox _thumbPathBox;

        private Image _iconPreviewImg;
        private Image _thumbPreviewImg;
        private TextBlock _numberHint;
        private TextBlock _previewHint;
        private TextBlock _errorText;
        private string _selectedColor;
        private readonly List<Border> _swatchBorders = new List<Border>();

        public LauncherCard ResultCard { get; private set; }

        public CardEditorDialog(LauncherCard cardToEdit, List<LauncherCard> existingCards, string globalBrowserPath, int suggestedNumber)
        {
            _existingCards = existingCards ?? new List<LauncherCard>();
            _editingId = cardToEdit != null ? cardToEdit.Id : null;
            _globalBrowserPath = globalBrowserPath;
            _cardType = cardToEdit != null ? LauncherCardTypes.Normalize(cardToEdit.CardType) : LauncherCardTypes.Link;
            _selectedColor = (cardToEdit != null && !string.IsNullOrEmpty(cardToEdit.AccentColor))
                ? cardToEdit.AccentColor
                : SwatchColors[0];

            Title = cardToEdit == null ? "Add Shortcut" : "Edit Shortcut";
            Width = 570;
            MaxHeight = 760;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;

            BuildUi(cardToEdit, suggestedNumber);
            ApplyCardTypeVisibility();
            UpdateLivePreview();
            RefreshVisualPreviews();
        }

        private void BuildUi(LauncherCard cardToEdit, int suggestedNumber)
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

            Grid container = new Grid();
            container.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Scroll body
            container.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Actions

            // Header
            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            };

            TextBlock titleLbl = new TextBlock
            {
                Text = cardToEdit == null ? "Add Shortcut" : "Edit Shortcut",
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
            header.HorizontalAlignment = HorizontalAlignment.Stretch;
            header.Children.Add(closeBtn);
            Grid.SetRow(header, 0);
            container.Children.Add(header);

            ScrollViewer scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 580,
                Padding = new Thickness(0, 0, 4, 0)
            };

            StackPanel root = new StackPanel();

            // Shortcut Type Selector (Link vs App)
            root.Children.Add(UiHelpers.CreateFieldLabel("Shortcut Type"));
            Grid typeGrid = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            typeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            typeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            typeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _linkTypeBtn = UiHelpers.CreateStyledButton("Website Link (Browser + Profile)", "#2563EB", "#3B82F6", "#FFFFFF", 10, 7);
            _linkTypeBtn.Click += delegate { _cardType = LauncherCardTypes.Link; ApplyCardTypeVisibility(); UpdateLivePreview(); };
            Grid.SetColumn(_linkTypeBtn, 0);
            typeGrid.Children.Add(_linkTypeBtn);

            _appTypeBtn = UiHelpers.CreateStyledButton("Local App / Program / File", "#334155", "#475569", "#E2E8F0", 10, 7);
            _appTypeBtn.Click += delegate { _cardType = LauncherCardTypes.App; ApplyCardTypeVisibility(); UpdateLivePreview(); };
            Grid.SetColumn(_appTypeBtn, 2);
            typeGrid.Children.Add(_appTypeBtn);

            root.Children.Add(typeGrid);

            // Row 1: Number (1-99) + Title
            Grid topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(125) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel numCol = new StackPanel();
            numCol.Children.Add(UiHelpers.CreateFieldLabel("Shortcut # (1-99)"));
            string numInit = cardToEdit != null ? cardToEdit.Number.ToString() : (suggestedNumber > 0 ? suggestedNumber.ToString() : "1");
            _numberBox = UiHelpers.CreateDarkTextBox(numInit, 13);
            _numberBox.TextChanged += delegate { UpdateNumberHint(); };
            numCol.Children.Add(_numberBox);
            Grid.SetColumn(numCol, 0);
            topGrid.Children.Add(numCol);

            StackPanel titleCol = new StackPanel();
            titleCol.Children.Add(UiHelpers.CreateFieldLabel("Shortcut Name / Title (optional)"));
            _titleBox = UiHelpers.CreateDarkTextBox(cardToEdit != null ? cardToEdit.Title : "", 13);
            titleCol.Children.Add(_titleBox);
            Grid.SetColumn(titleCol, 2);
            topGrid.Children.Add(titleCol);
            root.Children.Add(topGrid);

            _numberHint = new TextBlock
            {
                Foreground = UiHelpers.Brush("#FBBF24"),
                FontSize = 11,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = Visibility.Collapsed,
                TextWrapping = TextWrapping.Wrap
            };
            root.Children.Add(_numberHint);

            // LINK SECTION
            _linkSection = new StackPanel();
            _linkSection.Children.Add(UiHelpers.CreateFieldLabel("Website URL"));
            _urlBox = UiHelpers.CreateDarkTextBox(cardToEdit != null && !string.IsNullOrEmpty(cardToEdit.Url) ? cardToEdit.Url : "https://", 13);
            _urlBox.TextChanged += delegate { UpdateLivePreview(); };
            _linkSection.Children.Add(_urlBox);

            _linkSection.Children.Add(UiHelpers.CreateFieldLabel("Browser Profile Link / Path / Name"));
            _profileBox = UiHelpers.CreateDarkTextBox(cardToEdit != null ? cardToEdit.ProfileInput : "", 13);
            _profileBox.TextChanged += delegate { UpdateLivePreview(); };
            _linkSection.Children.Add(_profileBox);

            TextBlock profileHelp = new TextBlock
            {
                Text = "Detect any Chromium browser profile (Chrome, ungoogled-chromium, Edge, Brave, Vivaldi...) or paste a folder path, .lnk shortcut, or --profile-directory.",
                Foreground = UiHelpers.Brush("#94A3B8"),
                FontSize = 11,
                Margin = new Thickness(0, 4, 0, 6),
                TextWrapping = TextWrapping.Wrap
            };
            _linkSection.Children.Add(profileHelp);

            StackPanel profileBtnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            Button detectBtn = UiHelpers.CreateStyledButton("Detect Browser & Profile...", "#0F766E", "#0D9488", "#FFFFFF", 10, 5);
            detectBtn.Margin = new Thickness(0, 0, 8, 0);
            detectBtn.Click += OnPickBrowserProfileClicked;
            profileBtnRow.Children.Add(detectBtn);

            Button browseFolderBtn = UiHelpers.CreateStyledButton("Browse Profile Folder...", "#334155", "#475569", "#F8FAFC", 10, 5);
            browseFolderBtn.Click += OnBrowseFolderClicked;
            profileBtnRow.Children.Add(browseFolderBtn);
            _linkSection.Children.Add(profileBtnRow);

            _linkSection.Children.Add(UiHelpers.CreateFieldLabel("Browser Executable (auto-detected from profile if blank)"));
            Grid browserRow = new Grid();
            browserRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            browserRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            browserRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            browserRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            browserRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _browserExeBox = UiHelpers.CreateDarkTextBox(cardToEdit != null ? cardToEdit.BrowserExePath : "", 12);
            _browserExeBox.TextChanged += delegate { UpdateLivePreview(); };
            Grid.SetColumn(_browserExeBox, 0);
            browserRow.Children.Add(_browserExeBox);

            Button browseExeBtn = UiHelpers.CreateStyledButton("Browse...", "#334155", "#475569", "#F8FAFC", 10, 6);
            browseExeBtn.Click += OnBrowseBrowserExeClicked;
            Grid.SetColumn(browseExeBtn, 2);
            browserRow.Children.Add(browseExeBtn);

            Button clearExeBtn = UiHelpers.CreateStyledButton("Auto", "#334155", "#475569", "#CBD5E1", 9, 6);
            clearExeBtn.ToolTip = "Clear override to auto-detect browser from profile";
            clearExeBtn.Click += delegate { _browserExeBox.Text = string.Empty; };
            Grid.SetColumn(clearExeBtn, 4);
            browserRow.Children.Add(clearExeBtn);

            _linkSection.Children.Add(browserRow);
            root.Children.Add(_linkSection);

            // APP SECTION
            _appSection = new StackPanel();
            _appSection.Children.Add(UiHelpers.CreateFieldLabel("Application / Shortcut / File Path"));
            Grid appRow = new Grid();
            appRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            appRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            appRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _appPathBox = UiHelpers.CreateDarkTextBox(cardToEdit != null ? cardToEdit.AppPath : "", 12.5);
            _appPathBox.TextChanged += delegate { UpdateLivePreview(); RefreshVisualPreviews(); };
            Grid.SetColumn(_appPathBox, 0);
            appRow.Children.Add(_appPathBox);

            Button browseAppBtn = UiHelpers.CreateStyledButton("Browse App...", "#334155", "#475569", "#F8FAFC", 10, 6);
            browseAppBtn.Click += OnBrowseAppClicked;
            Grid.SetColumn(browseAppBtn, 2);
            appRow.Children.Add(browseAppBtn);
            _appSection.Children.Add(appRow);

            StackPanel appPickRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 2) };
            Button pickInstalledBtn = UiHelpers.CreateStyledButton("Pick Installed / Portable App...", "#0F766E", "#0D9488", "#FFFFFF", 10, 5);
            pickInstalledBtn.Margin = new Thickness(0, 0, 8, 0);
            pickInstalledBtn.Click += OnPickInstalledAppClicked;
            appPickRow.Children.Add(pickInstalledBtn);

            Button browseFolderAppBtn = UiHelpers.CreateStyledButton("Pick Folder...", "#334155", "#475569", "#F8FAFC", 10, 5);
            browseFolderAppBtn.Click += OnPickFolderAsAppClicked;
            appPickRow.Children.Add(browseFolderAppBtn);
            _appSection.Children.Add(appPickRow);

            _appSection.Children.Add(UiHelpers.CreateFieldLabel("Launch Arguments (optional)"));
            _appArgsBox = UiHelpers.CreateDarkTextBox(cardToEdit != null ? cardToEdit.AppArguments : "", 12);
            _appArgsBox.TextChanged += delegate { UpdateLivePreview(); };
            _appSection.Children.Add(_appArgsBox);
            root.Children.Add(_appSection);

            // ICON & THUMBNAIL SECTION
            root.Children.Add(UiHelpers.CreateFieldLabel("Icon (optional — auto-detected from app or website if blank)"));
            Grid iconRow = new Grid();
            iconRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            iconRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            iconRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            iconRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            iconRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            iconRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            iconRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconPrevBox = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(6),
                Background = UiHelpers.Brush("#0F172A"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1)
            };
            _iconPreviewImg = new Image { Width = 22, Height = 22, Stretch = Stretch.Uniform };
            iconPrevBox.Child = _iconPreviewImg;
            Grid.SetColumn(iconPrevBox, 0);
            iconRow.Children.Add(iconPrevBox);

            _iconPathBox = UiHelpers.CreateDarkTextBox(cardToEdit != null ? cardToEdit.IconPath : "", 12);
            _iconPathBox.TextChanged += delegate { RefreshVisualPreviews(); };
            Grid.SetColumn(_iconPathBox, 2);
            iconRow.Children.Add(_iconPathBox);

            Button browseIconBtn = UiHelpers.CreateStyledButton("Browse...", "#334155", "#475569", "#F8FAFC", 10, 6);
            browseIconBtn.Click += OnBrowseIconClicked;
            Grid.SetColumn(browseIconBtn, 4);
            iconRow.Children.Add(browseIconBtn);

            Button clearIconBtn = UiHelpers.CreateStyledButton("Clear", "#334155", "#475569", "#CBD5E1", 9, 6);
            clearIconBtn.Click += delegate { _iconPathBox.Text = string.Empty; };
            Grid.SetColumn(clearIconBtn, 6);
            iconRow.Children.Add(clearIconBtn);
            root.Children.Add(iconRow);

            root.Children.Add(UiHelpers.CreateFieldLabel("Thumbnail Image (optional — banner image for Thumbnail view)"));
            Grid thumbRow = new Grid();
            thumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            thumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            thumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            thumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            thumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            thumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            thumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border thumbPrevBox = new Border
            {
                Width = 46,
                Height = 32,
                CornerRadius = new CornerRadius(6),
                Background = UiHelpers.Brush("#0F172A"),
                BorderBrush = UiHelpers.Brush("#334155"),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };
            _thumbPreviewImg = new Image { Stretch = Stretch.UniformToFill };
            thumbPrevBox.Child = _thumbPreviewImg;
            Grid.SetColumn(thumbPrevBox, 0);
            thumbRow.Children.Add(thumbPrevBox);

            _thumbPathBox = UiHelpers.CreateDarkTextBox(cardToEdit != null ? cardToEdit.ThumbnailPath : "", 12);
            _thumbPathBox.TextChanged += delegate { RefreshVisualPreviews(); };
            Grid.SetColumn(_thumbPathBox, 2);
            thumbRow.Children.Add(_thumbPathBox);

            Button browseThumbBtn = UiHelpers.CreateStyledButton("Browse...", "#334155", "#475569", "#F8FAFC", 10, 6);
            browseThumbBtn.Click += OnBrowseThumbClicked;
            Grid.SetColumn(browseThumbBtn, 4);
            thumbRow.Children.Add(browseThumbBtn);

            Button clearThumbBtn = UiHelpers.CreateStyledButton("Clear", "#334155", "#475569", "#CBD5E1", 9, 6);
            clearThumbBtn.Click += delegate { _thumbPathBox.Text = string.Empty; };
            Grid.SetColumn(clearThumbBtn, 6);
            thumbRow.Children.Add(clearThumbBtn);
            root.Children.Add(thumbRow);

            // Live Command Preview
            Border previewBox = new Border
            {
                Background = UiHelpers.Brush("#0F172A"),
                BorderBrush = UiHelpers.Brush("#1E293B"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 10, 0, 2)
            };
            _previewHint = new TextBlock
            {
                Foreground = UiHelpers.Brush("#38BDF8"),
                FontSize = 11,
                FontFamily = new FontFamily("Consolas"),
                TextWrapping = TextWrapping.Wrap
            };
            previewBox.Child = _previewHint;
            root.Children.Add(previewBox);

            // Color Swatches
            root.Children.Add(UiHelpers.CreateFieldLabel("Accent Color"));
            StackPanel swatchRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
            foreach (string hex in SwatchColors)
            {
                string colorHex = hex;
                Border swatch = new Border
                {
                    Width = 24,
                    Height = 24,
                    CornerRadius = new CornerRadius(12),
                    Background = UiHelpers.Brush(colorHex),
                    BorderThickness = new Thickness(2.5),
                    BorderBrush = string.Equals(_selectedColor, colorHex, StringComparison.OrdinalIgnoreCase)
                        ? UiHelpers.Brush("#F8FAFC")
                        : Brushes.Transparent,
                    Margin = new Thickness(0, 0, 8, 0),
                    Cursor = Cursors.Hand,
                    Tag = colorHex
                };
                swatch.MouseLeftButtonUp += delegate
                {
                    _selectedColor = colorHex;
                    RefreshSwatches();
                };
                _swatchBorders.Add(swatch);
                swatchRow.Children.Add(swatch);
            }
            root.Children.Add(swatchRow);

            _errorText = new TextBlock
            {
                Foreground = UiHelpers.Brush("#F87171"),
                FontSize = 12,
                Margin = new Thickness(0, 4, 0, 4),
                Visibility = Visibility.Collapsed,
                TextWrapping = TextWrapping.Wrap
            };
            root.Children.Add(_errorText);

            scroller.Content = root;
            Grid.SetRow(scroller, 1);
            container.Children.Add(scroller);

            // Action Buttons
            DockPanel actions = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            Button testBtn = UiHelpers.CreateStyledButton("Test Launch", "#0F766E", "#0D9488", "#FFFFFF", 12, 7);
            testBtn.Click += OnTestLaunch;
            DockPanel.SetDock(testBtn, Dock.Left);
            actions.Children.Add(testBtn);

            StackPanel rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancelBtn = UiHelpers.CreateStyledButton("Cancel", "#334155", "#475569", "#E2E8F0", 14, 7);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += delegate { DialogResult = false; Close(); };
            rightBtns.Children.Add(cancelBtn);

            Button saveBtn = UiHelpers.CreateStyledButton("Save Shortcut", "#2563EB", "#3B82F6", "#FFFFFF", 16, 7);
            saveBtn.Click += OnSaveClicked;
            rightBtns.Children.Add(saveBtn);

            actions.Children.Add(rightBtns);
            Grid.SetRow(actions, 2);
            container.Children.Add(actions);

            outer.Child = container;
            Content = outer;

            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    DialogResult = false;
                    Close();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && !(Keyboard.FocusedElement is Button))
                {
                    OnSaveClicked(this, new RoutedEventArgs());
                    e.Handled = true;
                }
            };

            Loaded += delegate
            {
                UpdateNumberHint();
                if (_cardType == LauncherCardTypes.App)
                {
                    _appPathBox.Focus();
                    _appPathBox.CaretIndex = _appPathBox.Text.Length;
                }
                else
                {
                    _urlBox.Focus();
                    _urlBox.CaretIndex = _urlBox.Text.Length;
                }
            };
        }

        private void ApplyCardTypeVisibility()
        {
            bool isApp = (_cardType == LauncherCardTypes.App);
            _linkSection.Visibility = isApp ? Visibility.Collapsed : Visibility.Visible;
            _appSection.Visibility = isApp ? Visibility.Visible : Visibility.Collapsed;

            if (isApp)
            {
                _appTypeBtn.Background = UiHelpers.Brush("#059669");
                _appTypeBtn.Foreground = UiHelpers.Brush("#FFFFFF");
                _linkTypeBtn.Background = UiHelpers.Brush("#334155");
                _linkTypeBtn.Foreground = UiHelpers.Brush("#CBD5E1");
            }
            else
            {
                _linkTypeBtn.Background = UiHelpers.Brush("#2563EB");
                _linkTypeBtn.Foreground = UiHelpers.Brush("#FFFFFF");
                _appTypeBtn.Background = UiHelpers.Brush("#334155");
                _appTypeBtn.Foreground = UiHelpers.Brush("#CBD5E1");
            }
        }

        private void RefreshSwatches()
        {
            foreach (Border b in _swatchBorders)
            {
                string hex = b.Tag as string;
                b.BorderBrush = string.Equals(hex, _selectedColor, StringComparison.OrdinalIgnoreCase)
                    ? UiHelpers.Brush("#F8FAFC")
                    : Brushes.Transparent;
            }
        }

        private void RefreshVisualPreviews()
        {
            LauncherCard temp = new LauncherCard
            {
                CardType = _cardType,
                Url = _urlBox != null ? _urlBox.Text : string.Empty,
                AppPath = _appPathBox != null ? _appPathBox.Text : string.Empty,
                IconPath = _iconPathBox != null ? _iconPathBox.Text : string.Empty,
                ThumbnailPath = _thumbPathBox != null ? _thumbPathBox.Text : string.Empty
            };

            if (_iconPreviewImg != null)
            {
                _iconPreviewImg.Source = IconService.GetCardIcon(temp, delegate
                {
                    Dispatcher.BeginInvoke(new Action(RefreshVisualPreviews));
                });
            }
            if (_thumbPreviewImg != null)
            {
                _thumbPreviewImg.Source = IconService.GetCardThumbnail(temp);
            }
        }

        private void UpdateNumberHint()
        {
            int num;
            if (!int.TryParse(_numberBox.Text.Trim(), out num) || num < 1 || num > 99)
            {
                _numberHint.Text = "Enter a number between 1 and 99 (launches with Ctrl + Number).";
                _numberHint.Visibility = Visibility.Visible;
                return;
            }

            LauncherCard conflict = FindConflictingCard(num);
            if (conflict != null)
            {
                string label = string.IsNullOrEmpty(conflict.Title) ? (conflict.IsApp ? conflict.AppPath : conflict.Url) : conflict.Title;
                _numberHint.Text = string.Format("Note: #{0} is currently used by \"{1}\". Saving will swap/reassign it.", num, label);
                _numberHint.Visibility = Visibility.Visible;
            }
            else
            {
                _numberHint.Visibility = Visibility.Collapsed;
            }
        }

        private LauncherCard FindConflictingCard(int num)
        {
            foreach (LauncherCard c in _existingCards)
            {
                if (c.Number == num && c.Id != _editingId)
                {
                    return c;
                }
            }
            return null;
        }

        private void UpdateLivePreview()
        {
            if (_previewHint == null) return;

            if (_cardType == LauncherCardTypes.App)
            {
                string app = (_appPathBox.Text ?? string.Empty).Trim();
                string args = (_appArgsBox.Text ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(app))
                {
                    _previewHint.Text = "<select an application, shortcut, or file>";
                }
                else
                {
                    _previewHint.Text = string.IsNullOrEmpty(args)
                        ? string.Format("\"{0}\"", app.Trim('"'))
                        : string.Format("\"{0}\" {1}", app.Trim('"'), args);
                }
                return;
            }

            LauncherCard probe = new LauncherCard
            {
                CardType = LauncherCardTypes.Link,
                Url = _urlBox.Text,
                ProfileInput = _profileBox.Text,
                BrowserExePath = _browserExeBox.Text
            };
            string resolvedExe = ChromeLauncher.ResolveBrowserExecutableForCard(probe, _globalBrowserPath);
            string exeLabel = string.IsNullOrEmpty(resolvedExe) ? "browser.exe" : Path.GetFileName(resolvedExe) + " (" + ChromeLauncher.FormatBrowserShortName(probe, _globalBrowserPath) + ")";
            string cliArgs = ChromeLauncher.BuildChromeArguments(_profileBox.Text, _urlBox.Text, resolvedExe);
            _previewHint.Text = exeLabel + " " + (string.IsNullOrEmpty(cliArgs) ? "<enter a website URL>" : cliArgs);
        }

        private void OnPickBrowserProfileClicked(object sender, RoutedEventArgs e)
        {
            List<DetectedBrowser> browsers = ChromeLauncher.DetectBrowsers();
            ContextMenu menu = new ContextMenu();

            if (browsers.Count == 0)
            {
                menu.Items.Add(new MenuItem
                {
                    Header = "No Chromium browsers or profiles detected automatically",
                    IsEnabled = false
                });
            }
            else
            {
                bool addedAny = false;
                foreach (DetectedBrowser b in browsers)
                {
                    DetectedBrowser capturedBrowser = b;
                    if (addedAny) menu.Items.Add(new Separator());
                    addedAny = true;

                    MenuItem headerItem = new MenuItem
                    {
                        Header = string.Format("{0}  —  {1}", capturedBrowser.Name, capturedBrowser.ExePath),
                        FontWeight = FontWeights.Bold
                    };
                    headerItem.Click += delegate
                    {
                        _browserExeBox.Text = capturedBrowser.ExePath;
                    };
                    menu.Items.Add(headerItem);

                    if (capturedBrowser.Profiles != null && capturedBrowser.Profiles.Count > 0)
                    {
                        foreach (DetectedBrowserProfile p in capturedBrowser.Profiles)
                        {
                            DetectedBrowserProfile capturedProfile = p;
                            string label = string.IsNullOrEmpty(capturedProfile.AccountEmail)
                                ? string.Format("   {0} [{1}]", capturedProfile.DisplayName, capturedProfile.DirectoryName)
                                : string.Format("   {0} ({1}) [{2}]", capturedProfile.DisplayName, capturedProfile.AccountEmail, capturedProfile.DirectoryName);

                            MenuItem profItem = new MenuItem { Header = label };
                            profItem.Click += delegate
                            {
                                _profileBox.Text = capturedProfile.FullPath;
                                _browserExeBox.Text = capturedProfile.BrowserExePath;
                                if (string.IsNullOrEmpty(_titleBox.Text.Trim()))
                                {
                                    _titleBox.Text = capturedProfile.DisplayName;
                                }
                            };
                            menu.Items.Add(profItem);
                        }
                    }
                    else
                    {
                        MenuItem noProf = new MenuItem
                        {
                            Header = "   (No profiles found — click browser above to select exe)",
                            IsEnabled = false
                        };
                        menu.Items.Add(noProf);
                    }
                }
            }

            Button btn = sender as Button;
            if (btn != null)
            {
                menu.PlacementTarget = btn;
                menu.IsOpen = true;
            }
        }

        private void OnBrowseFolderClicked(object sender, RoutedEventArgs e)
        {
            using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Select a Chromium browser profile folder (e.g. Default, Profile 1, or User Data folder)";
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (Directory.Exists(localAppData))
                {
                    dlg.SelectedPath = localAppData;
                }

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _profileBox.Text = dlg.SelectedPath;
                }
            }
        }

        private void OnBrowseBrowserExeClicked(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Browser Executable (*.exe)|*.exe|All Files (*.*)|*.*",
                Title = "Select Chromium Browser Executable"
            };
            if (dlg.ShowDialog() == true)
            {
                _browserExeBox.Text = dlg.FileName;
            }
        }

        private void OnBrowseAppClicked(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Apps & Shortcuts (*.exe;*.lnk;*.bat;*.cmd)|*.exe;*.lnk;*.bat;*.cmd|All Files (*.*)|*.*",
                Title = "Select Application, Shortcut, or File"
            };
            if (dlg.ShowDialog() == true)
            {
                _appPathBox.Text = dlg.FileName;
                if (string.IsNullOrEmpty(_titleBox.Text.Trim()))
                {
                    _titleBox.Text = Path.GetFileNameWithoutExtension(dlg.FileName);
                }
            }
        }

        private void OnPickFolderAsAppClicked(object sender, RoutedEventArgs e)
        {
            using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Select a folder to open as a shortcut";
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _appPathBox.Text = dlg.SelectedPath;
                    if (string.IsNullOrEmpty(_titleBox.Text.Trim()))
                    {
                        _titleBox.Text = Path.GetFileName(dlg.SelectedPath.TrimEnd('\\', '/'));
                    }
                }
            }
        }

        private void OnPickInstalledAppClicked(object sender, RoutedEventArgs e)
        {
            List<DetectedAppItem> apps = ChromeLauncher.DetectInstalledApps();
            ContextMenu menu = new ContextMenu { MaxHeight = 420 };

            if (apps.Count == 0)
            {
                menu.Items.Add(new MenuItem { Header = "No Start Menu / Desktop apps found", IsEnabled = false });
            }
            else
            {
                int limit = Math.Min(apps.Count, 80);
                for (int i = 0; i < limit; i++)
                {
                    DetectedAppItem captured = apps[i];
                    MenuItem item = new MenuItem
                    {
                        Header = string.Format("{0}   ({1})", captured.Name, Path.GetFileName(captured.TargetPath))
                    };
                    item.Click += delegate
                    {
                        _appPathBox.Text = captured.TargetPath;
                        _appArgsBox.Text = captured.Arguments ?? string.Empty;
                        if (string.IsNullOrEmpty(_titleBox.Text.Trim()))
                        {
                            _titleBox.Text = captured.Name;
                        }
                    };
                    menu.Items.Add(item);
                }
            }

            Button btn = sender as Button;
            if (btn != null)
            {
                menu.PlacementTarget = btn;
                menu.IsOpen = true;
            }
        }

        private void OnBrowseIconClicked(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Icon & Image Files (*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.exe;*.lnk)|*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.exe;*.lnk|All Files (*.*)|*.*",
                Title = "Select Shortcut Icon"
            };
            if (dlg.ShowDialog() == true)
            {
                _iconPathBox.Text = dlg.FileName;
            }
        }

        private void OnBrowseThumbClicked(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All Files (*.*)|*.*",
                Title = "Select Thumbnail Image"
            };
            if (dlg.ShowDialog() == true)
            {
                _thumbPathBox.Text = dlg.FileName;
            }
        }

        private bool TryBuildCard(out LauncherCard card, out string error)
        {
            card = null;
            error = null;

            int num;
            if (!int.TryParse(_numberBox.Text.Trim(), out num) || num < 1 || num > 99)
            {
                error = "Shortcut number must be between 1 and 99.";
                return false;
            }

            string title = _titleBox.Text.Trim();

            if (_cardType == LauncherCardTypes.App)
            {
                string appPath = _appPathBox.Text.Trim();
                if (string.IsNullOrEmpty(appPath))
                {
                    error = "Please select or enter an Application / File path.";
                    return false;
                }
                if (string.IsNullOrEmpty(title))
                {
                    title = Path.GetFileNameWithoutExtension(appPath.Trim('"'));
                    if (string.IsNullOrEmpty(title)) title = appPath;
                }

                card = new LauncherCard
                {
                    Id = string.IsNullOrEmpty(_editingId) ? Guid.NewGuid().ToString("N") : _editingId,
                    Number = num,
                    CardType = LauncherCardTypes.App,
                    Title = title,
                    AppPath = appPath,
                    AppArguments = _appArgsBox.Text.Trim(),
                    IconPath = _iconPathBox.Text.Trim(),
                    ThumbnailPath = _thumbPathBox.Text.Trim(),
                    AccentColor = _selectedColor
                };
                return true;
            }

            string url = ChromeLauncher.NormalizeUrl(_urlBox.Text);
            if (string.IsNullOrEmpty(url) || url == "https://")
            {
                error = "Please enter a valid website URL.";
                return false;
            }

            if (string.IsNullOrEmpty(title))
            {
                try
                {
                    Uri uri = new Uri(url);
                    title = uri.Host.Replace("www.", "");
                }
                catch
                {
                    title = url;
                }
            }

            card = new LauncherCard
            {
                Id = string.IsNullOrEmpty(_editingId) ? Guid.NewGuid().ToString("N") : _editingId,
                Number = num,
                CardType = LauncherCardTypes.Link,
                Title = title,
                Url = url,
                ProfileInput = _profileBox.Text.Trim(),
                BrowserExePath = _browserExeBox.Text.Trim(),
                IconPath = _iconPathBox.Text.Trim(),
                ThumbnailPath = _thumbPathBox.Text.Trim(),
                AccentColor = _selectedColor
            };
            return true;
        }

        private void OnTestLaunch(object sender, RoutedEventArgs e)
        {
            LauncherCard candidate;
            string err;
            if (!TryBuildCard(out candidate, out err))
            {
                ShowError(err);
                return;
            }

            string launchErr;
            ChromeLauncher.Launch(candidate, _globalBrowserPath, out launchErr);
            if (!string.IsNullOrEmpty(launchErr))
            {
                ShowError(launchErr);
            }
            else
            {
                _errorText.Visibility = Visibility.Collapsed;
            }
        }

        private void OnSaveClicked(object sender, RoutedEventArgs e)
        {
            LauncherCard candidate;
            string err;
            if (!TryBuildCard(out candidate, out err))
            {
                ShowError(err);
                return;
            }

            ResultCard = candidate;
            DialogResult = true;
            Close();
        }

        private void ShowError(string message)
        {
            _errorText.Text = message;
            _errorText.Visibility = Visibility.Visible;
        }
    }
}
