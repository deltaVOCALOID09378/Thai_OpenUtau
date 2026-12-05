#include "config.hpp"

#include <cstdlib>
#include <fstream>
#include <iostream>

namespace moresampler {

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

} // namespace moresampler