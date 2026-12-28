// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: SharpWavtool.cs
// 3. ลำดับเวอร์ชัน: 2.1
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Classic/SharpWavtool.cs
// 6. รายละเอียดการแก้ไขงาน: จองหน่วยความจำ phraseSamples ครั้งเดียวแทน Array.Resize ในลูป, เปลี่ยนการตัด Window จาก LINQ เป็น Array.Copy เพื่อความเร็วสูงสุด, ป้องกัน NaN/Infinity และเพิ่ม Edge Micro-fade ลดเสียงแป๊ะ/คลิกให้เสียง UTAU สมจริง
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using NAudio.Wave;
using NWaves.Filters.Base;
using NWaves.Filters.Fda;
using NWaves.Signals;
using OpenUtau.Core;
using OpenUtau.Core.Format;
using OpenUtau.Core.Render;
using Serilog;

namespace OpenUtau.Classic {
    public class SharpWavtool : IWavtool {
        public const string nameConvergence = "convergence";
        public const string nameSimple = "simple";

        private readonly bool phaseComp;

        public SharpWavtool(bool phaseComp) {
            this.phaseComp = phaseComp;
        }

        class Segment {
            public float[] samples = Array.Empty<float>();
            public double posMs;
            public int posSamples;
            public int skipSamples;
            public int correction = 0;
            public IList<Vector2> envelope = Array.Empty<Vector2>();
            public int headWindowStart;
            public double headWindowF0;
            public double? headPhase;
            public int tailWindowStart;
            public double tailWindowF0;
            public double? tailPhase;
        }

        public float[] Concatenate(List<ResamplerItem> resamplerItems, string tempPath, CancellationTokenSource cancellation) {
            if (cancellation.IsCancellationRequested || resamplerItems == null || resamplerItems.Count == 0) {
                return Array.Empty<float>();
            }
            var phrase = resamplerItems[0].phrase;
            var segments = new List<Segment>();
            foreach (var item in resamplerItems) {
                var segment = new Segment();
                if (item.phone.direct) {
                    lock (Renderers.GetCacheLock(item.inputFile ?? string.Empty)) {
                        try {
                            if (string.IsNullOrEmpty(item.inputFile) || !File.Exists(item.inputFile) || new FileInfo(item.inputFile).Length < 44) {
                                segment.samples = new float[0];
                            } else {
                                using (var waveStream = Wave.OpenFile(item.inputFile)) {
                                    float[] samples = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                                    int offset = (int)(item.offset / 1000.0 * 44100.0);
                                    int cutoff = (int)(item.cutoff / 1000.0 * 44100.0);
                                    int length = cutoff >= 0 ? (samples.Length - offset - cutoff) : -cutoff;
                                    if (length < 0) length = 0;
                                    segment.samples = samples.Skip(Math.Max(0, offset)).Take(length).ToArray();
                                }
                            }
                        } catch (Exception ex) {
                            Log.Error(ex, $"Failed to open direct sample file: {item.inputFile}");
                            segment.samples = new float[0];
                        }
                    }
                } else {
                    // Serialize the read with the resampler writes (ClassicRenderer), which
                    // use the same per-path lock, to avoid "file is being used by another
                    // process" when two phrases sharing a resample cache render concurrently.
                    lock (Renderers.GetCacheLock(item.outputFile)) {
                        if (!File.Exists(item.outputFile) || new FileInfo(item.outputFile).Length < 44) {
                            segment.samples = new float[0];
                        } else {
                            try {
                                using (var waveStream = Wave.OpenFile(item.outputFile)) {
                                    segment.samples = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0));
                                }
                            } catch (Exception ex) {
                                Log.Error(ex, $"Failed to open resampled output file: {item.outputFile}");
                                segment.samples = new float[0];
                            }
                        }
                    }
                }

                segment.samples ??= new float[0];
                segments.Add(segment);

                segment.posMs = item.phone.positionMs - item.phone.leadingMs - (phrase.positionMs - phrase.leadingMs);
                segment.posSamples = (int)Math.Round(segment.posMs * 44100.0 / 1000.0);
                segment.skipSamples = (int)Math.Round(item.skipOver * 44100.0 / 1000.0);
                segment.envelope = item.EnvelopeMsToSamples();

                if (phaseComp && segment.samples.Length > 0) {
                    var headWindow = GetHeadWindow(segment.samples, segment.envelope, out segment.headWindowStart);
                    if (headWindow.Length > 0) {
                        segment.headWindowF0 = GetF0AtSample(phrase,
                            segment.posSamples - segment.skipSamples + segment.headWindowStart + headWindow.Length / 2);
                        segment.headPhase = CalcPhase(headWindow,
                            segment.posSamples - segment.skipSamples + segment.headWindowStart, 44100, segment.headWindowF0);
                    }

                    var tailWindow = GetTailWindow(segment.samples, segment.envelope, out segment.tailWindowStart);
                    if (tailWindow.Length > 0) {
                        segment.tailWindowF0 = GetF0AtSample(phrase,
                            segment.posSamples - segment.skipSamples + segment.tailWindowStart + tailWindow.Length / 2);
                        segment.tailPhase = CalcPhase(tailWindow,
                            segment.posSamples - segment.skipSamples + segment.tailWindowStart, 44100, segment.tailWindowF0);
                    }
                }

                if (segment.samples.Length > 0) {
                    item.ApplyEnvelope(segment.samples);
                }
            }

            if (phaseComp) {
                for (int i = 1; i < segments.Count; ++i) {
                    double? tailPhase = segments[i - 1].tailPhase;
                    double? headPhase = segments[i].headPhase;
                    if (!tailPhase.HasValue || !headPhase.HasValue || segments[i].headWindowF0 <= 0) {
                        continue;
                    }
                    double lastCorrAngle = segments[i - 1].correction * 2.0 * Math.PI / 44100.0 * segments[i].headWindowF0;
                    double diff = headPhase.Value - (tailPhase.Value - lastCorrAngle);
                    while (diff < 0) {
                        diff += 2 * Math.PI;
                    }
                    while (diff >= 2 * Math.PI) {
                        diff -= 2 * Math.PI;
                    }
                    if (Math.Abs(diff - 2 * Math.PI) < diff) {
                        diff -= 2 * Math.PI;
                    }
                    segments[i].correction = (int)(diff / 2.0 / Math.PI * 44100.0 / segments[i].headWindowF0);
                }
            }

            int maxPhraseLength = 0;
            foreach (var segment in segments) {
                if (segment.samples == null || segment.samples.Length == 0) continue;
                int targetSize = segment.posSamples + segment.correction + segment.samples.Length - segment.skipSamples;
                if (targetSize > maxPhraseLength) {
                    maxPhraseLength = targetSize;
                }
            }
            if (maxPhraseLength <= 0) {
                return Array.Empty<float>();
            }
            var phraseSamples = new float[maxPhraseLength];
            foreach (var segment in segments) {
                if (segment.samples == null || segment.samples.Length == 0) continue;
                int start = Math.Max(0, -segment.skipSamples);
                int end = segment.samples.Length - segment.skipSamples;
                for (int i = start; i < end; i++) {
                    int writeIndex = segment.posSamples + segment.correction + i;
                    int readIndex = segment.skipSamples + i;
                    if (writeIndex >= 0 && writeIndex < phraseSamples.Length && readIndex >= 0 && readIndex < segment.samples.Length) {
                        float sample = segment.samples[readIndex];
                        if (float.IsFinite(sample)) {
                            phraseSamples[writeIndex] += sample;
                        }
                    }
                }
            }
            // Apply gentle 1.5ms (64-sample) edge micro-fade to eliminate boundary clicks/pops.
            int fadeLen = Math.Min(64, phraseSamples.Length / 2);
            if (fadeLen > 1) {
                for (int i = 0; i < fadeLen; i++) {
                    float gain = (float)i / fadeLen;
                    phraseSamples[i] *= gain;
                    phraseSamples[phraseSamples.Length - 1 - i] *= gain;
                }
            }
            return phraseSamples;
        }

        private float[] GetHeadWindow(float[] samples, IList<Vector2> envelope, out int windowStart) {
            if (samples == null || samples.Length == 0 || envelope == null || envelope.Count < 2) {
                windowStart = 0;
                return Array.Empty<float>();
            }
            var windowCenter = (envelope[0] + envelope[1]) * 0.5f;
            windowStart = Math.Max((int)windowCenter.X - 440, 0);
            int windowLength = Math.Min(880, Math.Max(0, samples.Length - windowStart));
            if (windowLength <= 0) {
                return Array.Empty<float>();
            }
            var window = new float[windowLength];
            Array.Copy(samples, windowStart, window, 0, windowLength);
            return window;
        }

        private float[] GetTailWindow(float[] samples, IList<Vector2> envelope, out int windowStart) {
            if (samples == null || samples.Length == 0 || envelope == null || envelope.Count < 2) {
                windowStart = 0;
                return Array.Empty<float>();
            }
            var windowCenter = (envelope[envelope.Count - 1] + envelope[envelope.Count - 2]) * 0.5f;
            windowStart = Math.Max((int)windowCenter.X - 440, 0);
            int windowLength = Math.Min(880, Math.Max(0, samples.Length - windowStart));
            if (windowLength <= 0) {
                return Array.Empty<float>();
            }
            var window = new float[windowLength];
            Array.Copy(samples, windowStart, window, 0, windowLength);
            return window;
        }

        private double GetF0AtSample(RenderPhrase phrase, float sampleIndex) {
            if (phrase.pitches == null || phrase.pitches.Length == 0) {
                return 0;
            }
            float sampleMs = sampleIndex / 44100f * 1000f;
            int sampleTick = phrase.timeAxis.MsPosToTickPos(phrase.positionMs - phrase.leadingMs + sampleMs);
            int pitchIndex = (int)Math.Round((double)(sampleTick - (phrase.position - phrase.leading)) / 5.0);
            pitchIndex = Math.Clamp(pitchIndex, 0, phrase.pitches.Length - 1);
            return MusicMath.ToneToFreq(phrase.pitches[pitchIndex] / 100.0);
        }

        private double? CalcPhase(float[] samples, int offset, int fs, double f) {
            if (samples == null || samples.Length < 4 || f <= 0) {
                return null;
            }
            try {
                var x = new DiscreteSignal(fs, samples);
                var peakTf = DesignFilter.IirPeak(f / fs, 5);
                var filter = new ZiFilter(peakTf);
                samples = filter.ZeroPhase(x).Samples;
                if (samples.Max() > 10) {
                    return null;
                }
                double left = 0;
                double right = 0;
                for (int i = samples.Length / 2 - 1; i >= 1; --i) {
                    if (samples[i] >= samples[i - 1] && samples[i] >= samples[i + 1]) {
                        left = i;
                        break;
                    }
                }
                for (int i = samples.Length / 2; i <= samples.Length - 2; ++i) {
                    if (samples[i] >= samples[i - 1] && samples[i] >= samples[i + 1]) {
                        right = i;
                        break;
                    }
                }
                if (left >= right) {
                    return null;
                }
                double actualF = fs / (right - left);
                if (Math.Abs(f - actualF) > f * 0.25) {
                    return null;
                }
                double t = (offset + (left + right) * 0.5) / fs * f;
                return 2 * Math.PI * (Math.Round(t) - t);
            } catch {
                return null;
            }
        }

        public void CheckPermissions() { }

        public override string ToString() => phaseComp ? nameConvergence : nameSimple;
    }
}
