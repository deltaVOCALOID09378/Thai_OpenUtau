# Moresampler 0.8.2 — Complete Reverse-Engineering Export Bundle

`moresampler.exe` is a **stripped** 32-bit x86 PE binary (MinGW-w64 GCC 6.2.1, no PDB symbols, no embedded original C/C++ source code). This archive contains all static-analysis artifacts and reconstructed C sub-files for every identified subsystem:

- `pe_metadata.txt` — PE32 headers, section layout, and full DLL import table.
- `strings_ascii.txt` — All ASCII strings with Virtual Addresses and file offsets.
- `strings_utf16le.txt` — All UTF-16LE strings (including all `moreconfig.txt` keys).
- `disasm/text_full.asm` — Complete Intel-syntax disassembly of `.text` (`objdump -d -M intel`).
- `src_reconstructed/`
  - `subsystems.h` — Shared declarations, verified entry VAs, and `moreconfig.txt` keys
  - `main.c` — `main` (`0x0049bf10`), `mode_dispatch` (`0x004049e0`), MIDI/Hz helpers (`0x00404aa0`–`0x00404b50`)
  - `resampler.c` — `main_resampler` (`0x00419760`)
  - `wavtool.c` — `main_wavtool` (`0x00419fb0`)
  - `oto_gen.c` — `oto_gen_mode` (`0x0041b2d0`)
  - `llsm_mrq.c` — LLSM/LMIX, `desc.mrq`, and `.frq` pipeline
  - `config_flags.c` — `moreconfig.txt` loader and UTAU flag/meta-flag parser
  - `secondary.c` — `secondary_mode` (`0x0041ace0`)
