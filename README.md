# Libris

**在 Altium Designer 里，安静地找器件、看器件、放器件。**

Libris是 Altium Designer 的元件库插件：不用离开设计界面，就能按型号、品牌或立创编号搜索器件，看清产品图、参数、库存与价格，预览原理图符号、PCB 封装和 3D 模型，再把符号或封装直接放进当前工程。

它源于 LibrarySearch，在其基础上重做了搜索、详情、预览、命名、工程库管理和界面。设计取向很简单：克制、精密、安静——石墨灰的界面、淡香槟黄的强调色，彩色只留给图面本身。

> 当前版本：**v0.1**（首个正式版）
> 支持 Altium Designer 18、19、20、21、24、25、26（以安装包内说明为准）

| 搜索 | 详情与符号 / 封装预览 |
| --- | --- |
| ![搜索](docs/images/search.png) | ![详情与预览](docs/images/detail-preview.png) |
| **3D 预览** | **设置 · 外观** |
| ![3D 预览](docs/images/preview-3d.png) | ![设置](docs/images/settings.png) |

## 功能

### 搜索与选型

- **中文搜索**：按型号、品牌、立创 C 编号搜索，数据来自嘉立创EDA / 立创商城。
- **筛选与分页**：分类、封装、品牌、有库存、相关性排序；每页 20 条，翻页预取，历史搜索保留最近 20 条。
- **完整详情**：产品图（可翻页放大）、数据手册、立创商城链接、完整参数规格、人民币库存与阶梯价、替代料（有数据时显示）。
- **顺手的小事**：基本信息点击复制；Designator 可直接改、改了真生效；放置后详情无操作 10 秒自动收起。

### 预览

- **三视图**：原理图符号、PCB 封装 2D、3D 模型同屏预览，封装可在 2D / 3D 间切换。
- **引脚交叉探测**：在符号与封装之间对照引脚，放置前先看清引脚对应关系。
- **实时拖动**：三栏分隔条拖动时实时布局、预览实时变化，不拉伸、不缩放凑数。
- **图面细节**：封装本体斜纹与边框按 AD 原生样子绘制；符号填充、引脚、边框的层序经过逐项校准（填充先画、引脚居中、边框与图形最后画），引脚不压边框、填充不盖引脚名。

### 放置与工程库

- **直接放置**：放置符号、放置封装，或只下载器件备用。
- **工程总库只装已放置器件**：放置的器件合并进当前工程的统一库并加入工程，不往工程里塞没用过的器件。
- **采纳修改 / 自动采纳**：你在库里改过的符号或封装会被记住——改完保存，下次放置时自动采纳为你的版本并重建总库，修正过的器件不会被新下载的原版冲掉。删除、改名、来源不明的改动不会被自动采纳。
- **干净的命名**：器件名与符号名用纯型号，立创编号放在参数里；Comment 按「值 / 关键参数 / 封装」拼（如 `1uF/50V/C0603`）；封装用源封装名，同名同内容自动合并；描述取立创参数串，取不到时退回品牌 + 型号，不猜、不编。

### 3D 与转换质量

- 去除 3D 模型上的供应商标志（认不准的模型保留原样，不删坏）。
- 修正 3D 模型的高度与 XY 偏移；负 standoff 烘焙进几何归零，2D 轮廓与 3D 贴板同时正常。
- 符号外观可定制：主体填充 / 边框、图形填充 / 边框、引脚、名称、编号分别配色，有源填充才填、用源色不强加；字体、字号、线宽、圆角、显示型号等开关即改即存，预览实时反映。

### 界面

- 石墨灰 + 淡香槟黄，深浅两套主题，背景色与强调色可独立自定义、多预设直选即时应用。
- 设置页左竖排导航、行式开关、符号外观内嵌展开，不跳子页、不用单独保存。
- 搜索工具栏列可自定义；参数 / 库存 / 替代料三页签列宽自适应、长值换行。

### 本地库与已下载

- 搜索已有的 `.SchLib`、`.PcbLib`、`.IntLib` 本地库。
- 复用下载过的器件，管理缓存，按需补齐 3D 模型。

## 安装

1. 在 Releases 下载 v0.1 安装包，完整解压。
2. 保存工程，关闭所有 Altium Designer 窗口。
3. 运行 `Install.cmd`，按提示选择 Altium Designer 的 `X2.exe`。安装器会自动备份旧版，可回滚。
4. 重新打开 Altium Designer，从右下角 Panels → Libris 打开面板，搜索器件后放置符号或封装。

从旧版 LibrarySearch 升级：安装器会备份并移除旧 `LibrarySearch.ins` 注册、换上 `Libris.ins`，可用 Uninstall.cmd 回退。数据目录改为新文件夹（`Documents\Libris`、工程 `Libraries\Libris`、设置与日志 `%LOCALAPPDATA%\Libris`），不兼容旧版数据目录、不做迁移，旧数据留在原地不用，器件需重新获取。内部版本为 0.1.0，显示版本 v0.1。更新通过本仓库 Release 发布，不走上游官网更新通道。

投板前请按器件规格书核对符号引脚、封装焊盘与 3D 模型方向。在线数据来自第三方服务，库存与价格以立创商城实时页面为准。

## 反馈

问题与建议请到 [GitHub Issues](https://github.com/LLCHARLES/libris/issues) 提交，插件设置页的「打开反馈页面」也会跳到这里。

## 致谢

Libris 站在许多开源项目的肩膀上。感谢以下项目与作者——没有它们，就没有这个插件：

- **[LibrarySearch](https://github.com/a1659746547/LibrarySearch)**（a1659746547 / KUN 及贡献者）：本项目的源头。插件框架、在线获取与转换链路、去 3D 标志与 3D 对齐、标准封装命名都源于此。
- **[LCSC Workbench](https://github.com/ufuksimsek/lcsc-workbench)**（Ufuk Şimşek）：搜索详情布局、符号 / 封装 / 3D 预览、引脚交叉探测与拖动交互的标杆与参考。
- **[SeEx](https://github.com/kurveno/seex)**（kurveno）：器件元数据补全、参数串描述、3D 标志与位置处理上的思路与参考。SeEx by kurveno，其许可证见原仓库。
- **[easyeda2altium](https://github.com/korbin/easyeda2altium)**（korbin）：EasyEDA 数据解析与转换为 Altium 符号 / 封装的基础。
- **[altiumrs](https://github.com/korbin/altiumrs)**（korbin；上游 [issus/altiumrs](https://github.com/issus/altiumrs)）：Altium 文件读写基础。
- **[easyeda2kicad.py](https://github.com/uPesy/easyeda2kicad.py)**（uPesy）：EasyEDA shape / pin 数据格式参考。
- **[AltiumSharp](https://github.com/issus/AltiumSharp)**（issus）：PcbLib 二进制布局的核对参考。
- 嘉立创EDA / EasyEDA 与立创商城提供的在线器件数据服务。

各项目的具体使用范围、基线版本与许可证告知见 [SOURCE_ORIGINS.md](SOURCE_ORIGINS.md) 与 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)；与上游 LibrarySearch 的同步方式见 [docs/UPSTREAM.md](docs/UPSTREAM.md)。致谢不代表上游作者为本项目的改动或发行物背书。

## 许可

本项目原创代码采用 [MIT](LICENSE) 许可；随仓库提供的第三方代码保留各自的版权与许可证（见 `plugin/licenses/`）。软件许可不代表第三方器件数据的再分发授权。Libris 不是 Altium、嘉立创EDA或立创商城的官方插件。

---

<sub>旧名 LibrarySearch（本地版 v1.1.9-local 系列）自 v0.1 起更名为 Libris，版本号重新计数。</sub>
