// ============================================================================
// Date : 25/12/2026 (B.E. 2569 / A.D. 2026)
// File Name : ExeWavtool.cs
// Version : 1.7
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/ExeWavtool.cs
// Description : High-speed external wavtool driver with >44-byte WAV validation, missing-temp guard in temp_helper.bat, InvariantCulture parameter formatting, instant CancellationToken termination, and partial output cleanup.
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using NAudio.Wave;
using OpenUtau.Core;
using OpenUtau.Core.Render;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Classic {
    class ExeWavtool : IWavtool {
        readonly string filePath;
        readonly string name;
        readonly string winePath;
        readonly bool useWine;
        private readonly Encoding osEncoding;

        public ExeWavtool(string filePath, string basePath) {
            this.filePath = filePath;
            name = Path.GetRelativePath(basePath, filePath);
            osEncoding = OS.IsWindows() ? Encoding.GetEncoding(0) : Encoding.UTF8;
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            winePath = Preferences.Default.WinePath;
            useWine = !OS.IsWindows() && !string.IsNullOrEmpty(winePath) && (ext == ".exe" || ext == ".bat");
            try {
                if (ExeResampler.IsMoresamplerExecutable(filePath)) {
                    var dir = Path.GetDirectoryName(filePath);
                    if (!string.IsNullOrEmpty(dir)) {
                        ExeResampler.FixMoreConfig(Path.Combine(dir, "moreconfig.txt"));
                    }
                }
            } catch (Exception ex) {
                Log.Error($"Failed fixing moreconfig.txt for wavtool {filePath}: {ex}");
            }
        }

        public float[] Concatenate(List<ResamplerItem> resamplerItems, string tempPath, CancellationTokenSource cancellation) {
            if (cancellation.IsCancellationRequested || resamplerItems == null || resamplerItems.Count == 0) {
                return Array.Empty<float>();
            }
            foreach (var item in resamplerItems) {
                if (cancellation.IsCancellationRequested) {
                    return Array.Empty<float>();
                }
                if (item.resampler != null && (item.resampler.NoWrapperScript || !(item.resampler is ExeResampler)) && (!File.Exists(item.outputFile) || new FileInfo(item.outputFile).Length <= 44)) {
                    lock (Renderers.GetCacheLock(item.outputFile)) {
                        item.resampler.DoResamplerReturnsFile(item, Log.Logger);
                    }
                }
            }
            PrepareHelper();
            // Isolated per-phrase batch script removes global tempBatLock serialization across phrases.
            string batPath = Path.Combine(PathManager.Inst.CachePath, $"temp-{Guid.NewGuid():N}.bat");
            var localSb = new StringBuilder(128);
            try {
                using (var stream = File.Open(batPath, FileMode.Create, FileAccess.Write, FileShare.None)) {
                    UTF8Encoding noBomEncoding = new UTF8Encoding(false);
                    using (var writer = new StreamWriter(stream, OS.IsWindows() ? osEncoding : noBomEncoding)) {
                        WriteSetUp(writer, resamplerItems, tempPath);
                        for (var i = 0; i < resamplerItems.Count; i++) {
                            WriteItem(writer, localSb, resamplerItems[i], i, resamplerItems.Count);
                        }
                        WriteTearDown(writer);
                    }
                }

                if (useWine) {
                    WineRunner.Run(winePath, batPath, "", Log.Logger, workDir: PathManager.Inst.CachePath, timeoutMs: 5 * 60 * 1000);
                } else {
                    ProcessRunner.Run(batPath, "", Log.Logger, workDir: PathManager.Inst.CachePath, timeoutMs: 5 * 60 * 1000, cancellationToken: cancellation.Token);
                }
            } finally {
                try {
                    if (File.Exists(batPath)) {
                        File.Delete(batPath);
                    }
                } catch { }
                if (cancellation.IsCancellationRequested && !string.IsNullOrEmpty(tempPath)) {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                    try { if (File.Exists(tempPath + ".whd")) File.Delete(tempPath + ".whd"); } catch { }
                    try { if (File.Exists(tempPath + ".dat")) File.Delete(tempPath + ".dat"); } catch { }
                }
            }

            if (cancellation.IsCancellationRequested) {
                return Array.Empty<float>();
            }
            if (!string.IsNullOrEmpty(tempPath) && File.Exists(tempPath) && new FileInfo(tempPath).Length > 44) {
                using (var wavStream = Core.Format.Wave.OpenFile(tempPath)) {
                    return Core.Format.Wave.GetSamples(wavStream.ToSampleProvider().ToMono(1, 0));
                }
            }
            return Array.Empty<float>();
        }

        void PrepareHelper() {
            string tempHelper = Path.Join(PathManager.Inst.CachePath, "temp_helper.bat");
            if (File.Exists(tempHelper)) {
                return;
            }
            lock (Renderers.GetCacheLock(tempHelper)) {
                if (!File.Exists(tempHelper)) {
                    using (var stream = File.Open(tempHelper, FileMode.Create)) {
                        UTF8Encoding noBomEncoding = new UTF8Encoding(false);
                        using (var writer = new StreamWriter(stream, OS.IsWindows() ? osEncoding : noBomEncoding)) {
                            WriteHelper(writer);
                        }
                    }
                }
            }
        }

        void WriteHelper(StreamWriter writer) {
            writer.WriteLine("@if exist %temp% goto A");
            writer.WriteLine("@\"%resamp%\" %1 %temp% %2 %vel% %flag% %5 %6 %7 %8 %params%");
            writer.WriteLine(":A");
            writer.WriteLine("@if not exist %temp% goto :eof");
            writer.WriteLine("@\"%tool%\" \"%output%\" %temp% %stp% %3 %env%");
        }

        void WriteSetUp(StreamWriter writer, List<ResamplerItem> resamplerItems, string tempPath) {
            string globalFlags = "";

            writer.WriteLine("@rem project=");
            writer.WriteLine("@set loadmodule=");
            writer.WriteLine(FormattableString.Invariant($"@set tempo={resamplerItems[0].tempo}"));
            writer.WriteLine($"@set samples={44100}");
            writer.WriteLine($"@set oto={ConvertIfNeeded(PathManager.Inst.CachePath)}");
            writer.WriteLine($"@set tool={ConvertIfNeeded(filePath)}");
            string tempFile = Path.GetRelativePath(PathManager.Inst.CachePath, tempPath);
            writer.WriteLine($"@set output={ConvertIfNeeded(tempFile)}");
            writer.WriteLine("@set helper=temp_helper.bat");
            writer.WriteLine($"@set cachedir={ConvertIfNeeded(PathManager.Inst.CachePath)}");
            writer.WriteLine($"@set flag=\"{globalFlags}\"");
            writer.WriteLine("@set env=0 5 35 0 100 100 0");
            writer.WriteLine("@set stp=0");
            writer.WriteLine("");
            writer.WriteLine("@del \"%output%\" 2>nul");
            writer.WriteLine("@mkdir \"%cachedir%\" 2>nul");
            writer.WriteLine("");
        }

        void WriteItem(StreamWriter writer, StringBuilder sb, ResamplerItem item, int index, int total) {
            writer.WriteLine($"@set resamp={ConvertIfNeeded(item.resampler?.FilePath ?? string.Empty)}");
            writer.WriteLine(FormattableString.Invariant($"@set params={item.volume} {item.modulation} !{item.tempo:G999} {Base64.Base64EncodeInt12(item.pitches)}"));
            writer.WriteLine($"@set flag=\"{EscapeFlags(item.GetFlagsString())}\"");
            writer.WriteLine($"@set env={GetEnvelope(sb, item)}");
            writer.WriteLine(FormattableString.Invariant($"@set stp={item.skipOver}"));
            writer.WriteLine(FormattableString.Invariant($"@set vel={item.velocity}"));
            string relOutputFile = Path.GetRelativePath(PathManager.Inst.CachePath, item.outputFile);
            writer.WriteLine($"@set temp=\"%cachedir%\\{ConvertIfNeeded(relOutputFile)}\"");
            string toneName = MusicMath.GetToneName(item.tone);
            string dur = FormattableString.Invariant($"{item.phone.duration:G999}@{item.phone.adjustedTempo:G999}{(item.durCorrection >= 0 ? "+" : "")}{item.durCorrection}");
            string relInputTemp = Path.GetRelativePath(PathManager.Inst.CachePath, item.inputTemp);
            if (item.phone.direct) {
                writer.WriteLine(FormattableString.Invariant($"@\"%tool%\" \"%output%\" \"%oto%\\{ConvertIfNeeded(relInputTemp)}\" {item.offset} {item.phone.durationMs:F1} %env%"));
            } else {
                writer.WriteLine(FormattableString.Invariant($"@call %helper% \"%oto%\\{ConvertIfNeeded(relInputTemp)}\" {toneName} {dur} {item.preutter} {item.offset} {item.durRequired} {item.consonant} {item.cutoff} {index}"));
            }
        }

        private static string EscapeFlags(string flag) {
            flag = Regex.Replace(flag, @"[&/\\|<>""'!:#\n\t].", "");

            string[] extensions = {
                ".exe", ".py", ".app", ".bat", ".cmd", ".sh", ".vbs", ".js", ".wsf", ".msi", ".com", ".pif",
                ".scr", ".hta", ".cpl", ".jar", ".ps1", ".psm1", ".msh", ".msh1", ".msh2", ".mshxml", ".msh1xml", ".msh2xml"
            };
            foreach (var ext in extensions) {
                if (flag.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) {
                    flag = flag.Substring(0, flag.Length - ext.Length);
                }
            }
            if (flag.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
                flag = flag.Substring(8);
            } else if (flag.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) {
                flag = flag.Substring(7);
            }
            return flag;
        }

        static string GetEnvelope(StringBuilder sb, ResamplerItem item) {
            var env = item.phone.envelope;
            var inv = CultureInfo.InvariantCulture;
            sb.Clear()
                .Append((env[0].X - env[0].X).ToString(inv)).Append(' ')
                .Append((env[1].X - env[0].X).ToString(inv)).Append(' ')
                .Append((env[4].X - env[3].X).ToString(inv)).Append(' ')
                .Append(env[0].Y.ToString(inv)).Append(' ')
                .Append(env[1].Y.ToString(inv)).Append(' ')
                .Append(env[3].Y.ToString(inv)).Append(' ')
                .Append(env[4].Y.ToString(inv)).Append(' ')
                .Append(item.overlap.ToString(inv)).Append(' ')
                .Append((env[4].X - env[4].X).ToString(inv)).Append(' ')
                .Append((env[2].X - env[1].X).ToString(inv)).Append(' ')
                .Append(env[2].Y.ToString(inv));
            return sb.ToString();
        }

        void WriteTearDown(StreamWriter writer) {
            writer.WriteLine("@if not exist \"%output%.whd\" goto E");
            writer.WriteLine("@if not exist \"%output%.dat\" goto E");
            writer.WriteLine("copy /Y \"%output%.whd\" /B + \"%output%.dat\" /B \"%output%\" >nul");
            writer.WriteLine("del \"%output%.whd\"");
            writer.WriteLine("del \"%output%.dat\"");
            writer.WriteLine(":E");
        }

        string ConvertIfNeeded(string path) {
            if (!OS.IsWindows()) return ConvertToWindowsPath(path);
            else return path;
        }

        string ConvertToWindowsPath(string linuxPath) {
            List<char> path = new List<char>(linuxPath.ToCharArray());
            bool absolutePath = false;
            if (path[0] == '/') absolutePath = true;
            for (int i = path.Count - 1; i > 0; i--) {
                if (path[i] == ' ' && path[i - 1] == '\\') {
                    path.RemoveAt(i - 1);
                    i--;
                }
            }
            for (int i = 0; i < path.Count; i++) {
                if (path[i] == '/') path[i] = '\\';
            }
            string windowsPath = new string(path.ToArray());
            if (absolutePath) windowsPath = "Z:" + windowsPath;
            return windowsPath;
        }

        public void CheckPermissions() { }

        public override string ToString() => name;
    }
}
