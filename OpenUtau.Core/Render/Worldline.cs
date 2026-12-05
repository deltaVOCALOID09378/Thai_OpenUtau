// ============================================================================
// 1. Date         : 04/12/2569 (04/12/2026 A.D.)
// 2. File Name    : Worldline.cs
// 3. Version      : 2.6
// 4. Author Credit: Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine [ Original by StAkira / OpenUtau Authors ]
// 5. File Location: D:\Program Developing\Thai_OpenUtau\OpenUtau.Core\Render\Worldline.cs
// 6. Changes      :
//    - v2.1 (07/11/2026): Multi-Sample-Rate resampling support and 80ms acoustic context padding.
//    - v2.3 (29/11/2026): Added managed fallback in InitAnalysisConfig for EntryPointNotFoundException and fixed 44100Hz sample_fs in SynthRequestWrapper.
//    - v2.5 (29/11/2026): Added cached HasNativeV2Analysis export check via NativeLibrary.TryGetExport to avoid per-phrase EntryPointNotFoundException overhead on win-x64.
//    - v2.6 (04/12/2026): Hardened NativeLibrary.SetDllImportResolver (BaseDirectory, runtimes/{rid}/native, Assembly.Location, RootPath), added IsAvailable + Circuit-Breaker state, and guarded native entry points.
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.Wave;
using NumSharp;
using OpenUtau.Classic;
using OpenUtau.Core.Format;
using Serilog;

namespace OpenUtau.Core.Render {
    public class SynthRequestError : Exception { }

    public class CutOffExceedDurationError : SynthRequestError { }

    public class CutOffBeforeOffsetError : SynthRequestError { }

    public static class Worldline {
        public static bool HasNativeV2Analysis { get; }
        public static bool IsAvailable => Volatile.Read(ref _circuitTripped) == 0 && _libHandle != IntPtr.Zero;
        public static string? NativeLoadError => _nativeLoadError;

        private static readonly IntPtr _libHandle;
        private static string? _nativeLoadError;
        private static int _circuitTripped;
        private static int _warningLogged;

        private static string GetNativeLibraryFileName() {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) {
                return "worldline.dll";
            }
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) {
                return "libworldline.dylib";
            }
            return "libworldline.so";
        }

        private static string GetRuntimeIdentifier() {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) {
                return RuntimeInformation.ProcessArchitecture switch {
                    Architecture.Arm64 => "win-arm64",
                    Architecture.X86 => "win-x86",
                    _ => "win-x64",
                };
            }
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) {
                return RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "osx-arm64" : "osx-x64";
            }
            return RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64";
        }

        private static IEnumerable<string> GetCandidateLibraryPaths() {
            string fileName = GetNativeLibraryFileName();
            string rid = GetRuntimeIdentifier();
            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory)) {
                roots.Add(AppContext.BaseDirectory);
            }
            string? asmDir = Path.GetDirectoryName(typeof(Worldline).Assembly.Location);
            if (!string.IsNullOrWhiteSpace(asmDir)) {
                roots.Add(asmDir);
            }
            try {
                if (!string.IsNullOrWhiteSpace(PathManager.Inst?.RootPath)) {
                    roots.Add(PathManager.Inst.RootPath);
                }
            } catch {
            }

            foreach (var root in roots) {
                yield return Path.Combine(root, fileName);
                yield return Path.Combine(root, "runtimes", rid, "native", fileName);
                if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) {
                    yield return Path.Combine(root, "runtimes", "osx", "native", fileName);
                }
            }
        }

        static IntPtr TryLoadWorldlineLibrary() {
            foreach (var candidate in GetCandidateLibraryPaths()) {
                try {
                    if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out IntPtr handle)) {
                        Log.Information("Loaded native Worldline library from {Path}", candidate);
                        return handle;
                    }
                } catch (Exception ex) {
                    _nativeLoadError = ex.Message;
                }
            }
            if (NativeLibrary.TryLoad("worldline", typeof(Worldline).Assembly, null, out IntPtr defaultHandle)) {
                return defaultHandle;
            }
            return IntPtr.Zero;
        }

        public static void TripCircuitBreaker(Exception? ex, string source) {
            Interlocked.Exchange(ref _circuitTripped, 1);
            if (ex != null && string.IsNullOrEmpty(_nativeLoadError)) {
                _nativeLoadError = ex.Message;
            }
            if (Interlocked.Exchange(ref _warningLogged, 1) == 0) {
                string detail = _nativeLoadError ?? "worldline native library could not be loaded.";
                Log.Error(ex, "[Worldline Circuit-Breaker] Native library unavailable in {Source}: {Detail}. Further Worldline calls will be bypassed for this session.", source, detail);
                try {
                    DocManager.Inst?.ExecuteCmd(new UserMessageNotification(
                        $"⚠️ ไม่พบหรือโหลด worldline.dll ไม่สำเร็จ ({source}): {detail}\nระบบได้หยุดเรียกซ้ำชั่วคราวเพื่อป้องกันโปรแกรมค้าง"));
                } catch {
                }
            }
        }

        static Worldline() {
            NativeLibrary.SetDllImportResolver(typeof(Worldline).Assembly, (libraryName, assembly, searchPath) => {
                if (!string.Equals(libraryName, "worldline", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(libraryName, "worldline.dll", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(libraryName, "libworldline", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(libraryName, "libworldline.so", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(libraryName, "libworldline.dylib", StringComparison.OrdinalIgnoreCase)) {
                    return IntPtr.Zero;
                }
                if (_libHandle != IntPtr.Zero) {
                    return _libHandle;
                }
                foreach (var candidate in GetCandidateLibraryPaths()) {
                    try {
                        if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out IntPtr handle)) {
                            return handle;
                        }
                    } catch {
                    }
                }
                return IntPtr.Zero;
            });

            _libHandle = TryLoadWorldlineLibrary();
            if (_libHandle == IntPtr.Zero) {
                _nativeLoadError = $"Could not locate {GetNativeLibraryFileName()} in {AppContext.BaseDirectory} or runtimes/{GetRuntimeIdentifier()}/native.";
                HasNativeV2Analysis = false;
            } else {
                HasNativeV2Analysis =
                    NativeLibrary.TryGetExport(_libHandle, "InitAnalysisConfig", out _) &&
                    NativeLibrary.TryGetExport(_libHandle, "WorldAnalysisF0In", out _);
            }
        }

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern int F0(
            float[] samples, int length, int fs, double framePeriod, int method, ref IntPtr f0);

        public static double[] F0(float[] samples, int fs, double framePeriod, int method) {
            if (!IsAvailable) {
                TripCircuitBreaker(null, nameof(F0));
                return null;
            }
            try {
                unsafe {
                    IntPtr buffer = IntPtr.Zero;
                    int size = F0(samples, samples.Length, fs, framePeriod, method, ref buffer);
                    var data = new double[size];
                    Marshal.Copy(buffer, data, 0, size);
                    return data;
                }
            } catch (Exception e) when (e is DllNotFoundException || e is BadImageFormatException || e is EntryPointNotFoundException) {
                TripCircuitBreaker(e, nameof(F0));
                return null;
            } catch (Exception e) {
                Log.Error(e, "Failed to calculate f0.");
                return null;
            }
        }

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern int DecodeMgc(
            int f0Length, double[] mgc, int mgcSize,
            int fftSize, int fs, ref IntPtr spectrogram);

        public static double[,] DecodeMgc(int f0Length, double[] mgc, int fftSize, int fs) {
            if (!IsAvailable) {
                TripCircuitBreaker(null, nameof(DecodeMgc));
                return null;
            }
            try {
                int mgcSize = mgc.Length / f0Length;
                unsafe {
                    IntPtr buffer = IntPtr.Zero;
                    int size = DecodeMgc(f0Length, mgc, mgcSize, fftSize, fs, ref buffer);
                    var data = new double[f0Length * size];
                    Marshal.Copy(buffer, data, 0, data.Length);
                    Marshal.FreeCoTaskMem(buffer);
                    var output = new double[f0Length, size];
                    Buffer.BlockCopy(data, 0, output, 0, data.Length * sizeof(double));
                    return output;
                }
            } catch (Exception e) when (e is DllNotFoundException || e is BadImageFormatException || e is EntryPointNotFoundException) {
                TripCircuitBreaker(e, nameof(DecodeMgc));
                return null;
            } catch (Exception e) {
                Log.Error(e, "Failed to decode.");
                return null;
            }
        }

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern int DecodeBap(
            int f0Length, double[] bap,
            int fftSize, int fs, ref IntPtr aperiodicity);

        public static double[,] DecodeBap(int f0Length, double[] bap, int fftSize, int fs) {
            if (!IsAvailable) {
                TripCircuitBreaker(null, nameof(DecodeBap));
                return null;
            }
            try {
                unsafe {
                    IntPtr buffer = IntPtr.Zero;
                    int size = DecodeBap(f0Length, bap, fftSize, fs, ref buffer);
                    var data = new double[f0Length * size];
                    Marshal.Copy(buffer, data, 0, data.Length);
                    Marshal.FreeCoTaskMem(buffer);
                    var output = new double[f0Length, size];
                    Buffer.BlockCopy(data, 0, output, 0, data.Length * sizeof(double));
                    return output;
                }
            } catch (Exception e) when (e is DllNotFoundException || e is BadImageFormatException || e is EntryPointNotFoundException) {
                TripCircuitBreaker(e, nameof(DecodeBap));
                return null;
            } catch (Exception e) {
                Log.Error(e, "Failed to decode.");
                return null;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct AnalysisConfig {
            public int fs;
            public int hop_size;
            public int fft_size;
            public float f0_floor;
            public double frame_ms;
        };

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern void InitAnalysisConfig(ref AnalysisConfig config,
            int fs, int hop_size, int fft_size);

        public static AnalysisConfig InitAnalysisConfig(int fs, int hop_size, int fft_size) {
            AnalysisConfig config = new AnalysisConfig {
                fs = fs,
                hop_size = hop_size,
                fft_size = fft_size,
                f0_floor = 71.0f,
                frame_ms = 1000.0 * hop_size / fs,
            };
            if (HasNativeV2Analysis && IsAvailable) {
                try {
                    InitAnalysisConfig(ref config, fs, hop_size, fft_size);
                } catch (EntryPointNotFoundException) {
                } catch (DllNotFoundException ex) {
                    TripCircuitBreaker(ex, nameof(InitAnalysisConfig));
                }
            }
            return config;
        }

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern unsafe void WorldAnalysis(
            ref AnalysisConfig config, float[] samples, int num_samples,
            double** f0_out, double** sp_env_out, double** ap_out,
            ref int num_frames);
        public static unsafe void WorldAnalysis(ref AnalysisConfig config, float[] samples,
            out NDArray f0Out, out NDArray spEnv, out NDArray ap, out int num_frames) {
            double* f0Ptr = null;
            double* spEnvPtr = null;
            double* apPtr = null;
            num_frames = 0;

            WorldAnalysis(ref config, samples, samples.Length, &f0Ptr, &spEnvPtr, &apPtr, ref num_frames);

            int spSize = config.fft_size / 2 + 1;

            f0Out = np.ndarray(new Shape(num_frames), typeof(double));
            spEnv = np.ndarray(new Shape(num_frames, spSize), typeof(double));
            ap = np.ndarray(new Shape(num_frames, spSize), typeof(double));

            Buffer.MemoryCopy(f0Ptr, f0Out.Data<double>().Address,
                num_frames * sizeof(double), num_frames * sizeof(double));
            Buffer.MemoryCopy(spEnvPtr, spEnv.Data<double>().Address,
                num_frames * spSize * sizeof(double), num_frames * spSize * sizeof(double));
            Buffer.MemoryCopy(apPtr, ap.Data<double>().Address,
                num_frames * spSize * sizeof(double), num_frames * spSize * sizeof(double));

            Marshal.FreeCoTaskMem(new IntPtr(f0Ptr));
            Marshal.FreeCoTaskMem(new IntPtr(spEnvPtr));
            Marshal.FreeCoTaskMem(new IntPtr(apPtr));
        }

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern unsafe void WorldAnalysisF0In(
            ref AnalysisConfig config, float[] samples, int num_samples,
            double[] f0_in, int num_frames, double* sp_env_out, double* ap_out);
        public static unsafe void WorldAnalysisF0In(ref AnalysisConfig config, float[] samples,
            double[] f0In, out NDArray spEnv, out NDArray ap) {
            int numFrames = f0In.Length;
            int spSize = config.fft_size / 2 + 1;
            spEnv = np.ndarray(new Shape(numFrames, spSize), typeof(double));
            ap = np.ndarray(new Shape(numFrames, spSize), typeof(double));
            WorldAnalysisF0In(ref config, samples, samples.Length, f0In, numFrames,
                spEnv.Data<double>().Address, ap.Data<double>().Address);
        }

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern int WorldSynthesis(
            double[] f0, int f0Length,
            double[,] mgcOrSp, bool isMgc, int mgcSize,
            double[,] bapOrAp, bool isBap, int fftSize,
            double framePeriod, int fs, ref IntPtr y,
            double[] gender, double[] tension,
            double[] breathiness, double[] voicing);

        public static double[] WorldSynthesis(
            double[] f0,
            double[,] mgcOrSp, bool isMgc, int mgcSize,
            double[,] bapOrAp, bool isBap, int fftSize,
            double framePeriod, int fs,
            double[] gender, double[] tension,
            double[] breathiness, double[] voicing) {
            unsafe {
                IntPtr buffer = IntPtr.Zero;
                int size = WorldSynthesis(
                    f0, f0.Length,
                    mgcOrSp, isMgc, mgcSize,
                    bapOrAp, isBap, fftSize,
                    framePeriod, fs, ref buffer,
                    gender, tension, breathiness, voicing);
                var data = new double[size];
                Marshal.Copy(buffer, data, 0, size);
                Marshal.FreeCoTaskMem(buffer);
                return data;
            }
        }

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern int WorldSynthesis(
            double[] f0, int f0Length,
            double[] mgcOrSp, bool isMgc, int mgcSize,
            double[] bapOrAp, bool isBap, int fftSize,
            double framePeriod, int fs, ref IntPtr y,
            double[] gender, double[] tension,
            double[] breathiness, double[] voicing);

        public static double[] WorldSynthesis(
            double[] f0,
            double[] mgcOrSp, bool isMgc, int mgcSize,
            double[] bapOrAp, bool isBap, int fftSize,
            double framePeriod, int fs,
            double[] gender, double[] tension,
            double[] breathiness, double[] voicing) {
            unsafe {
                IntPtr buffer = IntPtr.Zero;
                int size = WorldSynthesis(
                    f0, f0.Length,
                    mgcOrSp, isMgc, mgcSize,
                    bapOrAp, isBap, fftSize,
                    framePeriod, fs, ref buffer,
                    gender, tension, breathiness, voicing);
                var data = new double[size];
                Marshal.Copy(buffer, data, 0, size);
                Marshal.FreeCoTaskMem(buffer);
                return data;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SynthRequest {
            public int sample_fs;
            public int sample_length;
            public IntPtr sample;
            public int frq_length;
            public IntPtr frq;
            public int tone;
            public double con_vel;
            public double offset;
            public double required_length;
            public double consonant;
            public double cut_off;
            public double volume;
            public double modulation;
            public double tempo;
            public int pitch_bend_length;
            public IntPtr pitch_bend;
            public int flag_g;
            public int flag_O;
            public int flag_P;
            public int flag_Mt;
            public int flag_Mb;
            public int flag_Mv;
        };

        class SynthRequestWrapper : IDisposable {
            public SynthRequest request;
            private bool disposedValue;
            private GCHandle[] handles;

            public SynthRequestWrapper(ResamplerItem item) {
                int fs = 44100;
                double[] sample;
                using (var waveStream = Wave.OpenFile(item.inputFile)) {
                    sample = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0))
                        .Select(f => (double)f).ToArray();
                }
                if (sample == null || sample.Length == 0) {
                    sample = new double[4410];
                }
                string frqFile = VoicebankFiles.GetFrqFile(item.inputFile);
                GCHandle? pinnedFrq = null;
                byte[] frq = null;
                if (File.Exists(frqFile)) {
                    using (var frqStream = File.OpenRead(frqFile)) {
                        using (var memStream = new MemoryStream()) {
                            frqStream.CopyTo(memStream);
                            frq = memStream.ToArray();
                            pinnedFrq = GCHandle.Alloc(frq, GCHandleType.Pinned);
                        }
                    }
                }

                var pinnedSample = GCHandle.Alloc(sample, GCHandleType.Pinned);
                var pinnedPitchBend = GCHandle.Alloc(item.pitches, GCHandleType.Pinned);
                handles = pinnedFrq == null
                    ? new[] { pinnedSample, pinnedPitchBend }
                    : new[] { pinnedSample, pinnedPitchBend, pinnedFrq.Value };
                request = new SynthRequest {
                    sample_fs = fs,
                    sample_length = sample.Length,
                    sample = pinnedSample.AddrOfPinnedObject(),
                    frq_length = frq?.Length ?? 0,
                    frq = pinnedFrq?.AddrOfPinnedObject() ?? IntPtr.Zero,
                    tone = item.tone,
                    con_vel = item.velocity,
                    offset = item.offset,
                    required_length = item.durRequired,
                    consonant = item.consonant,
                    cut_off = item.cutoff,
                    volume = item.phone.direct ? 0 : item.volume,
                    modulation = item.modulation,
                    tempo = item.tempo,
                    pitch_bend_length = item.pitches.Length,
                    pitch_bend = pinnedPitchBend.AddrOfPinnedObject(),
                    flag_g = 0,
                    flag_O = 0,
                    flag_P = 86,
                    flag_Mt = 0,
                    flag_Mb = 0,
                    flag_Mv = 100,
                };
                var flag = item.flags.FirstOrDefault(f => f.Item1 == "g");
                if (flag != null && flag.Item2.HasValue) {
                    request.flag_g = flag.Item2.Value;
                }
                flag = item.flags.FirstOrDefault(f => f.Item1 == "O");
                if (flag != null && flag.Item2.HasValue) {
                    request.flag_O = flag.Item2.Value;
                }
                flag = item.flags.FirstOrDefault(f => f.Item1 == "P");
                if (flag != null && flag.Item2.HasValue) {
                    request.flag_P = flag.Item2.Value;
                }
                flag = item.flags.FirstOrDefault(f => f.Item1 == "Mt");
                if (flag != null && flag.Item2.HasValue) {
                    request.flag_Mt = flag.Item2.Value;
                }
                flag = item.flags.FirstOrDefault(f => f.Item1 == "Mb");
                if (flag != null && flag.Item2.HasValue) {
                    request.flag_Mb = flag.Item2.Value;
                }
                flag = item.flags.FirstOrDefault(f => f.Item1 == "Mv");
                if (flag != null && flag.Item2.HasValue) {
                    request.flag_Mv = flag.Item2.Value;
                }
                Validate(request);
            }
            static void Validate(SynthRequest request) {
                int frame_ms = 10;
                var total_ms = 1000.0 * request.sample_length / request.sample_fs; 
                // Auto-clamp offset within audio range to prevent crash
                if (request.offset < 0) {
                    request.offset = 0;
                } else if (request.offset >= total_ms) {
                    request.offset = Math.Max(0.0, total_ms - 20.0);
                }

                var in_start_ms = request.offset;
                double in_end_ms = request.cut_off < 0
                    ? in_start_ms - request.cut_off
                    : (request.cut_off > 0 ? total_ms - request.cut_off : total_ms);

                // If in_end_ms cuts before offset or exceeds duration, fallback to available audio up to end of file
                if (in_end_ms <= in_start_ms + frame_ms) {
                    in_end_ms = total_ms;
                }
                if (in_end_ms > total_ms) {
                    in_end_ms = total_ms;
                }
                if (in_end_ms <= in_start_ms + frame_ms) {
                    in_end_ms = Math.Min(total_ms, in_start_ms + frame_ms * 2.0);
                }

                // Adjust cut_off to match clamped in_end_ms with full double precision
                if (request.cut_off < 0) {
                    request.cut_off = -(in_end_ms - in_start_ms);
                } else {
                    request.cut_off = Math.Max(0.0, total_ms - in_end_ms);
                }

                var in_length_ms = in_end_ms - in_start_ms;
                int in_start_frame = (int)(in_start_ms / frame_ms); 
                int in_length_frame = (int)Math.Ceiling((in_start_ms + in_length_ms) / (double)frame_ms) - in_start_frame;
                int max_frames = (int)Math.Ceiling(total_ms / (double)frame_ms);
                if (in_start_frame + in_length_frame > max_frames) {
                    in_length_frame = Math.Max(1, max_frames - in_start_frame);
                }
                if (in_length_frame <= 0) {
                    in_length_frame = 1;
                }
            }

            protected virtual void Dispose(bool disposing) {
                if (!disposedValue) {
                    foreach (var handle in handles) {
                        handle.Free();
                    }
                    disposedValue = true;
                }
            }

            public void Dispose() {
                Dispose(disposing: true);
                GC.SuppressFinalize(this);
            }
        }

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern int Resample(IntPtr request, ref IntPtr y);

        public static float[] Resample(ResamplerItem item) {
            if (!IsAvailable) {
                TripCircuitBreaker(null, nameof(Resample));
                return Array.Empty<float>();
            }
            var requestWrapper = new SynthRequestWrapper(item);
            SynthRequest request = requestWrapper.request;
            try {
                unsafe {
                    IntPtr buffer = IntPtr.Zero;
                    int size = Resample(new IntPtr(&request), ref buffer);
                    var data = new float[size];
                    Marshal.Copy(buffer, data, 0, size);
                    Marshal.FreeCoTaskMem(buffer);
                    return data;
                }
            } catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException) {
                TripCircuitBreaker(ex, nameof(Resample));
                return Array.Empty<float>();
            } finally {
                requestWrapper.Dispose();
            }
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void LogCallback(string log);

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr PhraseSynthNew();

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern void PhraseSynthDelete(IntPtr phrase_synth);

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern void PhraseSynthAddRequest(
            IntPtr phrase_synth, IntPtr request,
            double posMs, double skipMs, double lengthMs,
            double fadeInMs, double fadeOutMs, LogCallback logCallback);

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern void PhraseSynthSetCurves(
            IntPtr phraseSynth, double[] f0,
            double[] gender, double[] tension,
            double[] breathiness, double[] voicing,
            int length, LogCallback logCallback);

        [DllImport("worldline", CallingConvention = CallingConvention.Cdecl)]
        static extern int PhraseSynthSynth(
            IntPtr phrase_synth,
            ref IntPtr y, LogCallback logCallback);

        public class PhraseSynth : IDisposable {
            private IntPtr ptr;
            private bool disposedValue;

            public PhraseSynth() {
                if (!IsAvailable) {
                    TripCircuitBreaker(null, nameof(PhraseSynth));
                    ptr = IntPtr.Zero;
                    return;
                }
                try {
                    ptr = PhraseSynthNew();
                } catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException) {
                    TripCircuitBreaker(ex, nameof(PhraseSynth));
                    ptr = IntPtr.Zero;
                }
            }

            protected virtual void Dispose(bool disposing) {
                if (!disposedValue) {
                    if (ptr != IntPtr.Zero) {
                        try {
                            PhraseSynthDelete(ptr);
                        } catch {
                        }
                        ptr = IntPtr.Zero;
                    }
                    disposedValue = true;
                }
            }

            ~PhraseSynth() {
                Dispose(disposing: false);
            }

            public void Dispose() {
                Dispose(disposing: true);
                GC.SuppressFinalize(this);
            }

            public void AddRequest(
                ResamplerItem item, double posMs, double skipMs,
                double lengthMs, double fadeInMs, double fadeOutMs) {
                if (ptr == IntPtr.Zero) {
                    return;
                }
                var requestWrapper = new SynthRequestWrapper(item);
                SynthRequest request = requestWrapper.request;
                try {
                    unsafe {
                        PhraseSynthAddRequest(
                            ptr, new IntPtr(&request),
                            posMs, skipMs, lengthMs,
                            fadeInMs, fadeOutMs, Log.Information);
                    }
                } finally {
                    requestWrapper.Dispose();
                }
            }

            public void SetCurves(
                double[] f0, double[] gender,
                double[] tension, double[] breathiness,
                double[] voicing) {
                if (ptr == IntPtr.Zero) {
                    return;
                }
                PhraseSynthSetCurves(
                    ptr, f0,
                    gender, tension, breathiness, voicing,
                    f0.Length, Log.Information);
            }

            public float[] Synth() {
                if (ptr == IntPtr.Zero) {
                    return Array.Empty<float>();
                }
                IntPtr buffer = IntPtr.Zero;
                int size = PhraseSynthSynth(ptr, ref buffer, Log.Information);
                var data = new float[size];
                Marshal.Copy(buffer, data, 0, size);
                Marshal.FreeCoTaskMem(buffer);
                return data;
            }
        }

        class SynthSegment {
            public readonly AnalysisConfig config;
            public NDArray f0;
            public NDArray spEnv;
            public NDArray ap;

            public int skipFrames;
            public int p0;
            public int p1;
            public int p3;
            public int p4;

            public SynthSegment(AnalysisConfig cfg, ResamplerItem item,
                double posMs, double skipMs, double lengthMs,
                double fadeInMs, double fadeOutMs) {
                const int fs = 44100;
                config = cfg;
                float[] samples;
                using (var waveStream = Wave.OpenFile(item.inputFile)) {
                    // Safe multi-sample-rate resampling: Wave.GetSamples automatically resamples any sample rate to 44.1kHz mono
                    samples = Wave.GetSamples(waveStream.ToSampleProvider().ToMono(1, 0)).ToArray();
                }
                if (samples == null || samples.Length == 0) {
                    samples = new float[4410];
                }

                var frq = new Frq();
                bool hasFrq = frq.Load(item.inputFile);
                var f0Src = F0(samples, fs, cfg.frame_ms, hasFrq ? -1 : 0);
                if (f0Src == null || f0Src.Length == 0) {
                    f0Src = new double[(int)Math.Ceiling(samples.Length / (double)cfg.hop_size)];
                }
                if (hasFrq) {
                    for (int i = 0; i < f0Src.Length; ++i) {
                        double ratio = (double)config.hop_size / frq.hopSize;
                        int index0 = (int)Math.Floor(i * ratio);
                        int index1 = (int)Math.Ceiling((i + 1) * ratio);
                        index0 = Math.Min(frq.f0.Length - 1, index0);
                        index1 = Math.Min(frq.f0.Length - 1, index1);
                        double sumF0 = 0.0;
                        int count = 0;
                        for (int j = index0; j <= index1; ++j) {
                            if (frq.f0[j] > config.f0_floor) {
                                sumF0 += frq.f0[j];
                                count += 1;
                            }
                        }
                        if (count > 0) {
                            f0Src[i] = sumF0 / count;
                        } else {
                            f0Src[i] = 0.0;
                        }
                    }
                }

                double totalAudioMs = samples.Length / (double)fs * 1000.0;
                double clampedOffset = Math.Clamp(item.offset, 0.0, Math.Max(0.0, totalAudioMs - 15.0));

                double srcEndMs;
                if (item.cutoff < 0) {
                    srcEndMs = clampedOffset - item.cutoff;
                } else if (item.cutoff > 0) {
                    srcEndMs = totalAudioMs - item.cutoff;
                } else {
                    srcEndMs = totalAudioMs;
                }

                // If cutoff cuts before offset or exceeds duration, fallback to available audio up to end of file
                if (srcEndMs <= clampedOffset + cfg.frame_ms) {
                    srcEndMs = totalAudioMs;
                }
                srcEndMs = Math.Clamp(srcEndMs, clampedOffset + cfg.frame_ms, totalAudioMs);

                int srcStartFrame = (int)Math.Floor(clampedOffset / cfg.frame_ms);
                int srcEndFrame = (int)Math.Ceiling(srcEndMs / cfg.frame_ms);
                srcStartFrame = Math.Clamp(srcStartFrame, 0, Math.Max(0, f0Src.Length - 1));
                srcEndFrame = Math.Clamp(srcEndFrame, srcStartFrame + 1, f0Src.Length);

                float wavMax = samples.Max(s => Math.Abs(s));

                // Expanded acoustic context padding: 8 frames (80ms) ensures CheapTrick FFT window (2048 samples = 46.4ms)
                // has full context around consonant attack, eliminating boundary truncation and muffled frequencies
                int trimStartFrame = Math.Max(0, srcStartFrame - 8);
                int trimEndFrame = Math.Min(f0Src.Length, srcEndFrame + 8);
                srcStartFrame -= trimStartFrame;
                srcEndFrame -= trimStartFrame;
                f0Src = f0Src[trimStartFrame..trimEndFrame];
                int trimStartSample = trimStartFrame * cfg.hop_size;
                int trimEndSample = Math.Min(samples.Length, trimEndFrame * cfg.hop_size);
                var untrimmedSamples = samples;
                samples = new float[(trimEndFrame - trimStartFrame) * cfg.hop_size];
                Array.Copy(untrimmedSamples, trimStartSample, samples, 0, Math.Min(samples.Length, trimEndSample - trimStartSample));

                // Gain control with gentle compression
                float gain = item.volume * 0.01f;
                int flag_P = 86;
                var itemFlag = item.flags.FirstOrDefault(f => f.Item1 == "P");
                if (itemFlag != null && itemFlag.Item2.HasValue) {
                    flag_P = itemFlag.Item2.Value;
                }
                float autoGain = GetAutoGain(samples, f0Src, wavMax, flag_P);
                gain *= autoGain;
                for (int i = 0; i < samples.Length; ++i) {
                    samples[i] = samples[i] * gain;
                }

                WorldAnalysisF0In(ref cfg, samples, f0Src, out var spEnvSrc, out var apSrc);

                int dstFrameCount = Math.Max(1, (int)Math.Ceiling(item.durRequired / cfg.frame_ms));
                double[] tDst = new double[dstFrameCount];
                {
                    double srcLengthMs = Math.Max(cfg.frame_ms, (srcEndFrame - srcStartFrame) * cfg.frame_ms);
                    double consonantSpeed = Math.Pow(0.5, 1.0 - item.velocity / 100.0);
                    double maxConsonantMs = Math.Max(0.0, srcLengthMs - cfg.frame_ms);
                    double srcConsonantMs = Math.Clamp(item.consonant, 0.0, maxConsonantMs);
                    double srcVowelMs = Math.Max(cfg.frame_ms, srcLengthMs - srcConsonantMs);

                    double dstLengthMs = tDst.Length * cfg.frame_ms;
                    double dstConsonantMs = consonantSpeed > 0.001 ? srcConsonantMs / consonantSpeed : srcConsonantMs;
                    if (dstConsonantMs > dstLengthMs - cfg.frame_ms) {
                        dstConsonantMs = Math.Max(0.0, dstLengthMs - cfg.frame_ms);
                    }
                    double dstVowelMs = Math.Max(cfg.frame_ms, dstLengthMs - dstConsonantMs);

                    for (int i = 0; i < tDst.Length; ++i) {
                        double dstMs = i * cfg.frame_ms;
                        double srcMs;
                        if (dstMs < dstConsonantMs) {
                            // Consonant region: scale according to velocity
                            srcMs = dstMs * consonantSpeed;
                            if (srcMs > srcConsonantMs) srcMs = srcConsonantMs;
                        } else {
                            // Vowel region
                            double vowelMs = dstMs - dstConsonantMs;
                            if (dstVowelMs <= srcVowelMs) {
                                // Short note: stretch or compress vowel smoothly
                                double vowelSpeed = srcVowelMs / dstVowelMs;
                                srcMs = srcConsonantMs + vowelMs * vowelSpeed;
                            } else {
                                // Long sustain note: note is longer than recorded vowel.
                                // Use continuous reflective (ping-pong) micro-looping in the steady vowel zone
                                // to eliminate robotic formant freezing and keep the natural voice vibrant and bright!
                                double vStart = srcConsonantMs + 0.25 * srcVowelMs;
                                double vEnd = Math.Max(vStart + 10.0, srcLengthMs - 10.0);
                                double loopLen = vEnd - vStart;
                                double transMs = vStart - srcConsonantMs;

                                if (vowelMs <= transMs) {
                                    srcMs = srcConsonantMs + vowelMs;
                                } else {
                                    double sustainMs = vowelMs - transMs;
                                    double advance = sustainMs * 0.80; // natural acoustic tempo
                                    if (loopLen > 15.0) {
                                        double cycle = advance / loopLen;
                                        int cycleNum = (int)Math.Floor(cycle);
                                        double rem = advance - cycleNum * loopLen;
                                        srcMs = (cycleNum % 2 == 0) ? (vStart + rem) : (vEnd - rem);
                                    } else {
                                        srcMs = vStart + loopLen * 0.5;
                                    }
                                }
                            }
                        }
                        srcMs = Math.Clamp(srcMs, 0.0, srcLengthMs);
                        tDst[i] = srcMs / cfg.frame_ms + srcStartFrame;
                    }
                }

                var f0Dst = np.ndarray(new Shape(tDst.Length), typeof(double));
                var spEnvDst = np.ndarray(new Shape(tDst.Length, spEnvSrc.shape[1]), typeof(double));
                var apDst = np.ndarray(new Shape(tDst.Length, apSrc.shape[1]), typeof(double));
                int spBins = spEnvSrc.shape[1];
                int presenceCutoffBin = Math.Min(spBins, (int)(6000.0 / (fs / (double)cfg.fft_size)));

                for (int i = 0; i < tDst.Length; ++i) {
                    double pos = Math.Clamp(tDst[i], 0.0, Math.Max(0.0, f0Src.Length - 1.0001));
                    int index = (int)Math.Floor(pos);
                    double frac = pos - index;
                    index = Math.Clamp(index, 0, Math.Max(0, f0Src.Length - 1));
                    if (index + 1 < f0Src.Length) {
                        double f0A = f0Src[index];
                        double f0B = f0Src[index + 1];
                        if (f0A > config.f0_floor && f0B > config.f0_floor) {
                            f0Dst[i] = f0A * (1.0 - frac) + f0B * frac;
                        } else if (f0A > config.f0_floor) {
                            f0Dst[i] = frac < 0.5 ? f0A : 0.0;
                        } else if (f0B > config.f0_floor) {
                            f0Dst[i] = frac >= 0.5 ? f0B : 0.0;
                        } else {
                            f0Dst[i] = 0.0;
                        }
                        spEnvDst[i] = spEnvSrc[index] * (1.0 - frac) + spEnvSrc[index + 1] * frac;
                        apDst[i] = apSrc[index] * (1.0 - frac) + apSrc[index + 1] * frac;
                    } else {
                        f0Dst[i] = f0Src[index];
                        spEnvDst[i] = spEnvSrc[index];
                        apDst[i] = apSrc[index];
                    }

                    // Brightness & Brilliance: For voiced frames, preserve harmonic definition
                    // by gently bounding aperiodicity in the vocal presence band (< 6 kHz)
                    if (f0Dst.GetAtIndex<double>(i) > config.f0_floor) {
                        int rowOffset = i * spBins;
                        for (int k = 0; k < presenceCutoffBin; ++k) {
                            int flatIdx = rowOffset + k;
                            if (apDst.GetAtIndex<double>(flatIdx) > 0.80) {
                                apDst.SetAtIndex<double>(0.80, flatIdx);
                            }
                        }
                    }
                }

                f0 = f0Dst;
                spEnv = spEnvDst;
                ap = apDst;

                skipFrames = (int)Math.Round(skipMs / cfg.frame_ms);
                p0 = (int)Math.Round(posMs / cfg.frame_ms);
                p1 = (int)Math.Round((posMs + fadeInMs) / cfg.frame_ms);
                p3 = (int)Math.Round((posMs + lengthMs - fadeOutMs) / cfg.frame_ms);
                p4 = (int)Math.Round((posMs + lengthMs) / cfg.frame_ms);
                p0 = Math.Max(0, p0);
                p1 = Math.Max(p0 + 1, p1);
                p3 = Math.Max(p1, Math.Min(p4 - 1, p3));
                p4 = Math.Max(p3 + 1, p4);
            }

            float GetAutoGain(float[] samples, double[] f0, float wavMax, int peakComp) {
                float segMax = samples.Max(s => Math.Abs(s));
                double voicedRatio = f0.Count(f => f > config.f0_floor) / (double)f0.Length;
                double weight = 1.0 / (1.0 + Math.Exp(5.0 - 10.0 * voicedRatio));
                float max = segMax * (float)weight + wavMax * (1.0f - (float)weight);
                
                // Reduce peakComp intensity to prevent noise boosting / crackling
                double compressionPower = peakComp * 0.005; // Reduced from 0.01 for smoother gain control
                float autoGain = (max < 1e-3f) ? 1.0f : (float)Math.Pow(0.5 / max, compressionPower);
                
                // Clamp autoGain to prevent extreme amplification of background noise
                return Math.Min(autoGain, 2.5f);
            }
        }

        public class PhraseSynthV2 {
            readonly AnalysisConfig config;
            readonly List<SynthSegment> segments = new List<SynthSegment>();

            double[]? f0Curve;
            double[]? genderCurve;
            double[]? tensionCurve;
            double[]? breathinessCurve;
            double[]? voicingCurve;

            public PhraseSynthV2(int fs, int hopSize, int fftSize) {
                config = InitAnalysisConfig(fs, hopSize, fftSize);
            }

            public void AddRequest(ResamplerItem item,
                double posMs, double skipMs, double lengthMs,
                double fadeInMs, double fadeOutMs) {
                segments.Add(new SynthSegment(config, item,
                    posMs, skipMs, lengthMs, fadeInMs, fadeOutMs));
            }

            public void SetCurves(
                double[] f0, double[] gender,
                double[] tension, double[] breathiness,
                double[] voicing) {
                f0Curve = f0;
                genderCurve = gender;
                tensionCurve = tension;
                breathinessCurve = breathiness;
                voicingCurve = voicing;
            }

            public (int, NDArray, NDArray, NDArray) SynthFeatures() {
                int spSize = config.fft_size / 2 + 1;
                int totalFrames = segments.Max(s => s.p4) + 1;
                NDArray f0Out = np.zeros<double>(totalFrames);
                NDArray spEnvOut = np.full<double>(1e-12, new int[] { totalFrames, spSize });
                NDArray apOut = np.full<double>(1.0, new int[] { totalFrames, spSize });
                NDArray dirty = np.zeros<int>(totalFrames);

                for (int i = 0; i < segments.Count; ++i) {
                    var segment = segments[i];
                    int segLen = segment.f0.shape[0];
                    for (int j = segment.p0; j < segment.p4 && j < totalFrames; ++j) {
                        double linearWeight = 1.0;
                        if (j < segment.p1) {
                            linearWeight = Math.Clamp((double)(j - segment.p0) / Math.Max(1, segment.p1 - segment.p0), 0.0, 1.0);
                        } else if (j >= segment.p3) {
                            linearWeight = Math.Clamp((double)(segment.p4 - j) / Math.Max(1, segment.p4 - segment.p3), 0.0, 1.0);
                        }
                        // Cosine smooth crossfade curve: eliminates click / pop at fade boundaries
                        double weight = 0.5 * (1.0 - Math.Cos(Math.PI * linearWeight));

                        int segIdx = segment.skipFrames + j - segment.p0;
                        segIdx = Math.Clamp(segIdx, 0, segLen - 1);

                        if (dirty.GetAtIndex<int>(j) == 0 || weight > 0.5) {
                            f0Out[j] = segment.f0[segIdx];
                        }
                        spEnvOut[j] = spEnvOut[j] + segment.spEnv[segIdx] * weight;
                        double wa = dirty.GetAtIndex<int>(j) == 0 ? 0.0 : (1.0 - weight);
                        double wb = dirty.GetAtIndex<int>(j) == 0 ? 1.0 : weight;
                        apOut[j] = apOut[j] * wa + segment.ap[segIdx] * wb;
                        dirty[j] = 1;
                    }
                }

                if (f0Curve != null) {
                    for (int i = 0; i < totalFrames; ++i) {
                        if (f0Out.GetAtIndex<double>(i) > config.f0_floor) {
                            f0Out[i] = f0Curve[i];
                        }
                    }
                }

                return (totalFrames, f0Out, spEnvOut, apOut);
            }

            public float[] Synth() {
                if (segments.Count == 0) {
                    return new float[0];
                }
                var (totalFrames, f0Out, spEnvOut, apOut) = SynthFeatures();
                int spSize = config.fft_size / 2 + 1;
                double[] f0Array = f0Out.ToArray<double>();
                double[] spEnvArray = spEnvOut.ToArray<double>();
                double[] apArray = apOut.ToArray<double>();
                double[] samples = WorldSynthesis(
                    f0Array,
                    spEnvArray, false, spSize,
                    apArray, false, config.fft_size,
                    config.frame_ms, config.fs,
                    genderCurve ?? Enumerable.Repeat(0.5, totalFrames).ToArray(),
                    tensionCurve ?? Enumerable.Repeat(0.5, totalFrames).ToArray(),
                    breathinessCurve ?? Enumerable.Repeat(0.5, totalFrames).ToArray(),
                    voicingCurve ?? Enumerable.Repeat(1.0, totalFrames).ToArray());
                return samples.Select(s => (float)s).ToArray();
            }
        }
    }
}