// ============================================================================
// 1. วัน/เดือน/ปี: 12 ธันวาคม พ.ศ. 2569 / 12 December 2026
// 2. ชื่อไฟล์โค้ด: ArpasingPhonemizer.cs
// 3. ลำดับเวอร์ชันของไฟล์: 2.5
// 4. เครดิตผู้สร้าง: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau / Stakira ]
// 5. ตำแหน่งที่จัดวางไฟล์: OpenUtau.Plugin.Builtin/ArpasingPhonemizer.cs
// 6. รายละเอียดการแก้ไขงาน: เพิ่มระบบปรับอัตราส่วน V-C สำหรับสระ ay/aw (สระเสียงยาวแบบ VC มาตรฐาน)
//    และเพิ่มกฎแบ่งพื้นที่เสียง 50/50 สำหรับตัวสะกดคำพิเศษ (รองรับไฟล์ตั้งค่าและแท็ก ~50) โดยคงโค้ดเดิมครบถ้วน
// ============================================================================

<<<<<<< Updated upstream
#nullable enable

=======
>>>>>>> Stashed changes
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OpenUtau.Api;
using OpenUtau.Core.G2p;
using OpenUtau.Core.Ustx;
using Serilog;

namespace OpenUtau.Plugin.Builtin {
    /// <summary>
    /// The English Arpasing Phonemizer (Enhanced by DELTA SYNTH).
    /// <para>
    /// Arpasing is a system that uses CMUdict as dictionary to convert English words to phoneme symbols.
    /// See http://www.speech.cs.cmu.edu/cgi-bin/cmudict and https://arpasing.neocities.org/en/faq.html.
    /// </para>
    /// </summary>
    [Phonemizer("English Arpasing Phonemizer", "EN ARPA", language: "EN")]
    public class ArpasingPhonemizer : LatinDiphonePhonemizer {
        // Thread-safe dictionary cache keyed by file path to minimize disk I/O and YAML re-parsing.
        private static readonly ConcurrentDictionary<string, CachedDictionary> DictCache =
            new ConcurrentDictionary<string, CachedDictionary>(StringComparer.OrdinalIgnoreCase);

        // Thread-safe cache for custom special coda word lists (arpasing_special_codas.txt).
        private static readonly ConcurrentDictionary<string, CachedWordSet> SpecialWordFileCache =
            new ConcurrentDictionary<string, CachedWordSet>(StringComparer.OrdinalIgnoreCase);

        // Matches trailing musical pitch suffixes such as "love_C4", "love C#4", or "loveBb3".
        private static readonly Regex PitchSuffixRegex =
            new Regex(@"[\s_]?[A-G](#|b)?[0-8]$", RegexOptions.Compiled);

        // Diphthongs requiring extended-vowel VC transition length so the glide is full without crowding the next word.
        private static readonly HashSet<string> ExtendedDiphthongVowels =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ay", "aw" };

        // Built-in special coda words calibrated with the 50/50 vowel-to-coda split rule for initial training.
        private static readonly HashSet<string> DefaultSpecialCodaWords =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
                "paradise", "edge", "world", "girl", "time", "mind",
                "down", "sound", "love", "voice", "breathe", "sing",
                "change", "star", "soul", "heart", "light", "night"
            };

        // Special final consonants (affricates, sibilants, rhotics/liquids, velar nasal) eligible for 50/50 coda training.
        private static readonly HashSet<string> SpecialCodaConsonants =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
                "jh", "ch", "zh", "sh", "z", "s", "dh", "th", "v", "r", "l", "ng"
            };

        // Acoustic ratio constants (preserved & extended from DELTA SYNTH timing guidelines).
        private const double DiphthongAyAwVcRatio = 0.36;   // ~36% VC glide share (elongated vowel feel while keeping next word clear)
        private const double SpecialCodaFiftyFiftyRatio = 0.50; // 50/50 split rule for special coda words
        private const double MinSafeSpacingMs = 10.0;        // Minimum 10 ms safety floor to prevent consonant clipping

        private sealed class CachedDictionary {
            public DateTime LastWriteUtc { get; init; }
            public IG2p Dictionary { get; init; }
        }

        private sealed class CachedWordSet {
            public DateTime LastWriteUtc { get; init; }
            public HashSet<string> Words { get; init; }
        }

        public ArpasingPhonemizer() {
            try {
                Initialize();
            } catch (Exception e) {
                Log.Error(e, "[ArpasingPhonemizer] Failed to initialize.");
            }
        }

        protected override IG2p LoadG2p() {
            var g2ps = new List<IG2p>();

            // 1. Load primary dictionary from plugin folder (with auto-template creation).
            string path = Path.Combine(PluginDir, "arpasing.yaml");
            if (!File.Exists(path)) {
                Directory.CreateDirectory(PluginDir);
                File.WriteAllBytes(path, Data.Resources.arpasing_template);
            }
            AddCachedDictionary(g2ps, path);

            // 2. Load optional user override dictionary from plugin folder if present.
            string customPluginDict = Path.Combine(PluginDir, "arpasing_custom.yaml");
            if (File.Exists(customPluginDict)) {
                AddCachedDictionary(g2ps, customPluginDict);
            }

            // 3. Load optional central DELTA SYNTH dictionary via environment variable (machine-independent).
            string centralDir = Environment.GetEnvironmentVariable("DELTA_SYNTH_CENTRAL");
            if (!string.IsNullOrWhiteSpace(centralDir)) {
                string centralDict = Path.Combine(centralDir, "Dictionaries", "arpasing.yaml");
                if (File.Exists(centralDict)) {
                    AddCachedDictionary(g2ps, centralDict);
                }
            }

            // 4. Load singer-specific dictionary from voicebank folder.
            if (singer != null && singer.Found && singer.Loaded && !string.IsNullOrWhiteSpace(singer.Location)) {
                string file = Path.Combine(singer.Location, "arpasing.yaml");
                if (File.Exists(file)) {
                    AddCachedDictionary(g2ps, file);
                }
            }

            // 5. Load base CMU/Arpabet G2P engine as final fallback.
            g2ps.Add(new ArpabetG2p());

            return new G2pFallbacks(g2ps.ToArray());
        }

        private static void AddCachedDictionary(List<IG2p> g2ps, string filePath) {
            try {
                DateTime writeTime = File.GetLastWriteTimeUtc(filePath);
                if (DictCache.TryGetValue(filePath, out var cached) && cached.LastWriteUtc == writeTime && cached.Dictionary != null) {
                    g2ps.Add(cached.Dictionary);
                    return;
                }

                string yamlContent = File.ReadAllText(filePath);
                IG2p built = G2pDictionary.NewBuilder().Load(yamlContent).Build();
                DictCache[filePath] = new CachedDictionary {
                    LastWriteUtc = writeTime,
                    Dictionary = built,
                };
                g2ps.Add(built);
            } catch (Exception e) {
                Log.Error(e, $"[ArpasingPhonemizer] Failed to load dictionary: {filePath}");
            }
        }

        public override void SetUp(Note[][] groups, UProject project, UTrack track) {
            base.SetUp(groups, project, track);

            if (groups == null || groups.Length == 0) {
                return;
            }

            // Resolve Thai repeat symbol ("ๆ") by inheriting the preceding valid lyric group.
            string lastValidLyric = null;
            for (int i = 0; i < groups.Length; i++) {
                if (groups[i] == null || groups[i].Length == 0) {
                    continue;
                }

                string current = groups[i][0].lyric?.Trim();
                if (string.IsNullOrEmpty(current)) {
                    continue;
                }

                if (current == "ๆ" && !string.IsNullOrEmpty(lastValidLyric)) {
                    groups[i][0].lyric = lastValidLyric;
                } else if (!IsControlOrRestLyric(current)) {
                    lastValidLyric = current;
                }
            }
        }

        protected override string[] GetSymbols(Note note) {
            string raw = note.lyric;
            if (string.IsNullOrWhiteSpace(raw)) {
                return base.GetSymbols(note);
            }

            // Strip inline "~50" / "[50]" special coda marker before dictionary lookup while preserving phonetic hints.
            string trimmed = StripSpecialCodaTag(raw.Trim(), out _);
            Note workingNote = note;
            workingNote.lyric = trimmed;

            // Preserve control markers (+, +~, +*, +2, -, R) and explicit phonetic hints ([...]).
            if (IsControlOrRestLyric(trimmed) || trimmed.Contains("[")) {
                return base.GetSymbols(workingNote);
            }

            // Guard against the single-vowel "a" slicing bug (e.g., corrupted dictionary entries like "a42128").
            if (string.Equals(trimmed, "a", StringComparison.OrdinalIgnoreCase)) {
                string[] aSymbols = base.GetSymbols(workingNote);
                if (aSymbols == null || aSymbols.Length == 0 || aSymbols.Length > 2) {
                    return new[] { "ah" };
                }
                return aSymbols;
            }

            // First try direct lookup with cleaned note.
            string[] direct = base.GetSymbols(workingNote);
            if (direct != null && direct.Length > 0) {
                return direct;
            }

            // Normalize trailing syllable hyphen (e.g., "was-" -> "was") and accidental pitch suffixes (e.g., "love_C4").
            string normalized = trimmed.TrimEnd('-').Trim();
            if (normalized.Length > 2) {
                normalized = PitchSuffixRegex.Replace(normalized, "").Trim();
            }

            if (!string.IsNullOrEmpty(normalized) && !string.Equals(normalized, trimmed, StringComparison.Ordinal)) {
                Note cleanedNote = workingNote;
                cleanedNote.lyric = normalized;
                string[] fallbackSymbols = base.GetSymbols(cleanedNote);
                if (fallbackSymbols != null && fallbackSymbols.Length > 0) {
                    return fallbackSymbols;
                }
            }

            return direct;
        }

        public override Result Process(Note[] notes, Note? prev, Note? next, Note? prevNeighbour, Note? nextNeighbour, Note[] prevs) {
            Result result = base.Process(notes, prev, next, prevNeighbour, nextNeighbour, prevs);

            if (result.phonemes == null || result.phonemes.Length < 2 || notes == null || notes.Length == 0) {
                return result;
            }

            // Determine total tick span across this note group (including tied '+' and '-' notes).
            int groupStartTick = notes[0].position;
            int groupEndTick = notes[notes.Length - 1].position + notes[notes.Length - 1].duration;
            int totalGroupTicks = Math.Max(0, groupEndTick - groupStartTick);
            if (totalGroupTicks <= 0) {
                return result;
            }

            // Evaluate whether this word/note qualifies for the 50/50 special coda split rule.
            string cleanLyric = ExtractNormalizedWord(notes[0].lyric, out bool explicitFiftyFiftyTag);
            bool isSpecialCodaWord = explicitFiftyFiftyTag || IsConfiguredSpecialCodaWord(cleanLyric);

            int minSafeTicks = EstimateMinSafeTicks(groupStartTick);
            Phoneme[] adjusted = (Phoneme[])result.phonemes.Clone();
            bool modified = false;

            for (int i = 0; i < adjusted.Length - 1; i++) {
                string currentAlias = adjusted[i].phoneme?.Trim() ?? string.Empty;
                string nextAlias = adjusted[i + 1].phoneme?.Trim() ?? string.Empty;

                // Match a sustained vowel V (e.g., "ay", "aw", "eh") followed immediately by a V-C transition (e.g., "ay s", "aw n").
                if (currentAlias.IndexOf(' ') >= 0 || currentAlias == "-" || currentAlias == "R") {
                    continue;
                }

                string[] vcParts = nextAlias.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (vcParts.Length != 2) {
                    continue;
                }

                string vcVowel = vcParts[0];
                string vcConsonant = vcParts[1];
                if (!string.Equals(currentAlias, vcVowel, StringComparison.OrdinalIgnoreCase) || vcConsonant == "-") {
                    continue;
                }

                bool isAyOrAwDiphthong = ExtendedDiphthongVowels.Contains(vcVowel);
                bool isSpecialCodaRuleTarget = isSpecialCodaWord ||
                                               (i + 2 >= adjusted.Length - 1 && SpecialCodaConsonants.Contains(vcConsonant) && isAyOrAwDiphthong);

                if (!isAyOrAwDiphthong && !isSpecialCodaRuleTarget) {
                    continue;
                }

                int vowelStartPos = adjusted[i].position;
                int originalVcPos = adjusted[i + 1].position;
                int codaEndPos = (i + 2 < adjusted.Length) ? adjusted[i + 2].position : totalGroupTicks;

                int availableSpan = codaEndPos - vowelStartPos;
                if (availableSpan <= minSafeTicks * 2) {
                    continue;
                }

                // Priority 1: Special Coda Words use the 50/50 split rule (50% vowel, 50% VC transition).
                // Priority 2: General ay/aw diphthongs use standard VC structure with a moderately extended vowel ratio (~36% VC).
                double targetVcShare = isSpecialCodaRuleTarget ? SpecialCodaFiftyFiftyRatio : DiphthongAyAwVcRatio;
                int desiredVcDuration = (int)Math.Round(availableSpan * targetVcShare);
                int candidateVcPos = codaEndPos - desiredVcDuration;

                // Only widen narrow VC slices (never shrink an already wider user-tuned VC transition).
                if (candidateVcPos >= originalVcPos) {
                    continue;
                }

                // Enforce Timing Safety on both boundaries so neither the vowel onset nor the trailing release clips.
                int minAllowedPos = vowelStartPos + minSafeTicks;
                int maxAllowedPos = codaEndPos - minSafeTicks;
                int safeVcPos = Math.Max(minAllowedPos, Math.Min(maxAllowedPos, candidateVcPos));

                if (safeVcPos != originalVcPos) {
                    adjusted[i + 1].position = safeVcPos;
                    modified = true;
                }
            }

            if (modified) {
                result.phonemes = adjusted;
            }

            return result;
        }

        protected override Dictionary<string, string[]> LoadVowelFallbacks() {
            // Preserves all original Arpasing vowel fallbacks and extends coverage for schwa, rhotic, and diphthongs.
            return "aa=ah,ae;ae=ah,aa;ah=aa,ae;ao=ow;ow=ao;eh=ae;ih=iy;iy=ih;uh=uw;uw=uh;aw=ao;ax=ah,ih;er=ah,r;ay=aa,iy;ey=eh,iy;oy=ao,iy"
                .Split(';')
                .Select(entry => entry.Split('='))
                .ToDictionary(parts => parts[0], parts => parts[1].Split(','));
        }

        protected override Dictionary<string, string[]> LoadConsonantFallbacks() {
            // Provides graceful fallbacks for voicebanks missing rare Arpabet consonants or glottal stops.
            return "zh=sh,jh;dh=d,th;th=s,t;jh=ch,d;ch=sh,t;ng=n,g;dx=d,t;q=-"
                .Split(';')
                .Select(entry => entry.Split('='))
                .ToDictionary(parts => parts[0], parts => parts[1].Split(','));
        }

        protected override double GetTransitionBasicLengthMs(string alias = "") {
            double baseMs = base.GetTransitionBasicLengthMs(alias);

            // Enforce minimum-safe spacing floor (10 ms) to prevent consonant clipping and phase clicks.
            if (string.IsNullOrWhiteSpace(alias)) {
                return Math.Max(baseMs, MinSafeSpacingMs);
            }

            string token = alias.Trim();
            string[] parts = token.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            // Diphthong ay / aw in V-C transitions: use standard VC behavior with moderately longer vowel glide
            // so the diphthong holds its character while keeping the next word clear.
            if (parts.Length == 2 && ExtendedDiphthongVowels.Contains(parts[0]) && parts[1] != "-") {
                return Math.Max(baseMs * 1.38, 24.0);
            }

            // V- and VC- trailing releases: allocate balanced tail space (~25% - 30% guideline).
            if (token.EndsWith("-", StringComparison.Ordinal)) {
                return Math.Max(baseMs * 1.15, 18.0);
            }

            // Stops and affricates (p, b, t, d, k, g, ch, jh): keep crisp transient attack without muddiness.
            if (Regex.IsMatch(token, @"\b(p|b|t|d|k|g|ch|jh)\b")) {
                return Math.Max(baseMs * 0.90, MinSafeSpacingMs);
            }

            // Fricatives and liquids/nasals (s, sh, z, zh, f, v, th, dh, l, r, m, n, ng): slightly wider blend.
            if (Regex.IsMatch(token, @"\b(s|sh|z|zh|f|v|th|dh|l|r|m|n|ng)\b")) {
                return Math.Max(baseMs * 1.10, 12.0);
            }

            return Math.Max(baseMs, MinSafeSpacingMs);
        }

        private int EstimateMinSafeTicks(int referenceTickPos) {
            if (timeAxis != null) {
                try {
                    double startMs = timeAxis.TickPosToMsPos(referenceTickPos);
                    double endTick = timeAxis.MsPosToTickPos(startMs + MinSafeSpacingMs);
                    int ticks = (int)Math.Round(endTick - referenceTickPos);
                    if (ticks > 0) {
                        return ticks;
                    }
                } catch {
                    // Fall back to standard 480-PPQ tick floor if timeAxis is unavailable.
                }
            }
            return 15;
        }

        private bool IsConfiguredSpecialCodaWord(string normalizedWord) {
            if (string.IsNullOrWhiteSpace(normalizedWord)) {
                return false;
            }

            if (DefaultSpecialCodaWords.Contains(normalizedWord)) {
                return true;
            }

            // Check optional plugin-level custom list: arpasing_special_codas.txt
            if (!string.IsNullOrWhiteSpace(PluginDir)) {
                string pluginWordList = Path.Combine(PluginDir, "arpasing_special_codas.txt");
                if (ContainsWordInCachedFile(pluginWordList, normalizedWord)) {
                    return true;
                }
            }

            // Check optional singer-level custom list: arpasing_special_codas.txt
            if (singer != null && singer.Found && singer.Loaded && !string.IsNullOrWhiteSpace(singer.Location)) {
                string singerWordList = Path.Combine(singer.Location, "arpasing_special_codas.txt");
                if (ContainsWordInCachedFile(singerWordList, normalizedWord)) {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsWordInCachedFile(string filePath, string word) {
            try {
                if (!File.Exists(filePath)) {
                    return false;
                }

                DateTime writeTime = File.GetLastWriteTimeUtc(filePath);
                if (!SpecialWordFileCache.TryGetValue(filePath, out var cached) || cached.LastWriteUtc != writeTime || cached.Words == null) {
                    var loadedWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string line in File.ReadAllLines(filePath)) {
                        string item = line.Trim();
                        if (string.IsNullOrEmpty(item) || item.StartsWith("#", StringComparison.Ordinal) || item.StartsWith("//", StringComparison.Ordinal)) {
                            continue;
                        }
                        loadedWords.Add(item);
                    }

                    cached = new CachedWordSet {
                        LastWriteUtc = writeTime,
                        Words = loadedWords,
                    };
                    SpecialWordFileCache[filePath] = cached;
                }

                return cached.Words.Contains(word);
            } catch (Exception e) {
                Log.Error(e, $"[ArpasingPhonemizer] Failed to read special coda word list: {filePath}");
                return false;
            }
        }

        private static string StripSpecialCodaTag(string lyric, out bool hasFiftyFiftyTag) {
            hasFiftyFiftyTag = false;
            if (string.IsNullOrWhiteSpace(lyric)) {
                return lyric;
            }

            string result = lyric;
            if (result.EndsWith("~50", StringComparison.OrdinalIgnoreCase)) {
                hasFiftyFiftyTag = true;
                result = result.Substring(0, result.Length - 3).Trim();
            } else if (result.EndsWith("[50]", StringComparison.OrdinalIgnoreCase)) {
                hasFiftyFiftyTag = true;
                result = result.Substring(0, result.Length - 4).Trim();
            }

            return result;
        }

        private static string ExtractNormalizedWord(string rawLyric, out bool hasFiftyFiftyTag) {
            hasFiftyFiftyTag = false;
            if (string.IsNullOrWhiteSpace(rawLyric)) {
                return string.Empty;
            }

            string cleaned = StripSpecialCodaTag(rawLyric.Trim(), out hasFiftyFiftyTag);
            cleaned = cleaned.TrimEnd('-').Trim();
            if (cleaned.Length > 2) {
                cleaned = PitchSuffixRegex.Replace(cleaned, "").Trim();
            }
            return cleaned;
        }

        private static bool IsControlOrRestLyric(string lyric) {
            return lyric == "-" ||
                   lyric == "R" ||
                   lyric == "AP" ||
                   lyric == "SP" ||
                   lyric.StartsWith("+", StringComparison.Ordinal);
        }
    }
}