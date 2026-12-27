# T30 native `TCH_MTEXT` small multivalue pilot

Status: **partial pilot — two real native `TCH_MTEXT` objects in one DWG, three serialization cycles**.
This is independent black-box evidence from task-owned AutoCAD 2021 + T30. It does not change the original fixtures or any prior evidence, and it is not a claim of source-format reconstruction.

## What was authored

`dwg/pilot-seed.dwg` contains exactly two top-level model-space objects. Both are `TDbMText` through the vendor ActiveX getter and `TCH_MTEXT` in native `LIST`.

| handle | authored slot values (native T30 多行文字 dialog) | ActiveX native getters | native `LIST` fields | AABB (model space, read-only) |
|---|---|---|---|---|
| `359` | 字高 `300`, 页宽 `12000`, 行距系数 `0.4`, 转角 `0`, 对齐 `左对齐`, style `Standard` | `Height=300.0`, `Rotation=0`, `Alignment=左对齐`, `Layer=PUB_TEXT` | content `MTEXT PILOT 基准`; style `Standard`; width `12000.0P`; height `300.0P`; rotation `0`; line spacing `120.0P`; layer `PUB_TEXT`; scale `100` | min `[3750, -21595.7446808511, 0]`, max `[257393.617021277, 6808.51063829787, 0]` |
| `35A` | 字高 `700`, 页宽 dialog default `200`, 行距系数 `0.4`, 转角 `0`, 对齐 not explicitly selected (observed `两端对齐`) | `Height=700.0`, `Rotation=0`, `Alignment=两端对齐`, `Layer=PUB_TEXT` | content `MTEXT PILOT 基准`; style `Standard`; width `200.0P`; height `700.0P`; rotation `0`; line spacing `280.0P`; layer `PUB_TEXT`; scale `100` | min `[13454.6582096441, -524434.055076307, 0]`, max `[31991.2435754977, 24706.0158456788, 0]` |

The second row is intentionally reported as a **bundle of changes**, not as an isolated height oracle: it differs in height, paragraph width, absolute line spacing (`0.4 × height`), and alignment. Native `LIST` gives the most complete field readback; ActiveX on this vendor object supports `Height`/`Rotation`/`Alignment`/`Layer` but rejects `TextString`, `Width`, `LineSpacingFactor`, `StyleName`, `InsertionPoint`, and `AlignmentPoint` as unknown names. The AABB is a visual extent observation, not a parsed field and not a substitute for an insertion anchor.

## Authoring route (public commands/UI only)

1. Task-owned AutoCAD/T30 was launched through its normal desktop launcher. A fresh scratch drawing was used; no original fixture was modified.
2. AutoCAD ActiveX `ModelSpace.AddText` authored a plain `AcDbText` carrier with content `MTEXT PILOT 基准`. T30 `TTextConv` on the selected carrier produced a native `TCH_TEXT` seed (`2B7`, shown by native `LIST`).
3. The vendor Text/Table → `文字提取` dialog was set to `单行/多行文字` + `转多行文字`. AutoLISP `sssetfirst` selected only seed `2B7`; `TTextraText` opened the native T30 `多行文字` dialog **prefilled** with the carrier content.
4. The native dialog's fields were set through UI Automation (`行距系数`, `页宽`, `字高`, `转角`, and alignment list items). `确定` followed by a canvas click created each new native `TCH_MTEXT`. The temporary `TCH_TEXT` seed was deleted before saving, leaving only handles `359`/`35A`.
5. The scratch file was saved as `pilot-seed.dwg` (cycle 0), then closed. The public verification script reopened it from disk, read native getters and AABB twice, and `SaveAs` produced cycle 1; it likewise reopened cycle 1, read twice, and saved cycle 2; finally it reopened cycle 2 and read again. Files are byte-different between saves (`pilot-seed.dwg` 27628 bytes; cycles 1/2 each 27660 bytes, different SHA-256), while both object getters, AABBs and native `LIST` semantics repeat. See `observations/cycle1.json`, `observations/cycle2.json`, `observations/cycle2-final-reread.json`; `bboxTwoReadsEqual` is true for both objects at every read. Both native LIST logs (`logs/cycle0-LIST-native.txt`, `logs/cycle2-LIST-native.txt`) are byte-identical after removing interactive pager prompts.

## What is not established / failed experiments

- **Only two native values** were authored. This is not a full matrix: non-zero rotation, multiple alignment/style/layer values, ASCII-only or other non-ASCII content, and embedded multi-line separators were **not** collected. Both objects happen to contain the same single-line Chinese carrier content. No ordinary `AcDbMText` is mislabeled as T30.
- **Single-factor separation is not achieved**: `35A` changes height, page width, absolute line spacing and alignment together. The geometry and formatting relation is therefore only a multivalue pilot; differential field attribution needs a new controlled run.
- **Direct text entry into an empty vendor multiline dialog failed.** CUA window-directed `typeText`, `paste`, and single-key `pressKey` did not change the RichEdit document (empty document value, blank screenshot). No registry/license/security settings were changed. The successful route reused a `TTextraText` dialog prefilled from a native `TCH_TEXT` carrier; the prefilled text itself was not edited.
- The first placement attempt after confirming the vendor dialog timed out back to an idle prompt, and a later typed-coordinate placement exited before accepting the coordinate. The successful placement used one CUA canvas click. Failed command-line coordinate text (`750000,0` → `未知命令“750000,0”`) was not used as geometry evidence. One AABB read of the initial pilot before a later retry is not used; only the final two-object DWG readings are recorded here.
- `Height`, AABB width and `LIST` values are reported in the vendor's native units without conversion. The internal field encoding, relationship to the raw stored values, and any text-rectangle or insertion-point representation are **unknown**; no claim beyond observable getter/LIST geometry is made.
- Public ACadSharp probe outputs for these custom objects are not included in this small pilot; native T30 getters/AABB/`LIST` are the direct observations.

## Reproduce / validate

`manifest.json` lists every deliverable except itself with byte length and SHA-256. `scripts/reopen-resave-mtext-pilot.ps1` is the public-COM repeatability script (run from repository root with Windows PowerShell; it closes only the active task-owned pilot and AutoCAD was closed after evidence collection). `logs/` may match repository ignore rules; if integrating evidence, force-add only the intended new log files. No git staging/commit was performed here.
