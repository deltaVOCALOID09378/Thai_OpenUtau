// ============================================================================
// Date         : 03/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : Renderers.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Render/Renderers.cs
// Description  : Renderer definitions and factory supporting Classic (MoresampleR + SimpleW default), Worldline (WorldlineR + WorldlineW), and Moresample (MoresampleR + MoresampleW) modes.
// ============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Classic;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;

namespace OpenUtau.Core.Render {
    public static class Renderers {
        public const string CLASSIC = "CLASSIC";
        public const string WORLDLINE_R = "WORLDLINE-R";
        public const string WORLDLINE_R2 = "WORLDLINE-R2";
        public const string MORESAMPLER = "MORESAMPLER";
        public const string ENUNU = "ENUNU";
        public const string VOGEN = "VOGEN";
        public const string DIFFSINGER = "DIFFSINGER";
        public const string VOICEVOX = "VOICEVOX";

        public const string OPTION_CLASSIC = "Classic";
        public const string OPTION_WORLDLINE = "Worldline";
        public const string OPTION_MORESAMPLE = "Moresample";

        static readonly string[] classicRenderers = { CLASSIC, WORLDLINE_R, MORESAMPLER };
        static readonly string[] enunuRenderers = { ENUNU };
        static readonly string[] vogenRenderers = { VOGEN };
        static readonly string[] diffSingerRenderers = { DIFFSINGER };
        static readonly string[] voicevoxRenderers = { VOICEVOX };
        static readonly string[] noRenderers = Array.Empty<string>();

        // [DELTA SYNTH] Optimized using expression body format & switch statement
        public static string[] GetSupportedRenderers(USingerType singerType) => singerType switch {
            USingerType.Classic => classicRenderers,
            USingerType.Enunu => enunuRenderers,
            USingerType.Vogen => vogenRenderers,
            USingerType.DiffSinger => diffSingerRenderers,
            USingerType.Voicevox => voicevoxRenderers,
            _ => noRenderers,
        };

        public static List<string> getRendererOptions() => new List<string> {
            OPTION_CLASSIC,
            OPTION_WORLDLINE,
            OPTION_MORESAMPLE,
        };

        public static string NormalizeDefaultRendererOption(string? option) {
            if (string.IsNullOrWhiteSpace(option)) {
                return OPTION_CLASSIC;
            }
            string trimmed = option.Trim();
            if (trimmed.Equals(OPTION_CLASSIC, StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals(CLASSIC, StringComparison.OrdinalIgnoreCase)) {
                return OPTION_CLASSIC;
            }
            if (trimmed.Equals(OPTION_WORLDLINE, StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals(WORLDLINE_R, StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals(WORLDLINE_R2, StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("WORLDLINE", StringComparison.OrdinalIgnoreCase)) {
                return OPTION_WORLDLINE;
            }
            if (trimmed.Equals(OPTION_MORESAMPLE, StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals(MORESAMPLER, StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals("Moresampler", StringComparison.OrdinalIgnoreCase)) {
                return OPTION_MORESAMPLE;
            }
            return OPTION_CLASSIC;
        }

        public static string GetDefaultRenderer(USingerType singerType) {
            if (singerType == USingerType.Classic) {
                return NormalizeDefaultRendererOption(Preferences.Default?.DefaultRenderer) switch {
                    OPTION_WORLDLINE => WORLDLINE_R,
                    OPTION_MORESAMPLE => MORESAMPLER,
                    _ => CLASSIC,
                };
            }
            var supported = GetSupportedRenderers(singerType);
            return supported.Length > 0 ? supported[0] : CLASSIC;
        }

        public static IRenderer CreateRenderer(string renderer) {
            if (renderer == CLASSIC) return new ClassicRenderer();
            if (renderer == MORESAMPLER) return new MoresamplerRenderer();
            if (renderer == WORLDLINE_R2) return new WorldlineRenderer(version: 2);
            if (renderer?.StartsWith(WORLDLINE_R.Substring(0, 9), StringComparison.OrdinalIgnoreCase) == true) return new WorldlineRenderer(version: 1);
            if (renderer == ENUNU) return new Enunu.EnunuRenderer();
            if (renderer == VOGEN) return new Vogen.VogenRenderer();
            if (renderer == DIFFSINGER) return new DiffSinger.DiffSingerRenderer();
            if (renderer == VOICEVOX) return new Voicevox.VoicevoxRenderer();
            return null;
        }

        readonly static ConcurrentDictionary<string, object> cacheLockMap = new ConcurrentDictionary<string, object>();

        public static object GetCacheLock(string key) {
            return cacheLockMap.GetOrAdd(key, _ => new object());
        }

        public static void ApplyDynamics(RenderPhrase phrase, RenderResult result) {
            const int interval = 5;
            if (phrase.dynamics == null) return;

            int startTick = phrase.position - phrase.leading;
            double startMs = result.positionMs - result.leadingMs;
            int startSample = 0;

            for (int i = 0; i < phrase.dynamics.Length; ++i) {
                int endTick = startTick + interval;
                double endMs = phrase.timeAxis.TickPosToMsPos(endTick);
                int endSample = Math.Min((int)((endMs - startMs) / 1000 * 44100), result.samples.Length);

                float a = phrase.dynamics[i];
                float b = (i + 1) == phrase.dynamics.Length ? phrase.dynamics[i] : phrase.dynamics[i + 1];

                for (int j = startSample; j < endSample; ++j) {
                    float val = result.samples[j] * (a + (b - a) * (j - startSample) / (endSample - startSample));
                    if (val > 1f) val = 1f;
                    else if (val < -1f) val = -1f;
                    result.samples[j] = val;
                }
                startTick = endTick;
                startSample = endSample;
            }
        }

        public static IReadOnlyList<IResampler> GetSupportedResamplers(IWavtool? wavtool) {
            if (wavtool is SharpWavtool) {
                return ToolsManager.Inst.Resamplers;
            }
            return ToolsManager.Inst.Resamplers.Where(r => !(r is WorldlineResampler)).ToArray();
        }

        public static IReadOnlyList<IWavtool> GetSupportedWavtools(IResampler? resampler) {
            return ToolsManager.Inst.Wavtools;
        }
    }
}
