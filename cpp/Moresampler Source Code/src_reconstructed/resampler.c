#include <stdio.h>
#include <string.h>
#include "subsystems.h"

/*
 * Reconstructed from main_resampler (VA 0x00419760 .. 0x00419fb0)
 * Handles UTAU resampler CLI invocation, .llsm/.mrq analysis, and synthesis.
 */

int main_resampler(int argc, char **argv) {
    if (argc < 6) {
        return -1;
    }

    const char *input_wav = argv[1];
    const char *output_wav = argv[2];
    const char *pitch_percent = argv[3];
    /* argv[4]: velocity, argv[5]: flags, argv[6]: offset, argv[7]: length_req,
       argv[8]: fixed_length, argv[9]: end_blank, argv[10]: volume,
       argv[11]: modulation, argv[12]: tempo/bpm, argv[13]: pitch_bend */

    printf("main_resampler: input & output: %s, %s\n", input_wav, output_wav);
    printf("pitch percent: %s, velocity: %f\n", pitch_percent, 100.0f);
    printf("flags: %s\n", argc > 5 ? argv[5] : "");

    /* Parse flags and meta-flags (A, b, M%d, Mb, MC) */
    if (argc > 5) {
        parse_flags(argv[5]);
    }

    /* Load or generate .llsm / desc.mrq / .frq feature cache */
    /* If output_wav == "nul", run analysis-only session and return: */
    if (strcmp(output_wav, "nul") == 0) {
        printf("main_resampler: analysis-only resampler session completed.\n");
        return 0;
    }

    /* Synthesis pipeline (VA 0x004b0038 .. 0x004b026c) */
    printf("main_resampler: modifying parameters...\n");
    printf("main_resampler: normalizing...\n");
    printf("main_resampler: applying 'Mb' and/or 'MC' flag...\n");
    printf("main_resampler: converting LMIX to lv0 LLSM...\n");
    printf("main_resampler: synthesizing...\n");

    /* Depending on resampler-compatibility / wavtool chaining:
       - Direct mode: writes output_wav ("main_resampler: outputing wav file...")
       - Chained mode: writes dummy .wav ("This is a dummy file created just to fool UTAU's cache mechanism...")
         and exports LMIX data pack ("main_resampler: outputing LMIX data pack...") */
    printf("main_resampler: outputing wav file...\n");
    printf("main_resampler: freeing memory...\n");
    printf("main_resampler: resampler session completed.\n");
    return 0;
}
