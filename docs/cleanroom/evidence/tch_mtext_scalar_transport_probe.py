#!/usr/bin/env python3
"""Read-only check of character transport in native TCH_MTEXT numeric-looking slots.

This does not decode numeric properties. It tests only whether the pair-base26
XOR alphabet established for TCH_TEXT also produces the observed decimal/U/T
text in TCH_MTEXT slots, and whether two slots are stable across same-handle
reopen/save cycles when authored height and rotation stay fixed.
"""
from __future__ import annotations

import argparse
import hashlib
import importlib.util
import json
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
_spec = importlib.util.spec_from_file_location(
    "tch_mtext_structure", HERE / "tch_mtext_structure.py"
)
structure = importlib.util.module_from_spec(_spec)
assert _spec is not None and _spec.loader is not None
_spec.loader.exec_module(structure)

FIX = REPO / "eng/cleanroom/fixtures/tianzheng-t30"
PILOT = FIX / "text-mtext-multivalue-witness/dwg"

FIXTURES = [
    ("native-tch-mtext", FIX / "t30-native-tch-mtext-AC1032.dwg", 0xE1),
    ("native-text-mixed", FIX / "t30-native-text-mixed-AC1032.dwg", 0x361),
    ("pilot-cycle0-359", PILOT / "pilot-seed.dwg", 0x359),
    ("pilot-cycle0-35a", PILOT / "pilot-seed.dwg", 0x35A),
    ("pilot-cycle1-359", PILOT / "cycle1-reopen-resave.dwg", 0x359),
    ("pilot-cycle1-35a", PILOT / "cycle1-reopen-resave.dwg", 0x35A),
    ("pilot-cycle2-359", PILOT / "cycle2-reopen-resave.dwg", 0x359),
    ("pilot-cycle2-35a", PILOT / "cycle2-reopen-resave.dwg", 0x35A),
]

# Numeric-looking glyph slots observed in the eight TCH_MTEXT records.
# TV0/5..11 are printable ASCII markers; TV13 is the raw UTF-16LE text slot.
NUMERIC_GLYPH_SLOTS = (1, 2, 3, 4, 12, 14, 15, 16, 17, 18, 19)
LONG_SLOTS = (2, 3, 14, 15, 18, 19)
HANDLES = (0x359, 0x35A)


def transport_digits(encoded: str) -> str | None:
    """Translate U+0324..U+033D pairs through the verified TEXT alphabet.

    Return None on any character/pair outside the alphabet or any value other
    than the decimal digits and the observed U/T sentinels.
    """
    if not encoded or len(encoded) % 2:
        return None
    out = []
    for i in range(0, len(encoded), 2):
        a = ord(encoded[i]) - 0x0324
        b = ord(encoded[i + 1]) - 0x0324
        if not (0 <= a < 26 and 0 <= b < 26):
            return None
        value = ((a * 26 + b) ^ 0x34)
        if 0 <= value <= 9:
            out.append(str(value))
        elif value == 29:
            out.append("T")
        elif value == 30:
            out.append("U")
        else:
            return None
    return "".join(out)


def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--json", action="store_true")
    args = parser.parse_args()

    records = []
    for label, path, handle in FIXTURES:
        parsed = structure.inspect_one(label, path, handle)
        slots = {s["index"]: s["text"] for s in parsed["tvs"]}
        transport = {
            str(index): transport_digits(slots[index]) for index in NUMERIC_GLYPH_SLOTS
        }
        records.append(
            {
                "label": label,
                "path": path.relative_to(REPO).as_posix(),
                "sha256": digest(path),
                "handle": f"0x{handle:X}",
                "tv_count": parsed["tv_count"],
                "slot_chars": {str(i): len(slots[i]) for i in range(20)},
                "transport_digits": transport,
                "tv13_raw_text": slots[13],
                "tv13_transport_valid": transport_digits(slots[13]) is not None,
            }
        )

    all_slots_valid = all(
        value is not None
        for record in records
        for value in record["transport_digits"].values()
    )
    long_slots_have_documented_shape = all(
        value is not None
        and value.startswith("0" * 16)
        and value[16] in ("U", "T")
        and len(value) > 17
        for record in records
        for index in LONG_SLOTS
        for value in (record["transport_digits"][str(index)],)
    )
    text_slot_not_in_alphabet = all(
        not record["tv13_transport_valid"] for record in records
    )

    cycle_checks = {}
    for handle in HANDLES:
        selected = [r for r in records if r["handle"] == f"0x{handle:X}" and r["label"].startswith("pilot-cycle")]
        assert len(selected) == 3
        by_slot = {}
        for index in (13, 14, 15, 16, 18, 19):
            if index == 13:
                values = [r["tv13_raw_text"] for r in selected]
            else:
                values = [r["transport_digits"][str(index)] for r in selected]
            by_slot[str(index)] = {
                "values_by_cycle": values,
                "all_three_equal": len(set(values)) == 1,
                "distinct_count": len(set(values)),
            }
        cycle_checks[f"0x{handle:X}"] = by_slot

    tv14_tv15_tv16_unstable = all(
        len({check[index]["distinct_count"] for index in ("14", "15", "16")}) == 1
        and check["14"]["distinct_count"] == 3
        for check in cycle_checks.values()
    )
    tv13_stable = all(check["13"]["all_three_equal"] for check in cycle_checks.values())

    checks = {
        "all_eight_records_have_20_slots": all(r["tv_count"] == 20 for r in records),
        "all_88_numeric_slot_strings_use_documented_transport": all_slots_valid,
        "all_48_long_slot_strings_show_16_leading_zero_digits_then_U_or_T": long_slots_have_documented_shape,
        "all_raw_text_slots_fail_the_numeric_alphabet": text_slot_not_in_alphabet,
        "tv14_tv15_tv16_each_take_three_values_across_three_same_handle_saves": tv14_tv15_tv16_unstable,
        "tv13_stays_equal_across_three_same_handle_saves": tv13_stable,
    }
    if not all(checks.values()):
        raise SystemExit("probe check failed: " + json.dumps(checks))

    result = {
        "purpose": "character-transport observation only; no MTEXT numeric property decoded",
        "author_side_semantics_for_pilot_cycles": {
            "0x359": {"height": 300, "rotation": 0, "alignment": "left", "page_width": 12000},
            "0x35A": {"height": 700, "rotation": 0, "alignment": "justify", "page_width": 200},
            "note": "native T30 properties/LIST logs; neither height nor rotation is inferred from transport digits",
        },
        "checks": checks,
        "records": records,
        "same_handle_cycle_checks": cycle_checks,
    }
    canonical = json.dumps(result, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
    result["canonical_sha256"] = hashlib.sha256(canonical.encode("utf-8")).hexdigest()
    if args.json:
        print(json.dumps(result, ensure_ascii=False, indent=2, sort_keys=True))
        return

    print("canonical_sha256:", result["canonical_sha256"])
    for name, passed in checks.items():
        print(("PASS " if passed else "FAIL ") + name)
    for record in records:
        print(
            f"{record['label']:22s} handle={record['handle']} "
            f"TV14={record['transport_digits']['14']} "
            f"TV15={record['transport_digits']['15']} "
            f"TV16={record['transport_digits']['16']}"
        )


if __name__ == "__main__":
    main()
