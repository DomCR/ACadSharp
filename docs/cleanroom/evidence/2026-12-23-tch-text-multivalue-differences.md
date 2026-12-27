# TCH_TEXT multivalue witness: differential observations and negative numeric results

Date: 2026-12-23. Scope: read-only analysis of the existing native T30
`text-multivalue-witness` fixture. No CAD process, network, old PR, or
disassembly was used. No existing fixture, source file, or prior evidence
document was modified by this analysis.

Machine-readable output is produced on stdout by
[`tch_multivalue_diff.py`](tch_multivalue_diff.py); this report is a distilled
reading of that output and of the earlier
[`2026-12-23-tch-text-matrix-differences.md`](2026-12-23-tch-text-matrix-differences.md).
Anything not marked **observed** below is a candidate or an explicit unknown.

## Reproduce

From the repository root, Windows Bash:

```bash
python docs/cleanroom/evidence/tch_multivalue_diff.py --json > multivalue-report.json
python docs/cleanroom/evidence/tch_multivalue_diff.py
```

The script imports the existing public-source helper
`docs/cleanroom/evidence/tch_payload_inspect.py`, opens the four DWGs in
`eng/cleanroom/fixtures/tianzheng-t30/text-multivalue-witness/dwg/` read-only,
and prints JSON (the first command took about 1.7 s here; roughly 0.46 MB).
The default without `--json` prints a three-line summary. `--root PATH` allows
the same analysis against a copied/compatible fixture. The output begins with
the SHA-256 and byte size of every DWG and has `records`,
`same_handle_across_cycles`, `within_cycle_groups`,
`group_hamming_across_cycles`, `cycle0_region_lengths`, `numeric_tests`, and
`derived_binary_tv_alphabet_observation`. It includes every 48 record-level
offset/bit span and every region hamming matrix, so the compressed tables below
can be checked without trusting this prose.

## Fixture and handles (observed input)

`manifest.json` lists 26 artifacts excluding itself and declares the public
authoring witness. The four cycle files are:

| cycle | file | bytes | sha256 (short) |
|---|---|---|---|
| 0 | `cycle0-after-convert.dwg` | 23871 | `5f2d2f12…` |
| 1 | `cycle1-reopen-resave.dwg` | 23871 | `fa343ede…` |
| 2 | `cycle2-reopen-resave.dwg` | 23903 | `3ce9d5ad…` |
| 3 | `cycle3-reopen-resave.dwg` | 23871 | `b819f68c…` |

Full hashes are in the generated JSON. The README/observations state that
cycles 0–1 have only two-ULP getter drift, cycles 1–3 have identical getters,
and cycles 2–3 are not byte-identical files. The objects are 12 `Text` records
converted together by native T30 `TTextConv`; the public probe's
`--read-tch-text` exposes opaque/unsupported placeholders rather than these
fields.

* **Rotation group**, handles `0x00F2`…`0x00F7`: getter rotation
  90, 45, 30, 15, 5, 0 degrees; getter height 350; content length 13
  (`ROT 090 PROBE` etc.).
* **Height group**, handles `0x00F8`…`0x00FD`: getter heights
  700, 400, 350, 300, 200, 100; getter rotation 0; content length 18
  (`HEIGHT 70000 PROBE` etc.).
* All have style `Standard`, layer `0`, authored width factor 1, oblique 0;
  height getter = authored plain height/100. Even handles have
  authored insertion Y = 2,500,000 and odd handles Y = 0; X is
  16,500,000 down to 1,500,000 in 1,500,000 steps (FD is at X = 0).

All 12 handles resolve uniquely in every cycle to TCH_TEXT records.
**Observed:** every record has pair=1, group type code 509, `mc`=54, text-stream
flag=1 and exactly 18 TV strings. The record-local channel model is:

`prefix | TV0 | TV1 | … | TV17 | tail`

where `prefix` starts at `rh["object_initial_bit"]` and ends at the text-stream
start, each TV is a 16-bit-per-character bitstream starting at its own bit
address, and `tail` is the 71 bits after the last TV (17 gap bits + 54-bit
handle stream) up to `rh["data_end"]*8`. All are bit-addressed; several prefix
and TV boundaries are not byte-aligned. In cycle 0, for example:

* `0x00F2`: record offset `0x665c`, size 858 bytes excluding 2-byte CRC,
  prefix 357 bits, text stream `[210013, 216449)` bits (6436 bits), tail 71 bits,
  TV lengths in bits/chars: `[72,10,44,40,6,24,5,5,5,5,22,38,6,13,44,40,6,6]`.
* `0x00F8`: offset `0x3aa2`, size 868; same channel layout, TV13 is 18 chars.
* `0x00FD`: offset `0x4b93`, size 848, prefix 229 bits (`X=0`), TV14 is 42
  chars (672 bits) rather than 44 (704 bits).

Record offsets and sizes move between cycles because the object stream is
re-serialized; the channel lengths below are stable per handle. See
`records[]` in the JSON for all 48 absolute offsets and spans.

## Same handle across four cycles: what is stable and what is resave noise

Masks compare bit positions of the four cycle vectors for the same handle
(equal-length channels only). **Observed:** the channels stable at every
position for all 12 handles are exactly:

`prefix`, `TV0`, `TV5`, `TV6`, `TV7`, `TV8`, `TV9`, `TV10`, `TV11`, `TV13`.

* `TV13` is the authored UTF-16 plain text (rotation group length 13, height
  group length 18) and is stable across cycles.
* `TV0` is a stable 72-character opaque string beginning `A@@W…`; TV5–11
  include stable `TDBXDATAMAP_BLOCK_BEGIN_`, `T20d1`…`T20d4`, `BLOCK_END_` and a
  GUID-like marker. These are observed stable constants, not decoded fields.
* `TV1` changes **length** for the same handle across cycles (most lengths 8/10;
  F4 cycle 3 is 6; FD cycle 3 is 8), so it is excluded from positional masks.
  All other TV lengths are constant per handle; TV14 is 672 bits for FD and
  704 for the other 11; TV15 is 640 bits for all.
* Unstable-per-cycle channels: `TV1`, `TV2`, `TV3`, `TV4`, `TV12`, `TV14`,
  `TV15`, `TV16`, `TV17`, and a few tail bits. Equal-length pairwise hamming
  ranges across all 12 handles and cycles: TV1 5–19 bits, TV2 0–14, TV3 0–13,
  TV4 0–13, TV12 1–13, TV14 0–12, TV15 0–13, TV16 0–12, TV17 1–12.
  These are small resave changes, not safe signal without replicate masks.
* **Tail noise narrowed:** the tail is always 71 bits, never the earlier
  79-bit bound for this fixture. Per handle, stable/total tail positions are:
  F2 70/71, F3 70/71, F4 67/71, F5 70/71, F6 70/71, F7 70/71, F8 70/71,
  F9 71/71, FA 70/71, FB 70/71, FC 71/71, FD 69/71. Pairwise same-handle tail
  hamming is at most 4 bits (F4); most handles vary in one position. The prior
  statement “79-bit tail noise” is therefore a superseded bound, not reused here.
* **TV14/TV15 stability:** stable positions across four cycles, out of channel
  length: TV14 F2 693, F3 695, F4 690, F5 690, F6 693, F7 690, F8 691, F9 691,
  FA 694, FB 691, FC 692 (all /704), FD 669/672; TV15 F2 628, F3 627, F4 632,
  F5 626, F6 626, F7 631, F8 631, F9 629, FA 628, FB 627, FC 627, FD 626 (/640).
  Thus TV14/15 contain a stable majority plus roughly 0–14 noisy positions per
  handle. The script keeps the per-position majority only for candidate screening;
  a majority can invent a symbol when cycles disagree, so alphabet observations
  below deliberately use cycle 0 raw bits.

## Width/oblique candidates from the earlier matrix

The earlier report listed conditional exact little-endian doubles for width
factor 0.75/1.25 near record-local bits 171..234 and oblique 15°/π12 near
183..246 in that fixture's prefix. This multivalue witness fixes width=1 and
oblique=0, so those authors' changed bit locations are not exercised here.
The exhaustive pattern scan below finds no float64 occurrence of 0.75, 1.25,
π/12, 1.0, 0.0, any degrees/radians/trig candidate, or authored height/rotation
targets. That is an empty result for this witness, not a refutation of the
earlier conditional candidates (omitted at 1/0 remains a live explanation).
No production interpretation should be promoted from this report.

## Within-cycle groups: which TV fields are associated with which axis

The following are Hamming distances between complete positional channels in the
same cycle (cycle 0 shown; cycles 1–3 are in the JSON). Different lengths
(FD's TV14, TV1) are deliberately not aligned or compared.

**Height group `[F8,F9,FA,FB,FC,FD]`, TV14 cycle 0** (dash = unequal length):

```
        F8   F9   FA   FB   FC
F8       0   52   37   11    8
F9      52    0   53   43   50
FA      37   53    0   36   33
FB      11   43   36    0    7
FC       8   50   33    7    0
```

FD (672 bits) cannot be position-aligned to the 704-bit TV14 of the other
handles; its TV14 is still height-varying by content/length and is retained in
`same_handle_across_cycles`, not assigned a positional scalar here. TV15
within the height group has pairwise max per cycle only `[11,11,9,12]` bits,
which is inside the observed per-handle resave-noise range (3–14 varying bits).
TV14 height-group max pairwise per cycle is `[53,57,53,57]` bits, above that
noise; individual adjacent pairs (e.g. 350 vs 400, 300 vs 350, 300 vs 350, etc.)
may be as small as 7–11 bits and are not individually separable from single-cycle
noise without majority/replicates.

**Rotation group `[F2,F3,F4,F5,F6,F7]`, TV15 cycle 0:**

```
        F2   F3   F4   F5   F6   F7
F2       0   65   44   47   65   66
F3      65    0   49   52   58   63
F4      44   49    0   49   59   70
F5      47   52   49    0   70   49
F6      65   58   59   70    0   59
F7      66   63   70   49   59    0
```

TV15 rotation-group pairwise max per cycle is `[70,69,72,73]`, far above
TV15 noise (≤14 bits in these handles). TV14 also has within-rotation-group
pairwise max `[44,44,49,50]`, above its own noise, so rotation is associated
with TV15 **and a smaller TV14 response**; TV14 cannot be assigned to height
exclusively from this witness. Conversely TV15 varies with height at most 12
bits, which is noise-level. **Derived conclusion:** TV14 is the dominant
height-sensitive binary TV (candidate, not a field offset) and TV15 is the
dominant rotation-sensitive binary TV. No semantic name, scalar encoding, or
byte boundary is proved by a Hamming association.

## Numeric hypothesis tests (all enumerated results are empty or rejected)

The script reports its exact scope in `numeric_tests`:

1. **Integer / fixed-point affine scan.** For each majority-cleaned cycle
   channel (prefix and TV0–TV17 where positional length is equal; TV1 skipped;
   TV13 text included only in this broad scan, not in correlation screening),
   every bit window of widths `{8,12,16,20,24,32,40,48,56,64}` in both
   MSB-first and LSB-first order was decoded and tested for an exact affine
   relation `y = slope*x + intercept` to the authored getter values. Prefix was
   also tested right-aligned by channel end (to align its observable trailing
   coordinate fields despite alternating total prefix length). Height used the
   equal-length set F8–FC plus end-aligned prefix; rotation used F2–F7.
   **Result:** `affine_integer_hits.height = []`,
   `affine_integer_hits.rotation = []`.
2. **Exact float64/float32 pattern scan.** Every local bit offset in prefix and
   each majority channel was searched for the bit patterns of candidates:
   rotation degrees, radians, turns, 400-gradians, sin/cos/tan; height getter,
   authored plain height, /100 and /1000 variants; and constants 0, 1, 0.75,
   1.25, π/12, in both endiannesses. **Result:** zero float64 signatures for
   either group. Every full 6/6-support float32 signature is `0.0` (56
   signatures from zero runs) or another constant; candidates such as
   degrees/radians/height values occur only at support 1/6 and dispersed
   offsets, i.e. single-handle bit-pattern coincidences, not a shared field.
   These coincidences are kept in JSON so the negative conclusion is auditable.
3. **Per-bit channel screening.** For same-length majority channels (TV13
   excluded because its plain text necessarily changes with the authored
   content), the script reports high absolute Pearson correlations. Top height
   hits are TV14 bits 630, 646, 647, 659, 660, 662 with `|r|=0.92`, bits such as
   `[1,0,0,0,0]` or `[0,1,1,1,1]`; top rotation hits are TV14 bits `|r|=0.868`
   with `[1,0,0,0,0,0]`. These are step-function threshold patterns, not
   monotonic scalar bit positions; some are coupled to noise/TV14 geometry.
   They are **screening clues only**, no offset is claimed and no affine or
   multi-bit binary encoding was recovered from them.

Consequently, for this witness: **height and rotation are not decoded into an
offset/width/endian/scale**. The tests cover only simple integer/fixed-point
affine representation and the listed float bit patterns at enumerated widths /
all bit offsets in the channels. They do not cover nonlinear/trig decomposition,
compression/cryptographic transforms, arbitrary fractional bit widths, or fields
split across channel boundaries. No wider numeric search is expected to repair
test 3 without new authoring evidence.

## Derived alphabet observation in binary TVs — explicitly not a decode

Observed from cycle-0 raw bits of TV14/TV15: every 16-bit word has low byte
`0x03` and high byte in `0x24..0x3D`; equivalently each helper character is
U+0324…U+033D (mostly Unicode combining marks, not human text). If
`d = high_byte - 0x24`, then `d` is 0..25 and, for even-length TV14/TV15,
adjacent pairs can be mapped to a derived symbol `(d0-1)*26 + d1`. For example,
cycle-0 F7's TV15 (rotation 0) maps to
`[26,26,26,26,26,26,26,26,26,26,26,26,26,26,26,26,16,27,26,26]`, and F8's TV14
maps to `[…,16,26,26,28,25,29]` after its leading run of 26. Observed mapped
values in TV14/TV15 are restricted to roughly 16–35 rather than the full 0–51.
**This is an observed alphabet/layout candidate only.** The behavior of that
mapping is not established as base-26/base-52, base-64, compression, or a
numeric field; arbitrary big-endian-digit/6-bit/52-base packings look
unstructured and are not claimed as decoded values. Pairing is invalid on TV1
(odd lengths occur), and resave noise can change symbols.

## What is observed, derived, and still unknown

**Observed:** all 12 native TCH_TEXT records are locatable per cycle with
explicit handle, group code 509, record offset/size, exact bit span, 18 TV
bitstream spans, stable plain text at TV13, exact trailing little-endian
IEEEE-754 double `X` at record-local `[prefix_len-64, prefix_len)` for the 44
non-FD records (all four cycles), and the 18-channel layout above. Prefix
lengths are stable per handle (`[F2..FD] = 357,293,357,293,357,293,357,293,357,293,357,229`);
all prefix bits are stable across cycles. For any cycle-0 handle the end-64
double equals the manifest's X: 16500000, 15000000, 13500000, 12000000,
10500000, 9000000, 7500000, 6000000, 4500000, 3000000, 1500000 for F2–FC, and
FD has no such trailing double because X=0 and its prefix is shorter. Prefix
bits outside its handle-dependent bits and the trailing X double do not vary
with height/rotation in the equal-length group comparisons.

**Derived candidates:** TV14 primarily correlates with authored height; TV15
primarily correlates with rotation; TV14 has a secondary rotation response;
the trailing X double and the stable bit-stream boundaries above are reliable
locations; binary-TV pairing to 26 digits and then pairs to 0–51 symbols is a
reproducible alphabet transformation. Prefix Y encoding is **not** established:
the `prefix_len-128` double is not Y (for even handles it decodes to
`4.414444531257512e-192`, odd handles not Y; output JSON shows these values).
Do not refer to a Y double field.

**Unknown / cannot prove here:** semantic field names or scalar layouts for
height and rotation; whether TV14/TV15 are stored geometry, a font/shaping/
outline cache, or a derived encoded blob; the meaning of TV0/TV1–4/TV5–12/
TV16–17 and prefix bits other than X; Y encoding; whether small Hamming
differences in TV2–4 etc. affect any semantic value; why resave changes a few
bits in TV14/15 and tail; whether an unenumerated/nonlinear/compressed encoding
contains the values; width/oblique conditional offsets under width=1/oblique=0.
The public probe JSON's unknown-entity projection still cannot expose raw
payloads, but this read-only helper does expose the decoded record bit ranges
needed for this experiment; a minimal future probe diagnostic should export
the same raw record payload span and per-TV bit spans (not only handle/name).

## Next minimum discriminating experiment (handoff to matrix owner)

1. **Same-file, one-factor authoring in one native T30 session** with fixed
   insertion X/Y, style/layer, content length and all non-target attributes,
   varying only height (e.g. 350, 351, 352, 340, 360 and one fractional height)
   and separately only rotation (0, 1, 2, 10, 45, 90, negative and >90). Audit
   getter values. This separates TV14/15 signals from X/handle/allocation drift
   and tests scalar linearity on more than one point per step.
2. **Single-bit / one-step perturbation test on TV14 and TV15:** if changing
   height by one unit causes a localized few-bit change, inspect integer/fixed
   window at that locus; if it causes widespread structured bit changes, test
   candidate encodings/geometry caches instead of asserting a double/float.
   Author at least two independent drawings with identical inputs to measure
   the resave/allocator noise floor; use majority masks across more than four
   reopens if needed.
3. **Alphabet/encoding discrimination:** decode TV14/TV15 as 6-, 8-, 12-, 16-
   and 26-digit packed streams from several heights/rotations and compare where
   differences localize. Only promote an encoding if it predicts held-out
   multivalue points (`holdout` error) and survives reopen noise.
4. **Width/oblique closure:** author the same multivalue grid with width factor
   0.75 and 1.25 and separately oblique 15° while keeping plain height/rotation
   fixed, and compare the previously reported prefix double positions with raw
   bits; absence at 1.0/0 remains conditional-field evidence until then.
5. **Probe diagnostic:** add a read-only raw diagnostic returning record handle,
   object offset, raw record bit span, text-stream start/end, and each TV's
   bit span + raw bits, so any candidate above can be checked without relying on
   helper-private code. Until then, `tch_multivalue_diff.py --json` is the
   reproducible read-only reference for this fixture.
