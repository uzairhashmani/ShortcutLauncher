using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace ShortcutLauncher
{
    /// <summary>
    /// Loads and saves AppConfig (shortcut cards + preferences) to JSON on disk.
    /// </summary>
    public static class ConfigStore
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer
        {
            MaxJsonLength = int.MaxValue
        };

        /// <summary>
        /// Returns the configuration file path, preferring portable storage next to the executable
        /// and falling back to %LocalAppData%\ShortcutLauncher if the app folder is read-only.
        /// </summary>
        public static string GetConfigPath()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string localPath = Path.Combine(exeDir, "cards.json");
            if (IsDirectoryWritable(exeDir))
            {
                return localPath;
            }

            string appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ShortcutLauncher");
            if (!Directory.Exists(appData))
            {
                Directory.CreateDirectory(appData);
            }
            return Path.Combine(appData, "cards.json");
        }

        public static string GetCacheDirectory()
        {
            string cacheDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ShortcutLauncher",
                "cache");
            if (!Directory.Exists(cacheDir))
            {
                Directory.CreateDirectory(cacheDir);
            }
            return cacheDir;
        }

        private static bool IsDirectoryWritable(string dirPath)
        {
            try
            {
                string probe = Path.Combine(dirPath, ".write_test_" + Guid.NewGuid().ToString("N"));
                using (FileStream fs = File.Create(probe, 1, FileOptions.DeleteOnClose))
                {
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static AppConfig Load()
        {
            string path = GetConfigPath();
            if (!File.Exists(path))
            {
                string legacyPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ChromeCardLauncher",
                    "cards.json");
                if (File.Exists(legacyPath))
                {
                    path = legacyPath;
                }
                else
                {
                    return new AppConfig();
                }
            }

            try
            {
                string json = File.ReadAllText(path);
                AppConfig cfg = Serializer.Deserialize<AppConfig>(json);
                if (cfg == null)
                {
                    return new AppConfig();
                }
                if (cfg.Cards == null)
                {
                    cfg.Cards = new List<LauncherCard>();
                }
                cfg.ViewMode = LauncherViewModes.Normalize(cfg.ViewMode);
                NormalizeCards(cfg.Cards);
                return cfg;
            }
            catch
            {
                return new AppConfig();
            }
        }

        public static void Save(AppConfig config)
        {
            if (config == null) return;
            if (config.Cards == null) config.Cards = new List<LauncherCard>();

            config.ViewMode = LauncherViewModes.Normalize(config.ViewMode);
            NormalizeCards(config.Cards);
            string path = GetConfigPath();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string rawJson = Serializer.Serialize(config);
            string formatted = FormatJson(rawJson);
            File.WriteAllText(path, formatted);
        }

        private static void NormalizeCards(List<LauncherCard> cards)
        {
            foreach (LauncherCard card in cards)
            {
                if (string.IsNullOrEmpty(card.Id))
                {
                    card.Id = Guid.NewGuid().ToString("N");
                }
                if (card.Number < 1) card.Number = 1;
                if (card.Number > 99) card.Number = 99;
                card.CardType = LauncherCardTypes.Normalize(card.CardType);
                if (string.IsNullOrEmpty(card.AccentColor))
                {
                    card.AccentColor = "#3B82F6";
                }
            }
            cards.Sort(delegate(LauncherCard a, LauncherCard b)
            {
                return a.Number.CompareTo(b.Number);
            });
        }

        public static int GetNextAvailableNumber(List<LauncherCard> cards)
        {
            HashSet<int> used = new HashSet<int>();
            foreach (LauncherCard c in cards)
            {
                used.Add(c.Number);
            }
            for (int i = 1; i <= 99; i++)
            {
                if (!used.Contains(i)) return i;
            }
            return -1;
        }

        /// <summary>
        /// Lightweight JSON pretty-printer so cards.json is easy for users to read or edit.
        /// </summary>
        private static string FormatJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            bool escaped = false;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (escaped)
                {
                    sb.Append(ch);
                    escaped = false;
                    continue;
                }
                if (ch == '\\' && inQuotes)
                {
                    sb.Append(ch);
                    escaped = true;
                    continue;
                }
                if (ch == '"')
                {
                    sb.Append(ch);
                    inQuotes = !inQuotes;
                    continue;
                }
                if (inQuotes)
                {
                    sb.Append(ch);
                    continue;
                }

                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    indent++;
                    sb.Append(' ', indent * 2);
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.AppendLine();
                    indent = Math.Max(0, indent - 1);
                    sb.Append(' ', indent * 2);
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    sb.Append(' ', indent * 2);
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
