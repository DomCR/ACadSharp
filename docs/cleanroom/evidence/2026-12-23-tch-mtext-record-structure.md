# T30 原生 TCH_MTEXT 的实际 record 结构（只读检查，2026-12-23）

## 结论

1. **现有 helper 可以直接定位并解析该 TCH_MTEXT，无需新增解析规则。** 归档原生夹具 `eng/cleanroom/fixtures/tianzheng-t30/t30-native-tch-mtext-AC1032.dwg`（SHA-256 `a1ec489969e364d45cb241143835c86bad199c202ee1b191c970117dcddca318`，22043 B）中，manifest/probe 标为 `TCH_MTEXT`/`TDbMText`、layer `PUB_TEXT` 的 **handle `0xE1`** 位于 record offset `0x47DC`，`pair=1`、`type_code=509`、`mc=50`；data 字节 span **`[0x47DF,0x4C5B)`**（18399..19547，**1148 B = 9184 bit**）。`tch_payload_inspect.text_stream_layout()` 在 `flag=1`、text stream 长度 `8744 bit`、local span `[373,9117)` 下**解析到精确末尾**，得到 **20 个 TV**。
2. **不是 18 个 TV，而是 20 个**：TV0 是同样的、以 `A@@W` 开头的 72-char bit-packed 数据；TV5–11 的 `TDBXDATAMAP_BLOCK_BEGIN_`、`T20d1..4`、`TDBXDATAMAP_BLOCK_END_`、`{FB4404A7-...}` 也与 TCH_TEXT 对照相同。前 18 槽长度不是简单等同；MTEXT 多出 **TV18（48 chars）和 TV19（44 chars）**。另一张原生混合夹具的 TCH_MTEXT（handle `0x361`，type_code 522）也独立给出 **20 个 TV**，故不是单文件偶然。
3. **可稳定读出的文本在 TV13**：`TV13` 是 **UTF-16LE、16 bit/char、无 BOM**，62 chars；数据由 bit 读取后按 UTF-16LE 解码与 helper `text` 逐字符一致（round-trip true）。三段正文为 `天正多行文字 CLEANROOM`（16 chars）、`第一行 墙厚 200 mm`（13 chars）、`Second line alpha beta 2026`（27 chars），内部分隔符精确为 **`U+000D U+000D U+000A`**（`\r\r\n`）出现两次，末尾**没有**换行。混合夹具的 TCH_MTEXT 也在 TV13 用同一 `\r\r\n` 分隔两行（31 chars），是跨文件的格式旁证。
4. **与当前 TCH_TEXT base（矩阵 `base.dwg` handle `0xE7`）的异同**：两者共享 flag 规则、TV0 签名、手尾之间的 17-bit gap；但 MTEXT 的 prefix **373 vs 357 bit**、text stream **8744 vs 6500 bit**、tail **67 vs 71 bit**（gap 17 相同，handle 区 50 vs 54）、TV 数 **20 vs 18**、TV13 **62 vs 19 chars**、record **1148 vs 866 B**。因此 **不得把 TCH_TEXT 的字段/前缀偏移（尤其是 double 命中或 TV14/15 解释）外推到 TCH_MTEXT**；本报告只给出 MTEXT 实际结构及文本定位。

---

## 1. 证据来源与复现

### 1.1 归档位置（先查 manifest）

- `eng/cleanroom/fixtures/tianzheng-t30/text-witness/manifest.json` 的 `sources` 记录：
  - `role=native_TCH_TEXT` → `eng/cleanroom/fixtures/tianzheng-t30/t30-native-tch-text-AC1032.dwg`（SHA-256 `ef3a4288...`）
  - **`role=native_TCH_MTEXT` → `eng/cleanroom/fixtures/tianzheng-t30/t30-native-tch-mtext-AC1032.dwg`**（SHA-256 `a1ec4899...`）
  - `role=native_mixed` → `eng/cleanroom/fixtures/tianzheng-t30/t30-native-text-mixed-AC1032.dwg`（含一个原生 TCH_TEXT 与一个原生 TCH_MTEXT）
- 该 manifest 的 `text-witness/` 下实际没有 `{text,mtext}/` 子目录；`native_TCH_*` 的 JSON 源值仍指向上层 `tianzheng-t30/` 的三个夹具。`text-witness/exports/*.dwg` 是 AC1018 的降级派生件，不是本任务的原生 AC1032，未用于本报告的结构断言。
- `text-witness/probes/` 只覆盖这些派生件；原生 TCH_MTEXT 的投影是同层 `t30-native-tch-mtext-retained.probe.json`：`document.dxfClasses` 将 `classNumber=509` 映射到 `dxfName=TCH_MTEXT, cppClassName=TDbMText`；`*Model_Space.unknownEntities=[{handle:"0xE1",objectName:"TCH_MTEXT",cppClassName:"TDbMText",layer:"PUB_TEXT"}]`，`texts=[]`。**公开 probe 把它当 UnknownEntity，并不输出文本或 raw payload。**

### 1.2 辅助脚本与命令

本次新增只读脚本 [tch_mtext_structure.py](tch_mtext_structure.py)；它导入既有 `tch_payload_inspect.py`，未改后者。命令（仓库根；将下面的路径替换为你的 clone 位置）：

```bash
cd /path/to/ACadSharp
python docs/cleanroom/evidence/tch_mtext_structure.py --scan
python docs/cleanroom/evidence/tch_mtext_structure.py --scan --json
# 既有 helper 原生调用（注意 --handles 是选项，不是位置参数）：
python docs/cleanroom/evidence/tch_payload_inspect.py \
  eng/cleanroom/fixtures/tianzheng-t30/t30-native-tch-mtext-AC1032.dwg \
  --handles 0xE1 --tch-summary
```

脚本只读、无 CAD/网络/写夹具；`--scan` 还枚举 `text-geometry-witness/` 下全部 26 个 DWG，结果是 **13 个匹配 `A@@W` text-stream 的 record 全部为 18-TV TCH_TEXT（在 `matrix/tch-output`）**，没有 20-TV 实例；详见 §4。

### 1.3 坐标约定

令 **record-local bit 0 = `record_header()['object_initial_bit']` = `data_start*8`**（type-code 起始；base/E1 为绝对 bit 147192）。bit i 在字节 `i//8` 的 `0x80 >> (i%8)`（bit0=MSB）。字段数据不是 byte-aligned，必须按 bitstream 读，不能直接 `struct.unpack` 普通字节指针。绝对 bit = `record['object_initial_bit'] + local_bit`。byte span 均左闭右开。

---

## 2. 原生 TCH_MTEXT handle 0xE1 的精确 record 边界与 stream 布局

以下全部由现有 helper（`record_header` + `text_stream_layout` + `decode_handle_refs`）和只读 bit 读取得到，`--tch-summary` 无异常、`r.bitpos == last` 自洽成立。

| 项目 | 原生 TCH_MTEXT（主证据） | 混合夹具里的 TCH_MTEXT（旁证） |
|---|---|---|
| 文件 | `tianzheng-t30/t30-native-tch-mtext-AC1032.dwg` | `tianzheng-t30/t30-native-text-mixed-AC1032.dwg` |
| handle / 来源 | `0xE1`，probe unknown + native-geometry.json Handle E1 | `0x361`；该图另有 TCH_TEXT `0x2B6` |
| record 起始（含 MS/MC） | offset `0x47DC` = 18396 | offset `0x7047` = 28746 |
| data span（含 type code，不含 2B CRC） | **`[0x47DF,0x4C5B)` = [18399,19547)** | `[0x704A,0x7486)` = [28746,29830) |
| data 长度 | **1148 B = 9184 bit**（含尾部 handle）；`total_end_plus2crc=19549` | 1084 B = 8672 bit；`total_end_plus2crc=29832` |
| pair / type_code | 1 / **509** | 1 / **522** |
| mc（尾部 handle 位数） | **50** | 58 |
| object_initial_bit | 147192 | 229968 |
| handle_bit（record 内） | 156326 | 238582 |
| flag（`handle_bit-1`） | **1**（local bit 9133 = abs 156325） | 1（abs 238581） |
| text stream 大小字段（bit） | **8744**（16-bit 小端，位于 `handle_bit-17`） | 8216 |
| text stream 绝对 bit span | **[147565,156309)** | [230349,238565) |
| text stream record-local span | **[373,9117)** = prefix 373 + 8744 bit | [381,8597) = prefix 381 + 8216 bit |
| text 结束到 handle 起点 | **17 bit** | 17 bit |
| data_end 前尾部总 bit | **67** = 17 gap + 50 handle | 75 = 17 gap + 58 handle |
| TV 数量 / TV13 长度 | **20** / **62 chars** | **20** / 31 chars |

**关于 type_code 的注意**：`509` 是**按每个 DWG 的 Classes 映射解析后的类号**，不能跨文件当全局类型常量。原生 MTEXT 图的 probe `dxfClasses` 中 `classNumber=509` 对应 `TCH_MTEXT / TDbMText`；而矩阵 `base.dwg` 的 probe 中 `classNumber=509` 对应 `TCH_TEXT / TDbText`。第一轮原生 TCH_TEXT（`t30-native-tch-text-AC1032.dwg` handle `0x2B6`）的 type_code=521，混合图 TCH_TEXT=521、TCH_MTEXT=522。要判定对象种类必须结合“当前文件的 class map + handle 指向（以及 probe witness）”，不能只看这个整数。

**已验证的 helper 行为**：对 `0xE1` 运行既有 `text_stream_layout` 返回 `flag=1, size_bits=8744, start_bit=147565, end_bit=156309`、解析出 20 项且 `r.bitpos == last` 精确成立；没有为 MTEXT 改算法。其对 text stream 的定位仍来自 handle 区末尾的 flag/长度字段，而不是依赖 TV 数固定为 18。

`decode_handle_refs()` 对该 record 解出：`0xBB(ref_type=1)`、`0x55(ref_type=1)`、`0x0(ref_type=0)`、`0x0(ref_type=0)`，之后遇到非普通引用 token `0x9C(ref_type=None)` 即停止语义解释（不把最后的 token 当 name）。probe 给出 layer `PUB_TEXT`；原生 `mtext-LIST-native.txt` 给出图层 PUB_TEXT、文字样式 Standard。前者槽位与 layer 的对应是候选关联（TCH_TEXT base 第一引用 `0x54`，layer-PUB_TEXT 变体第一引用 `0xBB`；style 第二引用 `0x55`，MTEXT 第二引用也是 `0x55`），**未通过解析 layer/style 表名独立验证**，本报告不命名这两个槽位为已证明字段。

---

## 3. TV 数量、长度与文本（不是 18 个）

### 3.1 TV 长度向量（每个 TV 的字符/16-bit code unit 数；MTEXT 为 20 项）

```text
MTEXT native (0xE1):
 [72, 10, 44, 40, 6, 24, 5, 5, 5, 5, 22, 38, 6, 62, 44, 40, 8, 6, 48, 44]
MTEXT mixed (0x361):
 [72,  8, 44, 40, 6, 24, 5, 5, 5, 5, 22, 38, 6, 31, 44, 40, 8, 6, 48, 44]
TCH_TEXT matrix base (0xE7):
 [72,  8, 44, 40, 6, 24, 5, 5, 5, 5, 22, 38, 6, 19, 44, 40, 6, 6]
TCH_TEXT native first-round (0x2B6):
 [72,  8, 44, 40, 6, 24, 5, 5, 5, 5, 22, 38, 6, 19, 44, 40, 6, 6]
```

- 原生 MTEXT 与 TCH_TEXT 的 **TV0 都是 72 chars，且文本逐字符相同**：
  `A@@W@WAM@WALAOAL@RAB@VAN@W@RA?@UACAM@RAA@XABAA@R@XAMAQALAOABA@A@AOADA?A?`
- TV5–11（共 7 项）的 `TDBXDATAMAP_BLOCK_BEGIN_`、`T20d1`、`T20d2`、`T20d3`、`T20d4`、`TDBXDATAMAP_BLOCK_END_`、`{FB4404A7-2317-4C60-90E7-DEE93987E6F6}` 与 TCH_TEXT 同。
- **MTEXT 相对两套 TCH_TEXT 对照的差异**：TV1 长度 10（mixed MTEXT 与 text 为 8）；TV13 为多行正文长度 62/31（text 19）；TV16 长度 8（text 6）；**额外有 TV18=48、TV19=44**。TV14/15 长度为 44/40、TV17 为 6，与 text 数字上相同，但这只说明长度相同，不证明语义相同。
- 原生 MTEXT 与混合 MTEXT 的 20 槽中，仅 TV1（10 vs 8）与 TV13（62 vs 31）长度不同；其余 18 槽长度完全相同。这是“MTEXT 为 20 槽格式”的第二个独立样本旁证，不是同图受控差分。
- `TV1/2/3/4/12/14/15/16/17/18/19` 的 helper “text” 是二进制样 16-bit words 的 UTF-16 解码（主要是 `U+03xx` 组合字符等不可读码点）；**它们不是可读正文**，本报告不对其编码/语义下结论。

### 3.2 原生 MTEXT 的 TV13 精确位置与内容

- TV13 长度前缀 record-local **5015**（绝对 abs bit 152207）；数据 **local `[5025,6017)`**，绝对 **`[152217,153209)`**，共 992 bit = 124 B = **62 UTF-16LE code units**。
- 逐字节从 bitstream 取出后，`raw.decode('utf-16le') == helper_TV13_text` 为 true；不以 BOM 开头，无尾随换行。原始 code unit 位于前 20 字节示例：`29 59 63 6b 1a 59 4c 88 ...` → `天正多行文字...`（LE 低字节在前）。
- 解码全文（helper 显示形式）：
  ```text
  天正多行文字 CLEANROOM\r\r\n第一行 墙厚 200 mm\r\r\nSecond line alpha beta 2026
  ```
- 以精确分隔符 `U+000D U+000D U+000A` 切分，得到三段，长度合计 16+13+27+3×2=62：

  | 段 | chars | 文本 |
  |---|---:|---|
  | 1 | 16 | `天正多行文字 CLEANROOM` |
  | 2 | 13 | `第一行 墙厚 200 mm` |
  | 3 | 27 | `Second line alpha beta 2026` |

  控制码位置（0-based code-unit index）为 **16,17,18** 与 **32,33,34**，值均依次 `0x000D,0x000D,0x000A`。末尾 index 61 是 `6`，其后无 CR/LF。混合 MTEXT（`0x361`）的 TV13 在同位置模式：31 chars，分隔符在 index 13,14,15 为 `\r\r\n`，两段为 `组合图 TCH_MTEXT`（13 chars）与 `第二行 混合文字对象 2026`（15 chars）。

### 3.3 与文本见证 `mtext-extract-notepad-run1/2.txt` 对齐的边界

- `text-witness/extracts/mtext-extract-notepad-run1.txt` 与 `run2.txt` 字节完全相同（77 B，SHA-256 `32d1f323...`，见 manifest），是 TTextraText→Notepad 的 **GBK/ANSI** 导出，不是原生 DWG 存储字节。
- 它的 GBK 解码为三段相同正文，但字节上是：`...CLEANROOM 0D 0D 0D 0A 第一行...mm 0D 0D 0D 0A Second...2026 0D 0A`。即**内部分隔处为 `CR CR CR LF`、末尾有 `CRLF`**；而 TV13 内部分隔是 UTF-16 `000D 000D 000A` 两次、**末尾没有换行**。因此提取文件是“可见全文/分行内容”的强见证，**不是 TV13 原始字节的逐字节等值**；不要把 Notepad 的换行约定当成存储字段。
- `readbacks/mtext-LIST-native.txt` 只列出最后一行 `Second line alpha beta 2026` 及图层/样式/高度300/页宽12000/旋转0/行距120 等回读；它不是完整正文的存储格式证据。`text-witness/screenshots/tch-mtext-properties.png`、`tch-mtext-render.webp` 是 UI 见证，未用于本报告的字节断言。

---

## 4. `text-geometry-witness` 内是否有 TCH_MTEXT？

**没有发现 MTEXT 实例。** 只读扫描 `text-geometry-witness/**/*.dwg` 的全部 **26** 个 AC1032 DWG（13 个 `matrix/plain-input/*.dwg` 普通 AcDbText 输入 + 13 个 `matrix/tch-output/*.dwg` T30 转换输出；`native/` 为空；没有其他 DWG）：

- 使用既有 helper 遍历每个 handle 的 record；对能按 `text_stream_layout` 解析且 TV0 以 `A@@W` 开头的 record 记录结果：**13 hits，全部在 `matrix/tch-output`，全部 `tv_count=18`、TV13 为矩阵正文（1–36 chars），没有 `tv_count=20` 或含 `\r\r\n` TV13 的 MTEXT**。这与该 witness 的 README 和 `observations/matrix-summary.json` 一致：它只做 TCH_TEXT 单因子矩阵（TTextConv 的输入为普通单行 TEXT）。
- 该目录的 `observations/native-geometry.json` 确实包含一个 `mtext.dwg` 的 ActiveX/AABB 回读（Handle E1、TDbMText、Height300、Rotation0 等），但它只是对归档原生 `t30-native-tch-mtext-AC1032.dwg` 工作副本的几何回读，没有产生新的 `.dwg` 字节副本；`native/` 为空。故本报告 MTEXT 二进制结论仍来自 `text-witness/manifest.json` 指向的上层原生夹具（主证据）及上层混合夹具（旁证）。

---

## 5. 与当前 TCH_TEXT base 的定量对照（不外推）

主对照是矩阵 `text-geometry-witness/matrix/tch-output/base.dwg` 的 TCH_TEXT `0xE7`（上一份证据报告中的 current base）；另列第一轮原生 TCH_TEXT `0x2B6` 说明跨保存漂移。

| 量 | TCH_MTEXT native `0xE1` | TCH_TEXT matrix base `0xE7` | TCH_TEXT native `0x2B6` |
|---|---:|---:|---:|
| record offset | 0x47DC | 0x47DC | 0x6CC7 |
| data span | [0x47DF,0x4C5B) | [0x47DF,0x4B41) | [0x6CCA,0x702E) |
| record data size | 1148 B (9184 bit) | 866 B (6928 bit) | 868 B (6944 bit) |
| type_code | 509（本图=TCH_MTEXT） | 509（本图=TCH_TEXT） | 521 |
| mc / handle 区 bits | 50 | 54 | 62 |
| prefix bits | **373** | **357** | 365 |
| text stream local / bits | **[373,9117) / 8744** | [357,6857) / 6500 | [365,6865) / 6500 |
| gap to handle bits | 17 | 17 | 17 |
| tail bits（gap+handle） | **67** | **71** | 79 |
| TV count | **20** | **18** | 18 |
| TV1 chars | 10 | 8 | 8 |
| TV13 chars | 62 | 19 | 19 |
| TV16 chars | 8 | 6 | 6 |
| TV18/TV19 chars | 48 / 44 | 不存在 | 不存在 |

**算术自洽检查（observed）**：MTEXT 相对 matrix base 的 record +282 B=+2256 bit；其中 prefix +16、text stream +2244（TV13 +43 chars=+688 bit，其余为 TV1/TV16/TV18/TV19 等长度和二进制槽变化）、tail −4（gap 同 17，handle 区 −4）；`16 + 2244 − 4 = 2256` ✓。MTEXT mixed vs native：record −512 bit（1084 vs1148 B），prefix +8、text −528（TV13 −31 chars=−496，TV1 −2 chars=−32）、tail +8（handle 区 58 vs50）→`8−528+8=−512` ✓。这些只是长度对账，**不解释任何字段含义或数值编码**。

**不可外推的边界**：

- 虽然两者都可被同一个 `text_stream_layout` 规则读取、TV0/5–11 相同，MTEXT 的 TV 数（20 vs18）、前缀长度（373 vs357）、tail/mc（67/50 vs71/54）、TV1/TV16/TV18/TV19 都不同；因此上一份报告在 TCH_TEXT prefix 中找到的 double 位置（如 bits [171,235)、[183,247)）**未在 MTEXT 上验证，不应套用**；TV14/TV15/TV18/TV19 也不能按 TEXT 的候选语义命名。
- TV13 之外的二进制样 TV、prefix 的 373 bit、17-bit gap 及 tail 的剩余 bits 的语义均未解码。MTEXT 的 Height=300、Rotation=0、Width=12000、LineSpacingFactor=0.40、Style=Standard 等在何处/如何编码，本报告未做扫描或差分，不作字段结论；已知的 public probe 只把它们当 UnknownEntity 且 `texts=[]`，不能提供 typed 字段。
- 本检查只覆盖两个真实原生 MTEXT 实例（native 主证据 `0xE1` 与 mixed 旁证 `0x361`）；“20-TV”是这两个样本一致的结构观察，不是对所有 T30 版本/内容的普适保证。若要为 MTEXT 解算字段，仍需同图多实例单属性 T30 MTEXT authoring witness 矩阵（含 Height/Rotation/Width/LineSpacing/content 等），不能把 TCH_TEXT 矩阵当 MTEXT 的控制数据。

---

## 6. 验收输出与工作区状态

`python docs/cleanroom/evidence/tch_mtext_structure.py --scan` 退出码 0，稳定输出包含：

- `[mtext_native] ... handle=0xE1`：`size=1148 mc=50 pair=1 type_code=509 initial_bit=147192 handle_bit=156326`，`data bytes [18399,19547) = [0x47DF,0x4C5B)`，`prefix=373 text_local=[373,9117) text_bits=8744 tail=67 (gap=17 + handle=50)`，`TV count=20`，TV13 chars=62，UTF-16LE round-trip true，parts `[(16,'天正多行文字 CLEANROOM'),(13,'第一行 墙厚 200 mm'),(27,'Second line alpha beta 2026')]`。
- `[mtext_mixed] ... handle=0x361`：`size=1084 type_code=522 TV count=20`，mixed TV13 两段 13/15 chars。
- `[text_matrix_base] ... handle=0xE7`：`size=866 type_code=509 TV count=18`，TV13 19 chars。
- `[geometry-witness scan] files_total=26 skipped=0 unreadable=0 hits=13 histogram={'18': 13}`，无 20-TV hit。

本次只新增本报告与 `tch_mtext_structure.py`（均在 `docs/cleanroom/evidence/`），未改生产源码、旧夹具、既有 `tch_payload_inspect.py` 或其它文件；未驱动 CAD、未联网、未执行 git 操作。
