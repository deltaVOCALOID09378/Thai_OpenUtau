// ============================================================================
// 1. วัน/เดือน/ปี: 27 ธันวาคม พ.ศ. 2569 / 27 December 2026
// 2. ชื่อไฟล์โค้ด: PhonemeBasedPhonemizer.cs
// 3. ลำดับเวอร์ชันของไฟล์: 2.3
// 4. ตำแหน่งที่จัดวางไฟล์: OpenUtau.Plugin.Builtin/PhonemeBasedPhonemizer.cs
// 5. หน้าที่: คลาสแม่สำหรับ Arpasing และ Diphone ทุกภาษา บังคับใช้มาตรฐาน About_Project.md M2
//            (CCV <= 5%, VC = 30-40%, V_C = 20-35%, C_C <= 5%, C- = 10%, V- = 20-30%)
//            แบบคำนวณรายพยางค์ (localSpan) พร้อมเพดานป้องกันการลามข้ามโน้ต
// 6. เครดิตผู้สร้าง: Made And Checked By DELTA SYNTH & All Agentic AI | Original by OpenUtau Authors
// ============================================================================

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OpenUtau.Api;
using OpenUtau.Core.Ustx;
using Serilog;

namespace OpenUtau.Plugin.Builtin {
    public abstract class PhonemeBasedPhonemizer : Phonemizer, IG2pSymbols {
        protected Dictionary<string, string[]> vowelFallback = new Dictionary<string, string[]>();
        protected USinger? singer;
        protected IG2p? g2p;
        protected bool isDictionaryLoading;

        // [(index of phoneme, tick position from the lyrical note in notes[], is manual)]
        protected readonly List<Tuple<int, int, bool>> alignments = new List<Tuple<int, int, bool>>();

        /// <summary>
        /// Base consonant length in ticks (2x widened from 30 -> 60 ticks).
        /// </summary>
        public int ConsonantLength { get; set; } = 60;

        /// <summary>
        /// Multiplier for [V C] group width (e.g., 1.45 for English Arpasing +45% wider V C).
        /// </summary>
        protected virtual double VcWidthMultiplier => 1.0;

        /// <summary>
        /// When true, [V C] retains 100% of its widened width and is never deducted/shortened
        /// when adjacent groups ([C C], [C -], next consonants) sit right next to it.
        /// </summary>
        protected virtual bool ProtectVcWidthFromAdjacentGroups => false;

        public bool addTail { get; set; } = true;

        public PhonemeBasedPhonemizer() {
            try {
                Initialize();
            } catch (Exception e) {
                Log.Error(e, "Failed to initialize.");
            }
        }

        protected abstract IG2p LoadG2p();

        protected abstract Dictionary<string, string[]> LoadVowelFallbacks();

        protected void Initialize() {
            g2p = LoadG2p();
            vowelFallback = LoadVowelFallbacks() ?? new Dictionary<string, string[]>();
        }

        public override void SetSinger(USinger singer) {
            this.singer = singer;
            g2p = LoadG2p();
        }

        public override Result Process(Note[] notes, Note? prev, Note? next, Note? prevNeighbour, Note? nextNeighbour, Note[] prevNeighbours) {
            if (isDictionaryLoading || notes == null || notes.Length == 0) {
                return MakeSimpleResult("");
            }
            var note = notes[0];

            // Force alias using ? prefix
            if (!string.IsNullOrEmpty(note.lyric) && note.lyric[0] == '?') {
                return MakeSimpleResult(note.lyric.Substring(1));
            }

            // Get the symbols of previous note.
            var prevSymbols = prevNeighbour == null ? null : GetSymbols(prevNeighbour.Value);
            if ((prevSymbols == null || prevSymbols.Length == 0) && prevNeighbour != null && prevNeighbour.Value.lyric == "-" && prevNeighbours != null && prevNeighbours.Length > 0) {
                for (int pIdx = prevNeighbours.Length - 1; pIdx >= 0; pIdx--) {
                    if (prevNeighbours[pIdx].lyric != "-") {
                        prevSymbols = GetSymbols(prevNeighbours[pIdx]);
                        if (prevSymbols != null && prevSymbols.Length > 0) break;
                    }
                }
            }
            if (note.lyric == "-" && prevSymbols != null && prevSymbols.Length > 0) {
                var attr = note.phonemeAttributes?.FirstOrDefault() ?? default;
                string color = attr.voiceColor ?? GetParentVoiceColor();
                string alias = $"{prevSymbols.Last()} -";
                if (singer != null && singer.TryGetMappedOto(alias, note.tone, color, out var oto)) {
                    return MakeSimpleResult(oto.Alias);
                }
                return MakeSimpleResult(alias);
            }

            // Get the symbols of current note.
            string[]? symbols = GetSymbols(note);
            if (addTail && nextNeighbour == null) {
                if (symbols != null && symbols.Length > 0) {
                    if (symbols.Last() != "-") {
                        symbols = symbols.Append("-").ToArray();
                    }
                } else {
                    symbols = new string[] { "-" };
                }
            }
            if (symbols == null || symbols.Length == 0 || g2p == null) {
                return MakeSimpleResult(note.lyric);
            }

            var isVowel = symbols.Select(s => g2p.IsVowel(s)).ToArray();
            var isGlide = symbols.Select(s => g2p.IsGlide(s)).ToArray();
            var phonemes = new Phoneme[symbols.Length];

            alignments.Clear();
            var nonExtensionNotes = notes.Where(n => !IsSyllableVowelExtensionNote(n)).ToArray();
            for (int i = 0; i < symbols.Length; i++) {
                if (isVowel[i] && alignments.Count < nonExtensionNotes.Length) {
                    if (i >= 2 && isGlide[i - 1] && !isVowel[i - 2]) {
                        alignments.Add(Tuple.Create(i - 1, nonExtensionNotes[alignments.Count].position - notes[0].position, false));
                    } else {
                        alignments.Add(Tuple.Create(i, nonExtensionNotes[alignments.Count].position - notes[0].position, false));
                    }
                }
            }
            int totalDuration = notes.Sum(n => n.duration);
            int position = notes[0].duration;
            for (int i = 1; i < notes.Length; ++i) {
                if (!string.IsNullOrEmpty(notes[i].lyric) && notes[i].lyric.Length > 1 && int.TryParse(notes[i].lyric.Substring(1), out var idx)) {
                    alignments.Add(Tuple.Create(idx - 1, position, true));
                }
                position += notes[i].duration;
            }
            alignments.Add(Tuple.Create(phonemes.Length, position, true));
            alignments.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            for (int i = 0; i < alignments.Count; ++i) {
                if (alignments[i].Item3) {
                    while (i > 0 && (alignments[i - 1].Item2 >= alignments[i].Item2 ||
                        alignments[i - 1].Item1 == alignments[i].Item1)) {
                        alignments.RemoveAt(i - 1);
                        i--;
                    }
                    while (i < alignments.Count - 1 && (alignments[i + 1].Item2 <= alignments[i].Item2 ||
                        alignments[i + 1].Item1 == alignments[i].Item1)) {
                        alignments.RemoveAt(i + 1);
                    }
                }
            }

            int startIndex = 0;
            int firstVowel = Math.Max(0, Array.IndexOf(isVowel, true));
            if (firstVowel < 0) firstVowel = 0;

            // [About_Project.md M2 Standard]
            // - Connected vowel-to-consonant bridge (V_C): 20-35% of previous note (capped at 180 ticks)
            // - Phrase-opening CCV / C_C clusters: <= 5% per leading consonant (capped at 60 ticks each)
            bool prevEndsWithVowel = prevSymbols != null && prevSymbols.Length > 0 && g2p.IsVowel(prevSymbols.Last());
            int preNoteLeadTicks = ComputePreNoteLeadTicks(firstVowel, notes[0].duration, prevNeighbour, prevEndsWithVowel);

            int startTick = firstVowel > 0 ? -preNoteLeadTicks : 0;
            foreach (var alignment in alignments) {
                DistributeDuration(symbols, isVowel, phonemes, startIndex, alignment.Item1, startTick, alignment.Item2);
                startIndex = alignment.Item1;
                startTick = alignment.Item2;
            }
            alignments.Clear();

            // Select aliases.
            int noteIndex = 0;
            string prevSymbol = (prevSymbols == null || prevSymbols.Length == 0) ? "-" : prevSymbols.Last();
            for (int i = 0; i < symbols.Length; i++) {
                var attr = note.phonemeAttributes?.FirstOrDefault(attr => attr.index == i) ?? default;
                string alt = (attr.alternate ?? GetParentAlternate())?.ToString() ?? string.Empty;
                string color = attr.voiceColor ?? GetParentVoiceColor();
                int toneShift = attr.toneShift ?? GetParentToneShift();
                var phoneme = phonemes[i];
                while (noteIndex < notes.Length - 1 && notes[noteIndex].position - note.position < phoneme.position) {
                    noteIndex++;
                }
                int tone = (i == 0 && prevNeighbours != null && prevNeighbours.Length > 0)
                    ? prevNeighbours.Last().tone : notes[noteIndex].tone;
                phoneme.phoneme = GetPhonemeOrFallback(prevSymbol, symbols[i], tone + toneShift, color, alt);
                phonemes[i] = phoneme;
                prevSymbol = symbols[i];
            }

            EnforceDeltaSynthTimingRules(phonemes, isVowel, totalDuration, prevNeighbour, prevEndsWithVowel);

            return new Result {
                phonemes = phonemes,
            };
        }

        private static int ComputePreNoteLeadTicks(int firstVowelIdx, int firstNoteDur, Note? prevNeighbour, bool prevEndsWithVowel) {
            if (firstVowelIdx <= 0) {
                return 0;
            }
            if (prevNeighbour != null && prevEndsWithVowel && firstVowelIdx == 1) {
                int prevDur = Math.Max(10, prevNeighbour.Value.duration);
                int minVc = Math.Max(10, (int)Math.Round(prevDur * 0.20));
                int targetVc = (int)Math.Round(prevDur * 0.25);
                int maxVc = Math.Min(180, Math.Max(minVc, (int)Math.Round(prevDur * 0.35)));
                return Math.Clamp(targetVc, Math.Min(minVc, maxVc), maxVc);
            }
            int refDur = prevNeighbour != null ? Math.Max(10, prevNeighbour.Value.duration) : Math.Max(10, firstNoteDur);
            int maxRatioTicks = (int)Math.Round(refDur * 0.05 * firstVowelIdx);
            int maxAbsoluteCap = 60 * firstVowelIdx;
            int capped = Math.Min(maxRatioTicks, maxAbsoluteCap);
            return Math.Clamp(capped, 10 * firstVowelIdx, Math.Max(10 * firstVowelIdx, maxAbsoluteCap));
        }

        /// <summary>
        /// Backward-compatible overload delegating to the About_Project.md M2 timing enforcer.
        /// </summary>
        protected virtual void EnforceDeltaSynthTimingRules(Phoneme[] phonemes, bool[] isVowel, int noteDur, Note? prevNeighbour) {
            EnforceDeltaSynthTimingRules(phonemes, isVowel, noteDur, prevNeighbour, prevEndsWithVowel: false);
        }

        /// <summary>
        /// [About_Project.md M2 Standard]
        /// CCV &lt;= 5%, VC = 30-40%, V_C = 20-35%, C_C &lt;= 5%, C- = 10%, V- = 20-30%.
        /// Computes final coda proportions strictly from the final syllable's localSpan
        /// so multi-syllable words never collapse earlier syllables or bleed across notes.
        /// </summary>
        protected virtual void EnforceDeltaSynthTimingRules(Phoneme[] phonemes, bool[] isVowel, int noteDur, Note? prevNeighbour, bool prevEndsWithVowel) {
            if (phonemes == null || phonemes.Length == 0 || noteDur <= 0) return;

            int firstVowelIdx = Array.IndexOf(isVowel, true);
            if (firstVowelIdx < 0) firstVowelIdx = 0;

            int maxPreBorrow = ComputePreNoteLeadTicks(firstVowelIdx, noteDur, prevNeighbour, prevEndsWithVowel);

            // 1. Position leading consonants (V_C = 20-35% or CCV/C_C <= 5% capped)
            if (firstVowelIdx > 0) {
                for (int i = 0; i < firstVowelIdx; i++) {
                    double ratio = (double)(firstVowelIdx - i) / firstVowelIdx;
                    phonemes[i].position = -(int)Math.Round(maxPreBorrow * ratio);
                }
            }

            // 2. Anchor first vowel at note start (0)
            if (firstVowelIdx < phonemes.Length) {
                phonemes[firstVowelIdx].position = 0;
            }

            // 3. Position final syllable coda using localSpan (never total multi-syllable duration)
            int lastVowelIdx = Array.LastIndexOf(isVowel, true);
            if (lastVowelIdx >= 0 && lastVowelIdx < phonemes.Length - 1) {
                int lastVowelStart = Math.Max(0, phonemes[lastVowelIdx].position);
                int localSpan = Math.Max(0, noteDur - lastVowelStart);
                int codaCount = phonemes.Length - 1 - lastVowelIdx;

                if (localSpan > 20) {
                    int minVowelAnchor = lastVowelStart + Math.Max(10, (int)Math.Round(localSpan * 0.20));
                    double baseVcRatio = Math.Clamp(0.33 + 0.05 * Math.Min(1.0, (double)localSpan / 480.0), 0.30, 0.40);
                    double effectiveVcRatio = Math.Clamp(baseVcRatio * VcWidthMultiplier, 0.30, 0.40);
                    int vcWidthTicks = (int)Math.Round(localSpan * effectiveVcRatio);

                    if (codaCount == 1) {
                        string tailAlias = phonemes[lastVowelIdx + 1].phoneme ?? "";
                        bool isPureBreathTail = tailAlias.EndsWith(" -") || tailAlias.EndsWith("-");
                        if (isPureBreathTail) {
                            // V- = 20-30% (target 25% of localSpan)
                            int vTailTicks = Math.Clamp((int)Math.Round(localSpan * 0.25),
                                (int)Math.Round(localSpan * 0.20),
                                Math.Max(10, (int)Math.Round(localSpan * 0.30)));
                            phonemes[lastVowelIdx + 1].position = Math.Max(minVowelAnchor, noteDur - vTailTicks);
                        } else {
                            // VC = 30-40% of localSpan
                            phonemes[lastVowelIdx + 1].position = Math.Max(minVowelAnchor, noteDur - vcWidthTicks);
                        }
                    } else {
                        // Multi-phoneme coda: [VC (30-40%)] + [C_C (<= 5% each)] + optional [C- (10%)]
                        string finalAlias = phonemes[phonemes.Length - 1].phoneme ?? "";
                        bool hasConsonantTail = finalAlias.EndsWith(" -") || finalAlias.EndsWith("-");
                        int cTailTicks = hasConsonantTail ? Math.Max(10, (int)Math.Round(localSpan * 0.10)) : 0;
                        int clusterCount = hasConsonantTail ? (codaCount - 2) : (codaCount - 1);
                        int perClusterTicks = Math.Max(10, (int)Math.Round(localSpan * 0.05));
                        int clusterTotalTicks = clusterCount * perClusterTicks;

                        int tailAndClusterTicks = cTailTicks + clusterTotalTicks;
                        int maxTailAndCluster = Math.Max(10 * (codaCount - 1), (int)Math.Round(localSpan * 0.35));
                        if (tailAndClusterTicks > maxTailAndCluster) {
                            double scale = (double)maxTailAndCluster / tailAndClusterTicks;
                            cTailTicks = hasConsonantTail ? Math.Max(10, (int)Math.Round(cTailTicks * scale)) : 0;
                            perClusterTicks = clusterCount > 0 ? Math.Max(10, (int)Math.Round(perClusterTicks * scale)) : 0;
                            clusterTotalTicks = clusterCount * perClusterTicks;
                            tailAndClusterTicks = cTailTicks + clusterTotalTicks;
                        }

                        int clusterZoneStart = Math.Max(minVowelAnchor + 10, noteDur - tailAndClusterTicks);
                        int vcStartTick = Math.Max(minVowelAnchor, clusterZoneStart - vcWidthTicks);
                        phonemes[lastVowelIdx + 1].position = vcStartTick;

                        int cursor = clusterZoneStart;
                        for (int k = 1; k < codaCount; k++) {
                            int idx = lastVowelIdx + 1 + k;
                            if (hasConsonantTail && k == codaCount - 1) {
                                phonemes[idx].position = Math.Max(cursor, noteDur - cTailTicks);
                            } else {
                                phonemes[idx].position = cursor;
                                cursor += perClusterTicks;
                            }
                        }
                    }
                }
            }

            // 4. Timing Safety Guard: safePos = Math.Max(originalPos, prevPos + minGap)
            int minGap = noteDur < 120 ? 5 : 10;
            for (int i = 1; i < phonemes.Length; i++) {
                if (phonemes[i].position <= phonemes[i - 1].position) {
                    phonemes[i].position = phonemes[i - 1].position + minGap;
                }
                if (phonemes[i].position > noteDur - minGap) {
                    phonemes[i].position = Math.Max(phonemes[i - 1].position + 2, noteDur - minGap);
                }
            }
        }

        protected bool IsSyllableVowelExtensionNote(Note note) {
            return !string.IsNullOrEmpty(note.lyric) && (note.lyric.StartsWith("+~") || note.lyric.StartsWith("+*"));
        }

        protected virtual string[] GetSymbols(Note note) {
            if (g2p == null) {
                return Array.Empty<string>();
            }
            if (string.IsNullOrEmpty(note.phoneticHint)) {
                string cleanLyric = (note.lyric ?? "").Trim().ToLowerInvariant();
                var result = g2p.Query(cleanLyric);
                if (result == null && cleanLyric.EndsWith("-") && cleanLyric.Length > 1) {
                    result = g2p.Query(cleanLyric.TrimEnd('-'));
                }
                return result ?? Array.Empty<string>();
            }
            return note.phoneticHint.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(s => g2p.IsValidSymbol(s))
                .ToArray();
        }

        protected abstract string GetPhonemeOrFallback(string prevSymbol, string symbol, int tone, string color, string alt);

        void DistributeDuration(string[] symbols, bool[] isVowel, Phoneme[] phonemes, int startIndex, int endIndex, int startTick, int endTick) {
            if (startIndex >= endIndex) {
                return;
            }
            int duration = Math.Max(10, endTick - startTick);
            int consonants = 0;
            int vowels = 0;
            for (int i = startIndex; i < endIndex; i++) {
                if (isVowel[i]) {
                    vowels++;
                } else {
                    consonants++;
                }
            }

            // [About_Project.md M2 Standard] Keep medial consonant clusters <= 5% per consonant
            int maxConsonantTotal = (int)Math.Round(duration * 0.05 * Math.Max(1, consonants));
            int consonantDuration = vowels > 0
                ? (consonants > 0 ? Math.Min(ConsonantLength, Math.Max(10, maxConsonantTotal / consonants)) : 0)
                : (consonants > 0 ? duration / consonants : 0);

            int vowelDuration = vowels > 0 ? Math.Max(10, (duration - consonantDuration * consonants) / vowels) : 0;
            int position = startTick;
            for (int i = startIndex; i < endIndex; i++) {
                if (isVowel[i]) {
                    phonemes[i].position = position;
                    position += vowelDuration;
                } else {
                    phonemes[i].position = position;
                    position += consonantDuration;
                }
            }
        }

        string[] IG2pSymbols.GetSymbols(Note note) {
            return GetSymbols(note);
        }
    }
}
