using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace ShortcutLauncherInstaller
{
    public static class InstallerApp
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool uninstall = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/uninstall", StringComparison.OrdinalIgnoreCase))
                    {
                        uninstall = true;
                    }
                }
            }

            Application app = new Application();
            Window w = uninstall ? (Window)new UninstallWindow() : new InstallWindow();
            app.Run(w);
        }

        public static ImageSource LoadEmbeddedIcon()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("ShortcutLauncher.app_icon.png"))
                {
                    if (s == null) return null;
                    BitmapImage img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = s;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch
            {
                return null;
            }
        }

        public static void ExtractResourceToFile(string resourceName, string destinationPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(resourceName))
            {
                if (s == null) throw new InvalidOperationException("Missing embedded resource: " + resourceName);
                using (FileStream fs = new FileStream(destinationPath, FileMode.Create, FileAccess.Write))
                {
                    s.CopyTo(fs);
                }
            }
        }

        public static void StopRunningLauncher()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("ShortcutLauncher");
                foreach (Process p in procs)
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.CloseMainWindow();
                            if (!p.WaitForExit(1200))
                            {
                                p.Kill();
                                p.WaitForExit(1500);
                            }
                        }
                    }
                    catch { }
                    finally { try { p.Dispose(); } catch { } }
                }
            }
            catch { }
        }

        public static void CreateShortcut(string lnkPath, string targetPath, string arguments, string description, string iconLocation)
        {
            string dir = Path.GetDirectoryName(lnkPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            Type scType = sc.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetPath });
            if (!string.IsNullOrEmpty(arguments))
            {
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { arguments });
            }
            string workDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(workDir))
            {
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
            }
            if (!string.IsNullOrEmpty(description))
            {
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { description });
            }
            if (!string.IsNullOrEmpty(iconLocation))
            {
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { iconLocation });
            }
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        public static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static Button StyledButton(string text, string bgHex, string hoverHex, string fgHex, int px, int py)
        {
            SolidColorBrush norm = Brush(bgHex);
            SolidColorBrush hov = Brush(hoverHex);
            Button btn = new Button
            {
                Content = text,
                Background = norm,
                Foreground = Brush(fgHex),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(px, py, px, py),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
            btn.MouseEnter += delegate { btn.Background = hov; };
            btn.MouseLeave += delegate { btn.Background = norm; };
            return btn;
        }
    }

    public class InstallWindow : Window
    {
        private TextBox _pathBox;
        private CheckBox _desktopCheck;
        private CheckBox _startMenuCheck;
        private CheckBox _startupCheck;
        private CheckBox _launchNowCheck;
        private TextBlock _statusText;
        private Button _installBtn;

        public InstallWindow()
        {
            Title = "Shortcut Launcher Setup";
            Width = 520;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Icon = InstallerApp.LoadEmbeddedIcon();

            BuildUi();
        }

        private void BuildUi()
        {
            Border outer = new Border
            {
                Background = InstallerApp.Brush("#0F172A"),
                BorderBrush = InstallerApp.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(22),
                Margin = new Thickness(10)
            };

            StackPanel root = new StackPanel();

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            };

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            ImageSource iconSrc = InstallerApp.LoadEmbeddedIcon();
            if (iconSrc != null)
            {
                left.Children.Add(new Image { Source = iconSrc, Width = 34, Height = 34, Margin = new Thickness(0, 0, 12, 0) });
            }
            StackPanel titles = new StackPanel();
            titles.Children.Add(new TextBlock
            {
                Text = "Shortcut Launcher Setup",
                Foreground = InstallerApp.Brush("#F8FAFC"),
                FontSize = 17,
                FontWeight = FontWeights.Bold
            });
            titles.Children.Add(new TextBlock
            {
                Text = "v1.0.0  •  Fast Ctrl+E Windows Link & App Launcher",
                Foreground = InstallerApp.Brush("#94A3B8"),
                FontSize = 11.5
            });
            left.Children.Add(titles);
            DockPanel.SetDock(left, Dock.Left);
            header.Children.Add(left);

            Button closeBtn = InstallerApp.StyledButton("✕", "#334155", "#475569", "#E2E8F0", 9, 4);
            closeBtn.Click += delegate { Close(); };
            DockPanel.SetDock(closeBtn, Dock.Right);
            header.Children.Add(closeBtn);
            root.Children.Add(header);

            root.Children.Add(new TextBlock
            {
                Text = "Install Location",
                Foreground = InstallerApp.Brush("#CBD5E1"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 5)
            });

            Grid pathGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string defaultDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Programs\ShortcutLauncher");

            _pathBox = new TextBox
            {
                Text = defaultDir,
                Foreground = InstallerApp.Brush("#F8FAFC"),
                Background = InstallerApp.Brush("#1E293B"),
                BorderBrush = InstallerApp.Brush("#334155"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 7, 9, 7),
                FontSize = 12.5
            };
            Grid.SetColumn(_pathBox, 0);
            pathGrid.Children.Add(_pathBox);

            Button browseBtn = InstallerApp.StyledButton("Browse...", "#334155", "#475569", "#F8FAFC", 12, 7);
            browseBtn.Click += delegate
            {
                using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dlg.SelectedPath = _pathBox.Text;
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        _pathBox.Text = Path.Combine(dlg.SelectedPath, "ShortcutLauncher");
                    }
                }
            };
            Grid.SetColumn(browseBtn, 2);
            pathGrid.Children.Add(browseBtn);
            root.Children.Add(pathGrid);

            _desktopCheck = new CheckBox
            {
                Content = "Create Desktop shortcut",
                IsChecked = true,
                Foreground = InstallerApp.Brush("#E2E8F0"),
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 7)
            };
            root.Children.Add(_desktopCheck);

            _startMenuCheck = new CheckBox
            {
                Content = "Create Start Menu shortcut",
                IsChecked = true,
                Foreground = InstallerApp.Brush("#E2E8F0"),
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 7)
            };
            root.Children.Add(_startMenuCheck);

            _startupCheck = new CheckBox
            {
                Content = "Start Shortcut Launcher with Windows (minimized to tray)",
                IsChecked = true,
                Foreground = InstallerApp.Brush("#E2E8F0"),
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 7)
            };
            root.Children.Add(_startupCheck);

            _launchNowCheck = new CheckBox
            {
                Content = "Launch Shortcut Launcher after installation",
                IsChecked = true,
                Foreground = InstallerApp.Brush("#E2E8F0"),
                FontSize = 12.5,
                Margin = new Thickness(0, 2, 0, 12)
            };
            root.Children.Add(_launchNowCheck);

            _statusText = new TextBlock
            {
                Foreground = InstallerApp.Brush("#94A3B8"),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 10),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            root.Children.Add(_statusText);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancelBtn = InstallerApp.StyledButton("Cancel", "#334155", "#475569", "#E2E8F0", 14, 8);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += delegate { Close(); };
            actions.Children.Add(cancelBtn);

            _installBtn = InstallerApp.StyledButton("Install Shortcut Launcher", "#2563EB", "#3B82F6", "#FFFFFF", 18, 8);
            _installBtn.Click += OnInstallClicked;
            actions.Children.Add(_installBtn);

            root.Children.Add(actions);
            outer.Child = root;
            Content = outer;
        }

        private void OnInstallClicked(object sender, RoutedEventArgs e)
        {
            string installDir = (_pathBox.Text ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrEmpty(installDir))
            {
                ShowStatus("Please enter a valid installation folder.", true);
                return;
            }

            try
            {
                _installBtn.IsEnabled = false;
                ShowStatus("Installing Shortcut Launcher...", false);

                InstallerApp.StopRunningLauncher();
                if (!Directory.Exists(installDir))
                {
                    Directory.CreateDirectory(installDir);
                }

                string exePath = Path.Combine(installDir, "ShortcutLauncher.exe");
                string readmePath = Path.Combine(installDir, "README.md");
                string uninstallPath = Path.Combine(installDir, "Uninstall.exe");

                InstallerApp.ExtractResourceToFile("ShortcutLauncher.payload_exe", exePath);
                InstallerApp.ExtractResourceToFile("ShortcutLauncher.payload_readme", readmePath);

                string selfPath = Assembly.GetExecutingAssembly().Location;
                if (!string.Equals(selfPath, uninstallPath, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(selfPath, uninstallPath, true);
                }

                if (_desktopCheck.IsChecked == true)
                {
                    string desktopLnk = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                        "Shortcut Launcher.lnk");
                    InstallerApp.CreateShortcut(desktopLnk, exePath, null, "Shortcut Launcher (Ctrl+E)", exePath + ",0");
                }

                if (_startMenuCheck.IsChecked == true)
                {
                    string smDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                        "Shortcut Launcher");
                    InstallerApp.CreateShortcut(
                        Path.Combine(smDir, "Shortcut Launcher.lnk"),
                        exePath,
                        null,
                        "Shortcut Launcher (Ctrl+E)",
                        exePath + ",0");
                    InstallerApp.CreateShortcut(
                        Path.Combine(smDir, "Uninstall Shortcut Launcher.lnk"),
                        uninstallPath,
                        "--uninstall",
                        "Uninstall Shortcut Launcher",
                        exePath + ",0");
                }

                // Windows Startup
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (runKey != null)
                    {
                        if (runKey.GetValue("ChromeCardLauncher") != null) runKey.DeleteValue("ChromeCardLauncher", false);
                        if (_startupCheck.IsChecked == true)
                        {
                            runKey.SetValue("ShortcutLauncher", string.Format("\"{0}\" --minimized", exePath));
                        }
                    }
                }

                // Register in Windows Apps & Features (HKCU)
                using (RegistryKey uninstKey = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ShortcutLauncher"))
                {
                    if (uninstKey != null)
                    {
                        uninstKey.SetValue("DisplayName", "Shortcut Launcher");
                        uninstKey.SetValue("DisplayVersion", "1.0.0");
                        uninstKey.SetValue("Publisher", "Shortcut Launcher");
                        uninstKey.SetValue("InstallLocation", installDir);
                        uninstKey.SetValue("DisplayIcon", exePath + ",0");
                        uninstKey.SetValue("UninstallString", string.Format("\"{0}\" --uninstall", uninstallPath));
                        uninstKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        uninstKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    }
                }

                if (_launchNowCheck.IsChecked == true)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = exePath,
                        WorkingDirectory = installDir,
                        UseShellExecute = true
                    });
                }

                MessageBox.Show(
                    this,
                    "Shortcut Launcher has been installed to:\n" + installDir + "\n\nPress Ctrl+E anytime to summon it.",
                    "Installation Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Close();
            }
            catch (Exception ex)
            {
                _installBtn.IsEnabled = true;
                ShowStatus("Installation failed: " + ex.Message, true);
            }
        }

        private void ShowStatus(string msg, bool isError)
        {
            _statusText.Text = msg;
            _statusText.Foreground = InstallerApp.Brush(isError ? "#F87171" : "#38BDF8");
            _statusText.Visibility = Visibility.Visible;
        }
    }

    public class UninstallWindow : Window
    {
        private CheckBox _removeDataCheck;

        public UninstallWindow()
        {
            Title = "Uninstall Shortcut Launcher";
            Width = 450;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Icon = InstallerApp.LoadEmbeddedIcon();

            BuildUi();
        }

        private void BuildUi()
        {
            Border outer = new Border
            {
                Background = InstallerApp.Brush("#0F172A"),
                BorderBrush = InstallerApp.Brush("#334155"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20),
                Margin = new Thickness(10)
            };

            StackPanel root = new StackPanel();
            root.Children.Add(new TextBlock
            {
                Text = "Uninstall Shortcut Launcher",
                Foreground = InstallerApp.Brush("#F8FAFC"),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 8)
            });
            root.Children.Add(new TextBlock
            {
                Text = "This will remove Shortcut Launcher, its shortcuts, and its Windows startup entry.",
                Foreground = InstallerApp.Brush("#CBD5E1"),
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            _removeDataCheck = new CheckBox
            {
                Content = "Also delete saved shortcuts (cards.json)",
                IsChecked = false,
                Foreground = InstallerApp.Brush("#FCA5A5"),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 14)
            };
            root.Children.Add(_removeDataCheck);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancelBtn = InstallerApp.StyledButton("Cancel", "#334155", "#475569", "#E2E8F0", 14, 7);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += delegate { Close(); };
            actions.Children.Add(cancelBtn);

            Button uninstBtn = InstallerApp.StyledButton("Uninstall", "#991B1B", "#B91C1C", "#FFFFFF", 16, 7);
            uninstBtn.Click += OnUninstallClicked;
            actions.Children.Add(uninstBtn);
            root.Children.Add(actions);

            outer.Child = root;
            Content = outer;
        }

        private void OnUninstallClicked(object sender, RoutedEventArgs e)
        {
            try
            {
                InstallerApp.StopRunningLauncher();
                string installDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');

                try
                {
                    using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ShortcutLauncher", false))
                    {
                        if (rk != null)
                        {
                            string loc = rk.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(loc)) installDir = loc;
                        }
                    }
                }
                catch { }

                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "Shortcut Launcher.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

                string smDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "Shortcut Launcher");
                if (Directory.Exists(smDir)) Directory.Delete(smDir, true);

                try
                {
                    using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                    {
                        if (runKey != null)
                        {
                            runKey.DeleteValue("ShortcutLauncher", false);
                            runKey.DeleteValue("ChromeCardLauncher", false);
                        }
                    }
                }
                catch { }

                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ShortcutLauncher", false);
                }
                catch { }

                string exePath = Path.Combine(installDir, "ShortcutLauncher.exe");
                string readmePath = Path.Combine(installDir, "README.md");
                if (File.Exists(exePath)) File.Delete(exePath);
                if (File.Exists(readmePath)) File.Delete(readmePath);

                if (_removeDataCheck.IsChecked == true)
                {
                    string cardsLocal = Path.Combine(installDir, "cards.json");
                    if (File.Exists(cardsLocal)) File.Delete(cardsLocal);
                    string appDataDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "ShortcutLauncher");
                    if (Directory.Exists(appDataDir)) Directory.Delete(appDataDir, true);
                }

                // Schedule cleanup of Uninstall.exe itself after process exits
                string uninstExe = Path.Combine(installDir, "Uninstall.exe");
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = string.Format("/c ping 127.0.0.1 -n 2 >nul & del /f /q \"{0}\" & rmdir \"{1}\"", uninstExe, installDir),
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                MessageBox.Show("Shortcut Launcher has been uninstalled.", "Uninstall Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Uninstall error: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
