# 更新记录

## v0.1（内部版本 0.1.0）— 2026-12-16

- 首个正式版。插件更名为 **Libris**，版本号重新计数（内部三段式版本 0.1.0，界面显示 v0.1）；功能与 local.60 一致（Sato 实机确认「没问题 很完美」），本版只做改名、版本与发布整理，不改搜索/预览/放置行为。
- 改名范围：面板、AD Panels 菜单、设置、关于、安装器与安装包全部显示 Libris，插件注册改为 `Libris.ins`。数据目录改到新文件夹：全局缓存 `Documents\Libris`、设置与日志 `%LOCALAPPDATA%\Libris`、工程总库 `Libraries\Libris\Unified\Libris.SchLib/PcbLib`，不兼容旧版 LibrarySearch 数据目录、不做迁移（旧数据留在原地不用）。仅内部程序集与宿主 DLL 文件名保留 LibrarySearch 标识（冻结宿主适配 ABI）。安装器会备份并移除旧 `LibrarySearch.ins` 注册，避免 Panels 里出现两个面板，可用 Uninstall.cmd 回退。
- 更新通道：关闭上游官网更新检查（上游 1.1.9 会被误判为比 0.1.0 新），更新改走本仓库 Release。
- 上游同步：已合并上游 LibrarySearch v1.1.9；本仓库为上游的 GitHub fork，同步方式见 docs/UPSTREAM.md。致谢 LibrarySearch、LCSC Workbench、SeEx 及全部参考仓库，见 README 与 SOURCE_ORIGINS.md。
- 此前 v1.1.9-local.1 至 local.60 为本地验证系列，条目保留在下方归档。
- v0.1 修复（2026-12-16 晚，Sato 实机反馈）：①总库堵死修复——改名遗漏：修复/采纳的备份校验仍查旧名 LibrarySearch.SchLib/PcbLib，必抛「备份时总库发生变化」，已改 Libris 新名；全局自动采纳对 only-in-baseline（总库缺器件）不再堵死，采纳修改后重建自动补回缺失器件，手动「采纳总库修改」在只有缺失器件时也给出备份补回出口；放置/获取/修复/采纳/删除/查看前若 Libris.SchLib/PcbLib 在 AD 打开且未保存，中止并提示先保存或关闭，防止 AD 保存旧版覆盖刚重建的总库；总库不一致报错补恢复指引。②index -1 弹框定点修复（2026-12-17 Sato 日志确证）——根因：WinForms `ListView.HitTest` 在原生命中测试无条目时（如短结果列表下方空白区划过）内部以 index -1 抛 ArgumentOutOfRangeException，堆栈落在结果列表 MouseMove 悬停处理（选中第 2 行、5 条结果后划列表触发）。修复：全部 HitTest/GetItemAt 调用点（结果列表悬停与点击取消选中、已下载列表双击/右键、工具栏拖动排序）统一走安全封装 ListHit——空表/无句柄/客户区外直接判无命中，框架 index -1 异常按无命中处理，其他异常不吞；面板 UI 异常捕获层改为记日志+状态栏提示、不再冒泡弹 AD 崩溃框。诊断包的 DIAG 结构化日志与冒泡捕获已撤。另修点击已选行取消选中的候选行在列表重建后失效。回归新增 LibrisFixTests 并接入 CI 无头回归 job。待 Sato 实机验：总库未保存时获取被拦并提示、保存后可获取；搜完划列表（含列表下方空白区）与拖分隔条不再弹 index -1。③预览双修复（2026-12-17 Sato 对照 Workbench 反馈，ADUM4135BRWZ-RL C660942）——焊盘形状：EasyEDA OVAL 是胶囊形（stadium，r=min(w,h)/2）却被画成椭圆，两头收尖成透镜形；Web 预览（preview.js）与 GDI 预览（PreviewPane.cs）统一改胶囊圆角矩形，圆角改真圆弧，ROUNDRECT 同步，ELLIPSE/CIRCLE 不变。3D 鬼影：预览面数上限 20,000 且超限隔面抽取，31,376 面 SOIC 被抽掉约三分之一面片、主体破洞呈透明鬼影；上限提到 60,000（该器件完整保留），超限改顶点聚类抽稀保持表面闭合，3D 材质改 DoubleSide 防面片朝向不一致被剔除。仅预览层，实际 SchLib/PcbLib 与库中 3D 模型无恙。待 Sato 实机验：C660942 焊盘胶囊形、3D 主体不透明完整，再看一颗面数少的器件确认无回退。

## 1.1.9-local.60 — 2026-12-16

- 填充先画、引脚次之、线/无填充轮廓最后（Sato 新规则原话：「凡是你要填充的都先画再画引脚最后再用线画一个边框或者用无填充的多边形」；local.59 引脚先写、全部图形后写，芯片主体填充盖住引脚名，RT9013 截图 pin names 消失）。改 SchLib 写入器 write_component_records 记录顺序：1) 所有填充图形先画（is_filled 且非透明：芯片主体填充矩形/圆角、二极管填充三角、MOSFET 填充箭头等多边形、填充椭圆/扇形；主体填充与图形填充两类都在引脚前，颜色分类保持 local.56 两类分别自定义，箭头属图形填充不并入主体色）；2) 再画引脚，引脚名/号在填充之上可见；3) 最后线/无填充图形（线、折线、弧、贝塞尔、原本无填充的图形）在引脚后盖引脚线，填充多边形/椭圆/扇形另加无填充轮廓副本在关闭段（引脚后、边框前）盖引脚线；主体边框折线仍关闭记录流最后（local.58 两层、不增框、旧四框收敛保持）。重写库幂等：已有的无填充轮廓副本（透明无填充且与填充图形同几何）识别收敛、每次重写只再生一份不翻倍，孤立的透明图形（无填充孪生）按真实图形保留。IndexInSheet 随记录流同序。引脚原长、连接点、两类颜色、SS34 并排预览、拖动一律不动。Acquisition bump 到 source-pin-width-slot-path-18-filledfirst，local.59 缓存（-17-pinsfirst，填充盖引脚名）不可复用、强制重新获取。回归：转换器 diode_and_mosfet 测试改新顺序（diode_and_mosfet_filled_first_outlines_after_pins：填充矩形/三角/椭圆/扇形在引脚前、折线/弧/线与三类轮廓副本在引脚后、边框最后、IndexInSheet 同序、连写三遍轮廓不增），边框测试断言改为填充框在引脚前；新增 Local60Tests 并注册回归清单两处，Local55-59Tests 期望同步新值；cargo 全量通过，三核心编译 0 错误。成品转换器真跑三样本核对记录顺序/IndexInSheet：芯片 MT9700（C89855，5 脚）填充矩形 IndexInSheet 0 在五脚（槽位 1-5）前、边框折线 18 记录最后；MOSFET AO3401A（C15127，3 脚）两填充箭头 IndexInSheet 0-1 在三脚（槽位 2-4）前、沟道/栅极折线 5-15 在引脚后、两无填充箭头轮廓副本 28-29 关闭段最后；二极管 1N4148W（C7420318，2 脚）源数据三角本身无填充（记录无 ISSOLID，源填充状态保留口径不变），按规则作线图形在引脚后（三角 IndexInSheet 2、竖条 3，引脚槽位 0-1），无填充盖引脚名、故不生成轮廓副本。待 Sato 实机验：重新放置芯片/二极管/MOSFET，看引脚名不被盖、边框/轮廓盖引脚线。未声称已修好。

## 1.1.9-local.59 — 2026-12-16

- 引脚先写、其余图形后写（Sato 定：除引脚外都最后画、不需区分图形类型；二极管/MOSFET 等图形记录最后画盖住引脚，不盖引脚字，边框最后画原则不变，拖动不动）。改法在 SchLib 写入器 write_component_records：二进制 Pin 记录提到组件记录流最前（占 IndexInSheet 前段序号），其余全部图形记录（主体填充矩形/圆角、二极管三角多边形与竖条、MOSFET 沟道/栅极折线与线、箭头、弧、椭圆、贝塞尔）一律排在引脚之后，IndexInSheet 随记录流递增、图形盖引脚线；文字记录（标签/参数/模型）仍在图形之后，无填充边框层仍关闭记录流最后（local.58 两层与边框最后不变，旧四框收敛不变），引脚原长与电气连接点不变。Acquisition bump 到 source-pin-width-slot-path-17-pinsfirst，local.58 缓存（-16-borderlast，图形在引脚下）不可复用、强制重新获取。回归：转换器新增 diode_and_mosfet_graphics_are_written_after_pins（RECORD=14/7/6/8/12/13 全在引脚后、边框折线最后、IndexInSheet 同序），边框测试断言改为引脚在填充框前；新增 Local59Tests 并注册回归清单两处，Local55-58Tests 期望同步新值；cargo 全量通过。成品转换器真跑三样本核对记录顺序：二极管 1N4148W（C7420318，2 脚）图形 RECORD=7/6/6/6 的 IndexInSheet 2-5（引脚占 0-1）；MOSFET AO3401A（C15127，3 脚）图形 IndexInSheet 3-15（引脚占 0-2）；芯片 MT9700（C89855，5 脚）填充矩形 IndexInSheet 5、边框折线 18 记录最后。待 Sato 实机验：重新获取二极管/MOSFET 放置，图形盖引脚线、引脚名/号不被盖，芯片边框仍压引脚。未声称已修好。

## 1.1.9-local.58 — 2026-12-16

- 符号只留两层、边框最后画（Sato 实测 local.57 符号有四个框、边框仍未压引脚；方案：删掉多余三个框，只留填充框，再画一个框在上层盖引脚，上层边框用线或无填充矩形、不能填充否则盖引脚字，且一定要最后画、记录最后，否则盖不住；拖动已丝滑、本版不动拖动）。根因：local.54-57 写入器每次写库都给每个矩形再加一条边框描边副本，统一库放置重写一次翻一倍（2→4，再写 8）。改法在写入器 body_layers：直角主体=填充矩形（引脚下）+无填充闭合折线边框（四边线、与填充框同色同宽），圆角主体=填充圆角矩形+透明无填充描边副本保圆角；边框记录在组件记录流最后（引脚/标签/参数/模型之后），IndexInSheet 最高且每次重写按流顺序重盖，不再沿用回读旧序号；旧四框（填充+透明副本×3）与重复折线重写一次收敛为两层，之后重写不增；引脚原长伸入边框、电气连接点不变。两类颜色（主体/图形分开）、SS34 并排预览、性能改动不回退。Acquisition bump 到 source-pin-width-slot-path-16-borderlast，local.57 缓存（-15-indexinsheet，四框符号）不可复用、强制重新获取。回归：转换器边框测试断言 RECORD=14 一条、RECORD=6 一条且在全部参数记录之后、回读矩形1/折线1（闭合五点）、连写两遍不增、旧四框与圆角收敛两层；新增 Local58Tests 并注册回归清单两处，Local55/56/57Tests 期望同步新值；顺修 altium 线宽映射过期测试断言（TSize Zero=0/Small=1/Medium=2/Large=3 与现行映射一致）。成品转换器真跑 C89855 MT9700 三路（Classic/Modern 圆角/Custom 直角）：均为两层、五脚原长 200mil 内端落边框、边框记录最后（IndexInSheet 18）、模拟统一库连写两遍框数不变。待 Sato 实机验：重新获取 MT9700 放置，符号编辑器里只有填充框+上层边框两层、边框压引脚线、引脚名不被盖。未声称已修好。

## 1.1.9-local.57 — 2026-12-16

- 引脚恢复原长伸入边框、边框靠 IndexInSheet 压引脚（Sato 不要 local.56 引脚贴边框外缘）。此前判断「记录无 z-order 字段」漏了 PrimitiveCommon 的 index-in-sheet：它就是绘制顺序，只是写入器此前给所有图形记录写默认 0、AD 无序可循，local.54 记录顺序无效正因于此。改法：写入器给图形记录（RECORD 3–14/17/25/27）按记录流顺序写 INDEXINSHEET，二进制 Pin 占序号，边框描边副本在 Pin 后序号更大、渲染在引脚上层；转换器去掉 pin trim，引脚恢复原长伸入边框，电气连接点不变。真跑 C89855：主体 0、五脚 1–5、边框 6。Acquisition bump 到 source-pin-width-slot-path-15-indexinsheet，local.56 缓存（-14-adblue）不可复用、强制重新获取。回归：转换器边框测试断言 pin location -300mil/length 200mil/连接点 -500mil 不变；新增 Local57Tests（Acquisition 新值）并注册回归清单，Local55/56Tests 期望同步新值。预览拖动/外观/local.44 主区覆盖层不动。待 Sato 实机验：重新获取 MT9700（C89855）放置，引脚原长伸入边框、边框压引脚线、无缝，连接点位置不变。未声称已修好。
- 符号外观预览二极管与芯片并排（Sato：换成二极管样子与现在芯片图案并排显示，不要叠放到芯片肚皮上）。local.56 图形色样本是芯片主体内底部小二极管，现改为右侧独立二极管符号（引线走引脚色、三角+竖条走图形边框/填充、D? 位号与 1/2 引脚编号、SS34 型号行），与左侧芯片图案并排；设计宽 196→330（芯片区 196+间隔 18+二极管区 116），按框缩放居中口径不变，设置页与外观页同一预览控件同改。Local57Tests 加像素断言：二极管中心在芯片主体右侧、三角内部=图形填充色、芯片肚皮无图形色。待 Sato 实机验：设置→符号外观预览左芯片右二极管并排完整显示，改图形边框/填充只变二极管、改主体边框/填充只变芯片。未声称已修好。

## 1.1.9-local.56 — 2026-12-16

- 修放置符号引脚与边框断开有缝（Sato local.55 截图：trim 15mil 后引脚线与边框之间有明显空隙，问改不了上下层吗）。查 src（排除 target）：AD 符号记录无 z-order 字段可把边框压到引脚上——PrimitiveCommon 只有 owner/index-in-sheet/part/lock/disabled/dimmed/unique-id，Pin 与 Rectangle 均无绘制层序字段，且 local.54 已实机证明边框描边记录放引脚之后 AD 仍画引脚在图形上层，记录顺序无效。故不改层序，trim 量改到刚好贴边框外缘：边框线宽至多 4mil（外观 LineWidth 2；默认 Modern 2mil、Classic/源线宽 1–4mil），描边以矩形边为中心、外缘至多在边外 2mil；trim 15mil→2mil 时最宽档引脚内端恰落边框外缘，默认 2mil 档内端在外缘外 1mil、由引脚方线帽（约半个引脚线宽）桥接，无缝且引脚墨不压边框描边；长度同减 2mil，电气连接点不变，无主体矩形/内端不在边上/短脚不改的口径不变。Acquisition bump 到 source-pin-width-slot-path-13-borderflush，local.55 缓存（-12-border，15mil 有缝符号）不可复用、强制重新获取。回归：转换器边框测试断言 pin location -302mil/length 198mil/连接点 -500mil 不变；新增 Local56Tests（Acquisition 新值可复用、local.55 旧值不可复用）并注册回归清单两处，Local55Tests 期望同步新值。预览拖动/外观/local.44 主区覆盖层不动。待 Sato 实机验：重新获取 MT9700（C89855）放置，引脚线贴边框外缘、无缝、不压边框，连接点位置不变。未声称已修好。

- 老师性能方案纳入（对照 local.54 实测拖动帧 p95 101.2ms：apply 中位 22.9ms、erase+subtree 约 45–51ms、swap 21.9ms）。①Apply 预览高度快速路径：只有预览高度百分比变（面板尺寸/显隐/详情宽/折叠全同且预览正显示）时只改 layout.RowStyles[1]/[3] 两行百分比并一次 ResumeLayout，不重设 ColumnStyles/显隐、不跑 ApplyDetailLayout（详情百分比未变，表尺寸由自动布局跟随）、不 FitColumns（列宽入参未变，松手 Committed 全量 Apply 守卫早退仍 FitColumns 收尾）；实时布局不变，RowStyle 赋值即本帧布局、预览/WebView2 随控件 resize。②Erase+Subtree 合并 Damage Plan：旧位擦除（条/corner/抓手旧区+预览腾空条带）不再逐矩形 Invalidate+Update 后又被子树整控件重绘一遍，改为全部损伤矩形按控件合并收集、只失效，RepaintSubtree 强制选中计划控件一次呈现，子树外计划控件同一次呈现先 Update；失效口径与帧序（擦除失效→非客户区擦除→子树→条/corner）不变，local.44 主区覆盖路径同走合并（覆盖下绘制一遍）。③细粒度计时：dragframe 行拆 erasePlan/paintRect/subtreeSelect/subtreePaint/barPresent 与 swap 的 dwm（DwmFlush）/copy（CopyFromScreen）/validate（非空白校验）/swapPresent（覆盖窗 bounds 跟随+换图上屏），附 damage=控件数/矩形数、selected、applyFast/swapSkip 标记；汇总行附 segP95（apply/erase/subtree/swap/dwm/copy/validate/present 各段 p95）逐段对照 101.2ms。回归：Local56Tests 加快速路径判据（全同才走、未落地/尺寸变/详情宽变/预览隐藏不走）、DamagePlan 与九个计时字段接线、segP95 汇总格式断言。待 Sato 实机验：慢拖+快拖预览分隔，日志 dragframe 行 applyFast=1 且 apply 段较 22.9ms 下降、erasePlan+subtreePaint 对照原 erase+subtree、swap 四段看 dwm/copy/validate/present 哪段吃 21.9ms，summary segP95 与 p95 对照 101.2ms；无双像/残影回归。未声称已修好。

- 非主体图形按 AD 蓝色惯例、主体芯片走自定义色（Sato 说明并纠正：电阻电容边框蓝无填充，箭头/二极管边框蓝填充蓝，芯片黄填充红边框；源头也不是蓝色、AD 一般是蓝色，非主体图形边框/填充按 AD 蓝 #0000FF，不是保留源色；自定义边框/填充色此前会把前三类一并换色）。区分口径：主体矩形芯片（非无源件单元最大矩形）用自定义 BorderColor/BodyFill（经典黄填充/栗红边框），其余图形（无源件轮廓、箭头/二极管多边形、内部线条/圆/椭圆/弧、芯片内小矩形）恒 AD 蓝边框、填充蓝（源填充状态保留：电阻无填充、箭头有填充），不被自定义边框/填充换色、不被 FillBody 取消填充；中性填充的非无源闭合轮廓（运放/逻辑主体形）仍主体口径。放置符号（转换器+外观）、官方 SVG 预览（无源件主体判据排除、组外图形蓝）、几何/GDI 预览（预览数据新增 Prefix 区分）三处同口径；经典官方 SVG 原图不改。Acquisition bump 到 source-pin-width-slot-path-14-adblue，旧缓存强制重新获取。回归：转换器箭头红源填充→AD 蓝边框/填充、电阻矩形蓝无填充、芯片主体矩形栗红/黄；预览测试更新二极管图形蓝断言。待 Sato 实机验：电阻/电容放置与预览蓝边框无填充，三极管箭头/二极管蓝边框蓝填充，芯片自定义边框/填充只改主体、内部图形仍蓝。未声称已修好。

## 1.1.9-local.55 — 2026-12-16

- 修放置符号引脚仍压边框（Sato 实测 local.54 放置 MT9700：边框描边副本已在引脚记录之后，黑色引脚端帽仍压住栗色边框）。根因：AD 绘制引脚恒在主体图形上层、与 SchLib 记录顺序无关，层序压不住。改法在转换器：引脚内端恰落在主体矩形边上时退到边外 15mil、长度同减 15mil，电气连接点不动，边框处只剩边框线、引脚线在边外止步；无主体矩形或内端不在边上的引脚不改，短脚（≤50mil）不改。Acquisition bump 到 source-pin-width-slot-path-12-border，旧缓存（-11-comment）不可复用、强制重新获取，否则已获取器件仍是压边框旧符号。回归：转换器边框测试断言 pin location -315mil/length 185mil/连接点 -500mil 不变，无矩形夹具不 trim；新增 Local55Tests（Acquisition 新值可复用、旧值不可复用）并注册回归清单两处。预览拖动/外观/local.44 主区覆盖层不动。待 Sato 实机验：重新获取 MT9700 放置，引脚线止于边框外、不压边框，连接点位置不变。未声称已修好。
- 修放置符号图形填充被主体填充覆盖（Sato：MMBT5551 箭头内填充黄色、应蓝色，预览蓝色）。根因：源图形填充色在解析层被丢弃（只留 fill 布尔），多边形/圆/椭圆/矩形填充一律写主体淡黄色，外观 Modern/Custom 再用 BodyFill 全覆盖。改法区分主体与图形填充：解析保留源填充色，显式饱和色（箭头蓝/二极管红）或近黑（实心点）为图形填充、保留源色，外观 BodyFill/FillBody 只管主体形状（经典主体标记色）不覆盖图形填充；中性色（白/淡色主体）仍走主体填充。回归：箭头蓝填充断言（fill_color 蓝 BGR、is_filled）+中性填充仍主体色。

## 1.1.9-local.54 — 2026-12-16

- 修 C89855 MT9700 预览/获取失败（Sato 日志：网络正常拿到数据，转换器报 pin 1 line geometry 拒绝，界面误报检查网络）。真实源数据（lceda.cn）：主体矩形 x370..430，左脚连接点 x350、rotation=0、线 M 350 290 h 20，右脚 x450、rotation=180、线 h -20——五脚 rotation 字段与线几何恰好反 180°（该源用连接点→主体约定），线长 20、端点严丝合缝落连接点与主体边。改法：只接受恰反 180° 这一种约定差，按线几何翻正 rotation、长度取线长不猜；垂直/非直角不一致仍拒绝。回归测试用 MT9700 五脚真实 shape，另加垂直不一致仍拒绝；成品转换器真跑预览（5 脚长 5.08mm、内端落主体边）与获取（SchLib/PcbLib 生成）两条路径，命名 8 样本与 cargo 全量通过。错误提示分类：解析/数据错误改报「器件数据解析失败（不是网络问题）+导出反馈」，真网络错误仍提网络，未知错误不妄断，预览与获取两处同口径。
- 符号边框置于引脚上层（Sato 定，只改层序不改 local.53 边框/引脚分色）：预览三路（官方 SVG 边框描边副本提至引脚文字下、几何 SVG 与 GDI 填充/引脚/描边/文字四层、外观示意预览同序）与放置符号（SchLib 主体填充在 pins 下、边框描边副本在 pins 上，圆角矩形同理）边框压引脚线，填充仍在下不盖引脚名，文字在最上。回归：转换器记录顺序测试（fill rect→pin→border rect、副本透明不填充）、预览层层序断言、示意预览交叉点像素=边框色。
- 修预览分割残影（Sato local.53 视频逐帧：4.76–6.82s 预览尺寸大/小逐帧跳变、上方详情文字按钮多份重叠；日志覆盖层已启用 capture=1、apply 约 25ms、swap 约 20ms、total 约 50ms）。根因：local.51–53 覆盖层只盖预览矩形，Apply 后真实布局先动、约 45ms 后才抓屏换图，中间 DWM 合成「新详情位置+旧尺寸预览图」叠加；local.53 只失效不绘制时抓到的本身是未绘中间态、被当新帧换上屏。改法同 local.44 已验证模式扩到抓屏：覆盖层盖全受影响区（主体+分隔条+预览，矩形拖动期固定只换图；宿主改尺寸使矩形变化时覆盖窗跟到当前 Bounds、旧图底锚裁剪/扩张背景填同帧换新图），抓屏前同步擦旧位+同步绘制子树（撤 local.53 只失效路径），抓到完整帧整块交换；屏幕上只有上一/下一完整帧，无双像无空带。实时布局保留、不恢复缩放，local.44 主区覆盖层、筛选行盾牌、搜索框优先呈现、外观不动；验证不过仍回退 local.49 实时呈现。帧成本回到同步绘制量级，以完整帧步进换不闪。老师 P0 逐项：旧抓手/条/corner 旧位定向同步擦除（撤只失效后 EraseOldRect 同步 Update、呈现段同步跟手）；覆盖窗始终覆盖当前受影响区 Bounds（超集含预览，旧图底锚+背景填）；OverlapDiffRatio 改屏幕交集带偏移（释放比对不再要求同尺寸）；计时含快照（snap 段、totalAll/p95 含快照）与完整 swap（swapAvgMs 与 captureAvgMs 分开）。覆盖扩张填色按舞台分色：符号格白底/封装格黑底/详情主题底并排，扩张条带按旧图边缘像素逐列/逐行复制延续各舞台底色，不单色填、不缩放内容。呈现频率与覆盖范围一起降：覆盖全区后抓屏交换限约 33ms 一次（2 vsync），跳帧只多 hold 上一完整帧，布局仍每帧实时，终帧 force 必交换，skipped 进 release 日志。WebView2 frame-ready（double rAF+超时）异步握手不采用：晚绑定无 frame-ready 事件、现桥无 rAF 回报通道，CapturePreviewAsync 只截网页内容、与详情区拼图会重引入 interim 叠加，且异步最新帧与布局帧解耦正是 interim 条带来源；现 RedrawWindow UpdateNow+DwmFlush 同步握手后抓屏，防冻结兜底为连续空白/失败计数撤覆盖回退 local.49（等价超时兜底，不等异步回调）。子树重绘只 bounds 变的控件、非整树同步。新增 Local54Tests（错误分类/边框交叉像素/覆盖区接线/交集差异）并注册回归清单，Local53Tests 只失效断言同步撤除。待 Sato 实机验：C89855 预览与获取都通、引脚方向长度正常；符号边框压引脚线且引脚名不被盖（预览与放置各看一颗，边框/引脚设不同色更明显）；慢拖+快拖预览分隔无双像/详情不重叠，日志 Drag screen capture release frames>0 affinity=1 fallback=none、dragframe 分段对照。未声称已修好。

## 1.1.9-local.53 — 2026-12-16

- 修预览拖动上层闪烁（Sato local.52 实测+视频+截图：覆盖层已启用 frames=125/109 affinity=1 fallback=none 仍闪、快拖明显，约 5.6–9s 预览符号/封装双像叠加，底部提示/尺寸不动、其上层绘图区闪）。日志证据：dragframe apply 中位 24ms、repaint 中位 59ms、total p95 92.6/92.0ms，抓屏 captureAvgMs 只占 7.6/8.0ms；total 量化在 74.7/82.7/91ms≈9/10/11×8.3ms。根因：Apply 后先移覆盖层 bounds 贴旧图（旧图底边锚定保提示不动、顶部露主题底空带），随后 RepaintRoot=layout 整树逐 HWND 同步 Update 约 59ms 跨多个 vsync 分段上屏，空带逐帧出现/消失、覆盖层换图被推迟到帧末，83ms 帧下绘图区尺寸/缩放逐帧大跳成双像。改法：覆盖层几何与图原子交换——旧矩形+旧图严丝合缝保持到抓到新图，bounds+Image 同一步换、一次 Update（预览底边固定，提示/尺寸仍不动）；抓屏覆盖在场时擦除与子树只失效、由 DWM 下一 vsync 合并绘制（条/corner/抓手/搜索框仍同步跟手，无覆盖回退 local.49 路径不变）；帧工作降后恢复抓屏前一次 DwmFlush 等合成新几何（flushAvgMs 进日志，陈旧判据保留、拒换时旧矩形+旧图不露空带）；去 ApplyPanelLayout/ApplyDetailLayout 重复第二遍 PerformLayout；非空白采样步长 8→16px；dragframe 行加 erase/subtree/swap/present 分段+capture 标记，下次日志可直接看各段。实时 resize/重 fit 保留，不恢复缩放，local.44 主区覆盖层、筛选行盾牌、搜索框优先呈现、分页行、替代料单行、「选择…」、外观常驻预建全不动。
- 去搜索结果封装列右侧细线（Sato 截图：黑色背景下封装一列右侧一条竖细线、白色背景看不到）。量测截图：细线约 1px、亮度约 90，行底约 38、主题 Border 约 51，不是自绘边框；列总宽=AvailableColumnWidth=客户区宽-1，列右缘与原生竖条之间留 1px 条带，加上原生竖条左缘系统分隔线，暗色下成亮线。改法：ResultList 原生绘制后（WM_PAINT/WM_NCPAINT/WM_PRINT 的 PaintScrollBars 路径）把列右缘到竖条轨道内 3px 的条带按列表底色（=轨道色）填掉，滑块居中不碰；列总宽离客户区右缘远（沟槽宽）时不填、沟槽照旧，底部横条判据与覆盖滚动条不变。Local53Tests 加条带几何断言。待 Sato 实机验：黑背景下封装列右侧细线消失、白背景无变化。
- 新搜索词清旧筛选（Sato：筛选一次后下次搜索别的词，旧筛选还在导致搜不出结果）。换新搜索词时自动清分类/封装/品牌/有库存（含被工具栏隐藏的类别，免重新显示时复活），下拉回「全部」、漏斗熄灭，结果回来按新词重填筛选选项；同词翻页/改筛选不算新词、不清，排序不影响有没有结果、保留。Local53Tests 加判据断言。待 Sato 实机验：先设筛选再搜别的词，筛选已清且能搜出结果。
- 符号外观边框与引脚分开设置（Sato 新需求）：新增「引脚」颜色项（PinColor），「边框与引脚」拆为「边框」+「引脚」两行（设置页与外观页同口径）；预览生效——官方 SVG 引脚组内描边/填充走引脚色、主体边框走边框色，几何回退/GDI 预览引脚线与示意预览引脚线走引脚色；放置符号生效——转换器 pin.color 走 PinColor、主体/图形描边走 BorderColor（转换器已重编、native-build-info 哈希同步）；旧设置迁移不丢——旧 settings.json 无 PinColor 时 Effective 把旧共用 BorderColor 同时赋给边框与引脚，转换器旧 profile 无 PinColor 同样回退共用色；外观键含 PinColor，只改引脚色也会重新获取放置符号。新增 Local53Tests（迁移/拆分/预设/外观键/示意预览像素/原子交换接线）并注册回归清单两处，预览层单测加拆分与迁移断言。待 Sato 实机验：慢拖+快拖预览分隔，提示/尺寸不动、其上符号/封装无双像叠加闪，日志 Drag screen capture release frames>0 affinity=1 fallback=none、dragframe-summary p95 对照 92ms 且分段 erase/subtree 应大幅下降、flushAvgMs 非 0；符号外观把边框与引脚设不同色，预览与放置符号两处都分开，旧设置升级后两色等于原共用色。未声称已修好。

## 1.1.9-local.52 — 2026-12-16

- 修 local.51 预览拖动闪烁（Sato 实测慢拖还好、快拖明显闪）：日志证据覆盖层根本没启用——五次 Drag screen capture fallback reason=affinity-marker mode=live49 frames=0 affinity=0 verifyDiff=0.000、screenFrames=0，全程回退 local.49 实时呈现，快拖帧成本 p95 65-87ms。根因：local.51 把抓屏覆盖层作子控件挂进宿主，SetWindowDisplayAffinity 只接受顶层窗（微软文档 hWnd 须 top-level，非顶层调用返回 FALSE），亲和没设上（日志 affinity=0）、洋红标记被抓到（verifyDiff=0）、标记验证必然失败。改法：覆盖层改无边框顶层 Form（LiveCaptureOverlayForm，屏幕坐标 bounds、WS_EX_NOACTIVATE 不抢焦点不夺拖动捕获、WS_EX_TRANSPARENT 点击穿透、ShowWithoutActivation、owner 挂 AD 根窗保 z 序、旧图原尺寸底边锚定同 local.51）；亲和设置带 SetLastError 并 GetWindowDisplayAffinity 回读，设不上/回读不对直接 fallback reason=affinity-set 并日志记 affinityError/affinityReadback，不再盖标记图闪一下，标记验证保留作抓屏管线证明。帧成本一并降：去每帧 DwmFlush（帧工作远超一个 vsync、合成多已跟上，抓到上一合成帧也是完整帧底边锚定、陈旧判据兜底，DwmFlush 只留按下标记验证一次）、采样步长 4px 改 8px、重叠差异超 2% 早退、覆盖在场不强制 RedrawWindow 全子树同步画。local.44 主区拖动快照覆盖层、筛选行盾牌、搜索框优先呈现、分页行、替代料单行、「选择…」、外观常驻预建全不动，缩放路径不恢复。新增 Local52Tests（顶层窗类型/样式/不激活/底边贴图、亲和 P/Invoke 与回读、接线、主区覆盖层保留）并注册回归清单两处。待 Sato 实机验：慢拖+快拖预览分隔，日志应出现 Drag screen capture release frames>0 affinity=1 affinityReadback=17、无 affinity-marker/affinity-set fallback，预览无双像、底部提示/尺寸签不跳、筛选行不闪白、搜索框全程可见，并回 dragframe-summary p95 对照 65-87ms。未声称已修好。

## 1.1.9-local.51 — 2026-12-16

- 覆盖层一次交换版（Sato 实测 local.50 缩放版仍闪、还闪得更难看，缩放路径彻底放弃、不作回退，宿主/页面缩放代码全删）：拖预览分隔每帧 CopyFromScreen 抓预览区真实像素（含 WebView2 合成表面，DrawToBitmap 截不到、屏幕像素截得到），覆盖层整块交换呈现，真实控件在覆盖层下照常实时 resize+重 fit，不拉伸、不用缩放失真。反馈环防护：覆盖层置 WDA_EXCLUDEFROMCAPTURE（用户看得到、抓屏看不到）；按下先抓一帧验非空白（采样颜色种类>=8 且主色<99.5%），再盖带 4x4 洋红标记的图、DwmFlush 后再抓，标记不在第二帧且第二帧非空白、与首帧差异<=2% 才证明抓到的是覆盖层下真实预览；验证不过（亲和不支持/空白/矩形出屏）不盖覆盖层，回退 local.49 实时呈现并日志记 Drag screen capture fallback reason=… mode=live49，绝不回退缩放。每帧顺序：Apply 几何→覆盖层 bounds 跟新矩形（旧图原尺寸底边锚定，底部提示/尺寸签不闪不跳，顶部裁剪/主题底垫）→旧位同步擦除+子树呈现→DwmFlush 等 DWM 合成→CopyFromScreen 抓新矩形→非空白且非陈旧才整块换图；陈旧判据为高度变>=4px 而与上一帧重叠区采样几乎全同（Chromium 新帧未呈现的旧表面裁剪、提示会被裁掉），本帧保留旧图底边锚定、下一帧再抓，连续空白>=2 或连续陈旧>=8 撤覆盖回退实时呈现。松手终帧抓屏换图后撤覆盖，释放抓屏与末帧图比对。日志 Drag screen capture release 行记 frames/blank/stale/failures/captureAvgMs/flushAvgMs/affinity/verifyDiff/releaseDiff。local.44 主区拖动覆盖层、筛选行盾牌、搜索框优先呈现、分页行、替代料单行、「选择…」、外观常驻预建全不动。新增 Local51Tests（标记/底边锚定/陈旧/回退纯函数、采样与重叠差异、接线、缩放入口已删、覆盖层底边贴图）并注册回归清单两处，Local50Tests 同步删缩放断言、预览层删 dragScaleFactor 测试。待 Sato 实机验：拖预览分隔预览实时跟随无双像、底部提示/尺寸签不闪不跳、筛选行不闪白、搜索框全程可见，并回 Drag screen capture release/fallback 行。未声称已修好。

## 1.1.9-local.50 — 2026-12-16

- 只交付缩放版供 Sato 先实测（Sato 指令：先测缩放、再写别的；不叠覆盖层/其他方案），外观不动。拖预览分隔（含底部提示条跟着闪）改缩放法：按下时 WebView2 窗口冻结最大尺寸（弹性池 75% 与上方主体下限 192px 双钳）、父容器裁剪，拖动期不真改 WebView2 窗口尺寸，页面 drawings 按可见高 transform uniform scale 实时跟手（不重算 fit，宽高比变化侧边主题色留白不裁内容，transform 便宜略糊、不用逐帧重排的 zoom），提示/尺寸签反缩放保持字号与底边位置不跳；松手清 transform、窗口恢复 Dock 真 resize 定版跳一次，输入坐标随 transform 清除复位。只 WebView2 路径，GDI 回退/页面未就绪缩放不可用时回退 local.49 实时呈现，不叠截图覆盖层。日志 Drag live scale release 行记 scaleFrames/webViewResizes（拖动期应为 0，验未触发 WebView2 resize）/frozen 尺寸/releaseHostMs（松手宿主耗时），对照拖动态与松手态差异。local.44 主区覆盖层、筛选行盾牌、搜索框优先呈现、分页行、替代料单行、「选择…」、外观常驻预建全不动。新增 Local50Tests（接线缩放开/覆盖层不接线、未就绪回退）与预览层 dragScaleFactor 单测，注册回归清单两处。待 Sato 实机验：拖预览分隔预览实时缩放跟手无双像、底部提示条不闪不跳、松手跳变幅度与耗时、筛选行不闪白、搜索框全程可见，并回 Drag live scale release 行。未声称已修好。

## 1.1.9-local.49 — 2026-12-16

- 预览实时变化（Sato 否决 local.48 拉伸图「我要实时变化」）：拉伸盾牌整段撤掉。根因：previewSplitter 无 OverlayRoot 走旧呈现，CollectRepaint 对 WebView2 子树 return、父容器 WS_CLIPCHILDREN 盖不住子窗口旧表面，LockWindowUpdate 挡不住 DWM 几何移位，旧尺寸表面与新尺寸叠加。改实时 resize+旧位同步擦除：Apply 前记预览旧 bounds，几何落地后立刻同步擦腾空条带（父容器不透明主题底只垫底色不画位图、条带新占用控件同帧 Update），再 RepaintFrame 画新内容，顺序几何→擦旧位→新内容；WebView2 格 RedrawWindow(RDW_ALLCHILDREN) 促自身刷新，DefaultBackgroundColor 主题底保留防露白。此路径不上锁（锁挡不住 DWM、deferred 反把旧像素留约 40ms），真实 WebView2 每帧随新尺寸 resize 重排。筛选行静态盾牌保留（几何不变、终态图不影响实时性），盾牌宿主改 InlineModelResults 本身、不再挂 AD 宿主容器触发整面板布局级联。
- 修拖预览分隔顶部搜索框框线/放大镜消失（Sato 截图：10k 文本与历史按钮在、框线放大镜没了）：边框/放大镜在 inputFrame.Paint 自绘，普通 Panel 无双缓冲、挂 rootHost 不在 RepaintRoot=layout 内，OnLayout 无条件失效后擦除先到、重绘被拖动帧饿死。改双缓冲子类 SearchInputFrame + 预览每帧呈现后优先同步重绘搜索框（PreviewDragFrame）+ OnLayout 只在 bounds 真变时失效 + 盾牌宿主改本控件断布局级联，拖动全程框线放大镜可见。
- 外观换方法（Sato 质问第二次改坏）：布局冻结路线整段放弃——46 冻 stack 锁死默认高 100px、47 算总高/塌陷自愈、48 整树冻结后又只剩界面主题深灰卡片一角且 toggle 仍 773-825ms，冻结相关代码（FreezeSection/FreezeTree/整树 AutoSize 改写/重复进入跳过失效）全部撤掉。老师定位 toggle 慢是等句柄（BuildSection 从不显式建句柄、预建没落地、首次显示建约 180 个句柄）。新方法分区常驻+预建句柄：都在控件树里、句柄都在、同一时刻只有一个 Visible；idle 预建 Dock=None+显式 bounds 短暂可见在真实尺寸自然布局后隐藏，整树 CreateControl 预建句柄；切换只翻 Visible+Enabled、整树 Invalidate 防旧色；AutoSize 全程不关、stack 高自然布局无冻结高度裁内容，保留 stack 高 vs 内容底边塌陷校验断言（失败自然重排）；宽度变化 relayoutTimer 200ms 防抖保留。shown 日志拆段定位（预建 frozen=1 后仍 700ms+，不能只靠预建句柄断言治好）：日志行含 build/handles/handlesCount/layout/suspend/toggleVisible/toggleFront/toggleResume/invalidate/width/stack/bottom/repeat/gdi/user，另有首绘行 firstPaint（section Paint 事件打点）与 resident 行句柄数；toggleVisible 大=等 ShowWindow 级联、firstPaint 大=等首绘、gdi/user 异常涨=句柄问题。宽度时机接管：拖宽窄只记几何、section bounds 不跟随，停 200ms 后一次自然重排，AutoSize 不逐帧重测。
- 新增 Local49Tests（腾空条带纯函数、实时根/盾牌宿主/帧末回调接线、无拉伸字段、搜索框双缓冲、外观 idle 预建与提前点击两条路径句柄全建/单 Visible/AutoSize 不关/内容完整/塌陷自愈/防抖 200ms）并注册回归清单两处；Local46/47/48 测试同步新方法。local.44 主区拖动快照覆盖层、「选择…」、分页行、替代料单行不动。待 Sato 实机验：拖预览分隔预览实时跟随无旧尺寸叠加、筛选行不闪白、搜索框框线放大镜全程可见（日志 Drag shield frames）；外观四分区深浅内容完整、重复进入速度（日志 shown 行 toggleVisible/toggleFront/toggleResume/invalidate/stack/bottom/gdi/user + firstPaint 行）；预览旧位残留与搜索框消失以抓屏判（日志 Drag live preview frames/vacatedPx/presentedCallbacks 对照路径是否真跑、区分饿死与遮挡）。

## 1.1.9-local.48 — 2026-12-16

- 修拖预览分隔筛选行白闪+预览区旧尺寸残留叠加（Sato 精确症状：闪白色的是筛选行「全部分类/全部封装/全部品牌/有库存/相关性排序/清除/漏斗」；预览区是上一个大小没消失、下一个就出来，旧尺寸与新尺寸叠加，他记得之前没有、Workbench 也没有）。根因：筛选行在 layout 第 0 行 Absolute 32px，拖预览分隔只改主体/预览 Percent 行、筛选行几何全程不变；但 previewSplitter 无覆盖层走旧呈现，每帧 LockWindowUpdate(layout) 把静态筛选行一并锁入，Apply 全树 PerformLayout + RepaintSubtree(layout) 把筛选原生下拉卷入失效/呈现，解锁后逐控件 Update 约 40ms 跨 vsync，DWM 抓到原生 ComboBox 白边/白按钮中间态（视频逐帧为单帧单个下拉白边、相关性排序白按钮，下一帧恢复；local.47 优先呈现+WM_NCPAINT 接管只改中间态顺序，压不住 DWM 合成，与 local.44 详情涂抹同机制，详情分隔有覆盖层且不加锁所以不闪）。修法同 local.44 换呈现：拖动开始 CopyFromScreen 截当前筛选行已呈现的主题终态（不走 DrawToBitmap/WM_PRINT 原生下拉可能画白按钮的路径），静态图盾牌覆盖筛选行整段拖动，真实控件在下照常布局/绘制，松手终帧全量重绘后撤盾；盾牌 bounds 定死不跟帧，几何变化/截屏失败自动撤盾回退旧呈现，日志记 Drag shield frames。旧呈现锁+排队呈现对主体原样保留，local.44 详情覆盖层、local.47 筛选行优先呈现/替代料单行/设置冻结高度不动。预览残留根因：WebView2 子树被 CollectRepaint 跳过、resize 时独立表面旧尺寸未擦就呈现新尺寸双呈现，锁+排队呈现管不到；覆盖层整块换新尺寸正对症。另 DefaultBackgroundColor 未设（默认白）resize 时可能露白底，顺手堵上。修法两层：WebPreviewPane 创建时与主题变化时把 DefaultBackgroundColor 设为主题背景（晚绑定反射，旧程序集无此属性跳过）；拖动期预览拉伸盾牌——开始 CopyFromScreen 截预览区初始图，覆盖层 bounds 每帧随预览新矩形更新、初始图拉伸铺满，WebView2 在下 resize，松手终帧后撤盾，宽/底边变化或截屏失败撤盾回退，日志记 Drag preview shield frames。
- 修外观进入仍慢（Sato 日志：section 1 shown 773/788/825ms，build=0(hit) layout=0 frozen=1，全部耗在 toggle；section 0 toggle 约 310ms、section 2 约 92ms、section 3 约 164ms，与控件数成正比；prebuild visibleLayout 约 1600-1800ms）。根因：local.46/47 只冻 stack 一层 AutoSize=false，内层卡片/行/文本三层 TableLayout 的 AutoSize 行样式与约 50 个 AutoSize 标签未冻，ShowSection 只 SuspendLayout 页面本身，Visible 切换时内层 AutoSize 表格递归 GetPreferredSize 全树重测，冻结 stack 挡不住内层度量；随后 Invalidate(true) 又强制整树重绘一次。修法：冻结递归到整树（AutoSize 全关、AutoSize 行/列样式换当前实测尺寸 Absolute，解冻按记录恢复，bounds 不动）；冻结命中时 toggle 前整树 SuspendLayout、ResumeLayout(false) 不触发度量；重复进入不再整树失效，只首次显示/未冻结时 Invalidate(true)（local.45 pick 空白首显防护保留）；shown 日志加 repeat 标记。宽度变化仍解冻重排再冻结，local.47 高度校验/塌陷自愈不变。
- 外部核对两缺口同版纳入：①CaptureOverlay 原只画 bar.Bounds，露边差集 N−C 里的原生条像素被截进快照成原生白边、PaintExposedEdge 直画被覆盖层盖住补不上；改差集按 TrackColor 填进快照图（覆盖条隐藏时整条差集同样填，抑制口径与 PaintExposedEdge 一致）。②截图比对原每 8px 采样、阈值 2% 偏粗且只验静止态；收紧为每 4px 采样、阈值 1%（留 1% 防光标/悬停小变化误禁用），并在拖动第 3 帧加中间态双截验证（依赖先画则本帧换 Update 后图、随后撤覆盖层回退），日志记 mid_diff。
- 新增 Local48Tests（盾牌接线：previewSplitter 盾牌根=筛选行、拉伸盾牌根=预览区，detailSplitter 无盾牌有覆盖层；盾牌可用/预览几何判据；外观/库目录冻结后整树无 AutoSize 残留、内容完整高度不变、宽度变化解冻重排后重新冻结、四分区内容完整）并注册回归清单两处。待 Sato 实机验：拖预览分隔筛选行不白闪、预览区无旧尺寸残留叠加（日志 Drag shield frames / Drag preview shield frames）、外观重复进入速度（日志 shown 行 toggle/repeat，期望明显低于 700ms）、四分区内容完整。

## 1.1.9-local.47 — 2026-12-16

- 紧急修复 local.46 全设置页回归（Sato 实测三截图：外观深浅只剩顶部「界面主题」两张卡片、库目录只剩顶部「在线获取」一张卡片，下方符号外观/保存位置等全部消失，截断点约 99-106px，恰为 TableLayoutPanel 默认高 100）。根因：local.46 冻结把未展开的 stack 高度锁死——BuildSection 不可见时已 PerformLayout 一次并把布局标干净，预建/显示时 bounds 未变 PerformLayout 不再重测，stack 停在默认高就被 AutoSize=false 冻住，同宽再进又跳过重排，永远自愈不了；且 idle 预建时外观与当前分区同为 Dock=Fill 同时可见，dock 布局互抢 bounds、当前分区被清空。修法：冻结前按 GetPreferredSize（按行首选高求和、与当前 stack 高度无关）算内容总高并显式定高+排布，算出不足 200（四分区内容高都远超）绝不冻结；只在分区 bounds 与内容区客户区一致的真实尺寸下冻结，构造期未定宽不冻；预建改 Dock=None+显式 bounds 在当前分区底下可见布局，不参与 dock 布局、不抢当前分区 bounds，冻完隐藏恢复 Dock=Fill；进入时校验冻结高度与末行底边，塌陷则解冻重排自愈，校验通过才跳过重排（外观打开速度收益保留，不回退约 1.3s）；shown/prebuilt 日志加 stack 高度供实机回看。local.46 分页行锚定、local.45「选择…」可见、local.44 拖动快照覆盖层不动。同版修筛选行拖动闪白/消失（Sato 视频+截图：类型筛选「全部/原理图/PCB 封装/漏斗」拖动时有时消失，深色拖预览分隔时筛选下拉整排闪白边）：类型按钮原每次 OnLayout 先全隐藏再显示、重绘被拖动帧饿死，改显隐只在变化时切换；预览分隔旧呈现路径里 bounds 未变但被布局失效的筛选控件原排逆前序最后呈现、系统非客户区白边先露，改祖先条带后优先呈现，且 ThemedComboBox 接管 WM_NCPAINT 只画主题边框不走系统白边。local.44 覆盖层拖动路径不动。新增 Local47Tests（四分区逐个内容完整+冻结再进高度不变、模拟塌陷 100px 自愈、预建不抢当前分区 bounds/高度且外观预建完整、筛选行优先呈现顺序）并注册回归清单两处。替代料页签按 Sato 定去掉自动换行（长值不再续行拆分、单行省略号截断，悬停提示仍看全文；参数规格/库存与价格保持续行换行不变）。待 Sato 实机验四分区内容完整、外观速度（日志 shown 行 frozen/stack）、拖详情/预览分隔筛选行不消失不闪白、替代料单行显示。

## 1.1.9-local.46 — 2026-12-16

- 修分页行拖窄上移+页码截断（Sato 实测 local.45 两截图：340 宽「第 1 / 798 页 · 共 ..」截断、宽宽完整，拖窄时分页行上移）。上移根因（代码证据）：topSplit 只给了列样式、没给行样式，TableLayoutPanel 缺省行是 AutoSize，行高=单元格内容偏好高最大值（viewport/详情偏好高随宽度换行变化），不是 topSplit 全高；拖窄跨 560 详情隐藏或拖详情分隔使详情变宽换行变少时偏好高变小，viewport 底边（分页行）随之上移。截断根因：分页三列 Percent 30/40/30，340 宽中间列只有约 130px，全文实测约 170px 必然省略号。修法：topSplit 与 paging 行样式补 Percent(100)，分页行底边恒锚定主体区底边（只随主体/预览比例与面板高度走，不随宽度走，面板拖窄与详情分隔拖窄都不上移）；分页列改按全文实测宽算定宽按钮+中间吃剩余（宽宽等效 30/40/30 单行居中视觉不变，340 宽按钮缩到约 73px、中间约 178px 全文完整，极窄按钮下限 52px 仍放不下则两行显示「第 X / Y 页 / 共 N 个结果」且行高 36→50、底边锚定不变），pageLabel 去 AutoEllipsis。拖动快照覆盖层、实时布局、local.44/45 修法不动。新增 Local46Tests（列宽纯函数宽/窄/极窄、两行文本、真实控件底边锚定与 340 宽 label 放得下全文、宽→窄底边不变）并注册回归清单两处。待 Sato 实机验拖窄分页行位置与页码完整。
- 修外观进入仍慢（Sato 日志证据：section 1 built 29ms、appearance prebuilt idle 29ms，但 section 1 shown 1414ms、再进 1322ms，其他分区 shown 81-315ms；「选择…」已修好不动）。根因定位在 shown 同步段不在构建：ShowSection 无条件 PerformLayout 对约 180 控件四层嵌套 AutoSize TableLayout 全树重测，且不缓存、每次进入重排；不可见时布局是假便宜（29ms 里含 PerformLayout），可见后真实度量每次约 1.3s。修法：分区真实可见布局一次后冻结 stack（AutoSize=false+AutoScrollMinSize 记高，错误标签改固定行高防冻结后高度变化），同宽再进跳过 PerformLayout 只切换可见+失效绘制；idle 预建改为在当前分区底下短暂置可见做真实布局+建句柄再冻结隐藏，首次点击也不付 1.3s；宽度变化解冻重排一次，可见拖宽窄 200ms 防抖合并。shown/prebuilt 日志细分 build/toggle/layout/invalidate/frozen/width 子阶段供实机回看。待 Sato 实机验：打开设置停 1 秒点外观、立刻点外观各一次，对比速度并回日志 shown 行（期望 frozen=1、layout≈0）。

## 1.1.9-local.45 — 2026-12-16

- 修外观页颜色行「选择…」深浅仍整排空白（Sato 实测 local.44 三截图）：不再猜字色——pick 与同页可见 PanelButton（恢复默认/自定义/完成）Kind/Enabled/前景 Ink/底 Header 全同口径、截图实测 bounds 65×26 正常、深浅对比度>4.5，代码差异只有四处：多套一层 UserControl+内层 TableLayout 且 Dock=Fill、字体靠 ambient 穿过 UserControl 继承、文本带省略号走 GDI+ EllipsisCharacter 裁剪（外观页唯一带省略号的 Command 按钮）、分区不可见时构建的失效时序。逐项去掉：ColorField/ThemeColorField 扁平化显式 Bounds（色片 0,5,26,20、hex 34,3,80,24、pick 122,2,64,26，与原列宽 26/88/72+Margin 逐像素一致，布局不变）、pick 显式 Microsoft YaHei UI 9F、SmoothText 放得下的文本不走省略号裁剪（度量缓存防拖动帧逐格 MeasureString）、PanelButton 文字区少内缩、分区显示时整树 Invalidate。新增 Local45Tests 真实渲染断言（深浅两主题 DrawToBitmap 数 pick 内区文字墨迹像素）并注册回归清单两处，Local44Tests pick 断言同步扁平几何。
- 修外观首次进入仍慢（Sato 同版反馈，截图整页文字空白为首绘中间态）：local.44 只 Suspend 了 section/stack，卡片/行/文本三层 AutoSize TableLayout 每加一行仍逐层重测，且分区不可见构建、宽度未定，显示瞬间才在真实宽度全树布局+建约180个句柄+首绘。修法：构建期整树 SuspendLayout（容器创建即挂起、建完自底向上恢复、按 contentHost 最终 bounds 一次 PerformLayout）、标签/等宽字体缓存（原约50个标签各新建 Font）、StyleTree 同色不赋值免整树攒失效、设置打开后 idle 300ms 预建外观分区并建句柄（点击进入只剩显示+绘制；抢先点击走同步整树挂起构建）。分区构建/预建/显示耗时记 UserLog 供实机回看（Settings section 1 shown / appearance prebuilt idle）。布局与效果图不变。待 Sato 实机验深浅「选择…」可见与进入外观速度。

## 1.1.9-local.44 — 2026-12-16

- 修外观页颜色行「选择…」看不见（Sato 实测 local.43 浅色整排空白）：根因是 ThemeColorField/ColorField 用原生 Button，Text/ForeColor/FlatStyle 都写了、StyleTree 也设 TextPrimary，AD 宿主里文字仍不可见，同页自绘 PanelButton「恢复默认」清晰可见。两处 pick 换自绘 PanelButton（Kind=Command、Dock/Margin 不变），按 PanelTheme 自绘深浅都可见；Local43Tests 断言同步，新增 Local44Tests（pick 类型/Kind/启用、深浅对比度、懒建判据）并注册回归清单两处。
- 修外观页打开/进入慢（Sato 同版反馈）：根因不在符号预览/预设迷你预览绘制（几十个 GDI 操作），而在 SettingsPage 构造时四分区全建（外观上百控件）、InstalledFontCollection 枚举全部已装字体、嵌套 AutoSize TableLayout 无 SuspendLayout 每加一行全树重测。修法：分区首次进入才建（默认只建库目录）、构建期整棵 SuspendLayout、字体枚举延后到字体下拉首次打开（构造期只放当前字体）、说明文字 Resize 度量加宽度缓存断布局级联、预设色块缓存派生色；分区构建与字体枚举耗时记 UserLog 供实机回看。布局与效果图不变。待 Sato 实机验深浅「选择…」可见与打开速度。
- 修拖动详情整块涂抹/闪烁（Sato local.43 浅色向右+深色两视频，产品图/文字多份重影；Sato 定压不住就换方法、不叠补丁）：机制判断——42→43 拖动代码未改、锁定根含筛选行与下拉主题擦除未被覆盖，非回归；local.40 LockWindowUpdate 只抑制 GDI 绘制，DWM 按每个 HWND 表面合成，Apply 移位即呈现，解锁后逐控件 Update 约 40ms 跨多个 vsync，中间态必然露出来，local.42 重绘判据/顺序只能改中间态长相、压不住。换呈现方法：拖动期快照覆盖层——真实控件照常每帧实时布局+绘制（覆盖层下），每帧画完把受影响区 DrawToBitmap 成一张图整块交换上屏，屏幕上只有完整帧（帧率仍约 15fps 步进、不涂抹不闪），松手撤覆盖层露真实控件；覆盖区 detailSplitter 为 topSplit（不含筛选行/预览），详情内两分隔与 GDI 预览两格同法，含 WebView2 的预览分隔不启用（截图为空白）仍走旧呈现，截图失败自动回退旧呈现。取舍：每帧多一次整区截图成本；原生控件截图走 WM_PRINT（与 CustomerFlow 截图同路）。外部方案评估：去帧内逐控件 Update 已落地在覆盖层下（覆盖期不上锁、EraseOldRect/RepaintSubtree/PaintOnOwner 只失效不呈现，帧末截图交换，省一遍重复绘制；无覆盖层时保持锁+排队呈现）；WM_SETREDRAW/RedrawWindow fence 不采用（恢复后仍逐 HWND 顺序画、DWM 中间态还在，覆盖层本身是更强的 fence），IMessageFilter 不采用（拦不住 Update/RedrawWindow 同步发送的 WM_PAINT），WS_EX_COMPOSITED 不重测（local.25 实测延迟上屏、违实时布局，覆盖层即手动合成），输入/呈现 timer 解耦不采用（16ms 同步节流已在、解耦加延迟且 WM_PAINT 易被 MouseMove 饿死），降帧成本靠去重复 Update+既有 DrawCache/选择性失效。两段式呈现（祖先条带先行）与只移位不自绘保留给旧呈现路径/终帧。Local42Tests 顺序/选择断言同步，Local44Tests 增加拖动判据。外部审核修正已纳入：去帧内 Update 仅限覆盖层在场且拖动中，终帧同步上屏/截图回退/WebView2 预览分隔保留同步路径；fence 只旧路径、锁释放与 EndOverlay 共用 finally 兜底；覆盖条画进快照图（同 PaintBar、坐标偏移，条本体压覆盖层下防双条不差一帧）；覆盖层 bounds 拖动开始定死、帧内只换图不改 bounds，root 矩形变化则回退旧呈现；拖动开始截两帧比对验证 DrawToBitmap 不依赖先画（差异超 2% 自动禁用覆盖层回退），覆盖帧数/截图均耗/比对差异记 UserLog。待 Sato 实机深浅快拖验证涂抹/闪烁消失与帧率可接受，并回看日志 capture_avg_ms/verify_diff/release_diff（松手真实画面与末帧快照比对）。

## 1.1.9-local.43 — 2026-12-16

- 设置界面按效果图修正：符号预览缩放适配完整显示；分组卡片（页面底/卡片层色分层）+行间发丝分隔线；导航/分段/主题预设选中加粗+香槟黄指示条或描边，预设补回迷你预览、勾选与 hex 行；颜色行色片+定宽 hex+「选择…」同行，删除调色板色块排；总库维护虚线弱化分组。

## 1.1.9-local.42 — 2026-12-16

- 修露白两样（Sato 实测 local.41 分别定位）：①浅色主题向右拖（列表变宽、详情变窄）分隔条右侧/详情左边缘白色拖尾、详情内容横向涂抹，向左拖没有。根因：缩重绘只看尺寸，详情变窄时固定尺寸控件（80px 标签列、72px Designator 框、页签按钮、分隔条本身）只移位被排除重绘；受影响根 topSplit 尺寸恒不变被排除，移位条带无人刷背景（local.41 显式主题背景但不失效永不画）；呈现前序遍历列表先画、详情后画，解锁后呈现期详情旧像素暴露最久。修法：帧快照记 bounds，bounds 变（移位或改尺寸）即重绘、父容器一并重绘擦旧位、根恒重绘刷间隙，呈现逆前序（详情先、祖先背景收尾填露边）。②深色主题拖动时筛选行整排框（全部分类/全部封装/全部品牌/有库存/相关性排序/清除）闪白、停手恢复。根因：筛选行在锁定根 topSplit 之外，Apply 的 PerformLayout 失效原生控件后不在帘子内，系统白擦除先呈现、主题重绘被帧工作饿死；原生控件被全树双缓冲覆盖亦与原生擦除不一致。修法：detailSplitter 锁定/重绘根扩到 layout（含筛选行，WebView2 子树仍跳过）、待绘区控件同帧呈现、ThemedComboBox 擦除恒主题色、原生 HWND 控件跳过双缓冲。B 原子呈现、横条锁存、三表去横条换行不变。
- 设置界面重设计（Sato 看效果图确认）：左侧竖排导航（库目录/外观/更新/帮助，96px），右侧内容滚动，每项一行（左标题+说明、右开关/小按钮），四开关改开关样式；路径行等宽小字+打开/更改同行；总库维护弱化分组不折叠；搜索工具栏分组从设置删除（自定义保留搜索面板筛选图标入口）；界面主题色块直选（深灰/浅灰）+背景/强调 hex 自定义+恢复默认，点选即时应用；符号外观内嵌展开（约 200px 预览+方案三段+底色+5 颜色+字体+三字号+线宽+圆角+4 开关），改动即时保存（500ms 防抖写盘、离开设置 flush）并同步搜索预览，符号保持白底。更新偏好离开设置保存语义不变。新增 Local42Tests 并注册回归清单，CustomerFlowTests 外观入口预期更新为设置内嵌。

## 1.1.9-local.41 — 2026-12-16

- 详情三页签去横条+列宽自适应+长值换行（Sato 定：参数规格/库存与价格/替代料底部横条都没用，详情够宽时参数表横条也在；长值不要省略号改换行）：三表置 SuppressHorizontalBar，原生横条恒强制隐藏、覆盖横条不出、corner 随之不出，任何宽度都不出横条，右侧竖条保留；搜索结果列表横条行为（local.40 冻结+单向锁存）不变。列宽总和恒=AvailableColumnWidth（预留竖条宽），参数表名称列定宽上限、值列吃满，库存首尾定宽上限、中间吃满，替代料五列权重分配，拖动中实时 refit。行高机制：原生 ListView Details 逐行等高、无 MeasureItem，逐行不等高做不到，改续行拆分——逻辑行每格按列宽换行拆成多个等高物理行（续行其余列留空、组内不画分隔线、选中整组同步、悬停提示保留全文、替代料双击/回车解包逻辑 Tag），原生滚动与竖条保留。拖动期宽度变化>=32px 才重拆续行（帧成本），松手终帧强制按终宽重拆，选中与顶部逻辑行保留不跳。新增 Local41Tests（去横条判据、窄/宽列宽总和、换行拆分）并注册回归清单。
- 修拖动 detailSplitter 分隔条边缘白色不跟手（Sato 实测 local.40）：根因 layout/topSplit 为 TableLayoutPanel 默认透明背景，分隔条移位后露出的条带在解锁呈现时父容器不画主题色、透出 AD 宿主白色，分隔条又帧末最后上屏。两层容器显式 PanelTheme.Background，条带同帧先被父容器主题色盖住；B 原子呈现帧序与横条锁存不变。待 Sato 装 local.41 拖窄拖宽详情验证三页签无横条、长参数值换行完整、分隔条边缘不露白。

## 1.1.9-local.40 — 2026-12-16

- 方案 B 帧级原子呈现（Sato 定默认启用、无开关；方案 A 实测帧成本约 55-65ms、p95 68-202ms 压不进 16ms，B 为主修法）：装上即原子呈现，拖动帧内 `LockWindowUpdate` 冻结受影响根（detailSplitter 为 topSplit）包住 Apply 布局与 RepaintFrame 的失效部分，呈现动作（子树 Update、旧 paintRect 非客户区擦除、覆盖条/corner 上屏与 PaintOnOwner 直画、抓手 Update）全部排队到解锁后按原帧序执行；锁内不 Update/不直画（锁定窗口 Update 会验证掉失效区、直画被裁剪）。锁深度计数防嵌套重锁，锁失败退回 local.39 原帧序，try/finally 保证异常/Esc/松手终帧都解锁。local.37 dirty 守卫、local.38 露边补画、local.39 横条冻结/图片快速路径/SmoothText/分页行合并不变，实时布局保留（每帧解锁呈现）。帧日志 B 启用帧与汇总行标注 `atomic=1` 便于对比 p95。新增 Local40Tests（默认启用与上锁判据、锁/解锁配对与嵌套深度、异常解锁、锁失败退回、日志标注）并注册回归清单。同版查修横条快拖仍闪（Sato 实测 local.39 慢拖不闪、快拖闪）：根因冻结捕获太晚（首个 WM_SIZE 后原生已翻转、基线错误）、ShowScrollBar 强制被原生在同步 WM_SIZE 内反改且无复核、WM_PAINT 路径不维护；修法按下分隔条首帧 Apply 前捕获拖前状态、强制后循环重读复核至多 3 次、WM_PAINT 也维护且在绘制滚动条之前、冻结隐藏时覆盖横条不补画轨道条，corner 随覆盖条显隐稳定；再按 Sato 方向线索（向左拖列表变窄、横条应出现时闪，向右拖不闪）改单向锁存：冻结隐藏而判据成立时采纳显示并锁存，拖动余程绝不回隐藏，横条一次拖动至多出现一次。产品图去掉 local.39 拖动期降质快速路径（Sato 定）：拖动中每帧 HQ 缩放保持清晰，靠原子呈现遮中间态，帧日志 image 段重新有耗时属预期；方案 A 其余项（重绘缩范围、DrawCache）保留。待 Sato 装 local.40 快拖验证重影与横条闪烁消失、日志 p95（呈现帧率仍约 15fps 量级，步进感可接受）。

## 1.1.9-local.39 — 2026-12-16

- 修 Sato 实机测 local.38 快拖 detailSplitter 详情区整块重影（慢拖干净、停手恢复）与搜索结果下方横条闪烁，Sato 选方案 A 降帧成本（实时布局保留）：①DetailImageBox 拖动期不做 HighQualityBicubic 全图缩放，拉伸同源旧缓存/原图（Bilinear），松手终帧重算 HQ，静止画质不变；②RepaintSubtree 缩范围，拖动帧按 Apply 前尺寸快照只重绘尺寸真变的控件，只移位靠 blit、旧位由父容器背景与既有 EraseOldRect 擦除，松手/Esc 全量重绘；③rows/参数表/表头/徽标/抓手自绘 Font/Brush/Pen 改 DrawCache 静态缓存（颜色键、字体族键）；④拖动帧三段耗时日志（Apply/Repaint/图片缩放，内存攒、松手落盘 UserLog 并汇总 p95，LIBRARYSEARCH_FRAME_LOG=0 可关）；⑤横条防闪：拖动期冻结显隐（ResultList 原生 ShowScrollBar 强制保持按下时状态 + 覆盖条同步冻结、冻结显示原生暂缺时合成几何），松手按「列总宽>客户区宽」判据更新一次。local.37 dirty 守卫、local.38 露边补画与分页行合并不变。
- 文字平滑（Sato 同版确认）：自绘文字由 TextRenderer.DrawText（GDI ClearType，双缓冲位图上退化锯齿）改 GDI+ DrawString + AntiAliasGridFit 灰度平滑（SmoothText 统一映射对齐/垂直/省略号/单行，度量同源），覆盖搜索结果列表型号/副行、参数/库存/替代料表与表头、本地列表、按钮与空态文字；详情大字标题 HeaderLabel 本为自绘不透明底，Hint 由 ClearTypeGridFit 改 AntiAliasGridFit，字号/粗细/位置不变。新增 Local39Tests 并注册回归清单。重影/横条/文字平滑待 AD 实机快拖验证，帧日志 p95 待回看。

## 1.1.9-local.38 — 2026-12-16

- 修 Sato 实机测 local.37 后 rows 自绘竖条仍轻微滞后、停手补齐（实时布局保留），按 2026-12-15 定稿下一刀：补画落在 ResultList.WndProc 0xF/0x85 路径，PaintOnOwner 拖动期不再整段跳过，帧后 WM_NCPAINT 把原生条刷回时当场只填露边差集 N−C 轨道色（不画滑块/箭头）；N 为当前原生条矩形（owner 窗口坐标），C 为覆盖条真实 Bounds 经屏幕换算并与宿主客户区求交，不可见/零宽时为空、差集为整条；差集按 owner 窗口矩形再裁，GetWindowDC 显式窗口/客户坐标换算。resize 同步进来的 WM_NCPAINT 只读重读 GetScrollBarInfo 取当前 N 且无副作用（不写 paintRect、不动 Bounds/Visible、不 BringToFront、不 Invalidate），帧末补发用上一帧已定几何，帧末 force 全画与 local.37 dirty 守卫原样保留。差集写纯函数 ExposedRects 并新增 Local38Tests 回归（正常为空、被裁等于裁掉那截、隐藏为整条、原生不存在为空），注册回归清单。滞后待 AD 实机慢拖/快拖验证。
- 分页信息合并进分页行（Sato 确认同版顺手改）：分页行中间显示「第 X / Y 页 · 共 N 个结果」，删「每页 20 条」与独立分页信息行，详情开/关位置不再跳、页码不重复；底部 summary 只留搜索状态/错误等全局提示。分页行列宽改 30/40/30 容纳合并文字，视觉口径不变。Local38Tests 增加 PageLabelText 纯函数回归。

## 1.1.9-local.37 — 2026-12-15

- 修 Sato 实测 local.36 右侧抓手/竖滚动条残影好一点仍有（实时布局保留），定稿三条：①主：拖动期禁嵌套刷新——AnyDragging 时 ResultList.WndProc 不做同步 RefreshScrollBars、只置 dirty，帧末 RepaintFrame 统一 Refresh+擦除并清 dirty（ApplyPercent 内重排/FitColumns 同步触发的 WM_SIZE/WM_PAINT 不再在帧快照外移位覆盖条，含中途隐藏与 BringToFront）；松手/Esc 后 AnyDragging=false 的 RepaintFrame 照常刷新，非拖动双击/键盘不受影响。②旧位非客户区擦除：旧 paintRect 用窗口 DC 按轨道色同步填除（含条隐藏路径），顺序快照→ApplyPercent→条移位→旧位客户区+非客户区擦除→RepaintSubtree→条上屏+帧末 PaintOnOwner 终态直画→抓手 Update。③快照提前兜底：gripOld+barOld/cornerOld+旧 paintRect 在 ApplyPercent 前记。PaintOnOwner 与 WM_PRINT 不改。新增 Local37Tests 并注册回归清单。残影待 AD 实机验证。

## 1.1.9-local.36 — 2026-12-15

- 修 Sato 实测右侧抓手/竖滚动条仍残影（实时布局保留）：根因帧内顺序——旧序 Apply→RepaintSubtree→覆盖条 Refresh，列表绘制时旧覆盖条窗口压在旧位裁剪绘制，移位后露出旧区只挂低优先级 WM_PAINT、连续 MouseMove 饿死成拖影，抓手旧区同理。改序 Apply→先 Refresh 覆盖条移位（记旧 bounds）→旧区覆盖控件显式 Invalidate+Update 同步擦除→RepaintSubtree→覆盖条/corner 最后上屏+PaintOnOwner 直画、抓手最后 Update；松手/Esc 终帧同序。16ms 时间戳节流不变，不用 WS_EX_COMPOSITED，不改外观。
- 底部横条判据查清、显隐修一致（设计保留、列宽口径不改）：原生横条只由「列总宽>列表客户区宽」决定。未手动拖列时 fit 后总宽恒=AvailableColumnWidth<=客户区宽-1 恒不出，拖动/松手一致；手动拖列后 columnsCustomized 固定总宽，拖窄（拉宽详情）出现、拖宽消失，松手不 refit 不消失。时有时无两来源已堵：fit 只挂 rows.Resize 漏竖条显隐改客户区宽（现补 ClientSizeChanged+ApplyPanelLayout 落地 fit）；fit 中途重入清旧 bool sizing 误判手动拖列假置位 customized（现 sizingDepth 重入守卫）。
- 新增 Local36Tests 并注册回归清单（帧顺序入口、节流保留、横条判据状态与列宽口径不变）。界面效果待 AD 实机验证。

## 1.1.9-local.35 — 2026-12-15

- 修 Sato 实测拖动三症（搜索结果竖滚动条+旁边抓手拖影、拖动中底部横条冒出松手消失、列不重排），实时布局与无残影两者都要：帧 flush 改 MouseMove 时间戳节流同步落地（满 16ms 立即布局+上屏，定时器只补尾帧），不再只靠连续移动时被饿死的 WM_TIMER 跳帧；自绘覆盖滚动条/corner 不在分隔 RepaintRoot 子树内，帧末显式 Refresh+Update 并强制 PaintOnOwner 直画补非客户区，抓手自身最后同步上屏；列宽拖动期实时 FitColumns（内容测量走缓存），列总宽恒等于预留竖条后的可用宽，横条不再冒出。新增 Local35Tests 并注册回归清单。界面效果待 AD 实机验证。

## 1.1.9-local.34 — 2026-12-15

- 预览背景恢复 Workbench 原样底色：符号纸面纯白、封装纸面近黑 #050607（整格连续网格不变），不再浅灰/深灰。
- 符号预览引脚名/号按 Workbench 原样尊重源图 display：源图 display="none" 的不显示、不补字号、不抽层；源图本就可见的才抽到顶层保 z 序（缺字号补名 4/号 3.5）。经典与现代/自定义外观同口径。
- 电阻 Comment 值段千前缀大写：100kΩ→100KΩ、4.7k→4.7K（仅整值匹配数字+k+可选Ω）；Value 参数与描述保留源写法，电容 1kV 耐压段不动。
- 分隔抓手：仅底部预览分隔（20px 高）恢复大抓手（淡色圆 13/19、点径 3/7、间距 7/11），其余四条 8px 分隔小抓手不变（点径 3/4.5、圆径 ≤7）；预览两格分隔加中点 7px 圆晕，悬停/拖动点径 4.5、间距 11 与宿主小抓手同步。
- 产品图页码改徽标：28×28 圆（与左右箭头圆钮同径），文本压成 1/4，两位数溢出走胶囊 max(28, 文本宽+10)。
- 拖动帧合并 + 原子上屏：MouseMove 只存 pending，16ms 定时器每帧 flush 最新值（拖动时就在布局、不等松手），flush 后受影响根 Invalidate+Update 同帧落屏去残影，WebView2 子树不纳同步 Update；Apply 未变守卫跳重复重排，拖动期跳过列宽重排、松手补。滚动条配合：失效只旧/新矩形非递归、BringToFront 仅 Parent 变化、拖动期跳过 PaintOnOwner 直画、松手全量刷新补画。
- 放置后「修改符号 / 修改封装」先退放置模式、清旧选中详情并重排，再打开库修改，旧详情不残留。
- 在线搜索历史：搜索框右端 24px 时钟按钮（与「正在搜索…」互斥）或搜索框按 ↓ 弹历史菜单，点击条目回填并搜索，菜单可清除全部；只记在线源显式提交且校验通过的关键词，最近在前上限 20、忽略大小写去重置顶，持久化到 settings.json（旧设置无字段兼容，加载时清洗超长/控制字符条目）。
- 新增 Local34Tests 并注册回归清单（大/小抓手几何、页码徽标、帧合并守卫、ModifyPlaced 清详情、历史清洗/置顶/持久化）；Local17/18 抓手断言改小抓手口径。界面效果待 AD 实机验证。

## 1.1.9-local.33 — 2026-12-15

- 紧急修复 local.32 安装失败（Shared source changed since compilation: src\LibraryPanel.cs）：打包时包内 InlineSearch/LibraryPanel/PreviewPane/ResultScrollBar 四个源文件是旧版，targets.json 已是新哈希，安装器比对不上。核心 DLL 本身是 local.32 编译产物（neededCacheKey 字段在内），现包内源文件同步到与 DLL/targets 一致并重生成 SHA256SUMS。
- 打包固定流程加成品校验 tools/verify_package.py：等价复刻安装器 Assert-LibrarySearchPayload + Get-LibrarySearchHostManifest 全部哈希检查，对成品 zip 真跑全过才发布（local.32 包跑它复现 Sato 报错）；CI 新增 targets 源哈希与 plugin/src 一致校验。

## 1.1.9-local.32 — 2026-12-15

- 紧急修复 local.29-31 改坏：描述换行上限 3 行、候选结果区保底 360，预览不再被宿主详情压到 340 门槛下一直加载；同编号已在加载不取消重开，不可见先记待加载。
- 放置：所有获取/放置/查看入口统一退出放置模式，点击同编号候选也退出，倒计时不清选中。
- 拖动实时布局：拖动中即时改 bounds，删整树同步 Update 与滚动条 host.Update，列宽测量缓存、未变不写，WM_PAINT 合并绘制无残影。
- 抓手淡色圆直径 <= 短边-1 正圆不裁边，hot 点径 4.5 圆环可见。曝光条本身查无问题（仅 3D、JS 语法与前端测试过），保留。

## 1.1.9-local.31 — 2026-12-15

- 点击器件展开详情后搜索结果列自动收缩：按当前页实际内容测量，型号/品牌/封装列给足宽完整显示，立创编号/器件状态列吃剩余被压缩；未展开时五列仍占满全宽。展开/收起切换时列宽自动重排（手动拖过的列宽只在当前展开状态内保留），换页/排序后按新内容重测。新增 Local31Tests 回归。界面效果待 AD 实机验证。

## 1.1.9-local.30 — 2026-12-15

- 放置后详情倒计时 3 秒改 10 秒。
- 放置不了符号修复：点击其他搜索结果退出放置模式时未刷新按钮状态，放置按钮一直隐藏、修改按钮残留；现退出时 UpdateActions+重新布局恢复。再次放置（候选放置按钮/RequestPlace）先退出放置模式停倒计时，避免倒计时在异步准备工程总库期间清除选中、放置被判「元件已改变」中止。
- 3D 预览加可调曝光进度条（0.20–2.00，默认 1.00，数值显示，Sato 测试用）。
- 拖动布局滚动条残影再修：local.28 只异步 Invalidate 旧区域，拖动每帧移位旧像素等停顿才擦；现失效旧+新区并 host.Update() 同帧同步重绘，corner 同口径。界面效果待 AD 实机验证。

## 1.1.9-local.29 — 2026-12-15

- 放置后详情：描述换行显示不截断；下方按钮改「修改符号 / 修改封装 / 放置完成」，放置完成点击立即关闭该部分，无操作 3 秒倒计时自动关闭（按钮显示剩余秒数，鼠标在详情区操作重置倒计时）；点击其他搜索结果（列表或在线候选）该部分也消失。界面效果待 AD 实机验证。

## 1.1.9-local.28 — 2026-12-15

- 3D 预览发白/太暗修正：Workbench env 全强+Ambient .55+Hemi .75+Key 1.35+Fill .65+曝光 1.08 叠满是发白根源，local.27 自调又压太暗。现按成熟 Three.js 产品/PCB 预览做法（MakeStack PCBA Inspector 的 PMREM RoomEnvironment+DirectionalLight、成熟渲染设计删 AmbientLight 以 env 替代+ACES 曝光 1.0+单 Directional 1.2、产品查看器 hemi 只抬暗部、studio 配方 envMapIntensity .6）：ambient 0（不建 AmbientLight）、hemisphere .25、key 1.2、fill .4、exposure 1.0、environmentIntensity 1、envMapIntensity .6，器件材质 roughness .45/metalness .22 保留；viewer.js 重新打包，前端回归改新配方断言。界面效果待 AD 实机验证。
- 拖动残影滚动条根因修复：覆盖式自绘滚动条在分隔拖动每帧 WM_SIZE/WM_PAINT 都 BringToFront+Invalidate，移位后旧区域与 PaintOnOwner 直画非客户区旧像素无人失效。改几何/滑块位置未变不重绘，移位先失效宿主旧区域与 owner 再同步上屏，corner 同口径。

## 1.1.9-local.27 — 2026-12-15

- 符号预览引脚名/号仍不显示修复：officialSymbolContent 顺序 bug——showOfficialPinText 先把引脚名/号抽到顶层 pin-text-top，hideOfficialLabels（预览恒 hideLabels）后跑只认 part_pin 组内文字，把抽出的 VIN/VOUT/引脚号全部 display:none 误杀。改先 hide 后 lift，hideOfficialLabels 另跳过 pin-text-top 双保险；新增前端回归（hideLabels+自定义/经典/现代外观引脚名号可见、位号仍隐藏）。
- 拖动实时布局：去掉 local.25 的 WS_EX_COMPOSITED（InlineSearch 与 LibraryPanel 两处，整树离屏合成延迟上屏、松手才完成布局）；删 16ms/30ms 定时节流，全部五条分隔（列表↔详情、图头↔页签、图↔信息列、底部预览、预览两格）MouseMove 同步立即 Apply，ApplyPanelLayout/ApplyDetailLayout/预览 ApplySplit 内 SuspendLayout/ResumeLayout(true)+PerformLayout+Invalidate+Update() 同步上屏防残影，容器双缓冲保留。Web 预览两格本就 pointermove 改 CSS 变量实时。
- 分隔抓手中间淡色圆压扁修复：旧直径 13/19px 超过分隔短边 8px 被裁成椭圆段；GripCircle 直径钳到短边以内画正圆居中，悬停/拖动淡强调色+三点变大保留。
- 大器件名与小字精确左对齐图片：删固定 Margin 补偿（-4/-2），HeaderLabel 自绘按 GraphicsPath 量首字墨迹左界反向偏移，墨迹左沿=控件左沿=图片实际矩形左沿（cover 铺满），大小字同口径，超宽省略保留。
- 3D 预览去白色覆盖感：默认 PCB/器件本就 100% 不透明、无遮罩，白雾来自 RoomEnvironment 全强 IBL+四灯+ACES 曝光 1.08 过曝；环境强度降 0.35、Ambient/Hemisphere/Key/Fill 减半、曝光 1.0、材质 envMapIntensity 0.5、器件低金属度，viewer.js 重新打包。
- 新增 Local27Tests（抓手正圆几何、无 COMPOSITED 覆盖、标题墨迹测量）并注册回归清单。界面效果待 AD 实机验证。

## 1.1.9-local.18 — 2026-12-15

- 参数规格/库存与价格页签下方空白带去掉（详情表表头自绘事件被吞只剩空白行，改无表头+页内边距清零）；参数表删重复「分类」列，列宽铺满不留右侧空白条/可拖分隔。
- 点击放置/查看不再跳全屏获取页：保留候选详情页，对应按钮原地转「获取中…」加载动画，成功/失败/取消恢复。
- 分隔抓手强调加强（7px+光晕），拖完立即消失（焦点不再算悬停强调）；拖动布局 16ms 节流+容器双缓冲，残影修复。
- Designator 标签显示全，输入框改短（72px 淡强调色底）+右侧「(LCSC: 原值)」提示，值列整体右移与标签拉开；修改真正生效——合并时写进符号 Designator 参数，放置用修改值（工程/全局总库签名含覆盖值，改后自动重建）。
- 换页保留已展开详情与预览（同关键词翻页不收起，新页无此器件也不消失）。
- 大器件名与下方小字左边沿与图片对齐；标题小字删「可下载」等状态，只留品牌·封装·大类。
- 符号预览引脚名/号显示（同 Workbench，如 VIN/VOUT/GND/EN/NC）：官方 SVG 引脚文字源图带 display:none，经典与现代/自定义外观都去掉并补字号。
- 基本信息各值点击复制，复制后底部轻提示「已复制 …」1.2 秒消失。
- 新增 Local18Tests 与转换器 Designator 合并回归。界面效果待 AD 实机验证。

## 1.1.9-local.17 — 2026-12-15

- 详情按参考图重排：顶部大字体器件名，下方小字体「品牌 · 封装 · 器件大类 · 状态」，下方图片左、基本信息右（立创编号/品牌/型号/封装/描述/Designator，标签值整齐对齐不留大空白）；电压/特性描述移到基本信息下方，重复参数行删除；基本信息上移后中间只剩参数规格/库存与价格/替代料三页签（替代料无数据不显），参数搜索删除。数据手册/立创商城改淡色指引图标+强调色文字，两块平均分布基本信息栏宽。产品图按钮改淡强调色圆形箭头（左右）+右上页数角标。
- Designator 可编辑（图片右侧，失焦/Enter 保存，覆盖值按立创编号持久化到设置，清空恢复来源值）。注意：现有放置流程不支持把编辑值写进来源库，放置仍用来源 Designator，AD 标注会重新编号。
- 资源与操作栏四按钮：放置符号/放置封装/查看符号/查看封装等宽平分；当前 AD 文档页对应的放置按钮强调色（原理图页放置符号、PCB 页放置封装，靠放置上下文探测当前文档，未入工程/未保存时两按钮普通），查看按钮打开对应库视图（未下载先下载）。下载器件按钮删除，放置/查看自动下载。
- 上下页移到搜索结果下方（上一页/页码/下一页），切换页码不顶掉详情/预览；底部原换页行与放置按钮移除（双击/Enter 仍按类型筛选放置）。正在搜索提示移到搜索框最右侧，不再遮挡结果。
- 分隔拖动去掉细线，只留中央 ... 抓手，悬浮/拖动抓手变大加粗并变强调色（命中区保留，预览两格分隔同口径）；滚动条悬浮/拖动滑块与箭头变强调色（保留两端箭头与悬停变粗）。
- 原理图预览右上左右箭头为多单元器件切换（单单元不显示），改清晰 SVG 箭头+单元胶囊+tooltip 说明。
- 搜索结果列宽自适应：五列保底宽（品牌/封装默认可见），增量按权重分配，型号列不再独占挤掉品牌/封装；手动拖列宽后仍不再覆盖。
- 新增 Local17Tests 回归（抓手几何/滚动条强调色/图片导航几何/列宽分配），前端测试补分隔抓手与多单元 tooltip 断言。界面效果待 AD 实机验证。

## 1.1.9-local.16 — 2026-12-15

- 详情基本信息右侧滚动条轨道淡色框残留修复：表头右侧沟槽（列宽预留竖条段）改与列表背景同色（原填 Header 色，详情表背景为 Background，沟槽在滚动条上方露淡色框）；滚动条与右下 corner 控件底色同步轨道色、背景绘制同色，主题切换/重排间隙不露旧色。轨道只留箭头与滑块，全界面 ListView 同口径。新增 Local16Tests 回归。界面效果待 AD 实机验证。

## 1.1.9-local.14 — 2026-12-15

- 菜单崩溃根治：漏斗/右键工具栏菜单改 moreMenu 口径——实例按 owner 持有复用、关闭绝不 Dispose（owner 销毁才释放）、每次打开重建条目、Click 只排队动作等关闭收尾后执行；废弃 local.13 每次关闭 Timer 后 Dispose + Closed 链单点依赖，菜单项可点、Object reference not set 消除。ToolbarMenuTests 改复用断言并加第四次打开点选回归。
- 分隔条可见可拖：DragSplitter 构造设 Dock=Fill（此前 TableLayoutPanel 格子里 0 尺寸，中间分隔看不见）；列表↔详情、图头↔页签、页签内容↔资源、图↔信息列、预览两格全可见、悬停强调、拖动实时、比例持久化。
- 滚动条统一细样式：自绘条宿主跳过 TableLayoutPanel（挂格子被布局挪位与原生条错开成双条，资源表两条叠加根因）；列宽预留竖条宽不出横条；6px 圆角细滑块；详情描述框关原生滚动条；AutoScroll 面板走深色原生主题。
- 产品图铺满无白边：cover 等比放大居中裁切，背景与详情同色，不再白框。
- 详情重排：间距 4/8/12/16、型号 10.5 粗/正文 9/表头 8.5、图头拆型号行与概要行、页签自然宽选中粗体+强调下划线未选中 Muted、四页 padding 统一、表格行高 28、按钮统一高 32。
- 主按钮强调色：Primary=淡香槟黄 #E6D29B（浅色 #B08D4F）底深字，悬停向白混 0.10、按下向黑混 0.12，搜索/放置符号/原理图符号深浅一致；preview.js/css 同步。
- 搜索分页恢复：每页 10→20 条（复测 STM32 10 条 3.36–5.01s、20 条 3.83–4.64s，服务端 TTFB 方差盖过条数差），状态行显示第几/共几页与总数，上一页/下一页可用，首页+第 2 页并行预取与在途合并保留。JLCPCB 英文接口为英文/USD/海外库存口径，中文详情与人民币价须国内接口，不换。
- 石墨/淡香槟黄视觉保持。以上界面效果待 AD 实机验证。

## 1.1.9-local.13 — 2026-12-15

- 修复漏斗菜单闪退（Cannot access a disposed object ContextMenuStrip）：「选择」勾选与「自定义工具栏…」动作不再在菜单 Click 中同步执行（旧实现同步重排筛选行/打开工具栏页，又在 Closed 里 Dispose 菜单，框架关闭收尾访问已释放菜单）；动作与菜单释放都推迟到关闭后的下一轮消息循环，每次打开新建菜单。新增 ToolbarMenuTests 回归。
- 搜索：每页 20→10 条（实测 STM32 20 条 4.67s、10 条 3.26s，瓶颈 lceda 服务端 TTFB）；首页与第 2 页并行预取、在途合并（预取未完成点下一页接管等待不重发）、连接上限抬到 8；搜索保留旧结果只叠「正在搜索」角标，失败/取消不清旧结果。多页结果保留，翻页命中预取。
- 拖动：四条分隔全 Live 实时布局，delta 增量保抓取偏移、pointer capture、Apply 后显式 PerformLayout（预览节流约 30ms），删拖动预览线，capture 丢失提交 pending；分隔条 8px 凹槽 + 2px 脊线悬停强调；列表/详情/预览标题底色分层；恢复预览两格中间分隔（Web 与 GDI 回退同口径，比例持久化）。详情新增页签内容↔资源表分隔，图头/页签/资源三块可拖（PanelLayout.DetailResourceHeight，旧设置兼容）。
- 滚动条：自绘泛化到所有 ListView 的竖条+横条+右下 corner，同画同色删原生灰条；结果列宽不溢出，正常不出横条。
- 产品图：页数与左右箭头成组半透明叠在图片下方中央，锚定图片矩形；箭头方向修正（左箭头不再画成 >）。
- 视觉石墨定版：背景 #1E1E20/面板 #242426/边框 #333335/柔和白 #ECECE8/淡香槟黄 #E6D29B 只做标记线；浅色 #F4F4F1 + #B08D4F；主按钮解耦强调色（深白底深字/浅黑底白字）；旧深灰/浅灰整对自动迁移，自定义不动，背景与强调独立自定义保留多预设；行线语义色、详情 16 边距、型号 10.5pt、表格标签 muted 值 ink、页签下划线全宽、操作行自然宽。
- 以上界面、拖动与菜单效果待 AD 实机验证。

## 1.1.9-local.12 — 2026-12-15

- 三大块拖动：左右分隔实时重排，上下预览线位与落点同口径（按弹性池换算，修正扣 108px 绝对行后的松手跳变）；通用分隔条支持双击复位、键盘步进、Esc 取消，百分比与像素下限双钳制（详情 ≥220px、列表 ≥192px）。详情内部新增图头↔页签、图↔信息列两条分隔，比例持久化，旧设置兼容。
- 默认强调色改淡黄 #F5E0A8（旧默认深灰整对自动迁移，自定义不动，浅灰不变）；警告色改橙棕与淡黄拉开，选中底为暖灰。预览层预设同步。
- 搜索性能：每页 50→20 条、C 编号精确搜 10 条、下一页后台预取、新搜索/筛选取消在途搜索；产品图内存+磁盘 LRU 缓存；预览防抖 120ms、内存缓存 32 条，转换器 CAD 与官方 SVG 并行获取；搜索/图片/预览耗时写入日志。
- 工具栏入口：筛选行与类型行右端漏斗图标（非默认筛选时点亮），条目/清除/计数区右键菜单「选择」勾选 8 类别、「自定义工具栏…」直达排序页并返回主界面；设置页原入口保留。
- 产品图切换改真半透明叠加：28×28 圆形箭头、右上角等宽计数徽标，放大窗同款。
- 替代料接立创海外站：选中器件懒加载，非空才显示页签，点击替代料走在线搜索；界面标注来源与兼容性核对。
- 修复自定义工具栏 OwnerDraw 空引用连环弹窗（全面判空、只记一次日志）；筛选下拉边框统一发丝边无白圈；列表滚动条按原生深色样式重画（圆角滑块、主题派生色）。
- 以上界面与拖动效果待 AD 实机验证。

## 1.1.6 — 2026-11-20

- 改进在线 STEP 模型与 PCB 封装的平面对齐。只有模型和来源轮廓的尺寸吻合时才校正位置，保留旋转和高度。
- 新生成的在线符号统一使用 Passive 引脚类型，避免照搬来源中的输入、输出标记。保留引脚名称、编号、极性和采购参数。
- 电容和电阻在有明确数值时默认显示容值或阻值；型号仍可在元件参数中查看。升级后可按需重新获取旧元件，已有图纸和本地库不会被批量改写。

## 1.1.5 — 2026-11-18

- 修复 ECO 更换封装时 AD 找不到库元件的问题。生成的封装按名称存储，旧工程配套库在下次准备该元件时按原文件名和封装名升级。
- 修复搜索结果较少时，“编号”列表头右侧出现白块的问题。
- 工程总库经编辑后仍可放置新元件。插件保留原库，在工程的 Libraries/LibrarySearch/Parts 下保存本次放置所需的符号及配套封装。
- 新获取的在线封装和升级后生成的总库为板框保留 Mechanical 1。旧工程总库中的历史封装沿用原名称，更新时移除该层上的辅助图形，保留焊盘、丝印和嵌入的 3D 模型。
- 支持沿用 1.1.4 及 1.1.5 候选版的已校验下载，保留外观和库目录设置。需要转换新外观或更新来源时可单独重新获取元件。

## 1.1.5-rc.5 — 2026-11-17

- 在线封装不再将文档辅助层（12）、元件形状辅助层（99）及未知图层的图形导入 Mechanical 1；保留已有明确图层映射。
- 保留电气焊盘及专用层上的 3D 实体；对未知电气焊盘层拒绝转换，防止静默丢失焊盘。
- 更新获取规则版本，已有元件需要重新获取后生效；不修改用户 PCB 或清除工程历史库。
- C99665 封装查找失败仍待独立对照验证，本次机械层调整不作为该问题的修复结论。

## 1.1.5-rc.4 — 2026-11-16

- 修正 SchLib 封装模型记录：重新计算模型列表、模型、映射列表及映射记录的 OwnerIndex；保留空映射容器，写出 IndexInSheet=-1。
- 模型实体字段改为 AD 原生的零起始编号；读取兼容此前的一起始字段，获取及合并时同步封装实体名与最终封装名。
- 自动重建本机和工程总库中的模型链接，保留原始下载；已放置符号需用户在 AD 中从库更新，或在独立工程重新放置后检查 ECO。
- 新增直接检查记录层级和原生字段的测试，旧版在这些测试中失败；实际 AD ECO 验收仍待用户完成。

## 1.1.5-rc.3 — 2026-11-16

- 修复工程位于迁移后的桌面、文档或其他目录链接下时，放置被“总库目录被重定向”误拦截的问题；允许用户选择的根目录及上级目录迁移。
- 检查限定到插件生成的 Libraries/LibrarySearch/Unified 子目录及总库文件，继续阻止这些受管内容本身指向其他位置；备份目录检查保留。
- 增加目录链接的离线放置准备与保护回归，保留异步异常原始堆栈及工程路径诊断。

## 1.1.5-rc.2 — 2026-11-16

- 修复旧元件缓存校验失败导致其他元件无法获取、总库无法更新的问题；只将异常元件排除出新总库，保留其全部原文件与索引。
- 已下载列表标明需要重新获取的元件及具体符号/封装，阻止直接打开或放置异常记录；其他元件仍可获取、查看和复制到工程。
- 重新获取后自动纳入总库；所有源缓存均异常时保留原总库，正常的空缓存仍可重建空库。增加对应离线回归。
- 包含 rc.1 的 Value、工程库绑定顺序和带备份的总库修复改进；实际 AD 验收仍由用户进行。

## 1.1.5-rc.1 — 2026-11-16

- 保留源元件 Value；Comment 优先显示元件数值，制造商型号继续单独保存。旧缓存需重新获取后应用。
- 修正首次放置的顺序：配套符号库和封装库先加入目标工程，再刷新 AD 库，最后放置；从工程移除的库会重新加入。
- 设置中新增“修复已下载总库”：用户确认后先保存原库和索引记录的备份，再从校验通过的下载库重建。普通操作仍保留外部修改保护。
- 新增无前台窗口的工程库绑定、总库修复和 Value 回归；AD 原生 ECO/3D 以及反馈附件中的具体元件仍需实机验收。

## 1.1.4 — 2026-11-08

- 包含 AD25 部分环境搜索时报 System.Web.Extensions 缺失的兼容性修复；相关运行时检查已通过，反馈电脑的 AD25 界面验收未完成。
- 在线搜索按页加载并复用缓存；所有已下载元件自动组成配套总库。

- 3D 模型使用专用 Top / Bottom 3D Body 层对，写入现代层类型与旧版机械层配对。
- 自动重建已有下载总库和项目总库；保留模型变换与原始下载。已放置 PCB 封装需用户在 AD 中更新。
- 保留默认获取 3D 与设置开关、连续放置刷新及此前修复。


## 1.1.4-rc.6 — 2026-11-08

- 在线获取默认尝试下载并嵌入 3D，在设置的“库目录 → 在线获取”可关闭，并保存选择。
- 旧设置缺少该选项时默认开启；切换外观、目录和本地库扫描保留选项，关闭后仍可单独获取 3D。
- 普通获取不追加无模型提醒；已知无模型的现有下载可复用，避免反复生成相同无 3D 版本。
- 保留总库自动刷新与 PcbLib 格式修复，实机连续放置与 3D 验收继续由用户进行。

## 1.1.4-rc.5 — 2026-11-08

- 工程总库准备完成后，在界面线程刷新 AD 库内容，再执行放置，处理总库变化后放置命令立即返回的问题。
- 同一工程的库内容未变化时复用刷新结果；新元件、重新获取或 3D 更新导致库内容变化时再次刷新。
- 刷新失败和目标文档/元件变化会停止放置。保留同一对工程总库、多版本适配及 rc.4 文件格式修复。
- 新增原有 SDK 调用形状的刷新顺序、线程、失败重试回归；实际 AD 连续增删后的效果待用户验收。

## 1.1.4-rc.4 — 2026-11-08

- 修复 rc.3 封装库 SectionKeys 缺少名称块长度的错误；此前本地读入器同时使用错误布局，读回检查未能发现 AD 原生加载问题。
- 修正标准 PcbLib 读取，保留 rc.3 错误布局的恢复入口；新输出只写正确的两个带长度块。
- 已有下载和工程受管总库会自动重建，无需重新下载；保留原缓存、索引与工程使用的元件。
- 新增独立字节合同、现场缓存恢复及 Python OLE 检查。实际 AD 放置仍需实机确认。

## 1.1.4-rc.3 — 2026-11-08

- 已下载元件自动合并为 LibrarySearch.SchLib / LibrarySearch.PcbLib 配套总库，已有缓存自动汇总，新增和删除后自动更新。
- 放置时为工程使用固定的总库文件路径，保留工程已经使用的元件和旧修订，删除缓存不影响工程副本。
- 合并时保留字体、引脚状态和嵌入 STEP，隔离同名元件与模型资源；新增锁定检测、外部编辑保护和中断回滚。
- 修复底层 PcbLib SectionKeys 的 LibRef 写入布局，增加合并及读回校验。保留 rc.2 在线搜索分页和缓存优化。
- 仍为候选包；实际 AD 连续放置、ECO 和 3D 显示需实机验收。

## 1.1.4-rc.2 — 2026-11-07

- 在线型号搜索固定每页 10 条，面板高度不再扩大首屏请求；翻页时才获取下一页。
- 当前面板缓存相同关键词及页码的成功结果，5 分钟内可复用，最多保留 64 页并淘汰最久未用项；失败和取消的请求不缓存。
- 新增缓存、按需翻页、超时淘汰及取消重试验证，调整大面板分页回归要求。
- 保留 rc.1 的 3D 配对修复及实机待验收事项，本次没有修复模型偏移和 AD24 闪退。

## 1.1.4-rc.1 — 2026-11-07

- 为每次生成的符号/封装分配唯一配对标识，防止获取 3D 后的新版符号解析到工程中旧的同名无 3D 封装。
- 更新缓存版本，保留旧工程文件；新增无 3D 到含 3D 的配对与旧库保留测试。
- 此版本为验证候选，C15127 的 AD 实机 ECO/3D 显示以及 WorkspaceManager.DLL 闪退尚未完成验收。

## 1.1.3 — 2026-11-07

- 修复部分 AD 环境搜索时报 System.Web.Extensions 无法加载的问题。旧接口核心改用框架自带 JSON 读取器及本地兼容层，不再依赖 ASP.NET 程序集。
- 保持既有设置、元件索引、外观缓存键及宿主接口兼容；新增 JSON 边界和跨运行时加载回归。


## 1.1.2 — 2026-10-30

- 修复在线搜索和已下载列表出现白色横向滚动条：按实际可用宽度预留纵向滚动条空间，适配窄面板和结果数量变化。
- 新增原生横向滚动条样式检查，覆盖多种宽度及长短结果切换。

## 1.1.1 — 2026-10-30

- 修复筛选后列表滚动原点异常造成的显示断层。
- 根据面板高度调整在线搜索每页数量，翻页保持边界一致。
- 修复 部分旧格式元件引脚的电气连接点解析。

## 1.1.0 — 2026-10-28

- 正式发布多版本兼容安装包，统一 Install.cmd 入口。
- 支持在线型号搜索、本地库自动扫描、批量缓存管理和可选 3D 获取。
