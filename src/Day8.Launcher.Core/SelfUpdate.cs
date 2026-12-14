using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace Day8.Launcher
{
    public sealed class UpdateInfo
    {
        public Version Current, Latest;
        public string Url, Sha256, File;
        public bool Available => Latest != null && Current != null && Latest > Current;
    }

    /// <summary>
    /// The launcher updates itself from https://day8.steelhullstudio.nl/downloads/launcher/latest.json:
    /// download next to the running file, check SHA-256, swap (Linux: rename over the running file;
    /// Windows: move the running exe aside first, which Windows allows), then restart.
    /// If the folder is not writable the player gets the download link instead.
    /// </summary>
    public static class SelfUpdate
    {
        public const string ManifestUrl = "https://day8.steelhullstudio.nl/downloads/launcher/latest.json";
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };

        /// <summary>"app" (window) or "cli".</summary>
        public static string Rid => (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "win" : "linux") + "-x64";

        public static string ExePath => Environment.ProcessPath;

        public static Version CurrentVersion() => typeof(SelfUpdate).Assembly.GetName().Version is Version v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(0, 0, 0);

        /// <summary>Removes the file left by a Windows update (the old exe that was moved aside).</summary>
        public static void CleanupOld()
        {
            try { var old = ExePath + ".old"; if (File.Exists(old)) File.Delete(old); } catch { }
        }

        /// <summary>stable or development; null = the player's setting.</summary>
        public static async Task<UpdateInfo> CheckAsync(string kind, Version current = null, string channel = null)
        {
            channel ??= SettingsChannel();
            var json = await Http.GetStringAsync(ManifestUrl).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            // latest.json: the top level is the stable release; "channels" holds one entry per channel.
            var root = doc.RootElement;
            if (root.TryGetProperty("channels", out var chs) && chs.TryGetProperty(channel, out var ch)) root = ch;
            var latest = Version.Parse(root.GetProperty("version").GetString());
            var entry = root.GetProperty("files").GetProperty($"{kind}-{Rid}");
            var file = entry.GetProperty("file").GetString();
            return new UpdateInfo
            {
                Current = current ?? CurrentVersion(), Latest = latest, File = file,
                Url = new Uri(new Uri(ManifestUrl), file).ToString(), Sha256 = entry.GetProperty("sha256").GetString(),
            };
        }

        public static string NormalizeChannel(string c) => string.Equals((c ?? "").Trim(), "development", StringComparison.OrdinalIgnoreCase) ? "development" : "stable";

        private static string SettingsChannel()
        {
            try { return NormalizeChannel(LauncherSettings.Load()?.UpdateChannel); } catch { return "stable"; }
        }

        /// <summary>Downloads and installs the update over the running launcher. Returns null on success, else a reason.</summary>
        public static async Task<string> ApplyAsync(UpdateInfo u, Action<double> progress = null)
        {
            var exe = ExePath;
            if (string.IsNullOrEmpty(exe) || exe.EndsWith("dotnet") || exe.EndsWith("dotnet.exe"))
                return "running from source (dotnet run); nothing to update";
            var dir = Path.GetDirectoryName(exe);
            var direct = Elevation.CanWrite(exe);
            var updDir = Path.Combine(Day8Profile.DataDir(), "update");
            Directory.CreateDirectory(updDir);
            var tmp = direct ? Path.Combine(dir, "." + Path.GetFileName(exe) + ".update") : Path.Combine(updDir, Path.GetFileName(exe));
            try
            {
                using (var resp = await Http.GetAsync(u.Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    var total = resp.Content.Headers.ContentLength ?? 0;
                    using var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
                    using var dst = File.Create(tmp);
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    var buf = new byte[256 * 1024]; long done = 0; int n;
                    while ((n = await src.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) > 0)
                    {
                        await dst.WriteAsync(buf, 0, n).ConfigureAwait(false);
                        hash.AppendData(buf, 0, n); done += n;
                        if (total > 0) progress?.Invoke((double)done / total);
                    }
                    if (Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant() != u.Sha256)
                        throw new IOException("the download is damaged (checksum mismatch)");
                }
                if (!direct)
                {
                    if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) { TryDelete(tmp); return Elevation.Explain(exe, "Updating the launcher here"); }
                    NeedsElevation = true;
                    PendingFile = tmp;
                    return Elevation.Explain(exe, "Updating the launcher in this folder");
                }
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    var old = exe + ".old";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(exe, old);
                    File.Move(tmp, exe);
                }
                else
                {
                    File.SetUnixFileMode(tmp, (UnixFileMode)0b111_101_101); // rwxr-xr-x
                    File.Move(tmp, exe, true); // the running copy keeps its old inode
                }
                return null;
            }
            catch (UnauthorizedAccessException) { TryDelete(tmp); return $"no permission to replace {exe}; download {u.Url} yourself"; }
            catch (Exception e) { TryDelete(tmp); return e.Message; }
        }

        /// <summary>Set when ApplyAsync stopped because the launcher's folder needs administrator rights (Windows).</summary>
        public static bool NeedsElevation { get; private set; }
        private static string PendingFile;

        /// <summary>Windows: installs the downloaded update with one administrator prompt. Null on success.</summary>
        public static string ApplyElevated()
        {
            if (PendingFile == null) return "no downloaded update";
            var err = Elevation.RunElevated("--install-update", PendingFile, ExePath);
            if (err == null) NeedsElevation = false;
            return err;
        }

        public static void Restart(string[] args)
        {
            var psi = new ProcessStartInfo(ExePath) { UseShellExecute = false };
            foreach (var a in args) psi.ArgumentList.Add(a);
            Process.Start(psi);
        }

        private static void TryDelete(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }
    }
}
