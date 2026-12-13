// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : CustomTheme.axaml.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau/Colors/CustomTheme.axaml.cs
// Description  : Custom YAML theme loader guarded with FileSystemSafety to prevent dehydrated cloud-placeholder freezes on startup.
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using OpenUtau.Core;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Colors;

public class CustomTheme {
    public static Dictionary<string, string> Themes = [];
    static HashSet<string> LocalThemes = [];
    static HashSet<string> PackageThemes = [];
    public static ThemeYaml Default;

    public static bool IsPackageTheme(string themeName) => PackageThemes.Contains(themeName);

    public static void MarkPackageTheme(string themeName) => PackageThemes.Add(themeName);

    internal static void ClearPackageThemes() {
        foreach (var key in PackageThemes) Themes.Remove(key);
        PackageThemes.Clear();
    }

    static CustomTheme() {
        Default = BuiltInThemeLoader.CreateFromBuiltIn("Light", "Custom YAML");
        ListThemes();
    }

    public static void Load(string themeName) {
        if (!string.IsNullOrEmpty(themeName)
            && Themes.TryGetValue(themeName, out var themePath)
            && FileSystemSafety.IsReadableLocalFile(themePath)) {
            Default = ThemeYaml.LoadFromFile(themePath);
            return;
        }

        Preferences.Default.ThemeName = "Light";
        Default = BuiltInThemeLoader.CreateFromBuiltIn("Light", "Custom YAML");
    }

    public static void ListThemes() {
        foreach (var key in LocalThemes) Themes.Remove(key);
        LocalThemes.Clear();
        try {
            Directory.CreateDirectory(PathManager.Inst.ThemesPath);
            foreach (var item in Directory.EnumerateFiles(PathManager.Inst.ThemesPath, "*.yaml", new EnumerationOptions { IgnoreInaccessible = true })) {
                if (!FileSystemSafety.IsReadableLocalFile(item)) {
                    Log.Warning("[CustomTheme] Skipped dehydrated cloud-placeholder theme file: {Path}. Suggested action: Pin the Themes folder locally in OneDrive.", item);
                    continue;
                }
                try {
                    string baseName = Yaml.DefaultDeserializer.Deserialize<ThemeYaml>(File.ReadAllText(item, Encoding.UTF8)).Name;
                    string resolvedName = baseName;
                    int dupIter = 1;
                    while (Themes.ContainsKey(resolvedName)) {
                        resolvedName = $"{baseName} ({dupIter})";
                        dupIter++;
                    }
                    Themes.Add(resolvedName, item);
                    LocalThemes.Add(resolvedName);
                } catch (Exception exception) {
                    Log.Error(exception, "[CustomTheme] Action failed: Could not parse theme yaml {Path}. Suggested action: Check YAML syntax.", item);
                }
            }
        } catch (Exception ex) {
            Log.Warning(ex, "[CustomTheme] Action failed: Could not enumerate Themes directory. Suggested action: Built-in themes remain active.");
        }
    }

    private static readonly IReadOnlyList<WindowTransparencyLevel> NoneHint = new[] { WindowTransparencyLevel.None };
    private static readonly IReadOnlyList<WindowTransparencyLevel> TransparentHint = new[] { WindowTransparencyLevel.Transparent };
    private static readonly IReadOnlyList<WindowTransparencyLevel> BlurHint = new[] { WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent };
    private static readonly IReadOnlyList<WindowTransparencyLevel> AcrylicHint = new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Transparent };
    private static readonly IReadOnlyList<WindowTransparencyLevel> MicaHint = new[] { WindowTransparencyLevel.Mica, WindowTransparencyLevel.Transparent };

    public static IReadOnlyList<WindowTransparencyLevel> ParseTransparency(string? value) {
        switch ((value ?? "").Trim().ToLowerInvariant()) {
            case "transparent":
                return TransparentHint;
            case "":
                return HasTransparentColors(Default) ? TransparentHint : NoneHint;
            case "blur":
                return BlurHint;
            case "acrylicblur":
                return AcrylicHint;
            case "mica":
                return MicaHint;
            case "none":
                return NoneHint;
            default:
                Log.Error($"Unknown TransparencyLevel \"{value}\" in {Default.Name} custom theme");
                return TransparentHint;
        }
    }

    private static bool HasTransparentColors(ThemeYaml theme) {
        string[] colors = [theme.BackgroundColor, theme.TrackBackgroundAltColor];
        foreach (var c in colors) {
            if (Avalonia.Media.Color.TryParse(c, out var color) && color.A < 255) {
                return true;
            }
        }
        return false;
    }

    public static void ApplyTheme(string themeName) {
        Load(themeName);
        ThemeApplicator.Apply(Default);
    }
}
