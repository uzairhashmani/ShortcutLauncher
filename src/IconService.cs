using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ShortcutLauncher
{
    /// <summary>
    /// Resolves, extracts, fetches, and caches card icons, website favicons, and custom thumbnails.
    /// </summary>
    public static class IconService
    {
        private static readonly object SyncRoot = new object();
        private static readonly Dictionary<string, ImageSource> ImageCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> FailedOrInFlightHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static IconService()
        {
            try
            {
                // Enable TLS 1.2 for HTTPS favicon fetching on .NET 4.x
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch { }
        }

        public static ImageSource GetCardThumbnail(LauncherCard card)
        {
            if (card == null || string.IsNullOrEmpty(card.ThumbnailPath)) return null;
            string path = card.ThumbnailPath.Trim(' ', '"');
            if (!File.Exists(path)) return null;
            return LoadImageFile(path, 380);
        }

        public static ImageSource GetCardIcon(LauncherCard card, Action onAsyncFaviconReady)
        {
            if (card == null) return null;

            // 1. Custom icon explicitly chosen by user
            if (!string.IsNullOrEmpty(card.IconPath))
            {
                string custom = card.IconPath.Trim(' ', '"');
                if (File.Exists(custom))
                {
                    ImageSource img = LoadAnyIconOrImage(custom);
                    if (img != null) return img;
                }
            }

            // 2. Auto-detect for App cards (extract icon from .exe / .lnk / file)
            if (card.IsApp)
            {
                string appTarget = (card.AppPath ?? string.Empty).Trim(' ', '"');
                if (!string.IsNullOrEmpty(appTarget))
                {
                    return ExtractExeOrFileIcon(appTarget);
                }
                return null;
            }

            // 3. Auto-detect for Link cards (cached favicon or async background fetch)
            string host = ExtractHost(card.Url);
            if (!string.IsNullOrEmpty(host))
            {
                ImageSource cached = TryGetCachedFavicon(host);
                if (cached != null) return cached;

                StartAsyncFaviconFetch(host, onAsyncFaviconReady);
            }

            return null;
        }

        public static ImageSource ExtractExeOrFileIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string clean = path.Trim(' ', '"');
            string cacheKey = "exeicon:" + clean;

            lock (SyncRoot)
            {
                ImageSource existing;
                if (ImageCache.TryGetValue(cacheKey, out existing)) return existing;
            }

            string targetToInspect = clean;
            if (clean.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                string lnkTarget;
                string unused;
                if (ChromeLauncher.TryReadShortcut(clean, out lnkTarget, out unused) &&
                    !string.IsNullOrEmpty(lnkTarget) && File.Exists(lnkTarget))
                {
                    targetToInspect = lnkTarget;
                }
            }

            if (!File.Exists(targetToInspect) && !File.Exists(clean))
            {
                return null;
            }

            try
            {
                string sourceFile = File.Exists(targetToInspect) ? targetToInspect : clean;
                using (Icon ico = Icon.ExtractAssociatedIcon(sourceFile))
                {
                    if (ico == null) return null;
                    using (Bitmap bmp = ico.ToBitmap())
                    {
                        ImageSource img = BitmapToFrozenImageSource(bmp);
                        if (img != null)
                        {
                            lock (SyncRoot)
                            {
                                ImageCache[cacheKey] = img;
                            }
                        }
                        return img;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        public static ImageSource LoadAnyIconOrImage(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext == ".exe" || ext == ".dll" || ext == ".lnk")
            {
                return ExtractExeOrFileIcon(filePath);
            }
            return LoadImageFile(filePath, 128);
        }

        public static ImageSource LoadImageFile(string filePath, int decodePixelWidth)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            string cacheKey = string.Format("img:{0}:{1}", decodePixelWidth, filePath);

            lock (SyncRoot)
            {
                ImageSource cached;
                if (ImageCache.TryGetValue(cacheKey, out cached)) return cached;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(filePath);
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    if (decodePixelWidth > 0)
                    {
                        bmp.DecodePixelWidth = decodePixelWidth;
                    }
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();

                    lock (SyncRoot)
                    {
                        ImageCache[cacheKey] = bmp;
                    }
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        private static ImageSource TryGetCachedFavicon(string host)
        {
            string cacheKey = "fav:" + host;
            lock (SyncRoot)
            {
                ImageSource cached;
                if (ImageCache.TryGetValue(cacheKey, out cached)) return cached;
            }

            string favPath = GetFaviconCacheFile(host);
            if (File.Exists(favPath))
            {
                ImageSource img = LoadImageFile(favPath, 64);
                if (img != null)
                {
                    lock (SyncRoot)
                    {
                        ImageCache[cacheKey] = img;
                    }
                    return img;
                }
            }
            return null;
        }

        private static void StartAsyncFaviconFetch(string host, Action onReady)
        {
            lock (SyncRoot)
            {
                if (FailedOrInFlightHosts.Contains(host)) return;
                FailedOrInFlightHosts.Add(host);
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string favFile = GetFaviconCacheFile(host);
                    string[] urls =
                    {
                        "https://www.google.com/s2/favicons?domain=" + Uri.EscapeDataString(host) + "&sz=64",
                        "https://" + host + "/favicon.ico"
                    };

                    byte[] data = null;
                    foreach (string u in urls)
                    {
                        try
                        {
                            using (WebClient wc = new WebClient())
                            {
                                wc.Headers.Add("User-Agent", "Mozilla/5.0 ShortcutLauncher");
                                data = wc.DownloadData(u);
                            }
                            if (data != null && data.Length > 32) break;
                        }
                        catch
                        {
                            data = null;
                        }
                    }

                    if (data != null && data.Length > 32)
                    {
                        // Validate decodable image before caching to disk
                        using (MemoryStream ms = new MemoryStream(data))
                        {
                            BitmapImage testBmp = new BitmapImage();
                            testBmp.BeginInit();
                            testBmp.CacheOption = BitmapCacheOption.OnLoad;
                            testBmp.StreamSource = ms;
                            testBmp.EndInit();
                            testBmp.Freeze();

                            string dir = Path.GetDirectoryName(favFile);
                            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                            {
                                Directory.CreateDirectory(dir);
                            }
                            File.WriteAllBytes(favFile, data);

                            lock (SyncRoot)
                            {
                                ImageCache["fav:" + host] = testBmp;
                            }

                            if (onReady != null)
                            {
                                onReady();
                            }
                        }
                    }
                }
                catch { }
            });
        }

        private static string GetFaviconCacheFile(string host)
        {
            string safeHost = host;
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                safeHost = safeHost.Replace(c, '_');
            }
            string favDir = Path.Combine(ConfigStore.GetCacheDirectory(), "favicons");
            return Path.Combine(favDir, safeHost + ".png");
        }

        private static string ExtractHost(string rawUrl)
        {
            try
            {
                string norm = ChromeLauncher.NormalizeUrl(rawUrl);
                if (string.IsNullOrEmpty(norm)) return null;
                Uri uri = new Uri(norm);
                return uri.Host;
            }
            catch
            {
                return null;
            }
        }

        private static ImageSource BitmapToFrozenImageSource(Bitmap bmp)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    ms.Position = 0;
                    BitmapImage img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = ms;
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
    }
}
