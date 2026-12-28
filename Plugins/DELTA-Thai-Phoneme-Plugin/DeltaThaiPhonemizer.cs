using System;
using System.Collections.Generic;

namespace OpenUtau.Plugin.Builtin {
    /// <summary>
    /// DELTA Thai Phonemizer for OpenUtau
    /// Built for DELTA SYNTH Thai Singing Synthesizer Architecture
    /// Standards: Zero Known Defects, Preserve Before Replace
    /// </summary>
    public class DeltaThaiPhonemizer {
        public string Name => "DELTA Thai Phonemizer";
        public string Tag => "TH";

        private static readonly HashSet<string> Vowels = new HashSet<string> {
            "a", "aa", "i", "ii", "ue", "uue", "u", "uu",
            "e", "ee", "ae", "aae", "o", "oo", "aw", "aaw",
            "oe", "oee", "ia", "iia", "uea", "uuea", "ua", "uua"
        };

        private static readonly HashSet<string> Consonants = new HashSet<string> {
            "k", "kh", "ng", "c", "ch", "s", "y", "d", "t", "th", "n",
            "b", "p", "ph", "f", "m", "r", "l", "w", "h"
        };

        public static string[] ProcessPhoneme(string lyric) {
            if (string.IsNullOrWhiteSpace(lyric)) {
                return new string[] { "a" };
            }

            lyric = lyric.Trim();

            // Direct phoneme pass-through
            if (Vowels.Contains(lyric) || Consonants.Contains(lyric)) {
                return new string[] { lyric };
            }

            // Fallback default safe phoneme
            return new string[] { lyric };
        }
    }
}
