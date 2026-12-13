using System;
using System.Threading;
using System.Windows;

namespace ShortcutLauncher
{
    public static class Program
    {
        private const string MutexName = @"Local\ShortcutLauncher_SingleInstance_Mutex";
        private const string ShowEventName = @"Local\ShortcutLauncher_ShowWindow_Event";

        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (EventWaitHandle showEvt = EventWaitHandle.OpenExisting(ShowEventName))
                        {
                            showEvt.Set();
                        }
                    }
                    catch { }
                    return;
                }

                bool startMinimized = false;
                if (args != null)
                {
                    foreach (string a in args)
                    {
                        if (string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase))
                        {
                            startMinimized = true;
                        }
                    }
                }

                Application app = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };

                MainWindow window = new MainWindow(startMinimized);

                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    ThreadPool.RegisterWaitForSingleObject(
                        showEvent,
                        delegate
                        {
                            window.Dispatcher.BeginInvoke(new Action(window.ShowFromTray));
                        },
                        null,
                        -1,
                        false);

                    app.MainWindow = window;
                    if (!startMinimized)
                    {
                        window.Show();
                    }
                    app.Run();
                }
            }
        }
    }
}
