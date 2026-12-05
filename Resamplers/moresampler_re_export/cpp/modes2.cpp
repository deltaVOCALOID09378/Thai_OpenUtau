#include "modes.hpp"
#include "flags.hpp"

#include <cctype>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>

#ifdef _WIN32
#include <windows.h>
#include <shlwapi.h>
#pragma comment(lib, "shlwapi.lib")
#endif

namespace moresampler {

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

// Reconstructed from 0x004049e0
RunMode detect_mode(int argc, char* argv[]) {
    if (argc <= 1) return RunMode::UsageError;
    if (argc == 2) {
        return is_directory(argv[1]) ? RunMode::OtoGeneration : RunMode::AnalyzeSingle;
    }

    bool has_at_in_arg4 = (argc > 4 && std::strchr(argv[4], '@') != nullptr);
    bool output_is_nul  = (argc > 2 && std::strcmp(argv[2], "nul") == 0);
    bool arg3_is_digit  = (argc > 3 && std::isdigit(static_cast<unsigned char>(argv[3][0])) != 0);

    if (output_is_nul || !arg3_is_digit || has_at_in_arg4) {
        return RunMode::Resampler;
    }
    return RunMode::Wavtool;
}

// 0x00419760: UTAU Resampler CLI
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

    // TODO: Connect LLSM/LMIX synthesis & desc.mrq cache pipeline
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