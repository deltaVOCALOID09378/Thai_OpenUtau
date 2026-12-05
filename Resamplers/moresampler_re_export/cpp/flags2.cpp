#include "flags.hpp"

#include <cctype>
#include <cstdlib>
#include <iostream>

namespace moresampler {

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

} // namespace moresampler