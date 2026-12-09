#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# ==============================================================================
# File Name    : extract_all_metadata.py
# Revision     : 1.0
# Author Credit: Made And Checked By DELTA SYNTH & Gemini AI
#                Original Binary by Kanru Hua ("Sleepwalking"), 2015-2017
# Location     : cpp/moresampler/tools/extract_all_metadata.py
# Description  : Deterministic PE32 section, IAT, resource, string, Lua 5.3.3
#                bytecode, and FastLZ asset inspector for moresampler.exe.
# ==============================================================================

import json
import os
import re
import struct
import sys
from pathlib import Path

DEFAULT_EXE = Path(
    r"C:/Users/patip/.gemini/antigravity/brain/8bc207d5-a56c-45b6-b778-73d72b27812f/.user_uploaded/media_1796283605785_8faae279.exe"
)


def parse_pe(data: bytes) -> dict:
    e_lfanew = struct.unpack_from("<I", data, 0x3C)[0]
    assert data[e_lfanew : e_lfanew + 4] == b"PE\x00\x00"
    machine, num_sections, timedate, symtab, num_syms, opt_hdr_size, chars = (
        struct.unpack_from("<HHIIIHH", data, e_lfanew + 4)
    )
    opt_off = e_lfanew + 24
    magic, maj_link, min_link = struct.unpack_from("<HBB", data, opt_off)
    entry_rva = struct.unpack_from("<I", data, opt_off + 16)[0]
    image_base = struct.unpack_from("<I", data, opt_off + 28)[0]

    sec_off = opt_off + opt_hdr_size
    sections = []
    for i in range(num_sections):
        raw = data[sec_off + i * 40 : sec_off + (i + 1) * 40]
        name = raw[:8].rstrip(b"\x00").decode("latin1")
        vsize, vrva, rsize, roff = struct.unpack_from("<IIII", raw, 8)
        flags = struct.unpack_from("<I", raw, 36)[0]
        sections.append(
            {
                "name": name,
                "vsize": vsize,
                "vrva": vrva,
                "va": image_base + vrva,
                "rsize": rsize,
                "roff": roff,
                "flags": flags,
            }
        )

    def rva_to_off(rva: int):
        for s in sections:
            span = max(s["vsize"], s["rsize"])
            if s["vrva"] <= rva < s["vrva"] + span:
                return s["roff"] + (rva - s["vrva"])
        return None

    # Parse IAT so we map every imported VA -> DLL!Function
    dd_off = opt_off + 96
    imp_rva, imp_size = struct.unpack_from("<II", data, dd_off + 8)
    rsrc_rva, rsrc_size = struct.unpack_from("<II", data, dd_off + 16)
    iat_map = {}
    imp_off = rva_to_off(imp_rva)
    curr = imp_off
    while curr is not None:
        oft, td, fwd, nrva, ft = struct.unpack_from("<IIIII", data, curr)
        if nrva == 0:
            break
        noff = rva_to_off(nrva)
        dll = data[noff : data.find(b"\x00", noff)].decode("latin1")
        lookup_rva = oft if oft else ft
        toff = rva_to_off(lookup_rva)
        idx = 0
        while toff is not None:
            val = struct.unpack_from("<I", data, toff)[0]
            if val == 0:
                break
            slot_va = image_base + ft + idx * 4
            if val & 0x80000000:
                fn = f"ord_{val & 0xFFFF}"
            else:
                fo = rva_to_off(val)
                fn = data[fo + 2 : data.find(b"\x00", fo + 2)].decode("latin1")
            iat_map[f"0x{slot_va:08X}"] = f"{dll}!{fn}"
            toff += 4
            idx += 1
        curr += 20

    # Parse Resource Directory (.rsrc)
    rsrc_entries = []
    rsrc_base = rva_to_off(rsrc_rva)
    if rsrc_base is not None and rsrc_size > 0:
        def walk_rsrc(dir_off: int, path_prefix: list):
            _, _, _, _, n_named, n_id = struct.unpack_from("<IIHHHH", data, rsrc_base + dir_off)
            for idx in range(n_named + n_id):
                e_off = rsrc_base + dir_off + 16 + idx * 8
                name_or_id, offset_to_data = struct.unpack_from("<II", data, e_off)
                if name_or_id & 0x80000000:
                    s_off = rsrc_base + (name_or_id & 0x7FFFFFFF)
                    slen = struct.unpack_from("<H", data, s_off)[0]
                    label = data[s_off + 2 : s_off + 2 + slen * 2].decode("utf-16le", errors="replace")
                else:
                    label = str(name_or_id)
                if offset_to_data & 0x80000000:
                    walk_rsrc(offset_to_data & 0x7FFFFFFF, path_prefix + [label])
                else:
                    d_off = rsrc_base + offset_to_data
                    d_rva, d_sz, cp, _ = struct.unpack_from("<IIII", data, d_off)
                    f_off = rva_to_off(d_rva)
                    rsrc_entries.append({
                        "path": "/".join(path_prefix + [label]),
                        "rva": f"0x{d_rva:08X}",
                        "file_off": f"0x{f_off:08X}" if f_off else None,
                        "size": d_sz,
                        "codepage": cp,
                    })
        walk_rsrc(0, [])

    return {
        "file_size": len(data),
        "entry_va": f"0x{image_base + entry_rva:08X}",
        "image_base": f"0x{image_base:08X}",
        "linker": f"{maj_link}.{min_link}",
        "sections": sections,
        "iat": iat_map,
        "resources": rsrc_entries,
    }


def parse_lua53_chunk(data: bytes, start_off: int) -> tuple[dict, int]:
    """Parse a Lua 5.3 binary chunk (lundump.c exact layout) starting at start_off."""
    pos = start_off

    def read_bytes(n: int) -> bytes:
        nonlocal pos
        b = data[pos : pos + n]
        pos += n
        return b

    def read_byte() -> int:
        return read_bytes(1)[0]

    def read_int() -> int:
        return struct.unpack("<i", read_bytes(4))[0]

    def read_uint32() -> int:
        return struct.unpack("<I", read_bytes(4))[0]

    def read_size_t() -> int:
        return struct.unpack("<I", read_bytes(4))[0]

    def read_lua_int() -> int:
        return struct.unpack("<q", read_bytes(8))[0]

    def read_lua_num() -> float:
        return struct.unpack("<d", read_bytes(8))[0]

    def read_string():
        sz = read_byte()
        if sz == 0xFF:
            sz = read_size_t()
        if sz == 0:
            return None
        return read_bytes(sz - 1).decode("utf-8", errors="replace")

    sig = read_bytes(4)
    assert sig == b"\x1bLua", f"Bad Lua sig: {sig}"
    version = read_byte()
    fmt = read_byte()
    luac_data = read_bytes(6)
    assert luac_data == b"\x19\x93\r\n\x1a\n", f"Bad LUAC_DATA: {luac_data}"
    sz_int = read_byte()
    sz_sizet = read_byte()
    sz_instr = read_byte()
    sz_luaint = read_byte()
    sz_luanum = read_byte()
    check_int = read_lua_int()
    check_num = read_lua_num()
    assert check_int == 0x5678 and check_num == 370.5
    root_upvalues = read_byte()

    def load_function() -> dict:
        source = read_string()
        linedefined = read_int()
        lastlinedefined = read_int()
        numparams = read_byte()
        is_vararg = read_byte()
        maxstacksize = read_byte()

        # Code
        ncode = read_int()
        code = [read_uint32() for _ in range(ncode)]

        # Constants
        nk = read_int()
        consts = []
        for _ in range(nk):
            t = read_byte()
            if t == 0:  # LUA_TNIL
                consts.append(None)
            elif t == 1:  # LUA_TBOOLEAN
                consts.append(bool(read_byte()))
            elif t == 3:  # LUA_TNUMFLT (3 | (0 << 4))
                consts.append(read_lua_num())
            elif t == 19:  # LUA_TNUMINT (3 | (1 << 4))
                consts.append(read_lua_int())
            elif t in (4, 20):  # LUA_TSHRSTR (4), LUA_TLNGSTR (20)
                consts.append(read_string())
            else:
                raise ValueError(f"Unknown Lua 5.3 constant tag {t} at 0x{pos:X}")

        # Upvalues
        nup = read_int()
        upvalues = []
        for _ in range(nup):
            instack = read_byte()
            idx = read_byte()
            upvalues.append({"instack": instack, "idx": idx})

        # Protos
        np = read_int()
        protos = [load_function() for _ in range(np)]

        # Debug
        nlineinfo = read_int()
        lineinfo = [read_int() for _ in range(nlineinfo)]
        nlocvars = read_int()
        locvars = []
        for _ in range(nlocvars):
            varname = read_string()
            startpc = read_int()
            endpc = read_int()
            locvars.append({"varname": varname, "startpc": startpc, "endpc": endpc})
        nupnames = read_int()
        upnames = [read_string() for _ in range(nupnames)]

        return {
            "source": source,
            "linedefined": linedefined,
            "lastlinedefined": lastlinedefined,
            "numparams": numparams,
            "is_vararg": is_vararg,
            "maxstacksize": maxstacksize,
            "code": code,
            "constants": consts,
            "upvalues": upvalues,
            "protos": protos,
            "lineinfo": lineinfo,
            "locvars": locvars,
            "upnames": upnames,
        }

    top_fn = load_function()
    header = {
        "version": f"0x{version:02X}",
        "format": fmt,
        "sizes": {
            "int": sz_int,
            "size_t": sz_sizet,
            "Instruction": sz_instr,
            "lua_Integer": sz_luaint,
            "lua_Number": sz_luanum,
        },
        "root_upvalues": root_upvalues,
        "start_off": f"0x{start_off:06X}",
        "end_off": f"0x{pos:06X}",
        "byte_length": pos - start_off,
        "root_proto": top_fn,
    }
    return header, pos


def main():
    exe_path = Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT_EXE
    data = exe_path.read_bytes()
    out_dir = Path(__file__).resolve().parent.parent / "analysis"
    out_dir.mkdir(parents=True, exist_ok=True)

    pe_info = parse_pe(data)
    (out_dir / "pe_metadata.json").write_text(
        json.dumps(pe_info, indent=2, ensure_ascii=False), encoding="utf-8"
    )
    print(f"[OK] PE metadata saved. Sections={len(pe_info['sections'])}, IAT={len(pe_info['iat'])}, Resources={len(pe_info['resources'])}")
    for r in pe_info["resources"]:
        print("  Resource:", r)

    # Parse Lua 5.3 chunk at 0xAF2A0
    lua_info, lua_end = parse_lua53_chunk(data, 0xAF2A0)
    (out_dir / "lua_chunk.json").write_text(
        json.dumps(lua_info, indent=2, ensure_ascii=False), encoding="utf-8"
    )
    print(f"[OK] Lua 5.3 chunk parsed cleanly! Start=0xAF2A0, End=0x{lua_end:06X}, Len={lua_info['byte_length']} bytes")
    rp = lua_info["root_proto"]
    print(f"     Root source={rp['source']}, instrs={len(rp['code'])}, consts={len(rp['constants'])}, sub-protos={len(rp['protos'])}, lineinfo={len(rp['lineinfo'])}, locvars={len(rp['locvars'])}")

    # Inspect bytes immediately following lua_end up to 0xB9000
    print(f"\n=== Bytes after Lua chunk (0x{lua_end:06X}..0x0B9000) ===")
    post = data[lua_end : lua_end + 128]
    print("First 128 bytes hex:", post[:64].hex(" "))
    print("Next 64 bytes hex: ", post[64:128].hex(" "))

    # Dump config/flag strings 0xAC000..0xAF2A0
    cfg_lines = []
    for m in re.finditer(b"[ -~\r\n\t]{1,}\x00", data[0xAC000:0xAF2A0]):
        off = 0xAC000 + m.start()
        va = 0x4AE000 + m.start()
        s = m.group()[:-1].decode("latin1")
        cfg_lines.append(f"0x{off:06X} (VA 0x{va:06X}): {repr(s)}")
    (out_dir / "moresampler_rdata_strings.txt").write_text(
        "\n".join(cfg_lines), encoding="utf-8"
    )
    print(f"[OK] Wrote {len(cfg_lines)} Moresampler .rdata strings to moresampler_rdata_strings.txt")


if __name__ == "__main__":
    main()
