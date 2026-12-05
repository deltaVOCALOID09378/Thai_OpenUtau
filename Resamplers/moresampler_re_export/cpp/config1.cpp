#pragma once

#include <map>
#include <string>

namespace moresampler {

constexpr int VERSION_MAJOR = 0;
constexpr int VERSION_MINOR = 8;
constexpr int VERSION_PATCH = 2;

// Configuration keys extracted from load_config @ 0x00406c70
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
    std::string synthesis_duration_extension_method = "auto";
    bool synthesis_utau_style_normalization = false;

    // Analysis & F0
    std::string load_frq = "auto";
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

MoreConfig load_config(const std::string& exe_dir);

} // namespace moresampler