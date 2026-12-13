using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ShortcutLauncher
{
    /// <summary>
    /// Detects Chromium-based browsers and their profiles, detects installed apps,
    /// and launches Website Link cards or Local App cards.
    /// </summary>
    public static class ChromeLauncher
    {
        private class BrowserFamily
        {
            public string FamilyName;
            public string[] ExeNames;
            public string[] StandardExePaths;
            public string[] UserDataDirs;
        }

        private static BrowserFamily[] GetKnownBrowserFamilies()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            return new BrowserFamily[]
            {
                new BrowserFamily
                {
                    FamilyName = "Google Chrome",
                    ExeNames = new[] { "chrome.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"),
                        Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"),
                        Path.Combine(local, @"Google\Chrome\Application\chrome.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(local, @"Google\Chrome\User Data")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Chromium",
                    ExeNames = new[] { "chrome.exe", "chromium.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(pf, @"Chromium\Application\chrome.exe"),
                        Path.Combine(pf86, @"Chromium\Application\chrome.exe"),
                        Path.Combine(local, @"Chromium\Application\chrome.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(local, @"Chromium\User Data")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Microsoft Edge",
                    ExeNames = new[] { "msedge.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"),
                        Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                        Path.Combine(local, @"Microsoft\Edge\Application\msedge.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(local, @"Microsoft\Edge\User Data")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Brave",
                    ExeNames = new[] { "brave.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe"),
                        Path.Combine(pf86, @"BraveSoftware\Brave-Browser\Application\brave.exe"),
                        Path.Combine(local, @"BraveSoftware\Brave-Browser\Application\brave.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Vivaldi",
                    ExeNames = new[] { "vivaldi.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(local, @"Vivaldi\Application\vivaldi.exe"),
                        Path.Combine(pf, @"Vivaldi\Application\vivaldi.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(local, @"Vivaldi\User Data")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Opera",
                    ExeNames = new[] { "opera.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(local, @"Programs\Opera\opera.exe"),
                        Path.Combine(pf, @"Opera\opera.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(roaming, @"Opera Software\Opera Stable")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Opera GX",
                    ExeNames = new[] { "opera.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(local, @"Programs\Opera GX\opera.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(roaming, @"Opera Software\Opera GX Stable")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Thorium",
                    ExeNames = new[] { "thorium.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(local, @"Thorium\Application\thorium.exe"),
                        Path.Combine(pf, @"Thorium\Application\thorium.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(local, @"Thorium\User Data")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Google Chrome Beta",
                    ExeNames = new[] { "chrome.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(pf, @"Google\Chrome Beta\Application\chrome.exe"),
                        Path.Combine(local, @"Google\Chrome Beta\Application\chrome.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(local, @"Google\Chrome Beta\User Data")
                    }
                },
                new BrowserFamily
                {
                    FamilyName = "Google Chrome Canary",
                    ExeNames = new[] { "chrome.exe" },
                    StandardExePaths = new[]
                    {
                        Path.Combine(local, @"Google\Chrome SxS\Application\chrome.exe")
                    },
                    UserDataDirs = new[]
                    {
                        Path.Combine(local, @"Google\Chrome SxS\User Data")
                    }
                }
            };
        }

        public static string GetDefaultUserDataDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Google\Chrome\User Data");
        }

        /// <summary>
        /// Discovers all installed/portable Chromium browsers (Chrome, ungoogled-chromium, Chromium, Edge, Brave, Vivaldi, Opera, Thorium, etc.)
        /// along with their detected profiles.
        /// </summary>
        public static List<DetectedBrowser> DetectBrowsers()
        {
            List<DetectedBrowser> browsers = new List<DetectedBrowser>();
            Dictionary<string, DetectedBrowser> byExe = new Dictionary<string, DetectedBrowser>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> userDataToExe = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            BrowserFamily[] families = GetKnownBrowserFamilies();

            // 1. Collect known User Data directories and inspect their "Last Browser" file
            foreach (BrowserFamily fam in families)
            {
                foreach (string ud in fam.UserDataDirs)
                {
                    if (!Directory.Exists(ud)) continue;
                    string lastExe = ReadLastBrowserExe(ud);
                    if (!string.IsNullOrEmpty(lastExe) && File.Exists(lastExe))
                    {
                        userDataToExe[NormalizePathKey(ud)] = lastExe;
                        RegisterBrowserExe(browsers, byExe, lastExe, DetermineBrowserDisplayName(lastExe, fam.FamilyName), ud);
                    }
                }
            }

            // 2. Standard install paths per family
            foreach (BrowserFamily fam in families)
            {
                string defaultUd = (fam.UserDataDirs != null && fam.UserDataDirs.Length > 0) ? fam.UserDataDirs[0] : string.Empty;
                foreach (string exe in fam.StandardExePaths)
                {
                    if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                    {
                        RegisterBrowserExe(browsers, byExe, exe, DetermineBrowserDisplayName(exe, fam.FamilyName), defaultUd);
                    }
                }
            }

            // 3. Running Chromium browser processes
            ScanRunningBrowserProcesses(browsers, byExe);

            // 4. Desktop & Start Menu shortcuts pointing to Chromium browsers
            ScanShortcutBrowsers(browsers, byExe, userDataToExe);

            // 5. Windows Registry App Paths & StartMenuInternet
            ScanRegistryBrowsers(browsers, byExe);

            // 6. Portable app roots (e.g., C:\portapps\ungoogled-chromium_...\chrome.exe)
            ScanPortableBrowserFolders(browsers, byExe);

            // 7. Attach User Data dirs and parse profiles for every detected browser
            List<string> allUserDataDirs = CollectAllUserDataDirs(families, userDataToExe);
            foreach (DetectedBrowser browser in browsers)
            {
                // Pick the most appropriate User Data dir for this browser
                if (string.IsNullOrEmpty(browser.DefaultUserDataDir) || !Directory.Exists(browser.DefaultUserDataDir))
                {
                    browser.DefaultUserDataDir = InferUserDataDirForExe(browser.ExePath, allUserDataDirs, userDataToExe, families);
                }

                // Also check if a portable User Data directory lives right beside the exe
                string exeDir = Path.GetDirectoryName(browser.ExePath);
                if (!string.IsNullOrEmpty(exeDir))
                {
                    string siblingUd = Path.Combine(exeDir, "User Data");
                    if (Directory.Exists(siblingUd) && File.Exists(Path.Combine(siblingUd, "Local State")))
                    {
                        browser.DefaultUserDataDir = siblingUd;
                    }
                }

                if (!string.IsNullOrEmpty(browser.DefaultUserDataDir) && Directory.Exists(browser.DefaultUserDataDir))
                {
                    browser.Profiles = ReadProfilesFromUserDataDir(browser.DefaultUserDataDir, browser.Name, browser.ExePath);
                }
            }

            // 8. If any User Data dir has profiles but no exe matched yet, synthesize a browser entry using best fallback or Last Browser
            foreach (string ud in allUserDataDirs)
            {
                bool covered = false;
                foreach (DetectedBrowser b in browsers)
                {
                    if (!string.IsNullOrEmpty(b.DefaultUserDataDir) &&
                        string.Equals(NormalizePathKey(b.DefaultUserDataDir), NormalizePathKey(ud), StringComparison.OrdinalIgnoreCase))
                    {
                        covered = true;
                        break;
                    }
                }
                if (!covered && Directory.Exists(ud))
                {
                    string lastExe = ReadLastBrowserExe(ud);
                    if (!string.IsNullOrEmpty(lastExe) && File.Exists(lastExe))
                    {
                        DetectedBrowser extra = new DetectedBrowser
                        {
                            Name = DetermineBrowserDisplayName(lastExe, "Chromium"),
                            ExePath = lastExe,
                            DefaultUserDataDir = ud,
                            Profiles = ReadProfilesFromUserDataDir(ud, DetermineBrowserDisplayName(lastExe, "Chromium"), lastExe)
                        };
                        browsers.Add(extra);
                    }
                }
            }

            browsers.Sort(delegate(DetectedBrowser a, DetectedBrowser b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            return browsers;
        }

        /// <summary>
        /// Flat list of all detected Chromium browser profiles across Chrome, ungoogled-chromium, Edge, Brave, etc.
        /// </summary>
        public static List<DetectedBrowserProfile> DetectAllProfiles()
        {
            List<DetectedBrowserProfile> all = new List<DetectedBrowserProfile>();
            HashSet<string> seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            List<DetectedBrowser> browsers = DetectBrowsers();
            foreach (DetectedBrowser b in browsers)
            {
                foreach (DetectedBrowserProfile p in b.Profiles)
                {
                    string key = (b.ExePath ?? "") + "|" + (p.FullPath ?? "");
                    if (seenKeys.Add(key))
                    {
                        all.Add(p);
                    }
                }
            }
            return all;
        }

        private static void RegisterBrowserExe(
            List<DetectedBrowser> browsers,
            Dictionary<string, DetectedBrowser> byExe,
            string exePath,
            string displayName,
            string defaultUserDataDir)
        {
            if (string.IsNullOrEmpty(exePath)) return;
            string clean = exePath.Trim(' ', '"');
            if (!File.Exists(clean)) return;

            string key = NormalizePathKey(clean);
            DetectedBrowser existing;
            if (byExe.TryGetValue(key, out existing))
            {
                if (string.IsNullOrEmpty(existing.DefaultUserDataDir) && !string.IsNullOrEmpty(defaultUserDataDir))
                {
                    existing.DefaultUserDataDir = defaultUserDataDir;
                }
                if (!string.IsNullOrEmpty(displayName) &&
                    (existing.Name == "Chromium" || string.IsNullOrEmpty(existing.Name)) &&
                    displayName != "Chromium")
                {
                    existing.Name = displayName;
                }
                return;
            }

            DetectedBrowser browser = new DetectedBrowser
            {
                Name = string.IsNullOrEmpty(displayName) ? DetermineBrowserDisplayName(clean, "Chromium") : displayName,
                ExePath = clean,
                DefaultUserDataDir = defaultUserDataDir ?? string.Empty
            };
            byExe[key] = browser;
            browsers.Add(browser);
        }

        private static void ScanRunningBrowserProcesses(
            List<DetectedBrowser> browsers,
            Dictionary<string, DetectedBrowser> byExe)
        {
            string[] names = { "chrome", "chromium", "msedge", "brave", "vivaldi", "opera", "thorium" };
            HashSet<string> targetNames = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);

            try
            {
                Process[] procs = Process.GetProcesses();
                foreach (Process p in procs)
                {
                    try
                    {
                        if (!targetNames.Contains(p.ProcessName)) continue;
                        string exe = p.MainModule != null ? p.MainModule.FileName : null;
                        if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                        {
                            RegisterBrowserExe(browsers, byExe, exe, DetermineBrowserDisplayName(exe, null), string.Empty);
                        }
                    }
                    catch { }
                    finally
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
            catch { }
        }

        private static void ScanShortcutBrowsers(
            List<DetectedBrowser> browsers,
            Dictionary<string, DetectedBrowser> byExe,
            Dictionary<string, string> userDataToExe)
        {
            string[] folders =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
            };

            foreach (string folder in folders)
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                try
                {
                    string[] links = Directory.GetFiles(folder, "*.lnk", SearchOption.AllDirectories);
                    foreach (string lnk in links)
                    {
                        string target;
                        string args;
                        if (!TryReadShortcut(lnk, out target, out args)) continue;
                        if (string.IsNullOrEmpty(target) || !File.Exists(target)) continue;

                        if (IsLikelyChromiumExe(target))
                        {
                            string ud = ExtractFlagValue(args ?? string.Empty, "--user-data-dir");
                            if (!string.IsNullOrEmpty(ud) && Directory.Exists(ud))
                            {
                                userDataToExe[NormalizePathKey(ud)] = target;
                            }
                            string label = DetermineBrowserDisplayName(target, Path.GetFileNameWithoutExtension(lnk));
                            RegisterBrowserExe(browsers, byExe, target, label, ud ?? string.Empty);
                        }
                    }
                }
                catch { }
            }
        }

        private static void ScanRegistryBrowsers(
            List<DetectedBrowser> browsers,
            Dictionary<string, DetectedBrowser> byExe)
        {
            string[] appExeNames = { "chrome.exe", "msedge.exe", "brave.exe", "vivaldi.exe", "opera.exe", "chromium.exe", "thorium.exe" };
            string[] roots =
            {
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\",
                @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"
            };

            foreach (string root in roots)
            {
                foreach (string exeName in appExeNames)
                {
                    try
                    {
                        object val = Registry.GetValue(root + exeName, "", null);
                        string s = val as string;
                        if (!string.IsNullOrEmpty(s))
                        {
                            string clean = s.Trim(' ', '"');
                            if (File.Exists(clean))
                            {
                                RegisterBrowserExe(browsers, byExe, clean, DetermineBrowserDisplayName(clean, null), string.Empty);
                            }
                        }
                    }
                    catch { }
                }
            }

            // Check StartMenuInternet
            RegistryKey[] hives = { Registry.CurrentUser, Registry.LocalMachine };
            foreach (RegistryKey hive in hives)
            {
                try
                {
                    using (RegistryKey clients = hive.OpenSubKey(@"SOFTWARE\Clients\StartMenuInternet", false))
                    {
                        if (clients == null) continue;
                        foreach (string subName in clients.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey cmdKey = clients.OpenSubKey(subName + @"\shell\open\command", false))
                                {
                                    if (cmdKey == null) continue;
                                    string raw = cmdKey.GetValue("") as string;
                                    string exe = ExtractExeFromCommand(raw);
                                    if (!string.IsNullOrEmpty(exe) && File.Exists(exe) && IsLikelyChromiumExe(exe))
                                    {
                                        RegisterBrowserExe(browsers, byExe, exe, DetermineBrowserDisplayName(exe, null), string.Empty);
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
        }

        private static void ScanPortableBrowserFolders(
            List<DetectedBrowser> browsers,
            Dictionary<string, DetectedBrowser> byExe)
        {
            List<string> roots = new List<string>
            {
                @"C:\portapps",
                @"D:\portapps",
                @"C:\PortableApps",
                @"D:\PortableApps",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "PortableApps")
            };

            string[] exePatterns = { "chrome.exe", "chromium.exe", "brave.exe", "vivaldi.exe", "thorium.exe", "msedge.exe" };

            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                try
                {
                    foreach (string sub in Directory.GetDirectories(root))
                    {
                        foreach (string exeName in exePatterns)
                        {
                            string direct = Path.Combine(sub, exeName);
                            if (File.Exists(direct))
                            {
                                RegisterBrowserExe(browsers, byExe, direct, DetermineBrowserDisplayName(direct, null), string.Empty);
                            }
                            string appSub = Path.Combine(sub, "Application\\" + exeName);
                            if (File.Exists(appSub))
                            {
                                RegisterBrowserExe(browsers, byExe, appSub, DetermineBrowserDisplayName(appSub, null), string.Empty);
                            }
                            string appSub2 = Path.Combine(sub, "App\\" + exeName);
                            if (File.Exists(appSub2))
                            {
                                RegisterBrowserExe(browsers, byExe, appSub2, DetermineBrowserDisplayName(appSub2, null), string.Empty);
                            }
                        }
                    }
                }
                catch { }
            }
        }

        private static bool IsLikelyChromiumExe(string exePath)
        {
            string file = Path.GetFileName(exePath).ToLowerInvariant();
            return file == "chrome.exe" ||
                   file == "chromium.exe" ||
                   file == "msedge.exe" ||
                   file == "brave.exe" ||
                   file == "vivaldi.exe" ||
                   file == "opera.exe" ||
                   file == "thorium.exe";
        }

        private static string DetermineBrowserDisplayName(string exePath, string fallback)
        {
            string lowerPath = (exePath ?? string.Empty).ToLowerInvariant();
            if (lowerPath.Contains("ungoogled-chromium") || lowerPath.Contains("ungoogled"))
            {
                return "ungoogled-chromium";
            }

            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
                string prod = (fvi.ProductName ?? string.Empty).Trim();
                string desc = (fvi.FileDescription ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(prod) && prod.IndexOf("ungoogled", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "ungoogled-chromium";
                if (!string.IsNullOrEmpty(prod)) return prod;
                if (!string.IsNullOrEmpty(desc)) return desc;
            }
            catch { }

            if (lowerPath.Contains(@"\google\chrome beta\")) return "Google Chrome Beta";
            if (lowerPath.Contains(@"\google\chrome sxs\")) return "Google Chrome Canary";
            if (lowerPath.Contains(@"\google\chrome\")) return "Google Chrome";
            if (lowerPath.Contains(@"\microsoft\edge\")) return "Microsoft Edge";
            if (lowerPath.Contains("brave")) return "Brave";
            if (lowerPath.Contains("vivaldi")) return "Vivaldi";
            if (lowerPath.Contains("opera gx")) return "Opera GX";
            if (lowerPath.Contains("opera")) return "Opera";
            if (lowerPath.Contains("thorium")) return "Thorium";
            if (lowerPath.Contains("chromium")) return "Chromium";

            if (!string.IsNullOrEmpty(fallback)) return fallback;
            return Path.GetFileNameWithoutExtension(exePath);
        }

        private static List<string> CollectAllUserDataDirs(BrowserFamily[] families, Dictionary<string, string> userDataToExe)
        {
            List<string> dirs = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (BrowserFamily fam in families)
            {
                foreach (string ud in fam.UserDataDirs)
                {
                    if (Directory.Exists(ud) && seen.Add(NormalizePathKey(ud)))
                    {
                        dirs.Add(ud);
                    }
                }
            }
            foreach (string ud in userDataToExe.Keys)
            {
                if (Directory.Exists(ud) && seen.Add(NormalizePathKey(ud)))
                {
                    dirs.Add(ud);
                }
            }
            return dirs;
        }

        private static string InferUserDataDirForExe(
            string exePath,
            List<string> allUserDataDirs,
            Dictionary<string, string> userDataToExe,
            BrowserFamily[] families)
        {
            string normExe = NormalizePathKey(exePath);
            foreach (KeyValuePair<string, string> kv in userDataToExe)
            {
                if (string.Equals(NormalizePathKey(kv.Value), normExe, StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Key;
                }
            }

            string lower = (exePath ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("ungoogled") || lower.Contains("chromium"))
            {
                string chromiumUd = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Chromium\User Data");
                if (Directory.Exists(chromiumUd)) return chromiumUd;
            }

            string exeName = Path.GetFileName(exePath);
            foreach (BrowserFamily fam in families)
            {
                bool matchesExe = false;
                foreach (string n in fam.ExeNames)
                {
                    if (string.Equals(n, exeName, StringComparison.OrdinalIgnoreCase))
                    {
                        matchesExe = true;
                        break;
                    }
                }
                if (!matchesExe) continue;

                // Prefer Google\Chrome for Google\Chrome\Application\chrome.exe, Chromium for others
                if (string.Equals(exeName, "chrome.exe", StringComparison.OrdinalIgnoreCase))
                {
                    if (lower.Contains(@"\google\chrome beta\") && fam.FamilyName != "Google Chrome Beta") continue;
                    if (lower.Contains(@"\google\chrome sxs\") && fam.FamilyName != "Google Chrome Canary") continue;
                    if (lower.Contains(@"\google\chrome\") && fam.FamilyName != "Google Chrome") continue;
                    if (!lower.Contains(@"\google\") && fam.FamilyName.StartsWith("Google", StringComparison.OrdinalIgnoreCase)) continue;
                }

                foreach (string ud in fam.UserDataDirs)
                {
                    if (Directory.Exists(ud)) return ud;
                }
            }

            return string.Empty;
        }

        private static string ReadLastBrowserExe(string userDataDir)
        {
            try
            {
                string path = Path.Combine(userDataDir, "Last Browser");
                if (!File.Exists(path)) return null;
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes == null || bytes.Length == 0) return null;

                string text;
                // Chromium on Windows frequently writes Last Browser as UTF-16LE without BOM
                bool looksUtf16 = bytes.Length >= 4 && bytes[1] == 0 && bytes[3] == 0;
                if (looksUtf16)
                {
                    text = Encoding.Unicode.GetString(bytes);
                }
                else
                {
                    text = Encoding.UTF8.GetString(bytes);
                }

                text = text.Trim('\0', ' ', '\r', '\n', '"', '\uFEFF');
                if (File.Exists(text)) return text;
            }
            catch { }
            return null;
        }

        public static List<DetectedBrowserProfile> ReadProfilesFromUserDataDir(string userDataDir, string browserName, string browserExePath)
        {
            List<DetectedBrowserProfile> results = new List<DetectedBrowserProfile>();
            if (string.IsNullOrEmpty(userDataDir) || !Directory.Exists(userDataDir)) return results;

            HashSet<string> seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string localStatePath = Path.Combine(userDataDir, "Local State");

            if (File.Exists(localStatePath))
            {
                try
                {
                    string json = File.ReadAllText(localStatePath);
                    JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                    if (root != null && root.ContainsKey("profile"))
                    {
                        Dictionary<string, object> profileObj = root["profile"] as Dictionary<string, object>;
                        if (profileObj != null && profileObj.ContainsKey("info_cache"))
                        {
                            Dictionary<string, object> cache = profileObj["info_cache"] as Dictionary<string, object>;
                            if (cache != null)
                            {
                                foreach (KeyValuePair<string, object> entry in cache)
                                {
                                    Dictionary<string, object> info = entry.Value as Dictionary<string, object>;
                                    if (info == null) continue;

                                    string dirName = entry.Key;
                                    string name = info.ContainsKey("name") ? Convert.ToString(info["name"]) : dirName;
                                    string email = info.ContainsKey("user_name") ? Convert.ToString(info["user_name"]) : string.Empty;
                                    string fullPath = Path.Combine(userDataDir, dirName);

                                    seenDirs.Add(dirName);
                                    results.Add(new DetectedBrowserProfile
                                    {
                                        BrowserName = browserName,
                                        BrowserExePath = browserExePath,
                                        UserDataDir = userDataDir,
                                        DirectoryName = dirName,
                                        DisplayName = string.IsNullOrEmpty(name) ? dirName : name,
                                        AccountEmail = email,
                                        FullPath = fullPath
                                    });
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            // Fallback: also include Default / Profile N directories present on disk even if Local State didn't list them
            try
            {
                foreach (string sub in Directory.GetDirectories(userDataDir))
                {
                    string dirName = Path.GetFileName(sub);
                    if (seenDirs.Contains(dirName)) continue;
                    if (string.Equals(dirName, "Default", StringComparison.OrdinalIgnoreCase) ||
                        Regex.IsMatch(dirName, @"^Profile\s+\d+$", RegexOptions.IgnoreCase))
                    {
                        results.Add(new DetectedBrowserProfile
                        {
                            BrowserName = browserName,
                            BrowserExePath = browserExePath,
                            UserDataDir = userDataDir,
                            DirectoryName = dirName,
                            DisplayName = dirName,
                            AccountEmail = string.Empty,
                            FullPath = sub
                        });
                    }
                }
            }
            catch { }

            results.Sort(delegate(DetectedBrowserProfile a, DetectedBrowserProfile b)
            {
                return string.Compare(a.DirectoryName, b.DirectoryName, StringComparison.OrdinalIgnoreCase);
            });
            return results;
        }

        public static string ResolveChromeExecutable(string customPath)
        {
            if (!string.IsNullOrEmpty(customPath) && File.Exists(customPath.Trim(' ', '"')))
            {
                return customPath.Trim(' ', '"');
            }

            List<DetectedBrowser> browsers = DetectBrowsers();
            if (browsers.Count > 0)
            {
                // Prefer Google Chrome if present, otherwise first detected Chromium browser
                foreach (DetectedBrowser b in browsers)
                {
                    if (string.Equals(b.Name, "Google Chrome", StringComparison.OrdinalIgnoreCase))
                    {
                        return b.ExePath;
                    }
                }
                return browsers[0].ExePath;
            }

            return null;
        }

        public static string ResolveBrowserExecutableForCard(LauncherCard card, string globalFallbackPath)
        {
            if (card != null && !string.IsNullOrEmpty(card.BrowserExePath))
            {
                string custom = card.BrowserExePath.Trim(' ', '"');
                if (File.Exists(custom)) return custom;
            }

            string profileInput = card != null ? (card.ProfileInput ?? string.Empty).Trim() : string.Empty;

            // If ProfileInput is a .lnk shortcut, inspect its TargetPath
            if (profileInput.Trim('"').EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                string target;
                string unusedArgs;
                if (TryReadShortcut(profileInput.Trim('"'), out target, out unusedArgs) &&
                    !string.IsNullOrEmpty(target) && File.Exists(target))
                {
                    return target;
                }
            }

            // If ProfileInput points into a User Data folder (e.g., C:\Users\CS\AppData\Local\Chromium\User Data\Profile 2),
            // automatically match the browser that owns that User Data folder (such as ungoogled-chromium!).
            string candidateUserData = ExtractUserDataDirFromInput(profileInput);
            if (!string.IsNullOrEmpty(candidateUserData))
            {
                if (Directory.Exists(candidateUserData))
                {
                    string lastExe = ReadLastBrowserExe(candidateUserData);
                    if (!string.IsNullOrEmpty(lastExe) && File.Exists(lastExe))
                    {
                        return lastExe;
                    }
                }

                List<DetectedBrowser> browsers = DetectBrowsers();
                string normTarget = NormalizePathKey(candidateUserData);
                foreach (DetectedBrowser b in browsers)
                {
                    if (!string.IsNullOrEmpty(b.DefaultUserDataDir) &&
                        string.Equals(NormalizePathKey(b.DefaultUserDataDir), normTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        return b.ExePath;
                    }
                }

                // Fallback match by standard User Data path segment
                string lowerUd = normTarget.ToLowerInvariant();
                foreach (DetectedBrowser b in browsers)
                {
                    string bName = (b.Name ?? string.Empty).ToLowerInvariant();
                    string bExe = (b.ExePath ?? string.Empty).ToLowerInvariant();
                    if (lowerUd.EndsWith(@"\chromium\user data") && (bName.Contains("chromium") || bExe.Contains("ungoogled")))
                        return b.ExePath;
                    if (lowerUd.EndsWith(@"\google\chrome\user data") && bName == "google chrome")
                        return b.ExePath;
                    if (lowerUd.EndsWith(@"\microsoft\edge\user data") && bName.Contains("edge"))
                        return b.ExePath;
                    if (lowerUd.EndsWith(@"\brave-browser\user data") && bName.Contains("brave"))
                        return b.ExePath;
                    if (lowerUd.EndsWith(@"\vivaldi\user data") && bName.Contains("vivaldi"))
                        return b.ExePath;
                    if (lowerUd.EndsWith(@"\thorium\user data") && bName.Contains("thorium"))
                        return b.ExePath;
                }
            }

            return ResolveChromeExecutable(globalFallbackPath);
        }

        private static string ExtractUserDataDirFromInput(string input)
        {
            if (string.IsNullOrEmpty(input)) return null;
            string flagUd = ExtractFlagValue(input, "--user-data-dir");
            if (!string.IsNullOrEmpty(flagUd)) return flagUd.Trim(' ', '"', '\\', '/');

            string unquoted = input.Trim(' ', '"').TrimEnd('\\', '/');
            if (Path.IsPathRooted(unquoted))
            {
                string leaf = Path.GetFileName(unquoted);
                string parent = Path.GetDirectoryName(unquoted);
                if (!string.IsNullOrEmpty(parent) &&
                    (string.Equals(leaf, "Default", StringComparison.OrdinalIgnoreCase) ||
                     Regex.IsMatch(leaf, @"^Profile\s+\d+$", RegexOptions.IgnoreCase) ||
                     File.Exists(Path.Combine(parent, "Local State"))))
                {
                    return parent;
                }
                if (File.Exists(Path.Combine(unquoted, "Local State")))
                {
                    return unquoted;
                }
            }
            return null;
        }

        public static string NormalizeUrl(string rawUrl)
        {
            if (string.IsNullOrEmpty(rawUrl)) return string.Empty;
            string trimmed = rawUrl.Trim();
            if (trimmed.Length == 0) return string.Empty;

            if (Regex.IsMatch(trimmed, @"^[a-zA-Z][a-zA-Z0-9+\-.]*://"))
            {
                return trimmed;
            }
            return "https://" + trimmed;
        }

        public static string BuildChromeArguments(string rawProfileInput, string rawUrl)
        {
            return BuildChromeArguments(rawProfileInput, rawUrl, null);
        }

        public static string BuildChromeArguments(string rawProfileInput, string rawUrl, string targetBrowserExe)
        {
            List<string> args = new List<string>();
            string input = rawProfileInput == null ? string.Empty : rawProfileInput.Trim();

            if (!string.IsNullOrEmpty(input))
            {
                if (input.Trim('"').EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    string target;
                    string lnkArgs;
                    if (TryReadShortcut(input.Trim('"'), out target, out lnkArgs) && !string.IsNullOrEmpty(lnkArgs))
                    {
                        input = lnkArgs;
                    }
                }

                if (input.IndexOf("--profile-directory", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    input.IndexOf("--user-data-dir", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string userDataDir = ExtractFlagValue(input, "--user-data-dir");
                    string profileDir = ExtractFlagValue(input, "--profile-directory");

                    if (!string.IsNullOrEmpty(userDataDir))
                    {
                        args.Add(string.Format("--user-data-dir=\"{0}\"", userDataDir));
                    }
                    if (!string.IsNullOrEmpty(profileDir))
                    {
                        args.Add(string.Format("--profile-directory=\"{0}\"", profileDir));
                    }
                }
                else
                {
                    string unquoted = input.Trim('"').TrimEnd('\\', '/');

                    if (Path.IsPathRooted(unquoted) || unquoted.Contains("\\") || unquoted.Contains("/"))
                    {
                        string folderName = Path.GetFileName(unquoted);
                        string parentDir = Path.GetDirectoryName(unquoted);
                        string browserDefaultUd = InferDefaultUserDataForExePath(targetBrowserExe);

                        bool looksLikeProfileSubfolder =
                            string.Equals(folderName, "Default", StringComparison.OrdinalIgnoreCase) ||
                            Regex.IsMatch(folderName, @"^Profile\s+\d+$", RegexOptions.IgnoreCase) ||
                            (!string.IsNullOrEmpty(parentDir) && File.Exists(Path.Combine(parentDir, "Local State")));

                        if (looksLikeProfileSubfolder && !string.IsNullOrEmpty(parentDir))
                        {
                            if (string.IsNullOrEmpty(browserDefaultUd) ||
                                !string.Equals(parentDir.TrimEnd('\\', '/'), browserDefaultUd.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                            {
                                args.Add(string.Format("--user-data-dir=\"{0}\"", parentDir));
                            }
                            args.Add(string.Format("--profile-directory=\"{0}\"", folderName));
                        }
                        else
                        {
                            args.Add(string.Format("--user-data-dir=\"{0}\"", unquoted));
                        }
                    }
                    else
                    {
                        string resolvedDir = ResolveFriendlyOrDirName(unquoted);
                        args.Add(string.Format("--profile-directory=\"{0}\"", resolvedDir));
                    }
                }
            }

            string normalizedUrl = NormalizeUrl(rawUrl);
            if (!string.IsNullOrEmpty(normalizedUrl))
            {
                args.Add(string.Format("\"{0}\"", normalizedUrl));
            }

            return string.Join(" ", args.ToArray());
        }

        private static string InferDefaultUserDataForExePath(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) return GetDefaultUserDataDir();
            string lower = exePath.ToLowerInvariant();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            if (lower.Contains(@"\google\chrome\")) return Path.Combine(local, @"Google\Chrome\User Data");
            if (lower.Contains("ungoogled") || lower.Contains("chromium")) return Path.Combine(local, @"Chromium\User Data");
            if (lower.Contains("msedge")) return Path.Combine(local, @"Microsoft\Edge\User Data");
            if (lower.Contains("brave")) return Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data");
            if (lower.Contains("vivaldi")) return Path.Combine(local, @"Vivaldi\User Data");
            if (lower.Contains("thorium")) return Path.Combine(local, @"Thorium\User Data");
            return string.Empty;
        }

        private static string ResolveFriendlyOrDirName(string name)
        {
            if (string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(name, @"^Profile\s+\d+$", RegexOptions.IgnoreCase))
            {
                return name;
            }

            List<DetectedBrowserProfile> detected = DetectAllProfiles();
            foreach (DetectedBrowserProfile p in detected)
            {
                if (string.Equals(p.DirectoryName, name, StringComparison.OrdinalIgnoreCase))
                {
                    return p.DirectoryName;
                }
            }
            foreach (DetectedBrowserProfile p in detected)
            {
                if (string.Equals(p.DisplayName, name, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.AccountEmail, name, StringComparison.OrdinalIgnoreCase))
                {
                    return p.DirectoryName;
                }
            }

            return name;
        }

        private static string ExtractFlagValue(string text, string flagName)
        {
            string pattern = Regex.Escape(flagName) + @"\s*=\s*(?:""([^""]+)""|([^\s]+))";
            Match m = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            return !string.IsNullOrEmpty(m.Groups[1].Value) ? m.Groups[1].Value : m.Groups[2].Value;
        }

        private static string ExtractExeFromCommand(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return null;
            string t = cmd.Trim();
            if (t.StartsWith("\""))
            {
                int end = t.IndexOf('"', 1);
                if (end > 1) return t.Substring(1, end - 1);
            }
            int exeIdx = t.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0) return t.Substring(0, exeIdx + 4);
            return t;
        }

        public static bool TryReadShortcut(string lnkPath, out string targetPath, out string arguments)
        {
            targetPath = null;
            arguments = null;
            try
            {
                if (string.IsNullOrEmpty(lnkPath) || !File.Exists(lnkPath)) return false;
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    System.Reflection.BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { lnkPath });

                targetPath = shortcut.GetType().InvokeMember(
                    "TargetPath",
                    System.Reflection.BindingFlags.GetProperty,
                    null,
                    shortcut,
                    null) as string;

                arguments = shortcut.GetType().InvokeMember(
                    "Arguments",
                    System.Reflection.BindingFlags.GetProperty,
                    null,
                    shortcut,
                    null) as string;

                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string FormatProfileBadge(string profileInput)
        {
            if (string.IsNullOrEmpty(profileInput) || profileInput.Trim().Length == 0)
            {
                return "Default Profile";
            }

            string trimmed = profileInput.Trim().Trim('"');
            string dirFlag = ExtractFlagValue(trimmed, "--profile-directory");
            if (!string.IsNullOrEmpty(dirFlag))
            {
                return dirFlag;
            }

            if (trimmed.Contains("\\") || trimmed.Contains("/"))
            {
                string leaf = Path.GetFileName(trimmed.TrimEnd('\\', '/'));
                return string.IsNullOrEmpty(leaf) ? trimmed : leaf;
            }

            return trimmed;
        }

        public static string FormatBrowserShortName(LauncherCard card, string globalFallback)
        {
            if (card == null) return "Browser";
            string exe = !string.IsNullOrEmpty(card.BrowserExePath)
                ? card.BrowserExePath
                : ResolveBrowserExecutableForCard(card, globalFallback);
            if (string.IsNullOrEmpty(exe)) return "Browser";
            return DetermineBrowserDisplayName(exe, null);
        }

        /// <summary>
        /// Scans Start Menu, Desktop, and portable folders to offer quick App picking.
        /// </summary>
        public static List<DetectedAppItem> DetectInstalledApps()
        {
            List<DetectedAppItem> items = new List<DetectedAppItem>();
            HashSet<string> seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string[] lnkRoots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };

            foreach (string root in lnkRoots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                try
                {
                    string[] files = Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories);
                    foreach (string lnk in files)
                    {
                        string name = Path.GetFileNameWithoutExtension(lnk);
                        if (string.IsNullOrEmpty(name)) continue;
                        if (name.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                        string target;
                        string args;
                        if (!TryReadShortcut(lnk, out target, out args)) continue;
                        if (string.IsNullOrEmpty(target) || (!File.Exists(target) && !Directory.Exists(target))) continue;

                        string key = name + "|" + target;
                        if (!seenNames.Add(key)) continue;

                        items.Add(new DetectedAppItem
                        {
                            Name = name,
                            TargetPath = target,
                            Arguments = args ?? string.Empty,
                            SourceLabel = "Start Menu / Desktop"
                        });
                    }
                }
                catch { }
            }

            // Also include portable exes from C:\portapps
            string[] portRoots = { @"C:\portapps", @"D:\portapps" };
            foreach (string pr in portRoots)
            {
                if (!Directory.Exists(pr)) continue;
                try
                {
                    foreach (string dir in Directory.GetDirectories(pr))
                    {
                        foreach (string exe in Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly))
                        {
                            string name = Path.GetFileNameWithoutExtension(exe);
                            if (name.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            string key = name + "|" + exe;
                            if (!seenNames.Add(key)) continue;

                            items.Add(new DetectedAppItem
                            {
                                Name = name,
                                TargetPath = exe,
                                Arguments = string.Empty,
                                SourceLabel = "Portable Apps"
                            });
                        }
                    }
                }
                catch { }
            }

            items.Sort(delegate(DetectedAppItem a, DetectedAppItem b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            return items;
        }

        public static void Launch(LauncherCard card, string customChromePath, out string errorMessage)
        {
            errorMessage = null;
            if (card == null)
            {
                errorMessage = "Shortcut card is missing.";
                return;
            }

            if (card.IsApp)
            {
                LaunchAppCard(card, out errorMessage);
                return;
            }

            string browserExe = ResolveBrowserExecutableForCard(card, customChromePath);
            if (string.IsNullOrEmpty(browserExe))
            {
                errorMessage = "No Chromium browser was found. Set a browser executable path in Settings or this card.";
                return;
            }

            string url = NormalizeUrl(card.Url);
            if (string.IsNullOrEmpty(url))
            {
                errorMessage = "Website URL is empty for this Link card.";
                return;
            }

            string cliArgs = BuildChromeArguments(card.ProfileInput, url, browserExe);
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = browserExe,
                    Arguments = cliArgs,
                    UseShellExecute = false
                };
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                errorMessage = "Failed to launch browser: " + ex.Message;
            }
        }

        private static void LaunchAppCard(LauncherCard card, out string errorMessage)
        {
            errorMessage = null;
            string rawPath = (card.AppPath ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrEmpty(rawPath))
            {
                errorMessage = "App / file path is empty for this App card.";
                return;
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = rawPath,
                    Arguments = card.AppArguments ?? string.Empty,
                    UseShellExecute = true
                };

                if (File.Exists(rawPath))
                {
                    string dir = Path.GetDirectoryName(rawPath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        psi.WorkingDirectory = dir;
                    }
                }

                Process.Start(psi);
            }
            catch (Exception ex)
            {
                errorMessage = "Failed to launch app: " + ex.Message;
            }
        }

        private static string NormalizePathKey(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            return path.Trim(' ', '"').TrimEnd('\\', '/');
        }
    }
}
