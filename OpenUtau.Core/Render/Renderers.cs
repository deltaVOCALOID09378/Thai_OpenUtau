// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 25 ธันวาคม 2569 / 25 December 2026
// 2. ชื่อไฟล์: Renderers.cs
// 3. ลำดับเวอร์ชัน: 1.2
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Render/Renderers.cs
// 6. รายละเอียดการแก้ไขงาน: เปิดให้ GetSupportedResamplers รองรับทุก Resampler (รวม Worldline และ Hifisampler) ร่วมกับทุก Wavtool (ทั้ง SharpWavtool และ ExeWavtool) และคง case-insensitive CreateRenderer
// ============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Classic;
using OpenUtau.Core.Format;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;

namespace OpenUtau.Core.Render {
    public static class Renderers {
        public const string CLASSIC = "CLASSIC";
        public const string WORLDLINE_R = "WORLDLINE-R";
        public const string WORLDLINE_R2 = "WORLDLINE-R2";
        public const string MORESAMPLER = "MORESAMPLER";
        public const string WORLDLINE_R11 = "WORLDLINE-R1.1";
        public const string ENUNU = "ENUNU";
        public const string VOGEN = "VOGEN";
        public const string DIFFSINGER = "DIFFSINGER";
        public const string VOICEVOX = "VOICEVOX";

        public const string OPTION_CLASSIC = "Classic";
        public const string OPTION_WORLDLINE = "Worldline";
        public const string OPTION_MORESAMPLE = "Moresample";

        static readonly string[] classicRenderers = new[] { CLASSIC, WORLDLINE_R, WORLDLINE_R2, WORLDLINE_R11, MORESAMPLER };
        static readonly string[] enunuRenderers = new[] { ENUNU };
        static readonly string[] vogenRenderers = new[] { VOGEN };
        static readonly string[] diffSingerRenderers = new[] { DIFFSINGER };
        static readonly string[] voicevoxRenderers = new[] { VOICEVOX };
        static readonly string[] noRenderers = new string[0];

        public static string[] GetSupportedRenderers(USingerType singerType) {
            switch (singerType) {
                case USingerType.Classic:
                    return classicRenderers;
                case USingerType.Enunu:
                    return enunuRenderers;
                case USingerType.Vogen:
                    return vogenRenderers;
                case USingerType.DiffSinger:
                    return diffSingerRenderers;
                case USingerType.Voicevox:
                    return voicevoxRenderers;
                default:
                    return noRenderers;
            }
        }

        public static List<string> getRendererOptions() {
            return new List<string> { WORLDLINE_R, WORLDLINE_R11, CLASSIC, MORESAMPLER, OPTION_CLASSIC, OPTION_WORLDLINE, OPTION_MORESAMPLE };
        }

        public static string NormalizeDefaultRendererOption(string? option) {
            if (string.IsNullOrWhiteSpace(option)) {
                return OPTION_CLASSIC;
            }
            string trimmed = option.Trim();
            if (trimmed.Equals(WORLDLINE_R11, StringComparison.OrdinalIgnoreCase)) {
                return WORLDLINE_R11;
            }
            if (trimmed.Equals(OPTION_CLASSIC, StringComparison.OrdinalIgnoreCase) || trimmed.Equals(CLASSIC, StringComparison.OrdinalIgnoreCase)) {
                return OPTION_CLASSIC;
            }
            if (trimmed.Equals(OPTION_WORLDLINE, StringComparison.OrdinalIgnoreCase) || trimmed.Equals(WORLDLINE_R, StringComparison.OrdinalIgnoreCase) || trimmed.Equals(WORLDLINE_R2, StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("WORLDLINE", StringComparison.OrdinalIgnoreCase)) {
                return OPTION_WORLDLINE;
            }
            if (trimmed.Equals(OPTION_MORESAMPLE, StringComparison.OrdinalIgnoreCase) || trimmed.Equals(MORESAMPLER, StringComparison.OrdinalIgnoreCase) || trimmed.Equals("Moresampler", StringComparison.OrdinalIgnoreCase)) {
                return OPTION_MORESAMPLE;
            }
            return OPTION_CLASSIC;
        }

        public static string GetDefaultRenderer(USingerType singerType) {
            if (singerType == USingerType.Classic) {
                return NormalizeDefaultRendererOption(Preferences.Default?.DefaultRenderer) switch {
                    WORLDLINE_R11 => WORLDLINE_R11,
                    OPTION_WORLDLINE => WORLDLINE_R,
                    OPTION_MORESAMPLE => MORESAMPLER,
                    _ => CLASSIC,
                };
            }
            var supported = GetSupportedRenderers(singerType);
            return supported.Length > 0 ? supported[0] : string.Empty;
        }

        /// <summary>
        /// <see cref="IRenderer.ExpressionGraphSlot"/> of a renderer id; an unknown id is its own slot.
        /// </summary>
        public static string GetExpressionGraphSlot(string renderer) =>
            GetOrCreate(renderer)?.ExpressionGraphSlot ?? renderer;

        public static IRenderer? CreateRenderer(string? renderer) {
            if (string.IsNullOrWhiteSpace(renderer)) {
                return null;
            }
            string id = renderer.Trim();
            if (id.Equals(CLASSIC, StringComparison.OrdinalIgnoreCase) || id.Equals(OPTION_CLASSIC, StringComparison.OrdinalIgnoreCase)) {
                return new ClassicRenderer();
            } else if (id.Equals(MORESAMPLER, StringComparison.OrdinalIgnoreCase) || id.Equals(OPTION_MORESAMPLE, StringComparison.OrdinalIgnoreCase)) {
                return new MoresamplerRenderer();
            } else if (id.Equals(WORLDLINE_R2, StringComparison.OrdinalIgnoreCase)) {
                return new WorldlineRenderer(version: 20);
            } else if (id.Equals(WORLDLINE_R11, StringComparison.OrdinalIgnoreCase)) {
                // Before the prefix match below, which maps any WORLDLINE-* to R1.
                return new WorldlineRenderer(version: 11);
            } else if (id.Equals(OPTION_WORLDLINE, StringComparison.OrdinalIgnoreCase) || id.StartsWith(WORLDLINE_R.Substring(0, 9), StringComparison.OrdinalIgnoreCase)) {
                return new WorldlineRenderer(version: 10);
            } else if (id.Equals(ENUNU, StringComparison.OrdinalIgnoreCase)) {
                return new Enunu.EnunuRenderer();
            } else if (id.Equals(VOGEN, StringComparison.OrdinalIgnoreCase)) {
                return new Vogen.VogenRenderer();
            } else if (id.Equals(DIFFSINGER, StringComparison.OrdinalIgnoreCase)) {
                return new DiffSinger.DiffSingerRenderer();
            } else if (id.Equals(VOICEVOX, StringComparison.OrdinalIgnoreCase)) {
                return new Voicevox.VoicevoxRenderer();
            }
            return null;
        }

        // One instance per renderer id. Renderers are stateless or globally
        // serialized (the static lockObj fields), so sharing an instance across
        // tracks is behaviourally identical to today while an undo/redo that
        // toggles the renderer no longer re-creates the pipeline object.
        static readonly ConcurrentDictionary<string, IRenderer?> rendererCache =
            new ConcurrentDictionary<string, IRenderer?>();

        public static IRenderer? GetOrCreate(string renderer) {
            return rendererCache.GetOrAdd(renderer ?? string.Empty, CreateRenderer);
        }

        // Zero-leak fixed-size striped lock pool (replaces unbounded ConcurrentDictionary).
        private const int CacheLockStripeCount = 256;
        private static readonly object[] cacheLockStripes = CreateCacheLockStripes();

        private static object[] CreateCacheLockStripes() {
            var stripes = new object[CacheLockStripeCount];
            for (int i = 0; i < stripes.Length; i++) {
                stripes[i] = new object();
            }
            return stripes;
        }

        public static object GetCacheLock(string key) {
            int hash = StringComparer.Ordinal.GetHashCode(key ?? string.Empty) & 0x7FFFFFFF;
            return cacheLockStripes[hash & (CacheLockStripeCount - 1)];
        }

        // Bounded thread-safe in-memory LRU PCM cache (eliminates redundant disk WAV decoding on replay/edit).
        private const int MaxPcmCacheEntries = 128;
        private const long MaxPcmCacheSamples = 32 * 1024 * 1024; // ~128 MB max RAM
        private static readonly object pcmCacheLock = new object();
        private static readonly Dictionary<string, LinkedListNode<(string key, float[] samples)>> pcmCacheMap =
            new Dictionary<string, LinkedListNode<(string key, float[] samples)>>(StringComparer.Ordinal);
        private static readonly LinkedList<(string key, float[] samples)> pcmCacheLru =
            new LinkedList<(string key, float[] samples)>();
        private static long pcmCacheTotalSamples;

        public static bool TryGetCachedPcm(string key, out float[]? samples) {
            samples = null;
            if (string.IsNullOrEmpty(key)) {
                return false;
            }
            lock (pcmCacheLock) {
                if (pcmCacheMap.TryGetValue(key, out var node)) {
                    pcmCacheLru.Remove(node);
                    pcmCacheLru.AddFirst(node);
                    var cached = node.Value.samples;
                    var copy = new float[cached.Length];
                    Array.Copy(cached, copy, cached.Length);
                    samples = copy;
                    return true;
                }
            }
            return false;
        }

        public static void PutCachedPcm(string key, float[] samples) {
            if (string.IsNullOrEmpty(key) || samples == null || samples.Length == 0) {
                return;
            }
            if (samples.Length > MaxPcmCacheSamples / 4) {
                return;
            }
            var stored = new float[samples.Length];
            Array.Copy(samples, stored, samples.Length);
            lock (pcmCacheLock) {
                if (pcmCacheMap.TryGetValue(key, out var existing)) {
                    pcmCacheTotalSamples -= existing.Value.samples.Length;
                    pcmCacheLru.Remove(existing);
                    pcmCacheMap.Remove(key);
                }
                while ((pcmCacheMap.Count >= MaxPcmCacheEntries || pcmCacheTotalSamples + stored.Length > MaxPcmCacheSamples)
                    && pcmCacheLru.Last != null) {
                    var oldest = pcmCacheLru.Last;
                    pcmCacheLru.RemoveLast();
                    pcmCacheMap.Remove(oldest.Value.key);
                    pcmCacheTotalSamples -= oldest.Value.samples.Length;
                }
                var newNode = new LinkedListNode<(string key, float[] samples)>((key, stored));
                pcmCacheLru.AddFirst(newNode);
                pcmCacheMap[key] = newNode;
                pcmCacheTotalSamples += stored.Length;
            }
        }

        public static void RemoveCachedPcm(string key) {
            if (string.IsNullOrEmpty(key)) {
                return;
            }
            lock (pcmCacheLock) {
                if (pcmCacheMap.TryGetValue(key, out var node)) {
                    pcmCacheTotalSamples -= node.Value.samples.Length;
                    pcmCacheLru.Remove(node);
                    pcmCacheMap.Remove(key);
                }
            }
        }

        public static void ClearPcmCache() {
            lock (pcmCacheLock) {
                pcmCacheMap.Clear();
                pcmCacheLru.Clear();
                pcmCacheTotalSamples = 0;
            }
        }

        /// <summary>
        /// Writes a mono 16-bit WAV file atomically via a temporary file so cancellation or crash
        /// never leaves a half-written corrupted WAV in the disk cache.
        /// </summary>
        public static void WriteWavAtomic(string wavPath, float[] samples) {
            string? dir = System.IO.Path.GetDirectoryName(wavPath);
            if (!string.IsNullOrEmpty(dir)) {
                System.IO.Directory.CreateDirectory(dir);
            }
            string tempPath = $"{wavPath}.{Guid.NewGuid():N}.tmp";
            try {
                Wave.WriteMono16Wav(tempPath, samples);
                System.IO.File.Move(tempPath, wavPath, overwrite: true);
            } finally {
                try {
                    if (System.IO.File.Exists(tempPath)) {
                        System.IO.File.Delete(tempPath);
                    }
                } catch { }
            }
        }

        public static void ApplyDynamics(RenderPhrase phrase, RenderResult result) {
            const int interval = 5;
            if (phrase.dynamics == null || result.samples == null || result.samples.Length == 0) {
                return;
            }
            var samples = result.samples;
            var dynamics = phrase.dynamics;
            int sampleCount = samples.Length;
            int startTick = phrase.position - phrase.leading;
            double startMs = result.positionMs - result.leadingMs;
            int startSample = 0;
            for (int i = 0; i < dynamics.Length; ++i) {
                int endTick = startTick + interval;
                double endMs = phrase.timeAxis.TickPosToMsPos(endTick);
                int endSample = Math.Min((int)((endMs - startMs) / 1000.0 * 44100.0), sampleCount);
                if (endSample > startSample) {
                    float a = dynamics[i];
                    float b = (i + 1) == dynamics.Length ? a : dynamics[i + 1];
                    if (a != 1f || b != 1f) {
                        if (a == b) {
                            for (int j = startSample; j < endSample; ++j) {
                                samples[j] *= a;
                            }
                        } else {
                            float step = (b - a) / (endSample - startSample);
                            float gain = a;
                            for (int j = startSample; j < endSample; ++j) {
                                samples[j] *= gain;
                                gain += step;
                            }
                        }
                    }
                }
                startTick = endTick;
                startSample = endSample;
                if (startSample >= sampleCount) {
                    break;
                }
            }
        }

        public static IReadOnlyList<IResampler> GetSupportedResamplers(IWavtool? wavtool) {
            return ToolsManager.Inst.Resamplers;
        }

        public static IReadOnlyList<IWavtool> GetSupportedWavtools(IResampler? resampler) {
            return ToolsManager.Inst.Wavtools;
        }
    }
}
