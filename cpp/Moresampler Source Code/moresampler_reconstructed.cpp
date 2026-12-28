// ============================================================================
// Moresampler 0.8.2 - Reconstructed Architecture & CLI/Config/Flag Reference
// Binary: moresampler.exe (PE32 x86, MinGW-w64 GCC 6.2.1)
// Original Author: Kanru Hua (2015-2017)
// Reconstructed from static disassembly (0x00401000 - 0x0049e8a8)
// Hardened & Bug-Fixed by DELTA SYNTH & Gemini AI (03/12/2026)
// ============================================================================

#include <algorithm>
#include <cctype>
#include <climits>
#include <clocale>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fstream>
#include <iostream>
#include <map>
#include <set>
#include <sstream>
#include <string>
#include <vector>

#ifdef _WIN32
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <shlwapi.h>
#pragma comment(lib, "shlwapi.lib")
#else
#include <sys/stat.h>
#endif

namespace moresampler {

constexpr int VERSION_MAJOR = 0;
constexpr int VERSION_MINOR = 8;
constexpr int VERSION_PATCH = 2;
constexpr int MAX_META_FLAG_DEPTH = 16;

// ----------------------------------------------------------------------------
// 1. Mode Enumeration (Matches return values of 0x004049e0)
// ----------------------------------------------------------------------------
enum class RunMode : int {
    AnalyzeSingle   = 0x0,  // 0x0041ace0: Single .wav -> .llsm pre-analysis
    Resampler       = 0xA,  // 0x00419760: main_resampler
    Wavtool         = 0xB,  // 0x00419fb0: main_wavtool
    OtoGeneration   = 0xC,  // 0x0041b2d0: oto.ini generation mode
    UsageError      = 0xD   // Default: print host software notice
};

// ----------------------------------------------------------------------------
// 2. Configuration Struct (Keys extracted from load_config @ 0x00406c70)
// ----------------------------------------------------------------------------
struct MoreConfig {
    // Output & General
    int output_sampling_rate = 44100;
    int output_bit_depth = 16;
    std::string resampler_compatibility = "off";
    std::string dump_log_file = "off";          // "off", "on", "full"
    bool multithread_synthesis = true;
    bool auto_update_llsm_mrq = true;

    // Synthesis
    bool synthesis_loudness_preservation = false;
    std::string synthesis_duration_extension_method = "auto"; // "auto", "stretch"
    bool synthesis_utau_style_normalization = false;

    // Analysis & F0
    std::string load_frq = "auto";              // "auto", "on", "off", "strict"
    bool analysis_noise_reduction = false;
    bool analysis_anti_distortion = false;
    bool analysis_suppress_subharmonics = false;
    bool analysis_biased_f0_estimation = false;
    bool analysis_f0_range_from_path = true;
    double analysis_f0_min = 60.0;
    double analysis_f0_max = 1200.0;

    // LLSM Parameters
    double analysis_llsm_max_voiced_frequency = 12000.0;
    double analysis_llsm_max_noise_frequency = 16000.0;
    double analysis_llsm_mbn_band0 = 0.0;
    double analysis_llsm_mbn_band1 = 0.0;
    double analysis_llsm_mbn_band2 = 0.0;
    int analysis_llsm_max_num_harmonics = 80;
    int analysis_llsm_energy_envelope_num_harmonics = 8;

    // Meta-flags: meta-flag-<n> -> flag string expansion
    std::map<int, std::string> meta_flags;
};

static std::string trim(const std::string& s) {
    size_t start = 0;
    while (start < s.size() && std::isspace(static_cast<unsigned char>(s[start]))) {
        ++start;
    }
    if (start >= s.size()) {
        return "";
    }
    size_t end = s.size();
    while (end > start && std::isspace(static_cast<unsigned char>(s[end - 1]))) {
        --end;
    }
    return s.substr(start, end - start);
}

static std::string to_lower_ascii(std::string s) {
    for (char& ch : s) {
        ch = static_cast<char>(std::tolower(static_cast<unsigned char>(ch)));
    }
    return s;
}

static bool equals_ignore_case(const char* a, const char* b) {
    if (!a || !b) {
        return false;
    }
    while (*a && *b) {
        if (std::tolower(static_cast<unsigned char>(*a)) !=
            std::tolower(static_cast<unsigned char>(*b))) {
            return false;
        }
        ++a;
        ++b;
    }
    return *a == '\0' && *b == '\0';
}

static bool parse_bool(const std::string& v) {
    std::string lower = to_lower_ascii(trim(v));
    return (lower == "on" || lower == "true" || lower == "1" || lower == "yes");
}

static bool safe_parse_int(const std::string& s, int& out_val) {
    if (s.empty()) {
        return false;
    }
    char* end_ptr = nullptr;
    long parsed = std::strtol(s.c_str(), &end_ptr, 10);
    if (end_ptr == s.c_str() || *trim(end_ptr).c_str() != '\0') {
        return false;
    }
    if (parsed < INT_MIN || parsed > INT_MAX) {
        return false;
    }
    out_val = static_cast<int>(parsed);
    return true;
}

static bool safe_parse_double(const std::string& s, double& out_val) {
    if (s.empty()) {
        return false;
    }
    char* end_ptr = nullptr;
    double parsed = std::strtod(s.c_str(), &end_ptr);
    if (end_ptr == s.c_str() || !std::isfinite(parsed)) {
        return false;
    }
    out_val = parsed;
    return true;
}

static std::string get_executable_dir(const char* argv0) {
#ifdef _WIN32
    wchar_t wbuf[MAX_PATH] = {0};
    DWORD len = GetModuleFileNameW(nullptr, wbuf, MAX_PATH);
    if (len > 0 && len < MAX_PATH) {
        int utf8_len = WideCharToMultiByte(CP_UTF8, 0, wbuf, static_cast<int>(len), nullptr, 0, nullptr, nullptr);
        if (utf8_len > 0) {
            std::string path(static_cast<size_t>(utf8_len), '\0');
            WideCharToMultiByte(CP_UTF8, 0, wbuf, static_cast<int>(len), &path[0], utf8_len, nullptr, nullptr);
            size_t pos = path.find_last_of("\\/");
            if (pos != std::string::npos) {
                return path.substr(0, pos);
            }
        }
    }
#endif
    if (argv0 && *argv0) {
        std::string path(argv0);
        size_t pos = path.find_last_of("\\/");
        if (pos != std::string::npos) {
            return path.substr(0, pos);
        }
    }
    return "";
}

// Reconstructed from load_config (0x00406c70)
MoreConfig load_config(const std::string& exe_dir) {
    MoreConfig cfg;
    std::string path = exe_dir.empty() ? "moreconfig.txt" : (exe_dir + "/moreconfig.txt");
    std::ifstream file(path);
    if (!file.is_open() && !exe_dir.empty()) {
        file.open("moreconfig.txt");
    }
    if (!file.is_open()) {
        return cfg;
    }

    std::string line;
    while (std::getline(file, line)) {
        line = trim(line);
        if (line.empty() || line[0] == '#' || line[0] == ';') {
            continue;
        }

        size_t sep = line.find_first_of(" \t=");
        if (sep == std::string::npos) {
            continue;
        }

        std::string key = to_lower_ascii(trim(line.substr(0, sep)));
        std::string val = trim(line.substr(sep + 1));
        if (!val.empty() && val[0] == '=') {
            val = trim(val.substr(1));
        }

        int iv = 0;
        double dv = 0.0;

        if (key == "output-sampling-rate" && safe_parse_int(val, iv)) {
            if (iv >= 8000 && iv <= 192000) cfg.output_sampling_rate = iv;
        } else if (key == "output-bit-depth" && safe_parse_int(val, iv)) {
            if (iv == 16 || iv == 24 || iv == 32) cfg.output_bit_depth = iv;
        } else if (key == "resampler-compatibility") {
            cfg.resampler_compatibility = to_lower_ascii(val);
        } else if (key == "dump-log-file") {
            cfg.dump_log_file = to_lower_ascii(val);
        } else if (key == "multithread-synthesis") {
            cfg.multithread_synthesis = parse_bool(val);
        } else if (key == "auto-update-llsm-mrq") {
            cfg.auto_update_llsm_mrq = parse_bool(val);
        } else if (key == "synthesis-loudness-preservation") {
            cfg.synthesis_loudness_preservation = parse_bool(val);
        } else if (key == "synthesis-duration-extension-method") {
            cfg.synthesis_duration_extension_method = to_lower_ascii(val);
        } else if (key == "synthesis-utau-style-normalization") {
            cfg.synthesis_utau_style_normalization = parse_bool(val);
        } else if (key == "load-frq") {
            cfg.load_frq = to_lower_ascii(val);
        } else if (key == "analysis-noise-reduction") {
            cfg.analysis_noise_reduction = parse_bool(val);
        } else if (key == "analysis-anti-distortion") {
            cfg.analysis_anti_distortion = parse_bool(val);
        } else if (key == "analysis-suppress-subharmonics") {
            cfg.analysis_suppress_subharmonics = parse_bool(val);
        } else if (key == "analysis-biased-f0-estimation") {
            cfg.analysis_biased_f0_estimation = parse_bool(val);
        } else if (key == "analysis-f0-range-from-path") {
            cfg.analysis_f0_range_from_path = parse_bool(val);
        } else if (key == "analysis-f0-min" && safe_parse_double(val, dv)) {
            if (dv > 10.0 && dv < 2000.0) cfg.analysis_f0_min = dv;
        } else if (key == "analysis-f0-max" && safe_parse_double(val, dv)) {
            if (dv > 20.0 && dv <= 4000.0) cfg.analysis_f0_max = dv;
        } else if (key == "analysis-llsm-max-voiced-frequency" && safe_parse_double(val, dv)) {
            if (dv > 100.0) cfg.analysis_llsm_max_voiced_frequency = dv;
        } else if (key == "analysis-llsm-max-noise-frequency" && safe_parse_double(val, dv)) {
            if (dv > 100.0) cfg.analysis_llsm_max_noise_frequency = dv;
        } else if (key == "analysis-llsm-mbn-band0" && safe_parse_double(val, dv)) {
            cfg.analysis_llsm_mbn_band0 = dv;
        } else if (key == "analysis-llsm-mbn-band1" && safe_parse_double(val, dv)) {
            cfg.analysis_llsm_mbn_band1 = dv;
        } else if (key == "analysis-llsm-mbn-band2" && safe_parse_double(val, dv)) {
            cfg.analysis_llsm_mbn_band2 = dv;
        } else if (key == "analysis-llsm-max-num-harmonics" && safe_parse_int(val, iv)) {
            if (iv > 0 && iv <= 512) cfg.analysis_llsm_max_num_harmonics = iv;
        } else if (key == "analysis-llsm-energy-envelope-num-harmonics" && safe_parse_int(val, iv)) {
            if (iv > 0 && iv <= 128) cfg.analysis_llsm_energy_envelope_num_harmonics = iv;
        } else if (key.rfind("meta-flag-", 0) == 0) {
            std::string idx_str = key.substr(10);
            int idx = 0;
            if (safe_parse_int(idx_str, idx) && idx >= 0) {
                cfg.meta_flags[idx] = val;
            } else {
                std::cerr << "Error: invalid meta flag number '" << idx_str << "'.\n";
            }
        }
    }

    if (cfg.analysis_f0_min >= cfg.analysis_f0_max) {
        cfg.analysis_f0_min = 60.0;
        cfg.analysis_f0_max = 1200.0;
    }
    return cfg;
}

// ----------------------------------------------------------------------------
// 3. Flag Parser (Reconstructed from 0x00403c50 & 0x00404067 - 0x004044e7)
//    Allocates 25 slots: float values[25] + int masks[25]
// ----------------------------------------------------------------------------
enum FlagIndex : int {
    FLAG_g = 0,   // Gender / Formant shift
    FLAG_t,       // Pitch shift (cents)
    FLAG_Y,       // Pitch/Vibrato/UTAU compat
    FLAG_e,       // Stretch / loop extension
    FLAG_b,       // Breathiness
    FLAG_A,       // Amplitude / Tremolo modulation
    FLAG_P,       // Peak compression
    FLAG_u,       // Unvoiced / Whisper
    FLAG_Mt,      // Tension
    FLAG_Mb,      // Breathiness (Moresampler)
    FLAG_Md,      // Dryness / Distortion
    FLAG_Mm,      // Mouth / Formant openness
    FLAG_Ms,      // Spectral sharpness
    FLAG_ME,      // Energy / Spectral tilt
    FLAG_Mo,      // Openness / Resonance
    FLAG_Mr,      // Roughness / Growl
    FLAG_MC,      // Consonant / Clarity boost
    FLAG_MG,      // Gender (Moresampler)
    FLAG_MD,      // Dynamic / Coarse stretch
    FLAG_Me,      // Envelope / Release
    FLAG_Mp,      // Pitch / Portamento smoothing
    FLAG__m,      // Internal: _m
    FLAG__f,      // Internal: _f
    FLAG__o,      // Internal: _o
    FLAG__s,      // Internal: _s
    FLAG_COUNT = 25
};

struct FlagSet {
    float values[FLAG_COUNT] = {0.0f};
    int masks[FLAG_COUNT] = {0};
};

static const char* FLAG_NAMES[FLAG_COUNT] = {
    "g", "t", "Y", "e", "b", "A", "P", "u",
    "Mt", "Mb", "Md", "Mm", "Ms", "ME", "Mo", "Mr", "MC", "MG", "MD", "Me", "Mp",
    "_m", "_f", "_o", "_s"
};

static bool is_numeric_start(const std::string& s, size_t pos) {
    if (pos >= s.size()) {
        return false;
    }
    unsigned char ch = static_cast<unsigned char>(s[pos]);
    if (std::isdigit(ch)) {
        return true;
    }
    if ((ch == '+' || ch == '-' || ch == '.') && pos + 1 < s.size()) {
        unsigned char next = static_cast<unsigned char>(s[pos + 1]);
        return std::isdigit(next) || (ch != '.' && next == '.');
    }
    return false;
}

static FlagSet parse_flags_internal(const std::string& raw_flags, const MoreConfig& cfg, std::set<int>& active_meta, int depth) {
    FlagSet fs;
    if (depth > MAX_META_FLAG_DEPTH) {
        std::cerr << "Error: meta flag recursion depth exceeded. Stopped.\n";
        return fs;
    }

    size_t i = 0;
    while (i < raw_flags.size()) {
        if (std::isspace(static_cast<unsigned char>(raw_flags[i]))) {
            ++i;
            continue;
        }

        // Check meta-flag M<digits>
        if (raw_flags[i] == 'M' && i + 1 < raw_flags.size() &&
            std::isdigit(static_cast<unsigned char>(raw_flags[i + 1]))) {
            size_t j = i + 1;
            while (j < raw_flags.size() && std::isdigit(static_cast<unsigned char>(raw_flags[j]))) {
                ++j;
            }
            int meta_id = 0;
            if (!safe_parse_int(raw_flags.substr(i + 1, j - (i + 1)), meta_id)) {
                std::cerr << "Error: invalid meta flag number '" << raw_flags.substr(i + 1, j - (i + 1)) << "'.\n";
                i = j;
                continue;
            }
            if (active_meta.count(meta_id)) {
                std::cerr << "Error: circular meta flag M" << meta_id << " detected. Skipped.\n";
                i = j;
                continue;
            }
            auto it = cfg.meta_flags.find(meta_id);
            if (it != cfg.meta_flags.end()) {
                active_meta.insert(meta_id);
                FlagSet sub = parse_flags_internal(it->second, cfg, active_meta, depth + 1);
                active_meta.erase(meta_id);
                for (int k = 0; k < FLAG_COUNT; ++k) {
                    if (sub.masks[k]) {
                        fs.values[k] = sub.values[k];
                        fs.masks[k] = 1;
                    }
                }
            } else {
                std::cerr << "Error: undefined meta flag M" << meta_id << ". Skipped.\n";
            }
            i = j;
            continue;
        }

        int matched_idx = -1;
        size_t name_len = 0;

        // Try 2-char flags first (M*, _*)
        if (i + 1 < raw_flags.size()) {
            for (int k = 8; k < FLAG_COUNT; ++k) {
                if (raw_flags[i] == FLAG_NAMES[k][0] && raw_flags[i + 1] == FLAG_NAMES[k][1]) {
                    matched_idx = k;
                    name_len = 2;
                    break;
                }
            }
        }
        // Try 1-char flags
        if (matched_idx == -1) {
            for (int k = 0; k < 8; ++k) {
                if (raw_flags[i] == FLAG_NAMES[k][0]) {
                    matched_idx = k;
                    name_len = 1;
                    break;
                }
            }
        }

        if (matched_idx == -1) {
            std::cerr << "Error: invalid flag sequence '" << raw_flags.substr(i) << "'.\n";
            break;
        }

        i += name_len;
        if (is_numeric_start(raw_flags, i)) {
            char* end_ptr = nullptr;
            float val = std::strtof(raw_flags.c_str() + i, &end_ptr);
            if (end_ptr != raw_flags.c_str() + i && std::isfinite(val)) {
                fs.values[matched_idx] = val;
                i = static_cast<size_t>(end_ptr - raw_flags.c_str());
            } else {
                fs.values[matched_idx] = 0.0f;
            }
        } else {
            fs.values[matched_idx] = 0.0f;
        }
        fs.masks[matched_idx] = 1;
    }
    return fs;
}

FlagSet parse_flags(const std::string& raw_flags, const MoreConfig& cfg) {
    std::set<int> active_meta;
    return parse_flags_internal(raw_flags, cfg, active_meta, 0);
}

// ----------------------------------------------------------------------------
// 4. Mode Dispatcher (Reconstructed from 0x004049e0)
// ----------------------------------------------------------------------------
static bool is_directory(const char* path) {
    if (!path || !*path) {
        return false;
    }
#ifdef _WIN32
    int len = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, path, -1, nullptr, 0);
    UINT cp = CP_UTF8;
    if (len <= 0) {
        cp = CP_ACP;
        len = MultiByteToWideChar(CP_ACP, 0, path, -1, nullptr, 0);
    }
    if (len <= 0) {
        return false;
    }
    std::wstring wpath(static_cast<size_t>(len), L'\0');
    if (MultiByteToWideChar(cp, 0, path, -1, &wpath[0], len) <= 0) {
        return false;
    }
    return PathIsDirectoryW(wpath.c_str()) != FALSE;
#else
    struct stat st;
    if (stat(path, &st) != 0) {
        return false;
    }
    return S_ISDIR(st.st_mode);
#endif
}

RunMode detect_mode(int argc, char* argv[]) {
    if (argc <= 1 || !argv || !argv[1] || !*argv[1]) {
        return RunMode::UsageError;
    }
    if (argc == 2) {
        return is_directory(argv[1]) ? RunMode::OtoGeneration : RunMode::AnalyzeSingle;
    }

    bool output_is_nul  = (argc > 2 && equals_ignore_case(argv[2], "nul"));
    if (output_is_nul) {
        return RunMode::Resampler;
    }

    // In UTAU wavtool, argv[4] is <len> which often uses ticks@bpm+delta (e.g. "480@120+0")
    // and argv[3] is numeric <stp> (e.g. "0", "100", "-25.5").
    // In UTAU resampler, argv[3] is a pitch name (e.g. "C4", "F#3").
    bool has_at_in_arg4 = (argc > 4 && argv[4] != nullptr && std::strchr(argv[4], '@') != nullptr);
    bool arg3_is_numeric = (argc > 3 && argv[3] != nullptr && is_numeric_start(argv[3], 0));

    if (has_at_in_arg4 || arg3_is_numeric) {
        return RunMode::Wavtool;
    }
    return RunMode::Resampler;
}

// ----------------------------------------------------------------------------
// 5. Execution Subsystems (CLI Entrypoints & DSP Pipeline Hooks)
// ----------------------------------------------------------------------------

// 0x00419760: UTAU Resampler CLI
// Args: <in_wav> <out_wav> <pitch> <velocity> [flags] [offset] [length] [consonant] [cutoff] [volume] [modulation] [tempo] [pitchbend]
int main_resampler(int argc, char* argv[], const MoreConfig& cfg) {
    const char* input_wav  = (argc > 1 && argv[1]) ? argv[1] : "";
    const char* output_wav = (argc > 2 && argv[2]) ? argv[2] : "";
    const char* pitch_str  = (argc > 3 && argv[3]) ? argv[3] : "C4";
    double velocity        = (argc > 4 && argv[4]) ? std::atof(argv[4]) : 100.0;
    std::string flags_str  = (argc > 5 && argv[5]) ? argv[5] : "";
    double offset_ms       = (argc > 6 && argv[6]) ? std::atof(argv[6]) : 0.0;
    double length_req_ms   = (argc > 7 && argv[7]) ? std::atof(argv[7]) : 0.0;
    double fixed_len_ms    = (argc > 8 && argv[8]) ? std::atof(argv[8]) : 0.0;
    double end_blank_ms    = (argc > 9 && argv[9]) ? std::atof(argv[9]) : 0.0;
    double volume          = (argc > 10 && argv[10]) ? std::atof(argv[10]) : 100.0;
    double modulation      = (argc > 11 && argv[11]) ? std::atof(argv[11]) : 0.0;
    const char* tempo_str  = (argc > 12 && argv[12]) ? argv[12] : "!120";
    const char* pb_str     = (argc > 13 && argv[13]) ? argv[13] : "";

    if (*input_wav == '\0' || *output_wav == '\0') {
        std::cerr << "Error: missing input or output wav path.\n";
        return 1;
    }

    FlagSet flags = parse_flags(flags_str, cfg);

    std::printf("main_resampler: input & output: %s, %s\n", input_wav, output_wav);
    std::printf("pitch percent: %s, velocity: %f\n", pitch_str, velocity);
    std::printf("flags: %s\n", flags_str.c_str());
    std::printf("offset: %f, length require: %f, fixed length: %f, end blank: %f\n",
                offset_ms, length_req_ms, fixed_len_ms, end_blank_ms);
    std::printf("volume: %f\n", volume);
    std::printf("modulation: %f, bpm: %s, pitchbend_len: %zu\n",
                modulation, tempo_str, std::strlen(pb_str));

    // DSP Backend Hook:
    // 1. lmix_from_file() -> check .llsm / desc.mrq (LockFileEx) / .frq
    // 2. If missing/stale -> f0_from_wave() + lmix_from_wave() (lv0/lv1 LLSM)
    // 3. If output_wav == "nul" -> analysis-only session completed
    // 4. modify_lmix_data() -> apply pitch, A, b, M* flags
    // 5. normalize_lmix_data() -> lv0 LLSM synthesis -> write WAV or .llsm.tmp LMIX pack
    (void)flags;
    return 0;
}

// 0x00419fb0: UTAU Wavtool CLI (Modes 1..5: standard, presamp, chain, index.csv)
// Standard UTAU args: <out_wav> <in_wav> <stp> <len> [p1 p2 p3 v1 v2 v3 overlap p4 p5 v4 v5]
int main_wavtool(int argc, char* argv[], const MoreConfig& cfg) {
    (void)cfg;
    std::puts("main_wavtool: wavtool mode entered.");
    const char* output_wav = (argc > 1 && argv[1]) ? argv[1] : "output.wav";
    const char* input_wav  = (argc > 2 && argv[2]) ? argv[2] : "";
    double offset   = (argc > 3 && argv[3]) ? std::atof(argv[3]) : 0.0;
    double length   = (argc > 4 && argv[4]) ? std::atof(argv[4]) : 0.0;
    double p1       = (argc > 5 && argv[5]) ? std::atof(argv[5]) : 0.0;
    double p2       = (argc > 6 && argv[6]) ? std::atof(argv[6]) : 5.0;
    double p3       = (argc > 7 && argv[7]) ? std::atof(argv[7]) : 35.0;
    double v1       = (argc > 8 && argv[8]) ? std::atof(argv[8]) : 0.0;
    double v2       = (argc > 9 && argv[9]) ? std::atof(argv[9]) : 100.0;
    double v3       = (argc > 10 && argv[10]) ? std::atof(argv[10]) : 100.0;
    double overlap  = (argc > 11 && argv[11]) ? std::atof(argv[11]) : 0.0;
    double p4       = (argc > 12 && argv[12]) ? std::atof(argv[12]) : 0.0;
    double p5       = (argc > 13 && argv[13]) ? std::atof(argv[13]) : 0.0;
    double v4       = (argc > 14 && argv[14]) ? std::atof(argv[14]) : 0.0;
    double v5       = (argc > 15 && argv[15]) ? std::atof(argv[15]) : 100.0;

    if (*input_wav == '\0') {
        std::cerr << "Error: missing input wav path for wavtool.\n";
        return 1;
    }

    std::printf("main_wavtool: output & input: %s, %s\n", output_wav, input_wav);
    std::printf("offset: %f, length: %f, overlap: %f\n", offset, length, overlap);
    std::printf("p1: %f, p2: %f, p3: %f, p4: %f, p5: %f\n", p1, p2, p3, p4, p5);
    std::printf("v1: %f, v2: %f, v3: %f, v4: %f, v5: %f\n", v1, v2, v3, v4, v5);
    return 0;
}

// 0x0041b2d0: Automatic oto.ini Generator (HMM/GMM Forced Alignment)
int main_oto_gen(const char* target_dir, const MoreConfig& cfg) {
    (void)cfg;
    if (!target_dir || !*target_dir) {
        std::cerr << "Error: target directory is empty.\n";
        return 1;
    }
    std::puts("=== Moresampler oto.ini Generation Mode ===");
    std::printf("Target directory: %s\n", target_dir);
    return 0;
}

// 0x0041ace0: Single-file .wav -> .llsm pre-analysis
int main_analyze_single(const char* wav_path, const MoreConfig& cfg) {
    (void)cfg;
    if (!wav_path || !*wav_path) {
        std::cerr << "Error: wav path is empty.\n";
        return 1;
    }
    std::printf("Analyzing single file: %s\n", wav_path);
    return 0;
}

} // namespace moresampler

// ----------------------------------------------------------------------------
// 6. Entrypoint (Reconstructed from main @ 0x0049bf10)
// ----------------------------------------------------------------------------
int main(int argc, char* argv[]) {
    std::setlocale(LC_NUMERIC, "C");

    std::printf("Moresampler %d.%d.%d - More than a resampler.\n",
                moresampler::VERSION_MAJOR,
                moresampler::VERSION_MINOR,
                moresampler::VERSION_PATCH);
    std::puts("Copyright Kanru Hua, 2015-2017. All rights reserved.");

    const std::string exe_dir = moresampler::get_executable_dir((argc > 0 && argv) ? argv[0] : nullptr);
    moresampler::MoreConfig cfg = moresampler::load_config(exe_dir);
    moresampler::RunMode mode = moresampler::detect_mode(argc, argv);

    switch (mode) {
        case moresampler::RunMode::AnalyzeSingle:
            return moresampler::main_analyze_single(argv[1], cfg);
        case moresampler::RunMode::Resampler:
            return moresampler::main_resampler(argc, argv, cfg);
        case moresampler::RunMode::Wavtool:
            return moresampler::main_wavtool(argc, argv, cfg);
        case moresampler::RunMode::OtoGeneration:
            return moresampler::main_oto_gen(argv[1], cfg);
        case moresampler::RunMode::UsageError:
        default:
            std::puts("Moresampler only works as a backend for UTAU. Please run Moresampler from the host software.");
            return 0;
    }
}