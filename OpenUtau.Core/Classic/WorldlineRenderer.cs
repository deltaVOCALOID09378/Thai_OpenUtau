// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: WorldlineRenderer.cs
// 3. ลำดับเวอร์ชัน: 1.2
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Classic/WorldlineRenderer.cs
// 6. รายละเอียดการแก้ไขงาน: ป้องกันแคช WAV เสียหรือว่างเปล่า ล้างค่า NaN/Infinity ก่อนบันทึกแคช และป้องกันดัชนีติดลบใน AddDirects; v1.2: เพิ่ม [NotNullWhen(true)] ให้ HasValidAudioBuffer แก้ CS8601 และบันทึก Log เมื่อลบแคชไม่สำเร็จ
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using NAudio.Wave;
using NumSharp;
using OpenUtau.Core;
using OpenUtau.Core.Format;
using OpenUtau.Core.Render;
using OpenUtau.Core.SignalChain;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;

namespace OpenUtau.Classic {
    public class WorldlineRenderer : IRenderer {

        readonly int version;
        readonly int hopSize;
        readonly double frameMs;
        byte[]? vocoderBytes;
        readonly object melSessionLock = new object();
        InferenceSession? melSession;
        readonly ReaderWriterLockSlim vocoderRwLock = new ReaderWriterLockSlim(LockRecursionPolicy.NoRecursion);
        InferenceSession? vocoderSession;
        string? vocoderSessionKey;

        /// <param name="version">
        /// 10 (Worldline-R): WORLD synthesis, 10 ms frames. 11 (Worldline-R1.1): hnsep
        /// features, WORLD's periodic half and continuous noise, 5 ms frames. 20
        /// (Worldline-R2): WORLD features into the vocoder package, at its hop of 512.
        /// </param>
        public WorldlineRenderer(int version) {
            hopSize = version switch {
                10 => 441,
                11 => 220,
                20 => 512,
                _ => throw new ArgumentException($"Unsupported WorldlineRenderer version: {version}"),
            };
            this.version = version;
            frameMs = hopSize * 1000.0 / 44100.0;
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
                var cacheLock = Renderers.GetCacheLock(wavPath);
                if (Renderers.TryGetCachedPcm(wavPath, out var memCached) && HasValidAudioBuffer(memCached)) {
                    result.samples = memCached;
                } else {
                    if (memCached != null) {
                        Renderers.RemoveCachedPcm(wavPath);
                    }
                    lock (cacheLock) {
                        if (File.Exists(wavPath)) {
                            try {
                                using (var waveStream = Wave.OpenFile(wavPath)) {
                                    var cached = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                                    if (HasValidAudioBuffer(cached)) {
                                        result.samples = cached;
                                        Renderers.PutCachedPcm(wavPath, cached);
                                    } else {
                                        Serilog.Log.Warning("Discarding empty/corrupt Worldline WAV cache {WavPath} and re-rendering.", wavPath);
                                        try { File.Delete(wavPath); } catch (Exception de) { Serilog.Log.Debug(de, "Failed to delete Worldline WAV cache {WavPath}.", wavPath); }
                                    }
                                }
                            } catch (Exception e) {
                                Serilog.Log.Warning(e, "Failed to read Worldline WAV cache {WavPath}; deleting and re-rendering.", wavPath);
                                try { File.Delete(wavPath); } catch (Exception de) { Serilog.Log.Debug(de, "Failed to delete Worldline WAV cache {WavPath}.", wavPath); }
                            }
                        }
                    }
                }
                if (result.samples == null) {
                    var phraseSynth = new Worldline.PhraseSynthV2(44100, hopSize, 2048, useHnsep: version == 11);
                    double posOffsetMs = phrase.positionMs - phrase.leadingMs;
                    foreach (var item in resamplerItems) {
                        double posMs = item.phone.positionMs - item.phone.leadingMs - (phrase.positionMs - phrase.leadingMs);
                        double skipMs = item.skipOver;
                        double lengthMs = item.phone.envelope[4].X - item.phone.envelope[0].X;
                        double fadeInMs = item.phone.envelope[1].X - item.phone.envelope[0].X;
                        double fadeOutMs = item.phone.envelope[4].X - item.phone.envelope[3].X;
                        phraseSynth.AddRequest(item, posMs, skipMs, lengthMs, fadeInMs, fadeOutMs);
                    }
                    try {
                        phraseSynth.AnalyzeRequests(cancellation.Token);
                    } catch (OperationCanceledException) {
                        return result;
                    } catch (SynthRequestError e) {
                        string phoneme = e.Item?.phone.phoneme ?? string.Empty;
                        if (e is CutOffExceedDurationError cee) {
                            throw new MessageCustomizableException(
                                $"Failed to render\n Oto error: cutoff exceeds audio duration \n{phoneme}",
                                $"<translate:errors.failed.synth.cutoffexceedduration>\n{phoneme}",
                                e);
                        }
                        if (e is CutOffBeforeOffsetError cbe) {
                            throw new MessageCustomizableException(
                                $"Failed to render\n Oto error: cutoff before offset \n{phoneme}",
                                $"<translate:errors.failed.synth.cutoffbeforeoffset>\n{phoneme}",
                                e);
                        }
                        throw;
                    }
                    int frames = (int)Math.Ceiling(result.estimatedLengthMs / frameMs);
                    var f0 = SampleCurve(phrase, phrase.pitches, 0, frames, x => MusicMath.ToneToFreq(x * 0.01));
                    var gender = SampleCurve(phrase, phrase.gender, 0.5, frames, x => 0.5 + 0.005 * x);
                    var tension = SampleCurve(phrase, phrase.tension, 0.5, frames, x => 0.5 + 0.005 * x);
                    var breathiness = SampleCurve(phrase, phrase.breathiness, 0.5, frames, x => 0.5 + 0.005 * x);
                    var voicing = SampleCurve(phrase, phrase.voicing, 1.0, frames, x => 0.01 * x);
                    phraseSynth.SetCurves(f0, gender, tension, breathiness, voicing);
                    if (version == 11) {
                        result.samples = phraseSynth.SynthContinuousNoise(seed: phrase.hash);
                    } else if (version == 10) {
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
                        var session = GetOrCreateMelSession();
                        using var results = session.Run(inputs);
                        var melOutput = results.First(r => r.Name == "mel").AsTensor<float>();
                        var vocoderInputs = new List<NamedOnnxValue> {
                            NamedOnnxValue.CreateFromTensor("mel", melOutput),
                            NamedOnnxValue.CreateFromTensor("f0", f0Tensor),
                        };
                        float[] rawAudio = RunVocoderInference(vocoderInputs);
                        int startIdx = Math.Min(leftPadding * 512, rawAudio.Length);
                        int copyLen = Math.Max(0, Math.Min(totalFrames * 512, rawAudio.Length - startIdx));
                        var trimmedAudio = new float[copyLen];
                        if (copyLen > 0) {
                            Array.Copy(rawAudio, startIdx, trimmedAudio, 0, copyLen);
                        }
                        result.samples = trimmedAudio;
                        int easeInSamples = Math.Min(result.samples.Length, 512);
                        for (int i = 0; i < easeInSamples; ++i) {
                            double gain = (double)i / easeInSamples;
                            result.samples[i] = (float)(result.samples[i] * gain);
                        }
                        int easeOutSamples = Math.Min(result.samples.Length, 512);
                        for (int i = 0; i < easeOutSamples; ++i) {
                            double gain = (double)(easeOutSamples - i) / easeOutSamples;
                            result.samples[result.samples.Length - easeOutSamples + i] = (float)(result.samples[result.samples.Length - easeOutSamples + i] * gain);
                        }
                    }
                    if (result.samples != null) {
                        SanitizeNonFiniteSamples(result.samples);
                    }
                    AddDirects(phrase, resamplerItems, result);
                    if (HasValidAudioBuffer(result.samples)) {
                        Renderers.PutCachedPcm(wavPath, result.samples!);
                        // Synchronous atomic write: prevents partial/corrupt WAV files on cancellation or crash.
                        try {
                            lock (cacheLock) {
                                Renderers.WriteWavAtomic(wavPath, result.samples!);
                            }
                        } catch (Exception e) {
                            Serilog.Log.Error(e, $"Failed to write cache file: {wavPath}");
                        }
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

        double[] SampleCurve(RenderPhrase phrase, float[]? curve, double defaultValue, int length, Func<double, double> convert) {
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

        private static bool HasValidAudioBuffer([NotNullWhen(true)] float[]? samples) {
            if (samples == null || samples.Length == 0) {
                return false;
            }
            for (int i = 0; i < samples.Length; ++i) {
                if (!float.IsFinite(samples[i])) {
                    return false;
                }
            }
            return true;
        }

        private static void SanitizeNonFiniteSamples(float[] samples) {
            for (int i = 0; i < samples.Length; ++i) {
                if (!float.IsFinite(samples[i])) {
                    samples[i] = 0f;
                }
            }
        }

        private static void AddDirects(RenderPhrase phrase, List<ResamplerItem> resamplerItems, RenderResult result) {
            if (result.samples == null || result.samples.Length == 0) {
                return;
            }
            foreach (var item in resamplerItems) {
                if (!item.phone.direct) {
                    continue;
                }
                double posMs = item.phone.positionMs - item.phone.leadingMs - (phrase.positionMs - phrase.leadingMs);
                int startPhraseIndex = (int)(posMs / 1000 * 44100);
                using (var waveStream = Wave.OpenFile(item.phone.oto.File)) {
                    if (waveStream == null) {
                        continue;
                    }
                    float[] samples = Wave.GetSamples(waveStream!.ToSampleProvider().ToMono(1, 0));
                    int offset = Math.Clamp((int)(item.offset / 1000.0 * 44100), 0, samples.Length);
                    int cutoff = (int)(item.cutoff / 1000.0 * 44100);
                    int length = cutoff >= 0 ? Math.Max(0, samples.Length - offset - cutoff) : Math.Max(0, -cutoff);
                    length = Math.Min(length, samples.Length - offset);
                    var sliced = new float[length];
                    if (length > 0) {
                        Array.Copy(samples, offset, sliced, 0, length);
                    }
                    samples = sliced;
                    item.ApplyEnvelope(samples);
                    int srcStart = startPhraseIndex < 0 ? -startPhraseIndex : 0;
                    int dstStart = Math.Max(0, startPhraseIndex);
                    int copyCount = Math.Min(samples.Length - srcStart, result.samples.Length - dstStart);
                    for (int i = 0; i < copyCount; ++i) {
                        float sample = samples[srcStart + i];
                        result.samples[dstStart + i] = float.IsFinite(sample) ? sample : 0f;
                    }
                }
            }
        }

        private InferenceSession GetOrCreateMelSession() {
            var existing = melSession;
            if (existing != null) {
                return existing;
            }
            lock (melSessionLock) {
                if (melSession == null) {
                    melSession = Onnx.getInferenceSession(OpenUtau.Core.Classic.Data.Resources.mel, OnnxRunnerChoice.CPU);
                }
                return melSession;
            }
        }

        private float[] RunVocoderInference(List<NamedOnnxValue> vocoderInputs) {
            string currentKey = $"{Preferences.Default.OnnxRunner}|{Preferences.Default.OnnxGpu}";
            vocoderRwLock.EnterReadLock();
            try {
                if (vocoderSession != null && string.Equals(vocoderSessionKey, currentKey, StringComparison.Ordinal)) {
                    using var dmlScope = Onnx.EnterDmlScope();
                    using var vocoderResults = vocoderSession.Run(vocoderInputs);
                    return vocoderResults.First().AsTensor<float>().ToArray();
                }
            } finally {
                vocoderRwLock.ExitReadLock();
            }

            vocoderRwLock.EnterWriteLock();
            try {
                if (vocoderSession == null || !string.Equals(vocoderSessionKey, currentKey, StringComparison.Ordinal)) {
                    if (vocoderBytes == null) {
                        const string vocoderPkg = Hifisampler.HifiVocoder.PackageId;
                        string vocoderPath = PackageManager.Inst.GetInstalledPath(vocoderPkg) ?? "";
                        var configPath = Path.Combine(vocoderPath, "vocoder.yaml");
                        if (!File.Exists(configPath)) {
                            throw new MissingPackageException(vocoderPkg);
                        }
                        var config = Yaml.DefaultDeserializer.Deserialize<Core.DiffSinger.DsVocoderConfig>(
                            File.ReadAllText(configPath, System.Text.Encoding.UTF8));
                        vocoderBytes = File.ReadAllBytes(Path.Combine(vocoderPath, config.model));
                    }
                    var oldSession = vocoderSession;
                    using (Onnx.EnterDmlScope()) {
                        vocoderSession = Onnx.getInferenceSession(vocoderBytes!, OnnxRunnerChoice.Default);
                        vocoderSessionKey = currentKey;
                    }
                    oldSession?.Dispose();
                }
            } finally {
                vocoderRwLock.ExitWriteLock();
            }

            vocoderRwLock.EnterReadLock();
            try {
                using var dmlScope = Onnx.EnterDmlScope();
                using var vocoderResults = vocoderSession!.Run(vocoderInputs);
                return vocoderResults.First().AsTensor<float>().ToArray();
            } finally {
                vocoderRwLock.ExitReadLock();
            }
        }

        public RenderPitchResult? LoadRenderedPitch(RenderPhrase phrase) {
            return null;
        }

        public UExpressionDescriptor[] GetSuggestedExpressions(USinger singer, URenderSettings renderSettings) {
            return new UExpressionDescriptor[] { };
        }

        // The Worldline-R variants render the same expressions, so share Worldline-R's graphs.
        public string ExpressionGraphSlot => Renderers.WORLDLINE_R;

        public override string ToString() => version switch {
            11 => Renderers.WORLDLINE_R11,
            20 => Renderers.WORLDLINE_R2,
            _ => Renderers.WORLDLINE_R,
        };
    }
}

