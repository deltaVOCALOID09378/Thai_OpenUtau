// ============================================================================
// Date : 23/12/2026 (B.E. 2569 / A.D. 2026)
// File Name : VoicebankFiles.cs
// Version : 2.6
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/VoicebankFiles.cs
// Description : High-speed voicebank staging with nullable-safe API, in-memory staged-file cache, and lock-free Moresampler meta copy-back fast path.
// ============================================================================
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using K4os.Hash.xxHash;
using NAudio.Wave;
using OpenUtau.Core;
using OpenUtau.Core.Format;
using OpenUtau.Core.Render;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Classic {
    public class VoicebankFiles : Core.Util.SingletonBase<VoicebankFiles> {
        private readonly ConcurrentDictionary<string, byte> stagedSourceCache = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, byte> syncedMetaCache = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        public string GetSourceTempPath(string singerId, UOto oto, string? ext = null) {
            if (string.IsNullOrEmpty(ext)) {
                ext = Path.GetExtension(oto.File);
            }
            return Path.Combine(PathManager.Inst.CachePath,
                $"src-{HashHex(singerId)}-{HashHex(oto.Set)}-{HashHex(oto.File)}{ext}");
        }

        private string HashHex(string s) {
            return $"{XXH32.DigestOf(Encoding.UTF8.GetBytes(s)):x8}";
        }

        public void CopySourceTemp(string source, string temp) {
            CopySourceTemp(source, temp, null);
        }

        public void CopySourceTemp(string source, string temp, IResampler? resampler) {
            // Fast O(1) path: if this source temp WAV + meta files were already staged in this session, skip 22+ disk stat calls.
            if (stagedSourceCache.ContainsKey(temp) && File.Exists(temp)) {
                return;
            }
            lock (Renderers.GetCacheLock(temp)) {
                if (stagedSourceCache.ContainsKey(temp) && File.Exists(temp)) {
                    return;
                }
                DecodeOrStamp(source, temp);
                var metaFiles = GetMetaFiles(source, temp, resampler);
                DateTime wavWriteUtc = File.Exists(temp) ? File.GetLastWriteTimeUtc(temp) : DateTime.UtcNow;
                metaFiles.ForEach(t => CopyOrStamp(t.Item1, t.Item2, false, wavWriteUtc));
                if (File.Exists(temp)) {
                    stagedSourceCache.TryAdd(temp, 1);
                }
            }
        }

        public void CopyBackMetaFiles(string source, string temp) {
            CopyBackMetaFiles(source, temp, null);
        }

        public void CopyBackMetaFiles(string source, string temp, IResampler? resampler) {
            bool isMoresampler = resampler != null && ExeResampler.IsMoresamplerExecutable(resampler.FilePath);
            // Fast O(1) lock-free path: once Moresampler .llsm/.frq meta files are synced back to source, skip disk probes.
            if (isMoresampler && syncedMetaCache.ContainsKey(temp)) {
                return;
            }
            lock (Renderers.GetCacheLock(temp)) {
                if (isMoresampler && syncedMetaCache.ContainsKey(temp)) {
                    return;
                }
                var metaFiles = GetMetaFiles(source, temp, resampler);
                metaFiles.ForEach(t => CopyOrStamp(t.Item2, t.Item1, false, null));
                if (isMoresampler && metaFiles.Count >= 2 && (File.Exists(metaFiles[0].Item1) || File.Exists(metaFiles[1].Item1))) {
                    syncedMetaCache.TryAdd(temp, 1);
                }
            }
        }

        public bool SanitizeWavForClassicResampler(string wavPath) {
            if (string.IsNullOrWhiteSpace(wavPath) || !FileSystemSafety.IsReadableLocalFile(wavPath)) {
                return false;
            }
            syncedMetaCache.TryRemove(wavPath, out _);
            lock (Renderers.GetCacheLock(wavPath)) {
                try {
                    DateTime origWriteUtc = File.GetLastWriteTimeUtc(wavPath);
                    float[] samples;
                    using (var waveStream = Core.Format.Wave.OpenFile(wavPath)) {
                        samples = Core.Format.Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                    }
                    if (samples == null || samples.Length == 0) {
                        return false;
                    }
                    string tmpPath = $"{wavPath}.{Guid.NewGuid():N}.pcm16.tmp";
                    try {
                        Core.Format.Wave.WriteMono16Wav(tmpPath, samples);
                        File.Move(tmpPath, wavPath, overwrite: true);
                        try {
                            File.SetLastWriteTimeUtc(wavPath, origWriteUtc);
                        } catch { }
                        return true;
                    } finally {
                        try {
                            if (File.Exists(tmpPath)) {
                                File.Delete(tmpPath);
                            }
                        } catch { }
                    }
                } catch (Exception ex) {
                    Log.Warning(ex, "[VoicebankFiles] Failed to sanitize WAV for classic resampler: {Path}", wavPath);
                    return false;
                }
            }
        }

        private List<Tuple<string, string>> GetMetaFiles(string source, string sourceTemp, IResampler? resampler = null) {
            string ext = Path.GetExtension(source);
            string noExt = source.Substring(0, source.Length - ext.Length);
            string extUnder = ext.Replace('.', '_');

            string tempExt = Path.GetExtension(sourceTemp);
            string tempNoExt = sourceTemp.Substring(0, sourceTemp.Length - tempExt.Length);
            string tempExtUnder = tempExt.Replace('.', '_');

            // Fast targeted list for Moresampler: only .llsm and .frq are used/written,
            // avoiding 19 unnecessary filesystem probes per note.
            if (resampler != null && ExeResampler.IsMoresamplerExecutable(resampler.FilePath)) {
                return new List<Tuple<string, string>>(3) {
                    Tuple.Create(source + ".llsm", sourceTemp + ".llsm"),
                    Tuple.Create(noExt + extUnder + ".llsm", tempNoExt + tempExtUnder + ".llsm"),
                    Tuple.Create(noExt + extUnder + ".frq", tempNoExt + tempExtUnder + ".frq"),
                };
            }

            var ResamplerFiles = new List<Tuple<string, string>>() {
                Tuple.Create(noExt + extUnder + ".frq", tempNoExt + tempExtUnder + ".frq"),
                Tuple.Create(noExt + extUnder + ".pmk", tempNoExt + tempExtUnder + ".pmk"),
                Tuple.Create(noExt + extUnder + ".llsm", tempNoExt + tempExtUnder + ".llsm"),
                Tuple.Create(noExt + extUnder + ".uspec", tempNoExt + tempExtUnder + ".uspec"),
                Tuple.Create(noExt + extUnder + ".dio", tempNoExt + tempExtUnder + ".dio"),
                Tuple.Create(noExt + extUnder + ".star", tempNoExt + tempExtUnder + ".star"),
                Tuple.Create(noExt + extUnder + ".platinum", tempNoExt + tempExtUnder + ".platinum"),
                Tuple.Create(noExt + extUnder + ".frc", tempNoExt + tempExtUnder + ".frc"),
                Tuple.Create(noExt + extUnder + ".vs4ufrq", tempNoExt + tempExtUnder + ".vs4ufrq"),

                Tuple.Create(source + ".llsm", sourceTemp + ".llsm"),
                Tuple.Create(source + ".uspec", sourceTemp + ".uspec"),
                Tuple.Create(source + ".dio", sourceTemp + ".dio"),
                Tuple.Create(source + ".star", sourceTemp + ".star"),
                Tuple.Create(source + ".platinum", sourceTemp + ".platinum"),
                Tuple.Create(source + ".frc", sourceTemp + ".frc"),
                Tuple.Create(source + ".pmk", sourceTemp + ".pmk"),
                Tuple.Create(source + ".vs4ufrq", sourceTemp + ".vs4ufrq"),

                // Base-name feature files
                Tuple.Create(noExt + ".rudb", tempNoExt + ".rudb"),
                Tuple.Create(noExt + ".sc.npz", tempNoExt + ".sc.npz"),
                Tuple.Create(noExt + ".sc", tempNoExt + ".sc"),
                Tuple.Create(noExt + "_hnsep", tempNoExt + "_hnsep"),
                Tuple.Create(noExt + ".hifi.npz", tempNoExt + ".hifi.npz"),
            };
            // Any resampler can reach here: RenderExternal copies for the built-in ones too.
            var files = resampler?.Manifest?.files;
            if (files != null) {
                for (int i = 0; i < files.Length; i++) {
                    ResamplerFiles.Add(Tuple.Create(noExt + $"{files[i]}", tempNoExt + $"{files[i]}"));
                }
            }
            return ResamplerFiles;
        }

        private void CopyOrStamp(string source, string dest, bool required, DateTime? minDestWriteUtc) {
            if (!FileSystemSafety.IsReadableLocalFile(source)) {
                if (required) {
                    Log.Error($"Source file {source} not found");
                    throw new FileNotFoundException($"Source file {source} not found");
                }
                return;
            }
            if (!File.Exists(dest)) {
                string tmpDest = $"{dest}.{Guid.NewGuid():N}.tmp";
                try {
                    Log.Verbose($"Copy {source} to {dest}");
                    using (var srcStream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var dstStream = new FileStream(tmpDest, FileMode.Create, FileAccess.Write, FileShare.None)) {
                        srcStream.CopyTo(dstStream);
                    }
                    File.Move(tmpDest, dest, overwrite: true);
                    if (minDestWriteUtc.HasValue) {
                        DateTime srcTime = File.GetLastWriteTimeUtc(source);
                        DateTime targetTime = srcTime >= minDestWriteUtc.Value ? srcTime : minDestWriteUtc.Value;
                        File.SetLastWriteTimeUtc(dest, targetTime);
                    }
                } catch (Exception ex) {
                    if (required) {
                        throw;
                    }
                    Log.Debug(ex, "[VoicebankFiles] Non-critical meta copy skipped: {Source} -> {Dest}", source, dest);
                } finally {
                    try {
                        if (File.Exists(tmpDest)) {
                            File.Delete(tmpDest);
                        }
                    } catch { }
                }
            }
        }

        private static bool IsCleanMono16Pcm44kWav(string path) {
            try {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (fs.Length < 44) {
                    return false;
                }
                byte[] header = new byte[44];
                if (fs.Read(header, 0, 44) < 44) {
                    return false;
                }
                bool isRiff = header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F';
                bool isWave = header[8] == 'W' && header[9] == 'A' && header[10] == 'V' && header[11] == 'E';
                bool isFmt = header[12] == 'f' && header[13] == 'm' && header[14] == 't' && header[15] == ' ';
                if (!isRiff || !isWave || !isFmt) {
                    return false;
                }
                int fmtSize = BitConverter.ToInt32(header, 16);
                short audioFormat = BitConverter.ToInt16(header, 20);
                short channels = BitConverter.ToInt16(header, 22);
                int sampleRate = BitConverter.ToInt32(header, 24);
                short bitsPerSample = BitConverter.ToInt16(header, 34);
                bool isDataAt36 = header[36] == 'd' && header[37] == 'a' && header[38] == 't' && header[39] == 'a';
                return fmtSize == 16 && audioFormat == 1 && channels == 1 && sampleRate == 44100 && bitsPerSample == 16 && isDataAt36;
            } catch {
                return false;
            }
        }

        private void DecodeOrStamp(string source, string dest) {
            if (!FileSystemSafety.IsReadableLocalFile(source)) {
                Log.Error($"Source file {source} not found");
                throw new FileNotFoundException($"Source file {source} not found");
            }
            if (File.Exists(dest) && new FileInfo(dest).Length >= 44) {
                return;
            }
            DateTime sourceWriteUtc = File.GetLastWriteTimeUtc(source);
            string tmpDest = $"{dest}.{Guid.NewGuid():N}.tmp";
            try {
                if (string.Equals(Path.GetExtension(source), ".wav", StringComparison.OrdinalIgnoreCase) && IsCleanMono16Pcm44kWav(source)) {
                    Log.Verbose($"Copy clean PCM16 WAV {source} to {dest}");
                    using (var srcStream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var dstStream = new FileStream(tmpDest, FileMode.Create, FileAccess.Write, FileShare.None)) {
                        srcStream.CopyTo(dstStream);
                    }
                    File.Move(tmpDest, dest, overwrite: true);
                    try {
                        File.SetLastWriteTimeUtc(dest, sourceWriteUtc);
                    } catch { }
                    return;
                }

                Log.Verbose($"Decode and normalize to PCM16 Mono 44.1kHz WAV: {source} -> {dest}");
                using (var waveStream = Core.Format.Wave.OpenFile(source)) {
                    float[] samples = Core.Format.Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                    Core.Format.Wave.WriteMono16Wav(tmpDest, samples);
                }
                File.Move(tmpDest, dest, overwrite: true);
                try {
                    File.SetLastWriteTimeUtc(dest, sourceWriteUtc);
                } catch { }
            } finally {
                try {
                    if (File.Exists(tmpDest)) {
                        File.Delete(tmpDest);
                    }
                } catch { }
            }
        }

        public void ReleaseSourceTemp() {
            stagedSourceCache.Clear();
            var expire = DateTime.Now - TimeSpan.FromDays(7);
            string path = PathManager.Inst.CachePath;
            Log.Information($"ReleaseSourceTemp {path}");
            Directory.EnumerateFiles(path, "*.*", SearchOption.TopDirectoryOnly)
                .Where(file =>
                    !File.GetAttributes(file).HasFlag(FileAttributes.Directory)
                    && File.GetCreationTime(file) < expire)
                .ToList()
                .ForEach(file => File.Delete(file));
        }

        public static string GetFrqFile(string source) {
            string ext = Path.GetExtension(source);
            string noExt = source.Substring(0, source.Length - ext.Length);
            string frqExt = ext.Replace('.', '_') + ".frq";
            string path1 = noExt + frqExt;
            if (File.Exists(path1)) {
                return path1;
            }
            string path2 = Path.ChangeExtension(source, ".frq");
            if (File.Exists(path2)) {
                return path2;
            }
            return path1;
        }

        public static string GetMrqFile(string source) {
            return Path.Combine(Path.GetDirectoryName(source) ?? string.Empty, "desc.mrq");
        }
    }
}
