#include "config.hpp"
#include "modes.hpp"

#include <cstdio>

// Reconstructed from main @ 0x0049bf10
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