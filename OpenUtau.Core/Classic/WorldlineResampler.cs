// =====================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using OpenUtau.Core;
using OpenUtau.Core.Format;
using OpenUtau.Core.Render;
using OpenUtau.Core.Ustx;
using Serilog;

namespace OpenUtau.Classic {
    internal class WorldlineResampler : IResampler {
        public const string name = "worldline";
        public string FilePath { get; private set; }
        private static int _circuitWarned;
        public bool NoWrapperScript { get; private set; }

        public WorldlineResampler() {
            string ext = OS.IsWindows() ? ".dll" : OS.IsMacOS() ? ".dylib" : ".so";
            FilePath = Path.Join(PathManager.Inst.RootPath, name + ext);
            NoWrapperScript = true;
        }

        public float[] DoResampler(ResamplerItem item, ILogger logger) {
            if (!Worldline.IsAvailable) {
                if (Interlocked.Exchange(ref _circuitWarned, 1) == 0) {
                    Worldline.TripCircuitBreaker(null, nameof(WorldlineResampler));
                }
                return System.Array.Empty<float>();
            }
            try {
                return Worldline.Resample(item);
            } catch (Exception e) when (e is DllNotFoundException || e is BadImageFormatException || e is EntryPointNotFoundException) {
                Worldline.TripCircuitBreaker(e, nameof(WorldlineResampler));
                return System.Array.Empty<float>();
            } catch (SynthRequestError e) {
                if (e is CutOffExceedDurationError) {
                    throw new MessageCustomizableException(
                        $"Failed to render\n Oto error: cutoff exceeds audio duration \n{item.phone.phoneme}",
                        $"<translate:errors.failed.synth.cutoffexceedduration>\n{item.phone.phoneme}",
                        e);
                }
                if (e is CutOffBeforeOffsetError) {
                    throw new MessageCustomizableException(
                        $"Failed to render\n Oto error: cutoff before offset \n{item.phone.phoneme}",
                        $"<translate:errors.failed.synth.cutoffbeforeoffset>\n{item.phone.phoneme}",
                        e);
                }
                throw;
            }
        }

        public string DoResamplerReturnsFile(ResamplerItem item, ILogger logger) {
            var samples = DoResampler(item, logger);
            if (samples == null || samples.Length == 0) {
                return string.Empty;
            }
            lock (Renderers.GetCacheLock(item.outputFile)) {
                Renderers.WriteWavAtomic(item.outputFile, samples);
            }
            return item.outputFile;
        }

        public void CheckPermissions() { }

        public ResamplerManifest Manifest { get; } = new ResamplerManifest() {
            expressions = new Dictionary<string, UExpressionDescriptor> {
                { "ten", new UExpressionDescriptor("tension","ten",-100,100,0,"Mt") },
                { "brea", new UExpressionDescriptor("breathiness","brea",-100,100,0,"Mb") },
                { "voi", new UExpressionDescriptor("voicing","voi",0,100,100,"Mv") }
            },
            expressionFilter = false
        };

        public bool SupportsFlag(string abbr) {
            return true;
        }

        public override string ToString() => name;
    }
}