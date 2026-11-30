// ============================================================================
// Date         : 30/11/2569 (30/11/2026 A.D.)
// File Name    : ToolsManager.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/ToolsManager.cs
// Description  : ToolsManager managing resamplers and wavtools with Moresampler prioritization as default.
// Changes      :
//   - v1.0 (06/11/2026): Initial ToolsManager with Moresampler default prioritization.
//   - v1.2 (30/11/2026): Excluded helper/tool scripts from resampler/wavtool discovery, fixed default Moresampler matching, and corrected wavtool error log message.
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

        IResampler LoadResampler(string filePath, string basePath) {
            if (!File.Exists(filePath) || IsHelperOrToolScript(filePath, basePath)) {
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

        IWavtool LoadWavtool(string filePath, string basePath) {
            if (!File.Exists(filePath) || IsHelperOrToolScript(filePath, basePath)) {
                return null;
            }
            string ext = Path.GetExtension(filePath).ToLower();
            if ((OS.IsWindows() || !string.IsNullOrEmpty(Preferences.Default.WinePath)) && (ext == ".exe" || ext == ".bat")) {
                return new ExeWavtool(filePath, basePath);
            } 
            if (!OS.IsWindows() && (ext == ".sh" || string.IsNullOrEmpty(ext))) {
                return new ExeWavtool(filePath, basePath);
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
            string basePath = PathManager.Inst.ResamplersPath;
            try {
                Directory.CreateDirectory(basePath);
                foreach (var file in Directory.EnumerateFiles(basePath, "*", new EnumerationOptions() {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true
                })) {
                    var driver = LoadResampler(file, basePath);
                    if (driver != null) {
                        resamplers.Add(driver);
                    }
                }
            } catch (Exception e) {
                Log.Error(e, "Failed to search resamplers.");
                resamplers.Clear();
            }
            foreach (var resampler in resamplers) {
                resamplersMap[resampler.ToString()] = resampler;
            }
        }

        public void SearchWavtools() {
            wavtools.Clear();
            wavtoolsMap.Clear();
            wavtools.Add(new SharpWavtool(true));
            wavtools.Add(new SharpWavtool(false));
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
            foreach (var wavtool in wavtools) {
                wavtoolsMap[wavtool.ToString()] = wavtool;
            }
        }

        public IResampler GetResampler(string name) {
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
                // [DELTA SYNTH] Prefer an actual Moresampler executable as the default classic resampler.
                var moresampler = resamplers.FirstOrDefault(r => {
                    string fileName = Path.GetFileName(r.ToString());
                    string stem = Path.GetFileNameWithoutExtension(fileName);
                    string ext = Path.GetExtension(fileName);
                    return string.Equals(stem, "moresampler", StringComparison.OrdinalIgnoreCase) &&
                        (OS.IsWindows()
                            ? string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase)
                            : !string.Equals(ext, ".bat", StringComparison.OrdinalIgnoreCase));
                }) ?? resamplers.FirstOrDefault(r => {
                    string fileName = Path.GetFileName(r.ToString());
                    string ext = Path.GetExtension(fileName);
                    return fileName.IndexOf("moresampler", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        (OS.IsWindows()
                            ? string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase)
                            : !IsHelperOrToolScript(fileName, "."));
                });
                if (moresampler != null) {
                    return moresampler;
                }
                if (resamplersMap.TryGetValue(WorldlineResampler.name, out var worldline)) {
                    return worldline;
                }
                return resamplers.FirstOrDefault();
            }
        }

        public IWavtool GetWavtool(string name) {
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
                return wavtoolsMap.TryGetValue(SharpWavtool.nameConvergence, out var defaultWavtool)
                    ? defaultWavtool
                    : wavtools.FirstOrDefault();
            }
        }
    }
}
