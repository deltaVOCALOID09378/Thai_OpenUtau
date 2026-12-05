// ============================================================================
// 1. วัน/เดือน/ปี: 04 ธันวาคม พ.ศ. 2569 / 04 December 2026
// 2. ชื่อไฟล์โค้ด: DiffSingerSinger.cs
// 3. ลำดับเวอร์ชันของไฟล์: 1.4
// 4. เครดิตผู้สร้าง: Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. ตำแหน่งที่จัดวางไฟล์: D:\Program Developing\Thai_OpenUtau\OpenUtau.Core\DiffSinger\DiffSingerSinger.cs
// 6. รายละเอียดการแก้ไขงาน:
//    - v1.3 (10/11/2026): เพิ่มการค้นหาและตรวจสอบเวอร์ชัน Vocoder ที่ติดตั้งในเครื่องอัตโนมัติก่อนแจ้งเตือนให้ดาวน์โหลด
//    - v1.4 (04/12/2026): เปลี่ยน DiffSingerSinger เป็น public class และเปิด property/เมธอดเมตาเดตาแบบอ่านอย่างเดียว (Vocoder status, โมดูลย่อย, ภาษาที่รองรับ, Unvoiced phonemes) สำหรับแสดงผลในหน้าต่างคลังนักร้อง
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using K4os.Hash.xxHash;
using OpenUtau.Classic;
using OpenUtau.Core.SingerHub;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Serilog;
using Microsoft.ML.OnnxRuntime;

namespace OpenUtau.Core.DiffSinger {
    public class DiffSingerSinger : USinger {
        public override string Id => voicebank.Id;
        public override string Name => voicebank.Name;
        public override Dictionary<string, string> LocalizedNames => voicebank.LocalizedNames;
        public override USingerType SingerType => voicebank.SingerType;
        public override string BasePath => voicebank.BasePath;
        public override string Author => voicebank.Author;
        public override string Voice => voicebank.Voice;
        public override string Location => Path.GetDirectoryName(voicebank.File);
        public override string Web => voicebank.Web;
        public override string Version => voicebank.Version;
        public override string OtherInfo => voicebank.OtherInfo;
        public override IList<string> Errors => errors;
        public override string Avatar => DeltaSingerProfileResolver.ResolveAvatar(Name, Location, voicebank.Image == null ? null : Path.Combine(Location, voicebank.Image)) ?? (voicebank.Image == null ? null : Path.Combine(Location, voicebank.Image));
        public override byte[] AvatarData => LoadAvatarDataLazy();
        public override string Portrait => DeltaSingerProfileResolver.ResolvePortrait(Name, Location, voicebank.Portrait == null ? null : Path.Combine(Location, voicebank.Portrait)) ?? (voicebank.Portrait == null ? null : Path.Combine(Location, voicebank.Portrait));
        public override float PortraitOpacity => voicebank.PortraitOpacity;
        public override int PortraitHeight => voicebank.PortraitHeight;
        public override string Sample => voicebank.Sample == null ? null : Path.Combine(Location, voicebank.Sample);
        public override string DefaultPhonemizer => voicebank.DefaultPhonemizer;
        public override Encoding TextFileEncoding => voicebank.TextFileEncoding;
        public override IList<USubbank> Subbanks => subbanks;
        public override IList<UOto> Otos => otos;

        Voicebank voicebank;
        List<string> errors = new List<string>();
        Dictionary<string, string[]> table = new Dictionary<string, string[]>();
        public byte[] avatarData;
        private bool avatarLoaded;
        List<USubbank> subbanks = new List<USubbank>();
        List<UOto> otos = new List<UOto>();
        Dictionary<string, UOto> otoMap = new Dictionary<string, UOto>();
        public List<string> phonemes = new List<string>();
        Dictionary<string, int> phonemeTokens;
        public Dictionary<string, int> languageIds = new Dictionary<string, int>();
        internal HashSet<string> unvoicedPhonemes = new HashSet<string>(StringComparer.Ordinal);
        public IReadOnlyCollection<string> UnvoicedPhonemes => unvoicedPhonemes;
        public DsConfig dsConfig;
        public ulong acousticHash;
        public InferenceSession acousticSession = null;
        public DsVocoder vocoder = null;
        public DsPitch pitchPredictor = null;
        public DiffSingerSpeakerEmbedManager speakerEmbedManager = null;
        public DsVariance variancePredictor = null;
        public bool HasAcousticModel => !string.IsNullOrEmpty(Location) && !string.IsNullOrWhiteSpace(dsConfig?.acoustic) && File.Exists(Path.Combine(Location, dsConfig.acoustic));
        public bool HasBuiltInVocoder => !string.IsNullOrEmpty(Location) && File.Exists(Path.Join(Location, "dsvocoder", "vocoder.yaml"));
        public bool HasDurationModel => !string.IsNullOrEmpty(Location) && !string.IsNullOrWhiteSpace(dsConfig?.dur) && File.Exists(Path.Combine(Location, dsConfig.dur));
        public bool HasLinguisticModel => !string.IsNullOrEmpty(Location) && !string.IsNullOrWhiteSpace(dsConfig?.linguistic) && File.Exists(Path.Combine(Location, dsConfig.linguistic));
        public bool HasPitchPredictor => !string.IsNullOrEmpty(Location) && File.Exists(Path.Join(Location, "dspitch", "dsconfig.yaml"));
        public bool HasVariancePredictor => !string.IsNullOrEmpty(Location) && File.Exists(Path.Join(Location, "dsvariance", "dsconfig.yaml"));

        private byte[] LoadAvatarDataLazy() {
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
                Log.Debug("Avatar not found or is an unpinned cloud file for {Name}", Name);
            }
            return avatarData;
        }

        public DiffSingerSinger(Voicebank voicebank) {
            this.voicebank = voicebank;

            subbanks.Clear();
            subbanks.AddRange(voicebank.Subbanks
                .Select(subbank => new USubbank(subbank)));

            //Load diffsinger config of a voicebank
            string configPath = Path.Combine(Location, "dsconfig.yaml");
            bool dsConfigLoaded = false;
            if(configPath != null && File.Exists(configPath)){
                try {
                    dsConfig = Core.Yaml.DefaultDeserializer.Deserialize<DsConfig>(
                        File.ReadAllText(configPath, Encoding.UTF8));
                    dsConfigLoaded = true;
                } catch (Exception e) {
                    Log.Warning(e, $"Failed to load dsconfig.yaml for {Name} from {configPath}");
                    errors.Add($"Failed to load dsconfig.yaml: {e.Message}");
                    dsConfig = new DsConfig();
                }
            } else {
                Log.Warning($"dsconfig.yaml not found for {Name} at {configPath}");
                errors.Add($"dsconfig.yaml not found at {configPath}");
                dsConfig = new DsConfig();
            }

            if(dsConfigLoaded) {
                //Load phoneme tokens for acoustic model (render-time tokenization)
                string phonemesPath = Path.Combine(Location, dsConfig.phonemes);
                if(phonemesPath != null && File.Exists(phonemesPath)){
                    try {
                        phonemeTokens = DiffSingerUtils.LoadPhonemes(phonemesPath);
                        phonemes = phonemeTokens.Keys.ToList();
                    } catch (Exception e){
                        Log.Error(e, $"Failed to load phoneme tokens for {Name} from {phonemesPath}");
                        errors.Add($"Failed to load phoneme tokens: {e.Message}");
                        phonemeTokens = new Dictionary<string, int>();
                    }
                } else {
                    Log.Error($"phonemes file not found for {Name} at {phonemesPath}");
                    errors.Add($"Phonemes file not found at {phonemesPath}");
                    phonemeTokens = new Dictionary<string, int>();
                }

                //Load language Id if needed
                if(dsConfig.use_lang_id){
                    if(dsConfig.languages == null){
                        Log.Error("\"languages\" field is not specified in dsconfig.yaml");
                        errors.Add("\"languages\" field is not specified in dsconfig.yaml but use_lang_id is true");
                    } else {
                        var langIdPath = Path.Join(Location, dsConfig.languages);
                        try {
                            languageIds = DiffSingerUtils.LoadLanguageIds(langIdPath);
                        } catch (Exception e) {
                            Log.Error(e, $"failed to load language id from {langIdPath}");
                            errors.Add($"Failed to load language IDs: {e.Message}");
                        }
                    }
                }

                LoadUnvoicedPhonemes();
            }

            var dummyOtoSet = new UOtoSet(new OtoSet(), Location);
            foreach (var phone in phonemes) {
                var uOto = UOto.OfDummy(phone);
                if (!otoMap.ContainsKey(uOto.Alias)) {
                    otos.Add(uOto);
                    otoMap.Add(uOto.Alias, uOto);
                } else {
                    //Errors.Add($"oto conflict {Otos[oto.Alias].Set}/{oto.Alias} and {otoSet.Name}/{oto.Alias}");
                }
            }

            found = true;
            loaded = true;
        }

        public override bool TryGetOto(string phoneme, out UOto oto) {
            // We always return true here just not to let OTO get in our way.
            // Phonemizer and acoustic model work independently and both can report missing phonemes by their own,
            // so do other submodules.
            oto = UOto.OfDummy(phoneme);
            return true;
        }

        public override IEnumerable<UOto> GetSuggestions(string text) {
            if (text != null) {
                text = text.ToLowerInvariant().Replace(" ", "");
            }
            bool all = string.IsNullOrEmpty(text);
            return table.Keys
                .Where(key => all || key.Contains(text))
                .Select(key => UOto.OfDummy(key));
        }

        public override byte[] LoadPortrait() {
            return string.IsNullOrEmpty(Portrait) || !FileSystemSafety.IsReadableLocalFile(Portrait)
                ? null
                : File.ReadAllBytes(Portrait);
        }

        void LoadUnvoicedPhonemes() {
            unvoicedPhonemes.Clear();
            string relativePath = string.IsNullOrWhiteSpace(dsConfig.unvoiced_phonemes)
                ? "dsunvoiced.yaml"
                : dsConfig.unvoiced_phonemes.Trim();
            string path = Path.Combine(Location, relativePath);
            if (File.Exists(path)) {
                try {
                    LoadUnvoicedPhonemesFromYaml(File.ReadAllText(path, Encoding.UTF8), path);
                } catch (Exception e) {
                    Log.Error(e, "Failed to load unvoiced phoneme list from {Path}", path);
                    errors.Add($"Failed to load unvoiced phoneme list: {e.Message}");
                }
            }
            if (unvoicedPhonemes.Count == 0 && SingerHubClient.IsLunaiSinger(Location)) {
                if (LunaiDsUnvoicedDefaults.TryLoadPhonemes(unvoicedPhonemes)) {
                    Log.Information(
                        "Loaded {Count} bundled Lunai unvoiced phonemes (fallback for {File})",
                        unvoicedPhonemes.Count, relativePath);
                }
            } else if (unvoicedPhonemes.Count == 0 && !File.Exists(path)) {
                Log.Debug("Unvoiced phoneme list not found at {Path}", path);
            }
        }

        void LoadUnvoicedPhonemesFromYaml(string yamlText, string sourceLabel) {
            var config = Core.Yaml.DefaultDeserializer.Deserialize<DsUnvoicedConfig>(yamlText);
            if (config?.phonemes == null) {
                return;
            }
            foreach (var phoneme in config.phonemes) {
                if (string.IsNullOrWhiteSpace(phoneme)) {
                    continue;
                }
                unvoicedPhonemes.Add(phoneme.Trim());
            }
            Log.Information("Loaded {Count} unvoiced phonemes from {Path}", unvoicedPhonemes.Count, sourceLabel);
        }

        public InferenceSession getAcousticSession() {
            if (acousticSession is null) {
                var acousticPath = Path.Combine(Location, dsConfig.acoustic);
                var acousticBytes = File.ReadAllBytes(acousticPath);
                acousticHash = XXH64.DigestOf(acousticBytes);
                acousticSession = Onnx.getInferenceSession(acousticBytes, OnnxRunnerChoice.Default);
            }
            return acousticSession;
        }

        public bool IsVocoderAvailable(out string displayName) {
            if (HasBuiltInVocoder) {
                displayName = "Built-in (dsvocoder)";
                return true;
            }
            string requested = dsConfig?.vocoder ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(requested)) {
                string exactPath = Path.Combine(PathManager.Inst.DependencyPath, requested);
                if (File.Exists(Path.Combine(exactPath, "vocoder.yaml"))) {
                    displayName = requested;
                    return true;
                }
            }
            if (dsConfig != null) {
                string? resolved = ResolveInstalledCompatibleVocoderPath(dsConfig);
                if (!string.IsNullOrEmpty(resolved)) {
                    string resolvedName = Path.GetFileName(resolved);
                    displayName = string.IsNullOrWhiteSpace(requested)
                        ? resolvedName
                        : $"{resolvedName} (Fallback)";
                    return true;
                }
            }
            displayName = string.IsNullOrWhiteSpace(requested) ? "Not Configured" : $"{requested} (Missing)";
            return false;
        }

        public IReadOnlyList<string> GetSupportedLanguages() {
            if (detectedLanguages == null) {
                detectedLanguages = DetectSupportedLanguages();
            }
            return detectedLanguages
                .Where(l => !l.Equals("DIFFSINGER", StringComparison.OrdinalIgnoreCase))
                .OrderBy(l => l, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public DsVocoder getVocoder() {
            if (vocoder is null) {
                if (File.Exists(Path.Join(Location, "dsvocoder", "vocoder.yaml"))) {
                    vocoder = new DsVocoder(Path.Join(Location, "dsvocoder"));
                    return vocoder;
                }
                string vocoderPath = Path.Combine(PathManager.Inst.DependencyPath, dsConfig.vocoder);
                if (!File.Exists(Path.Combine(vocoderPath, "vocoder.yaml"))) {
                    string? resolved = ResolveInstalledCompatibleVocoderPath(dsConfig);
                    if (!string.IsNullOrEmpty(resolved)) {
                        Log.Information("Resolved compatible installed vocoder at {ResolvedPath} for requested {RequestedVocoder}",
                            resolved, dsConfig.vocoder);
                        vocoderPath = resolved;
                    }
                }
                vocoder = new DsVocoder(vocoderPath);
            }
            return vocoder;
        }

        private static string? ResolveInstalledCompatibleVocoderPath(DsConfig dsConfig) {
            const string defaultPkg = "pc-nsf-hifigan";
            string installedPath = PackageManager.Inst.GetInstalledPath(defaultPkg) ?? "";
            if (!string.IsNullOrEmpty(installedPath) && File.Exists(Path.Combine(installedPath, "vocoder.yaml"))) {
                return installedPath;
            }
            string depPath = PathManager.Inst.DependencyPath;
            if (!Directory.Exists(depPath)) {
                return null;
            }
            string? bestDir = null;
            string bestName = string.Empty;
            foreach (var dir in Directory.GetDirectories(depPath)) {
                string yamlPath = Path.Combine(dir, "vocoder.yaml");
                if (!File.Exists(yamlPath)) {
                    continue;
                }
                try {
                    var cfg = Core.Yaml.DefaultDeserializer.Deserialize<DsVocoderConfig>(
                        File.ReadAllText(yamlPath, Encoding.UTF8));
                    if (cfg == null) {
                        continue;
                    }
                    bool compatible = cfg.sample_rate == dsConfig.sample_rate &&
                                      cfg.hop_size == dsConfig.hop_size &&
                                      cfg.win_size == dsConfig.win_size &&
                                      cfg.fft_size == dsConfig.fft_size &&
                                      cfg.num_mel_bins == dsConfig.num_mel_bins &&
                                      Math.Abs(cfg.mel_fmin - dsConfig.mel_fmin) <= 1e-5 &&
                                      Math.Abs(cfg.mel_fmax - dsConfig.mel_fmax) <= 1e-5 &&
                                      cfg.mel_scale == dsConfig.mel_scale;
                    if (compatible) {
                        string dirName = Path.GetFileName(dir);
                        if (bestDir == null || PackageManager.CompareVersions(dirName, bestName) > 0) {
                            bestDir = dir;
                            bestName = dirName;
                        }
                    }
                } catch {
                    // Ignore malformed vocoder.yaml during fallback scan
                }
            }
            return bestDir;
        }

        public DsPitch? getPitchPredictor(){
            if(pitchPredictor is null) {
                if(HasPitchPredictor){
                    pitchPredictor = new DsPitch(Path.Join(Location, "dspitch"));
                }
            }
            return pitchPredictor;
        }
       
        public DiffSingerSpeakerEmbedManager getSpeakerEmbedManager(){
            if(speakerEmbedManager is null) {
                speakerEmbedManager = new DiffSingerSpeakerEmbedManager(dsConfig, Location);
            }
            return speakerEmbedManager;
        }

        public DsVariance? getVariancePredictor(){
            if(variancePredictor is null) {
                if(HasVariancePredictor){
                    variancePredictor = new DsVariance(Path.Join(Location, "dsvariance"));
                }
            }
            return variancePredictor;
        }

        public override bool SupportsPhoneme(string phoneme) {
            if (string.IsNullOrWhiteSpace(phoneme)) {
                return false;
            }
            phoneme = phoneme.Trim();
            if (table.ContainsKey(phoneme)) {
                return true;
            }
            string clean = phoneme.Trim('[', ']');
            if (clean != phoneme && table.ContainsKey(clean)) {
                return true;
            }
            return false;
        }

        private HashSet<string>? detectedLanguages;

        public override bool SupportsLanguage(string language) {
            if (string.IsNullOrEmpty(language) || language.Equals("DiffSinger", StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
            if (detectedLanguages == null) {
                detectedLanguages = DetectSupportedLanguages();
            }
            return detectedLanguages.Contains(language.ToUpperInvariant());
        }

        private HashSet<string> DetectSupportedLanguages() {
            var langs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "DIFFSINGER" };

            // 1. Check dictionary files in voicebank folder (e.g. dsdict-th.yaml, dsdict-ja.yaml)
            if (!string.IsNullOrEmpty(Location) && Directory.Exists(Location)) {
                try {
                    var dictFiles = Directory.GetFiles(Location, "dsdict-*.yaml");
                    foreach (var file in dictFiles) {
                        var filename = Path.GetFileNameWithoutExtension(file); // e.g. "dsdict-th"
                        var langCode = filename.Replace("dsdict-", "").ToUpperInvariant(); // "TH"
                        langs.Add(langCode);
                    }
                } catch { }
            }

            // 2. Check language IDs in dsconfig.yaml
            if (languageIds != null && languageIds.Count > 0) {
                foreach (var langId in languageIds.Keys) {
                    langs.Add(langId.ToUpperInvariant());
                }
            }

            // 3. Check phoneme tokens for language-specific prefixes (e.g. "th/a", "ja/a", "zh/a")
            if (phonemes != null && phonemes.Count > 0) {
                foreach (var ph in phonemes) {
                    if (ph.Contains('/')) {
                        var prefix = ph.Substring(0, ph.IndexOf('/')).ToUpperInvariant();
                        if (prefix.Length <= 4) {
                            langs.Add(prefix);
                        }
                    }
                }
            }

            // 4. Check DELTA SYNTH / Thai indicators
            if (IsDeltaSynthSinger || 
                (!string.IsNullOrEmpty(Location) && (Location.Contains("Thai", StringComparison.OrdinalIgnoreCase) || Location.Contains("DELTA SYNTH", StringComparison.OrdinalIgnoreCase))) ||
                (!string.IsNullOrEmpty(Name) && Name.Contains("Thai", StringComparison.OrdinalIgnoreCase))) {
                langs.Add("TH");
            }

            return langs;
        }

        public int PhonemeTokenize(string phoneme){
            if(phonemeTokens == null || phonemeTokens.Count == 0){
                throw new Exception(
                    $"Phoneme vocabulary is not loaded for singer \"{Name}\". " +
                    "Please check that dsconfig.yaml and the phonemes file are valid.");
            }
            bool success = phonemeTokens.TryGetValue(phoneme, out int token);
            if(!success){
                throw new Exception($"Phoneme \"{phoneme}\" isn't supported by acoustic model. Please check {Path.Combine(Location, dsConfig.phonemes)}");
            }
            return token;
        }

        public override void FreeMemory(){
            Log.Information($"Freeing memory for singer {Id}");
            if(acousticSession != null) {
                lock(acousticSession) {
                    acousticSession?.Dispose();
                }
                acousticSession = null;
            }
            if(vocoder != null) {
                lock(vocoder) {
                    vocoder?.Dispose();
                }
                vocoder = null;
            }
            if(pitchPredictor != null) {
                lock(pitchPredictor) {
                    pitchPredictor?.Dispose();
                }
                pitchPredictor = null;
            }
            if(variancePredictor != null){
                lock(variancePredictor) {
                    variancePredictor?.Dispose();
                }
                variancePredictor = null;
            }
        }
    }
}