#pragma once

#include "config.hpp"
#include <string>

namespace moresampler {

// 25-slot flag table reconstructed from 0x00403c50 & 0x00404067 - 0x004044e7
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

FlagSet parse_flags(const std::string& raw_flags, const MoreConfig& cfg);

} // namespace moresampler