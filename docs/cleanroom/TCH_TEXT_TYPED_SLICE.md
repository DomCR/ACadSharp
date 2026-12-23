# TCH_TEXT AC1032 typed subset

This increment replaces the opaque-only `TchText` carrier with a deliberately
small read-only semantic slice. It remains opt-in through
`DwgReaderConfiguration.ReadTchTextEntities`; the default keeps the class hidden,
and `KeepUnknownEntities` still exposes `UnknownEntity` independent of opt-in.

## Decoded contract

Only `TCH_TEXT` / `TDbText` class definitions on AC1032 are routed to `TchText`.
When the private payload passes the checks below, `ReadState` is `Partial`
(`TchTextReadState.TextHeightRotation`) and the entity exposes:

| Property | Meaning |
| --- | --- |
| `Value` | Native `TV[13]` text, including Chinese and mixed ASCII content |
| `Height` | Native height in drawing units |
| `Rotation` | Native rotation in **radians**, matching `TextEntity.Rotation`; the T30 property palette reports degrees |

No setters, writer support, bounding box, or transform implementation are
added. Ordinary `TEXT` and `MTEXT` decoding is unchanged; `TCH_MTEXT` stays
`UnknownEntity`. A malformed, truncated, or unsupported payload stays
`Unsupported` with null semantic properties and its original raw snapshot.

## Verified native encoding

The decoder is derived from controlled T30-Arch v30 / AutoCAD 2021 saves in
which one native property was changed on a single `TDbText` (handle `0x2B6`).
It is not derived from PR #1310 implementation code. The detailed experiment
trail lives in [the native payload differences](evidence/2026-12-23-tch-text-multivalue-differences.md),
[the text witness](evidence/2026-12-23-tianzheng-t30-text-witness.md), and the
native evidence directories. Three rules matter:

1. The text stream is located by the existing DWG flag rule: the last payload
   bit flags a stream, the two little-endian bytes 16 bits before the handle
   area hold its bit size, and records are MSB-first packed UTF-16LE code
   units. Numeric TV slots are encoded as pairs of characters from the native
   `U+0324`–`U+033D` alphabet in base 26, XOR `0x34`; values 0–9 are digits,
   29 is `T`, and 30 is `U`.
2. `TV[14]` is a 16-digit decimal fraction, `U`, then a variable suffix. After
   reversing the suffix, position 1 followed by positions 3..end is the decimal
   whole part; reversing the prefix supplies the fractional digits. This
   covers fractional and five-digit integer heights.
3. `TV[15]` is a 16-digit fraction in radians plus an integer-valued suffix.
   The fraction encodes only the non-negative decimal fractional component.
   A positive suffix removes two key-material positions; its reversed digits
   are the integer radian part. A negative suffix uses a `T` marker, followed
   by a trailing key digit; its reversed preceding digits are the integer part.
   Signs apply to the combined radians value. Do not interpret the suffix as
   integer degrees.

## Portable regression evidence

`eng/cleanroom/fixtures/tianzheng-t30/text-decoder-witness/manifest.json`
records the SHA-256, handle, requested and expected values for 66 committed
native drawings (67 files including the manifest):

- 11 height holdouts: integers, fractions, and `10000.01`;
- 55 rotation holdouts: 0.5°–3600°, negative values, repeated saves, integer
  and half-integer radians.

`TchTextReaderTests` verifies every file hash and decodes every drawing through
the production `DwgReader` path. The existing baseline/mixed fixtures also
verify the original raw length (842 bytes), preserved Layer/Owner/Class
metadata, opt-in gating, and no writer side effects. Passing means these
fields match the requested native values within a floating-point tolerance;
it does not claim complete TCH semantics, older DWG versions, TCH_MTEXT,
round-trip writing, or native rendering equivalence.
