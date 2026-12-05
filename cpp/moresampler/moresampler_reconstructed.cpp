// ============================================================================
// Moresampler 0.8.2 - Reconstructed Architecture & CLI/Config/Flag Reference
// Binary: moresampler.exe (PE32 x86, MinGW-w64 GCC 6.2.1)
// Original Author: Kanru Hua (2015-2017)
// Reconstructed from static disassembly (0x00401000 - 0x0049e8a8)
// ============================================================================

#include <cctype>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fstream>
#include <iostream>
#include <map>
#include <sstream>
#include <string>
#include <vector>

#ifdef _WIN32
#include <windows.h>
#include <shlwapi.h>
#pragma comment(lib, "shlwapi.lib")
#endif

namespace moresampler {

constexpr int VERSION_MAJOR = 0;
constexpr int VERSION_MINOR = 8;
constexpr int VERSION_PATCH = 2;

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
    std::string dump_log_file = "off";
    bool multithread_synthesis = true;
    bool auto_update_llsm_mrq = true;

    // Synthesis
    bool synthesis_loudness_preservation = false;
    std::string synthesis_duration_extension_method = "auto"; // "auto", "stretch", etc.
    bool synthesis_utau_style_normalization = false;

    // Analysis & F0
    std::string load_frq = "auto"; // "auto", "on", "off"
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
    size_t start = s.find_first_not_of(" \t\r\n");
    if (start == std::string::npos) return "";
    size_t end = s.find_last_not_of(" \t\r\n");
    return s.substr(start, end - start + 1);
}

static bool parse_bool(const std::string& v) {
    return (v == "on" || v == "true" || v == "1" || v == "yes");
}

// Reconstructed from load_config (0x00406c70)
MoreConfig load_config(const std::string& exe_dir) {
    MoreConfig cfg;
    std::string path = exe_dir.empty() ? "moreconfig.txt" : (exe_dir + "/moreconfig.txt");
    std::ifstream file(path);
    if (!file.is_open()) {
        std::cerr << "load_config: configuration file not found.\n";
        return cfg;
    }

    std::string line;
    while (std::getline(file, line)) {
        line = trim(line);
        if (line.empty() || line[0] == '#' || line[0] == ';') continue;

        size_t sep = line.find_first_of(" \t=");
        if (sep == std::string::npos) continue;

        std::string key = trim(line.substr(0, sep));
        std::string val = trim(line.substr(sep + 1));
        if (!val.empty() && val[0] == '=') val = trim(val.substr(1));

        if (key == "output-sampling-rate") cfg.output_sampling_rate = std::atoi(val.c_str());
        else if (key == "output-bit-depth") cfg.output_bit_depth = std::atoi(val.c_str());
        else if (key == "resampler-compatibility") cfg.resampler_compatibility = val;
        else if (key == "dump-log-file") cfg.dump_log_file = val;
        else if (key == "multithread-synthesis") cfg.multithread_synthesis = parse_bool(val);
        else if (key == "auto-update-llsm-mrq") cfg.auto_update_llsm_mrq = parse_bool(val);
        else if (key == "synthesis-loudness-preservation") cfg.synthesis_loudness_preservation = parse_bool(val);
        else if (key == "synthesis-duration-extension-method") cfg.synthesis_duration_extension_method = val;
        else if (key == "synthesis-utau-style-normalization") cfg.synthesis_utau_style_normalization = parse_bool(val);
        else if (key == "load-frq") cfg.load_frq = val;
        else if (key == "analysis-noise-reduction") cfg.analysis_noise_reduction = parse_bool(val);
        else if (key == "analysis-anti-distortion") cfg.analysis_anti_distortion = parse_bool(val);
        else if (key == "analysis-suppress-subharmonics") cfg.analysis_suppress_subharmonics = parse_bool(val);
        else if (key == "analysis-biased-f0-estimation") cfg.analysis_biased_f0_estimation = parse_bool(val);
        else if (key == "analysis-f0-range-from-path") cfg.analysis_f0_range_from_path = parse_bool(val);
        else if (key == "analysis-f0-min") cfg.analysis_f0_min = std::atof(val.c_str());
        else if (key == "analysis-f0-max") cfg.analysis_f0_max = std::atof(val.c_str());
        else if (key == "analysis-llsm-max-voiced-frequency") cfg.analysis_llsm_max_voiced_frequency = std::atof(val.c_str());
        else if (key == "analysis-llsm-max-noise-frequency") cfg.analysis_llsm_max_noise_frequency = std::atof(val.c_str());
        else if (key == "analysis-llsm-mbn-band0") cfg.analysis_llsm_mbn_band0 = std::atof(val.c_str());
        else if (key == "analysis-llsm-mbn-band1") cfg.analysis_llsm_mbn_band1 = std::atof(val.c_str());
        else if (key == "analysis-llsm-mbn-band2") cfg.analysis_llsm_mbn_band2 = std::atof(val.c_str());
        else if (key == "analysis-llsm-max-num-harmonics") cfg.analysis_llsm_max_num_harmonics = std::atoi(val.c_str());
        else if (key == "analysis-llsm-energy-envelope-num-harmonics") cfg.analysis_llsm_energy_envelope_num_harmonics = std::atoi(val.c_str());
        else if (key.rfind("meta-flag-", 0) == 0) {
            int idx = std::atoi(key.substr(10).c_str());
            cfg.meta_flags[idx] = val;
        }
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

FlagSet parse_flags(const std::string& raw_flags, const MoreConfig& cfg) {
    FlagSet fs;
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
            while (j < raw_flags.size() && std::isdigit(static_cast<unsigned char>(raw_flags[j]))) ++j;
            int meta_id = std::atoi(raw_flags.substr(i + 1, j - (i + 1)).c_str());
            auto it = cfg.meta_flags.find(meta_id);
            if (it != cfg.meta_flags.end()) {
                FlagSet sub = parse_flags(it->second, cfg);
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
            std::string two = raw_flags.substr(i, 2);
            for (int k = 8; k < FLAG_COUNT; ++k) {
                if (two == FLAG_NAMES[k]) {
                    matched_idx = k;
                    name_len = 2;
                    break;
                }
            }
        }
        // Try 1-char flags
        if (matched_idx == -1) {
            std::string one = raw_flags.substr(i, 1);
            for (int k = 0; k < 8; ++k) {
                if (one == FLAG_NAMES[k]) {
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
        // Parse optional signed float value
        char* end_ptr = nullptr;
        float val = std::strtof(raw_flags.c_str() + i, &end_ptr);
        if (end_ptr != raw_flags.c_str() + i) {
            fs.values[matched_idx] = val;
            i = static_cast<size_t>(end_ptr - raw_flags.c_str());
        } else {
            fs.values[matched_idx] = 0.0f;
        }
        fs.masks[matched_idx] = 1;
    }
    return fs;
}

// ----------------------------------------------------------------------------
// 4. Mode Dispatcher (Reconstructed from 0x004049e0)
// ----------------------------------------------------------------------------
static bool is_directory(const char* path) {
#ifdef _WIN32
    int len = MultiByteToWideChar(CP_UTF8, 0, path, -1, nullptr, 0);
    std::wstring wpath(len, L'\0');
    MultiByteToWideChar(CP_UTF8, 0, path, -1, &wpath[0], len);
    return PathIsDirectoryW(wpath.c_str()) != FALSE;
#else
    (void)path;
    return false;
#endif
}

RunMode detect_mode(int argc, char* argv[]) {
    if (argc <= 1) return RunMode::UsageError;
    if (argc == 2) {
        return is_directory(argv[1]) ? RunMode::OtoGeneration : RunMode::AnalyzeSingle;
    }

    // Check argv[4] for '@' (e.g. "C4" or "!120" / "@120")
    bool has_at_in_arg4 = (argc > 4 && std::strchr(argv[4], '@') != nullptr);
    bool output_is_nul  = (argc > 2 && std::strcmp(argv[2], "nul") == 0);
    bool arg3_is_digit  = (argc > 3 && std::isdigit(static_cast<unsigned char>(argv[3][0])) != 0);

    if (output_is_nul || !arg3_is_digit || has_at_in_arg4) {
        return RunMode::Resampler;
    }
    return RunMode::Wavtool;
}

// ----------------------------------------------------------------------------
// 5. Execution Subsystems (CLI Entrypoints & DSP Pipeline Hooks)
// ----------------------------------------------------------------------------

// 0x00419760: UTAU Resampler CLI
// Args: <in_wav> <out_wav> <pitch> <velocity> [flags] [offset] [length] [consonant] [cutoff] [volume] [modulation] [tempo] [pitchbend]
int main_resampler(int argc, char* argv[], const MoreConfig& cfg) {
    const char* input_wav  = argc > 1 ? argv[1] : "";
    const char* output_wav = argc > 2 ? argv[2] : "";
    const char* pitch_str  = argc > 3 ? argv[3] : "C4";
    double velocity        = argc > 4 ? std::atof(argv[4]) : 100.0;
    std::string flags_str  = argc > 5 ? argv[5] : "";
    double offset_ms       = argc > 6 ? std::atof(argv[6]) : 0.0;
    double length_req_ms   = argc > 7 ? std::atof(argv[7]) : 0.0;
    double fixed_len_ms    = argc > 8 ? std::atof(argv[8]) : 0.0;
    double end_blank_ms    = argc > 9 ? std::atof(argv[9]) : 0.0;
    double volume          = argc > 10 ? std::atof(argv[10]) : 100.0;
    double modulation      = argc > 11 ? std::atof(argv[11]) : 0.0;
    const char* tempo_str  = argc > 12 ? argv[12] : "!120";
    const char* pb_str     = argc > 13 ? argv[13] : "";

    FlagSet flags = parse_flags(flags_str, cfg);

    std::printf("main_resampler: input & output: %s, %s\n", input_wav, output_wav);
    std::printf("pitch percent: %s, velocity: %f\n", pitch_str, velocity);
    std::printf("flags: %s\n", flags_str.c_str());
    std::printf("offset: %f, length require: %f, fixed length: %f, end blank: %f\n",
                offset_ms, length_req_ms, fixed_len_ms, end_blank_ms);
    std::printf("volume: %f\n", volume);
    std::printf("modulation: %f, bpm: %s, pitchbend_len: %zu\n",
                modulation, tempo_str, std::strlen(pb_str));

    // TODO: Connect DSP backend:
    // 1. lmix_from_file() -> check .llsm / desc.mrq (LockFileEx) / .frq
    // 2. If missing/stale -> f0_from_wave() + lmix_from_wave() (lv0/lv1 LLSM)
    // 3. If output_wav == "nul" -> analysis-only session completed
    // 4. modify_lmix_data() -> apply pitch, A, b, M* flags
    // 5. normalize_lmix_data() -> lv0 LLSM synthesis -> write WAV or .llsm.tmp LMIX pack
    (void)flags;
    return 0;
}

// 0x00419fb0: UTAU Wavtool CLI (Modes 1..5: standard, presamp, chain, index.csv)
int main_wavtool(int argc, char* argv[], const MoreConfig& cfg) {
    (void)cfg;
    std::puts("main_wavtool: wavtool mode entered.");
    const char* output_wav = argc > 1 ? argv[1] : "output.wav";
    const char* input_wav  = argc > 2 ? argv[2] : "";
    double offset   = argc > 3 ? std::atof(argv[3]) : 0.0;
    double length   = argc > 4 ? std::atof(argv[4]) : 0.0;
    double overlap  = argc > 11 ? std::atof(argv[11]) : 0.0;

    std::printf("main_wavtool: output & input: %s, %s\n", output_wav, input_wav);
    std::printf("offset: %f, length: %f, overlap: %f\n", offset, length, overlap);
    // TODO: Parse p1..p5, v1..v5 envelope points and concatenate LMIX/WAV segments
    return 0;
}

// 0x0041b2d0: Automatic oto.ini Generator (HMM/GMM Forced Alignment)
int main_oto_gen(const char* target_dir, const MoreConfig& cfg) {
    (void)cfg;
    std::puts("=== Moresampler oto.ini Generation Mode ===");
    std::printf("Target directory: %s\n", target_dir);
    // TODO: Scan >= 15 .wav files, load Lua 5.3.3 config, run lrh_model_init() GMM/HMM alignment
    return 0;
}

// 0x0041ace0: Single-file .wav -> .llsm pre-analysis
int main_analyze_single(const char* wav_path, const MoreConfig& cfg) {
    (void)cfg;
    std::printf("Analyzing single file: %s\n", wav_path);
    return 0;
}

} // namespace moresampler

// ----------------------------------------------------------------------------
// 6. Entrypoint (Reconstructed from main @ 0x0049bf10)
// ----------------------------------------------------------------------------
int main(int argc, char* argv[]) {
    std::printf("Moresampler %d.%d.%d - More than a resampler.\n",
                moresampler::VERSION_MAJOR,
                moresampler::VERSION_MINOR,
                moresampler::VERSION_PATCH);
    std::puts("Copyright Kanru Hua, 2015-2017. All rights reserved.");

    moresampler::MoreConfig cfg = moresampler::load_config("");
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