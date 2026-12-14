using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using Day8.Launcher;

namespace Day8.Launcher.App
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (Elevation.HandleElevatedAction(args) is int code) return code;  // single action with admin rights
            LauncherLog.Start("Day8Launcher");
            AppDomain.CurrentDomain.UnhandledException += (_, e) => LauncherLog.Fatal("unhandled", e.ExceptionObject as Exception ?? new Exception("unknown error"));
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) => { LauncherLog.Write("unobserved task error: " + e.Exception); e.SetObserved(); };
            try
            {
                var shot = Array.IndexOf(args, "--screenshot");
                if (shot >= 0 && shot + 1 < args.Length) return Screenshot(args[shot + 1], args.Contains("--settings"));
                BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
                LauncherLog.Write("closed normally");
                return 0;
            }
            catch (Exception e)
            {
                LauncherLog.Fatal("start-up", e);
                return 1;
            }
        }

        // GPU first, then software rendering, so an old or broken graphics driver never stops the launcher.
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace()
                .With(new Win32PlatformOptions { RenderingMode = new[] { Win32RenderingMode.AngleEgl, Win32RenderingMode.Wgl, Win32RenderingMode.Software } })
                .With(new X11PlatformOptions { RenderingMode = new[] { X11RenderingMode.Glx, X11RenderingMode.Egl, X11RenderingMode.Software } });

        /// <summary>Renders the window off-screen to a PNG (for docs and checks), without opening anything on the desktop.</summary>
        private static int Screenshot(string path, bool settings)
        {
            AppBuilder.Configure<App>().UseSkia().WithInterFont()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                .SetupWithoutStarting();
            var w = new MainWindow();
            w.Show();
            var until = DateTime.UtcNow.AddSeconds(12);
            while (!w.Loaded && DateTime.UtcNow < until) { Dispatcher.UIThread.RunJobs(); Task.Delay(50).Wait(); }
            if (settings) w.ShowSettings();
            for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
            var frame = w.CaptureRenderedFrame();
            frame?.Save(path);
            Console.WriteLine(frame != null ? $"saved {path}" : "no frame");
            return frame != null ? 0 : 1;
        }
    }

    public sealed class App : Application
    {
        public override void Initialize()
        {
            var theme = new Avalonia.Themes.Fluent.FluentTheme();
            theme.Palettes[Avalonia.Styling.ThemeVariant.Dark] = new Avalonia.Themes.Fluent.ColorPaletteResources
            {
                Accent = Avalonia.Media.Color.Parse("#a8321f"),
                RegionColor = Avalonia.Media.Color.Parse("#141210"),
            };
            Styles.Add(theme);
            RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime d)
                d.MainWindow = new MainWindow();
            base.OnFrameworkInitializationCompleted();
        }
    }
}
