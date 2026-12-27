#!/usr/bin/env python3
"""Read-only differential analysis of the TCH_TEXT multivalue witness.

The script imports the existing public-source probe helper in this directory,
decodes the DWG object stream in memory, and never writes to the fixture.
It reports observed bit regions, within-cycle group differences, same-handle
save/reopen stability, and guarded searches for simple numeric encodings.
An empty numeric result means only that the enumerated hypotheses did not hit;
it is not proof of absence of any encoding.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import struct
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
sys.path.insert(0, str(HERE))
import tch_payload_inspect as tpi  # noqa: E402

ROT = ["F2", "F3", "F4", "F5", "F6", "F7"]
HEI = ["F8", "F9", "FA", "FB", "FC", "FD"]
HANDLES = ROT + HEI
ROT_DEG = dict(zip(ROT, [90.0, 45.0, 30.0, 15.0, 5.0, 0.0]))
HEIGHT = dict(zip(HEI, [700.0, 400.0, 350.0, 300.0, 200.0, 100.0]))
X = {"F2": 16500000.0, "F3": 15000000.0, "F4": 13500000.0, "F5": 12000000.0,
     "F6": 10500000.0, "F7": 9000000.0, "F8": 7500000.0, "F9": 6000000.0,
     "FA": 4500000.0, "FB": 3000000.0, "FC": 1500000.0, "FD": 0.0}
FILES = ["cycle0-after-convert.dwg", "cycle1-reopen-resave.dwg",
         "cycle2-reopen-resave.dwg", "cycle3-reopen-resave.dwg"]


def bits_at(objs, start, count):
    r = tpi.BitPosReader(objs, start)
    return [r.bits(1) for _ in range(count)]


def hamming(a, b):
    if len(a) != len(b):
        return None
    return sum(x != y for x, y in zip(a, b))


def stable_and_majority(vectors):
    """Return per-position stability and majority; None if lengths differ."""
    if len({len(v) for v in vectors}) != 1:
        return None
    n = len(vectors[0])
    mask = [len({v[i] for v in vectors}) == 1 for i in range(n)]
    major = [int(sum(v[i] for v in vectors) * 2 >= len(vectors)) for i in range(n)]
    return mask, major


def bits_from_bytes(data):
    out = []
    for b in data:
        out.extend((b >> s) & 1 for s in range(7, -1, -1))
    return out


def double_from_bits(bits, offset, little=True):
    raw = bytes(int("".join(str(x) for x in bits[offset + 8 * k:offset + 8 * k + 8]), 2)
                for k in range(8))
    return struct.unpack("<d" if little else ">d", raw)[0]


def read_record(objs, off):
    rh = tpi.record_header(objs, off)
    ts = tpi.text_stream_layout(objs, rh)
    return rh, ts


def regions_for(objs, rh, ts):
    init = rh["object_initial_bit"]
    regions = {"prefix": bits_at(objs, init, ts["start_bit"] - init)}
    for s in ts["strings"]:
        regions[f"TV{s['index']}"] = bits_at(objs, s["data_start_bit"], s["chars"] * 16)
    tail_start = ts["end_bit"]
    tail_end = rh["data_end"] * 8
    regions["tail"] = bits_at(objs, tail_start, tail_end - tail_start)
    return regions


def affine_hits(bits_by_handle, target, min_points=5):
    """Search all bit-window integers (MSB-first and LSB-first) affine in target."""
    handles = list(bits_by_handle)
    if len(handles) < min_points:
        return []
    lengths = {len(bits_by_handle[h]) for h in handles}
    if len(lengths) != 1:
        return []
    nbits = lengths.pop()
    ys = [target[h] for h in handles]
    if len(set(ys)) < 2:
        return []
    hits = []
    widths = [8, 12, 16, 20, 24, 32, 40, 48, 56, 64]
    for w in widths:
        if w > nbits:
            continue
        for order in ("msb_first", "lsb_first"):
            vals = []
            for h in handles:
                s = "".join(str(b) for b in bits_by_handle[h])
                row = []
                for i in range(nbits - w + 1):
                    sub = s[i:i + w]
                    row.append(int(sub if order == "msb_first" else sub[::-1], 2))
                vals.append(row)
            for i in range(nbits - w + 1):
                xs = [vals[k][i] for k in range(len(handles))]
                # Skip all-zero/all-one/constant windows and near-trivial windows
                # whose variation is only in one bit (handled below as bit channels).
                if len(set(xs)) < min(len(xs), 4):
                    continue
                # Pick pair with distinct x and most distinct y pair for stability.
                pair = None
                for a in range(len(xs)):
                    for b in range(a + 1, len(xs)):
                        if xs[a] != xs[b] and ys[a] != ys[b]:
                            pair = (a, b)
                            break
                    if pair:
                        break
                if not pair:
                    continue
                a, b = pair
                slope = (ys[b] - ys[a]) / (xs[b] - xs[a])
                intercept = ys[a] - slope * xs[a]
                err = max(abs(slope * x + intercept - y) for x, y in zip(xs, ys))
                scale = max(1.0, max(abs(y) for y in ys))
                if err <= 1e-9 * scale:
                    hits.append({
                        "region_local_bit_offset": i, "width_bits": w,
                        "bit_order": order, "slope": slope,
                        "intercept": intercept, "max_abs_error": err,
                        "decoded": xs, "target": ys,
                    })
    # Prefer the narrowest exact window at each offset/order; wider windows can
    # overlap the same bits and produce redundant linear consequences.
    hits.sort(key=lambda h: (h["region_local_bit_offset"], h["bit_order"],
                             h["width_bits"]))
    return hits


def float_pattern_hits(region_bits_by_handle, candidates_by_handle):
    """Exact double/float bit-pattern search at every bit offset in a region."""
    found = {}
    for h, bits in region_bits_by_handle.items():
        s = "".join(str(b) for b in bits)
        for kind, value in candidates_by_handle[h]:
            for dtype, fmt in (("float64", "d"), ("float32", "f")):
                for endian in ("<", ">"):
                    try:
                        raw = struct.pack(endian + fmt, float(value))
                    except (OverflowError, struct.error):
                        continue
                    pat = "".join(f"{b:08b}" for b in raw)
                    pos = s.find(pat)
                    while pos >= 0:
                        key = (pos, dtype, endian, kind)
                        found.setdefault(key, {"handles": [], "values": []})
                        found[key]["handles"].append(h)
                        found[key]["values"].append(value)
                        pos = s.find(pat, pos + 1)
    return [{"region_local_bit_offset": k[0], "dtype": k[1], "endian": k[2],
             "candidate_kind": k[3], "handles": sorted(set(v["handles"])),
             "values": v["values"]} for k, v in sorted(found.items())]


def candidates_for(h):
    out = []
    if h in ROT_DEG:
        deg = ROT_DEG[h]
        rad = math.radians(deg)
        out += [("rot_deg", deg), ("rot_rad", rad),
                ("rot_grad400", deg / 0.9), ("rot_turn", deg / 360.0),
                ("rot_sin", math.sin(rad)), ("rot_cos", math.cos(rad))]
        if abs(math.cos(rad)) > 1e-9:
            out.append(("rot_tan", math.tan(rad)))
    if h in HEIGHT:
        val = HEIGHT[h]
        out += [("height_getter_1", val), ("height_plain_100", val * 100.0),
                ("height_hundredths", val / 100.0), ("height_m", val / 1000.0),
                ("height_double_plain", val * 2.0)]
    out += [("constant_zero", 0.0), ("constant_one", 1.0),
            ("candidate_width075", 0.75), ("candidate_width125", 1.25),
            ("candidate_pi_over_12", math.pi / 12.0)]
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=str(REPO / "eng/cleanroom/fixtures/tianzheng-t30/text-multivalue-witness"))
    ap.add_argument("--json", action="store_true", help="emit JSON only")
    args = ap.parse_args()
    root = Path(args.root)
    manifest = json.loads((root / "manifest.json").read_text(encoding="utf-8-sig"))
    report = {"schema": "tch-multivalue-diff/v1", "root": str(root),
              "manifest_artifacts": len(manifest.get("artifactsExcludingManifestSelf", []))}
    dwg_hashes = {}
    for name in FILES:
        p = root / "dwg" / name
        dwg_hashes[name] = {"bytes": p.stat().st_size,
                            "sha256": hashlib.sha256(p.read_bytes()).hexdigest()}
    report["dwg_hashes"] = dwg_hashes

    # data[cycle_idx][handle] = {...}
    data = []
    for cname in FILES:
        d = tpi.Dwg(str(root / "dwg" / cname))
        hs, _, _ = d.handles()
        objs = d.section("AcDb:AcDbObjects")["data"]
        cyc = {}
        for h in HANDLES:
            off = hs[int(h, 16)]
            rh, ts = read_record(objs, off)
            regions = regions_for(objs, rh, ts)
            cyc[h] = {"offset": off, "size": rh["size"], "mc": rh["mc"],
                      "pair": rh["pair"], "type_code": rh["type_code"],
                      "object_initial_bit": rh["object_initial_bit"],
                      "handle_bit": rh["handle_bit"], "data_end_bit": rh["data_end"] * 8,
                      "text_flag": ts["flag"], "text_start_bit": ts["start_bit"],
                      "text_end_bit": ts["end_bit"], "text_size_bits": ts["size_bits"],
                      "prefix_len_bits": len(regions["prefix"]),
                      "tail_len_bits": len(regions["tail"]),
                      "tv_lengths_chars": [s["chars"] for s in ts["strings"]],
                      "tv_text": [s["text"] for s in ts["strings"]],
                      "regions": regions}
        data.append(cyc)

    report["records"] = []
    for ci, cyc in enumerate(data):
        for h in HANDLES:
            x = cyc[h]
            plen = x["prefix_len_bits"]
            xd = double_from_bits(x["regions"]["prefix"], plen - 64) if plen >= 64 else None
            report["records"].append({
                "cycle": ci, "handle": "0x" + h, "offset": f"0x{x['offset']:04x}",
                "record_size_excl_crc2": x["size"], "mc": x["mc"], "pair": x["pair"],
                "type_code": x["type_code"], "text_flag": x["text_flag"],
                "text_start_bit": x["text_start_bit"], "text_end_bit": x["text_end_bit"],
                "text_size_bits": x["text_size_bits"], "prefix_len_bits": plen,
                "tail_len_bits": x["tail_len_bits"],
                "tv_count": len(x["tv_lengths_chars"]),
                "tv_lengths_chars": x["tv_lengths_chars"],
                "tv13_text": x["tv_text"][13], "tv0_text": x["tv_text"][0],
                "prefix_end_minus_64_double_le": xd,
                "prefix_end_minus_64_matches_authored_X": xd == X[h],
                "prefix_end_minus_128_double_le_if_plen_ge_128":
                    double_from_bits(x["regions"]["prefix"], plen - 128)
                    if plen >= 128 else None,
            })

    # Cross-cycle same-handle analysis.
    stable_all = []
    tail_noise = {}
    tv14_tv15_noise = {}
    for h in HANDLES:
        per_region = {}
        for rname in ["prefix"] + [f"TV{i}" for i in range(18)] + ["tail"]:
            vecs = [data[c][h]["regions"][rname] for c in range(4)]
            sm = stable_and_majority(vecs)
            if sm is None:
                per_region[rname] = {"lengths": [len(v) for v in vecs],
                                     "stable": False, "reason": "length_changed"}
            else:
                mask, major = sm
                pair_ham = [hamming(vecs[a], vecs[b]) for a in range(4) for b in range(a + 1, 4)]
                per_region[rname] = {"bits": len(vecs[0]), "stable_positions": sum(mask),
                                     "varying_positions": len(mask) - sum(mask),
                                     "pairwise_hamming": pair_ham,
                                     "stable": all(mask)}
        tail_noise[h] = {k: v for k, v in per_region["tail"].items() if k != "major"}
        tv14_tv15_noise[h] = {r: per_region[r] for r in ("TV14", "TV15")}
        stable_all.append({"handle": "0x" + h, "regions": per_region})
    report["same_handle_across_cycles"] = {
        "pair_order": ["0-1", "0-2", "0-3", "1-2", "1-3", "2-3"],
        "tail_noise": tail_noise, "TV14_TV15": tv14_tv15_noise,
        "all_handles_stable_regions": [
            r for r in ["prefix"] + [f"TV{i}" for i in range(18)] + ["tail"]
            if all(sm["regions"][r].get("stable") for sm in stable_all)],
    }

    # Majority-cleaned region bits per handle; only for equal-length-across-cycle regions.
    major = {h: {} for h in HANDLES}
    for sm in stable_all:
        h = sm["handle"][2:]
        for rname, info in sm["regions"].items():
            if "stable_positions" not in info:
                continue
            vecs = [data[c][h]["regions"][rname] for c in range(4)]
            # stable_and_majority already verified equal lengths
            major[h][rname] = stable_and_majority(vecs)[1]

    # Within-cycle group differences per region.
    def group_diff(cycle_idx, group):
        out = {}
        for rname in ["prefix", "tail"] + [f"TV{i}" for i in range(18)]:
            mat = []
            for a in group:
                row = []
                for b in group:
                    row.append(hamming(data[cycle_idx][a]["regions"][rname],
                                       data[cycle_idx][b]["regions"][rname]))
                mat.append(row)
            flat = [abs(mat[i][j]) for i in range(len(group)) for j in range(len(group))
                    if i < j and mat[i][j] is not None]
            if flat:
                out[rname] = {"members": group, "within_cycle": cycle_idx,
                              "pairwise_hamming_matrix": mat,
                              "min": min(flat), "max": max(flat),
                              "median": sorted(flat)[len(flat) // 2]}
        return out

    report["within_cycle_groups"] = {
        "height": [group_diff(c, HEI) for c in range(4)],
        "rotation": [group_diff(c, ROT) for c in range(4)],
    }
    # Cross-cycle spread of each group pair's Hamming distance.
    report["group_hamming_across_cycles"] = {}
    for gname, group in (("height", HEI), ("rotation", ROT)):
        rows = {}
        for rname in ["prefix", "tail"] + [f"TV{i}" for i in range(18)]:
            f = [group_diff(c, group).get(rname, {}).get("max") for c in range(4)]
            if any(x is not None for x in f):
                rows[rname] = f
        report["group_hamming_across_cycles"][gname] = rows

    # Region lengths at cycle0 for transparency.
    report["cycle0_region_lengths"] = {
        h: {r: len(v) for r, v in data[0][h]["regions"].items()} for h in HANDLES}

    # Numeric hypothesis tests.
    targets = {"height": HEIGHT, "rotation": ROT_DEG}
    groups = {"height": HEI, "rotation": ROT}
    affine = {}
    for gname, group in groups.items():
        rows = []
        for rname in ["prefix"] + [f"TV{i}" for i in range(18)]:
            if any(rname not in major[h] for h in group):
                continue
            lens = [len(major[h][rname]) for h in group]
            # Use the largest length class with at least min_points handles.
            classes = {}
            for h in group:
                classes.setdefault(len(major[h][rname]), []).append(h)
            ok = [(ln, hs) for ln, hs in classes.items() if len(hs) >= 5]
            for ln, hs in sorted(ok, reverse=True):
                hits = affine_hits({h: major[h][rname] for h in hs}, targets[gname])
                for hit in hits:
                    hit.update({"region": rname, "handles": ["0x" + h for h in hs],
                                "alignment": "start", "length_bits": ln})
                    rows.append(hit)
        # Right-aligned prefix (same end, different lengths; trailing X double is
        # visible at the same end-relative offsets).
        hs = group
        if gname == "height":
            hs = HEI[:5]  # FD lacks trailing X double and has a shorter prefix
        maxlen = max(len(major[h]["prefix"]) for h in hs)
        aligned = {h: [0] * (maxlen - len(major[h]["prefix"])) + major[h]["prefix"] for h in hs}
        for hit in affine_hits(aligned, targets[gname]):
            hit.update({"region": "prefix", "alignment": "end", "handles": ["0x" + h for h in hs],
                        "length_bits": maxlen})
            rows.append(hit)
        affine[gname] = rows
    report["numeric_tests"] = {
        "scope": "majority-cleaned cycle bit regions; integer bit-windows widths 8..64 in MSB/LSB-first order; exact affine fit in listed authored getter target; no trig decomposition or compression decoding tested",
        "affine_integer_hits": affine,
    }

    # Exact float/double hypothesis bit-pattern scan (cycle0 and majority bits).
    float_hits = {}
    for gname, group in groups.items():
        sigs = {}
        for h in group:
            cand = candidates_for(h)
            for rname in ["prefix"] + [f"TV{i}" for i in range(18)]:
                if rname not in major[h]:
                    continue
                hits = float_pattern_hits({h: major[h][rname]},
                                          {h: cand})
                for hit in hits:
                    key = (rname, hit["region_local_bit_offset"], hit["dtype"],
                           hit["endian"], hit["candidate_kind"])
                    sigs.setdefault(key, set()).add(h)
        float_hits[gname] = [
            {"region": k[0], "region_local_bit_offset": k[1], "dtype": k[2],
             "endian": k[3], "candidate_kind": k[4],
             "handles": ["0x" + h for h in sorted(v)],
             "support": f"{len(v)}/{len(group)}"} for k, v in sorted(sigs.items())]
    report["numeric_tests"]["exact_float_pattern_hits"] = float_hits

    # Per-bit channel Pearson correlation with authored value (majority bits),
    # for the same-length subset of each region. High correlation here is only a
    # screening clue, never a field-offset proof.
    bit_channels = {}
    for gname, group in groups.items():
        rows = []
        ys_all = targets[gname]
        for rname in ["prefix"] + [f"TV{i}" for i in range(18)]:
            if rname == "TV13":  # authored UTF-16 text content, not a numeric field
                continue
            if any(rname not in major[h] for h in group):
                continue
            classes = {}
            for h in group:
                classes.setdefault(len(major[h][rname]), []).append(h)
            for ln, hs in sorted(classes.items(), reverse=True):
                if len(hs) < 5:
                    continue
                ys = [ys_all[h] for h in hs]
                my = sum(ys) / len(ys)
                denom_y = math.sqrt(sum((y - my) ** 2 for y in ys))
                for i in range(ln):
                    xs = [major[h][rname][i] for h in hs]
                    mx = sum(xs) / len(xs)
                    denom_x = math.sqrt(sum((x - mx) ** 2 for x in xs))
                    if denom_x == 0:
                        continue
                    r = sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / (denom_x * denom_y)
                    if abs(r) >= 0.8:
                        rows.append({"region": rname, "length_bits": ln,
                                     "local_bit_offset": i, "r": r,
                                     "bits": xs, "handles": ["0x" + h for h in hs]})
        rows.sort(key=lambda x: (-abs(x["r"]), x["region"], x["local_bit_offset"]))
        bit_channels[gname] = rows[:40]
    report["numeric_tests"]["high_correlation_bit_channels_abs_r_ge_0.8"] = bit_channels

    # Derived alphabet observation for the binary text-value streams.
    symbols = {}
    for h in HANDLES:
        row = {}
        for idx in (14, 15):
            # Use the cycle-0 observation, not the majority vote: per-cycle
            # resave noise is itself an observation and majority ties can
            # invent symbols.
            bits = data[0][h]["regions"][f"TV{idx}"]
            ws = [int("".join(str(b) for b in bits[i:i + 16]), 2)
                  for i in range(0, len(bits), 16)]
            ds = [(w >> 8) - 0x24 for w in ws]
            row[f"TV{idx}"] = {
                "word_count": len(ws), "low_bytes": sorted(set(w & 0xFF for w in ws)),
                "high_bytes": sorted(set(w >> 8 for w in ws)),
                "all_digits_in_0_25": all(0 <= d <= 25 for d in ds),
                "even_length": len(ds) % 2 == 0,
                "pair_symbols_if_paired_base26": [(ds[i] - 1) * 26 + ds[i + 1]
                                                   for i in range(0, len(ds) - 1, 2)],
            }
        symbols[h] = row
    report["derived_binary_tv_alphabet_observation"] = {
        "note": "Only an observed alphabet structure, not a decoded field or confirmed compression.",
        "per_handle_TV14_TV15": symbols,
    }

    if args.json:
        print(json.dumps(report, indent=2, ensure_ascii=False))
    else:
        print(f"records: {len(report['records'])}; stable regions across all handles: "
              f"{report['same_handle_across_cycles']['all_handles_stable_regions']}")
        print("affine hits height/rotation:",
              len(affine["height"]), "/", len(affine["rotation"]))
        print("raw float pattern signatures height/rotation:",
              len(float_hits["height"]), "/", len(float_hits["rotation"]),
              "(full-support hits are zero constants; see JSON for all coincidences)")
        print("use --json for the full observation report")


if __name__ == "__main__":
    main()
