// ============================================================================
// Date         : 15/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : DiffSingerSpeakerEmbedManager.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/DiffSinger/DiffSingerSpeakerEmbedManager.cs
// Description  : Thread-safe, zero-NumSharp-churn DiffSinger speaker embedding manager with fast contiguous float matrix blending and case-insensitive subbank suffix fallback.
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.ML.OnnxRuntime.Tensors;
using NumSharp;
using Serilog;

using OpenUtau.Core.Render;

namespace OpenUtau.Core.DiffSinger {
    public class DiffSingerSpeakerEmbedManager {
        readonly DsConfig dsConfig;
        readonly string rootPath;
        readonly object embedLock = new object();
        public NDArray? speakerEmbeds = null;
        float[][]? cachedSpeakerVectors = null;
        const string VoiceColorHeader = DiffSingerUtils.VoiceColorHeader;

        public DiffSingerSpeakerEmbedManager(DsConfig dsConfig, string rootPath) {
            this.dsConfig = dsConfig;
            this.rootPath = rootPath;
        }

        float[] LoadSpeakerVector(string speaker) {
            string path = Path.Join(rootPath, speaker + ".emb");
            if (!File.Exists(path)) {
                throw new Exception($"Speaker embed file {path} not found");
            }
            var vec = new float[dsConfig.hiddenSize];
            using var reader = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read));
            for (int i = 0; i < dsConfig.hiddenSize; ++i) {
                vec[i] = reader.ReadSingle();
            }
            return vec;
        }

        public NDArray loadSpeakerEmbed(string speaker) {
            return np.array<float>(LoadSpeakerVector(speaker));
        }

        float[][] GetSpeakerVectors() {
            if (cachedSpeakerVectors != null) {
                return cachedSpeakerVectors;
            }
            lock (embedLock) {
                if (cachedSpeakerVectors != null) {
                    return cachedSpeakerVectors;
                }
                if (dsConfig.speakers == null || dsConfig.speakers.Count == 0) {
                    throw new InvalidOperationException("Speaker embeddings are not configured.");
                }
                var vectors = new float[dsConfig.speakers.Count][];
                for (int spkId = 0; spkId < dsConfig.speakers.Count; ++spkId) {
                    vectors[spkId] = LoadSpeakerVector(dsConfig.speakers[spkId]);
                }
                cachedSpeakerVectors = vectors;
                return vectors;
            }
        }

        public NDArray? getSpeakerEmbeds() {
            if (speakerEmbeds != null) {
                return speakerEmbeds;
            }
            lock (embedLock) {
                if (speakerEmbeds == null) {
                    if (dsConfig.speakers == null || dsConfig.speakers.Count == 0) {
                        return null;
                    }
                    var vectors = GetSpeakerVectors();
                    var embeds = np.zeros<float>(dsConfig.hiddenSize, dsConfig.speakers.Count);
                    for (int spkId = 0; spkId < dsConfig.speakers.Count; ++spkId) {
                        embeds[":", spkId] = np.array<float>(vectors[spkId]);
                    }
                    speakerEmbeds = embeds;
                }
                return speakerEmbeds;
            }
        }

        public bool IsVoiceColorCurve(string abbr, out int subBankId) {
            subBankId = 0;
            if (abbr.StartsWith(VoiceColorHeader) && int.TryParse(abbr.Substring(2), out subBankId)) {
                subBankId -= 1;
                return true;
            }
            return false;
        }

        static readonly HashSet<string> warnedMissingSpeakerSuffixes = new();

        public int getSpeakerIndexBySuffix(string suffix) {
            if (dsConfig.speakers == null || dsConfig.speakers.Count == 0) {
                throw new InvalidOperationException(
                    "Subbanks are defined in character.yaml but \"speakers\" is empty in dsconfig.yaml.");
            }
            string safeSuffix = suffix ?? string.Empty;
            var speakerIndex = dsConfig.speakers.IndexOf(safeSuffix);
            if (speakerIndex >= 0) {
                return speakerIndex;
            }
            speakerIndex = dsConfig.speakers.FindIndex(s => string.Equals(s, safeSuffix, StringComparison.OrdinalIgnoreCase));
            if (speakerIndex >= 0) {
                return speakerIndex;
            }
            var sfSegs = safeSuffix.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            speakerIndex = dsConfig.speakers.FindIndex(s => {
                var spSegs = s.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return sfSegs.Length <= spSegs.Length
                    && spSegs[^sfSegs.Length..].SequenceEqual(sfSegs, StringComparer.OrdinalIgnoreCase);
            });
            if (speakerIndex >= 0) {
                return speakerIndex;
            }
            var fallback = dsConfig.speakers[0];
            var warnKey = $"{rootPath}|{safeSuffix}|{fallback}";
            lock (warnedMissingSpeakerSuffixes) {
                if (warnedMissingSpeakerSuffixes.Add(warnKey)) {
                    Log.Warning(
                        "Speaker suffix \"{Suffix}\" not found in dsConfig.speakers ({Candidates}). Falling back to \"{Fallback}\".",
                        safeSuffix,
                        string.Join(", ", dsConfig.speakers),
                        fallback);
                }
            }
            return 0;
        }

        // Used by phonemizer (duration model)
        public Tensor<float> PhraseSpeakerEmbedByPhone(string[] speakerByPhone) {
            var hiddenSize = dsConfig.hiddenSize;
            var vectors = GetSpeakerVectors();
            var totalPhones = speakerByPhone.Length;
            var output = new float[totalPhones * hiddenSize];
            for (int phoneId = 0; phoneId < totalPhones; ++phoneId) {
                int spkId = getSpeakerIndexBySuffix(speakerByPhone[phoneId]);
                Array.Copy(vectors[spkId], 0, output, phoneId * hiddenSize, hiddenSize);
            }
            return new DenseTensor<float>(output, new int[] { 1, totalPhones, hiddenSize });
        }

        // Used by variance, pitch and acoustic models
        public Tensor<float> PhraseSpeakerEmbedByFrame(RenderPhrase phrase, IList<int> durations, float frameMs, int totalFrames, int headFrames, int tailFrames) {
            var singer = phrase.singer;
            var hiddenSize = dsConfig.hiddenSize;
            var vectors = GetSpeakerVectors();
            int speakerCount = vectors.Length;

            // Default speaker index for each padded frame
            var segments = DiffSingerUtils.PaddedSegments(phrase, frameMs, headFrames, tailFrames);
            var defaultSpkByFrame = new int[totalFrames];
            int currentSpk = phrase.phones.Length > 0 ? getSpeakerIndexBySuffix(phrase.phones[0].suffix) : 0;
            int frameCursor = 0;
            for (int i = 0; i < segments.Count && frameCursor < totalFrames; ++i) {
                if (segments[i].PhoneIndex >= 0) {
                    currentSpk = getSpeakerIndexBySuffix(phrase.phones[segments[i].PhoneIndex].suffix);
                }
                int segFrames = Math.Min(durations[i], totalFrames - frameCursor);
                for (int k = 0; k < segFrames; ++k) {
                    defaultSpkByFrame[frameCursor++] = currentSpk;
                }
            }
            while (frameCursor < totalFrames) {
                defaultSpkByFrame[frameCursor++] = currentSpk;
            }

            // Accumulate voice-color curves directly into a flat [totalFrames x speakerCount] weight table.
            var weights = new float[totalFrames * speakerCount];
            bool hasAnyColorCurve = false;
            foreach (var curve in phrase.curves) {
                if (IsVoiceColorCurve(curve.Item1, out int subBankId) && subBankId >= 0 && subBankId < singer.Subbanks.Count) {
                    int spkId = getSpeakerIndexBySuffix(singer.Subbanks[subBankId].Suffix);
                    var sampled = DiffSingerUtils.SampleCurve(phrase, curve.Item2, 0,
                        frameMs, totalFrames, headFrames, tailFrames, x => x * 0.01);
                    for (int frameId = 0; frameId < totalFrames; ++frameId) {
                        float w = (float)sampled[frameId];
                        if (w != 0f) {
                            weights[frameId * speakerCount + spkId] += w;
                            hasAnyColorCurve = true;
                        }
                    }
                }
            }

            var output = new float[totalFrames * hiddenSize];
            if (!hasAnyColorCurve) {
                // Fast copy path when no voice-color blending curves are drawn.
                for (int frameId = 0; frameId < totalFrames; ++frameId) {
                    Array.Copy(vectors[defaultSpkByFrame[frameId]], 0, output, frameId * hiddenSize, hiddenSize);
                }
            } else {
                for (int frameId = 0; frameId < totalFrames; ++frameId) {
                    int wBase = frameId * speakerCount;
                    float spkSum = 0f;
                    for (int s = 0; s < speakerCount; ++s) {
                        spkSum += weights[wBase + s];
                    }
                    if (spkSum > 1f) {
                        float inv = 1f / spkSum;
                        for (int s = 0; s < speakerCount; ++s) {
                            weights[wBase + s] *= inv;
                        }
                    } else {
                        weights[wBase + defaultSpkByFrame[frameId]] += 1f - spkSum;
                    }

                    int outBase = frameId * hiddenSize;
                    for (int s = 0; s < speakerCount; ++s) {
                        float w = weights[wBase + s];
                        if (w == 0f) {
                            continue;
                        }
                        var vec = vectors[s];
                        for (int h = 0; h < hiddenSize; ++h) {
                            output[outBase + h] += w * vec[h];
                        }
                    }
                }
            }

            return new DenseTensor<float>(output, new int[] { 1, totalFrames, hiddenSize });
        }
    }
}
