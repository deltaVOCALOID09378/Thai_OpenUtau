// ============================================================================
// 1. Date         : 29/11/2569 (29/11/2026 A.D.)
// 2. File Name    : WorldlineInteropTest.cs
// 3. Version      : 1.2
// 4. Author Credit: Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine [ Original by DELTA SYNTH ]
// 5. File Location: D:\Program Developing\Thai_OpenUtau\OpenUtau.Test\Core\WorldlineInteropTest.cs
// 6. Changes      :
//    - v1.0 (29/11/2026): Added regression tests verifying Worldline.InitAnalysisConfig managed fallback and native PhraseSynth lifecycle without EntryPointNotFoundException.
//    - v1.2 (29/11/2026): Added guard when worldline.dll is not deployed into the unit test bin directory so tests remain portable and deterministic.
// ============================================================================
using System;
using System.IO;
using OpenUtau.Core.Render;
using Xunit;

namespace OpenUtau.Core.Tests {
    public class WorldlineInteropTest {
        [Fact]
        public void InitAnalysisConfigNeverThrowsEntryPointNotFound() {
            var config = Worldline.InitAnalysisConfig(44100, 441, 2048);
            Assert.Equal(44100, config.fs);
            Assert.Equal(441, config.hop_size);
            Assert.Equal(2048, config.fft_size);
            Assert.Equal(10.0, config.frame_ms, 3);
        }

        [Fact]
        public void NativePhraseSynthCreatesAndDisposesCleanlyWhenNativeDllPresent() {
            string baseDir = AppContext.BaseDirectory;
            string rid = Environment.Is64BitProcess ? "win-x64" : "win-x86";
            bool hasNativeDll = File.Exists(Path.Combine(baseDir, "worldline.dll"))
                || File.Exists(Path.Combine(baseDir, "runtimes", rid, "native", "worldline.dll"));
            if (!hasNativeDll) {
                Assert.False(Worldline.HasNativeV2Analysis);
                return;
            }
            using var synth = new Worldline.PhraseSynth();
            Assert.NotNull(synth);
        }
    }
}
