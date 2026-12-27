# T30 原生文字对象：黑盒文字提取与字段见证（2026-12-23）

## 结论

在真实 AutoCAD 2021 + 天正建筑 T30 V1.0 互联版中，对三张原生测试夹具的**工作副本**执行了界面命令和原生只读回读。没有改动夹具，没有解析机器码或调用 #1310 衍生实现。

本次获得了两类有效见证：

1. **正文与换行的独立输出**：`文字表格 → 文字提取 (TTextraText) → 输出记事本` 对 `TCH_TEXT`、`TCH_MTEXT` 和混合图都成功导出 GBK/ANSI 文本。单行内容完整；`TCH_MTEXT` 的三行内容完整，且换行字节形态与普通 CAD `TEXT` 不同。
2. **原生对象自身的属性回读**：AutoCAD `PROPERTIES`（天正单行/多行文字）和原生 `LIST` 命令直接报告样式、字高、旋转、对齐、图层、宽度类属性和行距。`TCH_TEXT` 正文在 `LIST` 中也完整；`TCH_MTEXT` 的 `LIST` 正文只显示最后一行，是**部分正文见证**，不能当完整正文 oracle。

**没有获得的字段**：两种原生对象的 `PROPERTIES` 与 `LIST` 均不暴露插入点、锚点、包围框或绝对坐标；`TCH_TEXT` 没有暴露实际行宽，`TCH_MTEXT` 只有段落宽度。`文字转化 (TTextConv)` 的方向是选普通 ACAD 单行文字，未产生 TCH 字段输出。

T30 的 `图形导出 (ZTDC)` 可以产生普通 CAD 文件，但 **T3 输出是拆片后的派生几何，不能作为原生字段 oracle**；T8 输出仍保留专有对象，也不是普通文字字段输出。

所有新文件位于 `eng/cleanroom/fixtures/tianzheng-t30/text-witness/`；逐文件大小、SHA-256、角色与可信级别见同目录 `manifest.json`。

## 输入、环境与约束

| 项目 | 观测 |
| --- | --- |
| 应用 | `T30天正建筑软件 V1.0互联版 For Autodesk AutoCAD 2021`，中文界面 |
| AutoCAD COM `Version` | `24.0s (LMS Tech)` |
| 打开夹具时 AutoCAD 提示 | 正在打开 AutoCAD 2018 格式的文件；模型重新生成后 T30 能显示对象 |
| 操作对象 | 只操作任务启动的 AutoCAD/T30 进程及 `.cleanroom-run-witness/t30-text-witness/in/` 下的三份副本；该路径仅记录采集时的临时位置，副本已清理且不是归档依赖 |
| 原生 TCH_TEXT 夹具 | `t30-native-tch-text-AC1032.dwg`，SHA-256 `ef3a428878cd2f12d182c9c36cb0745a82d2cafd098e3acdc032fe7c7be012c7` |
| 原生 TCH_MTEXT 夹具 | `t30-native-tch-mtext-AC1032.dwg`，SHA-256 `a1ec489969e364d45cb241143835c86bad199c202ee1b191c970117dcddca318` |
| 原生混合夹具 | `t30-native-text-mixed-AC1032.dwg`，SHA-256 `cda927f3681534c27c37818abf3e90930807ab16c14574229bca89f496a91270` |
| 原夹具保护 | 操作后重新计算的三个原夹具 SHA-256 与上表一致；未 `git add`/`git commit` |

文中归档输出的相对路径均相对于 `eng/cleanroom/fixtures/tianzheng-t30/text-witness/`，与 `manifest.json` 的 `outputs[].path` 同一基准。`manifest.json` 的 `sources[].fixture` 是仓库根相对路径，只指向三张原有夹具；清单不记录、不依赖已清理的工作副本路径。临时工作目录只用于副本、运行和归档，不写入作为 oracle 的字段路径。

## 实际操作与结果

### 1. `文字表格 → 文字提取`：正文见证

在 CUA 展开的天正左侧“文字表格”菜单中看到“文字提取”等条目；用真实 GUI 打开对话框并读取其控件：

- 提取对象：单行/多行文字；其他为箭头引注、引出标注、属性定义、指向索引、剖切索引、做法标注、索引图名、图名标注。
- 排序方式：X向 / Y向 / 选择顺序。
- 处理方式：转多行文字 / 输出记事本 / 输出word。
- 实际采集配置：仅“单行/多行文字”勾选（其他类型和“全选”均不勾），“Y向排序”，“输出记事本”，确定。副本在 AutoCAD 中通过 CUA Ctrl+A 预选；命令直接处理预选对象并出现标准“另存为”，将输出写到归档路径。

输出文件无 BOM，按 GBK 解码得到的精确内容：

- `extracts/text-extract-notepad-run1.txt`（25 B）
  ```text
  CLEANROOM 天正文字 2026\r\n
  ```
  原始字节为 ASCII + GBK：`434c45414e524f4f4d20 ccecd5fdcec4d7d620 32303236 0d0a`。
- `extracts/mtext-extract-notepad-run1.txt` 与 `run2.txt`（各 77 B，**逐字节相同**）
  ```text
  天正多行文字 CLEANROOM\r\r\r\n
  第一行 墙厚 200 mm\r\r\r\n
  Second line alpha beta 2026\r\n
  ```
  即两处行间分隔都是 `0D 0D 0D 0A`，末行以一个 `0D 0A` 结束。
- `extracts/mixed-extract-notepad-run1.txt`（93 B）
  ```text
  CLEANROOM 天正文字 2026\r\n
  PLAIN CAD MIXED 2026\r\n
  组合图 TCH_MTEXT\r\r\r\n
  第二行 混合文字对象 2026\r\n
  ```
  同一图里普通 `TEXT` 控制对象以普通 `\r\n` 输出；TCH_MTEXT 内部行的三 CR+LF 被保留，TCH_TEXT 内容完整，Y向排序把普通 TEXT 插在其间。

**可信度**：正文为独立强见证（T30 自己从原生对象生成的外部纯文本，不经本库解析）。换行分隔符是可观测原始字节；不能据此直接推内部字段布局。记事本只证明内容/行分隔/排序结果，不证明字高、坐标或宽度。混合图记事本只做了 1 次；单行记事本有效产出只有 1 次；多行记事本经两次一致，T3 的结构重复性见下。

### 2. 原生 `PROPERTIES`：对象类型与可通过界面读出的字段

选中单图副本的原生对象后，在 AutoCAD 打开 `PROPERTIES`；它是任务进程拥有的“特性”浮动面板，CUA 主窗截图不包含该 overlay，因此对任务自有桌面区域 `(0,50,360,720)` 只读截屏保存原样 PNG。

`TCH_TEXT` 的对象类型下拉显示 **天正单行文字**（`screenshots/tch-text-properties.png`）：

| 分类 | 字段与见证原值 |
| --- | --- |
| 常规 | 颜色 `ByLayer`；图层 `PUB_TEXT`；线型 `ByLayer`；线型比例 `1`；打印样式 `ByColor`；线宽 `ByLayer`；透明度 `ByLayer`；超级链接空；出图比例 `100`；布局转角 `0`；对象控制 `无` |
| 数据 | 字高 `350.0`；对齐方式 `左下(BL)`；转角 `0`；文字样式 `Standard`；文字内容开头可见 `CLEANROOM 天正文字…`（面板截断，完整正文由 LIST/记事本给）；宽度因子 `1`；倾斜角度 `0`；背景屏蔽 `否` |

`TCH_MTEXT` 的对象类型为 **天正多行文字**（`screenshots/tch-mtext-properties.png`）：

| 分类 | 字段与见证原值 |
| --- | --- |
| 常规 | 颜色 `ByLayer`；图层 `PUB_TEXT`；线型 `ByLayer`；线型比例 `1`；打印样式 `ByColor`；线宽 `ByLayer`；透明度 `ByLayer`；超级链接空；出图比例 `100`；布局转角 `0`；对象控制 `无` |
| 数据 | 字高 `300.0`；对齐方式 `左对齐`；转角 `0`；文字样式 `Standard`；段落宽度 `12000.0`；行距系数 `0.40` |

**可信度**：原生只读强见证。面板截图里的值是人工转录；UIA 可独立读到对象下拉类型、全部类别名称，但自绘属性单元格值不是 UIA value。单图初始 CUA 截图 `tch-mtext-render.webp` 前两行汉字显示缺字方框；属性面板和记事本仍读回正确汉字，混合图 `mixed-render.webp` 也正常显示全部内容。因此渲染截图只作展示弱旁证，绝不用于正文真值。

### 3. 原生 `LIST`：可追溯的命令行输出

对每个原生副本空闲时通过 AutoCAD COM `SendCommand("_.LIST\n_ALL\n\n")` 只读列出对象；从任务自有 AutoCAD 命令历史窗口的 UIA `Document` 原样提取为 `readbacks/*-LIST-native.txt`。混合图有分页提示“按 ENTER 键继续:”，用 CUA 对命令窗发送 Enter 继续完毕。日志只含命令、提示和结果，不含本机临时目录。

`TCH_TEXT`（`readbacks/text-LIST-native.txt`，来自 text-only 副本）：

```text
DXF名称: TCH_TEXT
对象句柄: 2B6
图层: PUB_TEXT
颜色: 随层
比例: 100
对象类型: 文字
文字内容: CLEANROOM 天正文字 2026
文字样式: Standard
对正方式: 左下
文字高度: 350.0P
旋转角度: 0
```

`TCH_MTEXT`（`readbacks/mtext-LIST-native.txt`，来自 mtext-only 副本）：

```text
DXF名称: TCH_MTEXT
对象句柄: E1
图层: PUB_TEXT
颜色: 随层
比例: 100
对象类型: 多行文字
Second line alpha beta 2026
文字样式: Standard
页宽: 12000.0P
文字高度: 300.0P
旋转角度: 0
行间距: 120.0P
```

混合副本的 `readbacks/mixed-LIST-native.txt` 同时包含 DXF 原生普通 `TEXT` 控制对象和三件 TCH 对象。普通 `TEXT` 句柄 362，图层 `0`，Standard，字体 `gbenor.shx gbcbig.shx`，起点 `X=1000 Y=500 Z=0`，高度 `250`，内容 `PLAIN CAD MIXED 2026`，旋转 `0`，宽度比例因子 `1`，倾斜 `0`，注释性否。该控制证实 LIST 格式在普通 CAD 单行文字上工作正常，也反衬 TCH_TEXT 的 LIST 不打印坐标/宽度。

**判定**：

- TCH_TEXT 的 LIST 正文完整，与记事本完全一致；字高 350.0、Standard、左下、旋转0、图层PUB_TEXT 与 PROPERTIES 一致。**强原生见证**。
- TCH_MTEXT 的 LIST 仅输出最后一行 ASCII 文本，漏掉前两行，虽有正确样式/宽/高/旋转/行距，**正文只算部分见证，不能冒充完整正文 oracle**。完整正文由记事本与“转多行文字”预填文本旁证补足。
- `P` 后缀照录。高度 300.0P、页宽 12000.0P、行间距 120.0P 与属性面板的 300.0、12000.0、系数0.40 相容（0.40×300=120）；不要自行把 P 解释为文件原始 double。
- `比例:100` / 出图比例100 是 T30 原生属性显示；不是从 T3 文件反推的原始高度。

### 4. 未取得位置、锚点和真实包围宽的明确证据

- `TCH_TEXT` 的属性列表没有“插入点/位置”；有“宽度因子 1”和倾斜角，不是实际文字行宽。`LIST` 也无插入点、边界框或宽度。
- `TCH_MTEXT` 的属性与 `LIST` 有段落宽度12000及字高300、行距，但没有插入点、锚点、矩形范围或换行后真实宽高。
- ActiveX 只可读公开 `ObjectName=TDbText/TDbMText`、`Layer=PUB_TEXT`、`Height=350/300`、`Rotation=0`；访问文本相关属性未得到几何锚点。对字形坐标做 CUA 双击未触发内置编辑命令，不据此猜测编辑字段。
- T3 导出的普通 TEXT 起点/高度是**转换算法派生的字形拆片值**，不能倒推原 TCH 对象的 anchor、width 或 raw height。

因此位置/锚点/实际宽度均列**未决**，需要更高保真且合法黑盒字段导出或独立真实 T30 行为观测。

## 图形导出的派生 CAD：有效性与字段

### T3（天正3）两次独立导出

对 mixed 工作副本运行 ZTDC → 图形导出，保存类型 `天正3文件 (*.dwg)`，CAD 版本 `AutoCAD 2004文件`，内容 `全部内容`。产生：

| 文件 | 大小 | SHA-256 |
| --- | ---: | --- |
| `exports/mixed-t3-AC1018-run1.dwg` | 14872 | `b58379f471b3d384191c28a5ad0b5a0fdee0a9668ac0e3bfed84f9819a62fbf3` |
| `exports/mixed-t3-AC1018-run2.dwg` | 14872 | `ba901762b94dd3e66826bc693f89123d48a8e236c19e2bb80a1455fcd25b5c27` |

两次 DWG **字节不一致**（各为独立导出，文件哈希不同），但公共探针返回的完整 `document` 结构两轮**完全相等**。故派生字段可重复，文件容器不是逐字节确定，不能把一次制品的 hash 当稳定算法输出。

使用现有公共探针 `eng/cleanroom/Probe:read` 读取副本，分别保存 default 和 `--keep-unknown --keep-unknown-objects` 投影（`probes/mixed-t3-AC1018-run*-default.probe.json`、`...run1-retained.probe.json`）。两轮 default 都是 header `AC1018`，`*Model_Space` 中 9 个 `TextEntity`，无原始 TCH_TEXT/TCH_MTEXT typed 对象。普通控制对象不变：`PLAIN CAD MIXED 2026`，层`0`，Standard，插入点 `[1000,500,0]`，高250，旋0，宽因子1。

派生普通 TEXT（均为 `TextEntity`，层 `PUB_TEXT`，样式 `Standard`，旋转0，宽度因子1）：

| 原对象 | 派生正文（各为一个普通 TEXT） | 派生插入点 (x,y,z) | 派生字高 |
| --- | --- | --- | ---: |
| TCH_TEXT | `CLEANROOM` | `[29050.2155151185, 33141.859237053664, 0]` | 35000 |
| TCH_TEXT | `天正文字` | `[253633.5488484518, 33141.859237053664, 0]` | 33758.86524822695 |
| TCH_TEXT | `2026` | `[369431.4211888774, 33141.859237053664, 0]` | 35000 |
| TCH_MTEXT | `组合图` | `[43776.92081473407, -9520.858793300577, 0]` | 28936.170212765956 |
| TCH_MTEXT | `TCH_MTEXT` | `[121968.4101764362, -9520.858793300577, 0]` | 30000 |
| TCH_MTEXT | `第二行` | `[43776.920814734076, -51520.85879330058, 0]` | 28936.170212765956 |
| TCH_MTEXT | `混合文字对象` | `[121968.41017643621, -51520.85879330058, 0]` | 28936.170212765956 |
| TCH_MTEXT | `2026` | `[263351.3888998405, -51520.85879330058, 0]` | 30000 |

**为什么不是字段 oracle**：原本各一个富文字对象被拆成三个/五个独立普通 TEXT；切片插入点是重排后的字形位置，不等于原插入点；ASCII 字高约为原生显示高×100（350→35000，300→30000），中文片段又变为非整百的 33758.865/28936.170，说明转换按字体/字形度量调整，不是直接复制原生字高；两行 MText 被降成两排五个普通 TEXT，段落宽度/行距系数/原对齐等没有以普通 CAD 字段保留。T3 只可算**部分有效派生**：对分词内容/大致布局是可观察结果，但不能当原生字段真值或独立完整 oracle。它是普通 CAD 输出，不证明 ACadSharp 或原生 DWG 的 typed 支持。

### T8（天正8）结果是否定/弱旁证

同一 mixed 副本用 ZTDC → 保存类型 `天正8文件 (*.dwg)`，仍 `AutoCAD 2004文件`、全部内容，生成 `exports/mixed-t8-AC1018-run1.dwg`，15032 B，SHA-256 `23105d8f2da34757d17cf67650af591c19563c3be2144c81a6e10d18a7a2e80e`。只导一次，位于 `probes/mixed-t8-AC1018-run1-*.probe.json`。

- default 公共探针：模型空间只见普通控制 TEXT 1 个；两个 TCH 产生 “Unlisted object with DXF name TCH_TEXT/TCH_MTEXT read as Unknown…” 类警告。故不能把 default 结果“只有普通文本”误读为 T30 转出了普通字段。
- retained 模式：`*Model_Space` 有 3 个实体 `{TextEntity:1, UNKNOWN:TCH_TEXT:1, UNKNOWN:TCH_MTEXT:1}`；专有对象仍在，句柄相对原件变为 `0xD`/`0x13`，图层仍 `PUB_TEXT`，类名 `TDbText/TDbMText`。普通控制 TEXT 句柄0x14和字段不变。
- **判定**：不是普通 CAD 文字字段输出，不能作字段 oracle；只证明 T8 导出仍保留专有类型，且当前公开探针对其不认识。不是 typed 支持证据。

## 其他尝试与阻塞

- **转多行文字**：在 TCH_MTEXT-only 副本预选后选 TTextraText 的“转多行文字”，T30 打开自己的“多行文字”编辑对话框，文档控件预填 `天正多行文字 CLEANROOM\r\r\n第一行 墙厚 200 mm\r\r\nSecond line alpha beta 2026\r\n`，三行/中文齐全。对话框新建格式显示 行距系数0.40、Standard、两端对齐、页宽200、字高3.5、转角0；这些是新造文本对话框当前值，**不等价于原 TCH_MTEXT 属性的左对齐/段宽12000/字高300**。取消未生成对象，所以只作为换行/正文的**弱旁证**，不是第二个独立实现 oracle。
- **文字转化**：点击“文字转化”启动 `TTextConv`，原生命令提示 `请选择ACAD单行文字:`。方向要求普通 ACAD 单行文字，不是把 TCH 字段直接吐出；选择输入试验未成功，及时 Escape 取消，无派生产物、无字段见证。
- **属字转换**：菜单打开小型“属字转换”窗口，含 字转属性/属性转字/分解块属性转字、目标文字 CAD文字/天正文字，属块属性转换，不对应本次 TCH 单/多行字段；立即关闭，无派生产物。
- **记事本/Word等其它方式**：Word 未试；记事本已输出原始 GBK 文本。T30 对记事本文件名默认 `text1.txt`，保存到非工作路径会需要标准另存为，均已处理。
- **文本输出 limit**：`TCH_MTEXT` 的 LIST 正文只末行是实际输出缺陷/限制，不尝试用 T3 拼接冒充完整原生字段。
- **输入问题**：CUA浮动词窗的UIA值与实际动态输入缓冲不同步，早期误输入已取消不用于字段；最终证据来自成功输出和空闲态COM只读回读。不安装软件、不改许可、不读取或反汇编 ARX 机器码、不使用 #1310 衍生实现。

## 证据分级

| 字段/产物 | 结论 | 等级与依据 |
| --- | --- | --- |
| TCH_TEXT 正文 | `CLEANROOM 天正文字 2026` | **独立强见证**：T30记事本外部输出；原生LIST一致；属性面板截断前缀一致 |
| TCH_MTEXT 正文/换行 | 三行完整；两处 `\r\r\r\n` | **独立强见证**（内容与分隔字节）：记事本两次一致；转多行文字预填旁证。原生LIST只末行，为部分见证 |
| TCH_TEXT 字高/样式/图层/旋转/对齐/宽度因子/倾斜/背景屏蔽 | 350.0；Standard；PUB_TEXT；0；左下(BL)；1；0；否 | **强原生见证**：PROPERTIES与LIST双读一致；颜色等常规见上表 |
| TCH_MTEXT 字高/样式/图层/旋转/对齐/段落宽度/行距系数 | 300.0；Standard；PUB_TEXT；0；左对齐；12000.0；0.40 | **强原生见证**：PROPERTIES+LIS符合（行间距120.0P、页宽12000P）；注意List正文不完整 |
| 混合普通TEXT控制 | 内容、插入点、h250、旋转0、宽因子1等 | **强控制旁证**：原生LIST、T3/T8探针一致，证明普通CAD字段格式基线 |
| TCH对象位置/锚点/真实包围框/段落实际宽 | 未得 | **未决**：原生PROPERTIES/LIST不暴露；ActiveX也无可引用真值 |
| T3 派生文本(9个普通TEXT) | ASCII/汉字拆片、重排坐标、不同派生字高 | **部分有效派生/弱 oracle**：可追溯、两轮结构一致，但不是原生字段映射且非typed支持 |
| T8 导出 | default仅普通控制TEXT，retained两未知专有对象 | **否定/弱旁证**：不是普通字段导出，反而证实仍专有 |
| 渲染截图 | 三份可看到字形；mtext-only初次缺字方框、mixed正常 | **弱展示旁证**：不用于语义真值 |

## 输出文件清单与摘要

归档根：`eng/cleanroom/fixtures/tianzheng-t30/text-witness/`。`manifest.json` 的 `output_count` 与 `outputs` 数组长度均为 **20**，仅计下列前20项归档输出；`manifest.json` 本清单是第21个归档文件，不列入自己的 `outputs`。证据报告位于 `docs/cleanroom/evidence/`，也不计入该20项。

| 相对归档路径 | 字节 | SHA-256 / 内容摘要 |
| --- | ---: | --- |
| `extracts/text-extract-notepad-run1.txt` | 25 | `8390480d…`；TCH_TEXT 正文一行 GBK/CRLF |
| `extracts/mtext-extract-notepad-run1.txt` | 77 | `32d1f323…`；TCH_MTEXT 三行 GBK，两处三CR+LF |
| `extracts/mtext-extract-notepad-run2.txt` | 77 | `32d1f323…`；与run1逐字节相同 |
| `extracts/mixed-extract-notepad-run1.txt` | 93 | `5be76e5c…`；普通TEXT与两TCH按Y向输出 |
| `readbacks/text-LIST-native.txt` | 614 | `0f1c6f1f…`；TCH_TEXT原生LIST |
| `readbacks/mtext-LIST-native.txt` | 607 | `13970399…`；TCH_MTEXT原生LIST（仅末行正文） |
| `readbacks/mixed-LIST-native.txt` | 1703 | `cc6b250d…`；三对象LIST含分页标记 |
| `screenshots/tch-text-properties.png` | 18559 | `10f2ad1e…`；原生TCH_TEXT属性面板 |
| `screenshots/tch-mtext-properties.png` | 16970 | `08d264ed…`；原生TCH_MTEXT属性面板 |
| `screenshots/tch-text-render.webp` | 96520 | `5d74979e…`；CUA归一化截图 |
| `screenshots/tch-mtext-render.webp` | 99138 | `93b3f01f…`；CUA归一化截图，初始缺字方框仅展示 |
| `screenshots/mixed-render.webp` | 106504 | `b9f941c7…`；CUA归一化截图 |
| `exports/mixed-t3-AC1018-run1.dwg` | 14872 | `b58379f4…`；T3普通TEXT派生候选 |
| `exports/mixed-t3-AC1018-run2.dwg` | 14872 | `ba901762…`；字段与run1一致、字节不同 |
| `exports/mixed-t8-AC1018-run1.dwg` | 15032 | `23105d8f…`； retain专有类型 |
| `probes/mixed-t3-AC1018-run1-default.probe.json` | 10549 | 公共探针 default；9派TEXT |
| `probes/mixed-t3-AC1018-run1-retained.probe.json` | 10361 | retained模式 |
| `probes/mixed-t3-AC1018-run2-default.probe.json` | 10549 | 重复投影；document==run1 |
| `probes/mixed-t8-AC1018-run1-default.probe.json` | 7258 | default仅普通控制TEXT、警告 |
| `probes/mixed-t8-AC1018-run1-retained.probe.json` | 7320 | retained普通控制+2未知 |
| `manifest.json` | — | 机器可读来源、操作、角色、分类、完整SHA-256和字节数；hash以文件自身重算为最终 |

`manifest.json` 的 `outputs[].path` 均相对归档根，`sources[].fixture` 均相对仓库根；工作副本路径不是清单字段。所有派生 DWG 由原夹具工作副本经 T30 GUI 操作独立生成，小文件保留；未保存会污染原夹具的修改。结束时已关闭本任务启动的 AutoCAD/T30 并移除临时副本/重跑物，只保留本归档和本记录。

## 下一步建议

1. 若需要坐标/锚点/真实边界宽度，优先寻找真实 T30 的合法字段/表格输出或更保真的中性交换协议；本次已证明普通记事本正文、原生PROPERTIES和LIST不能给这些字段，不能以T3拆片坐标冒充。
2. 若必须用T3普通CAD输出作测试候选，应明示它是“T3派生字形/布局输出”，只可核对分词文本与近似位置；不要回灌为ACadSharp应逐步精确复现的原生字段真值。
3. 若要补完整TCH_MTEXT原生输出见证，应保存T30“转多行文字”对话框预填文本的截图/UIA及真实生成后的再次提取，核对生成的新对象是否改变原对齐/宽/高度；本次只确认预填内容后取消，不能把新对象设置归给原对象。
4. 为最终字段 oracle，请以本次强见证概括：正文/换行、字高/段宽/行距系数/样式/图层/对齐/旋转/宽度因子等；明确 `P` 显示值、出图比例100及T3×100/字体变高是不同坐标系或派生行为。位置类字段保持未决，等待独立强见证。
