#pragma once

#include "config.hpp"

namespace moresampler {

// Matches return values of mode dispatcher @ 0x004049e0
enum class RunMode : int {
    AnalyzeSingle   = 0x0,  // 0x0041ace0: Single .wav -> .llsm pre-analysis
    Resampler       = 0xA,  // 0x00419760: main_resampler
    Wavtool         = 0xB,  // 0x00419fb0: main_wavtool
    OtoGeneration   = 0xC,  // 0x0041b2d0: oto.ini generation mode
    UsageError      = 0xD   // Default: print host software notice
};

RunMode detect_mode(int argc, char* argv[]);

int main_resampler(int argc, char* argv[], const MoreConfig& cfg);
int main_wavtool(int argc, char* argv[], const MoreConfig& cfg);
int main_oto_gen(const char* target_dir, const MoreConfig& cfg);
int main_analyze_single(const char* wav_path, const MoreConfig& cfg);

} // namespace moresampler