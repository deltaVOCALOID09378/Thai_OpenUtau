using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OpenUtau.Core.SingerHub;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Serilog;
using WanaKanaNet;

namespace OpenUtau.Classic {
    public class ClassicSinger : USinger, IDisposable {
        public override string Id => voicebank.Id;
        public override string Name => voicebank.Name;
        public override Dictionary<string, string> LocalizedNames => voicebank.LocalizedNames;
        public override IList<string> SearchTerms => voicebank.SearchTerms;
        public override USingerType SingerType => voicebank.SingerType;
        public override string BasePath => voicebank.BasePath;
        public override string? Author => voicebank.Author;
        public override string? Voice => voicebank.Voice;
        public override string Location => Path.GetDirectoryName(voicebank.File) ?? string.Empty;
        public override string? Web => voicebank.Web;
        public override string? Version => voicebank.Version;
        public override string? OtherInfo => voicebank.OtherInfo;
        public override IList<string> Errors => data.errors;
        public override string? Avatar => DeltaSingerProfileResolver.ResolveAvatar(Name, Location, voicebank.Image == null ? null : Path.Combine(Location, voicebank.Image)) ?? (voicebank.Image == null ? null : Path.Combine(Location, voicebank.Image));
        public override byte[]? AvatarData => LoadAvatarDataLazy();
        public override string? Portrait => DeltaSingerProfileResolver.ResolvePortrait(Name, Location, voicebank.Portrait == null ? null : Path.Combine(Location, voicebank.Portrait)) ?? (voicebank.Portrait == null ? null : Path.Combine(Location, voicebank.Portrait));
        public override float PortraitOpacity => voicebank.PortraitOpacity;
        public override int PortraitHeight => voicebank.PortraitHeight;
        public override string? DefaultPhonemizer => voicebank.DefaultPhonemizer;
        public override string? Sample => voicebank.Sample == null ? null : Path.Combine(Location, voicebank.Sample);
        public override Encoding TextFileEncoding => voicebank.TextFileEncoding;
        public override IList<USubbank> Subbanks => data.subbanks;
        public override IList<UOto> Otos => data.otos;
        public object SessionLock { get; } = new object();

        /// <summary>
        /// Everything Load() produces, published as one immutable unit so readers on
        /// other threads (phonemizer, renderers, UI) never see a half-built oto map
        /// during a reload. Readers copy the reference once per call.
        /// </summary>
        sealed class OtoData {
            public static readonly OtoData Empty = new OtoData();
            public readonly List<UOtoSet> otoSets = new List<UOtoSet>();
            public readonly List<USubbank> subbanks = new List<USubbank>();
            public readonly List<UOto> otos = new List<UOto>();
            public readonly Dictionary<string, UOto> otoMap = new Dictionary<string, UOto>();
            public readonly List<string> errors = new List<string>();
        }

        Voicebank voicebank;
        byte[]? avatarData;
        private bool avatarLoaded;
        private HashSet<string>? detectedLanguages;
        volatile OtoData data = OtoData.Empty;
        OtoWatcher? otoWatcher;

        public bool? UseFilenameAsAlias { get => voicebank.UseFilenameAsAlias; set => voicebank.UseFilenameAsAlias = value; }
        public Dictionary<string, IFrqFiles> Frqs { get; set; } = new Dictionary<string, IFrqFiles>();

        public ClassicSinger(Voicebank voicebank) {
            this.voicebank = voicebank;
            found = true;
        }

        public override void EnsureLoaded() {
            if (Loaded) {
                return;
            }
            Reload();
        }

        public override void Reload() {
            if (!Found) {
                return;
            }
            try {
                if (OpenUtau.Core.Util.FileSystemSafety.IsReadableLocalFile(voicebank.File)) {
                    voicebank.Reload();
                }
                Load();
                loaded = true;
                if (otoWatcher == null) {
                    otoWatcher = new OtoWatcher(this, Location);
                }
                OtoDirty = false;
            } catch (Exception e) {
                Log.Error(e, $"Failed to load {voicebank.File}");
            }
        }

        void Load() {
            if (Avatar != null && File.Exists(Avatar)) {
                try {
                    using (var stream = new FileStream(Avatar, FileMode.Open, FileAccess.Read)) {
                        using (var memoryStream = new MemoryStream()) {
                            stream.CopyTo(memoryStream);
                            avatarData = memoryStream.ToArray();
                        }
                    }
                } catch (Exception e) {
                    avatarData = null;
                    Log.Error(e, "Failed to load avatar data.");
                }
            } else {
                avatarData = null;
                Log.Error("Avatar can't be found");
            }

            var d = new OtoData();
            d.subbanks.AddRange(voicebank.Subbanks
                .OrderByDescending(subbank => subbank.Prefix.Length + subbank.Suffix.Length)
                .Select(subbank => new USubbank(subbank)));
            var groups = d.subbanks.GroupBy(subbank => $"^{Regex.Escape(subbank.Prefix)}(.*){Regex.Escape(subbank.Suffix)}$")
                .Select(group => new KeyValuePair<Regex, USubbank[]>(new Regex(group.Key), group.ToArray()));

            var dummy = new USubbank[] { new USubbank(new Subbank()) };
            foreach (var otoSet in voicebank.OtoSets) {
                var uSet = new UOtoSet(otoSet, voicebank.BasePath);
                d.otoSets.Add(uSet);
                foreach (var oto in otoSet.Otos) {
                    if (!oto.IsValid) {
                        if (!string.IsNullOrEmpty(oto.Error)) {
                            d.errors.Add(oto.Error);
                        }
                        continue;
                    }
                    UOto? uOto = null;
                    foreach (var group in groups) {
                        var m = group.Key.Match(oto.Alias);
                        if (m.Success) {
                            oto.Phonetic = m.Groups[1].Value;
                            uOto = new UOto(oto, uSet, group.Value);
                            break;
                        }
                    }
                    if (uOto == null) {
                        uOto = new UOto(oto, uSet, dummy);
                    }
                    d.otos.Add(uOto);
                    if (!d.otoMap.ContainsKey(oto.Alias)) {
                        d.otoMap.Add(oto.Alias, uOto);
                    } else {
                        //Errors.Add($"oto conflict {Otos[oto.Alias].Set}/{oto.Alias} and {otoSet.Name}/{oto.Alias}");
                    }
                }
            }

            foreach (var oto in d.otoMap.Values) {
                oto.SearchTerms.Add(oto.Alias.ToLowerInvariant().Replace(" ", ""));
                try {
                    oto.SearchTerms.Add(WanaKana.ToRomaji(oto.Alias).ToLowerInvariant().Replace(" ", ""));
                } catch { }
            }

            // Single atomic publish: readers see either the old snapshot or this one.
            data = d;
        }

        public override void Save() {
            try {
                if (otoWatcher != null) {
                    otoWatcher.Paused = true;
                }
                foreach (var oto in Otos) {
                    oto.WriteBack();
                }
                VoicebankLoader.WriteOtoSets(voicebank);
            } finally {
                if (otoWatcher != null) {
                    otoWatcher.Paused = false;
                }
            }
        }
        
        public void Dispose() {
            otoWatcher?.Dispose();
            otoWatcher = null;
        }

        public override void FreeMemory() {
            Log.Information($"Freeing memory for singer {Id}");
            lock (SessionLock) {
                Dispose();
                data = OtoData.Empty;
                loaded = false;
            }
        }

        public override bool TryGetOto(string phoneme, out UOto oto) {
            return data.otoMap.TryGetValue(phoneme, out oto!);
        }

        public override bool TryGetMappedOto(string phoneme, int tone, out UOto oto) {
            return TryGetMappedOto(data, phoneme, tone, out oto);
        }

        public override bool TryGetMappedOto(string phoneme, int tone, string color, out UOto oto) {
            var d = data;
            var subbank = d.subbanks.Find(subbank => subbank.Color == color && subbank.toneSet.Contains(tone));
            if (subbank != null && d.otoMap.TryGetValue($"{subbank.Prefix}{phoneme}{subbank.Suffix}", out var mappedOto)) {
                oto = mappedOto;
                return true;
            }
            return TryGetMappedOto(d, phoneme, tone, out oto);
        }

        static bool TryGetMappedOto(OtoData d, string phoneme, int tone, out UOto oto) {
            var subbank = d.subbanks.Find(subbank => string.IsNullOrEmpty(subbank.Color) && subbank.toneSet.Contains(tone));
            if (subbank != null && d.otoMap.TryGetValue($"{subbank.Prefix}{phoneme}{subbank.Suffix}", out var mappedOto)) {
                oto = mappedOto;
                return true;
            }
            return d.otoMap.TryGetValue(phoneme, out oto!);
        }

        public override Dictionary<string, UOto> GetSuggestions(string? text, bool isAlias) {
            string query = text?.ToLowerInvariant().Replace(" ", "") ?? string.Empty;
            bool all = string.IsNullOrEmpty(query);
            var filtered = data.otoMap.Values
                .Where(oto => all || oto.SearchTerms.Exists(term => term.Contains(query)))
                .ToList();

            var result = new Dictionary<string, UOto>();
            if (!isAlias) {
                foreach (var oto in filtered) {
                    if (!string.IsNullOrEmpty(oto.Phonetic)) {
                        result.TryAdd(oto.Phonetic, oto);
                    }
                }
                result = result
                    .OrderBy(pair => pair.Key.Length)
                    .ThenBy(pair => pair.Key)
                    .ToDictionary(pair => pair.Key, pair => pair.Value);
            }
            foreach (var oto in filtered) {
                if (!string.IsNullOrEmpty(oto.Alias)) {
                    result.TryAdd(oto.Alias, oto);
                }
            }
            return result;
        }

        public override bool SupportsPhoneme(string phoneme) {
            if (string.IsNullOrWhiteSpace(phoneme)) {
                return false;
            }
            phoneme = phoneme.Trim();
            if (TryGetOto(phoneme, out _)) {
                return true;
            }
            if (TryGetMappedOto(phoneme, 60, out _)) {
                return true;
            }
            if (data.otoMap != null && data.otoMap.ContainsKey(phoneme)) {
                return true;
            }
            string clean = phoneme.Trim('[', ']');
            if (clean != phoneme && (TryGetOto(clean, out _) || TryGetMappedOto(clean, 60, out _) || (data.otoMap != null && data.otoMap.ContainsKey(clean)))) {
                return true;
            }
            if (voicebank?.OtoSets != null) {
                foreach (var set in voicebank.OtoSets) {
                    if (set?.Otos != null) {
                        if (set.Otos.Any(o => o.Alias == phoneme || o.Phonetic == phoneme || o.Alias == clean || o.Phonetic == clean)) {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        public override bool SupportsLanguage(string language) {
            if (string.IsNullOrEmpty(language) || language.Equals("UTAU", StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
            if (detectedLanguages == null) {
                detectedLanguages = DetectSupportedLanguages();
            }
            return detectedLanguages.Contains(language.ToUpperInvariant());
        }

        private HashSet<string> DetectSupportedLanguages() {
            var langs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "UTAU" };

            if (!string.IsNullOrEmpty(DefaultPhonemizer)) {
                var defaultFactory = OpenUtau.Api.PhonemizerFactory.Get(DefaultPhonemizer);
                if (defaultFactory != null && !string.IsNullOrEmpty(defaultFactory.language)) {
                    langs.Add(defaultFactory.language.ToUpperInvariant());
                }
            }

            if (IsDeltaSynthSinger || 
                (!string.IsNullOrEmpty(Location) && (Location.Contains("Thai", StringComparison.OrdinalIgnoreCase) || Location.Contains("DELTA SYNTH", StringComparison.OrdinalIgnoreCase))) ||
                (!string.IsNullOrEmpty(Name) && Name.Contains("Thai", StringComparison.OrdinalIgnoreCase))) {
                langs.Add("TH");
            }

            var aliases = (data.otoMap != null && data.otoMap.Count > 0)
                ? (IEnumerable<string>)data.otoMap.Keys
                : (voicebank?.OtoSets?.SelectMany(s => s?.Otos?.Select(o => o.Alias) ?? Enumerable.Empty<string>()) ?? Enumerable.Empty<string>());

            bool hasJa = false;
            bool hasTh = false;
            bool hasEn = false;
            bool hasZh = false;
            bool hasKo = false;
            bool hasRu = false;

            foreach (var alias in aliases) {
                if (string.IsNullOrEmpty(alias)) continue;

                if (!hasTh) {
                    if (alias.Any(c => c >= 0x0E00 && c <= 0x0E7F) ||
                        alias.Contains("k a") || alias.Contains("t a") || alias.Contains("p a") ||
                        alias.Contains("a-") || alias.Contains("_a") || alias.EndsWith(" 6") ||
                        alias.EndsWith(" @") || alias.EndsWith(" 1") || alias.EndsWith(" 3") || alias.EndsWith(" Q")) {
                        hasTh = true;
                        langs.Add("TH");
                    }
                }

                if (!hasJa) {
                    if (alias.Any(c => (c >= 0x3040 && c <= 0x309F) || (c >= 0x30A0 && c <= 0x30FF)) ||
                        alias == "a" || alias == "i" || alias == "u" || alias == "e" || alias == "o" || alias == "n" || alias == "nn" ||
                        alias == "ka" || alias == "ki" || alias == "ku" || alias == "ke" || alias == "ko" ||
                        alias == "sa" || alias == "shi" || alias == "su" || alias == "se" || alias == "so" ||
                        alias == "ta" || alias == "chi" || alias == "tsu" || alias == "te" || alias == "to" ||
                        alias == "na" || alias == "ni" || alias == "nu" || alias == "ne" || alias == "no" ||
                        alias == "ha" || alias == "hi" || alias == "fu" || alias == "he" || alias == "ho" ||
                        alias == "ma" || alias == "mi" || alias == "mu" || alias == "me" || alias == "mo" ||
                        alias == "ya" || alias == "yu" || alias == "yo" ||
                        alias == "ra" || alias == "ri" || alias == "ru" || alias == "re" || alias == "ro" ||
                        alias == "wa" || alias == "wo" ||
                        ((alias.StartsWith("- ") || alias.StartsWith("a ") || alias.StartsWith("i ") || alias.StartsWith("u ") || alias.StartsWith("e ") || alias.StartsWith("o ") || alias.StartsWith("n ")) &&
                         (alias.EndsWith("ka") || alias.EndsWith("ki") || alias.EndsWith("ku") || alias.EndsWith("ke") || alias.EndsWith("ko") ||
                          alias.EndsWith("sa") || alias.EndsWith("shi") || alias.EndsWith("su") || alias.EndsWith("se") || alias.EndsWith("so") ||
                          alias.EndsWith("ta") || alias.EndsWith("chi") || alias.EndsWith("tsu") || alias.EndsWith("te") || alias.EndsWith("to") ||
                          alias.EndsWith("na") || alias.EndsWith("ni") || alias.EndsWith("nu") || alias.EndsWith("ne") || alias.EndsWith("no") ||
                          alias.EndsWith("ha") || alias.EndsWith("hi") || alias.EndsWith("fu") || alias.EndsWith("he") || alias.EndsWith("ho") ||
                          alias.EndsWith("ma") || alias.EndsWith("mi") || alias.EndsWith("mu") || alias.EndsWith("me") || alias.EndsWith("mo") ||
                          alias.EndsWith("ya") || alias.EndsWith("yu") || alias.EndsWith("yo") ||
                          alias.EndsWith("ra") || alias.EndsWith("ri") || alias.EndsWith("ru") || alias.EndsWith("re") || alias.EndsWith("ro") ||
                          alias.EndsWith("wa") || alias.EndsWith("wo") ||
                          alias.Any(c => (c >= 0x3040 && c <= 0x309F) || (c >= 0x30A0 && c <= 0x30FF))))) {
                        hasJa = true;
                        langs.Add("JA");
                    }
                }

                if (!hasEn) {
                    if ((alias.StartsWith("[- ") && alias.EndsWith("]")) ||
                        alias.Contains("aa") || alias.Contains("ae") || alias.Contains("ah") ||
                        alias.Contains("ao") || alias.Contains("aw") || alias.Contains("ay") ||
                        alias.Contains("eh") || alias.Contains("er") || alias.Contains("ey") ||
                        alias.Contains("ih") || alias.Contains("iy") || alias.Contains("ow") ||
                        alias.Contains("oy") || alias.Contains("uh") || alias.Contains("uw")) {
                        hasEn = true;
                        langs.Add("EN");
                    }
                }

                if (!hasZh) {
                    if (alias.Any(c => c >= 0x4E00 && c <= 0x9FFF)) {
                        hasZh = true;
                        langs.Add("ZH");
                    }
                }

                if (!hasKo) {
                    if (alias.Any(c => c >= 0xAC00 && c <= 0xD7AF)) {
                        hasKo = true;
                        langs.Add("KO");
                    }
                }

                if (!hasRu) {
                    if (alias.Any(c => c >= 0x0400 && c <= 0x04FF)) {
                        hasRu = true;
                        langs.Add("RU");
                    }
                }
            }

            if (!hasJa && !hasTh && !hasEn && !hasZh && !hasKo && !hasRu) {
                langs.Add("JA");
            }

            return langs;
        }


        private byte[]? LoadAvatarDataLazy() {
            if (avatarLoaded) {
                return avatarData;
            }
            avatarLoaded = true;
            if (Avatar != null && FileSystemSafety.IsReadableLocalFile(Avatar)) {
                try {
                    avatarData = File.ReadAllBytes(Avatar);
                } catch (Exception e) {
                    avatarData = null;
                    Log.Error(e, "Failed to load avatar data.");
                }
            } else {
                avatarData = null;
            }
            return avatarData;
        }

        public override byte[]? LoadPortrait() {
            return string.IsNullOrEmpty(Portrait)
                ? null
                : File.ReadAllBytes(Portrait);
        }
    }
}
