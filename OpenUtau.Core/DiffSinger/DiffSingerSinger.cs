using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using K4os.Hash.xxHash;
using OpenUtau.Classic;
using OpenUtau.Classic.Hifisampler;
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
        public override IList<string> SearchTerms => voicebank.SearchTerms;
        public override USingerType SingerType => voicebank.SingerType;
        public override string BasePath => voicebank.BasePath;
        public override string? Author => voicebank.Author;
        public override string? Voice => voicebank.Voice;
        public override string Location => Path.GetDirectoryName(voicebank.File) ?? string.Empty;
        public override string? Web => voicebank.Web;
        public override string? Version => voicebank.Version;
        public override string? OtherInfo => voicebank.OtherInfo;
        public override IList<string> Errors => errors;
        public override string? Avatar => DeltaSingerProfileResolver.ResolveAvatar(Name, Location, voicebank.Image == null ? null : Path.Combine(Location, voicebank.Image)) ?? (voicebank.Image == null ? null : Path.Combine(Location, voicebank.Image));
        public override byte[]? AvatarData => LoadAvatarDataLazy();
        public override string? Portrait => DeltaSingerProfileResolver.ResolvePortrait(Name, Location, voicebank.Portrait == null ? null : Path.Combine(Location, voicebank.Portrait)) ?? (voicebank.Portrait == null ? null : Path.Combine(Location, voicebank.Portrait));
        public override float PortraitOpacity => voicebank.PortraitOpacity;
        public override int PortraitHeight => voicebank.PortraitHeight;
        public override string? Sample => voicebank.Sample == null ? null : Path.Combine(Location, voicebank.Sample);
        public override string? DefaultPhonemizer => voicebank.DefaultPhonemizer;
        public override Encoding TextFileEncoding => voicebank.TextFileEncoding;
        public override IList<USubbank> Subbanks => subbanks;
        public override IList<UOto> Otos => otos;

        Voicebank voicebank;
        List<string> errors = new List<string>();
        Dictionary<string, string[]> table = new Dictionary<string, string[]>();
        public byte[]? avatarData;
        private bool avatarLoaded;
        List<USubbank> subbanks = new List<USubbank>();
        List<UOto> otos = new List<UOto>();
        Dictionary<string, UOto> otoMap = new Dictionary<string, UOto>();
        public List<string> phonemes = new List<string>();
        Dictionary<string, int>? phonemeTokens;
        public Dictionary<string, int> languageIds = new Dictionary<string, int>();
        internal HashSet<string> unvoicedPhonemes = new HashSet<string>(StringComparer.Ordinal);
        public IReadOnlyCollection<string> UnvoicedPhonemes => unvoicedPhonemes;
        public DsConfig dsConfig = new DsConfig();
        public ulong acousticHash;
        public InferenceSession? acousticSession = null;
        public DsVocoder? vocoder = null;
        public DsPitch? pitchPredictor = null;
        public DiffSingerSpeakerEmbedManager? speakerEmbedManager = null;
        public DsVariance? variancePredictor = null;
        /// <summary>
        /// Guards the lazily created native models above: building one, using one and freeing one
        /// are mutually exclusive per singer. Locking the model instances themselves cannot do
        /// that, because the instance to lock does not exist until it has been built and is set to
        /// null when it is freed — so two threads could build the same model at once, or one could
        /// go on using a model a concurrent <see cref="FreeMemory"/> had already disposed. The
        /// result was an access violation inside onnxruntime rather than a managed exception.
        /// </summary>
        public object SessionLock { get; } = new object();
        /// <summary>
        /// Allows concurrent CPU inference on the same singer while preventing FreeMemory from
        /// disposing native ONNX sessions mid-Run.
        /// </summary>
        public ReaderWriterLockSlim SessionRwLock { get; } = new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion);
        public bool HasAcousticModel => !string.IsNullOrEmpty(Location) && !string.IsNullOrWhiteSpace(dsConfig?.acoustic) && File.Exists(Path.Combine(Location, dsConfig.acoustic));
        public bool HasBuiltInVocoder => !string.IsNullOrEmpty(Location) && File.Exists(Path.Join(Location, "dsvocoder", "vocoder.yaml"));
        public bool HasDurationModel => !string.IsNullOrEmpty(Location) && !string.IsNullOrWhiteSpace(dsConfig?.dur) && File.Exists(Path.Combine(Location, dsConfig.dur));
        public bool HasLinguisticModel => !string.IsNullOrEmpty(Location) && !string.IsNullOrWhiteSpace(dsConfig?.linguistic) && File.Exists(Path.Combine(Location, dsConfig.linguistic));
        public bool HasPitchPredictor => !string.IsNullOrEmpty(Location) && File.Exists(Path.Join(Location, "dspitch", "dsconfig.yaml"));
        public bool HasVariancePredictor => !string.IsNullOrEmpty(Location) && File.Exists(Path.Join(Location, "dsvariance", "dsconfig.yaml"));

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
                Log.Debug("Avatar not found or is an unpinned cloud file for {Name}", Name);
            }
            return avatarData;
        }



        public DiffSingerSinger(Voicebank voicebank) {
            this.voicebank = voicebank;
            // Avatar is loaded lazily on first access via LoadAvatarDataLazy() with FileSystemSafety guard
            // to keep startup sub-second and prevent OneDrive cloud-placeholder stalls.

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
                    Log.Error(e, $"Failed to load dsconfig.yaml for {Name} from {configPath}");
                    errors.Add($"Failed to load dsconfig.yaml: {e.Message}");
                    dsConfig = new DsConfig();
                }
            } else {
                Log.Error($"dsconfig.yaml not found for {Name} at {configPath}");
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
                        if (!File.Exists(langIdPath)) {
                            Log.Warning($"Language ID file not found for {Name} at {langIdPath}");
                            errors.Add($"Language ID file not found at {langIdPath}");
                        } else {
                            try {
                                languageIds = DiffSingerUtils.LoadLanguageIds(langIdPath);
                            } catch (Exception e) {
                                Log.Error(e, $"failed to load language id from {langIdPath}");
                                errors.Add($"Failed to load language IDs: {e.Message}");
                            }
                        }
                    }
                }
            }

            if (dsConfigLoaded) {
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

        static readonly HashSet<string> UniversalUnvoicedBasePhonemes = new HashSet<string>(StringComparer.Ordinal) {
            // Stops (unaspirated & aspirated across Thai, English, Japanese, Chinese, Korean, IPA)
            "p", "t", "k", "pp", "tt", "kk", "ph", "th", "kh", "p'", "t'", "k'", "p_h", "t_h", "k_h",
            // Fricatives & affricates
            "f", "s", "sh", "h", "hh", "ch", "ts", "c", "x", "q", "th", "cj", "sj", "tc", "cc",
            // Unvoiced releases & glottal stops
            "cl", "vf", "AP",
        };

        void LoadUnvoicedPhonemes() {
            unvoicedPhonemes.Clear();
            string relativePath = string.IsNullOrWhiteSpace(dsConfig.unvoiced_phonemes)
                ? "dsunvoiced.yaml"
                : dsConfig.unvoiced_phonemes.Trim();
            string path = Path.Combine(Location, relativePath);
            if (FileSystemSafety.IsReadableLocalFile(path)) {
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
            }
            if (unvoicedPhonemes.Count == 0 && phonemes.Count > 0) {
                var lunaiCatalog = new HashSet<string>(StringComparer.Ordinal);
                LunaiDsUnvoicedDefaults.TryLoadPhonemes(lunaiCatalog);
                foreach (var ph in phonemes) {
                    if (string.IsNullOrWhiteSpace(ph) || ph == "SP") {
                        continue;
                    }
                    if (lunaiCatalog.Contains(ph)) {
                        unvoicedPhonemes.Add(ph);
                        continue;
                    }
                    int slash = ph.IndexOf('/');
                    string baseSymbol = slash >= 0 && slash + 1 < ph.Length ? ph.Substring(slash + 1) : ph;
                    if (UniversalUnvoicedBasePhonemes.Contains(baseSymbol)) {
                        unvoicedPhonemes.Add(ph);
                    }
                }
                if (unvoicedPhonemes.Count > 0) {
                    Log.Debug("Auto-detected {Count} unvoiced phonemes for acoustic F0 smoothing on {Name}", unvoicedPhonemes.Count, Name);
                }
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


        public override Dictionary<string, UOto> GetSuggestions(string? text, bool isAlias) {
            string query = text?.ToLowerInvariant().Replace(" ", "") ?? string.Empty;
            bool all = string.IsNullOrEmpty(query);
            return table.Keys
                .Where(key => all || key.Contains(query))
                .ToDictionary(
                    key => key,
                    key => UOto.OfDummy(key)
                );
        }




        public override byte[]? LoadPortrait() {
            return string.IsNullOrEmpty(Portrait) || !FileSystemSafety.IsReadableLocalFile(Portrait)
                ? null
                : File.ReadAllBytes(Portrait);
        }

        public InferenceSession getAcousticSession() {
            // DirectML session creation, Run and disposal must not overlap.
            using var dmlScope = Onnx.EnterDmlScope();
            lock (SessionLock) {
                if (acousticSession is null) {
                    var acousticPath = Path.Combine(Location, dsConfig.acoustic);
                    var acousticBytes = File.ReadAllBytes(acousticPath);
                    acousticHash = XXH64.DigestOf(acousticBytes);
                    acousticSession = Onnx.getInferenceSession(acousticBytes, OnnxRunnerChoice.Default);
                }
                return acousticSession;
            }
        }

        /// <summary>
        /// Rebuilds the acoustic InferenceSession on CPU when a GPU runner (e.g. DirectML)
        /// fails at Run() time or produces NaN/silent output for this voicebank.
        /// </summary>
        public InferenceSession RecreateAcousticSessionOnCpu() {
            using var dmlScope = Onnx.EnterDmlScope();
            SessionRwLock.EnterWriteLock();
            try {
                lock (SessionLock) {
                    acousticSession?.Dispose();
                    var acousticPath = Path.Combine(Location, dsConfig.acoustic);
                    var acousticBytes = File.ReadAllBytes(acousticPath);
                    acousticHash = XXH64.DigestOf(acousticBytes);
                    acousticSession = Onnx.getInferenceSession(acousticBytes, OnnxRunnerChoice.CPU);
                    return acousticSession;
                }
            } finally {
                SessionRwLock.ExitWriteLock();
            }
        }

        /// <summary>
        /// Rebuilds the vocoder InferenceSession on CPU when a GPU runner (e.g. DirectML)
        /// fails at Run() time or produces NaN/silent output for this voicebank.
        /// </summary>
        public DsVocoder RecreateVocoderOnCpu() {
            using var dmlScope = Onnx.EnterDmlScope();
            SessionRwLock.EnterWriteLock();
            try {
                lock (SessionLock) {
                    string? existingLocation = vocoder?.Location;
                    if (string.IsNullOrEmpty(existingLocation)) {
                        var current = getVocoder();
                        existingLocation = current.Location;
                    }
                    vocoder?.Dispose();
                    vocoder = new DsVocoder(existingLocation, OnnxRunnerChoice.CPU);
                    return vocoder;
                }
            } finally {
                SessionRwLock.ExitWriteLock();
            }
        }

        public DsVocoder getVocoder() {
            // DirectML session creation, Run and disposal must not overlap.
            using var dmlScope = Onnx.EnterDmlScope();
            lock (SessionLock) {
                if(vocoder is null) {
                    if(File.Exists(Path.Join(Location, "dsvocoder", "vocoder.yaml"))) {
                        // Voicebank bundles its own vocoder.
                        vocoder = new DsVocoder(Path.Join(Location, "dsvocoder"));
                    } else if(!string.IsNullOrEmpty(dsConfig.vocoder)) {
                        // The author named a vocoder dependency; use it when installed.
                        var named = Path.Combine(PathManager.Inst.DependencyPath, dsConfig.vocoder);
                        if(File.Exists(Path.Combine(named, "vocoder.yaml"))) {
                            vocoder = new DsVocoder(named);
                        } else {
                            // The named vocoder (e.g. an early "nsf_hifigan") is missing:
                            // fall back to the universal pc-nsf-hifigan so older voicebanks
                            // still render (and gain SHFC). If even that is absent, the install
                            // prompt offers it instead of a stack trace.
                            string? resolved = ResolveInstalledCompatibleVocoderPath(dsConfig);
                            if (!string.IsNullOrEmpty(resolved)) {
                                vocoder = new DsVocoder(resolved);
                                return vocoder;
                            }
                            var pc = HifiVocoder.PackageId;
                            var pcPath = Path.Combine(PathManager.Inst.DependencyPath, pc);
                            if(File.Exists(Path.Combine(pcPath, "vocoder.yaml"))) {
                                vocoder = new DsVocoder(pcPath);
                            } else {
                                throw new MissingPackageException(pc);
                            }
                        }
                    } else {
                        // No vocoder declared in dsconfig.yaml: try compatible installed vocoders (e.g. pc-nsf-hifigan)
                        // before failing so community voicebanks with blank vocoder fields still render seamlessly.
                        string? resolved = ResolveInstalledCompatibleVocoderPath(dsConfig);
                        if (!string.IsNullOrEmpty(resolved)) {
                            vocoder = new DsVocoder(resolved);
                            return vocoder;
                        }
                        var pc = HifiVocoder.PackageId;
                        var pcPath = Path.Combine(PathManager.Inst.DependencyPath, pc);
                        if (File.Exists(Path.Combine(pcPath, "vocoder.yaml"))) {
                            vocoder = new DsVocoder(pcPath);
                        } else {
                            throw new MissingPackageException(pc);
                        }
                    }
                }
                return vocoder;
            }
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
                                      string.Equals(cfg.mel_scale?.Trim(), dsConfig.mel_scale?.Trim(), StringComparison.OrdinalIgnoreCase);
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
            // DirectML session creation, Run and disposal must not overlap.
            using var dmlScope = Onnx.EnterDmlScope();
            lock (SessionLock) {
                if(pitchPredictor is null) {
                    if(HasPitchPredictor){
                        pitchPredictor = new DsPitch(Path.Join(Location, "dspitch"));
                    }
                }
                return pitchPredictor;
            }
        }

        public DiffSingerSpeakerEmbedManager getSpeakerEmbedManager(){
            using var dmlScope = Onnx.EnterDmlScope();
            lock (SessionLock) {
                if(speakerEmbedManager is null) {
                    speakerEmbedManager = new DiffSingerSpeakerEmbedManager(dsConfig, Location);
                }
                return speakerEmbedManager;
            }
        }

        public DsVariance? getVariancePredictor(){
            // DirectML session creation, Run and disposal must not overlap.
            using var dmlScope = Onnx.EnterDmlScope();
            lock (SessionLock) {
                if(variancePredictor is null) {
                    if(HasVariancePredictor){
                        variancePredictor = new DsVariance(Path.Join(Location, "dsvariance"));
                    }
                }
                return variancePredictor;
            }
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

            // 1. Check dictionary files in voicebank folder (e.g. dsdict-th.yaml, dsdict-ja.yaml, dsdict-th.txt)
            if (!string.IsNullOrEmpty(Location) && Directory.Exists(Location)) {
                try {
                    var dictFiles = Directory.GetFiles(Location, "dsdict-*.yaml")
                        .Concat(Directory.GetFiles(Location, "dsdict-*.txt"));
                    foreach (var file in dictFiles) {
                        var filename = Path.GetFileNameWithoutExtension(file);
                        var langCode = filename.Replace("dsdict-", "", StringComparison.OrdinalIgnoreCase).ToUpperInvariant();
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
            if (phonemeTokens.TryGetValue(phoneme, out int token)) {
                return token;
            }
            int slash = phoneme.IndexOf('/');
            if (slash >= 0 && slash + 1 < phoneme.Length) {
                string unprefixed = phoneme.Substring(slash + 1);
                if (phonemeTokens.TryGetValue(unprefixed, out token)) {
                    return token;
                }
            } else if (languageIds.Count == 1) {
                string singleLang = languageIds.Keys.First();
                if (phonemeTokens.TryGetValue($"{singleLang}/{phoneme}", out token)) {
                    return token;
                }
            }
            throw new Exception($"Phoneme \"{phoneme}\" isn't supported by acoustic model. Please check {Path.Combine(Location, dsConfig.phonemes)}");
        }

        public override void FreeMemory(){
            Log.Information($"Freeing memory for singer {Id}");
            // Acquire write lock on SessionRwLock so concurrent CPU renders finish before disposal,
            // and DirectML scope so GPU sessions never overlap with disposal.
            using var dmlScope = Onnx.EnterDmlScope();
            SessionRwLock.EnterWriteLock();
            try {
                lock (SessionLock) {
                    acousticSession?.Dispose();
                    acousticSession = null;
                    vocoder?.Dispose();
                    vocoder = null;
                    pitchPredictor?.Dispose();
                    pitchPredictor = null;
                    variancePredictor?.Dispose();
                    variancePredictor = null;
                    DiffSingerRealCurveScheduler.CancelAll();
                }
            } finally {
                SessionRwLock.ExitWriteLock();
            }
        }
    }
}
