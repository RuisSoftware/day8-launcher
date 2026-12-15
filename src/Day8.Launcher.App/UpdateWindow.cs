using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Day8.Launcher;

namespace Day8.Launcher.App
{
    /// <summary>
    /// The first thing the launcher shows: it checks for a newer launcher on the player's channel and installs it
    /// before the main window opens, so every player always runs the newest launcher. There is no skip.
    /// Offline: the player can try again, or start this version (joining servers needs the internet anyway).
    /// A new version that does not start is rolled back (see SelfUpdate), never a broken launcher.
    /// </summary>
    public sealed class UpdateWindow : Window
    {
        // DAY8 Minimal Dark (branding/day8.css)
        private static readonly IBrush Bg = Brush.Parse("#130f0c");
        private static readonly IBrush Fg = Brush.Parse("#f5ebe2");
        private static readonly IBrush Muted = Brush.Parse("#a89c90");
        private static readonly IBrush Orange = Brush.Parse("#e3561a");
        private static readonly IBrush Line = Brush.Parse("#2a231e");
        private static readonly IBrush Warn = Brush.Parse("#f0a46a");

        private readonly string[] _args;
        private readonly TextBlock _title = new TextBlock { FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, FontFamily = MainWindow.Heading };
        private readonly TextBlock _detail = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, MinHeight = 36 };
        private readonly ProgressBar _bar = new ProgressBar { Height = 4, MinHeight = 4, Minimum = 0, Maximum = 1, CornerRadius = new CornerRadius(0) };
        private readonly StackPanel _buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        private readonly TextBlock _version = new TextBlock { FontSize = 11, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
        private bool _done;

        public UpdateWindow(string[] args)
        {
            _args = args ?? Array.Empty<string>();
            Title = "Day8 Launcher";
            Width = 520; Height = 300; CanResize = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Bg;
            try
            {
                using var s = typeof(UpdateWindow).Assembly.GetManifestResourceStream("day8.png");
                if (s != null) Icon = new WindowIcon(s);
            }
            catch { }

            Control brand = new TextBlock { Text = "DAY8", FontSize = 30, FontWeight = FontWeight.Bold, Foreground = Fg };
            try
            {
                using var ws = typeof(UpdateWindow).Assembly.GetManifestResourceStream("day8-wordmark.png");
                if (ws != null) brand = new Image { Source = new Avalonia.Media.Imaging.Bitmap(ws), Height = 46, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
            }
            catch { }

            _title.Foreground = Fg; _detail.Foreground = Muted;
            _bar.Foreground = Orange; _bar.Background = Line;
            _version.Text = $"Launcher {SelfUpdate.CurrentVersion()} · {Channel()} channel";

            var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            footer.Children.Add(_version);
            Grid.SetColumn(_buttons, 1); footer.Children.Add(_buttons);

            var stack = new StackPanel { Spacing = 14, Margin = new Thickness(32, 28, 32, 24) };
            stack.Children.Add(brand);
            stack.Children.Add(new Border { Height = 1, Background = Line, Margin = new Thickness(0, 4, 0, 4) });
            stack.Children.Add(_title);
            stack.Children.Add(_bar);
            stack.Children.Add(_detail);
            var root = new DockPanel();
            DockPanel.SetDock(footer, Dock.Bottom);
            footer.Margin = new Thickness(32, 0, 32, 20);
            root.Children.Add(footer);
            root.Children.Add(stack);
            Content = new Border { BorderBrush = Orange, BorderThickness = new Thickness(0, 3, 0, 0), Child = root };

            Opened += async (_, __) => await Start();
        }

        private static string Channel()
        {
            try { return SelfUpdate.NormalizeChannel(LauncherSettings.Load()?.UpdateChannel); } catch { return "stable"; }
        }

        private void Show(string title, string detail, double? progress = null, bool warn = false)
        {
            _title.Text = title;
            _title.Foreground = warn ? Warn : Fg;
            _detail.Text = detail ?? "";
            _bar.IsVisible = progress.HasValue || !warn;
            _bar.IsIndeterminate = !progress.HasValue;
            if (progress.HasValue) _bar.Value = progress.Value;
            _buttons.Children.Clear();
        }

        private Button AddButton(string text, bool primary, Action click)
        {
            var b = new Button { Content = text, Padding = new Thickness(16, 8), CornerRadius = new CornerRadius(2) };
            if (primary) { b.Background = Orange; b.Foreground = Brushes.White; }
            b.Click += (_, __) => click();
            _buttons.Children.Add(b);
            return b;
        }

        private async Task Start()
        {
#if DAY8_TEST_BROKEN_START
            // Test build only (scripts: -p:DefineConstants=DAY8_TEST_BROKEN_START): a release that dies at start, to test the rollback.
            if (Array.IndexOf(_args, SelfUpdate.UpdatedArg) >= 0) Environment.Exit(7);
#endif
            if (SelfUpdate.ConfirmStarted(_args) != null)
            {
                LauncherLog.Write($"started after an update, now {SelfUpdate.CurrentVersion()}");
                // The old version exits as soon as it sees the confirmation; then its file can go.
                _ = Task.Run(async () => { for (int i = 0; i < 10; i++) { await Task.Delay(2000); SelfUpdate.CleanupOld(); } });
            }
            else SelfUpdate.CleanupOld();
            if (!TakeUpdateLock())
            {
                // Started twice (a double click): the other window does the update and opens the launcher.
                LauncherLog.Write("another launcher is checking for updates; this one closes");
                Show("Day8 Launcher is already starting", "Another launcher window is checking for updates. This one closes.");
                await Task.Delay(2500);
                Close();
                return;
            }
            await Check();
        }

        // One launcher at a time runs the update check (it is released when the main window opens, or with the process).
        private static Mutex _updateLock;
        private static bool TakeUpdateLock()
        {
            try { _updateLock ??= new Mutex(false, "Day8Launcher.Update"); return _updateLock.WaitOne(0); }
            catch (AbandonedMutexException) { return true; }   // the previous holder exited (after handing over)
            catch { return true; }                              // no named mutexes here: just carry on
        }

        private static void ReleaseUpdateLock()
        {
            try { _updateLock?.ReleaseMutex(); } catch { }
        }

        private async Task Check()
        {
            if (SelfUpdate.RunningFromSource) { OpenMain(); return; }
            Show("Checking for updates…", "Day8 always runs the newest launcher.");
            UpdateInfo u;
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                u = await SelfUpdate.CheckAsync("app", ct: cts.Token);
            }
            catch (Exception e)
            {
                LauncherLog.Write("update check failed: " + e.Message);
                Show("Can't reach the Day8 update server", "Check your internet connection and try again. You can start this version offline, but joining Day8 servers needs the internet.", warn: true);
                AddButton("Start offline", false, OpenMain);
                AddButton("Try again", true, () => _ = Check());
                return;
            }
            if (!u.Available) { OpenMain(); return; }
            if (SelfUpdate.KnownBroken(u))
            {
                LauncherLog.Write($"update {u.Latest} did not start here before; staying on {u.Current}");
                Show($"Staying on {u.Current}", $"Launcher {u.Latest} did not start on this computer last time and was rolled back. You get the next fixed version automatically.", warn: true);
                AddButton("Continue", true, OpenMain);
                return;
            }
            await Install(u);
        }

        private async Task Install(UpdateInfo u)
        {
            LauncherLog.Write($"updating {u.Current} -> {u.Latest}");
            Show($"Updating to {u.Latest}", "Downloading…", 0);
            var err = await SelfUpdate.DownloadAsync(u, f => Dispatcher.UIThread.Post(() =>
            {
                _bar.IsIndeterminate = false; _bar.Value = f;
                _detail.Text = $"Downloading… {f:P0}";
            }));
            if (err != null && SelfUpdate.NeedsElevation)
            {
                Show($"Updating to {u.Latest}", err, warn: true);
                AddButton("Install (asks for permission)", true, () =>
                {
                    var e2 = SelfUpdate.ApplyElevated();
                    if (e2 != null) { ShowInstallError(u, e2); return; }
                    // Installed with administrator rights; start the new version right away.
                    SelfUpdate.Restart(_args);
                    Environment.Exit(0);
                });
                return;
            }
            if (err != null) { ShowInstallError(u, err); return; }
            await HandOver(u);
        }

        private void ShowInstallError(UpdateInfo u, string err)
        {
            LauncherLog.Write("update failed: " + err);
            Show($"The update to {u.Latest} could not be installed", err + ". Your launcher was not changed.", warn: true);
            AddButton("Close", false, () => Close());
            AddButton("Try again", true, () => _ = Check());
        }

        private async Task HandOver(UpdateInfo u)
        {
            Show($"Installing Day8 Launcher {u.Latest}…", "The launcher restarts in a moment.");
            // The new version installs itself once this copy has closed, and puts this version back if it does not start.
            if (await SelfUpdate.HandOverAsync(u, m => LauncherLog.Write("update: " + m)))
            {
                LauncherLog.Write($"handing over to {u.Latest}; this copy closes");
                Environment.Exit(0);
            }
            LauncherLog.Write($"update to {u.Latest} could not start; staying on {u.Current}");
            Show($"Staying on {u.Current}", $"Launcher {u.Latest} could not start on this computer, so nothing was changed. You get the next fixed version automatically.", warn: true);
            AddButton("Continue", true, OpenMain);
        }

        private void OpenMain()
        {
            if (_done) return;
            _done = true;
            ReleaseUpdateLock();
            var main = new MainWindow();
            if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime d)
                d.MainWindow = main;
            main.Show();
            Close();
        }
    }
}
