# Native T30 text slices: review scope and limits

This change is an **opt-in, read-only** reader increment for two native
AutoCAD AC1032 entities produced by Tangent T30. Both options default to
`false`; enabling one does not enable the other or reclassify ordinary
AutoCAD text, and `KeepUnknownEntities` remains independent.

## What is decoded

| Native DXF class | Option | Stored fields exposed | Remaining private payload |
| --- | --- | --- | --- |
| `TCH_TEXT` (`TDbText`) | `DwgReaderConfiguration.ReadTchTextEntities` | `Value`, `Height` in drawing units, `Rotation` in radians | Opaque; exposed only as a read-only raw snapshot and `Partial` read state |
| `TCH_MTEXT` (`TDbMText`) | `DwgReaderConfiguration.ReadTchMTextEntities` | `Value` copied exactly from the native `TV[13]` UTF-16LE stream, preserving embedded and trailing separators | Opaque; no height, rotation, width, alignment, colour or formatting property is exposed |

The native class definition must match `AC1032`, `IsAnEntity`, the exact DXF
name and C++ class name above. Other versions, other Tangent objects and
malformed/truncated payloads are not decoded by these slices. Neither carrier
is a `TextEntity` or `MText`, and neither is writable: DWG and DXF writers
reject them before mutating document classes.

`TCH_MTEXT` is deliberately raw text only. The numeric-looking slots use a
character transport also seen in `TCH_TEXT`, but their values are not stable
across repeated same-handle saves. The TCH_TEXT height/rotation extraction is
therefore not reused or guessed for TCH_MTEXT. See
[the MTEXT transport evidence](evidence/2026-12-23-tch-mtext-scalar-transport.md).

## Native evidence and tests

The fixtures under `eng/cleanroom/fixtures/tianzheng-t30` are small native
files written by T30 in this project's investigation, not hand-assembled
payloads. The TCH_TEXT cases cover integer/fractional and signed values plus
a height/rotation holdout manifest. The raw TCH_MTEXT cases cover a native
main drawing, a mixed TCH_TEXT/TCH_MTEXT/plain TEXT document, and two
same-handle objects over three reopen/resave cycles with trailing CRLF.

`TchTextReaderTests` and `TchMTextReaderTests` read through the public
`DwgReader.Read` path. They verify default-off routing, independent opt-ins,
exact class-definition matching, public read-only contracts, decoded values,
native fixture hashes, malformed payloads and writer rejection.

From the repository root (verified with .NET 9):

```bash
dotnet test src/ACadSharp.Tests/ACadSharp.Tests.csproj -f net9.0 \
  --filter "FullyQualifiedName~TchTextReaderTests|FullyQualifiedName~TchMTextReaderTests"
# 24 passed

dotnet test src/ACadSharp.Tests/ACadSharp.Tests.csproj -f net9.0 --no-restore
# 3143 passed, 3 pre-existing skips, 0 failed
```

Detailed scope, negative evidence and reproducibility commands:

- [TCH_TEXT typed slice](TCH_TEXT_TYPED_SLICE.md)
- [TCH_MTEXT raw-text slice](TCH_MTEXT_RAW_TEXT_SLICE.md)
- [MTEXT scalar transport and save-stability](evidence/2026-12-23-tch-mtext-scalar-transport.md)

## Not claimed

This is not a complete Tangent reader: walls, tables, doors/windows, older
T3/TCH formats, geometry/rendering parity, business drawings, other target
frameworks and round-trip writing remain outside the delivered contract.
