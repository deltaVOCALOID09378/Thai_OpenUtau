// ============================================================================
// Date         : 20/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : ThemeLoader.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Contributors ]
// File Location: OpenUtau/ThemeLoader.cs
// Description  : Thread-safe OudepLoaderRegistry with null/empty guards for package entrypoints and theme YAML names, preserving non-theme Debug log level.
// ============================================================================

#nullable enable

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using OpenUtau.Colors;
using OpenUtau.Core;
using Serilog;

namespace OpenUtau.App;

public interface IOudepLoader {
    void Load(string packagePath, OudepMetadata metadata, OudepEntrypoint entrypoint);
}

public static class OudepLoaderRegistry {
    private static readonly ConcurrentDictionary<string, Func<IOudepLoader>> registry = new(StringComparer.Ordinal);

    public static void Register(string loaderName, Func<IOudepLoader> factory) {
        if (string.IsNullOrWhiteSpace(loaderName) || factory == null) {
            return;
        }
        registry[loaderName] = factory;
    }

    public static IOudepLoader? Create(string? loaderName) {
        if (string.IsNullOrWhiteSpace(loaderName)) {
            return null;
        }
        return registry.TryGetValue(loaderName, out var f) ? f() : null;
    }

    public static void EnsureRegistered() {
        Register("ThemeLoader", () => new ThemeLoader());
        Register(Core.Js.JsPhonemizerFactory.LoaderName, () => new CoreLoader());
    }

    public static async Task LoadAllAsync() {
        OudepLoaderRegistry.EnsureRegistered();
        CustomTheme.ClearPackageThemes();
        var entrypoints = await PackageManager.Inst.GetInstalledEntrypointsAsync();
        if (entrypoints == null) {
            return;
        }
        foreach (var ep in entrypoints) {
            if (ep.Entrypoint == null || ep.Package == null) {
                continue;
            }
            var loader = OudepLoaderRegistry.Create(ep.Entrypoint.loader);
            if (loader == null) {
                // Non-theme package entrypoints (e.g., vocoders like Hnsep, PcNsfHifiGanVocoder) are handled by their respective systems.
                Log.Debug("No theme loader registered for '{loader}' in package {id}", ep.Entrypoint.loader, ep.Package.id);
                continue;
            }
            try {
                loader.Load(ep.PackagePath, ep.Package, ep.Entrypoint);
            } catch (Exception e) {
                Log.Error(e, "Loader '{loader}' failed for entrypoint '{path}' in package {id}", ep.Entrypoint.loader, ep.Entrypoint.path, ep.Package.id);
            }
        }
    }
}

/// <summary>
/// For entry points that OpenUtau.Core loads itself at startup, such as JavaScript phonemizers.
/// </summary>
public class CoreLoader : IOudepLoader {
    public void Load(string packagePath, OudepMetadata metadata, OudepEntrypoint entrypoint) { }
}

public class ThemeLoader : IOudepLoader {
    public void Load(string packagePath, OudepMetadata metadata, OudepEntrypoint entrypoint) {
        if (string.IsNullOrWhiteSpace(packagePath) || entrypoint == null || string.IsNullOrWhiteSpace(entrypoint.path)) {
            Log.Warning("Theme entrypoint has empty package path or entrypoint path in package {id}", metadata?.id ?? "<unknown>");
            return;
        }

        var yamlPath = Path.Combine(packagePath, entrypoint.path);
        if (!File.Exists(yamlPath)) {
            Log.Warning("Theme entrypoint not found: {path}", yamlPath);
            return;
        }

        try {
            var yaml = ThemeYaml.LoadFromFile(yamlPath);
            if (yaml == null) {
                Log.Warning("Theme YAML parsed as null: {path}", yamlPath);
                return;
            }
            var packageId = metadata?.id ?? "unknown";
            var baseName = string.IsNullOrWhiteSpace(yaml.Name)
                ? Path.GetFileNameWithoutExtension(yamlPath)
                : yaml.Name;
            var displayName = ResolveUniqueName(baseName, packageId);
            CustomTheme.Themes[displayName] = yamlPath;
            CustomTheme.MarkPackageTheme(displayName);
            yaml.Name = displayName;
            CustomTheme.Default = yaml;
        } catch (Exception e) {
            Log.Error(e, "Failed to load theme from {path}", yamlPath);
        }
    }

    private string ResolveUniqueName(string name, string packageId) {
        if (!CustomTheme.Themes.ContainsKey(name)) return name;
        var candidate = $"{name} ({packageId})";
        int i = 1;
        while (CustomTheme.Themes.ContainsKey(candidate)) {
            candidate = $"{name} ({packageId}) ({i++})";
        }
        return candidate;
    }
}
