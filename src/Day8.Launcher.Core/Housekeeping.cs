using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Day8.Launcher
{
    /// <summary>
    /// Keeps the launcher's data folder from growing without end. Every update leaves the previous Day8 NUI engine
    /// (about 500 MB each) and Day8Core build behind; only the newest are needed. Nothing is removed while the game runs,
    /// because a running game may still use an older engine.
    /// </summary>
    public static class Housekeeping
    {
        public sealed class Usage
        {
            public long Nui, Day8Core, Downloads, Total;
            public int NuiVersions, Day8CoreVersions;
        }

        /// <summary>How much the launcher keeps on disk, per kind.</summary>
        public static Usage Measure()
        {
            var u = new Usage();
            var nuiRoot = NuiPackage.Root();
            if (Directory.Exists(nuiRoot))
            {
                u.Nui = Size(nuiRoot);
                u.NuiVersions = Directory.GetDirectories(nuiRoot).Count(d => File.Exists(Path.Combine(d, "Day8Nui.exe")));
            }
            var mods = Day8Profile.ModCacheDir();
            if (Directory.Exists(mods))
            {
                u.Day8Core = Size(mods);
                u.Day8CoreVersions = Directory.GetDirectories(mods, "Day8Core-*").Length;
            }
            u.Downloads = Size(ContentSync.CacheDir()) + Size(ImageCache.Dir());
            u.Total = u.Nui + u.Day8Core + u.Downloads;
            return u;
        }

        /// <summary>
        /// Removes Day8 NUI engines older than the newest two, and all but the newest five Day8Core builds. Returns the
        /// bytes freed.
        /// </summary>
        public static long CleanOldVersions()
        {
            if (GameStarter.AlreadyRunning()) return 0;
            long freed = 0;
            // Day8 NUI: the newest engine and the one before it (to roll back), as after an update.
            var newest = NuiPackage.NewestInstalled();
            if (newest != null)
            {
                var before = Size(NuiPackage.Root());
                var current = Path.GetFileName(Path.GetDirectoryName(newest));
                try { NuiPackage.Cleanup(current); } catch (Exception e) { LauncherLog.Write("housekeeping: NUI cleanup: " + e.Message); }
                freed += Math.Max(0, before - Size(NuiPackage.Root()));
                // Engines from before the install mark (.sha256) are not seen by that cleanup: older ones go too.
                foreach (var dir in Directory.GetDirectories(NuiPackage.Root()))
                {
                    var name = Path.GetFileName(dir);
                    if (File.Exists(Path.Combine(dir, ".sha256")) || !File.Exists(Path.Combine(dir, "Day8Nui.exe"))) continue;
                    if (VersionKey(name).CompareTo(VersionKey(current)) < 0) freed += Remove(dir, "Day8 NUI " + name + " (old install)");
                }
            }

            var mods = Day8Profile.ModCacheDir();
            if (Directory.Exists(mods))
            {
                var builds = Directory.GetDirectories(mods, "Day8Core-*")
                    .OrderByDescending(d => VersionKey(Path.GetFileName(d).Substring("Day8Core-".Length))).ToList();
                foreach (var dir in builds.Skip(5)) freed += Remove(dir, Path.GetFileName(dir));
            }
            if (freed > 0) LauncherLog.Write($"housekeeping: freed {ContentSync.FormatSize(freed)}");
            return freed;
        }

        /// <summary>Removes every downloaded server file; servers download what they need again on the next join.</summary>
        public static long ClearDownloads()
        {
            if (GameStarter.AlreadyRunning()) return 0;
            long freed = 0;
            freed += Remove(ContentSync.CacheDir(), "the download cache");
            freed += Remove(Path.Combine(Day8Profile.DataDir(), "servers"), "the server file lists");
            freed += Remove(ImageCache.Dir(), "server images");
            return freed;
        }

        private static long Remove(string dir, string what)
        {
            if (!Directory.Exists(dir)) return 0;
            var size = Size(dir);
            try { Directory.Delete(dir, true); LauncherLog.Write($"housekeeping: removed {what} ({ContentSync.FormatSize(size)})"); return size; }
            catch (Exception e) { LauncherLog.Write($"housekeeping: could not remove {what}: {e.Message}"); return 0; }
        }

        private static long Size(string dir)
        {
            if (!Directory.Exists(dir)) return 0;
            long total = 0;
            try
            {
                foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
                    total += f.Length;
            }
            catch { }
            return total;
        }

        internal static (int, int, int, int) VersionKey(string v)
        {
            var p = (v ?? "").Split('.').Select(x => int.TryParse(x, out var n) ? n : 0).Concat(new[] { 0, 0, 0, 0 }).Take(4).ToArray();
            return (p[0], p[1], p[2], p[3]);
        }
    }
}
