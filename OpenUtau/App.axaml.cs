// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : App.axaml.cs
// Version      : 1.4
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau/App.axaml.cs
// Description  : Application entry point and global resource manager with single-pass non-blocking theme and culture initialization.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using OpenUtau.App.Views;
using OpenUtau.Colors;
using Serilog;

namespace OpenUtau.App {
    public class App : Application {
        public override void Initialize() {
            Log.Information("Initializing application.");
            AvaloniaXamlLoader.Load(this);
            InitializeCulture();
            InitializeTheme();
            InitializeUiScale();
            Log.Information("Initialized application.");
        }

        public override void OnFrameworkInitializationCompleted() {
            Log.Information("Framework initialization completed.");
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
                desktop.MainWindow = new SplashWindow();
            }
            base.OnFrameworkInitializationCompleted();
            UiFontManager.Apply();
        }

        public void InitializeCulture() {
            Log.Information("Initializing culture.");
            string sysLang = CultureInfo.InstalledUICulture.Name;
            string prefLang = Core.Util.Preferences.Default.Language;
            var languages = GetLanguages();

            if (languages.ContainsKey(prefLang)) {
                SetLanguage(prefLang, languages);
            } else if (languages.ContainsKey(sysLang)) {
                SetLanguage(sysLang, languages);
                Core.Util.Preferences.Default.Language = sysLang;
                _ = Core.Util.Preferences.SaveAsync();
            } else {
                SetLanguage("en-US", languages);
            }

            // Force using InvariantCulture to prevent issues caused by culture dependent string conversion, especially for floating point numbers.
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;
            UiFontManager.Apply();
            Log.Information("Initialized culture.");
        }

        public static Dictionary<string, IResourceProvider> GetLanguages() {
            if (Current == null) return new Dictionary<string, IResourceProvider>();

            var result = new Dictionary<string, IResourceProvider>();
            // [DELTA SYNTH] Optimized dictionary lookup
            foreach (var key in Current.Resources.Keys.OfType<string>()) {
                if (key.StartsWith("strings-") &&
                    Current.Resources.TryGetResource(key, ThemeVariant.Default, out var res) &&
                    res is IResourceProvider rp) {
                    result[key.Substring(8)] = rp; // "strings-".Length == 8
                }
            }
            return result;
        }

        // [DELTA SYNTH] Overload to pass pre-fetched languages and avoid double-fetching
        public static void SetLanguage(string language, Dictionary<string, IResourceProvider>? languages = null) {
            if (Current == null) return;
            languages ??= GetLanguages();

            // Bulk removal to reduce UI layout invalidation checks
            var merged = Current.Resources.MergedDictionaries;
            for (int i = merged.Count - 1; i >= 0; i--) {
                if (languages.Values.Contains(merged[i])) {
                    merged.RemoveAt(i);
                }
            }

            // Always add English as base fallback
            if (language != "en-US" && languages.TryGetValue("en-US", out var baseRes)) {
                merged.Add(baseRes);
            }

            // Add the selected language
            if (languages.TryGetValue(language, out var selectedRes)) {
                merged.Add(selectedRes);
            }
        }

        static void InitializeTheme() {
            Log.Information("Initializing theme.");

            // [DELTA SYNTH] Apply built-in initial theme immediately, then load package themes asynchronously.
            _ = LoadOudepPackagesAsync();
            SetTheme();

            // [DELTA SYNTH] Fire-and-forget package theme loading to prevent UI thread blocking.
            _ = Task.Run(async () => {
                try {
                    await OudepLoaderRegistry.LoadAllAsync();
                    Avalonia.Threading.Dispatcher.UIThread.Post(SetTheme);
                } catch (Exception e) {
                    Log.Error(e, "Failed to load themes from packages.");
                }
            });
            Log.Information("Initialized theme.");
        }

        private static async Task LoadOudepPackagesAsync() {
            try {
                await OudepLoaderRegistry.LoadAllAsync();
                Avalonia.Threading.Dispatcher.UIThread.Post(SetTheme);
            } catch (Exception e) {
                Log.Error(e, "Failed to load themes from packages.");
            }
        }

        public static async void ReloadPackages() {
            try {
                await OudepLoaderRegistry.LoadAllAsync();
            } catch (Exception e) {
                Log.Error(e, "Failed to load themes from packages.");
            }
            SetTheme();
        }

        public static void SetTheme() {
            if (Current == null) return;

            string prefTheme = Core.Util.Preferences.Default.ThemeName;

            if (prefTheme == BuiltInThemeLoader.LightThemeName) {
                ApplyTheme((IResourceDictionary)Current.Resources["themes-light"]!);
                Current.RequestedThemeVariant = ThemeVariant.Light;
                Current.Resources["ThemeTransparencyLevelHint"] = CustomTheme.ParseTransparency("Transparent");
            } else if (prefTheme == BuiltInThemeLoader.DarkThemeName) {
                ApplyTheme((IResourceDictionary)Current.Resources["themes-dark"]!);
                Current.RequestedThemeVariant = ThemeVariant.Dark;
                Current.Resources["ThemeTransparencyLevelHint"] = CustomTheme.ParseTransparency("Transparent");
            } else {
                if (BuiltInThemeLoader.TryCreateThemeByName(prefTheme, out var builtInTheme)) {
                    ThemeApplicator.Apply(builtInTheme);
                    Current.RequestedThemeVariant = builtInTheme.IsDarkMode ? ThemeVariant.Dark : ThemeVariant.Light;
                } else {
                    ApplyTheme((IResourceDictionary)Current.Resources["themes-custom"]!);
                    CustomTheme.ApplyTheme(prefTheme);
                }
            }

            ThemeManager.LoadTheme();
        }

        private static void ApplyTheme(IResourceDictionary resDict) {
            var res = Current?.Resources;
            if (res == null) return;

            foreach (var item in resDict) {
                res[item.Key] = item.Value;
            }
        }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Window, object> scaledWindows = new();

        public static void InitializeUiScale() {
            SetUiScale(Core.Util.Preferences.Default.UiScale);
            Window.WindowOpenedEvent.AddClassHandler<Window>((window, args) => {
                if (window is Views.MainWindow || window is Views.PianoRollDetachedWindow) return;
                if (scaledWindows.TryGetValue(window, out _)) return;
                scaledWindows.Add(window, new object());
                double scale = Core.Util.Preferences.Default.UiScale;
                if (Math.Abs(scale - 1.0) < 0.001) return;
                var screen = window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary;
                double maxWidth = screen != null ? (screen.WorkingArea.Width / screen.Scaling) * 0.95 : double.PositiveInfinity;
                double maxHeight = screen != null ? (screen.WorkingArea.Height / screen.Scaling) * 0.95 : double.PositiveInfinity;
                double targetWidth = !double.IsNaN(window.Width) ? window.Width : window.MinWidth;
                if ((window.SizeToContent == SizeToContent.Manual || window.SizeToContent == SizeToContent.Height) && targetWidth > 0 && !double.IsInfinity(targetWidth)) {
                    if (window.MinWidth > 0 && !double.IsInfinity(window.MinWidth)) window.MinWidth = Math.Min(window.MinWidth * scale, maxWidth);
                    window.Width = Math.Min(targetWidth * scale, maxWidth);
                }
                double targetHeight = !double.IsNaN(window.Height) ? window.Height : window.MinHeight;
                if ((window.SizeToContent == SizeToContent.Manual || window.SizeToContent == SizeToContent.Width) && targetHeight > 0 && !double.IsInfinity(targetHeight)) {
                    if (window.MinHeight > 0 && !double.IsInfinity(window.MinHeight)) window.MinHeight = Math.Min(window.MinHeight * scale, maxHeight);
                    window.Height = Math.Min(targetHeight * scale, maxHeight);
                }
            });
        }

        public static void SetUiScale(double scale) {
            scale = Math.Clamp(scale, 0.75, 2.0);
            if (Current != null) Current.Resources["UiScale"] = scale;
        }
    }
}
