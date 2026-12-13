using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Day8.Launcher
{
    /// <summary>
    /// Starts 7 Days to Die without EasyAntiCheat and connects it to a server.
    /// Windows: the game exe directly (Steam must run; steam_appid.txt in the game folder ties it to Steam).
    /// Linux: the same Windows build through the Proton version Steam uses for the game.
    /// </summary>
    public static class GameStarter
    {
        public static List<string> GameArguments(string ip, int port, string userDataFolder = null)
        {
            var a = new List<string> { $"-ConnectToServerIP={ip}", $"-ConnectToServerPort={port}" };
            if (!string.IsNullOrEmpty(userDataFolder)) a.Add($"-UserDataFolder={userDataFolder}");
            return a;
        }

        public static ProcessStartInfo Build(GameInstall g, string ip, int port, string userDataFolder = null)
        {
            if (g.GameExe == null) throw new InvalidOperationException("7 Days to Die was not found");
            var args = GameArguments(ip, port, userDataFolder);
            ProcessStartInfo psi;
            if (GameInstall.IsWindows)
            {
                psi = new ProcessStartInfo(g.GameExe);
            }
            else
            {
                if (g.ProtonPath == null) throw new InvalidOperationException("Proton was not found");
                psi = new ProcessStartInfo(g.ProtonPath);
                psi.ArgumentList.Add("run");
                psi.ArgumentList.Add(g.GameExe);
                psi.Environment["STEAM_COMPAT_DATA_PATH"] = g.CompatDataPath;
                psi.Environment["STEAM_COMPAT_CLIENT_INSTALL_PATH"] = g.SteamRoot;
            }
            foreach (var a in args) psi.ArgumentList.Add(a);
            psi.WorkingDirectory = g.GameDir;
            psi.Environment["SteamAppId"] = SteamLocator.AppId;
            psi.Environment["SteamGameId"] = SteamLocator.AppId;
            psi.UseShellExecute = false;
            return psi;
        }

        public static string Describe(ProcessStartInfo psi)
        {
            var parts = new List<string> { Quote(psi.FileName) };
            foreach (var a in psi.ArgumentList) parts.Add(Quote(a));
            return string.Join(" ", parts);
        }

        private static string Quote(string s) => s.Contains(' ') ? $"\"{s}\"" : s;

        public static Process Start(GameInstall g, string ip, int port, string userDataFolder = null) =>
            Process.Start(Build(g, ip, port, userDataFolder));
    }
}
