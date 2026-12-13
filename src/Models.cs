using System;
using System.Collections.Generic;

namespace ShortcutLauncher
{
    public static class LauncherViewModes
    {
        public const string Icon = "Icon";
        public const string Thumbnail = "Thumbnail";
        public const string Simple = "Simple";

        public static string Normalize(string value)
        {
            if (string.Equals(value, Thumbnail, StringComparison.OrdinalIgnoreCase)) return Thumbnail;
            if (string.Equals(value, Simple, StringComparison.OrdinalIgnoreCase)) return Simple;
            return Icon;
        }
    }

    public static class LauncherCardTypes
    {
        public const string Link = "Link";
        public const string App = "App";

        public static string Normalize(string value)
        {
            if (string.Equals(value, App, StringComparison.OrdinalIgnoreCase)) return App;
            return Link;
        }
    }

    /// <summary>
    /// Represents a single shortcut card (Website Link or Local App) bound to a 1-99 shortcut number.
    /// </summary>
    public class LauncherCard
    {
        public string Id { get; set; }
        public int Number { get; set; }
        public string CardType { get; set; }
        public string Title { get; set; }

        // Website Link fields
        public string Url { get; set; }
        public string BrowserExePath { get; set; }
        public string ProfileInput { get; set; }

        // Local App fields
        public string AppPath { get; set; }
        public string AppArguments { get; set; }

        // Visual customization
        public string IconPath { get; set; }
        public string ThumbnailPath { get; set; }
        public string AccentColor { get; set; }

        public LauncherCard()
        {
            Id = Guid.NewGuid().ToString("N");
            CardType = LauncherCardTypes.Link;
            AccentColor = "#3B82F6";
        }

        public bool IsApp
        {
            get { return string.Equals(CardType, LauncherCardTypes.App, StringComparison.OrdinalIgnoreCase); }
        }
    }

    /// <summary>
    /// Persisted application configuration and shortcut card collection.
    /// </summary>
    public class AppConfig
    {
        public bool KeepOpenAfterLaunch { get; set; }
        public string ChromeExePath { get; set; }
        public string ViewMode { get; set; }
        public bool DisableVisualsInList { get; set; }
        public bool IsFullScreen { get; set; }
        public List<LauncherCard> Cards { get; set; }

        public AppConfig()
        {
            KeepOpenAfterLaunch = false;
            ChromeExePath = string.Empty;
            ViewMode = LauncherViewModes.Icon;
            DisableVisualsInList = false;
            IsFullScreen = false;
            Cards = new List<LauncherCard>();
        }
    }

    /// <summary>
    /// Represents a locally discovered Chromium browser installation.
    /// </summary>
    public class DetectedBrowser
    {
        public string Name { get; set; }
        public string ExePath { get; set; }
        public string DefaultUserDataDir { get; set; }
        public List<DetectedBrowserProfile> Profiles { get; set; }

        public DetectedBrowser()
        {
            Profiles = new List<DetectedBrowserProfile>();
        }
    }

    /// <summary>
    /// Represents a locally discovered Chromium-based browser profile.
    /// </summary>
    public class DetectedBrowserProfile
    {
        public string BrowserName { get; set; }
        public string BrowserExePath { get; set; }
        public string UserDataDir { get; set; }
        public string DirectoryName { get; set; }
        public string DisplayName { get; set; }
        public string AccountEmail { get; set; }
        public string FullPath { get; set; }

        public string SummaryLabel
        {
            get
            {
                string prefix = string.IsNullOrEmpty(BrowserName) ? "Browser" : BrowserName;
                if (!string.IsNullOrEmpty(AccountEmail))
                {
                    return string.Format("[{0}] {1} ({2}) [{3}]", prefix, DisplayName, AccountEmail, DirectoryName);
                }
                return string.Format("[{0}] {1} [{2}]", prefix, DisplayName, DirectoryName);
            }
        }
    }

    /// <summary>
    /// Represents a discovered local application shortcut or executable.
    /// </summary>
    public class DetectedAppItem
    {
        public string Name { get; set; }
        public string TargetPath { get; set; }
        public string Arguments { get; set; }
        public string SourceLabel { get; set; }
    }
}
