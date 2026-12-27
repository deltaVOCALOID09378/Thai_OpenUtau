// ============================================================================
// 1. Date         : 27/12/2569 (27/12/2026 A.D.)
// 2. File Name    : DiffSingerRenderer.cs
// 3. Version      : 2.5
// Author Credit   : Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. File Location: OpenUtau.Core/DiffSinger/DiffSingerRenderer.cs
// 6. Changes      :
//    - v2.0 (10/11/2026): Unlocked global lockObj for parallel DiffSinger rendering with silent fallback error handling.
//    - v2.2 (29/11/2026): Added atomic Renderers.GetCacheLock(wavPath) for cache read/write safety and expanded GetSuggestedExpressions for DiffSinger variance/keyshift curves.
//    - v2.4 (15/12/2026): Parallel lock-free WAV cache hits, concurrent CPU rendering via SessionRwLock, ONNX Run disposal (zero native leaks), universal vocoder & keyshift/depth/speaker guards, smooth user expression curves, finite F0 bounds, and click-free soft-limited vocoder polish.
//    - v2.5 (27/12/2026): Fixed WAV cache validation (> 44 bytes instead of >= 44) so empty header-only WAV files are discarded and regenerated.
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
using OpenUtau.Core.Format;
using OpenUtau.Core.Render;
using OpenUtau.Core.SignalChain;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Core.DiffSinger {
    public class DiffSingerRenderer : IRenderer {
        const string VELC = DiffSingerUtils.VELC;
        const string ENE = DiffSingerUtils.ENE;
        const string PEXP = DiffSingerUtils.PEXP;
        const string VoiceColorHeader = DiffSingerUtils.VoiceColorHeader;

        static readonly HashSet<string> supportedExp = new HashSet<string>(){
            Format.Ustx.DYN,
            Format.Ustx.PITD,
            Format.Ustx.GENC,
            Format.Ustx.CLR,
            Format.Ustx.BREC,
            Format.Ustx.VOIC,
            Format.Ustx.TENC,
            Format.Ustx.OPEC,
            VELC,
            ENE,
            PEXP,
            Format.Ustx.SHFC,
        };

        private static readonly Dictionary<string, Func<float, float, float>> varianceDeltaFunctions =
            DiffSingerUtils.VarianceDeltaFunctions;

        static readonly object lockObj = new object();
        static long lastErrorNotifyTicks;

        public USingerType SingerType => USingerType.DiffSinger;

        public bool SupportsRenderPitch => true;

        public bool SupportsRealCurve => true;

        public bool SupportsPhonemeEnvelope => false;

        public bool IsVoiceColorCurve(string abbr, out int subBankId) {
            subBankId = 0;
            if (abbr.StartsWith(VoiceColorHeader) && int.TryParse(abbr.Substring(2), out subBankId)) {;
                subBankId -= 1;
                return true;
            } else {
                return false;
            }
        }

        public bool SupportsExpression(UExpressionDescriptor descriptor) {
            return supportedExp.Contains(descriptor.abbr) ||
                (descriptor.abbr.StartsWith(VoiceColorHeader) && int.TryParse(descriptor.abbr.Substring(2), out int _));
        }

        //Calculate the Timing layout of the RenderPhrase, 
        //including the position of the phrase, 
        //the length of the head consonant, and the estimated total length
        public RenderResult Layout(RenderPhrase phrase) {
            var singer = phrase.singer as DiffSingerSinger;
            if (singer == null) {
                throw new InvalidDataException("Singer is not DiffSingerSinger.");
            }
            float headMs = DiffSingerUtils.GetHeadMs(phrase);
            float tailMs = DiffSingerUtils.GetTailMs(phrase);
            return new RenderResult() {
                leadingMs = headMs,
                positionMs = phrase.positionMs,
                estimatedLengthMs = headMs + phrase.durationMs + tailMs,
            };
        }

        public (double HeadMs, double TailMs) PhrasePadding(USinger singer, IEnumerable<UPhoneme> phonemes) {
            var dsSinger = singer as DiffSingerSinger;
            if (dsSinger == null) {
                return (0, 0);
            }
            double frameMs = dsSinger.dsConfig.frameMs();
            return (DiffSingerUtils.GetHeadMs(frameMs), DiffSingerUtils.GetTailMs(frameMs));
        }

        /// <summary>
        /// Merging is opt-in (piano roll toggle): it changes how the model sees
        /// a passage, so it stays off unless the user enables it.
        /// </summary>
        public bool ShouldMergePhrases(UProject project, UTrack track, UPhoneme prev, UPhoneme next) {
            return Preferences.Default.DiffSingerMergeNearbyPhrases
                && IRenderer.GapOverlapsPadding(this, track, prev, next);
        }

        public Task<RenderResult> Render(RenderPhrase phrase, Progress progress, int trackNo, CancellationTokenSource cancellation, bool isPreRender, RenderPhraseEvents? renderEvents = null) {
            var task = Task.Run(() => {
                if (cancellation.IsCancellationRequested) {
                    return new RenderResult();
                }
                var result = Layout(phrase);
                var singer = (DiffSingerSinger)phrase.singer;
                double depth;
                int steps = Math.Max(1, Preferences.Default.DiffSingerSteps);
                if (singer.dsConfig.useVariableDepth) {
                    double maxDepth = singer.dsConfig.maxDepth;
                    if (maxDepth <= 0) {
                        maxDepth = 1.0;
                    }
                    depth = Math.Clamp(Preferences.Default.DiffSingerDepth, 0.01, maxDepth);
                } else {
                    depth = 1.0;
                }
                var wavName = $"ds-{phrase.hash:x16}-depth{depth:f2}-steps{steps}.wav";
                var wavPath = Path.Join(PathManager.Inst.CachePath, wavName);
                phrase.AddCacheFile(wavPath);
                string progressInfo = $"Track {trackNo + 1}: {this} depth={depth:f2} steps={steps} \"{string.Join(" ", phrase.phones.Select(p => p.phoneme))}\"";

                bool hasVoicedPhones = HasVoicedPhonemes(phrase);
                // Ultra-fast in-memory LRU PCM cache hit (sub-millisecond, skips disk WAV decoding).
                if (Renderers.TryGetCachedPcm(wavPath, out var memCached) && memCached != null) {
                    if (!hasVoicedPhones || HasAudibleSignal(memCached)) {
                        result.samples = memCached;
                    } else {
                        Renderers.RemoveCachedPcm(wavPath);
                    }
                }
                // Fast parallel WAV disk cache lookup outside any GPU/inference lock.
                if (result.samples == null) {
                    lock (Renderers.GetCacheLock(wavPath)) {
                        if (FileSystemSafety.IsReadableLocalFile(wavPath) && new FileInfo(wavPath).Length > 44) {
                            try {
                                using (var waveStream = Wave.OpenFile(wavPath)) {
                                    var cachedSamples = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                                    if (!hasVoicedPhones || HasAudibleSignal(cachedSamples)) {
                                        result.samples = cachedSamples;
                                        Renderers.PutCachedPcm(wavPath, cachedSamples);
                                    } else {
                                        Log.Warning("Discarding silent/poisoned DiffSinger WAV cache {WavPath} and re-rendering.", wavPath);
                                        Renderers.RemoveCachedPcm(wavPath);
                                        try { File.Delete(wavPath); } catch { }
                                    }
                                }
                            } catch (Exception e) {
                                Log.Error(e, "Failed to read cached render, re-rendering.");
                            }
                        }
                    }
                }

                if (result.samples == null) {
                    // On CPU runner, ONNX Runtime sessions support concurrent Run() across phrases;
                    // GPU runners (DirectML / WebGPU / CUDA) serialize cleanly through lockObj + DmlScope.
                    bool serializeGpu = !Onnx.IsCpuRunner();
                    if (serializeGpu) {
                        Monitor.Enter(lockObj);
                    }
                    try {
                        using var dmlScope = Onnx.EnterDmlScope();
                        if (cancellation.IsCancellationRequested) {
                            return new RenderResult();
                        }
                        // Re-check RAM & disk cache after acquiring lock in case another worker finished the same phrase.
                        if (Renderers.TryGetCachedPcm(wavPath, out var memCachedAfterLock) && memCachedAfterLock != null) {
                            if (!hasVoicedPhones || HasAudibleSignal(memCachedAfterLock)) {
                                result.samples = memCachedAfterLock;
                            } else {
                                Renderers.RemoveCachedPcm(wavPath);
                            }
                        }
                        if (result.samples == null) {
                            lock (Renderers.GetCacheLock(wavPath)) {
                                if (FileSystemSafety.IsReadableLocalFile(wavPath) && new FileInfo(wavPath).Length > 44) {
                                    try {
                                        using (var waveStream = Wave.OpenFile(wavPath)) {
                                            var cachedSamples = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                                            if (!hasVoicedPhones || HasAudibleSignal(cachedSamples)) {
                                                result.samples = cachedSamples;
                                                Renderers.PutCachedPcm(wavPath, cachedSamples);
                                            } else {
                                                Renderers.RemoveCachedPcm(wavPath);
                                                try { File.Delete(wavPath); } catch { }
                                            }
                                        }
                                    } catch (Exception e) {
                                        Log.Error(e, "Failed to read cached render, re-rendering.");
                                    }
                                }
                            }
                        }
                        if (result.samples == null) {
                            try {
                                var rendered = InvokeDiffsinger(phrase, depth, steps, cancellation, renderEvents);
                                if (rendered != null) {
                                    result.samples = rendered;
                                    // Never poison RAM or disk WAV cache with an all-zero silent render for voiced phrases.
                                    if (!hasVoicedPhones || HasAudibleSignal(rendered)) {
                                        Renderers.PutCachedPcm(wavPath, rendered);
                                        lock (Renderers.GetCacheLock(wavPath)) {
                                            Renderers.WriteWavAtomic(wavPath, rendered);
                                        }
                                    }
                                }
                            } catch (Exception ex) when (ex is not MissingPackageException && ex is not OperationCanceledException) {
                                Log.Error(ex, $"DiffSinger render failed for phrase at {phrase.positionMs}ms: {ex.Message}");
                                NotifyRenderErrorThrottled(ex.Message);
                                int sampleCount = Math.Max(1024, (int)(result.estimatedLengthMs * 44.1));
                                result.samples = new float[sampleCount];
                            }
                        }
                    } finally {
                        if (serializeGpu) {
                            Monitor.Exit(lockObj);
                        }
                    }
                }
                if (result.samples != null) {
                    Renderers.ApplyDynamics(phrase, result);
                }
                progress.Complete(phrase.phones.Length, progressInfo);
                return result;
            });
            return task;
        }
        /*result format: 
        result.samples: Rendered audio, float[]
        leadingMs、positionMs、estimatedLengthMs: timeaxis layout in Ms, double
         */

        float[]? InvokeDiffsinger(RenderPhrase phrase, double depth, int steps, CancellationTokenSource cancellation, RenderPhraseEvents? renderEvents) {
            var singer = phrase.singer as DiffSingerSinger;
            if (singer == null) {
                return null;
            }
            // Check if dsconfig.yaml has required acoustic & phoneme keys (vocoder may be bundled in dsvocoder or auto-resolved).
            if (String.IsNullOrEmpty(singer.dsConfig.acoustic) ||
                String.IsNullOrEmpty(singer.dsConfig.phonemes)) {
                if (singer.Errors.Count > 0) {
                    throw new Exception(singer.Errors[0]);
                }
                throw new Exception("Invalid dsconfig.yaml. Please ensure that dsconfig.yaml contains keys \"acoustic\" and \"phonemes\".");
            }

            var vocoder = singer.getVocoder();
            string vocoderMelBase = (vocoder.mel_base ?? "10").Trim().ToLowerInvariant();
            string acousticMelBase = (singer.dsConfig.mel_base ?? "10").Trim().ToLowerInvariant();
            string vocoderMelScale = (vocoder.mel_scale ?? "slaney").Trim().ToLowerInvariant();
            string acousticMelScale = (singer.dsConfig.mel_scale ?? "slaney").Trim().ToLowerInvariant();
            //mel specification validity checks
            //num_mel_bins must be a sane vocoder value. This is a hard-coded
            //upper bound (see DsVocoderConfig.MaxMelBins): voicebank authors
            //cannot override it. Not checking this lets a malformed vocoder
            //smuggle in a non-vocoder onnx model that requires an unusually
            //large mel tensor for inputs.
            if (vocoder.num_mel_bins < 1 || vocoder.num_mel_bins > DsVocoderConfig.MaxMelBins) {
                throw new Exception(
                    $"Vocoder num_mel_bins must be between 1 and {DsVocoderConfig.MaxMelBins}, but got {vocoder.num_mel_bins}");
            }
            if (singer.dsConfig.num_mel_bins < 1 || singer.dsConfig.num_mel_bins > DsVocoderConfig.MaxMelBins) {
                throw new Exception(
                    $"Acoustic model num_mel_bins must be between 1 and {DsVocoderConfig.MaxMelBins}, but got {singer.dsConfig.num_mel_bins}");
            }
            //mel base must be 10 or e
            if (vocoderMelBase != "10" && vocoderMelBase != "e") {
                throw new Exception(
                    $"Mel base must be \"10\" or \"e\", but got \"{vocoder.mel_base}\" from vocoder");
            }
            if (acousticMelBase != "10" && acousticMelBase != "e") {
                throw new Exception(
                    $"Mel base must be \"10\" or \"e\", but got \"{singer.dsConfig.mel_base}\" from acoustic model");
            }
            //mel scale must be slaney or htk
            if (vocoderMelScale != "slaney" && vocoderMelScale != "htk") {
                throw new Exception(
                    $"Mel scale must be \"slaney\" or \"htk\", but got \"{vocoder.mel_scale}\" from vocoder");
            }
            if (acousticMelScale != "slaney" && acousticMelScale != "htk") {
                throw new Exception(
                    $"Mel scale must be \"slaney\" or \"htk\", but got \"{singer.dsConfig.mel_scale}\" from acoustic model");
            }
            //mel specification matching checks
            if(vocoder.sample_rate != singer.dsConfig.sample_rate) {
                throw new Exception(
                    $"Vocoder and acoustic model has mismatching sample rate ({vocoder.sample_rate} != {singer.dsConfig.sample_rate})");
            }
            if(vocoder.hop_size != singer.dsConfig.hop_size){
                throw new Exception(
                    $"Vocoder and acoustic model has mismatching hop size ({vocoder.hop_size} != {singer.dsConfig.hop_size})");
            }
            if(vocoder.win_size != singer.dsConfig.win_size){
                throw new Exception(
                    $"Vocoder and acoustic model has mismatching win size ({vocoder.win_size} != {singer.dsConfig.win_size})");
            }
            if(vocoder.fft_size != singer.dsConfig.fft_size){
                throw new Exception(
                    $"Vocoder and acoustic model has mismatching FFT size ({vocoder.fft_size} != {singer.dsConfig.fft_size})");
            }
            if (vocoder.num_mel_bins != singer.dsConfig.num_mel_bins) {
                throw new Exception(
                    $"Vocoder and acoustic model has mismatching mel bins ({vocoder.num_mel_bins} != {singer.dsConfig.num_mel_bins})");
            }
            if (Math.Abs(vocoder.mel_fmin - singer.dsConfig.mel_fmin) > 1e-5) {
                throw new Exception(
                    $"Vocoder and acoustic model has mismatching fmin ({vocoder.mel_fmin} != {singer.dsConfig.mel_fmin})");
            }
            if (Math.Abs(vocoder.mel_fmax - singer.dsConfig.mel_fmax) > 1e-5) {
                throw new Exception(
                    $"Vocoder and acoustic model has mismatching fmax ({vocoder.mel_fmax} != {singer.dsConfig.mel_fmax})");
            }
            if (vocoderMelScale != acousticMelScale) {
                throw new Exception(
                    $"Vocoder and acoustic model has mismatching mel scale ({vocoder.mel_scale} != {singer.dsConfig.mel_scale})");
            }

            var acousticModel = singer.getAcousticSession();
            var frameMs = vocoder.frameMs();
            var frameSec = frameMs / 1000;
            int headFrames = DiffSingerUtils.headFrames;
            int tailFrames = DiffSingerUtils.tailFrames;
            var result = Layout(phrase);
            //acoustic
            //mel = session.run(['mel'], {'tokens': tokens, 'durations': durations, 'f0': f0, 'speedup': speedup})[0]
            //tokens: phoneme index in the phoneme set
            //durations: phoneme duration in frames
            //f0: pitch curve in Hz by frame
            //speedup: Diffusion render speedup, int
            var segments = DiffSingerUtils.PaddedSegments(phrase, frameMs, headFrames, tailFrames);
            var tokens = segments
                .Select(segment => (Int64)singer.PhonemeTokenize(segment.Phoneme))
                .ToList();
            var durations = DiffSingerUtils.PaddedPhoneDurations(phrase, frameMs, headFrames, tailFrames)
                .ToList();
            int totalFrames = durations.Sum();
            float[] f0 = DiffSingerUtils.SampleCurve(phrase, phrase.pitches, 0, frameMs, totalFrames, headFrames, tailFrames, 
                x => MusicMath.ToneToFreq(x * 0.01))
                .Select(f => SanitizeF0Hz((float)f)).ToArray();
            float[] acousticF0 = f0.ToArray();
            DiffSingerUnvoicedConsonantPatch.ApplyAcousticF0(phrase, durations, (float)frameMs, acousticF0);
            float[] shiftedF0 = acousticF0.Zip(DiffSingerUtils.SampleCurve(phrase, phrase.toneShift, 0, frameMs, totalFrames,
                headFrames, tailFrames, x => x),
                (x, d) => SanitizeF0Hz(x * (float)Math.Pow(2, d / 1200))).ToArray();

            var acousticInputs = new List<NamedOnnxValue>();
            acousticInputs.Add(NamedOnnxValue.CreateFromTensor("tokens",
                new DenseTensor<long>(tokens.ToArray(), new int[] { tokens.Count },false)
                .Reshape(new int[] { 1, tokens.Count })));
            acousticInputs.Add(NamedOnnxValue.CreateFromTensor("durations",
                new DenseTensor<long>(durations.Select(x=>(long)x).ToArray(), new int[] { durations.Count }, false)
                .Reshape(new int[] { 1, durations.Count })));
            var f0Tensor = new DenseTensor<float>(acousticF0, new int[] { acousticF0.Length })
                .Reshape(new int[] { 1, acousticF0.Length });
            if (vocoder.pitch_controllable) {
                var shiftedF0Tensor = new DenseTensor<float>(shiftedF0, new int[] { shiftedF0.Length })
                    .Reshape(new int[] { 1, shiftedF0.Length });
                acousticInputs.Add(NamedOnnxValue.CreateFromTensor("f0", shiftedF0Tensor));
            } else {
                acousticInputs.Add(NamedOnnxValue.CreateFromTensor("f0", f0Tensor));
            }

            // sampling acceleration related
            if (singer.dsConfig.useContinuousAcceleration) {
                if (singer.dsConfig.useVariableDepth) {
                    acousticInputs.Add(NamedOnnxValue.CreateFromTensor("depth",
                        new DenseTensor<float>(new float[] {(float)depth}, new int[] { 1 }, false)));
                }
                acousticInputs.Add(NamedOnnxValue.CreateFromTensor("steps",
                    new DenseTensor<long>(new long[] { steps }, new int[] { 1 }, false)));
            } else {
                long speedup;
                if (singer.dsConfig.useVariableDepth) {
                    long int64Depth = Math.Clamp((long)Math.Round(depth * 1000), 1, 1000);
                    speedup = Math.Max(1, int64Depth / steps);
                    int64Depth = Math.Max(speedup, int64Depth / speedup * speedup);  // make sure depth is positive and divisible by speedup
                    acousticInputs.Add(NamedOnnxValue.CreateFromTensor("depth",
                        new DenseTensor<long>(new long[] { int64Depth }, new int[] { 1 }, false)));
                } else {
                    // find a largest integer speedup that are less than 1000 / steps and is a factor of 1000
                    speedup = Math.Max(1, 1000 / steps);
                    while (1000 % speedup != 0 && speedup > 1) {
                        speedup--;
                    }
                }
                acousticInputs.Add(NamedOnnxValue.CreateFromTensor("speedup",
                    new DenseTensor<long>(new long[] { speedup }, new int[] { 1 }, false)));
            }
            //Language id
            if(singer.dsConfig.use_lang_id){
                var langIdByPhone = DiffSingerUtils.PaddedLanguageIds(
                    phrase, frameMs, headFrames, tailFrames,
                    phoneme => (long)singer.languageIds.GetValueOrDefault(
                        DiffSingerUtils.PhonemeLanguage(phoneme), 0));
                var langIdTensor = new DenseTensor<Int64>(langIdByPhone, new int[] { langIdByPhone.Length }, false)
                    .Reshape(new int[] { 1, langIdByPhone.Length });
                acousticInputs.Add(NamedOnnxValue.CreateFromTensor("languages", langIdTensor));
            }
            //speaker
            if(singer.dsConfig.speakers != null && singer.dsConfig.speakers.Count > 0) {
                var speakerEmbedManager = singer.getSpeakerEmbedManager();
                var spkEmbedTensor = speakerEmbedManager.PhraseSpeakerEmbedByFrame(phrase, durations, frameMs, totalFrames, headFrames, tailFrames);
                acousticInputs.Add(NamedOnnxValue.CreateFromTensor("spk_embed", spkEmbedTensor));
            }
            //gender
            //Definition of GENC: 100 = 12 semitones of formant shift, positive GENC means shift down
            if (singer.dsConfig.useKeyShiftEmbed) {
                var range = singer.dsConfig.augmentationArgs?.randomPitchShifting?.range;
                float minShift = (range != null && range.Length >= 2) ? range[0] : -5f;
                float maxShift = (range != null && range.Length >= 2) ? range[1] : 5f;
                var positiveScale = (maxShift == 0) ? 0 : (12 / maxShift / 100);
                var negativeScale = (minShift == 0) ? 0 : (-12 / minShift / 100);
                float[] gender = DiffSingerUtils.SampleCurve(phrase, phrase.gender,
                    0, frameMs, totalFrames, headFrames, tailFrames,
                    x => (x < 0) ? (-x * positiveScale) : (-x * negativeScale))
                    .Select(f => (float)f).ToArray();
                SmoothUserExpressionCurveInPlace(gender);
                var genderTensor = new DenseTensor<float>(gender, new int[] { gender.Length })
                    .Reshape(new int[] { 1, gender.Length });
                acousticInputs.Add(NamedOnnxValue.CreateFromTensor("gender", genderTensor));
            }

            //velocity
            //Definition of VELC: logarithmic scale, Default value 100 = original speed,
            //each 100 increase means speed x2
            if (singer.dsConfig.useSpeedEmbed) {
                var velocityCurve = phrase.curves.FirstOrDefault(curve => curve.Item1 == VELC);
                float[] velocity;
                if (velocityCurve != null) {
                    velocity = DiffSingerUtils.SampleCurve(phrase, velocityCurve.Item2,
                        1, frameMs, totalFrames, headFrames, tailFrames,
                        x => Math.Pow(2, (x - 100) / 100))
                        .Select(f => (float)f).ToArray();
                } else {
                    velocity = Enumerable.Repeat(1f, totalFrames).ToArray();
                }
                var velocityTensor = new DenseTensor<float>(velocity, new int[] { velocity.Length })
                    .Reshape(new int[] { 1, velocity.Length });
                acousticInputs.Add(NamedOnnxValue.CreateFromTensor("velocity", velocityTensor));
            }

            //Variance: Energy, Breathiness, Voicing and Tension
            if(
                singer.dsConfig.useBreathinessEmbed
                || singer.dsConfig.useEnergyEmbed
                || singer.dsConfig.useVoicingEmbed
                || singer.dsConfig.useTensionEmbed) {
                if(!singer.HasVariancePredictor){
                    throw new Exception(
                        "This singer has no variance predictor but its acoustic model requires one.");
                }
                VarianceResult varianceResult;
                lock(singer.SessionLock){
                    if(cancellation.IsCancellationRequested) {
                        return null;
                    }
                    var variancePredictor = singer.getVariancePredictor();
                    if (variancePredictor == null) {
                        throw new Exception(
                            "This singer has no variance predictor but its acoustic model requires one.");
                    }
                    varianceResult = variancePredictor.Process(phrase);
                }
                renderEvents?.ReportRealCurves(BuildRenderedRealCurves(phrase, varianceResult));
                //TODO: let user edit variance curves
                if(singer.dsConfig.useEnergyEmbed){
                    var energyCurve = phrase.curves.FirstOrDefault(curve => curve.Item1 == ENE);
                    float[] userEnergy;
                    if(energyCurve!=null){
                        userEnergy = DiffSingerUtils.SampleCurve(phrase, energyCurve.Item2,
                            0, frameMs, totalFrames, headFrames, tailFrames,
                            x => x).Select(x => (float) x).ToArray();
                        SmoothUserExpressionCurveInPlace(userEnergy);
                    } else{
                        userEnergy = new float[totalFrames];
                    }
                    if (varianceResult.energy == null) {
                        throw new KeyNotFoundException(
                            "The parameter \"energy\" required by acoustic model is not found in variance predictions.");
                    }
                    var predictedEnergy = DiffSingerUtils.ResamplePaddedCurve(
                        varianceResult.energy, totalFrames,
                        varianceResult.headFrames, varianceResult.tailFrames,
                        headFrames, tailFrames,
                        varianceResult.frameMs, frameMs);
                    var energy = predictedEnergy.Zip(userEnergy, (p, u) => DiffSingerUtils.ApplyVarianceDelta(ENE, p, u))
                        .ToArray();
                    acousticInputs.Add(NamedOnnxValue.CreateFromTensor("energy",
                        new DenseTensor<float>(energy, new int[] { energy.Length })
                        .Reshape(new int[] { 1, energy.Length })));
                }
                if(singer.dsConfig.useBreathinessEmbed){
                    var userBreathiness = DiffSingerUtils.SampleCurve(phrase, phrase.breathiness,
                        0, frameMs, totalFrames, headFrames, tailFrames,
                        x => x).Select(x => (float) x).ToArray();
                    SmoothUserExpressionCurveInPlace(userBreathiness);
                    if (varianceResult.breathiness == null) {
                        throw new KeyNotFoundException(
                            "The parameter \"breathiness\" required by acoustic model is not found in variance predictions.");
                    }
                    var predictedBreathiness = DiffSingerUtils.ResamplePaddedCurve(
                        varianceResult.breathiness, totalFrames,
                        varianceResult.headFrames, varianceResult.tailFrames,
                        headFrames, tailFrames,
                        varianceResult.frameMs, frameMs);
                    var breathiness = predictedBreathiness.Zip(userBreathiness,
                            (p, u) => DiffSingerUtils.ApplyVarianceDelta(Format.Ustx.BREC, p, u))
                        .ToArray();
                    acousticInputs.Add(NamedOnnxValue.CreateFromTensor("breathiness",
                        new DenseTensor<float>(breathiness, new int[] { breathiness.Length })
                        .Reshape(new int[] { 1, breathiness.Length })));
                }
                if(singer.dsConfig.useVoicingEmbed){
                    var userVoicing = DiffSingerUtils.SampleCurve(phrase, phrase.voicing,
                        0, frameMs, totalFrames, headFrames, tailFrames,
                        x => x).Select(x => (float) x).ToArray();
                    SmoothUserExpressionCurveInPlace(userVoicing);
                    if (varianceResult.voicing == null) {
                        throw new KeyNotFoundException(
                            "The parameter \"voicing\" required by acoustic model is not found in variance predictions.");
                    }
                    var predictedVoicing = DiffSingerUtils.ResamplePaddedCurve(
                        varianceResult.voicing, totalFrames,
                        varianceResult.headFrames, varianceResult.tailFrames,
                        headFrames, tailFrames,
                        varianceResult.frameMs, frameMs);
                    var voicing = predictedVoicing.Zip(userVoicing,
                            (p, u) => DiffSingerUtils.ApplyVarianceDelta(Format.Ustx.VOIC, p, u))
                        .ToArray();
                    acousticInputs.Add(NamedOnnxValue.CreateFromTensor("voicing",
                        new DenseTensor<float>(voicing, new int[] { voicing.Length })
                        .Reshape(new int[] { 1, voicing.Length })));
                }
                if(singer.dsConfig.useTensionEmbed){
                    var userTension = DiffSingerUtils.SampleCurve(phrase, phrase.tension,
                        0, frameMs, totalFrames, headFrames, tailFrames,
                        x => x).Select(x => (float) x).ToArray();
                    SmoothUserExpressionCurveInPlace(userTension);
                    if (varianceResult.tension == null) {
                        throw new KeyNotFoundException(
                            "The parameter \"tension\" required by acoustic model is not found in variance predictions.");
                    }
                    var predictedTension = DiffSingerUtils.ResamplePaddedCurve(
                        varianceResult.tension, totalFrames,
                        varianceResult.headFrames, varianceResult.tailFrames,
                        headFrames, tailFrames,
                        varianceResult.frameMs, frameMs);
                    var tension = predictedTension.Zip(userTension,
                            (p, u) => DiffSingerUtils.ApplyVarianceDelta(Format.Ustx.TENC, p, u))
                        .ToArray();
                    acousticInputs.Add(NamedOnnxValue.CreateFromTensor("tension",
                        new DenseTensor<float>(tension, new int[] { tension.Length })
                        .Reshape(new int[] { 1, tension.Length })));
                }
            }
            Onnx.VerifyInputNames(acousticModel, acousticInputs);
            bool hasVoicedPhones = HasVoicedPhonemes(phrase);
            var acousticCache = Preferences.Default.DiffSingerTensorCache
                ? new DiffSingerCache(singer.acousticHash, acousticInputs)
                : null;
            var cachedAcousticOutputs = acousticCache?.Load();
            Tensor<float>? mel = null;
            if (cachedAcousticOutputs != null) {
                var rawMel = cachedAcousticOutputs.First().AsTensor<float>();
                if (IsTensorFinite(rawMel)) {
                    mel = vocoderMelBase != acousticMelBase ? rawMel.Clone() : rawMel;
                } else {
                    Log.Warning("Cached acoustic mel tensor contains non-finite values; deleting cache and re-running.");
                    acousticCache?.Delete();
                }
            }
            if (mel == null) {
                bool retryAcousticOnCpu = false;
                singer.SessionRwLock.EnterReadLock();
                try {
                    if (cancellation.IsCancellationRequested) {
                        return null;
                    }
                    using var runResults = acousticModel.Run(acousticInputs);
                    var candidateMel = runResults.First().AsTensor<float>().Clone();
                    if (!IsTensorFinite(candidateMel) && !Onnx.IsCpuRunner()) {
                        Log.Warning("DirectML/GPU acoustic model produced NaN/Infinity mel values; falling back to CPU.");
                        retryAcousticOnCpu = true;
                    } else {
                        if (acousticCache != null && IsTensorFinite(candidateMel)) {
                            acousticCache.Save(runResults.Cast<NamedOnnxValue>().ToList());
                            phrase.AddCacheFile(acousticCache.Filename);
                        }
                        mel = candidateMel;
                    }
                } catch (Exception ex) when (!Onnx.IsCpuRunner() && ex is not OperationCanceledException) {
                    Log.Warning(ex, "DirectML/GPU acoustic Run() failed; falling back to CPU session.");
                    retryAcousticOnCpu = true;
                } finally {
                    singer.SessionRwLock.ExitReadLock();
                }

                if (retryAcousticOnCpu) {
                    if (cancellation.IsCancellationRequested) {
                        return null;
                    }
                    acousticModel = singer.RecreateAcousticSessionOnCpu();
                    singer.SessionRwLock.EnterReadLock();
                    try {
                        using var cpuRunResults = acousticModel.Run(acousticInputs);
                        mel = cpuRunResults.First().AsTensor<float>().Clone();
                        if (acousticCache != null && IsTensorFinite(mel)) {
                            acousticCache.Save(cpuRunResults.Cast<NamedOnnxValue>().ToList());
                            phrase.AddCacheFile(acousticCache.Filename);
                        }
                    } finally {
                        singer.SessionRwLock.ExitReadLock();
                    }
                }
            }
            if (mel == null) {
                return null;
            }
            // Mel transforms for different mel base (fast contiguous span scaling).
            if (vocoderMelBase != acousticMelBase) {
                float k = (vocoderMelBase == "e" && acousticMelBase == "10") ? 2.3025851f : 0.43429448f;
                if (mel is DenseTensor<float> denseMel) {
                    var span = denseMel.Buffer.Span;
                    for (int i = 0; i < span.Length; ++i) {
                        span[i] *= k;
                    }
                } else {
                    for (int b = 0; b < mel.Dimensions[0]; ++b) {
                        for (int t = 0; t < mel.Dimensions[1]; ++t) {
                            for (int c = 0; c < mel.Dimensions[2]; ++c) {
                                mel[b, t, c] *= k;
                            }
                        }
                    }
                }
            }
            // Vocoder: waveform = session.run(['waveform'], {'mel': mel, 'f0': f0})[0]
            var vocoderInputs = new List<NamedOnnxValue> {
                NamedOnnxValue.CreateFromTensor("mel", mel),
                NamedOnnxValue.CreateFromTensor("f0",
                    new DenseTensor<float>(f0, new int[] { f0.Length })
                    .Reshape(new int[] { 1, f0.Length })),
            };
            var vocoderCache = Preferences.Default.DiffSingerTensorCache
                ? new DiffSingerCache(vocoder.hash, vocoderInputs)
                : null;
            var cachedVocoderOutputs = vocoderCache?.Load();
            float[]? samples = null;
            if (cachedVocoderOutputs != null) {
                var samplesTensor = cachedVocoderOutputs.First().AsTensor<float>();
                var cachedSamples = ValidateAndExtractVocoderSamples(samplesTensor);
                if (!hasVoicedPhones || HasAudibleFiniteSignal(cachedSamples)) {
                    samples = cachedSamples;
                } else {
                    Log.Warning("Cached vocoder output is silent/non-finite; deleting cache and re-running.");
                    vocoderCache?.Delete();
                }
            }
            if (samples == null) {
                bool retryVocoderOnCpu = false;
                singer.SessionRwLock.EnterReadLock();
                try {
                    if (cancellation.IsCancellationRequested) {
                        return null;
                    }
                    using var vocoderRunResults = vocoder.session.Run(vocoderInputs);
                    var samplesTensor = vocoderRunResults.First().AsTensor<float>();
                    var candidateSamples = ValidateAndExtractVocoderSamples(samplesTensor);
                    if (hasVoicedPhones && !HasAudibleFiniteSignal(candidateSamples) && !Onnx.IsCpuRunner()) {
                        Log.Warning("DirectML/GPU vocoder produced silent/NaN waveform; falling back to CPU vocoder.");
                        retryVocoderOnCpu = true;
                    } else {
                        if (vocoderCache != null && (!hasVoicedPhones || HasAudibleFiniteSignal(candidateSamples))) {
                            vocoderCache.Save(vocoderRunResults.Cast<NamedOnnxValue>().ToList());
                            phrase.AddCacheFile(vocoderCache.Filename);
                        }
                        samples = candidateSamples;
                    }
                } catch (Exception ex) when (!Onnx.IsCpuRunner() && ex is not OperationCanceledException) {
                    Log.Warning(ex, "DirectML/GPU vocoder Run() failed; falling back to CPU vocoder.");
                    retryVocoderOnCpu = true;
                } finally {
                    singer.SessionRwLock.ExitReadLock();
                }

                if (retryVocoderOnCpu) {
                    if (cancellation.IsCancellationRequested) {
                        return null;
                    }
                    vocoder = singer.RecreateVocoderOnCpu();
                    singer.SessionRwLock.EnterReadLock();
                    try {
                        using var cpuVocoderResults = vocoder.session.Run(vocoderInputs);
                        var samplesTensor = cpuVocoderResults.First().AsTensor<float>();
                        samples = ValidateAndExtractVocoderSamples(samplesTensor);
                        if (vocoderCache != null && (!hasVoicedPhones || HasAudibleFiniteSignal(samples))) {
                            vocoderCache.Save(cpuVocoderResults.Cast<NamedOnnxValue>().ToList());
                            phrase.AddCacheFile(vocoderCache.Filename);
                        }
                    } finally {
                        singer.SessionRwLock.ExitReadLock();
                    }
                }
            }
            if (samples == null) {
                return null;
            }
            SanitizeAndPolishVocoderOutput(samples, vocoder.sample_rate);
            if (vocoder.sample_rate != 44100 && vocoder.sample_rate > 0) {
                samples = ResampleMonoTo44100(samples, vocoder.sample_rate);
            }
            return samples;
        }

        static void NotifyRenderErrorThrottled(string errorMessage) {
            long now = DateTime.UtcNow.Ticks;
            long prev = Interlocked.Read(ref lastErrorNotifyTicks);
            if (now - prev > TimeSpan.FromSeconds(5).Ticks &&
                Interlocked.CompareExchange(ref lastErrorNotifyTicks, now, prev) == prev) {
                DocManager.Inst.ExecuteCmd(new UserMessageNotification($"⚠️ DiffSinger เรนเดอร์ไม่สำเร็จ: {errorMessage}"));
            }
        }

        static bool HasVoicedPhonemes(RenderPhrase phrase) {
            return phrase.phones != null && phrase.phones.Any(p =>
                !string.IsNullOrWhiteSpace(p.phoneme) && p.phoneme != "SP");
        }

        static bool IsTensorFinite(Tensor<float> tensor) {
            if (tensor is DenseTensor<float> dense) {
                var span = dense.Buffer.Span;
                for (int i = 0; i < span.Length; ++i) {
                    if (!float.IsFinite(span[i])) {
                        return false;
                    }
                }
                return span.Length > 0;
            }
            foreach (var v in tensor) {
                if (!float.IsFinite(v)) {
                    return false;
                }
            }
            return tensor.Length > 0;
        }

        static bool HasAudibleSignal(float[]? samples) {
            if (samples == null || samples.Length == 0) {
                return false;
            }
            for (int i = 0; i < samples.Length; ++i) {
                float s = samples[i];
                if (float.IsFinite(s) && MathF.Abs(s) > 1e-6f) {
                    return true;
                }
            }
            return false;
        }

        static bool HasAudibleFiniteSignal(float[]? samples) {
            if (samples == null || samples.Length == 0) {
                return false;
            }
            int nonFiniteCount = 0;
            bool hasSignal = false;
            for (int i = 0; i < samples.Length; ++i) {
                float s = samples[i];
                if (!float.IsFinite(s)) {
                    nonFiniteCount++;
                    if (nonFiniteCount > samples.Length / 10) {
                        return false;
                    }
                } else if (!hasSignal && MathF.Abs(s) > 1e-6f) {
                    hasSignal = true;
                }
            }
            return hasSignal;
        }

        static float[] ValidateAndExtractVocoderSamples(Tensor<float> samplesTensor) {
            if (DiffSingerUtils.ValidateShape(samplesTensor, new int[] { 1, -1 }) ||
                DiffSingerUtils.ValidateShape(samplesTensor, new int[] { 1, 1, -1 }) ||
                DiffSingerUtils.ValidateShape(samplesTensor, new int[] { -1 })) {
                return samplesTensor.ToArray();
            }
            throw new Exception($"The shape of vocoder output should be (1, length), (1, 1, length), or (length), but the actual shape is {DiffSingerUtils.ShapeString(samplesTensor)}");
        }

        static float[] ResampleMonoTo44100(float[] input, int srcSampleRate) {
            if (input.Length == 0 || srcSampleRate == 44100 || srcSampleRate <= 0) {
                return input;
            }
            int outLength = Math.Max(1, (int)Math.Round(input.Length * (44100.0 / srcSampleRate)));
            var output = new float[outLength];
            double ratio = (double)(input.Length - 1) / Math.Max(1, outLength - 1);
            for (int i = 0; i < outLength; ++i) {
                double srcPos = i * ratio;
                int idx0 = (int)srcPos;
                int idx1 = Math.Min(idx0 + 1, input.Length - 1);
                float frac = (float)(srcPos - idx0);
                output[i] = input[idx0] + (input[idx1] - input[idx0]) * frac;
            }
            return output;
        }

        static float SanitizeF0Hz(float hz) {
            if (!float.IsFinite(hz) || hz <= 0f) {
                return 65.40639f; // Safe C2 fallback prevents vocoder NaN blowups.
            }
            return Math.Clamp(hz, 16.35f, 4186.0f);
        }

        /// <summary>
        /// Applies a lightweight 3-tap Gaussian smoothing pass ([0.2, 0.6, 0.2]) to non-constant user
        /// expression curves so stepped piano-roll edits sound natural without altering untouched flats.
        /// </summary>
        internal static void SmoothUserExpressionCurveInPlace(float[] curve) {
            if (curve == null || curve.Length < 3) {
                return;
            }
            float first = curve[0];
            bool hasVariation = false;
            for (int i = 1; i < curve.Length; ++i) {
                if (MathF.Abs(curve[i] - first) > 1e-4f) {
                    hasVariation = true;
                    break;
                }
            }
            if (!hasVariation) {
                return;
            }
            float prev = curve[0];
            for (int i = 1; i < curve.Length - 1; ++i) {
                float curr = curve[i];
                float next = curve[i + 1];
                curve[i] = 0.2f * prev + 0.6f * curr + 0.2f * next;
                prev = curr;
            }
        }

        /// <summary>
        /// Scrubs NaN/Infinity samples, applies a transparent soft-knee limiter above 0.98 to prevent
        /// harsh digital clipping on high-energy phrases, and adds a 3 ms cosine micro-fade inside
        /// the head/tail SP padding so phrase boundaries never click.
        /// </summary>
        internal static void SanitizeAndPolishVocoderOutput(float[] samples, int sampleRate) {
            if (samples == null || samples.Length == 0) {
                return;
            }
            const float knee = 0.98f;
            const float headroom = 1.0f - knee;
            for (int i = 0; i < samples.Length; ++i) {
                float s = samples[i];
                if (!float.IsFinite(s)) {
                    samples[i] = 0f;
                    continue;
                }
                float abs = MathF.Abs(s);
                if (abs > knee) {
                    float excess = (abs - knee) / headroom;
                    float limited = knee + headroom * MathF.Tanh(excess);
                    samples[i] = MathF.CopySign(limited, s);
                }
            }
            int fadeSamples = Math.Min(samples.Length / 4, Math.Max(16, (int)Math.Round(sampleRate * 0.003)));
            for (int i = 0; i < fadeSamples; ++i) {
                float gain = 0.5f * (1f - MathF.Cos(MathF.PI * i / fadeSamples));
                samples[i] *= gain;
                samples[samples.Length - 1 - i] *= gain;
            }
        }

        public RenderPitchResult LoadRenderedPitch(RenderPhrase phrase) {
            return LoadRenderedPitch(phrase, pitchSteps: null);
        }

        public RenderPitchResult LoadRenderedPitch(RenderPhrase phrase, double? pitchSteps, bool fastRealtime = false) {
            DiffSingerSinger singer = (DiffSingerSinger) phrase.singer;
            if (!singer.HasPitchPredictor) {
                throw new Exception("This singer has no pitch predictor.");
            }
            using var dmlScope = Onnx.EnterDmlScope();
            // Use the reference inside SessionLock so a concurrent FreeMemory cannot dispose it first.
            lock (singer.SessionLock) {
                return singer.getPitchPredictor()!.Process(phrase, pitchSteps, fastRealtime);
            }
        }

        public RenderPitchResult? LoadRenderedPitch(RenderPhrase phrase, HashSet<int> selectedNotePositions) {
            return LoadRenderedPitch(phrase, selectedNotePositions, pitchSteps: null, fastRealtime: false, forceLocalRetake: false);
        }

        /// <summary>Live pitch: partial retake for changed notes with fast sampling settings.</summary>
        internal RenderPitchResult? LoadRenderedPitchLive(
            RenderPhrase phrase, HashSet<int> selectedNotePositions, double pitchSteps, bool fastRealtime) {
            return LoadRenderedPitch(phrase, selectedNotePositions, pitchSteps, fastRealtime, forceLocalRetake: true);
        }

        RenderPitchResult? LoadRenderedPitch(
            RenderPhrase phrase,
            HashSet<int> selectedNotePositions,
            double? pitchSteps,
            bool fastRealtime,
            bool forceLocalRetake) {
            if (!forceLocalRetake && !Preferences.Default.DiffSingerLocalRetaking) {
                return LoadRenderedPitch(phrase, pitchSteps, fastRealtime);
            }
            DiffSingerSinger singer = (DiffSingerSinger) phrase.singer;
            if (!singer.HasPitchPredictor) {
                throw new Exception("This singer has no pitch predictor.");
            }
            using var dmlScope = Onnx.EnterDmlScope();
            // Retake only makes sense for notes that own frames in the pitch
            // timeline. A failed note is still in phrase.notes (as pitch context),
            // but it is excluded from the model's note sequence, so selecting it
            // must not produce an all-false retake mask.
            var includedNotes = DiffSingerUtils.NotesForPitch(phrase);
            var noteRelativePositions = includedNotes.Select(note => note.position).ToArray();
            var includedRetakeIndexes = DiffSingerRetake.MapSelectedPositionsToNoteIndexes(
                phrase.position, noteRelativePositions, selectedNotePositions);
            if (!forceLocalRetake && !Preferences.Default.DiffSingerLocalRetaking) {
                return LoadRenderedPitch(phrase, pitchSteps, fastRealtime);
            }
            lock (singer.SessionLock) {
                var pitchPredictor = singer.getPitchPredictor()!;
                if (selectedNotePositions == null || selectedNotePositions.Count == 0
                    || includedRetakeIndexes.Count == includedNotes.Length) {
                    return pitchPredictor.Process(phrase, pitchSteps, fastRealtime);
                }
                if (includedRetakeIndexes.Count == 0) {
                    return null;
                }
                var retakeNoteIndexes = new HashSet<int>();
                for (int i = 0; i < includedNotes.Length; ++i) {
                    if (includedRetakeIndexes.Contains(i)) {
                        retakeNoteIndexes.Add(Array.IndexOf(phrase.notes, includedNotes[i]));
                    }
                }
                var frameMs = pitchPredictor.FrameMs;
                int headFrames = DiffSingerUtils.headFrames;
                int tailFrames = DiffSingerUtils.tailFrames;
                var ph_dur = DiffSingerUtils.PaddedPhoneDurations(phrase, frameMs, headFrames, tailFrames);
                int totalFrames = ph_dur.Sum();
                var existingPitch = DiffSingerUtils.SampleCurve(phrase, phrase.pitches, 0, frameMs, totalFrames, headFrames, tailFrames,
                    x => x * 0.01).Select(f => (float)f).ToArray();
                return pitchPredictor.Process(phrase, pitchSteps, fastRealtime, retakeNoteIndexes, existingPitch);
            }
        }

        public void ScheduleRealCurveRefresh(UProject project, UVoicePart part, UCommand command) {
            DiffSingerRealCurveScheduler.TrySchedule(project, part, command);
        }

        public List<RenderRealCurveResult> LoadRenderedRealCurves(RenderPhrase phrase) {
            if (!Preferences.Default.DiffSingerTensorCache) {
                throw new Exception("Please enable DiffSinger tensor cache and re-render the phrase to display correct base curves.");
            }
            DiffSingerSinger singer = (DiffSingerSinger) phrase.singer;
            if (!singer.HasVariancePredictor) {
                return new List<RenderRealCurveResult>(0);
            }
            using var dmlScope = Onnx.EnterDmlScope();
            // Use the reference inside SessionLock so a concurrent FreeMemory cannot dispose it first.
            lock (singer.SessionLock) {
                var result = singer.getVariancePredictor()!.Process(phrase);
                return BuildRenderedRealCurves(phrase, result);
            }
        }

        internal static bool ShouldRefreshRealCurvesOnCurveEdit(string abbr) {
            return abbr == ENE ||
                abbr == Format.Ustx.BREC ||
                abbr == Format.Ustx.VOIC ||
                abbr == Format.Ustx.TENC;
        }

        public static bool TryBuildAcousticF0PatchPreview(RenderPhrase phrase, out float frameMs, out float[] acousticF0Hz) {
            return DiffSingerUnvoicedConsonantPatch.TryBuildAcousticF0Preview(phrase, out frameMs, out acousticF0Hz);
        }

        private List<RenderRealCurveResult> BuildRenderedRealCurves(RenderPhrase phrase, VarianceResult result) {
            var frameMs = result.frameMs;
            var headFrames = result.headFrames;
            var tailFrames = result.tailFrames;
            var startMs = phrase.positionMs - headFrames * frameMs;
            var realCurves = new (string, float[], float[]?, Func<float, float>)[] {
                (
                    ENE, result.energy ?? Array.Empty<float>(),
                    phrase.curves.FirstOrDefault(curve => curve.Item1 == ENE)?.Item2
                    ?? Array.Empty<float>(),
                    x => Math.Clamp(x, -96f, 0f) / 96f + 1f
                ),
                (
                    Format.Ustx.BREC, result.breathiness ?? Array.Empty<float>(), phrase.breathiness,
                    x => Math.Clamp(x, -96f, 0f) / 96f + 1f
                ),
                (
                    Format.Ustx.VOIC, result.voicing ?? Array.Empty<float>(), phrase.voicing,
                    x => Math.Clamp(x, -96f, 0f) / 96f + 1f
                ),
                (
                    Format.Ustx.TENC, result.tension ?? Array.Empty<float>(), phrase.tension,
                    x => Math.Clamp(x, -10f, 10f) / 20f + 0.5f
                ),
            }.Select(t => {
                var abbr = t.Item1;
                var realCurve = t.Item2;
                if (realCurve.Length == 0) {
                    return new RenderRealCurveResult {
                        abbr = abbr,
                        ticks = Array.Empty<float>(),
                        values = Array.Empty<float>(),
                    };
                }
                var deltaCurve = DiffSingerUtils.SampleCurve(
                    phrase, t.Item3, 0, frameMs, realCurve.Length,
                    headFrames, tailFrames, x => x)
                    .Select(x => (float)x)
                    .ToArray();
                var normFunc = t.Item4;
                return new RenderRealCurveResult {
                    abbr = abbr,
                    ticks = Enumerable.Range(0, realCurve.Length)
                        .Select(i => (float)phrase.timeAxis.MsPosToTickPos(startMs + i * frameMs) - phrase.position)
                        .ToArray(),
                    values = realCurve.Zip(deltaCurve, varianceDeltaFunctions[abbr])
                        .Select(normFunc)
                        .ToArray()
                };
            }).ToList();
            return realCurves;
        }

        public UExpressionDescriptor[] GetSuggestedExpressions(USinger singer, URenderSettings renderSettings) {
            var result = new List<UExpressionDescriptor> {
                //velocity
                new UExpressionDescriptor{
                    name="velocity (curve)",
                    abbr=VELC,
                    type=UExpressionType.Curve,
                    min=0,
                    max=200,
                    defaultValue=100,
                    isFlag=false,
                },
                //energy
                new UExpressionDescriptor{
                    name="energy (curve)",
                    abbr=ENE,
                    type=UExpressionType.Curve,
                    min=-100,
                    max=100,
                    defaultValue=0,
                    isFlag=false,
                },
                //expressiveness
                new UExpressionDescriptor {
                    name = "pitch expressiveness (curve)",
                    abbr = PEXP,
                    type = UExpressionType.Curve,
                    min = 0,
                    max = 100,
                    defaultValue = 100,
                    isFlag = false
                },
            };
            //speakers and optional DiffSinger acoustic/variance expressions
            var dsSinger = singer as DiffSingerSinger;
            if (dsSinger != null && dsSinger.dsConfig != null) {
                if (dsSinger.dsConfig.useKeyShiftEmbed) {
                    result.Add(new UExpressionDescriptor {
                        name = "gender (curve)",
                        abbr = Format.Ustx.GENC,
                        type = UExpressionType.Curve,
                        min = -100,
                        max = 100,
                        defaultValue = 0,
                        isFlag = false,
                    });
                    result.Add(new UExpressionDescriptor {
                        name = "tone shift (curve)",
                        abbr = Format.Ustx.SHFC,
                        type = UExpressionType.Curve,
                        min = -1200,
                        max = 1200,
                        defaultValue = 0,
                        isFlag = false,
                    });
                }
                if (dsSinger.dsConfig.useBreathinessEmbed) {
                    result.Add(new UExpressionDescriptor {
                        name = "breathiness (curve)",
                        abbr = Format.Ustx.BREC,
                        type = UExpressionType.Curve,
                        min = -100,
                        max = 100,
                        defaultValue = 0,
                        isFlag = false,
                    });
                }
                if (dsSinger.dsConfig.useVoicingEmbed) {
                    result.Add(new UExpressionDescriptor {
                        name = "voicing (curve)",
                        abbr = Format.Ustx.VOIC,
                        type = UExpressionType.Curve,
                        min = 0,
                        max = 100,
                        defaultValue = 100,
                        isFlag = false,
                    });
                }
                if (dsSinger.dsConfig.useTensionEmbed) {
                    result.Add(new UExpressionDescriptor {
                        name = "tension (curve)",
                        abbr = Format.Ustx.TENC,
                        type = UExpressionType.Curve,
                        min = -100,
                        max = 100,
                        defaultValue = 0,
                        isFlag = false,
                    });
                }
                if (dsSinger.dsConfig.speakers != null && dsSinger.dsConfig.speakers.Count > 0) {
                    result.AddRange(Enumerable.Zip(
                        dsSinger.Subbanks,
                        Enumerable.Range(1, dsSinger.Subbanks.Count),
                        (subbank, index) => new UExpressionDescriptor {
                            name = $"voice color {subbank.Color}",
                            abbr = VoiceColorHeader + index.ToString("D2"),
                            type = UExpressionType.Curve,
                            min = 0,
                            max = 100,
                            defaultValue = 0,
                            isFlag = false,
                        }));
                }
            }

            return result.ToArray();
        }

        public override string ToString() => Renderers.DIFFSINGER;
    }
}
