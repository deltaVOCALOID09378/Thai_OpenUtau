// ============================================================================
// Date         : 14/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : ArpasingPhonemizer.cs
// Version      : 2.8
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Contributors ]
// File Location: OpenUtau.Plugin.Builtin/ArpasingPhonemizer.cs
// Description  : Unified English Arpasing Phonemizer combining embedded English-ARP.txt, FileSystemSafety cloud-placeholder guard, "a" -> "aa" priority override, VV oto fallback, Thai repeat ("ๆ"), ay/aw diphthong VC ratio, and 50/50 special coda split rule.
// ============================================================================

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OpenUtau.Api;
using OpenUtau.Core;
using OpenUtau.Core.G2p;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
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
        private static readonly string[] arpVowels = new string[] {
            "aa", "ae", "ah", "ao", "aw", "ay", "eh", "er", "ey", "ih", "iy", "ow", "oy", "uh", "uw", "ax"
        };

        private static readonly string[] arpConsonants = new string[] {
            "b", "ch", "d", "dh", "dr", "dx", "f", "g", "hh", "jh", "k", "l", "m", "n", "ng", "p", "q", "r", "s", "sh", "t", "th", "tr", "v", "w", "y", "z", "zh", "-"
        };

        private static IG2p? cachedEnglishArpDict;
        private static string? cachedArpFilePath;
        private static DateTime cachedArpLastWriteUtc;
        private static readonly object dictLock = new object();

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
        private const double DiphthongAyAwVcRatio = 0.36;
        private const double SpecialCodaFiftyFiftyRatio = 0.50;
        private const double MinSafeSpacingMs = 10.0;

        private sealed class CachedDictionary {
            public DateTime LastWriteUtc { get; init; }
            public required IG2p Dictionary { get; init; }
        }

        private sealed class CachedWordSet {
            public DateTime LastWriteUtc { get; init; }
            public required HashSet<string> Words { get; init; }
        }

        private static IG2p CreatePriorityOverrideDict() {
            var builder = G2pDictionary.NewBuilder();
            foreach (var v in arpVowels) {
                builder.AddSymbol(v, true);
            }
            foreach (var c in arpConsonants) {
                bool isGlide = c == "w" || c == "y" || c == "r" || c == "l";
                builder.AddSymbol(c, false, isGlide);
            }
            builder.AddEntry("a", new[] { "aa" });
            return builder.Build();
        }

        public ArpasingPhonemizer() {
            try {
                ConsonantLength = 25;
                Initialize();
            } catch (Exception e) {
                Log.Error(e, "[ArpasingPhonemizer] Failed to initialize.");
            }
        }

        private static void ParseArpStreamIntoBuilder(Stream stream, G2pDictionary.Builder arpBuilder) {
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 65536, leaveOpen: true);
            string? rawLine;
            while ((rawLine = reader.ReadLine()) != null) {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith(";") || line.StartsWith("!") || line.StartsWith("#")) {
                    continue;
                }

                // Support double-space, tab, '=', and single-space delimiters.
                int splitIndex = line.IndexOf("  ", StringComparison.Ordinal);
                if (splitIndex < 0) splitIndex = line.IndexOf('\t');
                if (splitIndex < 0) splitIndex = line.IndexOf('=');
                if (splitIndex < 0) splitIndex = line.IndexOf(' ');

                if (splitIndex > 0) {
                    string word = line.Substring(0, splitIndex).Trim().ToLowerInvariant();
                    string phnStr = line.Substring(splitIndex + 1).Trim().ToLowerInvariant();

                    // Skip numbered homograph variants like word(1) and retain the primary entry.
                    bool isVariant = word.Contains('(');
                    word = Regex.Replace(word, @"\(\d*\)$", "");
                    if (string.IsNullOrEmpty(word) || isVariant) {
                        continue;
                    }

                    string[] phonemes = phnStr.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(p => Regex.Replace(p, @"\d+$", ""))
                        .ToArray();

                    if (phonemes.Length > 0) {
                        arpBuilder.AddEntry(word, phonemes);
                    }
                }
            }
        }

        public static IG2p? GetOrLoadEnglishArpDictionary(string pluginDir) {
            var candidatePaths = new List<string>();
            if (!string.IsNullOrEmpty(pluginDir)) {
                candidatePaths.Add(Path.Combine(pluginDir, "English-ARP.txt"));
                candidatePaths.Add(Path.Combine(pluginDir, "Dictionary", "English-ARP.txt"));
                candidatePaths.Add(Path.Combine(pluginDir, "Dictionaries", "English-ARP.txt"));
            }
            try {
                string? asmLoc = typeof(ArpasingPhonemizer).Assembly.Location;
                if (!string.IsNullOrEmpty(asmLoc)) {
                    string? asmDir = Path.GetDirectoryName(asmLoc);
                    if (!string.IsNullOrEmpty(asmDir)) {
                        candidatePaths.Add(Path.Combine(asmDir, "English-ARP.txt"));
                        candidatePaths.Add(Path.Combine(asmDir, "Dictionary", "English-ARP.txt"));
                        candidatePaths.Add(Path.Combine(asmDir, "Dictionaries", "English-ARP.txt"));
                    }
                }
            } catch { }
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(baseDir)) {
                candidatePaths.Add(Path.Combine(baseDir, "Dictionaries", "English-ARP.txt"));
                candidatePaths.Add(Path.Combine(baseDir, "Dictionary", "English-ARP.txt"));
                candidatePaths.Add(Path.Combine(baseDir, "Plugins", "English-ARP.txt"));
            }
            try {
                if (PathManager.Inst != null) {
                    if (!string.IsNullOrEmpty(PathManager.Inst.PluginsPath)) {
                        candidatePaths.Add(Path.Combine(PathManager.Inst.PluginsPath, "English-ARP.txt"));
                        candidatePaths.Add(Path.Combine(PathManager.Inst.PluginsPath, "Dictionary", "English-ARP.txt"));
                    }
                    if (!string.IsNullOrEmpty(PathManager.Inst.DictionariesPath)) {
                        candidatePaths.Add(Path.Combine(PathManager.Inst.DictionariesPath, "English-ARP.txt"));
                    }
                }
            } catch { }

            string? arpPath = candidatePaths.FirstOrDefault(FileSystemSafety.IsReadableLocalFile);
            DateTime currentWriteUtc = (!string.IsNullOrEmpty(arpPath) && FileSystemSafety.IsReadableLocalFile(arpPath))
                ? File.GetLastWriteTimeUtc(arpPath)
                : DateTime.MinValue;

            if (cachedEnglishArpDict != null && cachedArpFilePath == arpPath && cachedArpLastWriteUtc == currentWriteUtc) {
                return cachedEnglishArpDict;
            }

            lock (dictLock) {
                if (cachedEnglishArpDict != null && cachedArpFilePath == arpPath && cachedArpLastWriteUtc == currentWriteUtc) {
                    return cachedEnglishArpDict;
                }

                var arpBuilder = G2pDictionary.NewBuilder();
                foreach (var v in arpVowels) {
                    arpBuilder.AddSymbol(v, true);
                }
                foreach (var c in arpConsonants) {
                    bool isGlide = c == "w" || c == "y" || c == "r" || c == "l";
                    arpBuilder.AddSymbol(c, false, isGlide);
                }

                bool loadedAny = false;

                // 1. Load embedded English-ARP.txt from plugin DLL first.
                var asm = typeof(ArpasingPhonemizer).Assembly;
                using (var embeddedStream = asm.GetManifestResourceStream("OpenUtau.Plugin.Builtin.Dictionary.English-ARP.txt")) {
                    if (embeddedStream != null) {
                        ParseArpStreamIntoBuilder(embeddedStream, arpBuilder);
                        loadedAny = true;
                    }
                }

                // 2. Overlay external hydrated English-ARP.txt on disk if present.
                if (!string.IsNullOrEmpty(arpPath) && FileSystemSafety.IsReadableLocalFile(arpPath)) {
                    using var fs = new FileStream(arpPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    ParseArpStreamIntoBuilder(fs, arpBuilder);
                    loadedAny = true;
                }

                if (!loadedAny) {
                    return null;
                }

                cachedEnglishArpDict = arpBuilder.Build();
                cachedArpFilePath = arpPath;
                cachedArpLastWriteUtc = currentWriteUtc;
                return cachedEnglishArpDict;
            }
        }

        protected override IG2p LoadG2p() {
            var g2ps = new List<IG2p>();

            try {
                // 0. Priority Override: enforce "a" -> "aa" ahead of all dictionaries.
                g2ps.Add(CreatePriorityOverrideDict());

                // 1. Load singer-specific custom arpasing.yaml if locally hydrated.
                if (singer != null && singer.Found && singer.Loaded && !string.IsNullOrWhiteSpace(singer.Location)) {
                    string file = Path.Combine(singer.Location, "arpasing.yaml");
                    if (FileSystemSafety.IsReadableLocalFile(file)) {
                        AddCachedDictionary(g2ps, file);
                    }
                }

                // 2. Load plugin-folder arpasing.yaml if locally hydrated, falling back to embedded template if cloud-dehydrated.
                bool loadedPluginYaml = false;
                if (!string.IsNullOrWhiteSpace(PluginDir)) {
                    string path = Path.Combine(PluginDir, "arpasing.yaml");
                    if (!File.Exists(path) && !FileSystemSafety.IsCloudPlaceholder(PluginDir)) {
                        try {
                            Directory.CreateDirectory(PluginDir);
                            File.WriteAllBytes(path, Data.Resources.arpasing_template);
                        } catch (Exception writeEx) {
                            Log.Debug(writeEx, "[ArpasingPhonemizer] Could not materialize arpasing.yaml on disk; using in-memory template.");
                        }
                    }
                    if (FileSystemSafety.IsReadableLocalFile(path)) {
                        AddCachedDictionary(g2ps, path);
                        loadedPluginYaml = true;
                    }

                    // 2b. Load optional user override dictionary from plugin folder if locally hydrated.
                    string customPluginDict = Path.Combine(PluginDir, "arpasing_custom.yaml");
                    if (FileSystemSafety.IsReadableLocalFile(customPluginDict)) {
                        AddCachedDictionary(g2ps, customPluginDict);
                    }
                }
                if (!loadedPluginYaml) {
                    g2ps.Add(G2pDictionary.NewBuilder().Load(Encoding.UTF8.GetString(Data.Resources.arpasing_template)).Build());
                }

                // 2c. Load optional central DELTA SYNTH dictionary via environment variable (machine-independent).
                string? centralDir = Environment.GetEnvironmentVariable("DELTA_SYNTH_CENTRAL");
                if (!string.IsNullOrWhiteSpace(centralDir)) {
                    string centralDict = Path.Combine(centralDir, "Dictionaries", "arpasing.yaml");
                    if (FileSystemSafety.IsReadableLocalFile(centralDict)) {
                        AddCachedDictionary(g2ps, centralDict);
                    }
                }

                // 3. Load primary English-ARP.txt dictionary (embedded + optional hydrated disk overlay).
                var englishArp = GetOrLoadEnglishArpDictionary(PluginDir ?? string.Empty);
                if (englishArp != null) {
                    g2ps.Add(englishArp);
                }

                // 4. Load neural ArpabetG2p fallback for unseen words/slang.
                g2ps.Add(new ArpabetG2p());
            } catch (Exception e) {
                Log.Error(e, "[ArpasingPhonemizer] Dictionary Loading Error.");
                throw;
            }

            return new G2pFallbacks(g2ps.ToArray());
        }

        private static void AddCachedDictionary(List<IG2p> g2ps, string filePath) {
            try {
                if (!FileSystemSafety.IsReadableLocalFile(filePath)) {
                    return;
                }
                DateTime writeTime = File.GetLastWriteTimeUtc(filePath);
                if (DictCache.TryGetValue(filePath, out var cached) && cached.LastWriteUtc == writeTime) {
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

            // Resolve Thai repeat symbol by inheriting the preceding valid lyric group.
            string? lastValidLyric = null;
            for (int i = 0; i < groups.Length; i++) {
                if (groups[i] == null || groups[i].Length == 0) {
                    continue;
                }

                string? current = groups[i][0].lyric?.Trim();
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
            string? raw = note.lyric;
            if (string.IsNullOrWhiteSpace(raw)) {
                return base.GetSymbols(note);
            }

            // Strip inline "~50" / "[50]" special coda marker before dictionary lookup while preserving phonetic hints.
            string trimmed = StripSpecialCodaTag(raw.Trim(), out _);
            Note workingNote = note;
            workingNote.lyric = trimmed;

            // Preserve control markers (+, +~, +*, +2, -, R) and explicit phonetic hints ([...]).
            if (IsControlOrRestLyric(trimmed) || trimmed.Contains('[')) {
                return base.GetSymbols(workingNote);
            }

            // Guard against the single-vowel "a" slicing bug (e.g., corrupted dictionary entries like "a42128").
            if (string.Equals(trimmed, "a", StringComparison.OrdinalIgnoreCase)) {
                string[] aSymbols = base.GetSymbols(workingNote);
                if (aSymbols == null || aSymbols.Length == 0 || aSymbols.Length > 2) {
                    return new[] { "aa" };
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

            return direct ?? Array.Empty<string>();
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
            return "aa=ah,ae;ae=ah,aa;ah=aa,ae;ao=ow,aa;ow=ao;eh=ae;ih=iy;iy=ih;uh=uw;uw=uh;aw=ao,ah;ax=ah,eh,ih;er=ah,r;ay=aa,iy;ey=eh,iy;oy=ao,iy"
                .Split(';')
                .Select(entry => entry.Split('='))
                .ToDictionary(parts => parts[0], parts => parts[1].Split(','));
        }

        private static readonly Dictionary<string, string[]> ConsonantFallbacks =
            "zh=sh,jh;dh=d,th;th=s,t;jh=ch,d;ch=sh,t;ng=n,g;dx=d,t;q=-"
                .Split(';')
                .Select(entry => entry.Split('='))
                .ToDictionary(parts => parts[0], parts => parts[1].Split(','));

        protected override string GetPhonemeOrFallback(string prevSymbol, string symbol, int tone, string color, string alt) {
            if (g2p != null && g2p.IsVowel(prevSymbol) && g2p.IsVowel(symbol)) {
                if (singer != null && singer.TryGetMappedOto($"{prevSymbol} {symbol}", tone, color, out var vvOto)) {
                    return vvOto.Alias;
                }
                prevSymbol = "-";
            }
            if (singer != null) {
                if (!string.IsNullOrEmpty(alt) && singer.TryGetMappedOto($"{prevSymbol} {symbol}{alt}", tone, color, out var oto)) {
                    return oto.Alias;
                }
                if (singer.TryGetMappedOto($"{prevSymbol} {symbol}", tone, color, out var oto1)) {
                    return oto1.Alias;
                }
                if (vowelFallback.TryGetValue(symbol, out string[]? fallbacks)) {
                    foreach (var fallback in fallbacks) {
                        if (singer.TryGetMappedOto($"{prevSymbol} {fallback}", tone, color, out var oto2)) {
                            return oto2.Alias;
                        }
                    }
                }
                if (ConsonantFallbacks.TryGetValue(symbol, out string[]? consFallbacks)) {
                    foreach (var fallback in consFallbacks) {
                        if (singer.TryGetMappedOto($"{prevSymbol} {fallback}", tone, color, out var otoCons)) {
                            return otoCons.Alias;
                        }
                    }
                }
                if (prevSymbol == "-" && singer.TryGetMappedOto($"- {symbol}", tone, color, out var oto3)) {
                    return oto3.Alias;
                }
                if (singer.TryGetMappedOto(symbol, tone, color, out var otoSingle)) {
                    return otoSingle.Alias;
                }
            }
            return $"{prevSymbol} {symbol}{alt}";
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
                if (!FileSystemSafety.IsReadableLocalFile(filePath)) {
                    return false;
                }

                DateTime writeTime = File.GetLastWriteTimeUtc(filePath);
                if (!SpecialWordFileCache.TryGetValue(filePath, out var cached) || cached.LastWriteUtc != writeTime) {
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

        private static string ExtractNormalizedWord(string? rawLyric, out bool hasFiftyFiftyTag) {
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
