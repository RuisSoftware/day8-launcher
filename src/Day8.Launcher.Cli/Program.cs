using System;
using System.Linq;
using System.Threading.Tasks;
using Day8.Launcher;

// day8-launcher: command-line version of the Day8 Launcher core (the window version builds on the same core).
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var cmd = args.Length > 0 ? args[0] : "help";
        try
        {
            switch (cmd)
            {
                case "info": return Info();
                case "selftest-start": return SelfTestStart(args.Skip(1).FirstOrDefault());
                case "list": return await List(args.Contains("--no-ping"));
                case "join": return await Join(args.Skip(1).FirstOrDefault(a => !a.StartsWith("--")), args.Contains("--dry-run"), args.Contains("--force"), args.Contains("--all-mods"));
                default:
                    Console.WriteLine("day8-launcher info               what was found: Steam, 7 Days to Die, Proton\n" +
                                      "day8-launcher list               Day8 servers with ping and players\n" +
                                      "day8-launcher join <id|ip:port>  start 7 Days to Die (no EAC) and connect  [--dry-run] [--force] [--all-mods]");
                    return cmd == "help" ? 0 : 2;
            }
        }
        catch (Exception e) { Console.Error.WriteLine("error: " + e.Message); return 1; }
    }

    private static int Info()
    {
        var g = SteamLocator.Find();
        Console.WriteLine($"Steam:          {g.SteamRoot ?? "not found"}  ({(g.SteamRunning ? "running" : "not running")})");
        Console.WriteLine($"7 Days to Die:  {g.GameDir ?? "not found"}  (build {g.BuildId ?? "?"})");
        if (!GameInstall.IsWindows) Console.WriteLine($"Proton:         {g.ProtonPath ?? "not found"}  (Steam setting: {g.ProtonName})");
        foreach (var p in g.Problems) Console.WriteLine("problem:        " + p);
        Console.WriteLine(g.Ready ? "Ready to play." : "Not ready yet.");
        return g.Ready ? 0 : 1;
    }

    private static async Task<int> List(bool noPing)
    {
        var servers = await ServerList.FetchAsync();
        if (!noPing) await ServerList.PingAll(servers);
        if (servers.Count == 0) { Console.WriteLine("No Day8 servers online right now."); return 0; }
        Console.WriteLine($"{"ID",-14}{"NAME",-34}{"PLAYERS",-9}{"PING",-7}{"LANG",-7}TAGS");
        foreach (var s in servers.OrderByDescending(s => s.Players))
            Console.WriteLine($"{s.Id,-14}{Trim(s.Name, 33),-34}{s.Players + "/" + s.MaxPlayers,-9}{(s.PingMs?.ToString() ?? "-"),-7}{s.Locale,-7}{string.Join(", ", s.Tags)}");
        return 0;
    }

    private static async Task<int> Join(string target, bool dryRun, bool force, bool allMods)
    {
        if (string.IsNullOrEmpty(target)) throw new Exception("which server? use an id from 'list' or ip:port");
        string ip; int port;
        if (target.Contains(':'))
        {
            var parts = target.Split(':'); ip = parts[0]; port = int.Parse(parts[1]);
        }
        else
        {
            var s = (await ServerList.FetchAsync()).FirstOrDefault(x => x.Id == target) ?? throw new Exception($"no server with id {target}");
            ip = s.Ip; port = s.Port;
            Console.WriteLine($"Joining {s.Name} ({s.Address}), resources: {string.Join(", ", s.Resources)}");
        }
        var g = SteamLocator.Find();
        foreach (var p in g.Problems) Console.WriteLine("problem: " + p);
        if (!allMods && Day8Profile.Supported && g.GameExe != null)
        {
            var (coreDir, ver) = await Day8Profile.EnsureDay8Core(Console.WriteLine);
            g = Day8Profile.Prepare(g, coreDir, null, out var active);
            Console.WriteLine($"Day8 mod profile: {string.Join(", ", active)} (Day8Core {ver}); your own mods stay off. Use --all-mods to load them.");
        }
        var (file, cmdArgs, _) = GameStarter.Command(g, ip, port);
        Console.WriteLine((dryRun ? "Would run: " : "Starting: ") + GameStarter.Describe(file, cmdArgs));
        if (dryRun) return 0;
        if (!g.Ready) throw new Exception("not ready to start the game (see problems above)");
        if (GameStarter.AlreadyRunning() && !force)
            throw new Exception("7 Days to Die is already running (or still starting). Close it first, or add --force.");

        var r = GameStarter.StartDetached(g, ip, port);
        Console.WriteLine($"Started (pid {r.Pid}), log: {r.LogPath}");
        Console.Write("Waiting for 7 Days to Die");
        await GameStarter.WaitForGame(r, 60, _ => Console.Write("."));
        Console.WriteLine();
        if (r.GameRunning)
        {
            Console.WriteLine("7 Days to Die is running and will connect to the server by itself. You can close this window.");
            return 0;
        }
        Console.WriteLine("Problem: " + r.Problem);
        Console.WriteLine("Last lines of the log:");
        foreach (var l in r.LogTail) Console.WriteLine("  " + l);
        return 1;
    }

    /// <summary>
    /// Developer check of the detached start without running the game: starts the given fake "proton"
    /// script exactly like the game would be started, then exits. Check afterwards that it still runs.
    /// </summary>
    private static int SelfTestStart(string fakeProton)
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "day8-selftest");
        System.IO.Directory.CreateDirectory(dir);
        var exe = System.IO.Path.Combine(dir, "7DaysToDie.exe");
        System.IO.File.WriteAllText(exe, "");
        var g = new GameInstall { SteamRoot = "/tmp", GameDir = dir, GameExe = exe, CompatDataPath = dir, ProtonPath = fakeProton, SteamRunning = true };
        var r = GameStarter.StartDetached(g, "127.0.0.1", 26900);
        Console.WriteLine($"started via {r.Method}, pid {r.Pid}, log {r.LogPath}");
        return r.Pid > 0 ? 0 : 1;
    }

    private static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n - 1) + "…";
}
