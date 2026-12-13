// ============================================================================
// Date: 9 พฤศจิกายน 2569 (9 November 2026)
// File Name: ThemeLoader.cs
// Version: 1.1
// Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Contributors ]
// Location: OpenUtau/ThemeLoader.cs
// Description: ปรับระดับการบันทึก Log ของ Loader ที่ไม่ใช่ธีม (เช่น Vocoder Packages) เป็น Debug ป้องกันการเตือนเท็จใน Log
// ============================================================================

using System;
using System.Collections.Generic;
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
    private static readonly Dictionary<string, Func<IOudepLoader>> registry = new();

    public static void Register(string loaderName, Func<IOudepLoader> factory) {
        registry[loaderName] = factory;
    }

    public static IOudepLoader? Create(string loaderName) {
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
        foreach (var ep in entrypoints) {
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
        var yamlPath = Path.Combine(packagePath, entrypoint.path);
        if (!File.Exists(yamlPath)) {
            Log.Warning("Theme entrypoint not found: {path}", yamlPath);
            return;
        }

        try {
            var yaml = ThemeYaml.LoadFromFile(yamlPath);
            var displayName = ResolveUniqueName(yaml.Name, metadata.id);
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