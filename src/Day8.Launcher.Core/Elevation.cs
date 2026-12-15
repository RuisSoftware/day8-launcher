using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Day8.Launcher
{
    /// <summary>
    /// Administrator rights, only when a folder the player chose needs them, and only for that one action.
    /// The launcher itself always runs as a normal user. On Windows the single action runs in a second copy
    /// of the launcher started with "runas" (the normal Windows permission prompt, which the player can refuse).
    /// On Linux Day8 never uses sudo: it explains what to change instead.
    /// </summary>
    public static class Elevation
    {
        /// <summary>Can this process write into the folder (or the file's folder)?</summary>
        public static bool CanWrite(string path)
        {
            try
            {
                var dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
                var probe = Path.Combine(dir, ".day8-write-test-" + Environment.ProcessId);
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        public static string Explain(string path, string what) => GameInstall.IsWindows
            ? $"{what} needs administrator rights, because '{Path.GetDirectoryName(path)}' is a protected Windows folder. " +
              "Allow it once in the Windows prompt, or move the files to a normal folder (for example your Documents or Games folder) to never need it again."
            : $"{what} is not possible: your user cannot write to '{Path.GetDirectoryName(path)}'. Day8 never uses sudo; move the files to a folder you own (for example ~/.local/bin) or fix the folder's owner.";

        /// <summary>Windows: runs this launcher elevated with the given arguments and waits. Returns null on success, else why not.</summary>
        public static string RunElevated(params string[] args)
        {
            if (!GameInstall.IsWindows) return "administrator rights are only requested on Windows";
            try
            {
                var psi = new ProcessStartInfo(Environment.ProcessPath)
                {
                    UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
                    Arguments = string.Join(" ", args.Select(a => "\"" + a.Replace("\"", "\\\"") + "\"")),
                };
                using var p = Process.Start(psi);
                p.WaitForExit();
                return p.ExitCode == 0 ? null : $"the action with administrator rights failed (code {p.ExitCode})";
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return "you declined the administrator prompt"; }
            catch (Exception e) { return e.Message; }
        }

        /// <summary>
        /// Handles the single elevated actions when the launcher was started with one of them.
        /// Returns an exit code, or null when the arguments are a normal start.
        /// </summary>
        public static int? HandleElevatedAction(string[] args)
        {
            if (args.Length == 3 && args[0] == "--install-update")
            {
                // args[1] = downloaded new launcher (already SHA-256 checked), args[2] = the file to replace
                try
                {
                    var staged = args[2] + ".update";
                    File.Copy(args[1], staged, true);
                    SelfUpdate.Swap(staged, args[2]);   // keeps the running version as <exe>.previous
                    return 0;
                }
                catch { return 1; }
            }
            if (args.Length == 2 && args[0] == "--rollback-update")
            {
                // args[1] = the launcher file; puts <file>.previous back after a new version did not start
                try
                {
                    var target = args[1];
                    if (!File.Exists(target + ".previous")) return 1;
                    if (File.Exists(target)) File.Delete(target);
                    File.Move(target + ".previous", target);
                    return 0;
                }
                catch { return 1; }
            }
            if (args.Length == 3 && args[0] == "--set-beta")
            {
                // args[1] = appmanifest_251570.acf, args[2] = branch name (Steam is closed by the caller)
                try
                {
                    var text = File.ReadAllText(args[1]);
                    File.WriteAllText(args[1] + $".day8-backup-{DateTime.Now:yyyyMMdd-HHmmss}", text);
                    File.WriteAllText(args[1], GameVersion.SetBetaKey(text, args[2]));
                    return 0;
                }
                catch { return 1; }
            }
            return null;
        }
    }
}
