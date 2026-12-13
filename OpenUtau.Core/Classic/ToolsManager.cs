// ============================================================================
// Date         : 03/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : ToolsManager.cs
// Version      : 1.6
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/ToolsManager.cs
// Description  : ToolsManager defaulting Classic mode to Moresampler + Simple wavtool, with automatic Moresampler wavtool discovery from Resamplers directory.
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenUtau.Core;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Classic {
    public class ToolsManager : SingletonBase<ToolsManager> {
        static object _locker = new object();

        private readonly List<IResampler> resamplers = new List<IResampler>();
        private readonly List<IWavtool> wavtools = new List<IWavtool>();
        private readonly Dictionary<string, IResampler> resamplersMap
            = new Dictionary<string, IResampler>();
        private readonly Dictionary<string, IWavtool> wavtoolsMap
            = new Dictionary<string, IWavtool>();

        public List<IResampler> Resamplers {
            get {
                lock (_locker) {
                    return resamplers.ToList();
                }
            }
        }

        public List<IWavtool> Wavtools {
            get {
                lock (_locker) {
                    return wavtools.ToList();
                }
            }
        }

        internal static bool IsHelperOrToolScript(string filePath, string basePath) {
            if (string.IsNullOrWhiteSpace(filePath) || string.IsNullOrWhiteSpace(basePath)) {
                return false;
            }
            string relative = Path.GetRelativePath(basePath, filePath);
            string[] segments = relative.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < segments.Length - 1; i++) {
                if (segments[i].Equals("tools", StringComparison.OrdinalIgnoreCase) ||
                    segments[i].Equals("logs", StringComparison.OrdinalIgnoreCase)) {
                    return true;
                }
            }
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext == ".bat" || ext == ".cmd" || ext == ".sh" || ext == ".ps1" || ext == ".py") {
                string fileNameNoExt = Path.GetFileNameWithoutExtension(filePath);
                if (fileNameNoExt.EndsWith("-tools", StringComparison.OrdinalIgnoreCase) ||
                    fileNameNoExt.EndsWith("_tools", StringComparison.OrdinalIgnoreCase) ||
                    fileNameNoExt.EndsWith("-tool", StringComparison.OrdinalIgnoreCase) ||
                    fileNameNoExt.EndsWith("_tool", StringComparison.OrdinalIgnoreCase) ||
                    fileNameNoExt.IndexOf("coordinator", StringComparison.OrdinalIgnoreCase) >= 0) {
                    return true;
                }
            }
            return false;
        }

        static bool IsMoresamplerBinaryName(string toolName, bool exactStemOnly) {
            if (string.IsNullOrWhiteSpace(toolName)) {
                return false;
            }
            string fileName = Path.GetFileName(toolName);
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);
            bool nameMatch = exactStemOnly
                ? string.Equals(stem, "moresampler", StringComparison.OrdinalIgnoreCase)
                : fileName.IndexOf("moresampler", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!nameMatch) {
                return false;
            }
            if (OS.IsWindows()) {
                return string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase);
            }
            return exactStemOnly
                ? !string.Equals(ext, ".bat", StringComparison.OrdinalIgnoreCase)
                : !IsHelperOrToolScript(fileName, ".");
        }

        IResampler? LoadResampler(string filePath, string basePath) {
            if (!FileSystemSafety.IsReadableLocalFile(filePath) || IsHelperOrToolScript(filePath, basePath)) {
                return null;
            }
            string ext = Path.GetExtension(filePath).ToLower();
            if ((OS.IsWindows() || !string.IsNullOrEmpty(Preferences.Default.WinePath)) && (ext == ".exe" || ext == ".bat")) {
                return new ExeResampler(filePath, basePath);
            }
            if (!OS.IsWindows() && (ext == ".sh" || string.IsNullOrEmpty(ext))) {
                return new ExeResampler(filePath, basePath);
            }
            return null;
        }

        IWavtool? LoadWavtool(string filePath, string basePath) {
            if (!FileSystemSafety.IsReadableLocalFile(filePath) || IsHelperOrToolScript(filePath, basePath)) {
                return null;
            }
            string ext = Path.GetExtension(filePath).ToLower();
            if ((OS.IsWindows() || !string.IsNullOrEmpty(Preferences.Default.WinePath)) && (ext == ".exe" || ext == ".bat")) {
                return new ExeWavtool(filePath, basePath);
            }
            if (!OS.IsWindows() && (ext == ".sh" || string.IsNullOrEmpty(ext))) {
                return new UnixWavtool(filePath, basePath);
            }
            return null;
        }

        public void Initialize() {
            lock (_locker) {
                SearchResamplers();
                SearchWavtools();
            }
        }

        public void SearchResamplers() {
            resamplers.Clear();
            resamplersMap.Clear();
            resamplers.Add(new WorldlineResampler());
            resamplers.Add(new HifisamplerResampler());
            var builtInNames = resamplers.Select(r => r.ToString()).ToHashSet();
            string basePath = PathManager.Inst.ResamplersPath;
            try {
                Directory.CreateDirectory(basePath);
                foreach (var file in Directory.EnumerateFiles(basePath, "*", new EnumerationOptions() {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true
                })) {
                    var driver = LoadResampler(file, basePath);
                    if (driver == null) {
                        continue;
                    }
                    // A file named like a built-in resampler would replace it in resamplersMap.
                    if (builtInNames.Contains(driver.ToString())) {
                        Log.Warning($"Skipped resampler {file}: name conflict.");
                        continue;
                    }
                    resamplers.Add(driver);
                }
            } catch (Exception e) {
                Log.Error(e, "Failed to search resamplers.");
                resamplers.Clear();
            }
            foreach (var resampler in resamplers) {
                if (resampler.ToString() is string key) {
                    resamplersMap[key] = resampler;
                }
            }
        }

        public void SearchWavtools() {
            wavtools.Clear();
            wavtoolsMap.Clear();
            // [DELTA SYNTH] Register SimpleW first as the Classic mode default wavtool, followed by Convergence.
            wavtools.Add(new SharpWavtool(false));
            wavtools.Add(new SharpWavtool(true));
            string basePath = PathManager.Inst.WavtoolsPath;
            try {
                Directory.CreateDirectory(basePath);
                foreach (var file in Directory.EnumerateFiles(basePath, "*", new EnumerationOptions() {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true
                })) {
                    var driver = LoadWavtool(file, basePath);
                    if (driver != null) {
                        wavtools.Add(driver);
                    }
                }
            } catch (Exception e) {
                Log.Error(e, "Failed to search wavtools.");
                wavtools.Clear();
            }

            // [DELTA SYNTH] Also register moresampler.exe from ResamplersPath as a wavtool if not already in WavtoolsPath.
            bool hasMoresamplerWavtool = wavtools.Any(w => IsMoresamplerBinaryName(w.ToString() ?? string.Empty, false));
            if (!hasMoresamplerWavtool) {
                string resamplersBasePath = PathManager.Inst.ResamplersPath;
                try {
                    if (Directory.Exists(resamplersBasePath)) {
                        var moresamplerPath = Directory.EnumerateFiles(resamplersBasePath, "*", new EnumerationOptions() {
                            RecurseSubdirectories = true,
                            IgnoreInaccessible = true
                        }).FirstOrDefault(f => IsMoresamplerBinaryName(f, true) && FileSystemSafety.IsReadableLocalFile(f))
                            ?? Directory.EnumerateFiles(resamplersBasePath, "*", new EnumerationOptions() {
                                RecurseSubdirectories = true,
                                IgnoreInaccessible = true
                            }).FirstOrDefault(f => IsMoresamplerBinaryName(f, false) && FileSystemSafety.IsReadableLocalFile(f));
                        if (!string.IsNullOrEmpty(moresamplerPath)) {
                            var driver = LoadWavtool(moresamplerPath, resamplersBasePath);
                            if (driver != null) {
                                wavtools.Add(driver);
                            }
                        }
                    }
                } catch (Exception e) {
                    Log.Warning(e, "Failed to probe Moresampler wavtool from Resamplers directory.");
                }
            }

            foreach (var wavtool in wavtools) {
                if (wavtool.ToString() is string key) {
                    wavtoolsMap[key] = wavtool;
                }
            }
        }

        public IResampler? GetMoresamplerResampler() {
            lock (_locker) {
                var moresampler = resamplers.FirstOrDefault(r => IsMoresamplerBinaryName(r.ToString() ?? string.Empty, true))
                    ?? resamplers.FirstOrDefault(r => IsMoresamplerBinaryName(r.ToString() ?? string.Empty, false));
                if (moresampler != null) {
                    return moresampler;
                }
                if (resamplersMap.TryGetValue(WorldlineResampler.name, out var worldline)) {
                    return worldline;
                }
                return resamplers.FirstOrDefault();
            }
        }

        public IWavtool? GetMoresamplerWavtool() {
            lock (_locker) {
                var moresampler = wavtools.FirstOrDefault(w => IsMoresamplerBinaryName(w.ToString() ?? string.Empty, true))
                    ?? wavtools.FirstOrDefault(w => IsMoresamplerBinaryName(w.ToString() ?? string.Empty, false));
                if (moresampler != null) {
                    return moresampler;
                }
                return wavtoolsMap.TryGetValue(SharpWavtool.nameSimple, out var simpleWavtool)
                    ? simpleWavtool
                    : wavtools.FirstOrDefault();
            }
        }

        public IResampler? GetResampler(string name) {
            lock (_locker) {
                if (!string.IsNullOrEmpty(name)) {
                    if (resamplersMap.TryGetValue(name, out var resampler)) {
                        return resampler;
                    }
                    var match = resamplers.FirstOrDefault(r =>
                        string.Equals(r.ToString(), name, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(Path.GetFileName(r.ToString()), Path.GetFileName(name), StringComparison.OrdinalIgnoreCase));
                    if (match != null) {
                        return match;
                    }
                }
                // [DELTA SYNTH] Prefer an actual Moresampler executable as the default Classic resampler.
                return GetMoresamplerResampler();
            }
        }

        public IWavtool? GetWavtool(string name) {
            lock (_locker) {
                if (!string.IsNullOrEmpty(name)) {
                    if (wavtoolsMap.TryGetValue(name, out var wavtool)) {
                        return wavtool;
                    }
                    var match = wavtools.FirstOrDefault(w =>
                        string.Equals(w.ToString(), name, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(Path.GetFileName(w.ToString()), Path.GetFileName(name), StringComparison.OrdinalIgnoreCase));
                    if (match != null) {
                        return match;
                    }
                }
                // [DELTA SYNTH] Default Classic wavtool is SimpleW (SharpWavtool.nameSimple).
                if (wavtoolsMap.TryGetValue(SharpWavtool.nameSimple, out var simpleWavtool)) {
                    return simpleWavtool;
                }
                if (wavtoolsMap.TryGetValue(SharpWavtool.nameConvergence, out var convergenceWavtool)) {
                    return convergenceWavtool;
                }
                return wavtools.FirstOrDefault();
            }
        }
    }
}
