using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Day8.Launcher
{
    /// <summary>
    /// Server images (logos, banners) from the Day8 site, kept on disk so the list shows them at once next time.
    /// Only https addresses on the Day8 site are loaded; the site checked and copied them from the host.
    /// </summary>
    public static class ImageCache
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        private static readonly ConcurrentDictionary<string, Task<byte[]>> Pending = new ConcurrentDictionary<string, Task<byte[]>>();
        public const string AllowedPrefix = "https://day8.steelhullstudio.nl/media/";

        public static string Dir() => Path.Combine(Day8Profile.DataDir(), "images");

        /// <summary>The image's bytes (from disk, else downloaded), or null.</summary>
        public static Task<byte[]> GetAsync(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith(AllowedPrefix, StringComparison.Ordinal)) return Task.FromResult<byte[]>(null);
            return Pending.GetOrAdd(url, Load);
        }

        private static async Task<byte[]> Load(string url)
        {
            var file = Path.Combine(Dir(), Hash(url));
            try { if (File.Exists(file)) return await File.ReadAllBytesAsync(file); } catch { }
            try
            {
                var bytes = await Http.GetByteArrayAsync(url);
                if (bytes.Length == 0 || bytes.Length > 4 * 1024 * 1024) return null;
                Directory.CreateDirectory(Dir());
                await File.WriteAllBytesAsync(file, bytes);
                return bytes;
            }
            catch (Exception e)
            {
                LauncherLog.Write($"image {url}: {e.Message}");
                Pending.TryRemove(url, out _);
                return null;
            }
        }

        private static string Hash(string s)
        {
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Substring(0, 32).ToLowerInvariant();
        }
    }
}
