using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace Day8.Launcher
{
    /// <summary>
    /// The Day8 game profile: a "shadow" game folder in the launcher's data folder that links to every file
    /// of the real 7 Days to Die install except Mods, and has its own Mods folder with only what Day8 needs
    /// (0_TFP_Harmony + Day8Core, later the server's content packs).
    ///
    /// Why a shadow folder: the game always loads mods from BOTH &lt;UserDataFolder&gt;/Mods and
    /// &lt;game folder&gt;/Mods (ModManager.LoadMods), so a separate UserDataFolder cannot hide the player's own
    /// mods. Starting 7DaysToDie.exe from the shadow folder makes "&lt;game folder&gt;/Mods" the Day8 one.
    /// The real install and the player's mods are never touched, so nothing has to be restored, and a crash
    /// or power cut leaves nothing behind. Saves and settings stay shared with normal play.
    /// </summary>
    public static class Day8Profile
    {
        public const string ReleaseUrl = "https://day8.steelhullstudio.nl/downloads/day8core/";
        public static readonly string[] AlwaysFromGame = { "0_TFP_Harmony" };
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };

        public static string DataDir() => GameInstall.IsWindows
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Day8")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "day8");

        public static string ShadowDir() => Path.Combine(DataDir(), "game");
        public static string ModCacheDir() => Path.Combine(DataDir(), "mods");

        public static bool Supported => !GameInstall.IsWindows; // Windows: needs junctions/hard links, comes later

        /// <summary>Mods the player has in the real game folder (shown in the launcher; not used in Day8 mode).</summary>
        public static List<string> PlayerMods(GameInstall g)
        {
            var dir = g?.GameDir == null ? null : Path.Combine(g.GameDir, "Mods");
            return dir != null && Directory.Exists(dir) ? Directory.GetDirectories(dir).Select(Path.GetFileName).OrderBy(n => n).ToList() : new List<string>();
        }

        /// <summary>Makes sure the cached Day8Core release is current (download + SHA-256 check). Returns its folder.</summary>
        public static async Task<(string dir, string version)> EnsureDay8Core(Action<string> status = null, string wantedVersion = null)
        {
            Directory.CreateDirectory(ModCacheDir());
            wantedVersion = Normalize(wantedVersion);
            string json;
            try { json = await Http.GetStringAsync(ReleaseUrl + "versions.json").ConfigureAwait(false); }
            catch (Exception e)
            {
                var cached = Directory.GetDirectories(ModCacheDir(), "Day8Core-" + (wantedVersion ?? "*")).OrderByDescending(d => d).FirstOrDefault();
                if (cached != null) { status?.Invoke("Offline: using the Day8Core already downloaded"); return (Path.Combine(cached, "Day8Core"), Path.GetFileName(cached).Substring(9)); }
                throw new Exception("could not reach the Day8 release channel: " + e.Message);
            }
            using var doc = JsonDocument.Parse(json);
            // The server's own Day8Core version, so client and server always match; newest when unknown.
            var version = wantedVersion ?? doc.RootElement.GetProperty("latest").GetString();
            var entry = doc.RootElement.GetProperty("versions").EnumerateArray().FirstOrDefault(v => v.GetProperty("version").GetString() == version);
            if (entry.ValueKind == JsonValueKind.Undefined)
            {
                status?.Invoke($"Day8Core {version} (the server's version) is not in the release channel; using the newest");
                version = doc.RootElement.GetProperty("latest").GetString();
                entry = doc.RootElement.GetProperty("versions").EnumerateArray().First(v => v.GetProperty("version").GetString() == version);
            }
            var file = entry.GetProperty("file").GetString();
            var sha = entry.GetProperty("sha256").GetString();
            var target = Path.Combine(ModCacheDir(), "Day8Core-" + version);
            var modDir = Path.Combine(target, "Day8Core");
            if (File.Exists(Path.Combine(target, ".sha256")) && File.ReadAllText(Path.Combine(target, ".sha256")).Trim() == sha && Directory.Exists(modDir))
                return (modDir, version);

            status?.Invoke($"Downloading Day8Core {version}…");
            var bytes = await Http.GetByteArrayAsync(ReleaseUrl + file).ConfigureAwait(false);
            var got = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (got != sha) throw new Exception($"Day8Core download is damaged (sha256 {got}, expected {sha})");
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.CreateDirectory(target);
            using (var ms = new MemoryStream(bytes))
            using (var zip = new ZipArchive(ms))
            {
                foreach (var e in zip.Entries)
                {
                    var dest = Path.GetFullPath(Path.Combine(target, e.FullName));
                    if (!dest.StartsWith(Path.GetFullPath(target) + Path.DirectorySeparatorChar)) throw new Exception("bad path in Day8Core zip");
                    if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(dest); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    e.ExtractToFile(dest, true);
                }
            }
            File.WriteAllText(Path.Combine(target, ".sha256"), sha);
            return (modDir, version);
        }

        /// <summary>
        /// Builds or refreshes the shadow game folder and its Day8 Mods folder. Returns the GameInstall to start
        /// (same Steam/Proton, game exe in the shadow folder) and the list of active mods.
        /// </summary>
        public static GameInstall Prepare(GameInstall real, string day8CoreDir, IEnumerable<string> extraModDirs, out List<string> activeMods)
        {
            if (!Supported) throw new PlatformNotSupportedException("the Day8 mod profile is not available on Windows yet");
            var shadow = ShadowDir();
            Directory.CreateDirectory(shadow);

            // 1. Links to everything in the real game folder except Mods; remove links that no longer match.
            var wanted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in Directory.EnumerateFileSystemEntries(real.GameDir))
            {
                var name = Path.GetFileName(entry);
                if (name == "Mods") continue;
                wanted.Add(name);
                if (name.Equals("7DaysToDie.exe", StringComparison.OrdinalIgnoreCase))
                    CopyIfChanged(entry, Path.Combine(shadow, name)); // a real copy, so Wine/Windows report the shadow folder as the game folder
                else
                    Link(Path.Combine(shadow, name), entry);
            }
            foreach (var entry in Directory.EnumerateFileSystemEntries(shadow))
            {
                var name = Path.GetFileName(entry);
                if (name == "Mods" || wanted.Contains(name)) continue;
                if (new FileInfo(entry).LinkTarget != null || name.Equals("7DaysToDie.exe", StringComparison.OrdinalIgnoreCase)) File.Delete(entry); // only ever remove our own files
            }

            // 2. Mods: rebuilt from scratch every start, links only.
            var mods = Path.Combine(shadow, "Mods");
            if (Directory.Exists(mods))
                foreach (var e in Directory.EnumerateFileSystemEntries(mods))
                {
                    if (new FileInfo(e).LinkTarget != null) File.Delete(e);
                    else throw new Exception($"unexpected real folder in the Day8 Mods folder: {e}");
                }
            Directory.CreateDirectory(mods);
            activeMods = new List<string>();
            foreach (var name in AlwaysFromGame)
            {
                var src = Path.Combine(real.GameDir, "Mods", name);
                if (Directory.Exists(src)) { Link(Path.Combine(mods, name), src); activeMods.Add(name); }
            }
            if (day8CoreDir != null) { Link(Path.Combine(mods, "Day8Core"), day8CoreDir); activeMods.Add("Day8Core"); }
            foreach (var d in extraModDirs ?? Enumerable.Empty<string>())
            {
                var n = Path.GetFileName(d.TrimEnd(Path.DirectorySeparatorChar));
                Link(Path.Combine(mods, n), d); activeMods.Add(n);
            }

            return new GameInstall
            {
                SteamRoot = real.SteamRoot, LibraryPath = real.LibraryPath, AppManifest = real.AppManifest, BuildId = real.BuildId,
                CompatDataPath = real.CompatDataPath, ProtonPath = real.ProtonPath, ProtonName = real.ProtonName, SteamRunning = real.SteamRunning,
                GameDir = shadow, GameExe = Path.Combine(shadow, "7DaysToDie.exe"), Problems = new List<string>(real.Problems),
            };
        }

        /// <summary>"0.3.0.0" -> "0.3.0"; empty -> null.</summary>
        public static string Normalize(string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return null;
            var parts = v.Trim().Split('.');
            return string.Join(".", parts.Take(3));
        }

        private static void CopyIfChanged(string src, string dst)
        {
            var dfi = new FileInfo(dst);
            if (dfi.LinkTarget != null) File.Delete(dst);
            var s = new FileInfo(src);
            dfi.Refresh();
            if (dfi.Exists && dfi.Length == s.Length && dfi.LastWriteTimeUtc == s.LastWriteTimeUtc) return;
            File.Copy(src, dst, true);
            File.SetLastWriteTimeUtc(dst, s.LastWriteTimeUtc);
        }

        private static void Link(string at, string target)
        {
            var fi = new FileInfo(at);
            if (fi.LinkTarget != null)
            {
                if (fi.LinkTarget == target) return;
                File.Delete(at);
            }
            else if (File.Exists(at) || Directory.Exists(at))
                throw new Exception($"{at} exists and is not a Day8 link; not touching it");
            if (Directory.Exists(target)) Directory.CreateSymbolicLink(at, target);
            else File.CreateSymbolicLink(at, target);
        }
    }
}
