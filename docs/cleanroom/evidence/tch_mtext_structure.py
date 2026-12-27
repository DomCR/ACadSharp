#!/usr/bin/env python3
"""Read-only inspection of the archived native TCH_MTEXT record (handle 0xE1).

No CAD, network, production code, or fixture writes.  Uses the existing
tch_payload_inspect.py helper; its text-stream rule is applied unchanged.
"""
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
sys.path.insert(0, str(HERE))
import tch_payload_inspect as tpi  # noqa: E402

FIX = REPO / "eng/cleanroom/fixtures/tianzheng-t30"
TARGETS = [
    ("mtext_native", FIX / "t30-native-tch-mtext-AC1032.dwg", 0xE1),
    ("mtext_mixed", FIX / "t30-native-text-mixed-AC1032.dwg", 0x361),
    ("text_native", FIX / "t30-native-tch-text-AC1032.dwg", 0x2B6),
    ("text_matrix_base", FIX / "text-geometry-witness/matrix/tch-output/base.dwg", 0xE7),
]


def bits_to_bytes(objs: bytes, bitpos: int, nbytes: int) -> bytes:
    """MSB-first bitstream -> bytes exactly as BitPosReader.bits(8) returns them."""
    out = bytearray()
    for _ in range(nbytes):
        b = 0
        for _ in range(8):
            b = (b << 1) | ((objs[bitpos >> 3] >> (7 - (bitpos & 7))) & 1)
            bitpos += 1
        out.append(b)
    return bytes(out)


def inspect_one(label: str, path: Path, handle: int) -> dict:
    dwg = tpi.Dwg(str(path))
    handles, _, _ = dwg.handles()
    off = handles[handle]
    objs = dwg.section("AcDb:AcDbObjects")["data"]
    rh = tpi.record_header(objs, off)
    ts = tpi.text_stream_layout(objs, rh)
    base = rh["object_initial_bit"]
    refs = tpi.decode_handle_refs(objs, rh)
    tvs = []
    for s in ts["strings"]:
        item = {
            "index": s["index"],
            "prefix_local": s["prefix_bit"] - base,
            "chars": s["chars"],
            "data_local": [s["data_start_bit"] - base, s["data_end_bit"] - base],
            "data_abs_bit": [s["data_start_bit"], s["data_end_bit"]],
            "text": s["text"],
        }
        tvs.append(item)
    result = {
        "label": label, "path": str(path.relative_to(REPO)), "version": dwg.version,
        "handle": "0x%X" % handle,
        "record": {k: rh[k] for k in (
            "offset", "size", "mc", "pair", "type_code", "object_initial_bit",
            "handle_bit", "data_start", "data_end", "total_end_plus2crc")},
        "local": {
            "prefix_bits": ts["start_bit"] - base,
            "text_start": ts["start_bit"] - base,
            "text_end": ts["end_bit"] - base,
            "tail_bits": rh["data_end"] * 8 - ts["end_bit"],
            "gap_to_handle_bits": rh["handle_bit"] - ts["end_bit"],
            "handle_section_bits": rh["mc"],
        },
        "text_stream": {k: v for k, v in ts.items() if k != "strings"},
        "tv_count": len(tvs),
        "tv_lengths": [s["chars"] for s in tvs],
        "tvs": tvs,
        "handle_refs": refs,
        "content_checks": {},
    }
    if len(tvs) > 13:
        s13 = ts["strings"][13]
        raw = bits_to_bytes(objs, s13["data_start_bit"], 2 * s13["chars"])
        units = [int.from_bytes(raw[i:i + 2], "little") for i in range(0, len(raw), 2)]
        text = raw.decode("utf-16le")
        parts = text.split("\r\r\n")
        result["content_checks"]["tv13"] = {
            "chars": len(units), "utf16le_matches_helper_text": text == s13["text"],
            "bom": raw.startswith(b"\xff\xfe"),
            "has_cr": "\r" in text, "has_lf": "\n" in text,
            "ends_with_newline": text.endswith("\n"),
            "separator_code_units_on_crlf": [hex(u) for u in units if u < 0x20],
            "parts": [{"chars": len(p), "text": p} for p in parts],
        }
    return result


def scan_geometry_witness() -> dict:
    root = FIX / "text-geometry-witness"
    files = sorted(root.rglob("*.dwg"))
    hits, skipped, unreadable = [], [], []
    for p in files:
        try:
            dwg = tpi.Dwg(str(p))
            if dwg.version != "AC1032":
                skipped.append({"path": str(p.relative_to(REPO)), "version": dwg.version})
                continue
            objs = dwg.section("AcDb:AcDbObjects")["data"]
            hs, _, _ = dwg.handles()
            for hv, off in sorted(hs.items()):
                try:
                    rh = tpi.record_header(objs, off)
                    if rh["size"] < 500:
                        continue
                    ts = tpi.text_stream_layout(objs, rh)
                    ss = ts["strings"]
                    if ss and ss[0]["text"].startswith("A@@W"):
                        hits.append({
                            "path": str(p.relative_to(REPO)), "handle": "0x%X" % hv,
                            "type_code": rh["type_code"], "tv_count": len(ss),
                            "tv13_chars": ss[13]["chars"] if len(ss) > 13 else None,
                            "tv13_preview": ss[13]["text"][:32] if len(ss) > 13 else None,
                        })
                except Exception:
                    continue
        except Exception as e:  # only report exact failure text
            unreadable.append({"path": str(p.relative_to(REPO)), "error": f"{type(e).__name__}: {e}"})
    return {
        "root": str(root.relative_to(REPO)), "files_total": len(files),
        "skipped_non_ac1032": skipped, "unreadable": unreadable, "hits": hits,
        "tv_count_histogram": {str(n): sum(1 for h in hits if h["tv_count"] == n)
                               for n in sorted({h["tv_count"] for h in hits})},
    }


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--json", action="store_true")
    ap.add_argument("--scan", action="store_true")
    args = ap.parse_args()
    results = [inspect_one(label, p, h) for label, p, h in TARGETS]
    out = {"targets": results}
    if args.scan:
        out["geometry_witness_scan"] = scan_geometry_witness()
    if args.json:
        print(json.dumps(out, ensure_ascii=False, indent=2))
        return
    for r in results:
        rh, lo = r["record"], r["local"]
        print(f"\n[{r['label']}] {r['path']} {r['version']} handle={r['handle']}")
        print("  record offset=0x%X size=%d mc=%d pair=%d type_code=%d initial_bit=%d handle_bit=%d"
              % (rh["offset"], rh["size"], rh["mc"], rh["pair"], rh["type_code"],
                 rh["object_initial_bit"], rh["handle_bit"]))
        print("  data bytes [%d,%d) = [0x%X,0x%X), bits=%d, bits [%d,%d)"
              % (rh["data_start"], rh["data_end"], rh["data_start"], rh["data_end"],
                 rh["size"] * 8, rh["object_initial_bit"], rh["data_end"] * 8))
        print("  prefix=%d text_local=[%d,%d) text_bits=%d tail=%d (gap=%d + handle=%d); flag=%s size_bits=%d"
              % (lo["prefix_bits"], lo["text_start"], lo["text_end"],
                 r["text_stream"]["size_bits"], lo["tail_bits"], lo["gap_to_handle_bits"],
                 lo["handle_section_bits"], r["text_stream"]["flag"], r["text_stream"]["size_bits"]))
        print("  TV count=%d lengths=%s" % (r["tv_count"], r["tv_lengths"]))
        for t in r["tvs"]:
            if t["index"] in (0, 1, 13, 14, 15, 16, 17, 18, 19):
                print("    TV%-2d prefix_local=%-4d chars=%-3d data_local=[%d,%d) text=%r"
                      % (t["index"], t["prefix_local"], t["chars"], t["data_local"][0],
                         t["data_local"][1], t["text"][:72]))
        c = r["content_checks"].get("tv13")
        if c:
            print("  TV13: chars=%d utf16le_roundtrip=%s bom=%s CR=%s LF=%s trailing_newline=%s control_units=%s"
                  % (c["chars"], c["utf16le_matches_helper_text"], c["bom"], c["has_cr"],
                     c["has_lf"], c["ends_with_newline"], c["separator_code_units_on_crlf"]))
            print("  TV13 parts on CR CR LF: %s" % [(p["chars"], p["text"]) for p in c["parts"]])
        print("  handle_refs: " + ", ".join(
            "%s(ref_type=%s)" % (x["hex"], x.get("ref_type")) for x in r["handle_refs"]))
    if args.scan:
        s = out["geometry_witness_scan"]
        print("\n[geometry-witness scan] files_total=%d skipped=%d unreadable=%d hits=%d histogram=%s"
              % (s["files_total"], len(s["skipped_non_ac1032"]), len(s["unreadable"]),
                 len(s["hits"]), s["tv_count_histogram"]))
        for h in s["hits"]:
            print("  %s handle=%s type_code=%s TV=%d TV13_chars=%s preview=%r"
                  % (h["path"], h["handle"], h["type_code"], h["tv_count"],
                     h["tv13_chars"], h["tv13_preview"]))


if __name__ == "__main__":
    main()
