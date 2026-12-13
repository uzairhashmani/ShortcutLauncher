using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace ShortcutLauncher
{
    /// <summary>
    /// Registers the system-wide Ctrl+E global hotkey and manages Windows Startup integration.
    /// </summary>
    public sealed class HotkeyManager : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID_CTRL_E = 0x4345; // 'CE'
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_E = 0x45;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        private HwndSource _hwndSource;
        private bool _registered;
        private Action _onCtrlE;

        public bool IsRegistered { get { return _registered; } }

        public bool RegisterCtrlE(Window window, Action onPressed)
        {
            _onCtrlE = onPressed;
            WindowInteropHelper helper = new WindowInteropHelper(window);
            IntPtr hwnd = helper.EnsureHandle();

            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null)
            {
                _hwndSource.AddHook(WndProc);
            }

            _registered = RegisterHotKey(hwnd, HOTKEY_ID_CTRL_E, MOD_CONTROL | MOD_NOREPEAT, VK_E);
            if (!_registered)
            {
                _registered = RegisterHotKey(hwnd, HOTKEY_ID_CTRL_E, MOD_CONTROL, VK_E);
            }
            return _registered;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID_CTRL_E)
            {
                if (_onCtrlE != null)
                {
                    _onCtrlE();
                }
                handled = true;
            }
            return IntPtr.Zero;
        }

        public static void ForceForeground(Window window)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            IntPtr fg = GetForegroundWindow();
            uint unused;
            uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out unused) : 0;
            uint curThread = GetCurrentThreadId();

            if (fgThread != 0 && fgThread != curThread)
            {
                AttachThreadInput(curThread, fgThread, true);
                SetForegroundWindow(hwnd);
                AttachThreadInput(curThread, fgThread, false);
            }
            else
            {
                SetForegroundWindow(hwnd);
            }
        }

        public void Dispose()
        {
            if (_hwndSource != null)
            {
                if (_registered)
                {
                    UnregisterHotKey(_hwndSource.Handle, HOTKEY_ID_CTRL_E);
                    _registered = false;
                }
                _hwndSource.RemoveHook(WndProc);
                _hwndSource = null;
            }
        }
    }

    /// <summary>
    /// Manages the Windows Run registry entry so Ctrl+E is ready after sign-in.
    /// </summary>
    public static class StartupManager
    {
        private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "ShortcutLauncher";
        private const string LegacyAppName = "ChromeCardLauncher";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppName);
                    if (val != null && !string.IsNullOrEmpty(val.ToString())) return true;
                    object legacy = key.GetValue(LegacyAppName);
                    return legacy != null && !string.IsNullOrEmpty(legacy.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetEnabled(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (key.GetValue(LegacyAppName) != null)
                    {
                        key.DeleteValue(LegacyAppName, false);
                    }
                    if (enabled)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(AppName, string.Format("\"{0}\" --minimized", exePath));
                    }
                    else
                    {
                        if (key.GetValue(AppName) != null)
                        {
                            key.DeleteValue(AppName, false);
                        }
                    }
                }
            }
            catch
            {
                // Registry write may be blocked by policy; ignore gracefully.
            }
        }
    }
}
