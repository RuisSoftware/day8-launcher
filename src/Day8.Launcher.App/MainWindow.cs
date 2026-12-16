using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Day8.Launcher.App
{
    /// <summary>
    /// The Day8 Launcher window: server browser, server details with Play, direct connect,
    /// play without a server, and settings. Built in code (no XAML) to keep it small.
    /// </summary>
    public sealed class MainWindow : Window
    {
        private static readonly IBrush Bg = Brush.Parse("#130f0c");
        private static readonly IBrush Panel = Brush.Parse("#1a1512");
        private static readonly IBrush Line = Brush.Parse("#2a231e");
        private static readonly IBrush Muted = Brush.Parse("#a89c90");
        private static readonly IBrush Fg = Brush.Parse("#f5ebe2");
        private static readonly IBrush Accent = Brush.Parse("#e3561a");
        private static readonly IBrush Good = Brush.Parse("#8fcf3c");
        private static readonly IBrush Warn = Brush.Parse("#f0a46a");
        // DAY8 Minimal Dark (day8-core branding/day8.css): Space Grotesk for headings, Inter for the rest.
        public static readonly FontFamily Heading = new FontFamily("avares://Day8Launcher/Assets/Fonts#Space Grotesk");

        private readonly LauncherSettings _settings = LauncherSettings.Load();
        private GameInstall _game;
        private List<Day8Server> _servers = new List<Day8Server>();
        private Day8Server _selected;
        private bool _busy;

        private readonly TextBlock _setupStatus = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
        private readonly Button _updateButton = new Button { IsVisible = false };
        private bool _updateChecked;
        private readonly TextBox _search = new TextBox { Watermark = "Search servers, tags, language…", Width = 280 };
        private readonly ListBox _list = new ListBox { Background = Brushes.Transparent };
        private readonly TextBlock _listInfo = new TextBlock { Foreground = Muted, FontSize = 12, Margin = new Thickness(4, 6) };
        private readonly StackPanel _details = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 12, 0) };
        private readonly ContentControl _playSlot = new ContentControl();
        private TextBlock _filesText = new TextBlock();
        private ProgressBar _filesBar = new ProgressBar();
        private readonly TextBox _direct = new TextBox { Watermark = "IP:port, e.g. 203.0.113.10:26900", Width = 260 };
        private readonly TextBlock _status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 520, Foreground = Muted };
        private readonly ProgressBar _progress = new ProgressBar { IsIndeterminate = true, Width = 140, IsVisible = false, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _startAnyway = new Button { Content = "Start anyway", IsVisible = false };
        private readonly ContentControl _main = new ContentControl();
        private Control _browserView, _settingsView;
        private readonly List<Button> _playButtons = new List<Button>();
        private string _pendingAfterWarning;

        public new bool Loaded { get; private set; }

        public MainWindow()
        {
            Title = "Day8 Launcher";
            Width = 1120; Height = 700; MinWidth = 860; MinHeight = 560;
            Background = Bg;
            try
            {
                using var s = typeof(MainWindow).Assembly.GetManifestResourceStream("day8.png");
                if (s != null) Icon = new WindowIcon(s);
            }
            catch { }

            _browserView = BuildBrowser();
            _settingsView = new Border();
            _main.Content = _browserView;

            var root = new DockPanel();
            var top = BuildTopBar(); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
            var bottom = BuildBottomBar(); DockPanel.SetDock(bottom, Dock.Bottom); root.Children.Add(bottom);
            root.Children.Add(_main);
            Content = root;

            _search.TextChanged += (_, __) => FillList();
            _list.SelectionChanged += (_, __) => { _selected = _list.SelectedItem as Day8Server; ShowDetails(); };
            _startAnyway.Click += async (_, __) => { _startAnyway.IsVisible = false; await Launch(_pendingAfterWarning, force: true, server: _selected?.Address == _pendingAfterWarning ? _selected : null); };
            Opened += async (_, __) => { LauncherLog.Write("window opened"); await Refresh(); };
            Dispatcher.UIThread.UnhandledException += (_, e) => { LauncherLog.Write("UI error: " + e.Exception); SetStatus("Something went wrong: " + e.Exception.Message + " (see launcher.log)", warn: true); e.Handled = true; };
            if (!IsVisible) Dispatcher.UIThread.Post(async () => await Refresh());
            ShowDetails();
        }

        // ---------------------------------------------------------------- layout

        private Control BuildTopBar()
        {
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            Control wordmark = null;
            try
            {
                using var ws = typeof(MainWindow).Assembly.GetManifestResourceStream("day8-wordmark.png");
                if (ws != null) wordmark = new Image { Source = new Avalonia.Media.Imaging.Bitmap(ws), Height = 44, Stretch = Stretch.Uniform };
            }
            catch { }
            if (wordmark != null) brand.Children.Add(wordmark);
            else
            {
                brand.Children.Add(new TextBlock { Text = "Day", FontSize = 30, FontWeight = FontWeight.Bold, Foreground = Fg });
                brand.Children.Add(new TextBlock { Text = "8", FontSize = 30, FontWeight = FontWeight.Bold, Foreground = Accent });
            }
            brand.Children.Add(new TextBlock { Text = "  Launcher", FontSize = 16, Foreground = Muted, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 5) });

            var refresh = new Button { Content = "Refresh" };
            refresh.Click += async (_, __) => await Refresh();
            var settings = new Button { Content = "Settings" };
            settings.Click += (_, __) => { if (_main.Content == _settingsView) ShowBrowser(); else ShowSettings(); };

            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _updateButton.Click += (_, __) =>
            {
                // A fresh start runs the update window, which installs the new version before anything else.
                SelfUpdate.Restart(Environment.GetCommandLineArgs().Skip(1).ToArray());
                Environment.Exit(0);
            };
            right.Children.Add(_updateButton); right.Children.Add(_setupStatus); right.Children.Add(refresh); right.Children.Add(settings);

            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            g.Children.Add(brand);
            Grid.SetColumn(right, 1); g.Children.Add(right);
            return new Border { Child = g, Padding = new Thickness(20, 12), BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1) };
        }

        private Control BuildBrowser()
        {
            _list.ItemTemplate = new FuncDataTemplate<Day8Server>((s, _) => ServerRow(s), supportsRecycling: false);

            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 8) };
            head.Children.Add(new TextBlock { Text = "Servers", FontSize = 20, FontWeight = FontWeight.SemiBold, FontFamily = Heading, Foreground = Fg, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(_search, 1); head.Children.Add(_search);

            var colHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,90,70"), Margin = new Thickness(12, 0, 12, 4) };
            colHead.Children.Add(Small("NAME"));
            var p = Small("PLAYERS"); Grid.SetColumn(p, 1); colHead.Children.Add(p);
            var pi = Small("PING"); Grid.SetColumn(pi, 2); colHead.Children.Add(pi);

            var left = new DockPanel { Margin = new Thickness(20, 16, 10, 12) };
            DockPanel.SetDock(head, Dock.Top); left.Children.Add(head);
            DockPanel.SetDock(colHead, Dock.Top); left.Children.Add(colHead);
            DockPanel.SetDock(_listInfo, Dock.Bottom); left.Children.Add(_listInfo);
            left.Children.Add(new Border { Child = _list, Background = Panel, CornerRadius = new CornerRadius(2), BorderBrush = Line, BorderThickness = new Thickness(1) });

            var rightDock = new DockPanel();
            DockPanel.SetDock(_playSlot, Dock.Bottom);
            rightDock.Children.Add(_playSlot);
            rightDock.Children.Add(new ScrollViewer { Content = _details });
            var right = new Border
            {
                Child = rightDock,
                Background = Panel, CornerRadius = new CornerRadius(2), BorderBrush = Line, BorderThickness = new Thickness(1),
                Padding = new Thickness(18), Margin = new Thickness(10, 16, 20, 12),
            };

            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,400") };
            g.Children.Add(left);
            Grid.SetColumn(right, 1); g.Children.Add(right);
            return g;
        }

        private Control BuildBottomBar()
        {
            var connect = new Button { Content = "Connect" };
            connect.Click += async (_, __) => await Launch(_direct.Text?.Trim(), false);
            var alone = new Button { Content = "Play without server" };
            alone.Click += async (_, __) => await Launch("", false);
            _playButtons.Add(connect); _playButtons.Add(alone);

            var leftSide = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            leftSide.Children.Add(new TextBlock { Text = "Direct connect", Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
            leftSide.Children.Add(_direct); leftSide.Children.Add(connect);
            leftSide.Children.Add(new Border { Width = 1, Background = Line, Margin = new Thickness(8, 4) });
            leftSide.Children.Add(alone);

            var rightSide = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
            rightSide.Children.Add(_progress); rightSide.Children.Add(_status); rightSide.Children.Add(_startAnyway);

            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            g.Children.Add(leftSide);
            Grid.SetColumn(rightSide, 1); g.Children.Add(rightSide);
            if (_settings.RecentDirect.Count > 0) _direct.Text = _settings.RecentDirect[0];
            return new Border { Child = g, Padding = new Thickness(20, 10), BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0) };
        }

        private Control ServerRow(Day8Server s)
        {
            if (s == null) return new TextBlock();
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,90,70"), Margin = new Thickness(2, 4) };
            var name = new StackPanel();
            name.Children.Add(new TextBlock { Text = s.Name, FontWeight = FontWeight.SemiBold, Foreground = Fg, TextTrimming = TextTrimming.CharacterEllipsis });
            var sub = string.Join("  ·  ", new[] { string.Join(", ", s.Tags ?? new List<string>()), s.Locale, s.World }.Where(x => !string.IsNullOrEmpty(x)));
            name.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis });
            g.Children.Add(name);
            var players = new TextBlock { Text = $"{s.Players}/{s.MaxPlayers}", Foreground = Fg, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(players, 1); g.Children.Add(players);
            var ping = new TextBlock { Text = s.PingMs.HasValue ? $"{s.PingMs} ms" : "–", VerticalAlignment = VerticalAlignment.Center,
                                       Foreground = !s.PingMs.HasValue ? Muted : s.PingMs < 80 ? Good : s.PingMs < 160 ? Fg : Warn };
            Grid.SetColumn(ping, 2); g.Children.Add(ping);
            return g;
        }

        private void ShowDetails()
        {
            _details.Children.Clear();
            _playSlot.Content = null;
            _playButtons.RemoveAll(b => b.Tag as string == "play");
            var s = _selected;
            if (s == null)
            {
                _details.Children.Add(new TextBlock { Text = "Pick a server", FontSize = 20, FontWeight = FontWeight.SemiBold, FontFamily = Heading, Foreground = Fg });
                _details.Children.Add(new TextBlock { Text = "Day8 servers run sandboxed Lua resources: roleplay, jobs, minigames. The launcher installs what a server needs and starts 7 Days to Die for you.", TextWrapping = TextWrapping.Wrap, Foreground = Muted });
                return;
            }
            _details.Children.Add(new TextBlock { Text = s.Name, FontSize = 22, FontWeight = FontWeight.Bold, FontFamily = Heading, Foreground = Fg, TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(s.Description))
                _details.Children.Add(new TextBlock { Text = s.Description, TextWrapping = TextWrapping.Wrap, Foreground = Muted });

            var facts = new Grid { ColumnDefinitions = new ColumnDefinitions("110,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto") };
            void Fact(int row, string k, string v)
            {
                var a = new TextBlock { Text = k, Foreground = Muted, Margin = new Thickness(0, 2) }; Grid.SetRow(a, row); facts.Children.Add(a);
                var b = new TextBlock { Text = v, Foreground = Fg, Margin = new Thickness(0, 2), TextWrapping = TextWrapping.Wrap }; Grid.SetRow(b, row); Grid.SetColumn(b, 1); facts.Children.Add(b);
            }
            Fact(0, "Players", $"{s.Players} / {s.MaxPlayers}");
            Fact(1, "Ping", s.PingMs.HasValue ? $"{s.PingMs} ms" : "no answer");
            Fact(2, "Address", s.Address);
            Fact(3, "World", s.World);
            var vc = _game?.GameExe != null ? GameVersion.Check(_game, s.GameVersion) : null;
            Fact(4, "Game", s.GameVersion + (vc == null || !vc.Known ? "" : vc.Match ? "  ✓ same as yours" : ""));
            Fact(5, "Day8", s.Day8Version);
            _details.Children.Add(facts);

            if (vc != null && vc.Known && !vc.Match) _details.Children.Add(VersionBox(vc));
            if (s.Tags?.Count > 0) _details.Children.Add(Chips(s.Tags, Line));
            var filesIndex = _details.Children.Count;
            _details.Children.Add(new TextBlock { Text = "RESOURCES", FontSize = 11, Foreground = Muted, Margin = new Thickness(0, 6, 0, 0) });
            _details.Children.Add(s.Resources?.Count > 0 ? Chips(s.Resources, Brush.Parse("#2a1d16")) : new TextBlock { Text = "none listed", Foreground = Muted });

            var own = Day8Profile.PlayerMods(_game).Where(m => !Day8Profile.AlwaysFromGame.Contains(m)).ToList();
            var modsText = !_settings.Day8ModsOnly || !Day8Profile.Supported
                ? $"All mods in your game folder load ({own.Count + 1}).{(Day8Profile.Supported ? "" : " The Day8-only profile comes to Windows later.")}"
                : $"Day8 mods only: 0_TFP_Harmony, Day8Core{(string.IsNullOrEmpty(s.ContentUrl) ? "" : " + this server's mods")}{(own.Count > 0 ? $". Your {own.Count} own mod(s) stay off for this server and are not changed." : ".")}";
            _details.Children.Add(new TextBlock { Text = "MODS", FontSize = 11, Foreground = Muted, Margin = new Thickness(0, 6, 0, 0) });
            _details.Children.Add(new TextBlock { Text = modsText, TextWrapping = TextWrapping.Wrap, Foreground = Fg, FontSize = 12 });

            // Server files (T2.4): what this server needs, downloaded before the game starts.
            // New controls each time: a control can only sit in one panel.
            _filesText = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Muted, FontSize = 12 };
            _filesBar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 6, IsVisible = false };
            var cached = File.Exists(Path.Combine(ContentSync.ServerDir(s.Id ?? s.Address), "manifest.json"));
            _filesText.Text = string.IsNullOrEmpty(s.ContentUrl)
                ? "This server needs no extra downloads."
                : $"This server uses mods and files ({ContentSync.FormatSize(s.ContentSize)}). " +
                  (cached ? "Checked again when you press Play; only changes are downloaded." : "They are downloaded when you press Play (first time only), into a cache shared by all servers.");
            _filesBar.IsVisible = false;
            var content = new Border
            {
                Background = Brush.Parse("#17120f"), BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(2), Padding = new Thickness(12),
                Child = new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = "Server files", FontWeight = FontWeight.SemiBold, Foreground = Fg },
                        _filesText,
                        _filesBar,
                    },
                },
            };
            _details.Children.Insert(filesIndex, content);

            var play = new Button
            {
                Content = "PLAY", Tag = "play", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center,
                FontSize = 20, FontWeight = FontWeight.Bold, FontFamily = Heading, Padding = new Thickness(0, 14), CornerRadius = new CornerRadius(2), Background = Accent, Foreground = Brushes.White, Margin = new Thickness(0, 8, 0, 0),
                IsEnabled = !_busy,
            };
            play.Click += async (_, __) => await Launch(s.Address, false, s);
            _playButtons.Add(play);
            _playSlot.Content = play;
        }

        /// <summary>Orange box with a one-click (confirmed) switch of the game's Steam branch.</summary>
        private Control VersionBox(VersionCheck vc)
        {
            var text = new TextBlock { Text = $"{vc.Message} Joining needs the same version.", TextWrapping = TextWrapping.Wrap, Foreground = Fg, FontSize = 12 };
            var bar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 6, IsVisible = false };
            var btn = new Button { Content = $"Switch my game to {vc.Needed.Description.Replace(" Stable", "")}", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
            var confirm = false;
            btn.Click += async (_, __) =>
            {
                if (!confirm)
                {
                    confirm = true;
                    btn.Content = "Steam closes, switches the game and downloads it. Click again to go on";
                    return;
                }
                btn.IsEnabled = false; bar.IsVisible = true; SetBusy(true);
                var err = await GameVersion.SwitchAsync(_game, vc.Needed, (t, f) => Dispatcher.UIThread.Post(() => { text.Text = t; bar.Value = f; SetStatus(t, busyIndicator: f < 1); }));
                SetBusy(false);
                if (err == null) { text.Text = $"Done: your game is now {vc.Needed.Description}."; SetStatus("Game switched. Press Play."); await Refresh(); return; }
                text.Text = $"Automatic switch failed ({err}). In Steam: right-click 7 Days to Die → Properties → Betas → choose '{vc.Needed.Name}'. Steam opens the game page for you.";
                SetStatus("Switch the game in Steam (see the server panel).", warn: true);
                GameVersion.OpenSteamGamePage(_game);
                btn.IsEnabled = true; confirm = false; btn.Content = $"Try again: switch to {vc.Needed.Name}";
            };
            return new Border
            {
                Background = Brush.Parse("#3a2a14"), BorderBrush = Warn, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(2), Padding = new Thickness(12),
                Child = new StackPanel { Spacing = 8, Children = { new TextBlock { Text = "Different game version", FontWeight = FontWeight.SemiBold, Foreground = Warn }, text, bar, btn } },
            };
        }

        private static Control Chips(IEnumerable<string> items, IBrush bg)
        {
            var w = new WrapPanel();
            foreach (var t in items)
                w.Children.Add(new Border { Background = bg, CornerRadius = new CornerRadius(2), Padding = new Thickness(9, 3), Margin = new Thickness(0, 0, 6, 6),
                                            Child = new TextBlock { Text = t, FontSize = 12, Foreground = Fg } });
            return w;
        }

        private static TextBlock Small(string t) => new TextBlock { Text = t, FontSize = 11, Foreground = Muted };

        // ---------------------------------------------------------------- settings

        public void ShowBrowser() => _main.Content = _browserView;

        public void ShowSettings()
        {
            _settingsView = BuildSettings();
            _main.Content = _settingsView;
        }

        private Control BuildSettings()
        {
            var g = _game ?? new GameInstall();
            var steam = new TextBox { Text = _settings.SteamRootOverride ?? "", Watermark = g.SteamRoot ?? "not found" };
            var gameDir = new TextBox { Text = _settings.GameDirOverride ?? "", Watermark = g.GameDir ?? "not found" };
            var master = new TextBox { Text = _settings.MasterUrl ?? ServerList.DefaultUrl };
            var proton = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            var protons = SteamLocator.ListProtons(g.SteamRoot);
            proton.Items.Add($"Same as Steam ({g.ProtonName ?? "auto"})");
            foreach (var (name, _) in protons) proton.Items.Add(name);
            var current = protons.FindIndex(p => p.path == _settings.ProtonOverride);
            proton.SelectedIndex = current >= 0 ? current + 1 : 0;

            var form = new StackPanel { Spacing = 8, MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(24, 18) };
            form.Children.Add(new TextBlock { Text = "Settings", FontSize = 22, FontWeight = FontWeight.Bold, FontFamily = Heading, Foreground = Fg });
            form.Children.Add(new TextBlock { Text = "Leave a field empty to use what the launcher found (shown greyed out).", Foreground = Muted });
            void Row(string label, Control c, string found)
            {
                form.Children.Add(new TextBlock { Text = label, Foreground = Fg, Margin = new Thickness(0, 10, 0, 0) });
                form.Children.Add(c);
                if (found != null) form.Children.Add(new TextBlock { Text = found, Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            }
            Row("Steam folder", steam, $"Found: {g.SteamRoot ?? "nothing"}  ·  Steam is {(g.SteamRunning ? "running" : "not running")}");
            Row("7 Days to Die folder", gameDir, $"Found: {g.GameDir ?? "nothing"}{(g.BuildId != null ? $"  ·  build {g.BuildId}" : "")}");
            if (!GameInstall.IsWindows) Row("Proton (Linux)", proton, $"In use: {g.ProtonPath ?? "not found"}");
            Row("Server list address", master, null);
            var day8Only = new CheckBox { Content = "Day8 mods only (recommended): start with 0_TFP_Harmony + Day8Core; your own mods stay off and untouched", IsChecked = _settings.Day8ModsOnly, IsEnabled = Day8Profile.Supported };
            form.Children.Add(day8Only);
            var devChannel = new CheckBox { Content = "Development updates: get new launcher builds before they are released (less tested)", IsChecked = SelfUpdate.NormalizeChannel(_settings.UpdateChannel) == "development" };
            form.Children.Add(devChannel);
            var own = Day8Profile.PlayerMods(g);
            form.Children.Add(new TextBlock { Text = own.Count == 0 ? "No mods in your game folder." : "Mods in your game folder: " + string.Join(", ", own), Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap });

            var save = new Button { Content = "Save", Background = Accent, Foreground = Brushes.White };
            save.Click += async (_, __) =>
            {
                _settings.SteamRootOverride = string.IsNullOrWhiteSpace(steam.Text) ? null : steam.Text.Trim();
                _settings.GameDirOverride = string.IsNullOrWhiteSpace(gameDir.Text) ? null : gameDir.Text.Trim();
                _settings.MasterUrl = string.IsNullOrWhiteSpace(master.Text) ? ServerList.DefaultUrl : master.Text.Trim();
                _settings.ProtonOverride = proton.SelectedIndex > 0 ? protons[proton.SelectedIndex - 1].path : null;
                _settings.Day8ModsOnly = day8Only.IsChecked == true;
                _settings.UpdateChannel = devChannel.IsChecked == true ? "development" : "stable";
                _settings.Save();
                ShowBrowser();
                await Refresh();
            };
            var back = new Button { Content = "Back" };
            back.Click += (_, __) => ShowBrowser();
            var logs = new Button { Content = "Open log folder" };
            logs.Click += (_, __) => OpenFolder(GameStarter.LogDir());
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 16, 0, 0) };
            buttons.Children.Add(save); buttons.Children.Add(back); buttons.Children.Add(logs);
            form.Children.Add(buttons);

            form.Children.Add(new TextBlock { Text = "About", FontSize = 16, FontWeight = FontWeight.SemiBold, FontFamily = Heading, Foreground = Fg, Margin = new Thickness(0, 24, 0, 0) });
            form.Children.Add(new TextBlock
            {
                Text = $"Day8 Launcher {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)} by Steel Hull Studio (GPL-3.0-or-later). Settings file: {LauncherSettings.FilePath()}\n" +
                       "Built with Avalonia (MIT), SkiaSharp and HarfBuzzSharp (MIT), .NET (MIT), the Inter and Space Grotesk typefaces (SIL Open Font License 1.1).\n" +
                       "7 Days to Die is a trademark of The Fun Pimps; Day8 is not affiliated with The Fun Pimps or Valve.",
                Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap,
            });
            var nuiExe = NuiPackage.NewestInstalled();
            var nuiVer = nuiExe != null ? Path.GetFileName(Path.GetDirectoryName(nuiExe)) : null;
            form.Children.Add(new TextBlock
            {
                Text = nuiVer == null
                    ? "Day8 NUI (the HTML engine for server screens) is not installed; it is downloaded when a server needs it."
                    : $"Day8 NUI {nuiVer} (the HTML engine for server screens, in {Path.GetDirectoryName(nuiExe)}) contains the Chromium Embedded Framework (BSD licence), " +
                      "Chromium and its third-party components (their notices are in Chromium-CREDITS.html), CefSharp (BSD licence) and the .NET runtime (MIT). The licence texts are in its licenses folder.",
                Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap,
            });
            if (nuiVer != null)
            {
                var lic = new Button { Content = "Open the Day8 NUI licences" };
                lic.Click += (_, __) => OpenFolder(NuiPackage.LicensesDir(nuiVer));
                form.Children.Add(lic);
            }
            return new ScrollViewer { Content = form };
        }

        private static void OpenFolder(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo(GameInstall.IsWindows ? "explorer" : "xdg-open", dir) { UseShellExecute = false });
            }
            catch { }
        }

        // ---------------------------------------------------------------- data

        private async Task Refresh()
        {
            SetStatus("Looking for Steam and 7 Days to Die…", busyIndicator: true);
            _game = await Task.Run(() => _settings.Detect());
            LauncherLog.Write($"detect: steam={_game.SteamRoot} running={_game.SteamRunning} game={_game.GameDir} problems={string.Join(" | ", _game.Problems)}");
            if (_game.Ready) { _setupStatus.Text = "● Ready to play"; _setupStatus.Foreground = Good; }
            else { _setupStatus.Text = "● " + (_game.Problems.FirstOrDefault() ?? "Not ready"); _setupStatus.Foreground = Warn; }

            SetStatus("Loading the server list…", busyIndicator: true);
            try
            {
                var list = await ServerList.FetchAsync(_settings.MasterUrl);
                _servers = list;
                FillList();
                await ServerList.PingAll(list);
                FillList();
                SetStatus(_game.Ready ? "Ready." : string.Join(" ", _game.Problems), busyIndicator: false, warn: !_game.Ready);
            }
            catch (Exception e)
            {
                SetStatus("The server list could not be loaded: " + e.Message, busyIndicator: false, warn: true);
            }
            Loaded = true;
            if (!_updateChecked) { _updateChecked = true; _ = CheckForUpdate(); }
        }

        /// <summary>
        /// The update window installed the newest launcher at start. While the launcher stays open, look again every
        /// 30 minutes; a newer version shows a restart button (the update window installs it on the restart).
        /// </summary>
        private async Task CheckForUpdate()
        {
            while (true)
            {
                try
                {
                    var u = await SelfUpdate.CheckAsync("app");
                    if (u.Available && !SelfUpdate.KnownBroken(u))
                    {
                        _updateButton.Content = $"Restart to update to {u.Latest}";
                        _updateButton.IsEnabled = true; _updateButton.IsVisible = true;
                        _updateButton.Background = Accent; _updateButton.Foreground = Brushes.White;
                        return;
                    }
                }
                catch { /* offline: try again later */ }
                await Task.Delay(TimeSpan.FromMinutes(30));
            }
        }

        private void FillList()
        {
            var q = (_search.Text ?? "").Trim().ToLowerInvariant();
            var shown = _servers.Where(s => q.Length == 0 ||
                    (s.Name ?? "").ToLowerInvariant().Contains(q) || (s.Description ?? "").ToLowerInvariant().Contains(q) ||
                    (s.Locale ?? "").ToLowerInvariant().Contains(q) || (s.Tags ?? new List<string>()).Any(t => t.ToLowerInvariant().Contains(q)))
                .OrderByDescending(s => s.Players).ThenBy(s => s.PingMs ?? 9999).ToList();
            var keep = _selected?.Id ?? _settings.LastServerId;
            _list.ItemsSource = shown;
            _list.SelectedItem = shown.FirstOrDefault(s => s.Id == keep) ?? shown.FirstOrDefault();
            _listInfo.Text = _servers.Count == 0 ? "No Day8 servers online right now." : $"{shown.Count} of {_servers.Count} server(s)";
        }

        // ---------------------------------------------------------------- launching

        private async Task Launch(string address, bool force, Day8Server server = null)
        {
            if (_busy) return;
            string ip = null; int port = 0;
            if (!string.IsNullOrEmpty(address))
            {
                var parts = address.Split(':');
                if (parts.Length != 2 || !int.TryParse(parts[1], out port) || port < 1 || port > 65535 || parts[0].Length == 0)
                { SetStatus("Use IP:port, for example 203.0.113.10:26900", warn: true); return; }
                ip = parts[0];
            }
            _game = await Task.Run(() => _settings.Detect());
            if (!_game.Ready) { SetStatus(string.Join(" ", _game.Problems), warn: true); return; }
            if (server != null && !force)
            {
                var vc = GameVersion.Check(_game, server.GameVersion);
                if (vc.Known && !vc.Match) { SetStatus("Your game version differs from the server's: switch it in the server panel first.", warn: true); return; }
            }
            if (!force && GameStarter.AlreadyRunning())
            {
                _pendingAfterWarning = address;
                SetStatus("7 Days to Die is already running. Close it first: two copies break each other.", warn: true);
                _startAnyway.IsVisible = true;
                return;
            }

            if (_selected != null && address == _selected.Address) _settings.LastServerId = _selected.Id;
            else if (!string.IsNullOrEmpty(address)) _settings.RememberDirect(address);
            try { _settings.Save(); } catch { }

            SetBusy(true);
            SetStatus(ip == null ? "Starting 7 Days to Die…" : $"Starting 7 Days to Die and connecting to {address}…", busyIndicator: true);
            // The list may be hours old: the server can have restarted with another Day8Core or new files since.
            if (server != null && !string.IsNullOrEmpty(server.Id))
            {
                try
                {
                    var fresh = (await ServerList.FetchAsync(_settings.MasterUrl)).FirstOrDefault(x => x.Id == server.Id);
                    if (fresh != null) server = fresh;
                }
                catch (Exception e) { LauncherLog.Write("join: could not refresh the server entry (" + e.Message + "); using the listed one"); }
                LauncherLog.Write($"join {server.Id} {server.Name}: Day8Core {server.Day8Version ?? "?"} ({server.Channel ?? "?"}), files {server.ContentHash ?? "-"}");
            }
            try
            {
                var start = _game;
                string loadscreen = null;
                var extraArgs = server?.UiArgs() ?? new List<string>();
                if (_settings.Day8ModsOnly && Day8Profile.Supported)
                {
                    var (coreDir, ver) = await Day8Profile.EnsureDay8Core(t => Dispatcher.UIThread.Post(() => SetStatus(t, busyIndicator: true)), server?.Day8Version, server?.Channel);
                    var modDirs = new List<string>();
                    loadscreen = null;
                    if (server != null && !string.IsNullOrEmpty(server.ContentUrl))
                    {
                        _filesBar.IsVisible = true; _filesBar.Value = 0;
                        _filesText.Text = "Checking the server's files…";
                        SetStatus("Checking the server's files…", busyIndicator: true);
                        var lastUi = DateTime.MinValue;
                        var sync = await ContentSync.SyncAsync(server, p =>
                        {
                            if ((DateTime.UtcNow - lastUi).TotalMilliseconds < 200 && p.DoneFiles < p.TotalFiles) return;
                            lastUi = DateTime.UtcNow;
                            var text = p.DownloadBytes == 0 ? "Checking the server's files…"
                                : $"Downloading server files: {ContentSync.FormatSize(p.DoneBytes)} of {ContentSync.FormatSize(p.TotalBytes)} ({p.DoneFiles}/{p.TotalFiles} files)";
                            var frac = p.Fraction;
                            Dispatcher.UIThread.Post(() => { _filesBar.Value = frac; _filesText.Text = text; SetStatus(text, busyIndicator: true); });
                        });
                        modDirs = sync.ModDirs;
                        loadscreen = sync.Loadscreen ?? GameStarter.FindLoadscreen(sync.ResourceDirs);
                        extraArgs.AddRange(sync.GameArgs());
                        _filesBar.Value = 1;
                        _filesText.Text = $"Up to date: {sync.Packs} pack(s), {ContentSync.FormatSize(sync.TotalBytes)}" +
                                          (sync.DownloadedBytes > 0 ? $" ({ContentSync.FormatSize(sync.DownloadedBytes)} downloaded now)." : ".");
                        if (NuiPackage.Needed(sync.ResourceDirs))
                        {
                            var nui = await EnsureNui();
                            if (nui != null) extraArgs.Add(NuiPackage.GameArg(nui));
                        }
                    }
                    start = await Task.Run(() => Day8Profile.Prepare(_game, coreDir, modDirs, out _));
                }
                var r = await Task.Run(() => GameStarter.StartDetached(start, ip, port, null, server?.Name, false, loadscreen, extraArgs));
                await GameStarter.WaitForGame(r, 90, s => Dispatcher.UIThread.Post(() => SetStatus($"Waiting for 7 Days to Die… {s + 1} s", busyIndicator: true)));
                if (r.GameRunning)
                    SetStatus(ip == null ? "7 Days to Die is running. You can close the launcher." : "7 Days to Die is running and connects by itself. You can close the launcher.");
                else
                    SetStatus($"{r.Problem}. Details: {r.LogPath}", warn: true);
            }
            catch (Exception e) { SetStatus("Could not start the game: " + e.Message, warn: true); }
            finally { SetBusy(false); }
        }

        /// <summary>
        /// The server has HTML pages (a ui_page): make sure Day8 NUI is installed. The first time the player sees the
        /// size and chooses Download or Join without; the download shows progress, can be stopped (it resumes next time)
        /// and the player then joins without pages. Returns Day8Nui.exe, or null to join without pages.
        /// </summary>
        private async Task<string> EnsureNui()
        {
            NuiPackage.Info info;
            try { info = await NuiPackage.CheckAsync(_settings.UpdateChannel); }
            catch { return NuiPackage.NewestInstalled(); }   // offline: what is already here
            if (info == null) return NuiPackage.NewestInstalled();
            var have = NuiPackage.Installed(info);
            if (have != null) return have;

            var left = NuiPackage.Remaining(info);
            var text = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Fg, FontSize = 12,
                Text = $"This server shows its own screens (HUD, menus, character creator) with Day8 NUI, the HTML engine. " +
                       $"Download: {ContentSync.FormatSize(left)}{(left < info.Size ? $" left of {ContentSync.FormatSize(info.Size)}" : "")}, " +
                       $"{ContentSync.FormatSize(info.Unpacked)} on disk, once for all servers." };
            var bar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 6, IsVisible = left < info.Size, Value = info.Size > 0 ? 1 - (double)left / info.Size : 0 };
            var download = new Button { Content = left < info.Size ? "Continue download" : "Download", Background = Accent, Foreground = Brushes.White };
            var skip = new Button { Content = "Join without" };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { download, skip } };
            var box = new Border
            {
                Background = Brush.Parse("#17120f"), BorderBrush = Accent, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(2), Padding = new Thickness(12),
                Child = new StackPanel { Spacing = 6, Children = { new TextBlock { Text = "Day8 NUI", FontWeight = FontWeight.SemiBold, Foreground = Fg }, text, bar, buttons } },
            };
            _details.Children.Insert(0, box);
            try
            {
                var choice = new TaskCompletionSource<bool>();
                download.Click += (_, __) => choice.TrySetResult(true);
                skip.Click += (_, __) => choice.TrySetResult(false);
                SetStatus("This server has HTML screens: download Day8 NUI or join without.");
                if (!await choice.Task) { SetStatus("Joining without Day8 NUI: this server's HTML screens will not show."); return null; }

                using var cts = new System.Threading.CancellationTokenSource();
                skip.Content = "Stop and join without";
                skip.Click += (_, __) => cts.Cancel();
                download.IsVisible = false; bar.IsVisible = true;
                var lastUi = DateTime.MinValue;
                try
                {
                    var exe = await NuiPackage.EnsureAsync(info, p =>
                    {
                        var frac = p.Fraction; var t = $"Downloading Day8 NUI {info.Version}: {ContentSync.FormatSize(p.Done)} of {ContentSync.FormatSize(p.Total)}";
                        Dispatcher.UIThread.Post(() => { bar.Value = frac; text.Text = t; SetStatus(t, busyIndicator: true); });
                    }, cts.Token);
                    return exe;
                }
                catch (OperationCanceledException)
                {
                    SetStatus("Day8 NUI stopped (it continues next time); joining without HTML screens.");
                    return null;
                }
                catch (Exception e)
                {
                    SetStatus("Day8 NUI could not be downloaded (" + e.Message + "); joining without HTML screens.", warn: true);
                    return NuiPackage.NewestInstalled();
                }
            }
            finally { _details.Children.Remove(box); }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            foreach (var b in _playButtons) b.IsEnabled = !busy;
        }

        private void SetStatus(string text, bool busyIndicator = false, bool warn = false)
        {
            _status.Text = text;
            ToolTip.SetTip(_status, text);
            _status.Foreground = warn ? Warn : Muted;
            _progress.IsVisible = busyIndicator;
            if (!warn) _startAnyway.IsVisible = false;
        }
    }
}
