# TCH_MTEXT 多值 pilot：结构、跨保存稳定性与候选位差

日期：2026-12-23
范围：`eng/cleanroom/fixtures/tianzheng-t30/text-mtext-multivalue-witness/` 的 3 个保存周期、2 个 handle（共 6 条 TCH_MTEXT）
性质：**只读证据分析**。不改源码/夹具/旧报告/既有 helper，不启动 CAD，不联网，不查旧 PR 或反汇编，不 `git add/commit`。
新增产物：

- 本报告：`docs/cleanroom/evidence/2026-12-23-tch-mtext-multivalue-pilot-structure.md`
- 只读复算脚本：`docs/cleanroom/evidence/tch_mtext_multivalue_probe.py`
- 复算脚本只读导入既有 `docs/cleanroom/evidence/tch_payload_inspect.py`；它不导入或修改 `tch_mtext_structure.py`。

本文明确区分三类陈述：**[观测]** 是脚本从输入字节可复算的值；**[候选]** 是由比特差和跨保存噪声比较得到、尚无语义证明的线索；**[未证实]** 是不得据此宣布的字段、压缩/编码语义或单因子归因。

---

## 1. 一句话结论

- **[观测]** 6 条记录都严格落在 20 个 TV 的自描述结构上，全部解析到声明的文本流终点：**未发现与旧报告“20 个 TV”或 README 的矛盾**。
- **[观测]** `TV13` 是原始 UTF-16LE，内容恰为 `MTEXT PILOT 基准\r\n`（16 个 code unit，末尾有 CR LF；去掉末尾 CRLF 与原生 LIST 正文一致）。旧 E1 的“正文内部 `\r\r\n` 且无末尾换行”不能外推为所有 TCH_MTEXT 的存储惯例。
- **[观测]** 两个 handle 的 `prefix` 都不变且长度不同（`359`: 317 bit，`35A`: 381 bit）；`TV18` 长度也稳定但不同（48 vs 44 字符）。`TV1` 的长度会随保存周期变化（`359`: 10→8→10；`35A`: 8→10→10），并精确解释同一 handle 的记录长度/文本流大小变化。
- **[候选]** 把同 handle 跨保存的比特抖动当噪声上限后，`TV12`、`TV16`、`TV19` 是仅有的在两个（共三个）保存周期里跨 handle 差异都高于两个 handle 各自噪声上限的 TV；`TV14` 只在 cycle0 超限，但与噪声上限的差也不稳健。它们都远不足以归因给高度、页宽、行距或对齐中的任一项。
- **[限制]** 两对象同时改变四个 authored 属性（height 300→700、pageWidth 12000→200、alignment left→justify，lineSpacing 系数同为 .4 但 LIST 显示的行距随字高变化），且句柄/历史也可能带入差异；本 pilot **不是单因子实验**，不能把任何 TV 或长度宣布为某字段已经解出。

---

## 2. 输入、作者侧标注与复算命令

输入文件（均由 manifest 校验哈希）：

| 周期 | DWG（相对 `eng/cleanroom/fixtures/tianzheng-t30/text-mtext-multivalue-witness/`） | 字节 | SHA-256 |
|---|---|---:|---|
| cycle0 | `dwg/pilot-seed.dwg` | 27628 | `e83d06be8828d74e803d461c4d1657307b741c2e93cb4990b2a2e455aac4d531` |
| cycle1 | `dwg/cycle1-reopen-resave.dwg` | 27660 | `be2fcfd03689f5bd46e9a829ae53cd6d53b97d3da5e66e5639073e51ec3b88ed` |
| cycle2 | `dwg/cycle2-reopen-resave.dwg` | 27660 | `10bd5761b5e8510ee4a428002be7f66d1b7b21504ffba59f15c370903547165b` |

作者侧信息来自夹具 README 与原生 LIST 日志，**不是**从专有负载解码出来的：

- 两个对象均为原生 `TCH_MTEXT`，标准 `LAYER` 为 `PUB_TEXT`、`STYLE` 为 `Standard`，旋转 0，正文同为 `MTEXT PILOT 基准`。
- `359`：字高 300，页宽 12000，行距系数 .4，左对齐（LIST 行距 `120P`）。
- `35A`：字高 700，页宽 200，行距系数 .40，默认/两端对齐（LIST 行距 `280P`）。
- README 说明直建 TCH_MTEXT 的空对话框输入未能保存成功；这两个对象是 TCH_TEXT seed 作为载体预填内容后删除载体所得。字高/页宽/行距/对齐是**同时**改变的 bundle。
- cycle0 与 cycle2 的 LIST 文本日志逐字节相同，但 DWG 以及负载不逐字节相同（见第 5 节噪声）。

复算命令（仓库根目录；只读、不写临时文件；需要 Python 3.9+，脚本会设置 `sys.dont_write_bytecode`，但建议显式禁止 pycache）：

```bash
export PYTHONDONTWRITEBYTECODE=1
python docs/cleanroom/evidence/tch_mtext_multivalue_probe.py
python docs/cleanroom/evidence/tch_mtext_multivalue_probe.py --json
```

JSON 输出确定性：两次 `--json` 的 SHA-256 都是 `6e0cc5b21d51fbe790f789bec29dc263867e64ddbe37bb54726f0128c58df831`（本次验证；脚本不含时间戳或随机排序）。默认输出开始为 `Manifest: 11/11 artifacts match declared bytes+SHA-256`，随后九项 `checks` 均为 `true`：

```
all_six_flag_is_1_at_handle_bit_minus_1
all_six_handle_streams_identical
all_six_have_20_tvs
all_six_records_boundary_matches_next_handle_table_offset
all_six_tv13_expected_full_text
all_six_type_pair1_code522
bounded_first_four_refs_same_all_six
manifest_all_ok
public_helper_overreads_handle_section_all_six   # true = 暴露了 helper 的越界读取限制，见 4.2
```

脚本的逐 TV 定位、十六进制、原文、TV 级 Hamming 差及位位置都在 `--json` 中，正文不重复倾倒全部原始数字。

---

## 3. 对象 record、text_stream、类型与边界 [观测]

### 3.1 record 定位与类型

6 个 handle 都在 handle 表中定位到同一 `AC1032` 版本；下表记录的是**文件绝对字节偏移**。record 的完整字节范围（含末尾 2 字节 CRC）恰好结束于 handle 表中下一个对象的表偏移，6/6 `boundary_ok=True`。

| 周期 | handle | record 范围（含2B CRC） | size(bytes/bits) | mc(bits) | pair / type_code(raw) | data 字节范围（排除CRC） | CRC2 | object initial bit | handle bit |
|---|---|---|---:|---:|---|---|---|---:|---:|
| cycle0 | 359 | `[0x6CCA,0x70E9)` | 1050 / 8400 | 58 | 1 / **522** | `[0x6CCD,0x70E7)` | `6a55` | 222824 | 231166 |
| cycle0 | 35A | `[0x70E9,0x7504)` | 1046 / 8368 | 58 | 1 / **522** | `[0x70EC,0x7502)` | `b2d8` | 231264 | 239574 |
| cycle1 | 359 | `[0x6CCA,0x70E5)` | 1046 / 8368 | 58 | 1 / **522** | `[0x6CCD,0x70E3)` | `f781` | 222824 | 231134 |
| cycle1 | 35A | `[0x70E5,0x7504)` | 1050 / 8400 | 58 | 1 / **522** | `[0x70E8,0x7502)` | `9e16` | 231232 | 239574 |
| cycle2 | 359 | `[0x6CCA,0x70E9)` | 1050 / 8400 | 58 | 1 / **522** | `[0x6CCD,0x70E7)` | `fb15` | 222824 | 231166 |
| cycle2 | 35A | `[0x70E9,0x7508)` | 1050 / 8400 | 58 | 1 / **522** | `[0x70EC,0x7506)` | `fb0b` | 231264 | 239606 |

- `type_bits10` 在 6 条记录都是 `0100011010`，是 MS 之后的 pair=1 与 raw type code=522（`0x20A`）。这是本 DWG 内 TCH_MTEXT 的 raw 类型号；原生 LIST 将两个 handle 都报告为 DXF `TCH_MTEXT`。旧 TCH_TEXT/TCH_MTEXT witness 的不同 class number（例如 509 或 0x361 记录）与这里不冲突：**类型号是文件局部映射，不能跨文件当全局 TCH_MTEXT 号**。本 pilot 没有解码 `AcDb:Classes` 的类名，raw 522 与 TCH_MTEXT 名称的绑定来自 handle 表、record 可解析边界、20-TV 结构与原生 LIST 的相互吻合。
- data 字节范围 `[floor(initbit/8), floor(initbit/8)+size)` 覆盖 10-bit 类型头、前缀、文本流和 handle 流；记录末尾 CRC 2 字节在 data 之外、下一个 handle 表偏移之前。`raw_record_sha256` 等细节在 JSON。

### 3.2 text_stream 语义（由声明的 handle 边界反推，非猜测常量）

对每条记录，脚本按声明位置读取并**不越界**：

- `flag`：`handle_bit - 1` 处 1 bit，6/6 都为 `1`，被解释为携带文本流的标记。
- `size_bits`：`handle_bit - 17` 起的 16 bit 小端整数；与 `handle_bit - 1` 处的 flag 一起决定文本流（与既有 helper 的 `decode_text_stream` 一致）。
- `start_abs_bit + size_bits == end_abs_bit == handle_bit - 17` 在 6/6 成立；文本流解析恰好消费到 `end_abs_bit`（TV 数量、最后 TV 的终点都闭合）。

| 周期 | handle | flag@bit | size字段绝对bit（16位hex） | start→end 绝对bit | size_bits | prefix bits | text 本地bit区间（相对 init） | tail bits = gap17 + handle58 |
|---|---|---|---:|---:|---:|---:|---|---|
| cycle0 | 359 | 231165 | 231149 (`481f`) | 223141→231149 | 8008 | 317 | `[317,8325)` | 75 |
| cycle0 | 35A | 239573 | 239557 (`e81e`) | 231645→239557 | 7912 | 381 | `[381,8293)` | 75 |
| cycle1 | 359 | 231133 | 231117 (`281f`) | 223141→231117 | 7976 | 317 | `[317,8293)` | 75 |
| cycle1 | 35A | 239573 | 239557 (`081f`) | 231613→239557 | 7944 | 381 | `[381,8325)` | 75 |
| cycle2 | 359 | 231165 | 231149 (`481f`) | 223141→231149 | 8008 | 317 | `[317,8325)` | 75 |
| cycle2 | 35A | 239605 | 239589 (`081f`) | 231645→239589 | 7944 | 381 | `[381,8325)` | 75 |

`tail` 中没有未解析的尾随 TV；`tail = 17-bit gap + 58-bit handle section`。记录文本流/tail 的逻辑结束点和实际 record 结束点一致；16-bit size 字段的位置与 flag 位置均按上述偏移自动检测，6 条一致。

prefix 的原始 bit 串（MSB-first 显示的十六进制；最后一个十六进制半字节高位对齐）：

- 317 bits（`359`，3 个周期相同）：`468080d669080800000000000000ab400010e870ac82a82c81c81c082a00000000004461a05010a8`
- 381 bits（`35A`，3 个周期相同）：`468080d6a9080800000000000000ab400010e870ac82a82c81c81c082a5c3b3c961597f1a040003ecdb3cece420010a8`

两个 prefix 的前 317 bit start-aligned 后 Hamming=33（位置见 JSON）；`35A` 比 `359` 多出的后缀 64 bit 为 `d9b679d9c8400215`；若按尾部对齐，min-length Hamming=123。**这是观测到的结构差，不证明多出的 64 bit 是一个字段，也不证明其中数值含义。**

---

## 4. TV 结构、正文与 handle 引用

### 4.1 20 个 TV 的长度与内容类别 [观测]

`TV count = 20` 对 6 条记录均成立。下表的长度单位是 UTF-16 code unit/字符数；“—”表示在某个周期/某对象长度不同，真实值见三列。

| TV | 359 长度（cycle0/1/2） | 35A 长度（cycle0/1/2） | 观测内容类别 |
|---|---:|---:|---|
| TV0 | 72/72/72 | 72/72/72 | 固定 ASCII 标记 `A@@W@WAM@WALAOAL@RAB@VAN@W@RA?@UACAM@RAA@XABAA@R@XAMAQALAOABA@A@AOADA?A?` |
| TV1 | 10/8/10 | 8/10/10 | U+0324..U+033D 附近的 16-bit 符号串；**长度随保存变** |
| TV2 | 44 | 44 | 同类 16-bit 符号串，未解码 |
| TV3 | 40 | 40 | 同类，未解码 |
| TV4 | 6 | 6 | 同类，未解码 |
| TV5 | 24 | 24 | 固定 `TDBXDATAMAP_BLOCK_BEGIN_` |
| TV6 | 5 | 5 | `T20d1` |
| TV7 | 5 | 5 | `T20d2` |
| TV8 | 5 | 5 | `T20d3` |
| TV9 | 5 | 5 | `T20d4` |
| TV10 | 22 | 22 | 固定 `TDBXDATAMAP_BLOCK_END_` |
| TV11 | 38 | 38 | 固定 GUID `{FB4404A7-2317-4C60-90E7-DEE93987E6F6}` |
| TV12 | 6 | 6 | 同类 16-bit 符号串，未解码 |
| TV13 | 16 | 16 | **UTF-16LE 原始正文** `MTEXT PILOT 基准\r\n`（详见 4.2） |
| TV14 | 44 | 44 | 同类 16-bit 符号串，未解码 |
| TV15 | 40 | 40 | 同类，未解码 |
| TV16 | 8 | 8 | 同类，未解码 |
| TV17 | 6 | 6 | 同类，未解码 |
| TV18 | 48/48/48 | 44/44/44 | 同类；**同 handle 跨周期稳定，两 handle 不同** |
| TV19 | 44 | 44 | 同类，未解码 |

TV5–TV11 与 TV0、TV13 在 6 条记录中完全一致。TV2–4、TV12、TV14–19 的很多 code unit 是 `U+0324..U+033D` 区间的符号；本报告**只记录原始 UTF-16 码元/bit 串**，不声称它们经过 base-26、压缩、加密或可还原为数值。

**TV1 长度与 bit 规模守恒 [观测→推导]**：TV1 从 10→8 字符时，同一 handle 的 record 大小减少 4 字节（=32 bit=2 字符×16 bit）；从 8→10 时增加 4 字节。TV1 是唯一长度随周期变的 TV；其余 TV 长度固定（TV18 的 handle 间差异不随周期变）。因此同 handle 的跨周期大小变化可以由 TV1 的长度变化精确解释；TV1 的长度不是稳定 handle 属性（角色在两 handle 间反转），**不能把 TV1 当高度/页宽等 authored 值候选**；为何是这几个符号串、是否属于某种 opaque/dirty serialization，未解码。

### 4.2 TV13 字符级证据

6 条记录的 TV13 都是 16 code unit、32 字节 data（最后一条的绝对 bit 区间是闭区间外的半开 `[start,end)`）：

| 周期 | handle | TV13 前缀起始绝对bit | TV13 data 绝对bit区间 | UTF-16LE data hex |
|---|---|---:|---|---|
| cycle0 | 359 | 227783 | `[227793,228049)` | `4d0054004500580054002000500049004c004f0054002000fa57c6510d000a00` |
| cycle0 | 35A | 236255 | `[236265,236521)` | 同上 |
| cycle1 | 359 | 227751 | `[227761,228017)` | 同上 |
| cycle1 | 35A | 236255 | `[236265,236521)` | 同上 |
| cycle2 | 359 | 227783 | `[227793,228049)` | 同上 |
| cycle2 | 35A | 236287 | `[236297,236553)` | 同上 |

code unit（顺序）：`004D 0054 0045 0058 0054 0020 0050 0049 004C 004F 0054 0020 57FA 51C6 000D 000A`。文本是 `MTEXT PILOT 基准\r\n`，没有 UTF-16 BOM；控制字符只有 index 14 的 `U+000D`（CARRIAGE RETURN）和 index 15 的 `U+000A`（LINE FEED）。去掉尾部 CRLF 得到 `MTEXT PILOT 基准`，与 README 和原生 LIST 的显示正文一致。

**边界提醒：**原生 LIST 不显示尾随换行不代表负载没有 `0D 00 0A 00`；本 fixture 的正文是单行，不能据此推出多行 MTEXT 的内部分隔符。旧 E1 witness 的 TV13 为 62 code unit，含内部 `\r\r\n` 且没有尾随 CRLF；这与本 pilot 不矛盾（不同作者输入/不同对象），但没有跨对象常量可搬。TV13 在 6 条 record 内均为原始 LE UTF-16，无额外 code page/ANSI，也没有观测到压缩或加密包装。

### 4.3 handle 引用：有界解码与公共 helper 的越界读取

控制符 `000D 000A` 之后的 TV 不是正文；handle 流在 `tail` 的最后 58 bit。使用有界解码器（只读 58 bit）得到 6/6 完全相同的 4 个 token 加 2-bit 子 token 填充：

| token 起点(本地bit) | 形式/编码 | 引用类型位 | 值 | 结束(本地bit) |
|---:|---|---:|---:|---:|
| 0 | form 5 / code 2 | 1 | `0x28F` | 24 |
| 24 | form 5 / code 1 | 1 | `0x11` | 40 |
| 40 | form 4 / code 0 | 0 | `0x0` | 48 |
| 48 | form 4 / code 0 | 0 | `0x0` | 56 |

差 2 bit `11` 在 58-bit 声明边界内、不是一个完整 token；不声称它是引用。原始 58-bit handle 流（6 条相同）：

`0101001000000010100011110101000100010001010000000100000011`

引用目标登记（只读值，不证明语义字段名）：

- `0x28F`：handle 表条目绝对偏移 `0x1027`（4135）；条目 size=68、mc=107、pair=0、type=51，数据字节 `[4138,4206)`。
- `0x11`：handle 表条目绝对偏移 `0x556D`（21869）；条目 size=80、mc=29、pair=0、type=53，数据字节 `[21872,21952)`。
- **[候选，未证明]** 根据该文件原生 LIST 的 `LAYER=PUB_TEXT, STYLE=Standard`，可以推测第一个非零引用对应 layer 表项、第二个对应 style 表项；但本脚本没有解码这两个被引记录的类名/层名字符串，因此“第一个=layer、第二个=style”只是角色候选，不能宣称已从原始字节证明。应后续用 layer/style 表名解码或换层实验核对。旋转、对齐等由对象数据承载而不是这些引用，未从引用直接得出。

**既有 `tch_payload_inspect.decode_handle_refs` 的限制（明确报告，不改 helper）**：该公共 helper 没有接收声明的 handle 区长度，会继续读到对象数据之后。6 条记录实测在正确的 4 个 token 之后都产生越界伪 token：

| 周期 | handle | helper 越界伪 token（“@本地bit”按 helper 自己输出） |
|---|---|---|
| cycle0 | 359 | `0x95@72` |
| cycle0 | 35A | `0x-B6@72` |
| cycle1 | 359 | `0xE046810E91A02035AA42020000@168` |
| cycle1 | 35A | `0x8582C005405012@120` |
| cycle2 | 359 | `0xC546810E91A02035AA4202000000@176` |
| cycle2 | 35A | `0xC2C2C0054050121956800021D288@176` |

这些值位于声明的 `handle_section_end` 之后，不是该对象的 handle 引用；本脚本在 `handle_refs_bounded` 给出有界结果，并在 `handle_refs_public_helper_check` 原样保留 helper 输出供核对。后续使用公共 helper 解析未知对象时必须加边界，否则可能把后续对象字节误当引用；本报告没有修改该 helper。

### 4.4 `tail` 的 gap 17 bit

handle 流前还有 17-bit gap。虽然 handle 流 6 条完全一致，gap 会随周期变化（因此 `tail` 整体都不稳定，但变化**只**在 gap；[观测]）：

| 周期 | 359 gap bits | 35A gap bits |
|---|---|---|
| cycle0 | `01001000000111111` | `11101000000111101` |
| cycle1 | `00101000000111111` | `00001000000111111` |
| cycle2 | `01001000000111111` | `00001000000111111` |

同 handle 跨保存 Hamming：`359: [2,0,2]`（c0~c1,c0~c2,c1~c2），`35A: [4,4,0]`；两 handle 在每个周期的 cross-gap Hamming：`[3,1,1]`。脚本不把 gap 语义化（它可能是填充/句柄区边界编码等）；只把它作为“跨保存可能抖动的区域”的观测，**不能拿 gap 或 tail 当 authored 属性候选**。

---

## 5. 跨保存稳定性 [观测]

脚本以 `(cycle0,cycle1)`, `(cycle0,cycle2)`, `(cycle1,cycle2)` 的 Hamming 距离比较每个区域（长度不等时不做 Hamming，避免对齐伪差）。两个 handle 的**稳定区域完全相同**：

- **三周期逐位相同**：`prefix`、`TV0`、`TV5`、`TV6`、`TV7`、`TV8`、`TV9`、`TV10`、`TV11`、`TV13`、`handle_stream`。
- **长度随周期变**：`TV1`。
- **长度固定但内容有位抖动**：`TV2`、`TV3`、`TV4`、`TV12`、`TV14`、`TV15`、`TV16`、`TV17`、`TV18`、`TV19`、`gap`/`tail`。

各等长可变区域的同 handle 周期 Hamming（`359` / `35A`；顺序 c0~c1, c0~c2, c1~c2）：

| 区域 | 359 同handle周期Hamming | 35A 同handle周期Hamming |
|---|---|---|
| TV0, TV5–TV11, TV13 | 0,0,0 | 0,0,0 |
| TV1（仅等长对） | c0~c2: 15/160 bit | c1~c2: 11/160 bit |
| TV2 | 8,7,3 | 9,9,8 |
| TV3 | 8,2,8 | 5,5,8 |
| TV4 | 11,1,10 | 4,4,0 |
| TV12 | 8,8,2 | 9,8,3 |
| TV14 | 6,11,9 | 9,7,6 |
| TV15 | 4,3,3 | 6,12,6 |
| TV16 | 6,10,12 | 7,7,4 |
| TV17 | 10,3,9 | 4,3,1 |
| TV18 | 10,10,6 | 9,8,11 |
| TV19 | 4,6,6 | 1,1,2 |

TV1 的两 handle 长度序列反向变化（359 `10/8/10`，35A `8/10/10`）；由于长度不同，TV1 的跨 handle 比较只有 cycle2 可做 Hamming=12/160 bit。TV18 虽然内容在位级别有周期抖动，但**长度**在每 handle 三周期都稳定，跨 handle 则稳定不同（48 vs 44）；因此它只是“结构差异候选”，不是内容稳定的 authored 值编码。

周期稳定性含义：仅凭 cycle0→cycle1→cycle2 不能把 TV2–4/12/14–19 的任何具体 bit 当成写入值；这些区域每 save 都可能重新变化。prefix 与 TV0/TV5–11/TV13 的内容/长度稳定，handle 流稳定；`gap` 会抖。

---

## 6. 跨 handle 差异：噪声上限内的候选比较 [观测 → 候选]

### 6.1 按每个 TV 的 Hamming：cross-handle 与同-handle 噪声上限

定义：同 handle 周期噪声上限 = 该 handle 上述三个周期 Hamming 的最大值（TV1 只用等长对）；cross Hamming = 同一保存周期 `359` vs `35A` 的比特差（等长才有意义）。下表 cross 三列顺序 c0/c1/c2。`高于两上限周期`指 cross Hamming **严格大于**该周期两个 handle 各自上限。所有值皆为电视级，不含 prefix/gap/handle（见 6.2）。

| TV | cross Hamming (c0,c1,c2) | 噪声上限 359 / 35A | 高于两上限的周期 | 三周期共同差 bit 数 |
|---|---|---:|---|---:|
| TV0 | 0,0,0 | 0 / 0 | — | 0 |
| TV1 | 等长仅 c2: 12 | 15 / 11（等长对） | — | 不适用（长度不同） |
| TV2 | 5,4,9 | 8 / 9 | — | 0 |
| TV3 | 3,2,2 | 8 / 8 | — | 0 |
| TV4 | 10,3,9 | 11 / 4 | — | 0 |
| TV5–TV11 | 0,0,0 | 0 / 0 | — | 0 |
| TV12 | **7,10,11** | 8 / 9 | **cycle1, cycle2** | **3** |
| TV13 | 0,0,0 | 0 / 0 | — | 0 |
| TV14 | **13,6,7** | 11 / 9 | **cycle0** | **5** |
| TV15 | 6,4,7 | 4 / 12 | — | 0 |
| TV16 | **10,13,13** | 12 / 7 | **cycle1, cycle2** | **6** |
| TV17 | 1,9,1 | 10 / 4 | — | 0 |
| TV18 | 长度不同（48 vs 44），不计算 Hamming | 10 / 11 | — | 不适用 |
| TV19 | **9,6,10** | 6 / 2 | **cycle0, cycle2** | **5** |

- 长度上：6/6 周期 `prefix` 和 `TV18` 两者长度不同；`TV1` 在三个周期里两 handle 长度分别 `(10,8)`, `(8,10)`, `(10,10)`，即前后两次不同、cycle2 相同；其余 TV 两 handle 长度相同。
- 长度相同且三周期完全一致的区域：`TV0`、`TV5`–`TV11`、`TV13`、`handle_stream`。
- **[候选]** 脚本汇总：严格高于两个同-handle 噪声上限的记录是 `TV12, TV16, TV19`，且发生在 2/3 个周期；`TV14` 只在 cycle0 超过两个上限（`any_cycle` 因此包括它）。这是“超过重复噪声级”的**弱统计候选**，不是字段解。
- 这些区域的三周期共同差 bit 位置（0-based，相对该 TV 数据起点）：
  - TV12（96 data bit，3 个共同位）：`[70,71,83]`
  - TV14（704 data bit，5 个共同位）：`[646,647,659,660,662]`
  - TV16（128 data bit，6 个共同位）：`[6,7,19,20,21,22]`
  - TV19（704 data bit，5 个共同位）：`[596,598,662,663,692]`
- 重要读法：TV12 的 3/96 bit、TV16 的 6/128 bit、TV19 的 5/704 bit 都很小；TV12/TV16 数据本身只有 6/8 字符，保存噪声可占到 9/14 bit，因此统计“超限”可能只是低位/边界编码差异或历史/句柄耦合，不能证明高度/页宽/行距/对齐中任何一个。TV18 长度 48 vs 44 是稳定结构候选，但它是 opaque 符号串，未解码，也不能指定哪个 authored 属性控制其长度。TV14 的 5 个共同 bit 位于它后段（长度 44），只在 cycle0 超限；不得把它说成“高度字段”。

### 6.2 prefix、gap、handle

- prefix：长度 `317` vs `381` 与两对象 bundle 同时变化相关；前 317 bit Hamming=33，多出 64-bit suffix，尾对齐 Hamming=123（见 3.2 原始 hex）。同 handle 三周期逐位相同（0 bit 差）。**[候选]** 这是比 TV 级更大的稳定结构差异，但 prefix 是一整块 opaque bit 区（可能包含句柄相关、历史相关与 authored 相关混合内容）；不能定位到子字段，更不能说是 height、pageWidth、lineSpacing 或 alignment。
- handle 流：58 bit 6/6 完全相同（包括两 handle），所以它不区分这两个 authored 对象；只给公共引用 `0x28F`、`0x11` 及两个空引用。
- gap：同 handle 有 2–4 bit 周期抖动，两 handle 的跨 handle 差仅 1–3 bit，完全在保存噪声量级，不能作为属性候选。

---

## 7. 与 README / 旧报告的对照

| 检查 | 结果 | 说明 |
|---|---|---|
| TV 数量是否 20 | **[观测]** 是，6/6 | 不矛盾；本 pilot 全部是 20-TV 结构 |
| TV13 是否 UTF-16LE 正文 | **[观测]** 是，6/6 | 固定 16 code unit，`\r\n` 是末尾控制符 |
| 旧 E1 的 class/type 号能否通用于此 | **不能直接沿用** | 本文件 raw type=522/pair1；旧 witness 的 raw/类号不同；按文件局部映射处理 |
| 旧 E1 的 `\r\r\n` 是否本 pilot 同款内部换行 | **[观测] 否** | 本 pilot 无内部 `\r\r\n`，只有末尾 CRLF；不构成 README 矛盾，不能外推多行分隔符 |
| README authored 值与 raw 字节 | **README 是作者侧来源，raw 未解码出数值** | 无任何已解出的 height/pageWidth/lineSpacingFactor/alignment 数值；不要从 Hamming 反推数值 |
| 公共 helper `decode_handle_refs` 是否安全用于未知对象 | **有限制** | 6/6 记录均越界多出伪 token；有界读取为 4 个 token+2-bit padding；不修改 helper |

未发现 README 与本文件的 record/text_stream/TV 观测相矛盾。唯一需要跟进的是公共 helper 的 handle 读取边界（4.3 节明列原始伪 token，供后续修复或加边界）。

---

## 8. 无法证明的边界与未证实推测

明确**不**声称：

1. **不声称** TV12/TV16/TV19 或 TV14 是 height、pageWidth、lineSpacing 或 alignment 的字段；两个对象**四个值同时变化**（height 300 vs 700，pageWidth 12000 vs 200，alignment left vs justify；lineSpacing 系数都 .4 但 LIST 显示行距 120P vs 280P，随字高变化的物理量与系数本身也混在 bundle 中），无法做单因子归因。
2. **不声称** prefix 的长度差、TV18 的长度差是哪一个 authored 属性；它们也可能反映 handle、持久性/历史、序列化路径或记录长度对齐。
3. **不声称** TV1 的长度与变化是特定压缩、加密或 base-26 算法；未解码任何 opaque 16-bit 符号串，也不声称其码点唯一/完整。
4. **不声称** `0x28F` 必为 LAYER、`0x11` 必为 STYLE：这是与原生 LIST 相符的候选角色，未解码层表/样式表名。
5. **不声称** cycle0 与 cycle2 原生 LIST 文本相同意味着负载相同；6 条中有多个 TV 与 prefix 外的 gap 发生跨保存位抖动。
6. **不声称** 本 pilot 覆盖其他文字内容、多行/控制符、旋转、其他字体样式或其它 TCH_MTEXT 变体；这是两个 authored 输入、一个作者/保存流程下的 3 个周期，样本量小。
7. **不声称** raw type 522 的 `AcDb:Classes` 类名已由本脚本解码；脚本使用的 `TCH_MTEXT` 标签是本 fixture 的 handle/record/LIST 对齐得到的定位名。

因此当前可行结论只有：**record/text_stream 边界、20 TV、TV13 原文、长度守恒/稳定结构、以及不超过噪声级几个比特的弱候选区域**；距离任何 authored 数值字段的解码仍缺单因子差分。

---

## 9. 下一步最小实验设计（与 T30 变化矩阵 owner 衔接）

为把“bundle 候选”变成字段证据，建议下一批原生 authoring witness 由现有 TCH_TEXT/TCH_MTEXT 变化矩阵流程生成，尽量保持同一 DWG 内两个或多个对象为 anchor，并每个配置保存至少 2–3 个周期以估计重复噪声：

1. **固定 baseline**：height=300, pageWidth=12000, lineSpacingFactor=0.4, alignment=left，正文固定 `MTEXT PILOT 基准`，layer `PUB_TEXT`/Standard，rotation 0；同文件放两份相同 baseline（检验句柄位置/历史差）。
2. **单因子变化（一次只改一个，其余保持 baseline）**：
   - height：300 → 700（或 350），pageWidth 保持 12000、0.4、left；
   - pageWidth：12000 → 200（或 6000），height 300、0.4、left；
   - alignment：left → justify（或 center），height/pageWidth/.4 保持；
   - lineSpacingFactor：0.4 → 0.8（或 1.0），其余保持；
   - 内容长度/字符的阴性对照：同长 ASCII 替换、长度 +1、追加 `\r\n`，height/pageWidth/lineSpacing/alignment 均保持。
3. **交叉确认**：对第一步显著变化的 TV 位段做 2×2 组合（例如 height×pageWidth）确认是否可加/线性，以及同一属性在另一基线中是否移动同一 bit 区域（避免混淆配置耦合）。
4. 每次保存对照 TV1/TV18/prefix 长度、gap 与 TV2–4/12/14–19 的跨周期 Hamming 噪声；只有高于重复噪声且随单一属性系统变化的位段才升级为字段候选，再用原生 LIST 的数值与字节解码（如 double/整型/标志位）核对，不能只凭某串字节出现就宣布偏移。

---

## 10. 产物与限制清单

- 新脚本 `docs/cleanroom/evidence/tch_mtext_multivalue_probe.py`：只读，输入仅 manifest 指向的 DWG/日志/README（在内存中读取）；不写夹具，不启动 CAD，无网络。它导入既有公开 helper 而不改其代码。
- 复算输出：默认摘要给出每条 record/text_stream/TV 长度/TV13 检查/有界与越界 handle 引用、稳定性和候选汇总；`--json` 给出全部 TV 的绝对/相对 bit 偏移、原始 UTF-16LE hex、位差位置、后缀/prefix 对比和九项 checks。
- 验证：`11/11` manifest SHA-256 匹配；6/6 record 的末尾衔接下一个 handle 表偏移；6/6 flag/size/文本流解析闭合；6/6 `tv_count=20`；6/6 TV13 原文一致且末尾 CRLF；6/6 有界 handle 的前四个 token 相同；公共 helper 的越界读取在 6/6 记录均被观察并在 JSON 明示（因此测试输出中 `public_helper_overreads_handle_section_all_six=true` 是限制警报，不是格式校验通过）。
- 本次仅新增上述报告与脚本；没有改动现有 `tch_payload_inspect.py`、`tch_mtext_structure.py`、夹具、源码或旧报告，没有运行 git add/commit。文档目录的旧证据由其他 owner 维护；若在本任务外运行脚本请仍设置 `PYTHONDONTWRITEBYTECODE=1`，避免在证据目录产生缓存文件。
