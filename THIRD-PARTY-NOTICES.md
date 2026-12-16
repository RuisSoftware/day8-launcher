# Third-party software

The Day8 Launcher (GPL-3.0-or-later) builds on these open-source components. They are included in the
self-contained release files and keep their own licenses.

| Component | License | Source |
|---|---|---|
| .NET runtime and libraries | MIT | https://github.com/dotnet/runtime |
| Microsoft.Win32.Registry | MIT | https://github.com/dotnet/runtime |
| Avalonia (Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent, Avalonia.Headless) | MIT | https://github.com/AvaloniaUI/Avalonia |
| Avalonia.Fonts.Inter, with the Inter typeface | MIT (package), SIL Open Font License 1.1 (font) | https://github.com/AvaloniaUI/Avalonia, https://github.com/rsms/inter |
| Space Grotesk typeface (headings; `src/Day8.Launcher.App/Assets/Fonts`) | SIL Open Font License 1.1 (`OFL-SpaceGrotesk.txt` next to it) | https://github.com/floriankarsten/space-grotesk |
| SkiaSharp and HarfBuzzSharp (used by Avalonia) | MIT | https://github.com/mono/SkiaSharp |

## Day8 NUI (separate download)

When a server has HTML screens, the launcher downloads Day8 NUI, the HTML engine, once into its data folder (`nui/<version>/`). It is not part of the launcher files. It contains the components below, and their licence texts are in its `licenses` folder. Settings → About opens that folder.

| Component | License | Source |
|---|---|---|
| Chromium Embedded Framework (CEF) | BSD 3-Clause | https://bitbucket.org/chromiumembedded/cef |
| Chromium and its third-party components | BSD 3-Clause and others, listed in `Chromium-CREDITS.html` | https://www.chromium.org |
| CefSharp | BSD 3-Clause | https://github.com/cefsharp/CefSharp |
| .NET runtime | MIT | https://github.com/dotnet/runtime |

7 Days to Die is a trademark of The Fun Pimps. Day8 is not affiliated with or endorsed by
The Fun Pimps or Valve.
