// ============================================================================
// 1. Date         : 27/12/2569 (27/12/2026 A.D.)
// 2. File Name    : AutoPhonemizerSelector.cs
// 3. Version      : 1.0
// 4. Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine
// 5. File Location: OpenUtau.Core/Util/AutoPhonemizerSelector.cs
// 6. Purpose      : Automatically selects the most suitable compatible Phonemizer
//                   based on the lyrics currently present on a track whenever a
//                   Voicebank is selected without an explicit phonemizer override.
// ============================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Api;
using OpenUtau.Core.DiffSinger;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core.Util {
    public enum DetectedLyricLanguage {
        Unknown,
        Thai,
        Japanese,
        Chinese,
        Korean,
        English,
    }

    public static class AutoPhonemizerSelector {
        /// <summary>
        /// Analyzes the Unicode script distribution of all lyrics in the given track's voice parts
        /// and returns the dominant language.
        /// </summary>
        public static DetectedLyricLanguage DetectTrackLanguage(UProject? project, UTrack? track) {
            if (project?.parts == null || track == null) {
                return DetectedLyricLanguage.Unknown;
            }
            int trackNo = track.TrackNo;
            var lyrics = project.parts
                .OfType<UVoicePart>()
                .Where(p => p.trackNo == trackNo)
                .SelectMany(p => p.notes)
                .Select(n => n.lyric);
            return DetectLanguageFromLyrics(lyrics);
        }

        /// <summary>
        /// Pure single-pass Unicode script detector for lyrics collections.
        /// </summary>
        public static DetectedLyricLanguage DetectLanguageFromLyrics(IEnumerable<string?> lyrics) {
            if (lyrics == null) {
                return DetectedLyricLanguage.Unknown;
            }
            int thaiCount = 0;
            int kanaCount = 0;
            int hangulCount = 0;
            int cjkCount = 0;
            int latinCount = 0;

            foreach (var raw in lyrics) {
                if (string.IsNullOrWhiteSpace(raw)) {
                    continue;
                }
                string s = raw.Trim();
                // Skip continuation / rest tokens
                if (s is "-" or "+" or "+~" or "R" or "SP" or "AP" or "r") {
                    continue;
                }
                foreach (char c in s) {
                    if (c >= '\u0E00' && c <= '\u0E7F') {
                        thaiCount++;
                    } else if ((c >= '\u3040' && c <= '\u309F') || (c >= '\u30A0' && c <= '\u30FF')) {
                        kanaCount++;
                    } else if ((c >= '\uAC00' && c <= '\uD7AF') || (c >= '\u1100' && c <= '\u11FF')) {
                        hangulCount++;
                    } else if (c >= '\u4E00' && c <= '\u9FFF') {
                        cjkCount++;
                    } else if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) {
                        latinCount++;
                    }
                }
            }

            if (thaiCount > 0 && thaiCount >= kanaCount && thaiCount >= hangulCount && thaiCount >= cjkCount && thaiCount >= latinCount) {
                return DetectedLyricLanguage.Thai;
            }
            if (kanaCount > 0 && kanaCount >= hangulCount) {
                // Japanese kanji often accompanies kana, so any significant kana indicates Japanese.
                return DetectedLyricLanguage.Japanese;
            }
            if (hangulCount > 0 && hangulCount >= cjkCount && hangulCount >= latinCount) {
                return DetectedLyricLanguage.Korean;
            }
            if (cjkCount > 0 && cjkCount >= latinCount) {
                return DetectedLyricLanguage.Chinese;
            }
            if (latinCount > 0) {
                return DetectedLyricLanguage.English;
            }
            return DetectedLyricLanguage.Unknown;
        }

        /// <summary>
        /// Selects the best compatible registered PhonemizerFactory for the track's current lyrics
        /// and selected singer type. Returns null if no strong match exists.
        /// </summary>
        public static PhonemizerFactory? SelectBestPhonemizer(UProject? project, UTrack? track, USinger? singer) {
            if (singer == null || !singer.Found) {
                return null;
            }
            var detected = DetectTrackLanguage(project, track);
            var allFactories = PhonemizerFactory.GetAll();
            if (allFactories == null || allFactories.Length == 0) {
                return null;
            }

            bool isDiffSinger = singer.SingerType == USingerType.DiffSinger;
            var compatible = allFactories
                .Where(f => isDiffSinger
                    ? PhonemizerFactory.IsDiffSingerPhonemizer(f)
                    : !PhonemizerFactory.IsDiffSingerPhonemizer(f))
                .ToArray();

            if (compatible.Length == 0) {
                return isDiffSinger ? PhonemizerFactory.Get(typeof(DiffSingerPhonemizer)) : null;
            }

            if (detected == DetectedLyricLanguage.Unknown) {
                return isDiffSinger ? PhonemizerFactory.Get(typeof(DiffSingerPhonemizer)) : null;
            }

            if (isDiffSinger) {
                var dsMatch = FindDiffSingerMatch(compatible, detected);
                return dsMatch ?? PhonemizerFactory.Get(typeof(DiffSingerPhonemizer));
            }

            return FindClassicMatch(compatible, detected);
        }

        static PhonemizerFactory? FindDiffSingerMatch(PhonemizerFactory[] compatible, DetectedLyricLanguage lang) {
            string[] preferredNameTokens = lang switch {
                DetectedLyricLanguage.Thai => new[] { "thai", "th" },
                DetectedLyricLanguage.Japanese => new[] { "japanese", "ja" },
                DetectedLyricLanguage.Chinese => new[] { "chinese", "mandarin", "zh" },
                DetectedLyricLanguage.Korean => new[] { "korean", "ko" },
                DetectedLyricLanguage.English => new[] { "english", "en" },
                _ => Array.Empty<string>(),
            };
            foreach (var token in preferredNameTokens) {
                var match = compatible.FirstOrDefault(f =>
                    (f.name != null && f.name.Contains(token, StringComparison.OrdinalIgnoreCase)) ||
                    (f.type?.Name != null && f.type.Name.Contains($"DiffSinger{token}", StringComparison.OrdinalIgnoreCase)));
                if (match != null) {
                    return match;
                }
            }
            return null;
        }

        static PhonemizerFactory? FindClassicMatch(PhonemizerFactory[] compatible, DetectedLyricLanguage lang) {
            string[] preferredTypes = lang switch {
                DetectedLyricLanguage.Thai => new[] { "ThaiVCCVPhonemizer", "ThaiVCVPhonemizer", "ThaiArpasingPhonemizer", "ThaiCpVPhonemizer" },
                DetectedLyricLanguage.Japanese => new[] { "JapaneseVCVPhonemizer", "JapaneseCVVCPhonemizer", "JapanesePresampPhonemizer" },
                DetectedLyricLanguage.Chinese => new[] { "ChineseCVVCPhonemizer", "ChineseVCVPhonemizer", "ChineseCVVPlusPhonemizer" },
                DetectedLyricLanguage.Korean => new[] { "KoreanCVVCStandardPronunciationPhonemizer", "KoreanVCVPhonemizer", "KoreanCVCPhonemizer" },
                DetectedLyricLanguage.English => new[] { "EnglishVCCVPhonemizer", "ArpasingPhonemizer", "ArpasingPlusPhonemizer" },
                _ => Array.Empty<string>(),
            };
            foreach (var typeName in preferredTypes) {
                var match = compatible.FirstOrDefault(f =>
                    string.Equals(f.type?.Name, typeName, StringComparison.OrdinalIgnoreCase));
                if (match != null) {
                    return match;
                }
            }
            string? langCode = lang switch {
                DetectedLyricLanguage.Thai => "TH",
                DetectedLyricLanguage.Japanese => "JA",
                DetectedLyricLanguage.Chinese => "ZH",
                DetectedLyricLanguage.Korean => "KO",
                DetectedLyricLanguage.English => "EN",
                _ => null,
            };
            if (langCode != null) {
                return compatible.FirstOrDefault(f =>
                    string.Equals(f.language, langCode, StringComparison.OrdinalIgnoreCase));
            }
            return null;
        }
    }
}
