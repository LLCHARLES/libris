# 元件预览前端（plugin/ui）

只做预览区：左原理图 SVG、右 PCB SVG 并排，PCB 格点击空白处或 3D 钮
同格切 Three.js 3D（再点空白或 2D 钮回 2D），滚轮缩放、拖动平移、
双击复位，引脚↔焊盘 hover/点击锁定双向交叉探测（含 3D 焊盘），
tooltip 显示引脚号/名，多单元符号 ‹ › 切换。列表与中文商品介绍仍在
宿主 WinForms，不在本页。

布局与交互抄 LCSC Workbench（ufuksimsek/lcsc-workbench，MIT，
`LICENSE.workbench.txt`）`panel/ui` 的 `#cad-preview` 与
`panel/preview3d/viewer.mjs` 的 Three.js 渲染（基板/金焊盘/丝印/
光照/OrbitControls/焊盘拾取高亮/相机动画）。

## 文件

| 文件 | 说明 |
|---|---|
| `index.html` | 预览页骨架 + CSP（同 Workbench；无外链图片、无 WASM，故 `img-src 'self' data:`、`script-src 'self'`） |
| `preview.css` | 预览区样式（类名同 Workbench `#cad-preview` 一节） |
| `preview.js` | 几何 JSON → SVG 生成、交叉探测、pan/zoom、3D 切换；纯逻辑在前半，可在 node 测 |
| `preview3d/viewer.mjs` | 3D 渲染源码（适配 Workbench viewer，数据改喂网格） |
| `preview3d/viewer.js` | esbuild 打包产物（Three.js + viewer.mjs，minify，约 600 KB），点 3D 时才动态加载 |
| `preview3d/package.json` / `package-lock.json` | 打包依赖钉版：three 0.187.0、esbuild 0.28.2（同 Workbench） |
| `preview3d/LICENSE.three.txt` | Three.js MIT 许可证（随包分发） |
| `LICENSE.workbench.txt` | LCSC Workbench MIT 许可证（随包分发） |
| `tests/preview.test.mjs` | node 纯逻辑测试（构造几何 JSON 跑 SVG 生成与交叉探测映射） |

`preview3d/node_modules/` 是打包中间产物，不入库（`.gitignore` 已排除）。

## 宿主接口

宿主 C#（WebView2，虚拟主机映射本目录，如 `https://librarysearch.local/ui/`）
在页面加载后调用：

```js
LibrarySearchPreview.setData(jsonString)  // converter --preview-geometry 的 JSON 字符串
LibrarySearchPreview.setStatus(text)      // 加载中/错误提示，两格同显并清空数据
LibrarySearchPreview.clear()              // 回到“选择元件后显示预览”
LibrarySearchPreview.setAppearance(json)  // 符号外观；经典 AD=官方原图，现代/自定义变换样式
LibrarySearchPreview.ready                // true 表示接口已就绪，宿主可轮询
```

- `setData` 字段即 `plugin/src/PreviewPane.cs` 的 DTO：
  `Version/Code/Unit/YAxis`、`Symbol.Units[].Pins/Rectangles/Circles/
  Ellipses/Polylines/Arcs/Texts`、`Footprint.Pads/Tracks/Circles/Arcs/
  Rectangles/Texts/Holes/Regions`、`Model3d.Vertices/Faces/Materials/
  Size/SourceFaceCount/Truncated/Placement`。单位 mm、Y 向上；矩形 X/Y 为最小角；
  焊盘 `Shape` 大写（RECT/OVAL/ELLIPSE/POLYGON，POLYGON 用 `Points`
  世界坐标）；层号 1 顶铜 2 底铜 3 顶丝印 4 底丝印 11 多层 13–15 装配；
  `Faces` 为 `[i,j,k,材质下标]`，`Materials` 为 `[r,g,b]`（0–1）。
  `Model3d` 可为 null（3D 钮禁用显示 `3D —`）。`setData` 也接受已解析
  的对象，便于调试；JSON 解析失败显示“预览数据无效”并返回 `false`。
- 宿主拼 `ExecuteScriptAsync` 时注意 JSON 字符串要再编码一层，
  例如 `LibrarySearchPreview.setData(<JSON编码后的jsonString>)`，
  不要把原始 JSON 直接拼进脚本。
- 快捷键：`3` 进 3D、`2` 回 2D、`P` 循环 PCB 透明度、`Esc` 解除锁定/高亮。
- `Official.Symbols[]/Footprint` 为 lceda.cn 官方 SVG 原图（converter
  消毒后下发）：符号直接显示原图，封装原图作同源数据，PCB 显示走
  Workbench 详细重绘；官方图缺失/不安全时回退几何自绘。

## 与 Workbench 的异同

同：两格并排布局与类名、3D 同格切换、俯视→等轴测相机动画、绿板
`#1b5e38`/ENIG 金焊盘/白丝印、hover 青/锁定琥珀高亮与 X 光焊盘盖、
网格、tooltip 位置、引脚号多号匹配（`4,5`、`A/B`）、锁定引脚自动
跳单元。

异：

- 数据路线：符号同 Workbench 显示官方 SVG 原图（lceda.cn 中国接口）；
  PCB 2D 同 Workbench 后端详细重绘（黑底 #050607、绿外框、紫阻焊、
  红/蓝/金焊盘带编号、黄丝印、本体斜纹、1 脚标记），几何取 converter
  mm 几何。3D 直接吃 converter 三角化的 `Model3d` 网格，不带 OCCT
  WASM/STEP worker（资产约 0.6 MB，Workbench 约 8.4 MB）。
- 符号外观：经典 AD（默认）官方原图；现代浅色/自定义以用户设置为准，
  对官方 SVG 做样式变换（边框/填充/文字色、线宽、字体、圆角、位号/
  型号），调整实时推送预览。
- PCB 格单击空白切 3D、3D 单击空白回 2D（Workbench 只靠按钮）；
  单击动作延时 240 ms 执行、双击取消，避免与双击复位冲突。
- 器件/PCB 透明度三档（100%/45%/0%）同 Workbench。
- 未抄：Pins 引脚表抽屉、Measure 测量、标准无源符号替换（Workbench
  对电阻/电容/电感/磁珠换标准符号，本页显示官方符号）、3D 预取。

对位：`Model3d` 顶点以包围盒中心为原点（converter `preview.rs`），
`Placement{Translation,Rotation,Projection}` 给源 SVGNODE 对位——
按 `c_rotation` 旋转（Rx→Ry→Rz，同 AD 放置/Workbench Euler "ZYX"）
后，旋转包围盒 XY 中心对齐投影中心（无投影时 `c_origin`）、最低点
对齐源 `z`（贴片件 0，通孔件可为负）；基板按封装几何+投影+边距
（18% 钳 1.2–3.5mm）定尺寸，相机按总包围盒包围球 fit。无
`Placement` 的旧数据回退中心对原点、底面 z=0。GDI 回退画法
（`PreviewPane.cs`）仍是旧居中假设，未同步。

## 打包 3D（可复现）

```sh
cd plugin/ui/preview3d
npm ci --no-audit --no-fund
npx esbuild viewer.mjs --bundle --minify --format=esm --outfile=viewer.js
cp node_modules/three/LICENSE LICENSE.three.txt   # Windows: copy /Y node_modules\three\LICENSE LICENSE.three.txt
```

## 测试

```sh
node --check plugin/ui/preview.js
node --check plugin/ui/preview3d/viewer.mjs
node --test plugin/ui/tests/preview.test.mjs
node --test plugin/ui/tests/viewer3d.test.mjs   # 需先在 preview3d 里 npm ci
```

纯逻辑测试覆盖交叉探测映射（多单元/多号/无对应）、符号与封装 SVG
生成（转义、孔槽、多边形焊盘、丝印）、高亮覆盖层、包围盒与视图
数学、3D 对位（旋转序/中心/底面/基板边距/相机 fit）。
浏览器/WebView2 实机效果需宿主接入后验证，本页未做浏览器实测。
