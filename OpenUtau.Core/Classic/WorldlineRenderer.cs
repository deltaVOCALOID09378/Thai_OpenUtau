// ============================================================================
// 1. Date         : 04/12/2569 (04/12/2026 A.D.)
// 2. File Name    : WorldlineRenderer.cs
// 3. Version      : 3.8
// 4. Author Credit: Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. File Location: D:\Program Developing\Thai_OpenUtau\OpenUtau.Core\Classic\WorldlineRenderer.cs
// 6. Changes      :
//    - v3.3 (07/11/2026): Equal-Power Cosine S-Curve Crossfade and AddDirects fallback path / safe bounds clamping.
//    - v3.5 (29/11/2026): Added automatic fallback from PhraseSynthV2 to native PhraseSynth when WorldAnalysisF0In/InitAnalysisConfig entry points are absent in win-x64 worldline.dll.
//    - v3.7 (29/11/2026): Added direct routing to Worldline.PhraseSynth via Worldline.HasNativeV2Analysis for zero-exception rendering on win-x64.
//    - v3.8 (04/12/2026): Routed both v1 and v2 directly to PhraseSynth when HasNativeV2Analysis is false (eliminating PhraseSynthV2 EntryPointNotFoundException) and added Circuit-Breaker Guard for DllNotFoundException.
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using NAudio.Wave;
using NumSharp;
using OpenUtau.Core;
using OpenUtau.Core.Format;
using OpenUtau.Core.Render;
using OpenUtau.Core.SignalChain;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Classic {
    public class WorldlineRenderer : IRenderer {

        readonly int version;
        readonly double frameMs;
        byte[]? vocoderBytes;
        private static int _circuitWarned;

        public WorldlineRenderer(int version) {
            if (version != 1 && version != 2) {
                throw new ArgumentException($"Unsupported WorldlineRenderer version: {version}");
            }
            this.version = version;
            frameMs = version == 1 ? 10 : 512.0 * 1000.0 / 44100.0;
        }

        static readonly HashSet<string> supportedExp = new HashSet<string>(){
            Ustx.DYN,
            Ustx.PITD,
            Ustx.CLR,
            Ustx.CLRY,
            Ustx.XSY,
            Ustx.SHFT,
            Ustx.VEL,
            Ustx.VOL,
            Ustx.MOD,
            Ustx.MODP,
            Ustx.ALT,
            Ustx.GENC,
            Ustx.BREC,
            Ustx.TENC,
            Ustx.VOIC,
            Ustx.DIR,
        };

        public USingerType SingerType => USingerType.Classic;

        public bool SupportsRenderPitch => false;

        public bool SupportsExpression(UExpressionDescriptor descriptor) {
            return supportedExp.Contains(descriptor.abbr);
        }

        public RenderResult Layout(RenderPhrase phrase) {
            return new RenderResult() {
                leadingMs = phrase.leadingMs,
                positionMs = phrase.positionMs,
                estimatedLengthMs = phrase.durationMs + phrase.leadingMs,
            };
        }

        public Task<RenderResult> Render(RenderPhrase phrase, Progress progress, int trackNo, CancellationTokenSource cancellation, bool isPreRender, RenderPhraseEvents? renderEvents = null) {
            var resamplerItems = new List<ResamplerItem>();
            foreach (var phone in phrase.phones) {
                resamplerItems.Add(new ResamplerItem(phrase, phone));
            }
            var task = Task.Run(() => {
                var result = Layout(phrase);
                var wavPath = Path.Join(PathManager.Inst.CachePath, $"wdl-v{version}-{phrase.hash:x16}.wav");
                phrase.AddCacheFile(wavPath);
                string progressInfo = $"Track {trackNo + 1}: {this} {string.Join(" ", phrase.phones.Select(p => p.phoneme))}";
                progress.Complete(0, progressInfo);
                lock (Renderers.GetCacheLock(wavPath)) {
                    if (File.Exists(wavPath) && new FileInfo(wavPath).Length >= 44) {
                        try {
                            using (var waveStream = Wave.OpenFile(wavPath)) {
                                result.samples = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                            }
                        } catch (Exception e) {
                            Serilog.Log.Error(e, $"Failed to read cached worldline audio: {wavPath}");
                        }
                    }
                }
                if (result.samples == null) {
                    if (!Worldline.IsAvailable) {
                        if (Interlocked.Exchange(ref _circuitWarned, 1) == 0) {
                            Worldline.TripCircuitBreaker(null, nameof(WorldlineRenderer));
                        }
                        result.samples = Array.Empty<float>();
                        progress.Complete(phrase.phones.Length, progressInfo);
                        return result;
                    }
                    int frames = (int)Math.Ceiling(result.estimatedLengthMs / frameMs);
                    var f0 = SampleCurve(phrase, phrase.pitches, 0, frames, x => MusicMath.ToneToFreq(x * 0.01));
                    var gender = SampleCurve(phrase, phrase.gender, 0.5, frames, x => 0.5 + 0.005 * x);
                    var tension = SampleCurve(phrase, phrase.tension, 0.5, frames, x => 0.5 + 0.005 * x);
                    var breathiness = SampleCurve(phrase, phrase.breathiness, 0.5, frames, x => 0.5 + 0.005 * x);
                    var voicing = SampleCurve(phrase, phrase.voicing, 1.0, frames, x => 0.01 * x);
                    try {
                        if (!Worldline.HasNativeV2Analysis) {
                            using var classicSynth = new Worldline.PhraseSynth();
                            foreach (var item in resamplerItems) {
                                if (cancellation.IsCancellationRequested) {
                                    return result;
                                }
                                double posMs = item.phone.positionMs - item.phone.leadingMs - (phrase.positionMs - phrase.leadingMs);
                                double skipMs = item.skipOver;
                                double lengthMs = item.phone.envelope[4].X - item.phone.envelope[0].X;
                                double fadeInMs = item.phone.envelope[1].X - item.phone.envelope[0].X;
                                double fadeOutMs = item.phone.envelope[4].X - item.phone.envelope[3].X;
                                classicSynth.AddRequest(item, posMs, skipMs, lengthMs, fadeInMs, fadeOutMs);
                            }
                            classicSynth.SetCurves(f0, gender, tension, breathiness, voicing);
                            result.samples = classicSynth.Synth();
                        } else {
                            var phraseSynth = new Worldline.PhraseSynthV2(44100, version == 1 ? 441 : 512, 2048);
                            foreach (var item in resamplerItems) {
                                if (cancellation.IsCancellationRequested) {
                                    return result;
                                }
                                double posMs = item.phone.positionMs - item.phone.leadingMs - (phrase.positionMs - phrase.leadingMs);
                                double skipMs = item.skipOver;
                                double lengthMs = item.phone.envelope[4].X - item.phone.envelope[0].X;
                                double fadeInMs = item.phone.envelope[1].X - item.phone.envelope[0].X;
                                double fadeOutMs = item.phone.envelope[4].X - item.phone.envelope[3].X;
                                phraseSynth.AddRequest(item, posMs, skipMs, lengthMs, fadeInMs, fadeOutMs);
                            }
                            phraseSynth.SetCurves(f0, gender, tension, breathiness, voicing);
                            if (version == 1) {
                                result.samples = phraseSynth.Synth();
                            } else {
                                var (totalFrames, f0Out, spEnvOut, apOut) = phraseSynth.SynthFeatures();
                                int paddedLength = totalFrames + 8;
                                paddedLength = (int)Math.Ceiling((float)(paddedLength + 4) / 16) * 16;
                                int leftPadding = 4;
                                int rightPadding = paddedLength - totalFrames - leftPadding;
                                int spSize = spEnvOut.shape[1];
                                f0Out = np.concatenate(new NDArray[] { np.zeros((leftPadding)), f0Out, np.zeros((rightPadding)) }, axis: 0);
                                spEnvOut = np.concatenate(new NDArray[] { np.zeros((leftPadding, spSize)), spEnvOut, np.zeros((rightPadding, spSize)) }, axis: 0);
                                apOut = np.concatenate(new NDArray[] { np.ones((leftPadding, spSize)), apOut, np.ones((rightPadding, spSize)) }, axis: 0);
                                var f0Tensor = new DenseTensor<float>(f0Out.astype(typeof(float)).ToArray<float>(), new int[] { 1, paddedLength });
                                var spEnvTensor = new DenseTensor<float>(spEnvOut.astype(typeof(float)).ToArray<float>(), new int[] { 1, paddedLength, spEnvOut.shape[1] });
                                var apTensor = new DenseTensor<float>(apOut.astype(typeof(float)).ToArray<float>(), new int[] { 1, paddedLength, apOut.shape[1] });
                                var inputs = new List<NamedOnnxValue> {
                                    NamedOnnxValue.CreateFromTensor("f0", f0Tensor),
                                    NamedOnnxValue.CreateFromTensor("sp_env", spEnvTensor),
                                    NamedOnnxValue.CreateFromTensor("ap", apTensor)
                                };
                                var session = Onnx.getInferenceSession(OpenUtau.Core.Classic.Data.Resources.mel, OnnxRunnerChoice.CPU);
                                using var results = session.Run(inputs);
                                var melOutput = results.First(r => r.Name == "mel").AsTensor<float>();
                                const string vocoderPkg = "pc-nsf-hifigan";
                                string vocoderPath = PackageManager.Inst.GetInstalledPath(vocoderPkg) ?? "";
                                if (vocoderBytes == null) {
                                    var configPath = Path.Combine(vocoderPath, "vocoder.yaml");
                                    if (!File.Exists(configPath)) {
                                        throw new MessageCustomizableException(
                                            $"Error loading package \"{vocoderPkg}\"",
                                            $"<translate:packages.errors.missing>",
                                            new Exception($"Error loading package \"{vocoderPkg}\""),
                                            true,
                                            new string[] { vocoderPkg });
                                    }
                                    var config = Yaml.DefaultDeserializer.Deserialize<Core.DiffSinger.DsVocoderConfig>(
                                        File.ReadAllText(configPath, System.Text.Encoding.UTF8));
                                    vocoderBytes = File.ReadAllBytes(Path.Combine(vocoderPath, config.model));
                                }
                                var vocoderSession = Onnx.getInferenceSession(vocoderBytes!, OnnxRunnerChoice.Default);
                                var vocoderInputs = new List<NamedOnnxValue> {
                                    NamedOnnxValue.CreateFromTensor("mel", melOutput),
                                    NamedOnnxValue.CreateFromTensor("f0", f0Tensor),
                                };
                                using var vocoderResults = vocoderSession.Run(vocoderInputs);
                                var audioOutput = vocoderResults.First().AsTensor<float>();
                                result.samples = audioOutput.ToArray();
                                result.samples = result.samples.Skip(leftPadding * 512).Take(totalFrames * 512).ToArray();
                                int easeInSamples = Math.Min(result.samples.Length, 512);
                                for (int i = 0; i < easeInSamples; ++i) {
                                    // Equal-power cosine smoothstep: eliminates phase clicks and -3dB energy dips at phrase start
                                    double gain = 0.5 * (1.0 - Math.Cos(Math.PI * i / easeInSamples));
                                    result.samples[i] = (float)(result.samples[i] * gain);
                                }
                                int easeOutSamples = Math.Min(result.samples.Length, 512);
                                for (int i = 0; i < easeOutSamples; ++i) {
                                    // Equal-power cosine smoothstep: eliminates phase clicks at phrase end
                                    double gain = 0.5 * (1.0 + Math.Cos(Math.PI * i / easeOutSamples));
                                    result.samples[result.samples.Length - easeOutSamples + i] = (float)(result.samples[result.samples.Length - easeOutSamples + i] * gain);
                                }
                            }
                        }
                    } catch (EntryPointNotFoundException) {
                        using var classicSynth = new Worldline.PhraseSynth();
                        foreach (var item in resamplerItems) {
                            if (cancellation.IsCancellationRequested) {
                                return result;
                            }
                            double posMs = item.phone.positionMs - item.phone.leadingMs - (phrase.positionMs - phrase.leadingMs);
                            double skipMs = item.skipOver;
                            double lengthMs = item.phone.envelope[4].X - item.phone.envelope[0].X;
                            double fadeInMs = item.phone.envelope[1].X - item.phone.envelope[0].X;
                            double fadeOutMs = item.phone.envelope[4].X - item.phone.envelope[3].X;
                            classicSynth.AddRequest(item, posMs, skipMs, lengthMs, fadeInMs, fadeOutMs);
                        }
                        classicSynth.SetCurves(f0, gender, tension, breathiness, voicing);
                        result.samples = classicSynth.Synth();
                    } catch (Exception e) when (e is DllNotFoundException || e is BadImageFormatException) {
                        Worldline.TripCircuitBreaker(e, nameof(WorldlineRenderer));
                        result.samples = Array.Empty<float>();
                    } catch (SynthRequestError e) {
                        if (e is CutOffExceedDurationError) {
                            throw new MessageCustomizableException(
                                $"Failed to render\n Oto error: cutoff exceeds audio duration",
                                $"<translate:errors.failed.synth.cutoffexceedduration>",
                                e);
                        }
                        if (e is CutOffBeforeOffsetError) {
                            throw new MessageCustomizableException(
                                $"Failed to render\n Oto error: cutoff before offset",
                                $"<translate:errors.failed.synth.cutoffbeforeoffset>",
                                e);
                        }
                        throw;
                    }
                    if (result.samples != null && result.samples.Length > 0) {
                        AddDirects(phrase, resamplerItems, result);
                        var samplesCopy = (float[])result.samples.Clone();
                        Task.Run(() => {
                            lock (Renderers.GetCacheLock(wavPath)) {
                                try {
                                    Wave.WriteMono16Wav(wavPath, samplesCopy);
                                } catch (Exception e) {
                                    Serilog.Log.Error(e, $"Failed to write cache file: {wavPath}");
                                }
                            }
                        });
                    }
                }
                progress.Complete(phrase.phones.Length, progressInfo);
                if (result.samples != null && result.samples.Length > 0) {
                    Renderers.ApplyDynamics(phrase, result);
                }
                return result;
            });
            return task;
        }

        double[] SampleCurve(RenderPhrase phrase, float[] curve, double defaultValue, int length, Func<double, double> convert) {
            const int interval = 5;
            var result = new double[length];
            if (curve == null) {
                Array.Fill(result, defaultValue);
                return result;
            }
            for (int i = 0; i < length; i++) {
                double posMs = phrase.positionMs - phrase.leadingMs + i * frameMs;
                int ticks = phrase.timeAxis.MsPosToTickPos(posMs) - (phrase.position - phrase.leading);
                int index = Math.Max(0, (int)((double)ticks / interval));
                if (index < curve.Length) {
                    result[i] = convert(curve[index]);
                }
            }
            return result;
        }

        private static void AddDirects(RenderPhrase phrase, List<ResamplerItem> resamplerItems, RenderResult result) {
            foreach (var item in resamplerItems) {
                if (!item.phone.direct) {
                    continue;
                }
                double posMs = item.phone.positionMs - item.phone.leadingMs - (phrase.positionMs - phrase.leadingMs);
                int startPhraseIndex = (int)(posMs / 1000.0 * 44100);
                string filePath = File.Exists(item.phone.oto.File) ? item.phone.oto.File : item.inputFile;
                using (var waveStream = Wave.OpenFile(filePath)) {
                    if (waveStream == null) {
                        continue;
                    }
                    float[] samples = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                    int offset = Math.Clamp((int)(item.phone.oto.Offset / 1000.0 * 44100), 0, samples.Length);
                    int cutoff = (int)(item.phone.oto.Cutoff / 1000.0 * 44100);
                    int length = cutoff >= 0 ? Math.Max(0, samples.Length - offset - cutoff) : Math.Max(0, -cutoff);
                    length = Math.Min(length, samples.Length - offset);
                    samples = samples.Skip(offset).Take(length).ToArray();
                    item.ApplyEnvelope(samples);
                    for (int i = 0; i < Math.Min(samples.Length, result.samples.Length - startPhraseIndex); ++i) {
                        result.samples[startPhraseIndex + i] = samples[i];
                    }
                }
            }
        }

        public RenderPitchResult LoadRenderedPitch(RenderPhrase phrase) {
            return null;
        }

        public UExpressionDescriptor[] GetSuggestedExpressions(USinger singer, URenderSettings renderSettings) {
            return Array.Empty<UExpressionDescriptor>();
        }

        public override string ToString() => version == 1 ? Renderers.WORLDLINE_R : Renderers.WORLDLINE_R2;
    }
}