// ============================================================================
// Date : 23/12/2026 (B.E. 2569 / A.D. 2026)
// File Name : ExeResampler.cs
// Version : 3.7
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/ExeResampler.cs
// Description : High-speed external resampler driver with in-memory .llsm cache, double-checked first-analysis lock, CancellationToken termination, and optimal moreconfig.txt enforcement.
// ============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.Wave;
using OpenUtau.Core;
using OpenUtau.Core.Format;
using OpenUtau.Core.Render;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Classic {
    internal class ExeResampler : IResampler {
        static readonly object moreConfigLock = new object();
        static readonly ConcurrentDictionary<string, byte> knownLlsmCache = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        public string Name { get; private set; } = string.Empty;
        public string FilePath { get; private set; } = string.Empty;
        public bool NoWrapperScript { get; private set; }
        public bool isLegalPlugin => _isLegalPlugin;
        public ResamplerManifest Manifest { get; private set; }
        readonly string _name = string.Empty;
        readonly bool _isLegalPlugin = false;
        readonly bool _isMoresampler = false;
        readonly string winePath = string.Empty;
        readonly bool useWine;

        internal static bool IsMoresamplerExecutable(string filePath) {
            if (string.IsNullOrWhiteSpace(filePath)) {
                return false;
            }
            string stem = Path.GetFileNameWithoutExtension(filePath);
            return stem.IndexOf("moresampler", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public ResamplerManifest LoadManifest() {
            try {
                var ManifestPath = Path.ChangeExtension(FilePath, ".yaml");
                if (!FileSystemSafety.IsReadableLocalFile(ManifestPath)) {
                    return new ResamplerManifest();
                }
                return ResamplerManifest.Load(ManifestPath);
            } catch (Exception ex) {
                Log.Error($"Failed loading resampler manifest for {_name}: {ex}");
                return new ResamplerManifest();
            }
        }

        internal static void FixMoreConfig(string moreConfigPath) {
            if (string.IsNullOrWhiteSpace(moreConfigPath)) {
                return;
            }
            lock (moreConfigLock) {
                if (File.Exists(moreConfigPath) && !FileSystemSafety.IsReadableLocalFile(moreConfigPath)) {
                    Log.Warning("[ExeResampler] Skipped moreconfig.txt update because file is an unpinned cloud placeholder: {Path}", moreConfigPath);
                    return;
                }
                var lines = new List<string>();
                if (FileSystemSafety.IsReadableLocalFile(moreConfigPath)) {
                    using var fs = new FileStream(moreConfigPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var sr = new StreamReader(fs, Encoding.UTF8);
                    string? line;
                    while ((line = sr.ReadLine()) != null) {
                        lines.Add(line);
                    }
                }

                var requiredSettings = new (string Key, string Value)[] {
                    ("resampler-compatibility", "on"),
                    ("multithread-synthesis", "off"),
                    ("auto-update-llsm-mrq", "off"),
                    ("dump-log-file", "off"),
                    ("load-frq", "on"),
                };

                bool modified = false;
                foreach (var (key, value) in requiredSettings) {
                    string desiredLine = $"{key} {value}";
                    bool found = false;
                    for (int i = 0; i < lines.Count; i++) {
                        string trimmed = lines[i].Trim();
                        if (trimmed.StartsWith("#")) {
                            continue;
                        }
                        if (trimmed.StartsWith(key + " ", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(trimmed, key, StringComparison.OrdinalIgnoreCase)) {
                            found = true;
                            if (!string.Equals(trimmed, desiredLine, StringComparison.OrdinalIgnoreCase)) {
                                lines[i] = desiredLine;
                                modified = true;
                            }
                            break;
                        }
                    }
                    if (!found) {
                        lines.Add(desiredLine);
                        modified = true;
                    }
                }

                if (modified || !File.Exists(moreConfigPath)) {
                    string content = string.Join(Environment.NewLine, lines) + Environment.NewLine;
                    FileSystemSafety.AtomicWriteAllText(moreConfigPath, content);
                }
            }
        }

        public ExeResampler(string filePath, string basePath) {
            if (FileSystemSafety.IsReadableLocalFile(filePath)) {
                FilePath = filePath;
                _name = Path.GetRelativePath(basePath, filePath);
                Name = _name;
                _isLegalPlugin = true;
            }
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            NoWrapperScript = ext != ".exe" && ext != ".bat";
            winePath = Preferences.Default.WinePath;
            useWine = !OS.IsWindows() && !string.IsNullOrEmpty(winePath) && !NoWrapperScript;
            _isMoresampler = IsMoresamplerExecutable(filePath);
            Manifest = LoadManifest();
            try {
                if (_isMoresampler && !string.IsNullOrEmpty(filePath)) {
                    var dir = Path.GetDirectoryName(filePath);
                    if (!string.IsNullOrEmpty(dir)) {
                        var moreConfigPath = Path.Combine(dir, "moreconfig.txt");
                        FixMoreConfig(moreConfigPath);
                    }
                }
            } catch (Exception ex) {
                Log.Error($"Failed fixing moreconfig.txt for {filePath}: {ex}");
            }
        }

        public float[] DoResampler(ResamplerItem args, ILogger logger) {
            string tmpFile = DoResamplerReturnsFile(args, logger);
            if (!string.IsNullOrEmpty(tmpFile) && File.Exists(tmpFile)) {
                using (var waveStream = Wave.OpenFile(tmpFile)) {
                    return Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                }
            }
            return Array.Empty<float>();
        }

        private string RunResamplerProcess(string argParam, ILogger logger, CancellationToken cancellationToken = default) {
            string? workDir = _isMoresampler ? Path.GetDirectoryName(FilePath) : null;
            if (useWine) {
                return ProcessRunner.Run(winePath, $"\"{FilePath}\" {argParam}", logger, workDir: workDir, cancellationToken: cancellationToken);
            }
            return ProcessRunner.Run(FilePath, argParam, logger, workDir: workDir, cancellationToken: cancellationToken);
        }

        private static bool IsValidStagingWav(string path) {
            try {
                return File.Exists(path) && new FileInfo(path).Length >= 44;
            } catch {
                return false;
            }
        }

        private static bool HasExistingLlsm(string inputTemp, bool bypassCache = false) {
            if (!bypassCache && knownLlsmCache.ContainsKey(inputTemp)) {
                return true;
            }
            try {
                string llsm1 = inputTemp + ".llsm";
                if (File.Exists(llsm1) && new FileInfo(llsm1).Length > 0) {
                    knownLlsmCache.TryAdd(inputTemp, 1);
                    return true;
                }
                string ext = Path.GetExtension(inputTemp);
                string llsm2 = inputTemp.Substring(0, inputTemp.Length - ext.Length) + ext.Replace('.', '_') + ".llsm";
                if (File.Exists(llsm2) && new FileInfo(llsm2).Length > 0) {
                    knownLlsmCache.TryAdd(inputTemp, 1);
                    return true;
                }
                return false;
            } catch {
                return false;
            }
        }

        private static bool IsRiffOrAudioReadError(string output) {
            if (string.IsNullOrEmpty(output)) {
                return false;
            }
            return output.IndexOf("RIFF", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   output.IndexOf("audioread failed", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public string DoResamplerReturnsFile(ResamplerItem args, ILogger logger) {
            return DoResamplerReturnsFile(args, logger, CancellationToken.None);
        }

        public string DoResamplerReturnsFile(ResamplerItem args, ILogger logger, CancellationToken cancellationToken) {
            if (!_isLegalPlugin || cancellationToken.IsCancellationRequested) {
                return string.Empty;
            }
            var threadId = Thread.CurrentThread.ManagedThreadId;
            string finalFile = args.outputFile;
            string stagingFile = $"{finalFile}.{threadId}.{Guid.NewGuid():N}.tmp.wav";
            try {
                string argParam = FormattableString.Invariant(
                    $"\"{args.inputTemp}\" \"{stagingFile}\" {MusicMath.GetToneName(args.tone)} {args.velocity} \"{args.GetFlagsString()}\" {args.offset} {args.durRequired} {args.consonant} {args.cutoff} {args.volume} {args.modulation} !{args.tempo} {Base64.Base64EncodeInt12(args.pitches)}");
                logger.Debug($" > [thread-{threadId}] {FilePath} {argParam}");

                string resamplerOutput = string.Empty;
                if (_isMoresampler) {
                    // Double-checked locking: serialize only the first thread that creates .llsm;
                    // once .llsm exists, auto-update-llsm-mrq=off allows full parallel synthesis.
                    bool runParallel = HasExistingLlsm(args.inputTemp);
                    if (!runParallel) {
                        lock (Renderers.GetCacheLock(args.inputTemp + ".llsm")) {
                            if (cancellationToken.IsCancellationRequested) {
                                return string.Empty;
                            }
                            if (HasExistingLlsm(args.inputTemp)) {
                                runParallel = true;
                            } else {
                                resamplerOutput = RunResamplerProcess(argParam, logger, cancellationToken);
                                if (!cancellationToken.IsCancellationRequested && !IsValidStagingWav(stagingFile) && IsRiffOrAudioReadError(resamplerOutput)) {
                                    logger.Warning($"[ExeResampler] Moresampler RIFF/audioread error detected for {args.inputTemp}. Sanitizing to PCM16 Mono 44.1kHz and retrying once.");
                                    knownLlsmCache.TryRemove(args.inputTemp, out _);
                                    if (VoicebankFiles.Inst.SanitizeWavForClassicResampler(args.inputTemp)) {
                                        try { if (File.Exists(stagingFile)) File.Delete(stagingFile); } catch { }
                                        resamplerOutput = RunResamplerProcess(argParam, logger, cancellationToken);
                                    }
                                }
                                if (IsValidStagingWav(stagingFile)) {
                                    HasExistingLlsm(args.inputTemp, bypassCache: true);
                                }
                            }
                        }
                    }
                    if (runParallel) {
                        resamplerOutput = RunResamplerProcess(argParam, logger, cancellationToken);
                        if (!cancellationToken.IsCancellationRequested && !IsValidStagingWav(stagingFile) && IsRiffOrAudioReadError(resamplerOutput)) {
                            lock (Renderers.GetCacheLock(args.inputTemp + ".llsm")) {
                                logger.Warning($"[ExeResampler] Moresampler RIFF/audioread error detected for {args.inputTemp}. Sanitizing to PCM16 Mono 44.1kHz and retrying once.");
                                knownLlsmCache.TryRemove(args.inputTemp, out _);
                                if (VoicebankFiles.Inst.SanitizeWavForClassicResampler(args.inputTemp)) {
                                    try { if (File.Exists(stagingFile)) File.Delete(stagingFile); } catch { }
                                    resamplerOutput = RunResamplerProcess(argParam, logger, cancellationToken);
                                }
                            }
                        }
                    }
                } else {
                    resamplerOutput = RunResamplerProcess(argParam, logger, cancellationToken);
                }

                if (cancellationToken.IsCancellationRequested) {
                    return string.Empty;
                }
                if (!IsValidStagingWav(stagingFile)) {
                    throw new Core.Render.ResamplerFailedException($" > [thread-{threadId}]\n{resamplerOutput}");
                }
                lock (Renderers.GetCacheLock(finalFile)) {
                    try {
                        File.Move(stagingFile, finalFile, overwrite: true);
                    } catch (IOException) {
                        using var src = new FileStream(stagingFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var dst = new FileStream(finalFile, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                        src.CopyTo(dst);
                    }
                }
            } finally {
                try {
                    if (File.Exists(stagingFile)) {
                        File.Delete(stagingFile);
                    }
                } catch { }
            }
            return finalFile;
        }

        [DllImport("libc", SetLastError = true)]
        private static extern int chmod(string pathname, int mode);

        public void CheckPermissions() {
            if (OS.IsWindows() || !File.Exists(FilePath)) {
                return;
            }
            int mode = (7 << 6) | (5 << 3) | 5;
            chmod(FilePath, mode);
        }

        public bool SupportsFlag(string abbr) {
            if (Manifest == null || !Manifest.expressionFilter) {
                return true;
            }
            if (string.IsNullOrEmpty(abbr)) {
                return false;
            }
            return Manifest.expressions.ContainsKey(abbr.ToLowerInvariant());
        }

        public override string ToString() => _name;
    }
}
