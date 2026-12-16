// 预览前端纯逻辑测试：构造几何 JSON（字段同 converter --preview-geometry /
// PreviewPane.cs DTO），在 node 里跑 SVG 生成与交叉探测映射。
// 运行：node --test plugin/ui/tests/preview.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import { createRequire } from "node:module";

const require = createRequire(import.meta.url);
const P = require("../preview.js");

// 双单元符号 + 封装：引脚 3 在单元 B；焊盘 3 为多层带孔；焊盘 "4,5" 多号；
// 引脚 6 无对应焊盘；焊盘 7 无对应引脚。
const data = {
  Version: 1, Code: "C123456", Unit: "mm", YAxis: "up",
  Symbol: {
    Name: "TEST-IC",
    Units: [
      {
        Pins: [
          { Number: "1", Name: "VCC", X: -7.62, Y: 2.54, EndX: -5.08, EndY: 2.54, Rotation: 180, Length: 2.54, Visible: true, NameVisible: true, NumberVisible: true, Inverted: false, Clock: false },
          { Number: "2", Name: "GND", X: -7.62, Y: -2.54, EndX: -5.08, EndY: -2.54, Rotation: 180, Length: 2.54, Visible: true, NameVisible: true, NumberVisible: true, Inverted: true, Clock: false },
          { Number: "6", Name: "NC<test>", X: 7.62, Y: 0, EndX: 5.08, EndY: 0, Rotation: 0, Length: 2.54, Visible: true, NameVisible: true, NumberVisible: true, Inverted: false, Clock: true }
        ],
        Rectangles: [{ X: -5.08, Y: -5.08, Width: 10.16, Height: 10.16, StrokeWidth: 0.05, Fill: false }],
        Circles: [{ X: 0, Y: 0, Radius: 1.27, StrokeWidth: 0.05, Fill: false }],
        Ellipses: [],
        Polylines: [{ Points: [[-2, -2], [2, -2], [0, 2]], StrokeWidth: 0.05, Fill: true }],
        Arcs: [{ Points: [[-1, 3], [0, 4], [1, 3]], StrokeWidth: 0.05 }],
        Texts: [{ X: 0, Y: 6, Rotation: 0, FontSize: 1.27, Text: "U?", Anchor: "middle", Hidden: false },
                { X: 0, Y: -6, Rotation: 90, FontSize: 1, Text: "hidden", Anchor: "start", Hidden: true }]
      },
      {
        Pins: [
          { Number: "3", Name: "OUT", X: -7.62, Y: 0, EndX: -5.08, EndY: 0, Rotation: 180, Length: 2.54, Visible: true, NameVisible: true, NumberVisible: true, Inverted: false, Clock: false },
          { Number: "4", Name: "IN+", X: 7.62, Y: 1.27, EndX: 5.08, EndY: 1.27, Rotation: 0, Length: 2.54, Visible: true, NameVisible: true, NumberVisible: true, Inverted: false, Clock: false }
        ],
        Rectangles: [{ X: -5.08, Y: -3.81, Width: 10.16, Height: 7.62, StrokeWidth: 0.05, Fill: false }],
        Circles: [], Ellipses: [], Polylines: [], Arcs: [], Texts: []
      }
    ]
  },
  Footprint: {
    Name: "SOT-TEST",
    Pads: [
      { Number: "1", Shape: "RECT", X: -2, Y: 1, Width: 1, Height: 0.6, Rotation: 0, HoleDiameter: 0, HoleLength: 0, SlotAngle: 0, Layer: 1, Plated: true, Points: [] },
      { Number: "2", Shape: "OVAL", X: -2, Y: -1, Width: 1.2, Height: 0.6, Rotation: 90, HoleDiameter: 0, HoleLength: 0, SlotAngle: 0, Layer: 2, Plated: true, Points: [] },
      { Number: "3", Shape: "ELLIPSE", X: 2, Y: 0, Width: 1.4, Height: 1.4, Rotation: 0, HoleDiameter: 0.8, HoleLength: 0, SlotAngle: 0, Layer: 11, Plated: true, Points: [] },
      { Number: "4,5", Shape: "RECT", X: 2, Y: 2, Width: 1, Height: 0.6, Rotation: 0, HoleDiameter: 0.5, HoleLength: 1.1, SlotAngle: 30, Layer: 1, Plated: true, Points: [] },
      { Number: "7", Shape: "POLYGON", X: 0, Y: -2.5, Width: 2, Height: 1, Rotation: 0, HoleDiameter: 0, HoleLength: 0, SlotAngle: 0, Layer: 1, Plated: true, Points: [[-1, -3], [1, -3], [1, -2], [-1, -2]] }
    ],
    Tracks: [
      { Layer: 3, Width: 0.15, Points: [[-3, 2], [3, 2], [3, -3]] },
      { Layer: 1, Width: 0.25, Points: [[-2, 1], [0, 1]] }
    ],
    Circles: [{ X: 0, Y: 0, Radius: 0.5, Width: 0.15, Layer: 3 }],
    Arcs: [{ Layer: 13, Width: 0.1, Points: [[-3, -3], [0, -3.5], [3, -3]] }],
    Rectangles: [{ X: -3, Y: -3, Width: 6, Height: 5, StrokeWidth: 0.15, Layer: 3 }],
    Texts: [{ X: 0, Y: 2.8, Rotation: 0, FontSize: 1, Text: "U1", Anchor: "middle", Kind: "designator", Layer: 3, Visible: true }],
    Holes: [{ X: -3.5, Y: 2.5, Diameter: 1 }],
    Regions: [{ Layer: 1, Points: [[-1, 0.5], [1, 0.5], [1, -0.5], [-1, -0.5]] }]
  },
  Model3d: {
    Name: "TEST", Size: [4, 3, 1], SourceFaceCount: 2, Truncated: false,
    Vertices: [[-2, -1.5, -0.5], [2, -1.5, -0.5], [2, 1.5, 0.5], [-2, 1.5, 0.5]],
    Faces: [[0, 1, 2, 0], [0, 2, 3, -1]],
    Materials: [[0.2, 0.2, 0.2]]
  }
};

test("交叉探测：引脚→焊盘、焊盘→引脚（含多单元、多号、无对应）", () => {
  const index = P.buildPinIndex(data);
  assert.equal(index.pins.length, 5);
  assert.equal(index.pads.length, 5);

  const p1 = P.probePin(index, "1");
  assert.deepEqual(p1.pins.map(p => [p.unit, p.number, p.name]), [[0, "1", "VCC"]]);
  assert.deepEqual(p1.pads.map(p => p.number), ["1"]);

  // 引脚 3 在单元 B（下标 1），焊盘 3 多层带孔
  const p3 = P.probePin(index, "3");
  assert.equal(p3.pins.length, 1);
  assert.equal(p3.pins[0].unit, 1);
  assert.deepEqual(p3.pads.map(p => p.number), ["3"]);

  // 多号焊盘 "4,5"：探 4 命中焊盘，探 "4,5" 同时命中引脚 4
  assert.deepEqual(P.probePin(index, "4").pads.map(p => p.number), ["4,5"]);
  const p45 = P.probePin(index, "4,5");
  assert.deepEqual(p45.pins.map(p => p.number), ["4"]);
  assert.deepEqual(p45.pads.map(p => p.number), ["4,5"]);

  // 无对应焊盘/引脚不报错、返回空
  assert.deepEqual(P.probePin(index, "6").pads, []);
  assert.deepEqual(P.probePin(index, "7").pins, []);
  assert.deepEqual(P.probePin(index, "99"), { pins: [], pads: [] });
  assert.deepEqual(P.probePin(index, ""), { pins: [], pads: [] });

  assert.equal(P.pinInfoText(index, "3"), "引脚 3 · OUT");
  assert.equal(P.pinInfoText(index, "7"), "引脚 7");
  assert.ok(P.pinsMatch("a/b", "B"));
  assert.ok(!P.pinsMatch("1", "10"));
});

test("符号 SVG：本体/引脚/名字号/反相圈/时钟/转义/隐藏文本", () => {
  const svg = P.buildSymbolSvg(data.Symbol.Units[0], 0);
  assert.match(svg, /<rect class="body-border" x="-5\.08" y="-5\.08" width="10\.16" height="10\.16"/);
  // local.54 层序：填充 < 引脚线 < 边框描边 < 引脚文字
  assert.ok(svg.indexOf('class="body-fill"') < svg.indexOf('class="pin-line"'), "填充在引脚下");
  assert.ok(svg.indexOf('class="pin-line"') < svg.indexOf('class="body-border"'), "边框压引脚线");
  assert.ok(svg.indexOf('class="body-border"') < svg.indexOf(">VCC<"), "引脚文字在边框上");
  assert.match(svg, /data-kind="pin" data-unit="0" data-index="0" data-number="1" data-name="VCC"/);
  assert.match(svg, />VCC</);
  assert.match(svg, />1</);
  assert.match(svg, /NC&lt;test&gt;/); // 名字转义，无裸 <
  assert.doesNotMatch(svg, /NC<test>/);
  assert.doesNotMatch(svg, />hidden</);
  assert.match(svg, />U\?</);
  // 反相圈（引脚 2）小圆白填充遮线、时钟三角（引脚 6）折线；
  // 本体不填白（fill="none"，网格透过来），白填充只剩反相圈一处
  assert.equal((svg.match(/fill="#FFFFFF"/g) || []).length, 1);
  assert.match(svg, /<rect[^>]*fill="none" stroke="#880000"/);
  assert.equal((svg.match(/class="pin-hit"/g) || []).length, 3);
  assert.match(svg, /data-hl="symbol"/);
  // 单元 B
  const svgB = P.buildSymbolSvg(data.Symbol.Units[1], 1);
  assert.match(svgB, /data-unit="1" data-index="0" data-number="3"/);
  assert.equal(P.unitLabel(1, 2), "单元 B · 2/2");
});

test("封装 SVG：Workbench 详细重绘（无底板/红蓝金焊盘/紫阻焊/黄丝印/编号）", () => {
  const svg = P.buildFootprintSvg(data.Footprint);
  // 无整幅黑底板 rect：封装直接落在舞台深灰网格上，网格连续可见；
  // #050607 只剩孔与编号描边（见下方孔断言）。
  const view = P.footprintViewBounds(data.Footprint);
  assert.ok(!svg.includes(`width="${view.width.toFixed(4).replace(/0+$/, "").replace(/\.$/, "")}" height=`),
    "不应有按取景范围填色的底板 rect");
  assert.doesNotMatch(svg, /<rect[^>]*fill="#050607"\/>/); // 槽孔 rect 带 rx/transform，不在此列
  assert.match(svg, /fill="#ff2020"/); // 顶层红焊盘
  assert.match(svg, /fill="#2e7dff"/); // 底层蓝焊盘
  assert.match(svg, /fill="#d9b43b"/); // 多层金焊盘
  assert.match(svg, /fill="#7c148f" fill-opacity="0\.55"/); // 紫阻焊晕
  assert.match(svg, /stroke="#00b42a"/); // 绿外框
  assert.match(svg, /stroke="#f5e814"/); // 黄丝印
  assert.match(svg, /fp-body-hatch/); // 本体洋红斜纹
  assert.match(svg, /id="fp-body-hatch" width="0\.25" height="0\.25"/); // local.43 间距加密
  assert.match(svg, /fill="url\(#fp-body-hatch\)" fill-opacity="0\.45" stroke="#ff00ff" stroke-width="0\.08"/); // 本体洋红边框
  assert.match(svg, /fill="#ff00ff"/); // 1 脚洋红圆点
  assert.equal((svg.match(/data-kind="pad"/g) || []).length, 5);
  assert.match(svg, /data-number="4,5"/);
  assert.match(svg, />4,5</); // 焊盘白色编号
  // 焊盘 3 的孔（黑）、焊盘 4,5 的槽孔（rx=孔径/2，带旋转）、安装孔
  assert.match(svg, /<circle cx="2" cy="0" r="0\.4" fill="#050607"/);
  assert.match(svg, /width="1\.1" height="0\.5" rx="0\.25"[^>]*rotate\(-30 /);
  assert.match(svg, /<circle cx="-3\.5" cy="-2\.5" r="0\.5" fill="#050607"/);
  // 多边形焊盘用 Points 世界坐标（Y 翻转）
  assert.match(svg, /M-1 3 L1 3 L1 2 L-1 2 Z/);
  assert.match(svg, />U1</);
  assert.match(svg, /data-hl="footprint"/);
});

test("焊盘形状：OVAL 胶囊/ELLIPSE 椭圆/RECT 矩形/ROUNDRECT 圆角（C660942 回归）", () => {
  // EasyEDA OVAL=stadium（r=min(w,h)/2 真圆弧+直边），不是椭圆；
  // 旧版把 OVAL 画成椭圆，SOIC 长焊盘两头收尖成透镜形。
  const padSvg = (shape, w, h) => P.buildFootprintSvg({
    Name: "T", Tracks: [], Circles: [], Arcs: [], Rectangles: [], Texts: [], Holes: [], Regions: [],
    Pads: [{ Number: "1", Shape: shape, X: 0, Y: 0, Width: w, Height: h, Rotation: 0,
      HoleDiameter: 0, HoleLength: 0, SlotAngle: 0, Layer: 1, Plated: true, Points: [] }]
  });
  const body = svg => svg.match(/class="pad-body" d="([^"]+)"/)[1];
  // 竖胶囊 0.6×1.8：四段 r=0.3 圆弧 + 直边，无椭圆弧 a
  const oval = body(padSvg("OVAL", 0.6, 1.8));
  assert.equal((oval.match(/A0\.3 0\.3 0 0 1/g) || []).length, 4);
  assert.doesNotMatch(oval, /a0\.3 0\.9/);
  assert.match(oval, /V0\.6/); // 直边段（半圆端之间）
  // 横胶囊同样 r=min/2
  assert.equal((body(padSvg("OVAL", 1.8, 0.6)).match(/A0\.3 0\.3/g) || []).length, 4);
  // ELLIPSE 仍是真椭圆弧；CIRCLE 等径
  assert.match(body(padSvg("ELLIPSE", 0.6, 1.8)), /a0\.3 0\.9 0 1 0/);
  assert.match(body(padSvg("CIRCLE", 1, 1)), /a0\.5 0\.5 0 1 0/);
  // RECT 直角、无弧；ROUNDRECT r=min*0.25
  assert.doesNotMatch(body(padSvg("RECT", 1, 0.6)), /[Aa]/);
  assert.equal((body(padSvg("ROUNDRECT", 1, 0.6)).match(/A0\.15 0\.15/g) || []).length, 4);
});

test("高亮覆盖层只含匹配项且按单元过滤", () => {
  const index = P.buildPinIndex(data);
  // 引脚 3 在单元 B：在单元 A 显示时符号侧无高亮，在 B 有
  assert.equal(P.symbolHighlightSvg(index, "3", 0, false), "");
  assert.match(P.symbolHighlightSvg(index, "3", 1, true), /hl-locked/);
  assert.match(P.footprintHighlightSvg(index, "3", false), /hl-hover/);
  assert.equal(P.footprintHighlightSvg(index, "6", false), "");
});

test("包围盒与视图数学：fit/缩放锚点/网格档位", () => {
  const sb = P.symbolBounds(data.Symbol.Units[0]);
  assert.ok(sb.minX <= -7.62 && sb.maxX >= 7.62 && sb.width > 15);
  const fb = P.footprintBounds(data.Footprint);
  assert.ok(fb.minX <= -4 && fb.maxY >= 3);
  assert.ok(P.boardMargin(fb) >= 0.45); // Workbench max(0.45, span*0.14)

  const view = P.fitView(fb, 400, 300);
  assert.equal(view.cx, fb.cx);
  assert.ok(view.scale > 0);
  const vb = P.viewBoxFor(view, 400, 300).split(" ").map(Number);
  assert.ok(Math.abs(vb[2] - 400 / view.scale) < 1e-3);
  assert.ok(Math.abs(vb[3] - 300 / view.scale) < 1e-3);

  // 以光标为中心缩放：光标下世界点不变
  const before = P.screenToWorld(view, 400, 300, 123, 45);
  const zoomed = P.zoomViewAt(view, 400, 300, 123, 45, 2, 0.01, 1e6);
  const after = P.screenToWorld(zoomed, 400, 300, 123, 45);
  assert.ok(Math.abs(before.x - after.x) < 1e-9 && Math.abs(before.y - after.y) < 1e-9);
  assert.equal(zoomed.scale, view.scale * 2);
  // 缩放钳制
  assert.equal(P.zoomViewAt(view, 400, 300, 0, 0, 1e9, 0.01, 50).scale, 50);

  assert.equal(P.gridStepFor(100), 0.5);
  assert.equal(P.gridStepFor(10), 2.54);
  assert.equal(P.gridStepFor(0.1), 50);
});

test("空数据不崩", () => {
  assert.equal(P.buildSymbolSvg(null, 0), "");
  assert.equal(P.buildFootprintSvg(null), "");
  const index = P.buildPinIndex(null);
  assert.deepEqual(P.probePin(index, "1"), { pins: [], pads: [] });
  assert.ok(P.symbolBounds(null).width > 0);
  assert.ok(P.footprintBounds(undefined).height > 0);
});

// 真实样本：converter --preview-geometry 抓取的几何 JSON（去掉 Model3d），
// C7420377=SMBJ6.5CA（TVS 双向符号+SMB 封装），C25803=0603 电阻。
import { readFileSync } from "node:fs";
function loadFixture(code) {
  return JSON.parse(readFileSync(new URL(`./fixtures/${code}.json`, import.meta.url), "utf8"));
}
// SVG 标记里的全部坐标点（path 的 M/L 点、cx/cy、x/y），Y 已翻转为 SVG 向下
function svgPoints(svg) {
  const pts = [];
  for (const m of svg.matchAll(/[ML](-?[\d.]+) (-?[\d.]+)/g)) pts.push([Number(m[1]), Number(m[2])]);
  for (const m of svg.matchAll(/\bcx="(-?[\d.]+)" cy="(-?[\d.]+)"/g)) pts.push([Number(m[1]), Number(m[2])]);
  return pts;
}
function assertPointsInViewBox(svg, viewBox, label) {
  const [vx, vy, vw, vh] = viewBox.split(" ").map(Number);
  const pts = svgPoints(svg);
  assert.ok(pts.length > 0, `${label} 应有坐标点`);
  for (const [x, y] of pts) {
    assert.ok(x >= vx - 0.01 && x <= vx + vw + 0.01 && y >= vy - 0.01 && y <= vy + vh + 0.01,
      `${label} 点 (${x},${y}) 应落在 viewBox ${viewBox} 内`);
  }
}

for (const code of ["C7420377", "C25803"]) {
  test(`真实样本 ${code}：符号/封装 SVG 含可见元素且坐标落在视口内`, () => {
    const sample = loadFixture(code);
    const unit = sample.Symbol.Units[0];
    const symSvg = P.buildSymbolSvg(unit, 0);
    const fpSvg = P.buildFootprintSvg(sample.Footprint);
    // 可见元素：2 个引脚组 + 本体线条/矩形；2 个红焊盘（Workbench 配色，无底板）
    assert.equal((symSvg.match(/data-kind="pin"/g) || []).length, 2);
    assert.match(symSvg, /class="pin-line"[^>]*stroke="#880000"/); // 官方符号红线
    assert.ok(/<path[^>]*stroke="#0000FF"/.test(symSvg) || /<rect[^>]*stroke="#880000"/.test(symSvg),
      "符号图形应有 AD 蓝描边（主体矩形才官方红）");
    assert.match(symSvg, /vector-effect="non-scaling-stroke"/); // 细线保底不发虚
    assert.equal((fpSvg.match(/class="pad-body"/g) || []).length, 2);
    assert.doesNotMatch(fpSvg, /<rect[^>]*fill="#050607"\/>/); // 无整幅黑底板，网格透过来
    assert.match(fpSvg, /fill="#ff2020"/); // 红焊盘带编号
    assert.match(fpSvg, />1</);
    // 340×220 舞台 fit 后，全部坐标点落在 viewBox 内
    const sb = P.symbolBounds(unit), fb = P.footprintBounds(sample.Footprint);
    assertPointsInViewBox(symSvg, P.viewBoxFor(P.fitView(sb, 340, 220), 340, 220), `${code} 符号`);
    assertPointsInViewBox(fpSvg, P.viewBoxFor(P.fitView(fb, 340, 220), 340, 220), `${code} 封装`);
    // 尺寸标注口径（与宿主显示一致）
    if (code === "C7420377") {
      assert.equal(sb.width.toFixed(2), "10.16");
      assert.equal(sb.height.toFixed(2), "3.20");
      assert.equal(fb.width.toFixed(2), "7.18");
      assert.equal(fb.height.toFixed(2), "3.81");
    }
  });
}

test("resize 重 fit 回归：setData 时尺寸为 0/极小，尺寸正常后恢复取景", () => {
  const sample = loadFixture("C7420377");
  const sb = P.symbolBounds(sample.Symbol.Units[0]);
  // 尺寸未就绪：保持无视图，不定死 scale
  assert.equal(P.resizeView(null, false, sb, 0, 0), null);
  // 极小舞台 fit 出极小 scale（旧 bug：之后只 apply，图缩成几个像素）
  const tiny = P.resizeView(null, false, sb, 20, 20);
  assert.ok(tiny.scale < 2);
  // 尺寸正常后未手动调整 → 重 fit，符号占满舞台宽度量级
  const grown = P.resizeView(tiny, false, sb, 340, 220);
  assert.ok(grown.scale > 20, `重 fit 后 scale 应恢复，实际 ${grown.scale}`);
  assert.ok(sb.width * grown.scale > 250);
  // 手动缩放过 → resize 不抢视图
  assert.equal(P.resizeView(grown, true, sb, 800, 600), grown);
  // 兜底 viewBox 含整个包围盒
  const [vx, vy, vw, vh] = P.boundsViewBox(sb).split(" ").map(Number);
  assert.ok(vx <= sb.minX && vy <= -sb.maxY && vx + vw >= sb.maxX && vy + vh >= -sb.minY);
});

test("svg stage visibility toggles the hidden attribute, not the IDL property", async () => {
  // SVGElement has no `hidden` IDL property: `svgEl.hidden=false` only sets
  // a JS expando and the [hidden] attribute (display:none) stays, which made
  // every symbol/footprint preview blank while the grid (a div) showed.
  const { readFileSync } = await import("node:fs");
  const src = readFileSync(new URL("../preview.js", import.meta.url), "utf8");
  // 全部 SVG 元素（舞台 svg + 尺寸标注层）都禁止 .hidden= 写法
  assert.doesNotMatch(src, /(svgEl|fpDims|symbolSvg|fpSvg)\.hidden\s*=/);
  assert.match(src, /svgEl\.removeAttribute\("hidden"\)/);
  assert.match(src, /svgEl\.setAttribute\("hidden"/);
  assert.match(src, /els\.fpDims\.removeAttribute\("hidden"\)/);
  assert.match(src, /els\.fpDims\.setAttribute\("hidden"/);
});

// 官方 SVG（节选自 2026-12-14 lceda.cn /svgs 实测 C7420318 结构）与外观变换
const officialSymbol = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="358.9 323 62.1 34">' +
  '<rect x="358.9" y="323" width="62.1" height="34" fill="#FFFFFF" stroke="none"/>' +
  '<g c_origin="390,340" c_para="pre`D?`name`1N4148W_C7420318`">' +
  '<rect c_shapetype="line" x="380" y="330" width="20" height="20" fill="none" stroke="#880000" stroke-width="1"/>' +
  '<g c_partid="part_pin" c_spicepin="1" c_origin="370,340"><circle cx="370" cy="340" r="2" fill="#4F4F4F"/>' +
  '<path d="M 370 340 h 10" fill="none" stroke="#880000" stroke-width="1"/>' +
  '<text x="383" y="343" fill="#0000FF" display="none">A</text><text x="377" y="339" fill="#0000FF" display="none">1</text></g>' +
  '<g c_partid="part_pin" c_spicepin="2" c_origin="410,340"><circle cx="410" cy="340" r="2" fill="#4F4F4F"/>' +
  '<path d="M 410 340 h -10" fill="none" stroke="#880000" stroke-width="1"/>' +
  '<text x="397" y="343" fill="#0000FF" display="none">2</text><text x="403" y="339" fill="#0000FF" display="none">2</text></g>' +
  "</g></svg>";
const officialData = {
  ...data,
  Official: {
    Symbols: [{ Svg: officialSymbol, ViewBox: [358.9, 323, 62.1, 34], Pins: [
      { Number: "1", Name: "A", X: 370, Y: 340, EndX: 380, EndY: 340 },
      { Number: "2", Name: "2", X: 410, Y: 340, EndX: 400, EndY: 340 }
    ] }],
    Footprint: { Svg: '<svg viewBox="3981.6 2986.6 36.1 27.9"><style>*[layerid="1"]{stroke:#FF0000;fill:#FF0000;}</style><rect x="3981.6" y="2986.6" width="36.1" height="27.9" fill="#000000"/></svg>',
      ViewBox: [3981.6, 2986.6, 36.1, 27.9], Pads: [{ Number: "1", X: 3993.66, Y: 3000.5, Width: 3.46, Height: 3.78 }] }
  }
};
const modern = { Mode: "Modern", Background: "#FFFFFF", BodyFill: "#EBF2FA", BorderColor: "#333333",
  TextColor: "#333333", PinNumberColor: "#666666", AccentColor: "#9B3030", FontFamily: "Arial",
  PinNameSize: 8, PinNumberSize: 7, LabelSize: 9, LineWidth: 1, CornerRadius: 20,
  FillBody: true, RoundedCorners: true, HideDuplicatePinNames: false, ShowComment: false };

test("官方符号：经典外观原图显示（#880000/#0000FF、无白底块）+ 引脚命中与高亮对位", () => {
  const content = P.officialSymbolContent(officialData, 0, { Mode: "Classic" });
  assert.ok(content);
  assert.match(content.markup, /stroke="#880000"/);
  assert.match(content.markup, /fill="#0000FF"/);
  // 官方图自带的整幅白底 rect 必须去掉：符号落在连续网格上，
  // 不再是周围纯白、外侧才有网格。
  assert.doesNotMatch(content.markup, /fill="#FFFFFF"/);
  assert.doesNotMatch(content.markup, /<rect x="358\.9" y="323" width="62\.1" height="34"/);
  assert.equal((content.markup.match(/data-kind="pin"/g) || []).length, 2);
  // 引脚名/号按 Workbench 原样尊重 display（local.34）：源图
  // display="none" 的 A/1/2 原地保留隐藏，不抽层、不补字号。
  for (const label of ["A", "1", "2"]) {
    assert.match(content.markup, new RegExp('display="none"[^>]*>' + label + "<"), label + " 源图隐藏须保留");
  }
  assert.doesNotMatch(content.markup, /class="pin-text-top"/);
  // local.54 官方图边框描边副本在引脚组之后（压引脚线）
  assert.ok(content.markup.indexOf('class="body-border-top"') > content.markup.indexOf('c_partid="part_pin"'),
    "官方边框描边在引脚上层");
  assert.match(content.markup, /class="body-border-top"><rect[^>]*fill="none"[^>]*stroke="#880000"/);
  assert.doesNotMatch(content.markup, /font-size="4"[^>]*>A</);
  assert.deepEqual(content.viewBox, [358.9, 323, 62.1, 34]);
  // 舞台 bounds（Y 向上）换算回 viewBox 不偏移
  const vb = P.viewBoxFor({ cx: content.bounds.cx, cy: content.bounds.cy, scale: 10 }, 621, 340);
  assert.equal(vb, "358.9 323 62.1 34");
  assert.match(P.officialHighlightSvg(content.pins, "1", false), /x1="370" y1="340" x2="380"/);
  // 官方封装数据含 #FF0000 顶铜层色与黑底（同源校验）
  assert.match(officialData.Official.Footprint.Svg, /#FF0000/);
  assert.match(officialData.Official.Footprint.Svg, /fill="#000000"/);
  // 无官方数据/主动内容 → 回退（null）
  assert.equal(P.officialSymbolContent(data, 0, null), null);
  const evil = { Official: { Symbols: [{ Svg: officialSymbol.replace("</svg>", "<script>x</script></svg>"), Pins: [] }] } };
  assert.equal(P.officialSymbolContent(evil, 0, null), null);
  assert.equal(P.isSafeOfficialSvg(officialSymbol.replace("<rect", '<rect onload="x"')), false);
});

test("外观变换：现代/自定义改边框/填充/线宽/字体/位号，经典原样", () => {
  assert.equal(P.applyAppearanceToOfficialSvg(officialSymbol, { Mode: "Classic" }), officialSymbol);
  assert.equal(P.applyAppearanceToOfficialSvg(officialSymbol, null), officialSymbol);
  const out = P.applyAppearanceToOfficialSvg(officialSymbol, modern);
  assert.doesNotMatch(out, /fill="#FFFFFF"/); // 整幅背景去掉，不换色填回
  assert.match(out, /stroke="#333333" stroke-width="1\.7"/); // 引脚色 + 中线宽 ×1.7
  assert.doesNotMatch(out, /#880000/);
  // local.56 二极管图形走图形类颜色（默认 AD 蓝），主体填充不套到图形
  assert.match(out, /<rect[^>]*fill="none" stroke="#0000FF" stroke-width="1\.7"/);
  assert.doesNotMatch(out, /fill="#EBF2FA"/);
  assert.match(out, /font-family="Arial" font-size="4.4"/); // 引脚名字体字号
  assert.match(out, />D\?</); // 位号文字
  assert.doesNotMatch(out, />1N4148W_C7420318</); // ShowComment 关
  const custom = { ...modern, Mode: "Custom", BorderColor: "#123456", LineWidth: 2,
    HideDuplicatePinNames: true, ShowComment: true, FillBody: false };
  const out2 = P.applyAppearanceToOfficialSvg(officialSymbol, custom);
  assert.match(out2, /stroke="#123456" stroke-width="2\.5"/); // 引脚继承旧共用色，粗线 ×2.5
  assert.match(out2, /<rect[^>]*stroke="#0000FF" stroke-width="2\.5"/); // 主体边框色不换图形
  assert.match(out2, />1N4148W_C7420318</); // 型号显示
  // 引脚 2 名与号同为 "2" 且源图均 display="none"：外观变换原样
  // 尊重 display（local.34），两处都保留隐藏，不再去掉 display。
  assert.equal((out2.match(/display="none"[^>]*>2</g) || []).length, 2);
  assert.equal((out.match(/display="none"[^>]*>[A12]</g) || []).length, 4); // 现代外观同样不揭开
  // HideDuplicatePinNames 仍生效：源图可见的重复名被隐藏、号保留；
  // 关闭该项时名号都可见。
  const dupSvg = '<svg viewBox="0 0 100 60"><g c_partid="part_pin" c_spicepin="2">' +
    '<text x="1" y="2">2</text><text x="3" y="2">2</text></g></svg>';
  const dupOut = P.applyAppearanceToOfficialSvg(dupSvg, custom);
  assert.equal((dupOut.match(/display="none"[^>]*>2</g) || []).length, 1);
  assert.doesNotMatch(P.applyAppearanceToOfficialSvg(dupSvg, modern), /display="none"/);
  // 几何回退同样套外观；经典回退用官方配色
  const geoModern = P.buildSymbolSvg(data.Symbol.Units[0], 0, modern);
  assert.match(geoModern, /stroke="#333333"/);
  assert.match(geoModern, /fill="#EBF2FA"/);
  const geoClassic = P.buildSymbolSvg(data.Symbol.Units[0], 0, { Mode: "Classic" });
  assert.match(geoClassic, /stroke="#880000"/);
  assert.match(geoClassic, /fill="#0000FF"/);
  // local.53 边框与引脚分开：官方图引脚组内描边走 PinColor、
  // 主体边框走 BorderColor；几何回退引脚线走 PinColor；
  // 旧设置无 PinColor 时引脚继承旧共用色（迁移不丢）。
  const split = { ...modern, Mode: "Custom", BorderColor: "#112233", PinColor: "#445566" };
  const splitOut = P.applyAppearanceToOfficialSvg(officialSymbol, split);
  assert.doesNotMatch(splitOut, /stroke="#112233"/); // 二极管无主体，主体边框色不出现
  assert.match(splitOut, /stroke="#445566"/);
  assert.match(splitOut, /<rect[^>]*stroke="#0000FF"/); // 图形默认 AD 蓝
  // local.56 图形类单独自定义：图形边框/填充与主体分开
  const graphic = { ...split, GraphicBorderColor: "#00AA00", GraphicFillColor: "#AA00AA" };
  assert.match(P.applyAppearanceToOfficialSvg(officialSymbol, graphic),
    /<rect[^>]*stroke="#00AA00"/);
  const geoGraphic = P.buildSymbolSvg(
    { Prefix: "D?", Rectangles: [{ X: -1, Y: -1, Width: 2, Height: 2, StrokeWidth: 0.05, Fill: false }],
      Polylines: [{ Points: [[0, 1], [1, 0], [0, -1], [0, 1]], StrokeWidth: 0.05, Fill: true }],
      Pins: [], Circles: [], Ellipses: [], Arcs: [], Texts: [] }, 0, graphic);
  assert.match(geoGraphic, /<rect class="body-border"[^>]*fill="none" stroke="#00AA00"/);
  assert.match(geoGraphic, /<path[^>]*fill="#AA00AA" stroke="#00AA00"/);
  const geoChip = P.buildSymbolSvg(
    { Prefix: "U?", Rectangles: [{ X: -2, Y: -2, Width: 4, Height: 4, StrokeWidth: 0.05, Fill: false }],
      Polylines: [], Pins: [], Circles: [], Ellipses: [], Arcs: [], Texts: [] }, 0, graphic);
  assert.match(geoChip, /<rect class="body-fill"[^>]*fill="#EBF2FA"/); // 芯片主体填充走主体色
  assert.match(geoChip, /<rect class="body-border"[^>]*stroke="#112233"/); // 芯片主体边框走主体色
  const geoSplit = P.buildSymbolSvg(data.Symbol.Units[0], 0, split);
  assert.match(geoSplit, /class="pin-line"[^>]*stroke="#445566"/);
  assert.match(geoSplit, /<rect[^>]*stroke="#112233"/);
  const legacy = { ...modern, Mode: "Custom", BorderColor: "#123456" };
  delete legacy.PinColor;
  assert.match(P.buildSymbolSvg(data.Symbol.Units[0], 0, legacy),
    /class="pin-line"[^>]*stroke="#123456"/);
  // 经典几何回退本体透明，网格透过本体连续可见（不填白块）
  assert.match(geoClassic, /<rect class="body-border" x="-5\.08" y="-5\.08" width="10\.16" height="10\.16" fill="none"/);
});

test("主题派生：背景色+强调色 → 全部语义变量，深浅自动适配", () => {
  const dark = P.deriveTheme("#1b1d21", "#4c9aff");
  assert.equal(dark["background"], "#1b1d21");
  assert.equal(dark["accent"], "#4c9aff");
  // 深色主题面板比背景亮、文字接近白
  assert.ok(P.relativeLuminance(P.hexToRgb(dark["surface"])) > P.relativeLuminance(P.hexToRgb(dark["background"])));
  assert.ok(P.contrastRatio(P.hexToRgb(dark["text-primary"]), P.hexToRgb(dark["background"])) > 7);
  assert.ok(P.contrastRatio(P.hexToRgb(dark["accent"]), P.hexToRgb(dark["background"])) >= 3);

  const light = P.deriveTheme("#f4f4f1", "#b08d4f");
  // 浅色主题面板比背景亮一档（#FAFAF8 > #F4F4F1）、文字接近黑
  assert.ok(P.relativeLuminance(P.hexToRgb(light["surface"])) > P.relativeLuminance(P.hexToRgb(light["background"])));
  assert.ok(P.contrastRatio(P.hexToRgb(light["text-primary"]), P.hexToRgb(light["background"])) > 7);

  // 非法输入回落默认预设，不抛异常；默认与宿主新默认一致
  // （背景 #1E1E20、淡香槟黄强调 #E6D29B）。
  assert.deepEqual(P.THEME_PRESETS["Graphite"], { background: "#1e1e20", accent: "#e6d29b" });
  assert.deepEqual(P.deriveTheme("nope", "#fff"), P.deriveTheme("#1e1e20", "#e6d29b"));
  const def = P.deriveTheme();
  assert.equal(def["background"], "#1e1e20");
  assert.equal(def["accent"], "#e6d29b");
  assert.equal(def["surface"], "#242426");
  assert.equal(def["border"], "#333335");
  assert.equal(def["row-line"], "#2a2a2c");
  assert.equal(def["text-primary"], "#ecece8");
  assert.equal(def["accent-selected"], "#2c2c2e");
  assert.equal(def["primary"], "#e6d29b");
  assert.equal(def["on-primary"], "#1e1e20");

  // 五个内置预设齐全、都能派生、强调色去蓝（淡黄或黑白灰，蓝通道最低）
  for (const name of ["Graphite", "Midnight", "Warm Dark", "OLED Black", "Light"]) {
    const preset = P.THEME_PRESETS[name];
    assert.ok(preset, name);
    const ac = P.hexToRgb(preset.accent);
    assert.ok(ac.b - ac.r <= 2,
      `${name} 强调色不应偏蓝，实际 ${preset.accent}`);
    const theme = P.deriveTheme(preset.background, preset.accent);
    assert.equal(Object.keys(theme).length, 14); // 含 row-line/primary/on-primary
  }
});

test("主题派生：强调色与背景过近时推离，保证选中态可辨", () => {
  const same = P.deriveTheme("#1b1d21", "#1e2024");
  assert.ok(P.contrastRatio(P.hexToRgb(same["accent"]), P.hexToRgb(same["background"])) >= 3);
});

test("尺寸标注层：外形宽高、焊盘尺寸、间距，缩放时字号恒定", () => {
  const fp = data.Footprint;
  const svg = P.buildDimensionSvg(fp, 120);
  assert.match(svg, /class="dim-line"/);
  assert.match(svg, /class="dim-arrow"/);
  const bounds = P.footprintBounds(fp);
  assert.match(svg, new RegExp(bounds.width.toFixed(2) + " mm"));
  assert.match(svg, new RegExp(bounds.height.toFixed(2) + " mm"));
  // 字号按 1/pxPerMm 换算：120px/mm 时 10px = 0.0833mm
  assert.match(svg, /font-size="0\.0833"/);
  const zoomed = P.buildDimensionSvg(fp, 240);
  assert.match(zoomed, /font-size="0\.0417"/); // 放大一倍，字号世界值减半 → 屏幕仍 10px
  // 焊盘尺寸按旋转换算：焊盘 2 是 1.2×0.6 旋转 90°，显示为 0.60×1.20
  assert.match(svg, /0\.60×1\.20/);
  // 1-2 脚间距
  assert.match(svg, /间距 /);
  // 无封装返回空
  assert.equal(P.buildDimensionSvg(null, 100), "");
});

test("符号预览隐藏位号与型号：几何回退与官方原图都生效", () => {
  const unit = data.Symbol.Units[0];
  assert.match(P.buildSymbolSvg(unit, 0, null), />U\?</);          // 默认画
  const hidden = P.buildSymbolSvg(unit, 0, null, { hideLabels: true });
  assert.doesNotMatch(hidden, />U\?</);                            // 隐藏后不画
  assert.match(hidden, />VCC</);                                    // 引脚名保留
  assert.match(hidden, />1</);                                      // 引脚号保留

  // 官方原图：引脚组外的 text 整组隐藏，引脚组内的保留
  const official = `<svg viewBox="0 0 10 10"><text x="1" y="1">D?</text>` +
    `<g c_partid="part_pin" c_spicepin="1"><text x="2" y="2">VCC</text><text x="3" y="3">1</text></g></svg>`;
  const out = P.hideOfficialLabels(official);
  assert.match(out, /<text[^>]*display="none"[^>]*>D\?</);
  assert.match(out, />VCC</);
  assert.match(out, />1</);

  // 隐藏标签后包围盒不再为文字留白
  const withLabels = P.symbolBounds(unit);
  const without = P.symbolBounds(unit, { hideLabels: true });
  assert.ok(without.height <= withLabels.height);
});

test("local.34 引脚文字尊重 display：隐藏不显示、可见置顶，三外观同口径", () => {
  // 按 Workbench 原样：源图 display="none" 即隐藏（不揭开、不补
  // 字号、不抽层）；本就可见的才抽到顶层 pin-text-top 保 z 序。
  // 混合夹具：VIN/VOUT/EN 可见，号 1/2/3 与名 GND 源图隐藏。
  // 实际预览恒 hideLabels:true，三种外观（自定义/经典/现代）同口径；
  // 顺序仍先 hideOfficialLabels 后 lift（local.27），位号隐藏不误杀引脚字。
  const svg = '<svg viewBox="0 0 100 60">' +
    '<rect x="30" y="10" width="40" height="40" fill="#FFFF00"/>' +
    '<g c_partid="part_pin"><text x="35" y="20">VIN</text>' +
    '<text x="32" y="20" display="none">1</text></g>' +
    '<g c_partid="part_pin"><text x="60" y="20">VOUT</text>' +
    '<text x="67" y="20" display="none">2</text></g>' +
    '<g c_partid="part_pin"><text x="35" y="40" display="none">GND</text>' +
    '<text x="32" y="40" display="none">3</text></g>' +
    '<g c_partid="part_pin"><text x="60" y="40">EN</text>' +
    '<text x="67" y="40">4</text></g>' +
    '<text x="30" y="8">U?</text></svg>';
  const pinData = { Official: { Symbols: [{ Svg: svg, Pins: [
    { Number: "1", Name: "VIN", X: 0, Y: 20, EndX: 30, EndY: 20 },
    { Number: "2", Name: "VOUT", X: 100, Y: 20, EndX: 70, EndY: 20 },
    { Number: "3", Name: "GND", X: 0, Y: 40, EndX: 30, EndY: 40 },
    { Number: "4", Name: "EN", X: 100, Y: 40, EndX: 70, EndY: 40 } ] }] } };
  for (const appearance of [{ ...modern, Mode: "Custom" }, { Mode: "Classic" }, modern]) {
    const content = P.officialSymbolContent(pinData, 0, appearance, { hideLabels: true });
    assert.ok(content, appearance.Mode);
    for (const label of ["VIN", "VOUT", "EN", "4"]) {
      assert.match(content.markup, new RegExp(">" + label + "<"), label + " 可见 " + appearance.Mode);
      assert.doesNotMatch(content.markup,
        new RegExp('display="none"[^>]*>' + label + "<"), label + " 不得被误杀 " + appearance.Mode);
    }
    for (const label of ["1", "2", "3", "GND"]) {
      assert.match(content.markup,
        new RegExp('display="none"[^>]*>' + label + "<"), label + " 源图隐藏须保留 " + appearance.Mode);
    }
    // 位号仍隐藏（hideLabels 本意不变）
    assert.match(content.markup, /display="none"[^>]*>U\?/);
    // 可见引脚文字层置顶，不被本体盖住；隐藏文字不在顶层
    const top = content.markup.slice(content.markup.indexOf('class="pin-text-top"'));
    assert.ok(content.markup.indexOf('class="pin-text-top"') > content.markup.indexOf("<rect"));
    assert.match(top, />VIN</); assert.match(top, />VOUT</);
    assert.doesNotMatch(top, />(1|2|3|GND)</);
  }
  // 直接测 showOfficialPinText：隐藏原地不动（原文保留、无字号），
  // 可见抽层并补字号（名 4 / 号 3.5）。
  const lifted = P.showOfficialPinText(svg);
  assert.match(lifted, /<text x="32" y="20" display="none">1<\/text>/);
  assert.doesNotMatch(lifted, /font-size="[^"]*"[^>]*>(1|2|3|GND)</);
  assert.match(lifted, /font-size="4"[^>]*>VIN</);
  assert.match(lifted, /font-size="3\.5"[^>]*>4</);
  // 双保险：已抽出的 pin-text-top 层再过 hideOfficialLabels 也不误杀，
  // 源图隐藏的仍隐藏。
  const rehidden = P.hideOfficialLabels(lifted);
  assert.doesNotMatch(rehidden, /display="none"[^>]*>(VIN|VOUT|EN|4)</);
  assert.match(rehidden, /display="none"[^>]*>1</);
});

test("padExtent：旋转 90°/270° 时宽高互换", () => {
  assert.deepEqual(P.padExtent({ Width: 0.6, Height: 1.0, Rotation: 0 }), { w: 0.6, h: 1.0 });
  assert.deepEqual(P.padExtent({ Width: 0.6, Height: 1.0, Rotation: 90 }), { w: 1.0, h: 0.6 });
  assert.deepEqual(P.padExtent({ Width: 0.6, Height: 1.0, Rotation: 270 }), { w: 1.0, h: 0.6 });
  assert.deepEqual(P.padExtent({ Width: 0.6, Height: 1.0, Rotation: 180 }), { w: 0.6, h: 1.0 });
});

test("stripOfficialBackground：只删与 viewBox 等大的整幅背景 rect", () => {
  const svg = '<svg viewBox="10 20 100 50">' +
    '<rect x="10" y="20" width="100" height="50" fill="#FFFFFF" stroke="none"/>' +
    '<rect x="30" y="30" width="40" height="20" fill="none" stroke="#880000"/>' +
    '<rect x="10" y="20" width="99" height="50" fill="#FFFFFF"/></svg>';
  const out = P.stripOfficialBackground(svg);
  assert.doesNotMatch(out, /width="100" height="50"/); // 整幅背景删掉
  assert.match(out, /<rect x="30" y="30" width="40" height="20"/); // 本体保留
  assert.match(out, /width="99"/); // 非整幅 rect 不误删
  // 无 viewBox / 空输入原样返回，不抛异常
  assert.equal(P.stripOfficialBackground("<svg></svg>"), "<svg></svg>");
  assert.equal(P.stripOfficialBackground(""), "");
});

test("预览 chrome 静态断言：网格连续铺满、深灰去蓝、字号三档、圆角 4px", async () => {
  const { readFileSync } = await import("node:fs");
  const css = readFileSync(new URL("../preview.css", import.meta.url), "utf8");
  const html = readFileSync(new URL("../index.html", import.meta.url), "utf8");
  const js = readFileSync(new URL("../preview.js", import.meta.url), "utf8");

  // 石墨定版：背景 #1E1E20、淡香槟黄 #E6D29B，无旧蓝强调/浅灰 3D 底
  assert.match(css, /--background:\s*#1e1e20/);
  assert.match(css, /--accent:\s*#e6d29b/);
  assert.match(js, /"Graphite": \{ background: "#1e1e20", accent: "#e6d29b" \}/);
  // 中间分隔 8px 凹槽
  assert.match(css, /grid-template-columns: minmax\(0, var\(--split, 50%\)\) 8px/);
  assert.doesNotMatch(css, /#4c9aff|#f0f3f7/i);
  assert.doesNotMatch(js, /#4c9aff/i);

  // 网格纸铺满整格：舞台底色走网格纸变量、SVG 透明、网格层 inset 0；
  // 3D 格底色与深灰面板同族，不再浅灰。
  assert.match(css, /\.cad-image \{ background: var\(--drawing-symbol\); \}/);
  assert.match(css, /\.cad-image\.board-image \{ background: var\(--drawing-board\); \}/);
  assert.match(css, /--drawing-symbol:\s*#ffffff/); // 符号白底（local.34 恢复 Workbench 原样）
  assert.match(css, /--drawing-board:\s*#050607/); // 封装近黑底（local.34 恢复 Workbench 原样）
  assert.match(css, /\.cad-svg \{[^}]*background: transparent/);
  assert.match(css, /\.cad-grid-layer \{[^}]*inset: 0/);
  assert.match(css, /#cad-model \{ background: var\(--drawing-model\); \}/);
  assert.match(css, /--drawing-model:\s*#242426/);
  // 网格线中性灰，不带蓝灰
  assert.doesNotMatch(css, /rgba\(30, 41, 59/);
  // 舞台不再内联填白（符号周围纯白块的来源之一）
  assert.doesNotMatch(js, /symbolStage\.style\.background/);
  // 3D 底色经 options.background 传给 viewer，跟随主题
  assert.match(js, /background: currentTheme\.background/);

  // 网格层初始可见（空状态也是网格纸），标注签不再分深浅两套
  assert.match(html, /id="cad-symbol-grid" class="cad-grid-layer cad-grid-light" aria-hidden="true"><\/div>/);
  assert.match(html, /id="cad-footprint-grid" class="cad-grid-layer cad-grid-dark" aria-hidden="true"><\/div>/);
  assert.doesNotMatch(html, /cad-2d-hint-dark/);
  assert.doesNotMatch(css, /cad-2d-hint-dark/);

  // 字号只留 12/11/10 三档，无半档；圆角只留 4px（spinner 50% 除外）
  assert.doesNotMatch(css, /11\.5px|10\.5px|9\.5px/);
  assert.match(css, /\.cad-heading strong \{ font-size: 12px/);
  assert.match(css, /font: 11px\/1\.4/);
  assert.match(css, /\.cad-2d-hint, \.cad-2d-metrics, #cad-model-status \{[^}]*font-size: 10px/);
  assert.doesNotMatch(css, /border-radius: [123]px/);
  assert.match(css, /\.cad-image, #cad-model \{[^}]*border-radius: 4px/);
});

test("主题：石墨定版预设与选中底派生（local.13）", () => {
  assert.equal(P.THEME_PRESETS.Graphite.accent, "#e6d29b");
  assert.equal(P.THEME_PRESETS.Light.accent, "#b08d4f");
  const theme = P.deriveTheme("#1e1e20", "#e6d29b");
  assert.equal(theme.accent, "#e6d29b");
  // 选中底中性石墨 #2C2C2E，靠强调线识别
  assert.equal(theme["accent-selected"], "#2c2c2e");
  // 主按钮 = 强调色（local.14）
  assert.equal(theme["primary"], "#e6d29b");
  assert.equal(theme["on-primary"], "#1e1e20");
  const alt = P.deriveTheme("#1e1e20", "#7fb069");
  assert.equal(alt["primary"], "#7fb069");
  const light = P.deriveTheme("#f4f4f1", "#b08d4f");
  assert.equal(light["primary"], "#b08d4f");
});

test("local.17：分隔条只留抓手点、多单元箭头带 tooltip", async () => {
  const { readFile } = await import("node:fs/promises");
  const css = await readFile(new URL("../preview.css", import.meta.url), "utf8");
  const html = await readFile(new URL("../index.html", import.meta.url), "utf8");
  const js = await readFile(new URL("../preview.js", import.meta.url), "utf8");
  // 分隔条无细线（不再 inset 脊线），抓手点悬停变大变强调色
  assert.doesNotMatch(css, /\.cad-splitter::after \{\s*\/\* 2px 脊线/);
  assert.match(css, /\.cad-splitter::after \{[^}]*radial-gradient\(circle, var\(--text-tertiary\)/);
  // local.34：hot 点径/间距与宿主小抓手同步 4.5/11，中点 7px 圆晕
  assert.match(css, /\.cad-splitter:hover::after,[^}]*radial-gradient\(circle, var\(--accent\) 2\.25px/);
  assert.match(css, /\.cad-splitter:hover::after,[^}]*background-size: 4\.5px 11px/);
  assert.match(css, /\.cad-splitter::before \{[^}]*width: 7px; height: 7px;[^}]*background: var\(--surface-hover\)/);
  assert.match(css, /\.cad-splitter:hover::before,[^}]*color-mix\(in srgb, var\(--accent\)/);
  // 多单元切换：SVG 箭头 + tooltip，单单元隐藏逻辑保留
  assert.match(html, /id="cad-symbol-prev"[^>]*title="上一个单元"/);
  assert.match(html, /id="cad-symbol-next"[^>]*title="下一个单元"/);
  assert.match(html, /多单元器件：切换查看各单元符号/);
  assert.match(js, /els\.unitNav\.hidden = count <= 1/);
  assert.match(js, /多单元器件（共 " \+ count \+ " 个单元）/);
});
