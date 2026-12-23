# T30 TCH_TEXT 变化矩阵：记录内位级差异与字段候选（2026-12-23）

## 结论摘要

本报告只使用仓库内已落盘的真实 T30 输出、`observations/matrix-summary.json` 和只读二进制检查。没有运行 CAD、没有联网、没有修改生产源码或 fixtures。分析对象是 `text-geometry-witness/matrix/tch-output/*.dwg` 的 **TCH_TEXT**（不是 TCH_MTEXT）。

1. **可复现定位**：13 个矩阵 DWG 中都能唯一定位到 TCH_TEXT record（18 个 bit-packed “TV” 项，`TV[0]` 以 `A@@W` 开头，`TV[13]` 等于期望文本）。`base` 的 TCH_TEXT handle=`0xE7`、record type=509、record 866 B、data byte span `[0x47DF,0x4B41)`；style 变体因新增样式使 handle 后移到 `0xE8`、record 起始后移 68 B。其余变体 handle 仍 `0xE7`。参见下方逐项表与 helper 输出。
2. **噪声基线已量化**：`base` 与 `base-repeat` 是同一输入两次保存；两条 TCH_TEXT 中 **79 bit 不同**（共 6928 bit），且 **全部落在 text-stream 内的二进制样 TV 项**（TV1/2/3/4/12/14/15/16/17）；text-stream 之前的 357 bit、TV13 文本、handle 区及尾部均 0 差异。因此在这些二进制样 TV 项里看到几个到十几个 bit 的差异 **本身不是字段证据**；长度变化和显著超过噪声的差异才有信息量。
3. **高置信字节候选（已直接命中 IEEE-754）**：
   - `widthfactor-075`：record-local bit **171..234** 的 64 bit 是 little-endian double 的精确位型 `00 00 00 00 00 00 E8 3F` = **0.75**。
   - `widthfactor-125`：同一位置 `00 00 00 00 00 00 F4 3F` = **1.25**。
   - `oblique-15`：record-local bit **183..246** 是 little-endian double `65 73 2D 38 52 C1 D0 3F` = **π/12 rad（15°）**。
   - 两者都在 text-stream 前的数据里，且不是 byte-aligned。整个 TCH_TEXT record 的任意 bit 位置扫描中，受控值 350/300/200/700/30/15/0.75/1.25/π-6/π-12/tan15°/sin30/cos30 的 double/float（LE/BE）只命中这三条。**width factor/oblique 的数值表达为已观察事实；位170附近及后续额外结构含义未证明。**
4. **TV13 是明文文本数据，且就是唯一稳定的可读内容位置**：所有非 content 变体的 TV13 数据 bit 完全相同；内容变体的 TV13 长度分别 1/36/18 UTF-16LE 字符（16 bit/字符），与 `TV[13]` 文本完全一致。record 长度差可由 TV13 长度差和 TV1 的长度变化精确对账（见 §3）。
5. **Height / Rotation 尚未拿到数值编码**：`height-200/700`、`rotation-30` 的 text-stream 之前 357 bit 与 base **完全相同**，TV13 内容也相同；变化在二进制样 TV 项里。相对 base-repeat 的 79-bit 噪声，`rotation-30` 在 **TV15 有 66 bit 差异**（噪声 7；640-bit 数据），是最强的候选关联；`height-200/700` 在 **TV14 有 28/30 bit 差异**（噪声 8；704-bit 数据），height-200 vs height-700 的 TV14 也差 24 bit（噪声 8）。但这只能称为 **候选载体/关联**：TV14/15 的编码（位压缩、定点、压缩/专有编码、还是派生几何）未解码，不能写成“TV14=字高”“TV15=角度”。
6. **Layer/Style 有 handle 层证据**：只有 layer 变体把第一个 handle-stream 引用从 `0x54` 改为 `0xBB`（前缀 357 bit 与 base 相同）；只有 style 变体把第二个引用从 `0x55` 改为 `0xE1`，同时前缀仅 bits 22..25 不同、record handle 从 `0xE7` 移到 `0xE8`。把它解释为 layer/style handle 与对照吻合，但本报告未独立解析 layer/style 表记录名称。
7. **TV1（以及可能其他二进制样 TV 项）不是干净的几何专用字段**：`height-200/700`、`style-VARSTYLE`、`layer-PUB_TEXT`、`oblique-15`、`content-long/nonascii` 都各自把 TV1 的 length 从 8 个 16-bit 单元变成 10 个（或 `widthfactor-125` 变成 6 个）；`layer-PUB_TEXT` 在几何不变时也出现该长度变化。它更像随保存状态/派生数据变化的 bit-packed 缓冲区，不能作为单一属性的 field offset。
8. **仍缺的关键证据**：同一次 T30 保存中只变一个属性的多值序列（尤其 Height、Rotation）、同 DWG 内多实体的重复保存（区分确定性与保存噪声）。目前没有足够数据解出 TV14/15 的数值变换，也没有给出完整 TCH_TEXT schema。完整边界见 §7，最小下一步实验见 §8。

---

## 1. 工件、坐标约定与复现命令

- 输入目录：`eng/cleanroom/fixtures/tianzheng-t30/text-geometry-witness/`
- 期望值/控制表：`observations/matrix-summary.json`（13 个 variant，JSON list）。
- 真实 TCH DWG：`matrix/tch-output/<id>.dwg`（真实 T30 authoring witness 输出；本阶段只读）。
- 只读 helper：
  - `docs/cleanroom/evidence/tch_payload_inspect.py`（既有 record/TV/handle 读取模块）
  - `docs/cleanroom/evidence/tch_matrix_diff.py`（本次新增的矩阵差分/可复现计算脚本）
- 复现（Windows PowerShell / 普通 shell）：

```bash
cd /path/to/ACadSharp
python docs/cleanroom/evidence/tch_matrix_diff.py
python docs/cleanroom/evidence/tch_matrix_diff.py --json > tch_matrix_diff.json
python docs/cleanroom/evidence/tch_payload_inspect.py eng/cleanroom/fixtures/tianzheng-t30/text-geometry-witness/matrix/tch-output/base.dwg --sections
```

`tch_matrix_diff.py` 只依赖 Python 标准库和同目录 `tch_payload_inspect.py`。它会自动找 TCH_TEXT record；如换到别的 T30 matrix，需同时更新 `DEFAULT_IDS` 或按该脚本中 `record_for()` 的条件（18 TV、`A@@W` 开头、TV13==期望 content）定位。

**位坐标约定**：除非特别标注 “absolute”，本文所有 bit 偏移都是 **record-local bit**，0 = `record_header()['data_start'] * 8`，即 type-code 起始处（对 base 为绝对 bit 147192 = 字节 18399 = `0x47DF`）。bit i 位于字节 `i//8` 的 `0x80 >> (i%8)`（bit0 为 MSB）；数据在 bitstream 内按 MSB-first 读取。absolute bit 偏移由 `record data_start*8 + record-local bit` 得到。字节内不是 byte-aligned 的字段不能用普通整数直接按字节指针读。

base 的 record 摘要：文件 `matrix/tch-output/base.dwg`，record offset `0x47DC`，data span `[0x47DF,0x4B41)`（866 B = 6928 bit），handle=`0xE7`，type_code=509，其中：

- record-local `[0,357)`：text-stream 之前的 357 bit；
- record-local `[357,6857)`：6500-bit text stream（从 handle 尾部长度字段反推得到；helper 的 `text_stream_layout` 自洽消耗到 `end_bit`）；
- record-local `[6857,6928)`：尾部 71 bit，其中前 17 bit 位于 text-stream end 与 handle 起点之间，后 54 bit（`mc=54`）是 handle 区。

---

## 2. 定位结果（全部 13 个 DWG）

表中 `bits`=record data 总位数，`prefix`=TV text-stream 前位数，`text`=text-stream 的 record-local `[start,end)`，`TV13 chars`=第 13 项长度。全部 `pair=1, mc=54, type_code=509`；除 style 外均 `handle=0xE7`。绝对偏移随 DWG 中更早对象的变化而移动；用 helper 的 `--json` 可得到每项精确 `data_start/data_end`。

| id | handle | record bits | prefix bits | text local span | TV13 chars |
|---|---:|---:|---:|---:|---:|
| base | 0xE7 | 6928 | 357 | [357,6857) | 19 |
| base-repeat | 0xE7 | 6928 | 357 | [357,6857) | 19 |
| content-short | 0xE7 | 6640 | 357 | [357,6569) | 1 |
| content-long | 0xE7 | 7232 | 357 | [357,7161) | 36 |
| content-nonascii | 0xE7 | 6944 | 357 | [357,6873) | 18 |
| height-200 | 0xE7 | 6960 | 357 | [357,6889) | 19 |
| height-700 | 0xE7 | 6960 | 357 | [357,6889) | 19 |
| rotation-30 | 0xE7 | 6928 | 357 | [357,6857) | 19 |
| widthfactor-075 | 0xE7 | 7000 | 429 | [429,6929) | 19 |
| widthfactor-125 | 0xE7 | 6968 | 429 | [429,6897) | 19 |
| oblique-15 | 0xE7 | 7032 | 429 | [429,6961) | 19 |
| style-VARSTYLE | **0xE8** | 6960 | 357 | [357,6889) | 19 |
| layer-PUB_TEXT | 0xE7 | 6960 | 357 | [357,6889) | 19 |

base 的 18 个 TV 项精确 record-local 位置如下（`prefix` 是该 TV 长度前缀起点，`data` 是 16-bit 单元数据范围；absolute 列仅对 base.dwg）：

| TV | prefix local | chars | data local | data absolute |
|---:|---:|---:|---:|---:|
| 0 | 357 | 72 | [367,1519) | [147559,148711) |
| 1 | 1519 | 8 | [1529,1657) | [148721,148849) |
| 2 | 1657 | 44 | [1667,2371) | [148859,149563) |
| 3 | 2371 | 40 | [2381,3021) | [149573,150213) |
| 4 | 3021 | 6 | [3031,3127) | [150223,150319) |
| 5 | 3127 | 24 | [3137,3521) | [150329,150713) |
| 6 | 3521 | 5 | [3531,3611) | [150723,150803) |
| 7 | 3611 | 5 | [3621,3701) | [150813,150893) |
| 8 | 3701 | 5 | [3711,3791) | [150903,150983) |
| 9 | 3791 | 5 | [3801,3881) | [150993,151073) |
| 10 | 3881 | 22 | [3891,4243) | [151083,151435) |
| 11 | 4243 | 38 | [4253,4861) | [151445,152053) |
| 12 | 4861 | 6 | [4871,4967) | [152063,152159) |
| 13 | 4967 | 19 | [4977,5281) | [152169,152473) |
| 14 | 5281 | 44 | [5291,5995) | [152483,153187) |
| 15 | 5995 | 40 | [6005,6645) | [153197,153837) |
| 16 | 6645 | 6 | [6655,6751) | [153847,153943) |
| 17 | 6751 | 6 | [6761,6857) | [153953,154049) |

**置信度：高（observed bytes + 自洽边界）**。TV 解析与 text-stream 起止 bit 是 helper 对 bitstream 的解析结果；各 variant 都解析为 18 项并精确到 end_bit。注意：TV 项名字只是该 helper 的 bit-packed “字符串”读法，不意味着每一项都是可读 UTF-16 文本（见 §4）。

---

## 3. 噪声基线与内容（TV13）对账

### 3.1 base vs base-repeat

- 两 record 均 6928 bit；不同 bit **79**。
- text-stream 之外差异：**0**（prefix `[0,357)` 相同，尾部 71 bit 相同，handle refs 相同）。
- 79 bit 全在 TV 数据区，按 TV 项分解（排除长度前缀）：

| TV | 1 | 2 | 3 | 4 | 12 | 14 | 15 | 16 | 17 | 合计 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 差异 bit | 19 | 3 | 11 | 9 | 8 | 8 | 7 | 5 | 9 | 79 |

TV0、TV5–11（`TDBXDATAMAP_BLOCK_BEGIN_`、`T20d1..4`、`TDBXDATAMAP_BLOCK_END_`、GUID）、**TV13 内容**在这两次保存中均 0 bit 差异。结论：TV1/2/3/4/12/14/15/16/17 的解码数据存在保存级不稳定性；后续比较中其 0–19 bit 的小差异不能单独当信号。

### 3.2 内容控制对 TV13 的精确对账

TV13 的数据 bit 按 little-endian 16-bit code unit 解码就是期望文本（ASCII 与中文都逐字符一致）：

- base/base-repeat 及其余非 content 变体：19 chars，TV13 data 304 bit；相对 base **0 bit 差异**。
- content-short：`A` 1 char，TV13 data 16 bit；TV13 长度 −18 chars = −288 bit。
- content-long：36 chars，TV13 data 576 bit；TV13 长度 +17 chars = +272 bit。
- content-nonascii：18 chars，TV13 data 288 bit；TV13 长度 −1 char = −16 bit。

总 record 长度变化（相对 base 6928 bit）：

| 变体 | TV1 chars | TV13 chars | TV13 bit Δ | TV1 bit Δ | 总 record Δ |
|---|---:|---:|---:|---:|---:|
| content-short | 8（不变） | 1 | −288 | 0 | **−288**（→6640） |
| content-long | 8→10 | 36 | +272 | +32 | **+304**（→7232） |
| content-nonascii | 8→10 | 18 | −16 | +32 | **+16**（→6944） |

因此文本内容的主存储位置是 TV13 数据；内容长度改变还会连带改变 TV1 的长度（不是纯文本字段本身的长度）。

**伴随变化（候选，未解释）**：content 变体的 TV14 数据差异为 short=24、long=44、nonascii=41 bit（对照噪声 8，TV14 共 44 chars=704 bit）。这说明 TV14 很可能不仅仅是“字高字段”，也对文本/包围盒相关的数据敏感。**不能据此命名 TV14。**

---

## 4. Width factor / Oblique 在 prefix 中的精确 IEEE-754 命中

这是本次唯一拿到**精确数值字节**的几何/样式属性。helper 对整个 TCH_TEXT record 的每个 bit 起始位置搜索受控值的 double/float 位型（LE 和 BE）；仅命中：

| variant | 命中值 | 编码 | record-local bit | 绝对值（bit） | 精确字节 |
|---|---:|---|---:|---:|---|
| widthfactor-075 | 0.75 | IEEE-754 double LE | 171..234 | 147363..147426 | `00 00 00 00 00 00 E8 3F` |
| widthfactor-125 | 1.25 | IEEE-754 double LE | 171..234 | 147363..147426 | `00 00 00 00 00 00 F4 3F` |
| oblique-15 | π/12 rad | IEEE-754 double LE | 183..246 | 147375..147438 | `65 73 2D 38 52 C1 D0 3F` |

同一个 doubleLE 搜索还覆盖：350/300/200/700/30/15°、sin30、cos30、tan15°、π/6、π/12 等；**其它值在 TCH_TEXT 内均 empty**。doubleBE/floatBE/floatLE 也均无命中。negative result 只否定了“在这些位置按普通 IEEE 位型直接出现”，不否定 bit-packed、定点、缩放后浮点或间接编码。

### 4.1 specificity 检查

- widthfactor-075 与 widthfactor-125 的 **429-bit prefix 只在 bits 222,223,224 不同**；这三点都在 `[171,235)` 的 double 内（尾数位）。即两次保存中所有 prefix 其余 bit（包括前后标志/派生位）完全一致。
- 从 `[171,235)` 删去这 64 bit 后，wf-075 与 wf-125 的 reduced prefix 仍完全相等。
- 类似地删除各自的 64-bit double 后，wf-075 与 oblique-15 的 reduced prefix（各 365 bit）**只在前 45 bit 的 12 个位置不同** `[170,181,193,194,196,202,203,206,211,212,213,214]`；随后 150 bit 尾段相同。两者都比 base 的 357-bit prefix 净增 72 bit（64 bit double + 8 bit 额外结构）。
- 与 base 对齐：wf/oblique 的 prefix 长度 357→429；double 之前第一个差异位分别是 170（wf）、181..182（oblique）附近；insertion/长度变化不是简单的整字节对齐插入。byte-level diff 会因 bit 移位误报成千上万差异，helper 的 bit-level TV 分解和精确位型搜索才是可复现依据。

**解释边界**：可以把“width factor 1.0 时 base prefix 的相应位置没有出现 0x3FF0000000000000，而非 1 的 0.75/1.25 在 bit171 出现精确 double”称为强候选：TCH 很可能 use absence/flag + double 表达非平凡 width factor。但 base 中这些 bit 被后续字段占用，不能断言 base “隐含 double 1.0”；需 zero/nonzero 与 1.0 的专门变体确认。oblique 同理：radian 值精确命中很强，但 flag/是否重复存储未证明。

### 4.2 对 text stream 的伴随影响

这些变体不只用 prefix 表达属性：

- wf-075：prefix +72 bit，text-stream 6500 bit 与 base 同长；record +72 → 总 7000 bit。TV1 长度仍 8，TV13 相同。
- wf-125：prefix +72 bit，text-stream 6468 bit（−32），TV1 长度 8→6（−32）；record 6928→6968（+40）。
- oblique-15：prefix +72 bit，text-stream 6532 bit（+32），TV1 长度 8→10（+32）；record 6928→7032（+104）。

因此 prefix 的 double 是高度的字段候选，但 **text stream（尤其 TV1 与其它二进制样 TV 项）也会随属性/保存状态改变**；完整的 TCH_TEXT 解析仍必须解释这些 bit。没有证据表明 TV1 的 16-bit 单元是“真实字符”，其变化应视为编码层结果而非直接字段。

---

## 5. Height / Rotation：局部化候选，但未解出数值编码

### 5.1 原始观察

- `height-200`、`height-700`：text-stream 之前 357 bit 与 base **完全相同**；TV13 与 base 相同（0 bit diff）；record/文本流均 +32 bit，TV1 length 8→10；TV14 与 base 差 **28/30 bit**（噪声 TV14=8）。
- `height-200` vs `height-700`：两边 TV1 都 10 chars，TV14 数据相同长度（704 bit），差异 **24 bit**（两次保存的 TV14 噪声尺度约 8）；TV1 差 19（≈base-repeat 的 19），TV2 差 11（噪声 3），TV15 差 8（噪声 7），其他 TV 多数在噪声尺度。最突出是 **TV14**。
- `rotation-30`：prefix 357 bit 与 base 完全相同；record 长度、TV1 长度、TV13 内容均与 base 相同；**TV15 差 66 bit / 640 bit**（噪声 TV15=7），TV14 差 21（噪声 8），TV1 差 20（噪声 19）。最突出是 **TV15**。
- 在上述四个变体中，对 350/200/700/30/15° 等值做 IEEE double/float 全 bit 扫描均 **无命中**；这些属性的可见数值不是直接出现在 TCH_TEXT 内的普通浮点。

### 5.2 候选定位（record-local bits，基于 base）

- TV14 数据：`[5291,5995)`（704 bit）；TV15 数据：`[6005,6645)`（640 bit）。含 TV1 长度变化的变体（height-200/700、style/layer、oblique、content-long/nonascii）TV14/TV15 起点整体后移 32 bit（例如 height-200 的 TV14 prefix local 从 5281 到 5313，数据从 5291 到 5323）；不能把 base 的绝对 bit 偏移硬套到所有变体。
- 这两项的“文本”读法会产生 `U+03xx` 范围的组合字符（raw 16-bit words 形如 `2503 3b03 2603 2403 ...`），是明显的非人类可读二进制样数据，不是用户文本。不能把其中的重复 pattern 当作字段值，亦未证明是 UTF-16 真文本。

### 5.3 与几何变化的关联（derived candidate，非字段证明）

按 per-TV raw data bit diff 对 base（噪声 vector 见 §3.1）：

| variant | TV14 diff（噪声 8） | TV15 diff（噪声 7） | TV1 chars |
|---|---:|---:|---:|
| base-repeat | 8 | 7 | 8 |
| content-short | 24 | 8 | 8 |
| content-long | 44 | 2 | 10 |
| content-nonascii | 41 | 6 | 10 |
| height-200 | 28 | 4 | 10 |
| height-700 | 30 | 8 | 10 |
| rotation-30 | 21 | **66** | 8 |
| widthfactor-075 | 3 | 7 | 8 |
| widthfactor-125 | 10 | 3 | 6 |
| oblique-15 | 7 | 8 | 10 |
| style-VARSTYLE | 24 | 7 | 10 |
| layer-PUB_TEXT | 8 | 6 | 10 |

pattern：**TV14 对会改变横向文本范围的内容/字高/style/rotation 敏感，TV15 对 rotation-30 异常敏感**（其余几何变化时 TV15 基本在噪声尺度）。这支持“TV14/TV15 是几何/派生 extent 类数据”的候选，但不支持任何具体坐标轴或浮点布局。widthfactor/oblique 的数值已进 prefix，TV14/15 的随之变化（尤其 wf125 TV14=10 不高于噪声）提醒二者可能存的是某种派生结果而非原始属性。

---

## 6. Style / Layer 与引用：控制变量的一致性

第一/第二 handle-stream token 的标准意义由 helper `decode_handle_refs()` 解出；下列名称关联来自控制变量（只改一个属性）与 token 的对应，不是对 layer/style 表记录名的独立验证。

| variant | prefix diff vs base | record handle | 前4个 handle refs | TV1 chars | TV14 diff |
|---|---|---|---|---:|---:|
| base/base-repeat | 0 | 0xE7 | [0x54,0x55,0x0,0x0] | 8 | 8 |
| layer-PUB_TEXT | **0**（完全同 base） | 0xE7 | **[0xBB,0x55,0x0,0x0]** | 10 | 8 |
| style-VARSTYLE | **仅 bits 22..25**（`0x434079e9...`→`0x43407a29...` 区域） | **0xE8** | **[0x54,0xE1,0x0,0x0]** | 10 | 24 |

- layer：只有第一个引用变，前缀不变；TV14 仍在噪声内。**高置信候选：layer 通过该 handle 引用关联，不是通过 TV13/前缀里的明文名字。**
- style：只有第二个引用变，并且 record handle 从 E7 移 E8、前缀 bits22..25 与 record 长度/偏移变化；TV14 升至 24（style 控制中 AABB 宽度从 647500→638333.333）。后半句只是相关：尚不能把 bits22..25 或 TV14 中哪一部分归于 style 名称本身。
- 两者的 TV1 chars 都 8→10，尽管 layer 不改变几何。这证明 TV1 长度不是 height/style 的专属标志，而可能受保存数据图状态影响。**不能从单次保存的 TV1 长度推断某个属性。**

---

## 7. 置信度与无法证明的边界

### 高置信（observed）

- 13 个 DWG 的 TCH_TEXT record 可唯一定位；18 TV 解析边界自洽，base 的 record/data/prefix/text/handle 坐标如上。
- base vs base-repeat：79 bit 差异全在 text-stream；prefix/尾部均同；TV13 内容稳定。
- TV13 数据是控制文本的 UTF-16LE，长度 16 bit/char；各 content 变体的长度/位置和总 length 对账精确。
- widthfactor 0.75/1.25 和 oblique π/12 的 64-bit doubleLE 精确命中和 specificity 检查。
- layer/style 变体的 handle refs 第一/第二个 token 分别唯一变化；样式中 record handle/数量变化。

### 中/推断（derived candidate）

- TV14 与 content/height/style 等几何范围变化相关、TV15 与 rotation 强相关；可能承载派生几何，但未解码。
- handle 引用槽位对应 layer/style 是控制实验一致推断；未核对表记录名。
- 非零 width factor/oblique 存在共享的额外 prefix 结构（±8 bit 净变化、12 个差异 bit 的前段）；不能断言是“存在标志 + 派生 bounding data”或任何具体类型。
- base 对 width/oblique 的默认值没有直接命中普通 double；1.0/0° 的表示方式未知。

### 未证明/未知（不要写进 parser 结论）

- TV1、TV2、TV3、TV4、TV12、TV14、TV15、TV16、TV17 的二进制编码含义；是否压缩/加密/专有位打包/派生缓存/校验；它们并非可读字符串。
- Height 与 Rotation 的数值编码（未找到 IEEE double/float；可能定点/量纲缩放/压缩/通过其它对象间接存储）。
- TCH_TEXT 完整 schema、所有 flag/bit 长度、widthfactor/oblique double 是否为唯一副本、是否参与持久化求值的真实意义。
- 13 个文件是分别保存的独立图；每个 variant 还带自身保存噪声、表项数、句柄重编号等伴随变化。单次变体间的 TV 差异可能混入保存噪声；只有超过基线的显著 signal 和精确字节命中被提升为候选。
- **TCH_MTEXT（record类型/实例 `0xE1`）未在本矩阵中验证**；本报告不能外推到 MTEXT 的负载布局。

---

## 8. 下一步最小 T30 差分实验设计（与 matrix owner 衔接）

现有矩阵证明“谁变”，但每个 variant 一张独立 DWG，噪声和结构变化混杂；Height/Rotation 只有单点且无声明的数值编码。最小增量不需要大矩阵，优先做 **同一 DWG 内多实例 + 重复保存**，让未变图状态共享：

1. **同一 DWG 的 TCH_TEXT 单属性多值切片**（T30 authoring witness 生成；每份图含 5–7 个 TDbText→TCH_TEXT 实体，除被扫属性外完全相同，全为 PLAIN/BL，同 layer/style/content；实体 handle 可不同）：
   - Height 序列：plain_height 输入对应 T30 350→{100,200,300,350,400,700}（summary 已注明 T30 Height=plain input/100；AABB 仍按输入 H）。比较每实体的 TV14 raw bits/长度，看是否有单调/线性的数值变换；同时确认 TV1 长度是否随实体或保存变化。
   - Rotation 序列：{0,5,15,30,45,90}°（各实体除 rotation 外相同）。比较 TV15 的变化是否随角度连续、可映射；并看 TV14 是否只随 bbox 而变化。
   - widthfactor 序列：{0,0.25,0.5,0.75,1.0,1.25,1.5}；重点检验 bit170 附近 flag/前缀长度是否在 0→非零 分支，以及 doubleLE 起点是否始终在 record-local bit171（同图内其它对象 handle 改变只会平移整个 record，不改变 record-local 坐标）。再验 1.0 是否以 flag 省略或 double 形式出现。
   - oblique 序列：{−15,0,5,15,30}°；验证 π/12 rad 的 doubleLE 位置 [183,247) 是否稳定、负值是否为负同一个 double、0/非零分支。
   - content：固定长度 19 的两种不同内容（如 `CLEANROOM BASE 2026` 与另一 19-char 字符串）和 {1,2,19,36} 长度；验证 TV13 逐字符表示，并判断 TV14 的变化究竟由长度、AABB/实际字符还是保存噪声决定。同时做非 ASCII 内容（与现有 nonascii 对照）。
   - layer/style：同一 DWG 增加/切换多个 layer、style（改变它们的 handle 分配但保持几何与文字内容不变），看第一/第二 handle ref 与 record handle 是否按预期换槽；确认是否仅引用决定。
2. **重复保存基线**：对上述每份多实体 DWG 连续 save/reopen/save 3–5 次，按 entity handle 对齐提取同一 TCH_TEXT record；对每个 record-local bit 统计跨保存是否恒定，得到“稳定 bit mask”。只有跨保存稳定的 bit 才能用于数值回归；当前 base/base-repeat 的 79 bit 噪声图即为 2 次版本，应扩展为多次并覆盖多实体，验证噪声 TV 项是否仅出现在这些索引、是否可能溢出到别的字段。
3. **数据拟合/反编码**：对 Height/Rotation 的稳定 bits 先做 fixed-point/uint/int16/int32/double 候选扫描与多值线性回归（不要从 2–3 个值猜变换）；对 TV14/15 按 16-bit word 写入 CSV，检验增量是否与高度/角度成正比、是否位于某偏移的二进制补码/缩放整数。如果多值仍无线性关系，应登记为“opaque/需 authoring witness 或更多 T30 版本对照”，不要硬编码 schema。
4. **扩展到 TCH_MTEXT 前再定位**：先对现有 T30 原生 MTEXT fixture 用 `tch_payload_inspect.py` 验证它是否具有相同 18-TV text-stream 结构（只读），再按同一 helper 条件做 MText 的 content/height/rotation 同 DWG 多实例矩阵；不要把 TCH_TEXT 的 TV 索引/起点直接套到 MTEXT。

建议由 T30 authoring/matrix owner 提供上述多实体 DWG 和对应的 `matrix-summary.json` 字段（包含每实体 handle / 控制值）；本报告 helper 的 `record_for()` 可按“18-TV + TV13 期望内容”逐实体定位（同内容多实体时需再按 handle 或 record 顺序消歧），随后本差分脚本可直接输出每项 TV diff/prefix double 命中。

---

## 9. 复现输出对照（用于验收）

`python docs/cleanroom/evidence/tch_matrix_diff.py` 的稳定输出应包含：

- `base` record 摘要：`handle 0xe7, type 509, size 866, data [0x47df,0x4b41), bits 6928, prefix 357, text [357,6857)`；
- `base vs base-repeat`：`differing record bits: 79; outside text stream: 0`，per-TV diff `1:19 2:3 3:11 4:9 12:8 14:8 15:7 16:5 17:9`；
- IEEE 命中恰为三条：`widthfactor-075 0.75 doubleLE local_bit=171`、`widthfactor-125 1.25 doubleLE local_bit=171`、`oblique-15 pi/12 doubleLE local_bit=183`；
- prefix cross-checks：wf075 vs wf125 diff positions `[222,223,224]`；删除各自 64-bit double 后 wf075==wf125；删除 double 后 wf075 vs oblique-15 reduced prefix len365/365 diff=12 positions 如上。

任何与这些数字不符的重跑都应先检查 helper/输入 SHA（`observations/manifest.json` 的 base/base-repeat/tch SHA）或换用 `--json` 查精确 record 位置；不要以手工十六进制 dump 的对齐猜测替代 bit-level 复现。
