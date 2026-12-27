# TCH_MTEXT AC1032 raw-text slice

This is a deliberately narrow read-only increment on top of the typed
`TchText` slice. It is opt-in through
`DwgReaderConfiguration.ReadTchMTextEntities`; the default keeps TCH_MTEXT
hidden, and `KeepUnknownEntities` still exposes `UnknownEntity` independently.
`ReadTchTextEntities` and `ReadTchMTextEntities` are separate switches.

## Decoded contract

Only an AC1032 entity whose class definition has `DxfName == "TCH_MTEXT"` and
`CppClassName == "TDbMText"` is routed to `TchMText`. When its private payload
passes the checks below, `ReadState` is `Partial`
(`TchMTextReadState.RawText`) and the entity exposes:

| Property | Meaning |
| --- | --- |
| `Value` | Native `TV[13]` Unicode text, preserving every embedded or trailing line separator exactly as stored |
| `HasRawPayloadSnapshot`, `RawPayloadLength` | Public read-only indication and byte count of the retained opaque payload |
| `RawPayloadSnapshot`, `RawPayloadBitLength` | Internal test/diagnostic access to the retained opaque payload |

No height, rotation, position, width, style, alignment, colour, bounding box,
or transform semantics are exposed. `TchMText` is not a `TextEntity` or
`MText`, has no public setters, and both DWG and DXF writers reject it before
mutating document classes.

`Value` is the stored native stream, not a normalised display string. The five
archived drawings contain eight native TCH_MTEXT objects with two different
line conventions:

- `t30-native-tch-mtext-AC1032.dwg` (`0xE1`): embedded `CR CR LF` separators,
  no trailing newline;
- `t30-native-text-mixed-AC1032.dwg` (`0x361`): the same embedded convention;
- the three save cycles under `text-mtext-multivalue-witness/dwg/`, two
  objects in each (`0x359`, `0x35A`): trailing `CR LF`.

No decoder rewrites either convention. Callers must not equate `Value`
byte-for-byte with `LIST`/Notepad display text.

## Verified checks and limits

The text stream uses the same DWG flag and little-endian bit-size framing
already independently verified for `TchText`, followed by length-prefixed
UTF-16LE string slots. This slice accepts only the observed 20-slot layout,
returns `TV[13]`, and rejects malformed UTF-16, truncated/oversized frames,
missing stream flags, or other slot counts. The decoder never transforms the
numeric slots or claims they are unrelated to text formatting.

Native evidence for these boundaries is in
[the TCH_MTEXT record structure](evidence/2026-12-23-tch-mtext-record-structure.md)
and
[the multi-value save-cycle pilot](evidence/2026-12-23-tch-mtext-multivalue-pilot-structure.md).
The pilot records repeated same-value saves and several intentionally bundled
property changes; it does **not** isolate MTEXT height, rotation, width,
alignment, or other numeric fields. Those fields remain opaque rather than
guessed from TCH_TEXT.
The follow-up
[MTEXT scalar transport and save-stability probe](evidence/2026-12-23-tch-mtext-scalar-transport.md)
shows that the TCH_TEXT numeric character alphabet also maps MTEXT
numeric-looking slots to digits/`U`/`T`, but three slots change across
same-handle saves while authored height and rotation stay fixed. This is
negative evidence against reusing the TCH_TEXT height/rotation extractor; it
does not add any MTEXT numeric property.

`TchMTextReaderTests` reads all five committed native drawings through the
production public `DwgReader.Read` path and checks the exact raw strings,
independent opt-in routing, class-definition filter, public contract, payload
rejection paths, and DWG/DXF writer guards. It makes no claim of complete
TCH_MTEXT semantics, older DWG versions, round-trip writing, rendering
equivalence, or business-drawing acceptance.
