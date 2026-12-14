// ============================================================================
// Date : 05/12/2026 (B.E. 2569 / A.D. 2026)
// File Name : ClassicRenderer.cs
// Version : 3.4
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/ClassicRenderer.cs
// Description : High-speed Classic/Moresample UTAU renderer with fast cache check, parallel pre-resampling for external wavtools, and silence fallback.
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using OpenUtau.Core;
using OpenUtau.Core.Format;
using OpenUtau.Core.Render;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Classic {
    public class ClassicRenderer : IRenderer {
        static readonly HashSet<string> supportedExp = new HashSet<string>() {
            Ustx.DYN,
            Ustx.PITD,
            Ustx.CLR,
            Ustx.CLRY,
            Ustx.XSY,
            Ustx.ENG,
            Ustx.VEL,
            Ustx.VOL,
            Ustx.ATK,
            Ustx.DEC,
            Ustx.MOD,
            Ustx.MODP,
            Ustx.ALT,
            Ustx.DIR,
            Ustx.SHFT,
            Ustx.GENC,
            Ustx.TENC,
            Ustx.BREC,
            Ustx.VOIC,
            Ustx.GRWC,
        };

        public USingerType SingerType => USingerType.Classic;

        public bool SupportsRenderPitch => false;

        public bool SupportsExpression(UExpressionDescriptor descriptor) {
            return descriptor.isFlag
                || !string.IsNullOrEmpty(descriptor.flag)
                || supportedExp.Contains(descriptor.abbr);
        }

        public RenderResult Layout(RenderPhrase phrase) {
            return new RenderResult() {
                leadingMs = phrase.leadingMs,
                positionMs = phrase.positionMs,
                estimatedLengthMs = phrase.durationMs + phrase.leadingMs,
            };
        }

        public Task<RenderResult> Render(RenderPhrase phrase, Progress progress, int trackNo, CancellationTokenSource cancellation, bool isPreRender, RenderPhraseEvents? renderEvents = null) {
            if (phrase.wavtool == SharpWavtool.nameConvergence || phrase.wavtool == SharpWavtool.nameSimple) {
                return RenderInternal(phrase, progress, trackNo, cancellation, isPreRender);
            } else {
                return RenderExternal(phrase, progress, trackNo, cancellation, isPreRender);
            }
        }

        private static bool HasValidCachedWav(string path) {
            try {
                return !string.IsNullOrEmpty(path) && File.Exists(path) && new FileInfo(path).Length >= 44;
            } catch {
                return false;
            }
        }

        private static void ResampleItemsParallel(
            List<ResamplerItem> resamplerItems,
            Progress progress,
            int trackNo,
            CancellationTokenSource cancellation,
            bool reportEachItem) {
            int maxThreads = Math.Max(1, Preferences.Default.NumRenderThreads);
            Parallel.ForEach(source: resamplerItems, parallelOptions: new ParallelOptions() {
                MaxDegreeOfParallelism = maxThreads
            }, body: item => {
                if (!cancellation.IsCancellationRequested) {
                    // Fast lock-free check: if resampled WAV is already cached on disk, skip lock and staging.
                    if (!item.phone.direct && HasValidCachedWav(item.outputFile)) {
                        if (reportEachItem) {
                            progress.Complete(1, $"Track {trackNo + 1}: {item.resampler} \"{item.phone.phoneme}\"");
                        }
                        return;
                    }

                    lock (Renderers.GetCacheLock(item.outputFile)) {
                        bool needsResample = item.phone.direct || !HasValidCachedWav(item.outputFile);
                        if (needsResample) {
                            if (!(item.resampler is WorldlineResampler)) {
                                VoicebankFiles.Inst.CopySourceTemp(item.inputFile, item.inputTemp, item.resampler);
                            }
                            if (!item.phone.direct) {
                                try {
                                    item.resampler.DoResamplerReturnsFile(item, Log.Logger);
                                } catch (Exception ex) {
                                    Log.Error(ex, $"{item.resampler} threw an exception while resampling \"{item.phone.phoneme}\"");
                                }
                                if (!HasValidCachedWav(item.outputFile)) {
                                    DocManager.Inst.Project.timeAxis.TickPosToBarBeat(item.phrase.position + item.phone.position, out int bar, out int beat, out int tick);
                                    Log.Warning($"{item.resampler} produced missing or invalid audio for \"{item.phone.phoneme}\" at {bar}:{beat}.{string.Format("{0:000}", tick)}. Generating silence fallback WAV.");
                                    try {
                                        Wave.WriteMono16Wav(item.outputFile, new float[4410]);
                                    } catch (Exception ex) {
                                        Log.Error(ex, $"Failed to write silence fallback WAV to {item.outputFile}");
                                    }
                                }
                            }
                            if (!(item.resampler is WorldlineResampler)) {
                                VoicebankFiles.Inst.CopyBackMetaFiles(item.inputFile, item.inputTemp, item.resampler);
                            }
                        }
                    }
                }
                if (reportEachItem) {
                    progress.Complete(1, $"Track {trackNo + 1}: {item.resampler} \"{item.phone.phoneme}\"");
                }
            });
        }

        public Task<RenderResult> RenderInternal(RenderPhrase phrase, Progress progress, int trackNo, CancellationTokenSource cancellation, bool isPreRender) {
            var resamplerItems = new List<ResamplerItem>(phrase.phones.Length);
            foreach (var phone in phrase.phones) {
                resamplerItems.Add(new ResamplerItem(phrase, phone));
            }
            var task = Task.Run(() => {
<<<<<<< Updated upstream
                Parallel.ForEach(source: resamplerItems, parallelOptions: new ParallelOptions() {
                    MaxDegreeOfParallelism = Math.Max(1, Preferences.Default.NumRenderThreads)
                }, body: item => {
                    if (!cancellation.IsCancellationRequested) {
                        lock (Renderers.GetCacheLock(item.outputFile)) {
                            bool needsResample = !File.Exists(item.outputFile) || new FileInfo(item.outputFile).Length < 44;
                            if (needsResample) {
                                if (!(item.resampler is WorldlineResampler or HifisamplerResampler)) {
                                    VoicebankFiles.Inst.CopySourceTemp(item.inputFile, item.inputTemp, item.resampler);
                                }
                                if (!item.phone.direct && item.resampler != null) {
                                    try {
                                        item.resampler.DoResamplerReturnsFile(item, Log.Logger);
                                    } catch (Exception ex) {
                                        Log.Error(ex, $"{item.resampler} threw an exception while resampling \"{item.phone.phoneme}\"");
                                    }
                                    if (!File.Exists(item.outputFile) || new FileInfo(item.outputFile).Length < 44) {
                                        DocManager.Inst.Project.timeAxis.TickPosToBarBeat(item.phrase.position + item.phone.position, out int bar, out int beat, out int tick);
                                        Log.Warning($"{item.resampler} produced missing or invalid audio for \"{item.phone.phoneme}\" at {bar}:{beat}.{string.Format("{0:000}", tick)}. Generating silence fallback WAV.");
                                        try {
                                            Wave.WriteMono16Wav(item.outputFile, new float[4410]);
                                        } catch (Exception ex) {
                                            Log.Error(ex, $"Failed to write silence fallback WAV to {item.outputFile}");
                                        }
                                    }
                                }
                                if (!(item.resampler is WorldlineResampler or HifisamplerResampler)) {
                                    VoicebankFiles.Inst.CopyBackMetaFiles(item.inputFile, item.inputTemp, item.resampler);
                                }
                            }
                        }
                    }
                    progress.Complete(1, $"Track {trackNo + 1}: {item.resampler} \"{item.phone.phoneme}\"");
                });
=======
                ResampleItemsParallel(resamplerItems, progress, trackNo, cancellation, reportEachItem: true);
>>>>>>> Stashed changes
                var result = Layout(phrase);
                var wavtool = new SharpWavtool(phrase.wavtool == SharpWavtool.nameConvergence);
                result.samples = wavtool.Concatenate(resamplerItems, string.Empty, cancellation);
                if (result.samples != null) {
                    Renderers.ApplyDynamics(phrase, result);
                }
                return result;
            });
            return task;
        }

        public Task<RenderResult> RenderExternal(RenderPhrase phrase, Progress progress, int trackNo, CancellationTokenSource cancellation, bool isPreRender) {
            var resamplerItems = new List<ResamplerItem>(phrase.phones.Length);
            foreach (var phone in phrase.phones) {
                resamplerItems.Add(new ResamplerItem(phrase, phone));
            }
            var task = Task.Run(() => {
                string progressInfo = $"Track {trackNo + 1} : {phrase.wavtool} \"{string.Join(" ", phrase.phones.Select(p => p.phoneme))}\"";
                progress.Complete(0, progressInfo);
                var wavPath = Path.Join(PathManager.Inst.CachePath, $"cat-{phrase.hash:x16}.wav");
                phrase.AddCacheFile(wavPath);
                var result = Layout(phrase);
                lock (Renderers.GetCacheLock(wavPath)) {
                    if (HasValidCachedWav(wavPath)) {
                        try {
                            using (var waveStream = Wave.OpenFile(wavPath)) {
                                result.samples = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                            }
                        } catch (Exception e) {
                            Log.Error(e, $"Failed to render: failed to open {wavPath}");
                        }
                    }
<<<<<<< Updated upstream
                }
                if (result.samples == null) {
                    foreach (var item in resamplerItems) {
                        VoicebankFiles.Inst.CopySourceTemp(item.inputFile, item.inputTemp, item.resampler);
                    }
                    var wavtool = ToolsManager.Inst.GetWavtool(phrase.wavtool);
                    if (wavtool != null) {
                        result.samples = wavtool.Concatenate(resamplerItems, wavPath, cancellation);
                    }
                    foreach (var item in resamplerItems) {
                        VoicebankFiles.Inst.CopyBackMetaFiles(item.inputFile, item.inputTemp, item.resampler);
=======
                    if (result.samples == null && !cancellation.IsCancellationRequested) {
                        // Pre-resample all uncached notes in parallel across CPU cores before invoking external wavtool,
                        // eliminating single-threaded resampling inside temp.bat.
                        ResampleItemsParallel(resamplerItems, progress, trackNo, cancellation, reportEachItem: false);
                        if (!cancellation.IsCancellationRequested) {
                            var wavtool = ToolsManager.Inst.GetWavtool(phrase.wavtool);
                            result.samples = wavtool.Concatenate(resamplerItems, wavPath, cancellation);
                        }
>>>>>>> Stashed changes
                    }
                }
                progress.Complete(phrase.phones.Length, progressInfo);
                if (result.samples != null) {
                    Renderers.ApplyDynamics(phrase, result);
                }
                return result;
            });
            return task;
        }

        public RenderPitchResult? LoadRenderedPitch(RenderPhrase phrase) {
            return null;
        }

        public UExpressionDescriptor[] GetSuggestedExpressions(USinger singer, URenderSettings renderSettings) {
            var manifest = renderSettings?.Resampler?.Manifest;
            if (manifest == null || manifest.expressions == null) {
                return Array.Empty<UExpressionDescriptor>();
            }
            return manifest.expressions.Values.ToArray();
        }

        public override string ToString() => Renderers.CLASSIC;
    }
}
