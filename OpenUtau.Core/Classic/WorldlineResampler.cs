// ============================================================================
// 1. Date         : 04/12/2569 (04/12/2026 A.D.)
// 2. File Name    : WorldlineResampler.cs
// 3. Version      : 1.1
// 4. Author Credit: Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. File Location: D:\Program Developing\Thai_OpenUtau\OpenUtau.Core\Classic\WorldlineResampler.cs
// 6. Changes      :
//    - v1.1 (04/12/2026): Added Circuit-Breaker Guard when worldline native DLL is unavailable to warn once and prevent repeated DllNotFoundException spam.
// ============================================================================
using System;
using System.IO;
using System.Threading;
using NAudio.Wave;
using OpenUtau.Core;
using OpenUtau.Core.Render;
using OpenUtau.Core.SignalChain;
using Serilog;

namespace OpenUtau.Classic {
    internal class WorldlineResampler : IResampler {
        public const string name = "worldline";
        public string FilePath { get; private set; }
        private static int _circuitWarned;

        public WorldlineResampler() {
            string ext = OS.IsWindows() ? ".dll" : OS.IsMacOS() ? ".dylib" : ".so";
            FilePath = Path.Join(PathManager.Inst.RootPath, name + ext);
        }

        public float[] DoResampler(ResamplerItem item, ILogger logger) {
            if (!Worldline.IsAvailable) {
                if (Interlocked.Exchange(ref _circuitWarned, 1) == 0) {
                    Worldline.TripCircuitBreaker(null, nameof(WorldlineResampler));
                }
                return Array.Empty<float>();
            }
            try {
                return Worldline.Resample(item);
            } catch (Exception e) when (e is DllNotFoundException || e is BadImageFormatException || e is EntryPointNotFoundException) {
                Worldline.TripCircuitBreaker(e, nameof(WorldlineResampler));
                return Array.Empty<float>();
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
            var source = new WaveSource(0, 0, 0, 1);
            source.SetSamples(samples);
            lock (Renderers.GetCacheLock(item.outputFile)) {
                WaveFileWriter.CreateWaveFile16(item.outputFile, new ExportAdapter(source).ToMono(1, 0));
            }
            return item.outputFile;
        }

        public void CheckPermissions() { }

        //TODO: A list of flags supported by worldline resampler
        public ResamplerManifest Manifest { get; } = new ResamplerManifest();

        public bool SupportsFlag(string abbr) {
            return true;
        }

        public override string ToString() => name;
    }
}