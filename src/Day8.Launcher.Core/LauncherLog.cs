using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Day8.Launcher
{
    /// <summary>
    /// launcher.log in the Day8 data folder (Windows: %LOCALAPPDATA%\Day8\logs, Linux: ~/.local/share/day8/logs),
    /// plus a visible message for fatal errors: a window app has no console, so without this a crash at
    /// start-up would just look like "nothing happens".
    /// </summary>
    public static class LauncherLog
    {
        public static string FilePath => Path.Combine(GameStarter.LogDir(), "launcher.log");

        public static void Write(string line)
        {
            try
            {
                Directory.CreateDirectory(GameStarter.LogDir());
                var f = FilePath;
                if (File.Exists(f) && new FileInfo(f).Length > 2 * 1024 * 1024) File.Delete(f);
                File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch { }
        }

        public static void Start(string app)
        {
            Write($"===== {app} {SelfUpdate.CurrentVersion()} on {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture}), .NET {Environment.Version}");
            Write($"exe: {Environment.ProcessPath}");
        }

        /// <summary>Logs a fatal error and shows it (Windows message box; stderr elsewhere).</summary>
        public static void Fatal(string where, Exception e)
        {
            Write($"FATAL in {where}: {e}");
            var text = $"Day8 Launcher could not start.\n\n{e.GetType().Name}: {e.Message}\n\nDetails are in:\n{FilePath}\n\nPlease send that file to the server owner or post it on the Day8 forum.";
            try
            {
                if (OperatingSystem.IsWindows()) MessageBoxW(IntPtr.Zero, text, "Day8 Launcher", 0x10);
                else Console.Error.WriteLine(text);
            }
            catch { }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
    }
}
