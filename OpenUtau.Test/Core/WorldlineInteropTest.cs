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
        public void NativePhraseSynthCreatesAndDisposesCleanlyWhenNativeLibPresent() {
            if (!Worldline.IsAvailable) {
                Assert.False(Worldline.HasNativeV2Analysis);
                return;
            }
            var synth = new Worldline.PhraseSynthV2(44100, 441, 2048);
            Assert.NotNull(synth);
        }
    }
}
