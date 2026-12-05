#ifndef MORESAMPLER_SUBSYSTEMS_H
#define MORESAMPLER_SUBSYSTEMS_H

#include <wchar.h>

/* Verified subsystem entry points (VA) in Moresampler 0.8.2 (stripped PE32) */
int mode_dispatch(int argc, char **argv);      /* 0x004049e0 */
int main_resampler(int argc, char **argv);     /* 0x00419760 */
int main_wavtool(int argc, char **argv);       /* 0x00419fb0 */
int secondary_mode(int argc, char **argv);     /* 0x0041ace0 */
int oto_gen_mode(int argc, char **argv);       /* 0x0041b2d0 */

/* Verified MIDI / pitch helpers */
int note_to_midi(const char *note_str);        /* 0x00404aa0 */
float midi_to_hz(int midi_note);               /* 0x00404b20 */
float hz_to_midi(float hz);                    /* 0x00404b50 */

/* Configuration, flag parsing, and LLSM/MRQ pipeline */
int load_config(const wchar_t *path);
int parse_flags(const char *flag_str);
int lmix_from_file(const wchar_t *wav_path, const wchar_t *llsm_path);
int lmix_from_wave(const wchar_t *wav_path);
int modify_lmix_data(void *lmix, float flag_A, float flag_b);

/* Verified moreconfig.txt UTF-16LE option keys */
static const wchar_t *MORECONFIG_KEYS[] = {
    L"output-sampling-rate",
    L"output-bit-depth",
    L"resampler-compatibility",
    L"dump-log-file",
    L"multithread-synthesis",
    L"auto-update-llsm-mrq",
    L"meta-flag-",
    L"synthesis-loudness-preservation",
    L"synthesis-duration-extension-method",
    L"synthesis-utau-style-normalization",
    L"load-frq",
    L"analysis-noise-reduction",
    L"analysis-anti-distortion",
    L"analysis-suppress-subharmonics",
    L"analysis-biased-f0-estimation",
    L"analysis-f0-range-from-path",
    L"analysis-f0-min",
    L"analysis-f0-max",
    L"analysis-llsm-max-voiced-frequency",
    L"analysis-llsm-max-noise-frequency",
    L"analysis-llsm-mbn-band0",
    L"analysis-llsm-mbn-band1",
    L"analysis-llsm-mbn-band2",
    L"analysis-llsm-max-num-harmonics",
    L"analysis-llsm-energy-envelope-num-harmonics"
};

#endif /* MORESAMPLER_SUBSYSTEMS_H */
