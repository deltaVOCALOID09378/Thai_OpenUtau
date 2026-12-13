using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using OpenUtau.Classic;
using OpenUtau.Core.Util;

// ============================================================================
// Made And Checked By DELTA SYNTH & All Code Agentic AI Engine
// Original by Patiphat Wongyai (Delta)
// Version: 1.1 | Date: 06/11/2026 (B.E. 2569 / A.D. 2026)
// Description: รองรับการระบุศิลปินคลังเสียงสังเคราะห์ของ DELTA SYNTH และเพิ่มการกรองหน่วยเสียงตามที่คลังเสียงรองรับจริง (SupportsPhoneme/SupportsLanguage)
// ============================================================================

namespace OpenUtau.Core.Ustx {
    public class UOto : INotifyPropertyChanged {
        public string Alias { get; private set; } = string.Empty;
        public string Phonetic { get; private set; } = string.Empty;
        public string Set { get; private set; } = string.Empty;
        public USubbank[] Subbanks { get; private set; } = Array.Empty<USubbank>();
        public string Color { get => Subbanks == null ? string.Empty : string.Join(", ", Subbanks.Select(x => string.IsNullOrWhiteSpace(x.Color) ? "(main)" : x.Color)); }
        public string Prefix { get => Subbanks?.FirstOrDefault()?.Prefix ?? string.Empty; }
        public string Suffix { get => Subbanks?.FirstOrDefault()?.Suffix ?? string.Empty; }
        public string File { get; private set; } = string.Empty;
        public string DisplayFile { get; private set; } = string.Empty;
        public double Offset {
            get => offset;
            set {
                offset = Math.Max(0, Math.Round(value, 3));
                NotifyPropertyChanged(nameof(Offset));
            }
        }
        public double Consonant {
            get => consonant;
            set {
                consonant = Math.Max(0, Math.Round(value, 3));
                NotifyPropertyChanged(nameof(Consonant));
            }
        }
        public double Cutoff {
            get => cutoff;
            set {
                cutoff = Math.Round(value, 3);
                NotifyPropertyChanged(nameof(Cutoff));
            }
        }
        public double Preutter {
            get => preutter;
            set {
                preutter = Math.Max(0, Math.Round(value, 3));
                NotifyPropertyChanged(nameof(Preutter));
            }
        }
        public double Overlap {
            get => overlap;
            set {
                overlap = Math.Round(value, 3);
                NotifyPropertyChanged(nameof(Overlap));
            }
        }
        public OtoFrq? Frq { get; set; }
        public List<string> SearchTerms { get; private set; } = new List<string>();

        public event PropertyChangedEventHandler? PropertyChanged;

        private Oto oto = null!;
        private double offset;
        private double consonant;
        private double cutoff;
        private double preutter;
        private double overlap;

        public UOto() { }

        public UOto(Oto oto, UOtoSet set, USubbank[] subbanks) {
            this.oto = oto;
            Alias = oto.Alias;
            Phonetic = oto.Phonetic;
            Set = set.Name;
            Subbanks = subbanks;
            if (!string.IsNullOrEmpty(oto.Wav)) {
                File = Path.Combine(set.Location, oto.Wav);
            } else {
                File = string.Empty;
            }
            DisplayFile = oto.Wav;
            Offset = oto.Offset;
            Consonant = oto.Consonant;
            Cutoff = oto.Cutoff;
            Preutter = oto.Preutter;
            Overlap = oto.Overlap;

            SearchTerms = new List<string>();
        }

        public static UOto OfDummy(string alias) => new UOto() {
            Alias = alias,
            Phonetic = alias,
        };

        public bool IsColorMatch(string color) {
            if (Subbanks.Any(s => s.Color == color)) return true;
            return false;
        }

        public void WriteBack() {
            oto.Offset = offset;
            oto.Consonant = consonant;
            oto.Cutoff = cutoff;
            oto.Preutter = preutter;
            oto.Overlap = overlap;
        }

        private void NotifyPropertyChanged(string propertyName = "") {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public override string ToString() => Alias;
    }

    public class UOtoSet {
        public string Name => otoSet.Name;
        public readonly string Location;

        private readonly OtoSet otoSet;

        public UOtoSet(OtoSet otoSet, string singersPath) {
            this.otoSet = otoSet;
            if (!string.IsNullOrEmpty(otoSet.File)) {
                Location = Path.Combine(singersPath, Path.GetDirectoryName(otoSet.File) ?? string.Empty);
            } else {
                Location = string.Empty;
            }
        }

        public override string ToString() => Name;
    }

    public class USubbank {
        public string Color {
            get => subbank.Color;
            set => subbank.Color = value;
        }
        public string Prefix {
            get => subbank.Prefix;
            set => subbank.Prefix = value;
        }
        public string Suffix {
            get => subbank.Suffix;
            set => subbank.Suffix = value;
        }
        public string ToneRangesString {
            get => toneRangesString;
            set {
                subbank.ToneRanges = value.Split(',', StringSplitOptions.RemoveEmptyEntries);
                toneRangesString = value;
            }
        }

        public readonly SortedSet<int> toneSet;
        public readonly Subbank subbank;

        private string toneRangesString;

        public USubbank(Subbank subbank) {
            this.subbank = subbank;
            toneSet = new SortedSet<int>();
            if (subbank.ToneRanges != null) {
                toneRangesString = string.Join(',', subbank.ToneRanges);
                foreach (var range in subbank.ToneRanges) {
                    AddToneRange(range, toneSet);
                }
            } else {
                toneRangesString = string.Empty;
            }
        }

        private static void AddToneRange(string range, SortedSet<int> set) {
            if (MusicMath.TryParseToneRange(range, out int start, out int end)) {
                for (int i = start; i <= end; ++i) {
                    set.Add(i);
                }
            }
        }

        public override string ToString() {
            return $"color:{Color}, suffix:{Suffix}";
        }
    }

    [Flags] public enum USingerType { Classic = 0x1, Enunu = 0x2, Vogen = 0x4, DiffSinger = 0x5, Voicevox = 0x6 }

    public static class SingerTypeUtils {
        public static Dictionary<USingerType, string> SingerTypeNames = new Dictionary<USingerType, string>(){
            {USingerType.Classic, "utau"},
            {USingerType.Enunu, "enunu"},
            {USingerType.DiffSinger, "diffsinger"},
            {USingerType.Voicevox, "voicevox"},
        };

        public static Dictionary<string, USingerType> SingerTypeFromName = new Dictionary<string, USingerType>(){
            {"utau", USingerType.Classic},
            {"enunu", USingerType.Enunu},
            {"diffsinger", USingerType.DiffSinger},
            {"voicevox", USingerType.Voicevox},
        };

    }

    public class USinger : INotifyPropertyChanged, IEquatable<USinger> {
        protected static readonly List<UOto> emptyOtos = new List<UOto>();

        public virtual string Id => string.Empty;
        public virtual string Name => name;
        public virtual Dictionary<string, string>? LocalizedNames => null;
        public virtual IList<string> SearchTerms => Array.Empty<string>();
        public virtual USingerType SingerType { get; }
        public virtual string BasePath => string.Empty;
        public virtual string? Author => null;
        public virtual string? Voice => null;
        public virtual string Location => string.Empty;
        public virtual string? Web => null;
        public virtual string? Version => null;
        public virtual string? OtherInfo => null;
        public virtual IList<string> Errors => Array.Empty<string>();
        public virtual string? Avatar => null;
        public virtual byte[]? AvatarData => null;
        public virtual string? Portrait => null;
        public virtual float PortraitOpacity { get; }
        public virtual int PortraitHeight { get; }
        public virtual string? Sample => null;
        public virtual string? DefaultPhonemizer => null;
        public virtual Encoding TextFileEncoding => Encoding.UTF8;
        public virtual IList<USubbank> Subbanks => Array.Empty<USubbank>();
        public virtual IList<UOto> Otos => emptyOtos;

        public virtual bool IsDeltaSynthSinger {
            get {
                if (!string.IsNullOrEmpty(Author) &&
                    (Author.Contains("DELTA SYNTH", StringComparison.OrdinalIgnoreCase) ||
                     Author.Contains("deltaVOCALOID", StringComparison.OrdinalIgnoreCase) ||
                     Author.Contains("Patiphat Wongyai", StringComparison.OrdinalIgnoreCase))) {
                    return true;
                }
                if (!string.IsNullOrEmpty(Web) &&
                    (Web.Contains("deltasynth", StringComparison.OrdinalIgnoreCase) ||
                     Web.Contains("patiphatwongyai", StringComparison.OrdinalIgnoreCase))) {
                    return true;
                }
                if (!string.IsNullOrEmpty(OtherInfo) &&
                    (OtherInfo.Contains("DELTA SYNTH", StringComparison.OrdinalIgnoreCase) ||
                     OtherInfo.Contains("deltasynth", StringComparison.OrdinalIgnoreCase))) {
                    return true;
                }
                if (!string.IsNullOrEmpty(Location) &&
                    (Location.Contains("DELTA SYNTH", StringComparison.OrdinalIgnoreCase) ||
                     Location.Contains("For DELTA SYNTH", StringComparison.OrdinalIgnoreCase))) {
                    return true;
                }
                if (!string.IsNullOrEmpty(BasePath) &&
                    (BasePath.Contains("DELTA SYNTH", StringComparison.OrdinalIgnoreCase) ||
                     BasePath.Contains("For DELTA SYNTH", StringComparison.OrdinalIgnoreCase))) {
                    return true;
                }
                if (!string.IsNullOrEmpty(Id) &&
                    (Id.Contains("DELTA SYNTH", StringComparison.OrdinalIgnoreCase) ||
                     Id.Contains("For DELTA SYNTH", StringComparison.OrdinalIgnoreCase))) {
                    return true;
                }
                if (!string.IsNullOrEmpty(Name) &&
                    Name.Contains("DELTA SYNTH", StringComparison.OrdinalIgnoreCase)) {
                    return true;
                }
                return false;
            }
        }

        public bool Found => found;
        public bool Loaded => found && loaded;
        public bool OtoDirty {
            get => otoDirty;
            set {
                otoDirty = value;
                NotifyPropertyChanged(nameof(OtoDirty));
            }
        }
        public bool IsFavourite {
            get => Preferences.Default.FavoriteSingers.Contains(Id);
            set {
                if (value) {
                    if (!Preferences.Default.FavoriteSingers.Contains(Id)) {
                        Preferences.Default.FavoriteSingers.Add(Id);
                    }
                } else {
                    Preferences.Default.FavoriteSingers.Remove(Id);
                }
                Preferences.Save();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected bool found;
        protected bool loaded;
        protected bool otoDirty;

        private string name = string.Empty;

        public string LocalizedName {
            get {
                if (LocalizedNames == null) {
                    return Found ? Name : $"[Missing] {Name}";
                }
                string? language = Preferences.Default.SortingOrder;
                if (language == null) {
                    language = Preferences.Default.Language;
                }
                if (string.IsNullOrEmpty(language)) { // InvariantCulture
                    return Found ? Name : $"[Missing] {Name}";
                }
                if (LocalizedNames.TryGetValue(language, out var localizedName)) {
                    return Found ? localizedName : $"[Missing] {localizedName}";
                } else {
                    return Found ? Name : $"[Missing] {Name}";
                }
            }
        }

        public virtual void EnsureLoaded() { }
        public virtual void Reload() { }
        public virtual void Save() { }
        public virtual bool TryGetOto(string phoneme, out UOto oto) {
            oto = null!;
            return false;
        }
        public virtual bool TryGetMappedOto(string phoneme, int tone, out UOto oto) {
            return TryGetOto(phoneme, out oto);
        }
        public virtual bool TryGetMappedOto(string phoneme, int tone, string color, out UOto oto) {
            return TryGetOto(phoneme, out oto);
        }

        public virtual Dictionary<string, UOto> GetSuggestions(string text, bool isAlias) { return new Dictionary<string, UOto>(); }

        /// <summary>
        /// Checks whether this voicebank actually supports the specified phoneme or alias.
        /// </summary>
        public virtual bool SupportsPhoneme(string phoneme) {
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
            string clean = phoneme.Trim('[', ']');
            if (clean != phoneme && (TryGetOto(clean, out _) || TryGetMappedOto(clean, 60, out _))) {
                return true;
            }
            if (Otos != null && Otos.Count > 0) {
                if (Otos.Any(o => string.Equals(o.Alias, phoneme, StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(o.Phonetic, phoneme, StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(o.Alias, clean, StringComparison.OrdinalIgnoreCase))) {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Checks whether this voicebank supports phonemizers of the given language.
        /// </summary>
        public virtual bool SupportsLanguage(string language) {
            return true;
        }
        public virtual byte[]? LoadPortrait() => null;
        public virtual byte[]? LoadSample() => null;
        public override string ToString() => LocalizedName;
        public bool Equals(USinger? other) {
            // Tentative: Since only the singer's Id is recorded in ustx and preferences, singers with the same Id are considered identical.
            // Singer with the same directory name in different locations may be identical.
            if (other != null && other.Id == this.Id) {
                return true;
            } else {
                return false;
            }
        }
        public override int GetHashCode() => Id.GetHashCode();

        public static USinger CreateMissing(string name) {
            return new USinger() {
                found = false,
                loaded = false,
                name = name ?? string.Empty,
            };
        }

        private void NotifyPropertyChanged(string propertyName = "") {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        /// <summary>
        /// Some types of singers store their data in memory when rendering.
        /// This method is called when the singer is no longer used.
        /// Note:
        /// - the voicebank may be used again even after this method is called.
        /// - this method may be called even when the singer has not been used
        /// </summary>
        public virtual void FreeMemory() { }
    }
}
