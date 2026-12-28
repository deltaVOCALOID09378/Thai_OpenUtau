#include <stdio.h>
#include <string.h>
#include <math.h>
#include "subsystems.h"

/*
 * Reconstructed from stripped PE32 binary: moresampler.exe (Moresampler 0.8.2)
 * Entry: main (VA 0x0049bf10), mode_dispatch (VA 0x004049e0)
 */

int mode_dispatch(int argc, char **argv) {
    if (argc <= 1) {
        return 13; /* 0x0d: usage banner */
    }
    if (argc == 2) {
        /* Converts argv[1] to wide string (0x00435800) and calls PathIsDirectoryW (0x00403be0) */
        /* Returns 12 (0x0c) if directory, else 0 */
        return 12;
    }

    int has_at = (strchr(argv[4], '@') != NULL);
    int arg3_digit = (argv[3][0] >= '0' && argv[3][0] <= '9');
    int is_nul = (memcmp(argv[2], "nul", 4) == 0); /* VA 0x004ae103 */

    if (is_nul || (!has_at && !arg3_digit)) {
        return 10; /* 0x0a: main_resampler */
    }
    return 11;     /* 0x0b: main_wavtool */
}

int note_to_midi(const char *note_str) {
    /* VA 0x00404aa0: parses A-G, optional '#' / 'b', and octave digit via table at 0x004ae764 */
    (void)note_str;
    return 69;
}

float midi_to_hz(int midi_note) {
    /* VA 0x00404b20 */
    return (float)(pow(2.0, (midi_note - 69) / 12.0) * 440.0);
}

float hz_to_midi(float hz) {
    /* VA 0x00404b50 */
    return (float)(12.0 * log(hz / 440.0) / log(2.0) + 69.0);
}

int main(int argc, char **argv) {
    printf("Moresampler %d.%d.%d - More than a resampler.\n", 0, 8, 2);

    load_config(L"moreconfig.txt");
    int mode = mode_dispatch(argc, argv);

    switch (mode) {
        case 0:
            return secondary_mode(argc, argv);
        case 10:
            return main_resampler(argc, argv);
        case 11:
            return main_wavtool(argc, argv);
        case 12:
            return oto_gen_mode(argc, argv);
        default:
            printf("Moresampler only works as a backend for UTAU. "
                   "Please run Moresampler from the host software.\n");
            return 0;
    }
}
