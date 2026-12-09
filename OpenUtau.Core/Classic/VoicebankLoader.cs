// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : VoicebankLoader.cs
// Version      : 1.6
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/VoicebankLoader.cs
// Description  : UTAU/AI voicebank loader with Windows-874/Shift-JIS/UTF-8 detection, automatic oto.ini.bak backup, and FileSystemSafety cloud-placeholder protection.
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OpenUtau.Core;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Serilog;
using SharpCompress;

namespace OpenUtau.Classic {
    public class FileTrace {
        public string file = string.Empty;
        public int lineNumber;
        public string line = string.Empty;
        public FileTrace() { }
        public FileTrace(FileTrace other) {
            file = other.file;
            lineNumber = other.lineNumber;
            line = other.line;
        }
        public override string ToString() {
            return $"\"{file}\"\nat line {lineNumber + 1}:\n\"{line}\"";
        }
    }

    public class VoicebankLoader {
        public const string kCharTxt = "character.txt";
        public const string kCharYaml = "character.yaml";
        public const string kEnuconfigYaml = "enuconfig.yaml";
        public const string kDsconfigYaml = "dsconfig.yaml";
        public const string kConfigYaml = "config.yaml";
        public const string kOtoIni = "oto.ini";

        readonly string basePath;

        public static bool IsTest = false;

        static VoicebankLoader() {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public static Encoding ResolveTextEncoding(string? encodingName, string? filePath = null) {
            if (!string.IsNullOrWhiteSpace(encodingName)) {
                string normalized = encodingName.Trim().ToLowerInvariant();
                try {
                    if (normalized == "windows-874" || normalized == "tis-620" || normalized == "cp874" || normalized == "874") {
                        return Encoding.GetEncoding("windows-874");
                    }
                    return Encoding.GetEncoding(encodingName.Trim());
                } catch (ArgumentException) {
                }
            }
            if (!string.IsNullOrEmpty(filePath) && FileSystemSafety.IsReadableLocalFile(filePath)) {
                try {
                    byte[] bytes = File.ReadAllBytes(filePath);
                    if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) {
                        return Encoding.UTF8;
                    }
                    if (IsLikelyThaiWindows874(bytes, filePath)) {
                        return Encoding.GetEncoding("windows-874");
                    }
                } catch {
                }
            }
            return Encoding.GetEncoding("shift_jis");
        }

        static bool IsLikelyThaiWindows874(byte[] bytes, string filePath) {
            bool hasHighByte = false;
            bool validUtf8 = true;
            int thaiRangeCount = 0;
            int i = 0;
            while (i < bytes.Length) {
                byte b = bytes[i];
                if (b < 0x80) {
                    i++;
                    continue;
                }
                hasHighByte = true;
                if (b >= 0xA1 && b <= 0xFB && b != 0xDB && b != 0xDC && b != 0xDD && b != 0xDE) {
                    thaiRangeCount++;
                }
                if (validUtf8) {
                    if ((b & 0xE0) == 0xC0 && i + 1 < bytes.Length && (bytes[i + 1] & 0xC0) == 0x80) {
                        i += 2;
                        continue;
                    }
                    if ((b & 0xF0) == 0xE0 && i + 2 < bytes.Length && (bytes[i + 1] & 0xC0) == 0x80 && (bytes[i + 2] & 0xC0) == 0x80) {
                        i += 3;
                        continue;
                    }
                    validUtf8 = false;
                }
                i++;
            }
            if (!hasHighByte || validUtf8) {
                return false;
            }
            bool thaiPathHint = filePath.Contains("Thai", StringComparison.OrdinalIgnoreCase)
                || filePath.Contains("TH_", StringComparison.OrdinalIgnoreCase)
                || filePath.Contains("TH-", StringComparison.OrdinalIgnoreCase);
            return thaiPathHint && thaiRangeCount > 0;
        }

        public VoicebankLoader(string basePath) {
            this.basePath = basePath;
        }

        public IEnumerable<Voicebank> SearchAll() {
            List<Voicebank> result = new List<Voicebank>();
            if (!Directory.Exists(basePath)) {
                return result;
            }
            var discoveredFiles = new List<string>();
            try {
                int maxDepth = Preferences.Default.LoadDeepFolderSinger ? 4 : 2;
                var enumOptions = new EnumerationOptions {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true,
                    MaxRecursionDepth = maxDepth,
                    MatchCasing = MatchCasing.CaseInsensitive,
                };
                var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var pattern in new[] { kCharTxt, kCharYaml, kDsconfigYaml }) {
                    foreach (var filePath in Directory.EnumerateFiles(basePath, pattern, enumOptions)) {
                        var dir = Path.GetDirectoryName(filePath);
                        if (dir != null && seenDirs.Add(dir)) {
                            discoveredFiles.Add(filePath);
                        }
                    }
                }
            } catch (Exception e) {
                Log.Error(e, $"Failed to search singers in {basePath}");
            }
            IEnumerable<string> files = discoveredFiles;
            result.AddRange(files
                .AsParallel()
                .Select(filePath => {
                    if (!FileSystemSafety.IsReadableLocalFile(filePath)) {
                        Log.Warning("[VoicebankLoader] Skipped dehydrated cloud-placeholder singer metadata: {FilePath}. Suggested action: Pin Singers locally in OneDrive.", filePath);
                        return null;
                    }
                    try {
                        var voicebank = new Voicebank();
                        LoadInfo(voicebank, filePath, basePath);
                        return voicebank;
                    } catch (Exception e) {
                        Log.Error(e, $"Failed to load {filePath} info.");
                        return null;
                    }
                })
                .OfType<Voicebank>());
            return result;
        }

        public static void LoadVoicebank(Voicebank voicebank) {
            if (!FileSystemSafety.IsReadableLocalFile(voicebank.File)) {
                Log.Warning("[VoicebankLoader] Cannot load voicebank because character.txt is missing or an unpinned cloud placeholder: {File}", voicebank.File);
                return;
            }
            LoadInfo(voicebank, voicebank.File, voicebank.BasePath);
            LoadSubbanks(voicebank);
            LoadOtoSets(voicebank, Path.GetDirectoryName(voicebank.File));
        }

        public static void LoadInfo(Voicebank voicebank, string filePath, string basePath) {
            var dir = Path.GetDirectoryName(filePath);
            var yamlFile = Path.Combine(dir, kCharYaml);
            VoicebankConfig? bankConfig = null;
            if (FileSystemSafety.IsReadableLocalFile(yamlFile)) {
                try {
                    using (var stream = File.OpenRead(yamlFile)) {
                        bankConfig = VoicebankConfig.Load(stream);
                    }
                } catch (Exception e) {
                    Log.Error(e, $"Failed to load yaml {yamlFile}");
                }
            }
            string singerType = bankConfig?.SingerType ?? string.Empty;
            if (SingerTypeUtils.SingerTypeFromName.ContainsKey(singerType)) {
                voicebank.SingerType = SingerTypeUtils.SingerTypeFromName[singerType];
            } else {
                // Legacy detection code. Do not add more here.
                var enuconfigFile = Path.Combine(dir, kEnuconfigYaml);
                var dsconfigFile = Path.Combine(dir, kDsconfigYaml);
                if (File.Exists(enuconfigFile)) {
                    voicebank.SingerType = USingerType.Enunu;
                } else if (File.Exists(dsconfigFile)) {
                    voicebank.SingerType = USingerType.DiffSinger;
                } else if (voicebank.SingerType != USingerType.Enunu) {
                    voicebank.SingerType = USingerType.Classic;
                }
            }
            Encoding encoding = ResolveTextEncoding(bankConfig?.TextFileEncoding, filePath);
            using (var stream = File.OpenRead(filePath)) {
                ParseCharacterTxt(voicebank, stream, filePath, basePath, encoding);
            }
            if (bankConfig != null) {
                ApplyConfig(voicebank, bankConfig);
            }
        }

        public static void ParseCharacterTxt(Voicebank voicebank, Stream stream, string filePath, string basePath, Encoding encoding) {
            using (var reader = new StreamReader(stream, encoding)) {
                voicebank.BasePath = basePath;
                voicebank.File = filePath;
                voicebank.TextFileEncoding = encoding;
                var otherLines = new List<string>();
                while (!reader.EndOfStream) {
                    string line = reader.ReadLine().Trim();
                    var s = line.Split('=', 2);
                    if (s.Length < 2) {
                        s = line.Split(':', 2);
                    }
                    if (s.Length < 2) {
                        s = line.Split('：', 2);
                    }
                    Array.ForEach(s, temp => temp.Trim());
                    if (s.Length == 2) {
                        s[0] = s[0].ToLowerInvariant();
                        if (s[0] == "name") {
                            voicebank.Name = s[1];
                        } else if (s[0] == "名前" && string.IsNullOrEmpty(voicebank.Name)) {
                            voicebank.Name = s[1];
                        } else if (s[0] == "image") {
                            voicebank.Image = s[1];
                        } else if (s[0] == "author" || s[0] == "created by") {
                            voicebank.Author = s[1];
                        } else if (s[0].StartsWith("voice") || s[0] == "cv") {
                            voicebank.Voice = s[1];
                        } else if (s[0] == "sample") {
                            voicebank.Sample = s[1];
                        } else if (s[0] == "web") {
                            voicebank.Web = s[1];
                        } else if (s[0] == "version") {
                            voicebank.Version = s[1];
                        } else {
                            otherLines.Add(line);
                        }
                    } else {
                        otherLines.Add(line);
                    }
                }
                voicebank.OtherInfo = string.Join("\n", otherLines);
                voicebank.Id = Path.GetRelativePath(basePath, Path.GetDirectoryName(voicebank.File));
                if (string.IsNullOrEmpty(voicebank.Name)) {
                    voicebank.Name = $"No Name ({voicebank.Id})";
                }
            }
        }

        public static void ApplyConfig(Voicebank bank, VoicebankConfig bankConfig) {
            if (!string.IsNullOrWhiteSpace(bankConfig.Name)) {
                bank.Name = bankConfig.Name;
            }
            if (bankConfig.LocalizedNames != null) {
                foreach (var kv in bankConfig.LocalizedNames) {
                    bank.LocalizedNames[kv.Key] = kv.Value;
                }
            }
            if (!string.IsNullOrWhiteSpace(bankConfig.Image)) {
                bank.Image = bankConfig.Image;
            }
            if (!string.IsNullOrWhiteSpace(bankConfig.Portrait)) {
                bank.Portrait = bankConfig.Portrait;
                bank.PortraitOpacity = bankConfig.PortraitOpacity;
                bank.PortraitHeight = bankConfig.PortraitHeight;
            }
            if (!string.IsNullOrWhiteSpace(bankConfig.Author)) {
                bank.Author = bankConfig.Author;
            }
            if (!string.IsNullOrWhiteSpace(bankConfig.Voice)) {
                bank.Voice = bankConfig.Voice;
            }
            if (!string.IsNullOrWhiteSpace(bankConfig.Web)) {
                bank.Web = bankConfig.Web;
            }
            if (!string.IsNullOrWhiteSpace(bankConfig.Version)) {
                bank.Version = bankConfig.Version;
            }
            if (!string.IsNullOrWhiteSpace(bankConfig.Sample)) {
                bank.Sample = bankConfig.Sample;
            }
            if (!string.IsNullOrWhiteSpace(bankConfig.DefaultPhonemizer)) {
                bank.DefaultPhonemizer = bankConfig.DefaultPhonemizer;
            }
            if (bankConfig.Subbanks != null && bankConfig.Subbanks.Length > 0) {
                bank.Subbanks.Clear();
                foreach (var subbank in bankConfig.Subbanks) {
                    subbank.Color ??= string.Empty;
                    subbank.Prefix ??= string.Empty;
                    subbank.Suffix ??= string.Empty;
                    subbank.ToneRanges ??= Array.Empty<string>();
                }
                bank.Subbanks.AddRange(bankConfig.Subbanks);
            }
            if (bank.SingerType is USingerType.Classic && bankConfig.UseFilenameAsAlias != null) {
                bank.UseFilenameAsAlias = bankConfig.UseFilenameAsAlias;
            }
        }

        public static void LoadSubbanks(Voicebank voicebank) {
            if (voicebank.Subbanks.Count == 0) {
                LoadPrefixMap(voicebank);
            }
            if (voicebank.Subbanks.Count == 0) {
                voicebank.Subbanks.Add(new Subbank() {
                    ToneRanges = new string[0],
                });
            }
        }

        public static void LoadPrefixMap(Voicebank voicebank) {
            var dir = Path.GetDirectoryName(voicebank.File);
            var filePath = Path.Combine(dir, "prefix.map");
            if (FileSystemSafety.IsReadableLocalFile(filePath)) {
                LoadMap(voicebank, filePath, string.Empty);
            }

            // Append.map for presamp
            var mapDir = Path.Combine(dir, "prefix");
            if (Directory.Exists(mapDir)) {
                var maps = Directory.EnumerateFiles(mapDir, "*.map", new EnumerationOptions { IgnoreInaccessible = true });
                foreach (string mapPath in maps) {
                    if (FileSystemSafety.IsReadableLocalFile(mapPath)) {
                        LoadMap(voicebank, mapPath, Path.GetFileNameWithoutExtension(mapPath));
                    }
                }
            }
        }
        public static void LoadMap(Voicebank voicebank, string filePath, string color) {
            try {
                using (var stream = File.OpenRead(filePath)) {
                    var map = ParsePrefixMap(stream, voicebank.TextFileEncoding);
                    foreach (var kv in map) {
                        var subbank = new Subbank() {
                            Color = color,
                            Prefix = kv.Key.Item1,
                            Suffix = color + kv.Key.Item2,
                        };
                        var toneRanges = new List<string>();
                        int? rangeStart = null;
                        int? rangeEnd = null;
                        for (int i = 24; i <= 108; i++) {
                            if (kv.Value.Contains(i) && i < 108) {
                                if (rangeStart == null) {
                                    rangeStart = i;
                                } else {
                                    rangeEnd = i;
                                }
                            } else if (rangeStart != null) {
                                if (rangeEnd != null) {
                                    toneRanges.Add($"{MusicMath.GetToneName(rangeStart.Value)}-{MusicMath.GetToneName(rangeEnd.Value)}");
                                } else {
                                    toneRanges.Add($"{MusicMath.GetToneName(rangeStart.Value)}");
                                }
                                rangeStart = null;
                                rangeEnd = null;
                            }
                        }
                        subbank.ToneRanges = toneRanges.ToArray();
                        voicebank.Subbanks.Add(subbank);
                    }
                }
            } catch (Exception e) {
                Log.Error(e, $"Failed to load {filePath}");
            }

        }
        public static Dictionary<Tuple<string, string>, SortedSet<int>> ParsePrefixMap(Stream stream, Encoding encoding) {
            using (var reader = new StreamReader(stream, encoding)) {
                var result = new Dictionary<Tuple<string, string>, SortedSet<int>>();
                while (!reader.EndOfStream) {
                    var s = reader.ReadLine().Split('\t');
                    if (s.Length == 3) {
                        int tone = MusicMath.NameToTone(s[0]);
                        var key = Tuple.Create(s[1], s[2]);
                        if (!result.TryGetValue(key, out var tones)) {
                            tones = new SortedSet<int>();
                            result[key] = tones;
                        }
                        tones.Add(tone);
                    }
                }
                return result;
            }
        }

        public static void LoadOtoSets(Voicebank voicebank, string dirPath) {
            var otoFile = Path.Combine(dirPath, kOtoIni);
            if (FileSystemSafety.IsReadableLocalFile(otoFile)) {
                var otoSet = ParseOtoSet(otoFile, voicebank.TextFileEncoding, voicebank.UseFilenameAsAlias);
                if (otoSet != null) {
                    var voicebankDir = Path.GetDirectoryName(voicebank.File);
                    otoSet.Name = Path.GetRelativePath(voicebankDir, dirPath);
                    if (otoSet.Name == ".") {
                        otoSet.Name = string.Empty;
                    }
                    voicebank.OtoSets.Add(otoSet);
                }
            }
            var dirs = Directory.GetDirectories(dirPath);
            foreach (var dir in dirs) {
                LoadOtoSets(voicebank, dir);
            }
        }

        public static OtoSet ParseOtoSet(string filePath, Encoding encoding, bool? useFilenameAsAlias) {
            try {
                var otoDeclaredEncoding = GetOtoDeclaredEncoding(filePath);
                if (otoDeclaredEncoding != null) {
                    encoding = otoDeclaredEncoding;
                }
                using (var stream = File.OpenRead(filePath)) {
                    var otoSet = ParseOtoSet(stream, filePath, encoding);
                    if (!IsTest) {
                        CheckWavExist(otoSet);
                    }
                    AddAliasForMissingFiles(otoSet);
                    if (useFilenameAsAlias == true) {
                        AddFilenameAlias(otoSet);
                    }
                    return otoSet;
                }
            } catch (Exception e) {
                Log.Error(e, $"Failed to load {filePath}");
            }
            return null;
        }

        // Oto.ini can declare its own encoding at the beginning of the file with #Charset:
        static Encoding? GetOtoDeclaredEncoding(string filePath) {
            using (var reader = new StreamReader(filePath, Encoding.GetEncoding("shift_jis"))) {
                for (var i = 0; i < 10; i++) {
                    var line = reader.ReadLine();
                    if (line == null) {
                        break;
                    }
                    line = line.Trim();
                    if (line.StartsWith("#Charset:")) {
                        string charset = line.Replace("#Charset:", "").Trim();
                        if (!string.IsNullOrEmpty(charset)) {
                            return ResolveTextEncoding(charset);
                        }
                    }
                }
            }
            return null;
        }

        public static OtoSet ParseOtoSet(Stream stream, string filePath, Encoding encoding) {
            OtoSet otoSet;
            using (var reader = new StreamReader(stream, encoding)) {
                var trace = new FileTrace { file = filePath, lineNumber = 0 };
                otoSet = new OtoSet() {
                    File = filePath,
                };
                while (!reader.EndOfStream) {
                    var line = reader.ReadLine().Trim();
                    trace.line = line;
                    try {
                        Oto oto = ParseOto(line, trace);
                        if (oto != null) {
                            otoSet.Otos.Add(oto);
                        }
                        if (!string.IsNullOrEmpty(oto.Error)) {
                            Log.Error($"Failed to parse\n{oto.Error}");
                        }
                    } catch (Exception e) {
                        Log.Error(e, $"Failed to parse\n{trace}");
                    }
                    trace.line = null;
                    trace.lineNumber++;
                }
            }
            return otoSet;
        }

        static void AddAliasForMissingFiles(OtoSet otoSet) {
            // Use filename as alias if not in oto.
            var knownFiles = otoSet.Otos.Where(oto => oto.IsValid).Select(oto => oto.Wav).ToHashSet();
            var dir = Path.GetDirectoryName(otoSet.File);
            foreach (var wav in Directory.EnumerateFiles(dir, "*.wav", SearchOption.TopDirectoryOnly)) {
                var file = Path.GetFileName(wav);
                if (!knownFiles.Contains(file)) {
                    var oto = new Oto {
                        Alias = Path.GetFileNameWithoutExtension(file),
                        Wav = file,
                        FileTrace = null,
                    };
                    oto.Phonetic = oto.Alias;
                    otoSet.Otos.Add(oto);
                }
            }
        }

        static void CheckWavExist(OtoSet otoSet) {
            var wavGroups = otoSet.Otos.Where(oto => oto.IsValid).GroupBy(oto => oto.Wav);
            var dir = Path.GetDirectoryName(otoSet.File);
            var NFDFiles = Directory.GetFiles(dir, "*.wav")
                .Select(file => Path.GetFileName(file))
                .Where(file => !file.IsNormalized())
                .ToDictionary(file => file.Normalize());

            int missingCount = 0;
            string lastMissingSample = null;
            foreach (var group in wavGroups) {
                if (string.IsNullOrEmpty(group.Key) || group.Key == ".wav") {
                    foreach (Oto oto in group) {
                        oto.IsValid = false;
                    }
                    continue;
                }
                string path = Path.Combine(dir, group.Key);
                if (!File.Exists(path)) {
                    if (NFDFiles.TryGetValue(group.Key.Normalize(), out string NFDFile)) {
                        foreach (var oto in group) {
                            oto.Wav = NFDFile;
                        }
                    } else {
                        missingCount++;
                        if (missingCount <= 3) {
                            Log.Warning($"Sound file missing. {path}");
                        } else {
                            lastMissingSample = path;
                        }
                        foreach (Oto oto in group) {
                            if (string.IsNullOrEmpty(oto.Error)) {
                                oto.Error = $"Sound file missing. {path}";
                            }
                            oto.IsValid = false;
                        }
                    }
                }
            }
            if (missingCount > 3) {
                Log.Warning($"Sound file missing in {dir}: {missingCount} total missing files (e.g. {lastMissingSample})");
            }
        }

        static void AddFilenameAlias(OtoSet otoSet) {
            // Use filename as alias.
            var files = otoSet.Otos.Where(oto => oto.IsValid).Select(oto => oto.Wav).Distinct().ToList();
            foreach (var wav in files) {
                string filename = Path.GetFileNameWithoutExtension(wav);
                if (!otoSet.Otos.Any(oto => oto.Alias == filename)) {
                    var reference = otoSet.Otos.OrderBy(oto => oto.Offset).First(oto => oto.Wav == wav);
                    var oto = new Oto {
                        Alias = filename,
                        Phonetic = filename,
                        Wav = wav,
                        Offset = reference.Offset,
                        Consonant = reference.Consonant,
                        Cutoff = reference.Cutoff,
                        Preutter = reference.Preutter,
                        Overlap = reference.Overlap,
                        IsValid = true,
                        Error = reference.Error,
                        FileTrace = reference.FileTrace
                    };
                    otoSet.Otos.Add(oto);
                }
            }
        }

        static Oto ParseOto(string line, FileTrace trace) {
            const string format = "<wav>=<alias>,<offset>,<consonant>,<cutoff>,<preutter>,<overlap>";
            var oto = new Oto {
                FileTrace = new FileTrace(trace),
            };
            if (string.IsNullOrWhiteSpace(line)) {
                return oto;
            }
            var parts = line.Split('=');
            if (parts.Length < 2) {
                oto.Error = $"Line does not match format {format}.";
                return oto;
            }
            oto.Wav = parts[0].Trim();
            parts = parts[1].Split(',');
            oto.Alias = parts.ElementAtOrDefault(0);
            if (string.IsNullOrEmpty(oto.Alias)) {
                oto.Alias = RemoveExtension(oto.Wav);
            }
            oto.Phonetic = oto.Alias;
            if (!ParseDouble(parts.ElementAtOrDefault(1), out oto.Offset)) {
                oto.Error = $"{trace}\nFailed to parse offset. Format is {format}.";
                return oto;
            }
            if (!ParseDouble(parts.ElementAtOrDefault(2), out oto.Consonant)) {
                oto.Error = $"{trace}\nFailed to parse consonant. Format is {format}.";
                return oto;
            }
            if (!ParseDouble(parts.ElementAtOrDefault(3), out oto.Cutoff)) {
                oto.Error = $"{trace}\nFailed to parse cutoff. Format is {format}.";
                return oto;
            }
            if (!ParseDouble(parts.ElementAtOrDefault(4), out oto.Preutter)) {
                oto.Error = $"{trace}\nFailed to parse preutter. Format is {format}.";
                return oto;
            }
            if (!ParseDouble(parts.ElementAtOrDefault(5), out oto.Overlap)) {
                oto.Error = $"{trace}\nFailed to parse overlap. Format is {format}.";
                return oto;
            }
            oto.IsValid = true;
            return oto;
        }

        static bool ParseDouble(string s, out double value) {
            if (string.IsNullOrEmpty(s)) {
                value = 0;
                return true;
            }
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public static void WriteOtoSets(Voicebank voicebank) {
            foreach (var otoSet in voicebank.OtoSets) {
                if (!string.IsNullOrEmpty(otoSet.File) && File.Exists(otoSet.File)) {
                    try {
                        File.Copy(otoSet.File, otoSet.File + ".bak", overwrite: true);
                    } catch (Exception ex) {
                        Log.Warning(ex, $"Failed to create oto backup for {otoSet.File}");
                    }
                }
                using (var stream = File.Open(otoSet.File, FileMode.Create, FileAccess.Write)) {
                    WriteOtoSet(otoSet, stream, voicebank.TextFileEncoding);
                }
                Log.Information($"Write oto set {otoSet.Name} (backup saved to .bak)");
            }
        }

        public static void WriteOtoSet(OtoSet otoSet, Stream stream, Encoding encoding) {
            using (var writer = new StreamWriter(stream, encoding)) {
                foreach (var oto in otoSet.Otos) {
                    if (!oto.IsValid && (oto.FileTrace != null)) {
                        writer.Write(oto.FileTrace.line);
                        writer.Write('\n');
                        continue;
                    }
                    writer.Write(oto.Wav);
                    writer.Write('=');
                    writer.Write(oto.Alias);
                    writer.Write(',');
                    if (oto.Offset != 0) {
                        writer.Write(oto.Offset);
                    }
                    writer.Write(',');
                    if (oto.Consonant != 0) {
                        writer.Write(oto.Consonant);
                    }
                    writer.Write(',');
                    if (oto.Cutoff != 0) {
                        writer.Write(oto.Cutoff);
                    }
                    writer.Write(',');
                    if (oto.Preutter != 0) {
                        writer.Write(oto.Preutter);
                    }
                    writer.Write(',');
                    if (oto.Overlap != 0) {
                        writer.Write(oto.Overlap);
                    }
                    writer.Write('\n');
                }
                writer.Flush();
            }
        }

        static string RemoveExtension(string filePath) {
            var ext = Path.GetExtension(filePath);
            if (!string.IsNullOrEmpty(ext)) {
                return filePath.Substring(0, filePath.Length - ext.Length);
            } else {
                return filePath;
            }
        }
    }
}
