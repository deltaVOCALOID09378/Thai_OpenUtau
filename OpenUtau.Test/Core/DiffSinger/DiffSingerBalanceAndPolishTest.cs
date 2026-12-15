// ============================================================================
// Date         : 15/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : DiffSingerBalanceAndPolishTest.cs
// Version      : 1.0
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI
// File Location: OpenUtau.Test/Core/DiffSinger/DiffSingerBalanceAndPolishTest.cs
// Description  : Regression tests for DiffSinger BOM-safe phoneme loading, vocoder NaN/soft-limit/micro-fade polish, user expression smoothing, log-pitch unvoiced interpolation, and fast speaker embedding lookup.
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using OpenUtau.Core.DiffSinger;
using OpenUtau.Core.Util;
using Xunit;

namespace OpenUtau.Core {
    public class DiffSingerBalanceAndPolishTest {
        [Fact]
        public void LoadPhonemesStripsUtf8BomAndCarriageReturn() {
            string path = Path.Combine(Path.GetTempPath(), $"ds-phonemes-{Guid.NewGuid():N}.txt");
            try {
                byte[] bom = Encoding.UTF8.GetPreamble();
                byte[] body = Encoding.UTF8.GetBytes("SP\r\nAP\r\nth/a\r\nth/k\r\n");
                using (var fs = File.Create(path)) {
                    fs.Write(bom, 0, bom.Length);
                    fs.Write(body, 0, body.Length);
                }
                var tokens = DiffSingerUtils.LoadPhonemes(path);
                Assert.Equal(0, tokens["SP"]);
                Assert.Equal(1, tokens["AP"]);
                Assert.Equal(2, tokens["th/a"]);
                Assert.Equal(3, tokens["th/k"]);
            } finally {
                if (File.Exists(path)) {
                    File.Delete(path);
                }
            }
        }

        [Fact]
        public void VocoderPolishScrubsNaNSoftLimitsAndFadesEdges() {
            var samples = new float[2048];
            Array.Fill(samples, 0.5f);
            samples[500] = float.NaN;
            samples[501] = float.PositiveInfinity;
            samples[502] = 1.5f;
            samples[503] = -2.0f;

            DiffSingerRenderer.SanitizeAndPolishVocoderOutput(samples, 44100);

            Assert.Equal(0f, samples[0]);
            Assert.Equal(0f, samples[^1]);
            Assert.Equal(0f, samples[500]);
            Assert.Equal(0f, samples[501]);
            Assert.InRange(samples[502], 0.98f, 1.0f);
            Assert.InRange(samples[503], -1.0f, -0.98f);
            Assert.Equal(0.5f, samples[1024], 5);
        }

        [Fact]
        public void SmoothUserExpressionPreservesFlatCurvesAndSmoothsSteps() {
            var flat = new float[] { 0f, 0f, 0f, 0f, 0f };
            DiffSingerRenderer.SmoothUserExpressionCurveInPlace(flat);
            Assert.All(flat, v => Assert.Equal(0f, v));

            var stepped = new float[] { 0f, 0f, 100f, 100f, 100f };
            DiffSingerRenderer.SmoothUserExpressionCurveInPlace(stepped);
            Assert.Equal(0f, stepped[0]);
            Assert.InRange(stepped[1], 19f, 21f);
            Assert.InRange(stepped[2], 79f, 81f);
            Assert.Equal(100f, stepped[4]);
        }

        [Fact]
        public void UnvoicedConsonantLogPitchInterpolatesMusicallyAcrossOctave() {
            bool prevPref = Preferences.Default.DiffSingerUnvoicedConsonantAcousticF0Interpolate;
            try {
                Preferences.Default.DiffSingerUnvoicedConsonantAcousticF0Interpolate = true;
                var phonemes = new[] { "th/s" };
                var durations = new List<int> { 2, 3, 2 };
                // Octave jump from 200 Hz to 400 Hz: musical midpoint in semitones is 200 * sqrt(2) ~= 282.84 Hz.
                var f0 = new float[] { 200f, 200f, 50f, 50f, 50f, 400f, 400f };
                var target = new HashSet<string>(StringComparer.Ordinal) { "th/s" };

                DiffSingerUnvoicedConsonantPatch.ApplyAcousticF0(phonemes, durations, 11.6f, f0, target);

                Assert.InRange(f0[3], 280f, 286f);
            } finally {
                Preferences.Default.DiffSingerUnvoicedConsonantAcousticF0Interpolate = prevPref;
            }
        }

        [Fact]
        public void SpeakerEmbedManagerBlendsVectorsAndMatchesCaseInsensitiveSuffix() {
            string dir = Path.Combine(Path.GetTempPath(), $"ds-spk-{Guid.NewGuid():N}");
            Directory.CreateDirectory(dir);
            try {
                var cfg = new DsConfig {
                    hiddenSize = 4,
                    speakers = new List<string> { "Main", "Soft" },
                };
                void WriteEmb(string name, float[] vals) {
                    using var bw = new BinaryWriter(File.Create(Path.Combine(dir, name + ".emb")));
                    foreach (var v in vals) bw.Write(v);
                }
                WriteEmb("Main", new[] { 1f, 2f, 3f, 4f });
                WriteEmb("Soft", new[] { 5f, 6f, 7f, 8f });

                var mgr = new DiffSingerSpeakerEmbedManager(cfg, dir);
                Assert.Equal(1, mgr.getSpeakerIndexBySuffix("soft"));
                var tensor = mgr.PhraseSpeakerEmbedByPhone(new[] { "main", "SOFT" });
                Assert.Equal(new[] { 1, 2, 4 }, tensor.Dimensions.ToArray());
                Assert.Equal(1f, tensor[0, 0, 0]);
                Assert.Equal(8f, tensor[0, 1, 3]);
            } finally {
                Directory.Delete(dir, true);
            }
        }
    }
}
