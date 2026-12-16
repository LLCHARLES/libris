/* LibrarySearch 元件预览前端（只含预览区；列表与中文商品介绍在宿主 WinForms）。
 *
 * 布局与交互抄 LCSC Workbench（ufuksimsek/lcsc-workbench，MIT）
 * panel/ui 的 #cad-preview：左原理图 SVG、右 PCB SVG 并排，PCB 格点击/
 * 3D 钮同格切 Three.js 3D（再点空白回 2D），滚轮缩放、拖动平移、双击
 * 复位，引脚↔焊盘 hover/点击锁定双向交叉探测（含 3D 焊盘），多单元切换。
 *
 * 数据路线与 Workbench 同源：符号显示 lceda.cn 官方 SVG 原图
 * （converter Official.Symbols，经典外观默认；现代/自定义外观对原图
 * 做样式变换），PCB 2D 复刻 Workbench 的详细重绘（多层色）；
 * 两格图面都直接落在连续网格纸上：官方图自带的整幅背景 rect 与
 * 封装重绘的整幅底板 rect 一律去掉，网格由舞台层铺满整格，
 * 不再出现符号周围纯白、封装所在纯黑的矩形块。
 * 官方图不可用时回退 converter --preview-geometry 几何自绘。
 * 宿主 C# 喂 JSON（window.LibrarySearchPreview.setData(jsonString)，
 * 字段见 plugin/src/PreviewPane.cs DTO，几何单位 mm、Y 向上）。
 * 纯逻辑（SVG 生成、交叉探测映射、视图数学）在文件前半，可在 node 里测
 * （tests/preview.test.mjs）；DOM  wiring 在后半，浏览器外不执行。
 */
(function (global) {
  "use strict";

  /* ---------------- 纯逻辑：工具 ---------------- */

  function esc(value) {
    return String(value == null ? "" : value)
      .replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;").replace(/'/g, "&#39;");
  }
  function num(value, fallback) {
    var n = Number(value);
    return Number.isFinite(n) ? n : (fallback || 0);
  }
  function fmt(value) {
    var n = Math.round(num(value) * 10000) / 10000;
    return String(n === 0 ? 0 : n);
  }
  function arr(value) { return Array.isArray(value) ? value : []; }
  // 世界坐标（mm，Y 向上）→ SVG 坐标（Y 向下）
  function sy(y) { return -num(y); }

  /* 引脚号匹配：同 Workbench viewer.mjs/panel.js 的 pinTokens/pinsMatch，
     支持 "1,2"、"A/B" 这类多焊盘同号写法。 */
  function pinTokens(value) {
    return String(value || "").toUpperCase().split(/[,/\s]+/).filter(Boolean);
  }
  function pinsMatch(a, b) {
    var sa = String(a || "").trim().toUpperCase();
    var sb = String(b || "").trim().toUpperCase();
    if (!sa || !sb) return false;
    if (sa === sb) return true;
    var ta = pinTokens(sa), tb = pinTokens(sb);
    return ta.some(function (x) { return tb.indexOf(x) >= 0; });
  }

  /* 交叉探测索引：token → {pins:[{unit,index,number,name}], pads:[{index,number}]} */
  function buildPinIndex(data) {
    var pins = [], pads = [], byToken = new Map();
    var units = data && data.Symbol ? arr(data.Symbol.Units) : [];
    units.forEach(function (unit, unitIndex) {
      arr(unit && unit.Pins).forEach(function (pin, pinIndex) {
        if (!pin || pin.Number == null || String(pin.Number) === "") return;
        var entry = {
          unit: unitIndex, index: pinIndex,
          number: String(pin.Number), name: pin.Name ? String(pin.Name) : "",
          pin: pin
        };
        pins.push(entry);
        pinTokens(entry.number).forEach(function (token) {
          if (!byToken.has(token)) byToken.set(token, { pins: [], pads: [] });
          byToken.get(token).pins.push(entry);
        });
      });
    });
    var fp = data && data.Footprint ? data.Footprint : null;
    arr(fp && fp.Pads).forEach(function (pad, padIndex) {
      if (!pad || pad.Number == null || String(pad.Number) === "") return;
      var entry = { index: padIndex, number: String(pad.Number), pad: pad };
      pads.push(entry);
      pinTokens(entry.number).forEach(function (token) {
        if (!byToken.has(token)) byToken.set(token, { pins: [], pads: [] });
        byToken.get(token).pads.push(entry);
      });
    });
    return { pins: pins, pads: pads, byToken: byToken };
  }

  /* 给定引脚/焊盘号，返回全部对应引脚（含所在单元）与焊盘。 */
  function probePin(index, number) {
    var pins = [], pads = [], seenPin = new Set(), seenPad = new Set();
    pinTokens(number).forEach(function (token) {
      var hit = index && index.byToken.get(token);
      if (!hit) return;
      hit.pins.forEach(function (p) {
        var key = p.unit + ":" + p.index;
        if (!seenPin.has(key)) { seenPin.add(key); pins.push(p); }
      });
      hit.pads.forEach(function (p) {
        if (!seenPad.has(p.index)) { seenPad.add(p.index); pads.push(p); }
      });
    });
    return { pins: pins, pads: pads };
  }

  function pinInfoText(index, number) {
    var hit = probePin(index, number);
    var name = "";
    for (var i = 0; i < hit.pins.length; i++) {
      if (hit.pins[i].name) { name = hit.pins[i].name; break; }
    }
    return "引脚 " + String(number) + (name ? " · " + name : "");
  }

  /* ---------------- 纯逻辑：包围盒 ---------------- */

  function emptyBounds() { return { minX: Infinity, minY: Infinity, maxX: -Infinity, maxY: -Infinity }; }
  function grow(b, x, y) {
    if (!Number.isFinite(x) || !Number.isFinite(y)) return;
    if (x < b.minX) b.minX = x;
    if (y < b.minY) b.minY = y;
    if (x > b.maxX) b.maxX = x;
    if (y > b.maxY) b.maxY = y;
  }
  function growPoints(b, points) {
    arr(points).forEach(function (p) { if (p && p.length >= 2) grow(b, num(p[0]), num(p[1])); });
  }
  function finishBounds(b) {
    if (!Number.isFinite(b.minX)) return { minX: -5, minY: -5, maxX: 5, maxY: 5, width: 10, height: 10, cx: 0, cy: 0 };
    b.width = Math.max(0.1, b.maxX - b.minX);
    b.height = Math.max(0.1, b.maxY - b.minY);
    b.cx = (b.minX + b.maxX) / 2;
    b.cy = (b.minY + b.maxY) / 2;
    return b;
  }

  function symbolBounds(unit, options) {
    var b = emptyBounds();
    if (!unit) return finishBounds(b);
    var hideLabels = !!(options && options.hideLabels);
    arr(unit.Pins).forEach(function (pin) {
      grow(b, num(pin.X), num(pin.Y)); grow(b, num(pin.EndX), num(pin.EndY));
      // 引脚名在本体侧内侧，号在茎侧面；各留约 1.6mm 给文字
      grow(b, num(pin.EndX) - 1.6, num(pin.EndY) - 1.6);
      grow(b, num(pin.EndX) + 1.6, num(pin.EndY) + 1.6);
    });
    arr(unit.Rectangles).forEach(function (r) {
      grow(b, num(r.X), num(r.Y)); grow(b, num(r.X) + num(r.Width), num(r.Y) + num(r.Height));
    });
    arr(unit.Circles).forEach(function (c) {
      grow(b, num(c.X) - num(c.Radius), num(c.Y) - num(c.Radius));
      grow(b, num(c.X) + num(c.Radius), num(c.Y) + num(c.Radius));
    });
    arr(unit.Ellipses).forEach(function (e) {
      grow(b, num(e.X) - num(e.RadiusX), num(e.Y) - num(e.RadiusY));
      grow(b, num(e.X) + num(e.RadiusX), num(e.Y) + num(e.RadiusY));
    });
    arr(unit.Polylines).concat(arr(unit.Arcs)).forEach(function (line) { growPoints(b, line && line.Points); });
    // 隐藏位号/型号时不给文字留白，符号才能居中撑满预览区
    if (!hideLabels) arr(unit.Texts).forEach(function (t) { if (t && !t.Hidden) grow(b, num(t.X), num(t.Y)); });
    return finishBounds(b);
  }

  function footprintBounds(fp) {
    var b = emptyBounds();
    if (!fp) return finishBounds(b);
    arr(fp.Pads).forEach(function (pad) {
      var r = Math.hypot(num(pad.Width), num(pad.Height)) / 2;
      grow(b, num(pad.X) - r, num(pad.Y) - r);
      grow(b, num(pad.X) + r, num(pad.Y) + r);
      growPoints(b, pad.Points);
    });
    arr(fp.Tracks).concat(arr(fp.Arcs)).concat(arr(fp.Regions))
      .forEach(function (line) { growPoints(b, line && line.Points); });
    arr(fp.Circles).forEach(function (c) {
      grow(b, num(c.X) - num(c.Radius), num(c.Y) - num(c.Radius));
      grow(b, num(c.X) + num(c.Radius), num(c.Y) + num(c.Radius));
    });
    arr(fp.Rectangles).forEach(function (r) {
      grow(b, num(r.X), num(r.Y)); grow(b, num(r.X) + num(r.Width), num(r.Y) + num(r.Height));
    });
    arr(fp.Holes).forEach(function (h) {
      grow(b, num(h.X) - num(h.Diameter) / 2, num(h.Y) - num(h.Diameter) / 2);
      grow(b, num(h.X) + num(h.Diameter) / 2, num(h.Y) + num(h.Diameter) / 2);
    });
    arr(fp.Texts).forEach(function (t) { if (t && t.Visible) grow(b, num(t.X), num(t.Y)); });
    return finishBounds(b);
  }

  /* 板边距：同 Workbench buildFootprintGroup（跨度 18%，钳 1.2–3.5mm）。 */
  function boardMargin(bounds) {
    return Math.max(1.2, Math.min(3.5, Math.max(bounds.width, bounds.height) * 0.18));
  }

  /* ---------------- 纯逻辑：视图数学 ----------------
     view = {cx, cy, scale}，scale 为 px/mm；舞台 w×h px。 */

  function fitView(bounds, w, h, padPx) {
    var pad = padPx == null ? 18 : padPx;
    var scale = Math.min(Math.max(10, w - pad * 2) / bounds.width,
                         Math.max(10, h - pad * 2) / bounds.height);
    return { cx: bounds.cx, cy: bounds.cy, scale: Math.max(0.05, scale) };
  }
  function viewBoxFor(view, w, h) {
    var widthMm = w / view.scale, heightMm = h / view.scale;
    return fmt(view.cx - widthMm / 2) + " " + fmt(-(view.cy + heightMm / 2)) + " " +
           fmt(widthMm) + " " + fmt(heightMm);
  }
  /* 舞台尺寸变化时决定新视图：用户没手动缩放/平移过就按新尺寸重 fit。
     setData 时舞台可能还是 0 或极小（WebView2 刚就绪、面板未布局完），
     只在 setData 时 fit 一次会把 scale 定死在极小值，尺寸正常后图只剩
     中心几个像素（只有网格）；尺寸为 0 时保持原视图，等下一次 resize。 */
  function resizeView(view, userAdjusted, bounds, w, h) {
    if (!bounds || !w || !h) return view;
    if (!view || !userAdjusted) return fitView(bounds, w, h);
    return view;
  }
  /* 尺寸未就绪时的兜底 viewBox：包围盒加边距，保证内容先有正确取景，
     尺寸就绪后 apply() 再按像素 fit 覆盖。 */
  function boundsViewBox(bounds) {
    var pad = Math.max(bounds.width, bounds.height) * 0.08 + 0.5;
    return fmt(bounds.minX - pad) + " " + fmt(-(bounds.maxY + pad)) + " " +
           fmt(bounds.width + pad * 2) + " " + fmt(bounds.height + pad * 2);
  }
  function screenToWorld(view, w, h, px, py) {
    return { x: view.cx + (px - w / 2) / view.scale, y: view.cy - (py - h / 2) / view.scale };
  }
  function worldToScreen(view, w, h, x, y) {
    return { x: w / 2 + (x - view.cx) * view.scale, y: h / 2 - (y - view.cy) * view.scale };
  }
  /* 以光标处世界点不动为约束缩放（同 PreviewPane.cs / Workbench attachPanZoom）。 */
  function zoomViewAt(view, w, h, px, py, factor, minScale, maxScale) {
    var world = screenToWorld(view, w, h, px, py);
    var scale = Math.max(minScale, Math.min(maxScale, view.scale * factor));
    return {
      scale: scale,
      cx: world.x - (px - w / 2) / scale,
      cy: world.y + (py - h / 2) / scale
    };
  }
  /* 网格档位同 PreviewPane.cs PaintGrid。 */
  var GRID_STEPS = [0.5, 1, 2.54, 5, 10, 25.4, 50];
  function gridStepFor(scale) {
    for (var i = 0; i < GRID_STEPS.length; i++) {
      if (GRID_STEPS[i] * scale >= 16) return GRID_STEPS[i];
    }
    return GRID_STEPS[GRID_STEPS.length - 1];
  }

  /* ---------------- 纯逻辑：符号外观 ----------------
     外观设置同宿主 SymbolAppearance（设置 → 符号外观）。关系与转换器
     convert/appearance.rs 一致：经典 AD（默认）不做任何变换，预览显示
     Workbench 同源的官方 SVG 原图（#880000 线、#0000FF 引脚名、
     #4F4F4F 引脚号，整幅白底 rect 去掉后落在浅灰网格纸上）；
     现代浅色/自定义以用户设置为准，对官方
     SVG 做样式变换（边框/填充/文字色、线宽、字体字号、圆角、隐藏
     重复引脚名、位号/型号文字），官方图不可用时几何自绘套同一套参数。 */

  function isHexColor(value) { return /^#[0-9a-fA-F]{6}$/.test(String(value || "")); }
  function normalizeAppearance(appearance) {
    if (!appearance || typeof appearance !== "object") return null;
    var mode = String(appearance.Mode || "");
    if (mode !== "Modern" && mode !== "Custom") return null; // Classic/未知 = 官方原样
    function color(value, fallback) { return isHexColor(value) ? String(value).toUpperCase() : fallback; }
    function size(value, fallback) {
      var n = Number(value);
      return Number.isFinite(n) && n >= 5 && n <= 14 ? n : fallback;
    }
    var lineWidth = Number(appearance.LineWidth);
    return {
      Mode: mode,
      Background: appearance.Background === "#F8F9FA" ? "#F8F9FA" : "#FFFFFF",
      BodyFill: color(appearance.BodyFill, "#EBF2FA"),
      BorderColor: color(appearance.BorderColor, "#333333"),
      // local.53 引脚线独立色；旧设置无 PinColor 时继承旧共用色
      PinColor: color(appearance.PinColor,
        color(appearance.BorderColor, "#333333")),
      // local.56 graphic-class colors; old settings default AD blue
      GraphicBorderColor: color(appearance.GraphicBorderColor, "#0000FF"),
      GraphicFillColor: color(appearance.GraphicFillColor, "#0000FF"),
      TextColor: color(appearance.TextColor, "#333333"),
      PinNumberColor: color(appearance.PinNumberColor, "#666666"),
      AccentColor: color(appearance.AccentColor, "#9B3030"),
      FontFamily: String(appearance.FontFamily || "Arial").replace(/[<>"'&]/g, "").slice(0, 80) || "Arial",
      PinNameSize: size(appearance.PinNameSize, 8),
      PinNumberSize: size(appearance.PinNumberSize, 7),
      LabelSize: size(appearance.LabelSize, 9),
      LineWidth: lineWidth === 0 || lineWidth === 2 ? lineWidth : 1,
      CornerRadius: Math.max(10, Math.min(50, Number(appearance.CornerRadius) || 20)),
      FillBody: appearance.FillBody !== false,
      RoundedCorners: appearance.RoundedCorners !== false,
      HideDuplicatePinNames: mode === "Custom" && !!appearance.HideDuplicatePinNames,
      ShowComment: !!appearance.ShowComment
    };
  }
  /* 线宽档位同 AppearancePreview 画笔（细 1 / 中 1.7 / 粗 2.5）。 */
  function appearanceLineFactor(appearance) {
    return [1, 1.7, 2.5][appearance ? appearance.LineWidth : 0] || 1;
  }
  function symbolPalette(appearance) {
    var a = normalizeAppearance(appearance);
    if (!a) {
      return {
        // body 透明：经典外观不填白，符号本体也让网格透过来（现代/自定义
        // 仍按用户 FillBody/BodyFill 填充，那是外观设置本身）。
        official: true, ink: "#880000", pin: "#880000", body: "none",
        graphicBorder: "#0000FF", graphicFill: "#0000FF", name: "#0000FF",
        number: "#4F4F4F", accent: "#880000", background: "#FFFFFF",
        font: "Verdana", nameSize: 1, numberSize: 0.85, labelSize: 1.1,
        lineFactor: 1, fillBody: true, rounded: false, cornerMm: 0,
        hideDuplicate: false, showComment: false
      };
    }
    return {
      official: false, ink: a.BorderColor, pin: a.PinColor, body: a.BodyFill,
      graphicBorder: a.GraphicBorderColor, graphicFill: a.GraphicFillColor, name: a.TextColor,
      number: a.PinNumberColor, accent: a.AccentColor, background: a.Background,
      font: a.FontFamily,
      // 官方图 7pt 引脚字约 1mm 高；按字号等比缩放几何自绘文字
      nameSize: a.PinNameSize / 7, numberSize: a.PinNumberSize / 7,
      labelSize: a.LabelSize / 7,
      lineFactor: appearanceLineFactor(a), fillBody: a.FillBody,
      rounded: a.RoundedCorners, cornerMm: a.CornerRadius * 0.0254,
      hideDuplicate: a.HideDuplicatePinNames, showComment: a.ShowComment
    };
  }

  function pathFromPoints(points, close) {
    var pts = arr(points).filter(function (p) { return p && p.length >= 2; });
    if (pts.length < 2) return "";
    var d = pts.map(function (p, i) {
      return (i === 0 ? "M" : "L") + fmt(p[0]) + " " + fmt(sy(p[1]));
    }).join(" ");
    return close && pts.length >= 3 ? d + " Z" : d;
  }

  /* 符号描边：源线宽常只有 0.0254mm，fit 后不足 1px 会发虚/消失；
     细线保底恒定 px 宽（同引脚线与 GDI 版 Max(1px, …)），粗线按 mm。
     外观线宽档位乘在保底 px 与 mm 线宽上。 */
  function symbolStrokeAttrs(strokeWidth, palette) {
    var factor = palette ? palette.lineFactor : 1;
    var sw = num(strokeWidth, 0.05);
    if (sw > 0.1) return 'stroke-width="' + fmt(sw * factor) + '"';
    return 'stroke-width="' + fmt(1.2 * factor) + '" vector-effect="non-scaling-stroke"';
  }

  /* local.56 (Sato): chip body and passive graphics are two
     separately customizable color classes (body BorderColor/
     BodyFill vs graphic GraphicBorderColor/GraphicFillColor,
     default AD blue). */
  function isPassivePrefix(prefix) {
    return /^(LED|D|ZD|Q|R|C|L|F)\??$/i.test(String(prefix || "").trim());
  }
  function symbolLinesSvg(lines, palette) {
    return arr(lines).map(function (line) {
      if (!line) return "";
      var d = pathFromPoints(line.Points, !!line.Fill);
      if (!d) return "";
      return '<path d="' + d + '" fill="' + (line.Fill ? palette.graphicFill : "none") +
        '" stroke="' + palette.graphicBorder + '" ' + symbolStrokeAttrs(line.StrokeWidth, palette) +
        ' stroke-linejoin="round" stroke-linecap="round"/>';
    }).join("");
  }

  function pinSvg(pin, unitIndex, pinIndex, palette, includeText) {
    if (!pin || pin.Visible === false) return "";
    var x = num(pin.X), y = num(pin.Y), ex = num(pin.EndX), ey = num(pin.EndY);
    var dx = ex - x, dy = ey - y, len = Math.hypot(dx, dy);
    if (len < 0.001) { dx = 1; dy = 0; len = 1; }
    dx /= len; dy /= len;
    var out = ['<g class="pin" data-kind="pin" data-unit="' + unitIndex + '" data-index="' + pinIndex +
      '" data-number="' + esc(pin.Number) + '" data-name="' + esc(pin.Name) + '">'];
    // 命中线：透明粗线（恒定 px 宽），hover/点击不靠 0.05mm 的细线
    out.push('<line class="pin-hit" x1="' + fmt(x) + '" y1="' + fmt(sy(y)) + '" x2="' + fmt(ex) +
      '" y2="' + fmt(sy(ey)) + '" stroke="transparent" stroke-width="14" vector-effect="non-scaling-stroke"/>');
    out.push('<line class="pin-line" x1="' + fmt(x) + '" y1="' + fmt(sy(y)) + '" x2="' + fmt(ex) +
      '" y2="' + fmt(sy(ey)) + '" stroke="' + palette.pin + '" stroke-width="' +
      fmt(1.2 * palette.lineFactor) + '" vector-effect="non-scaling-stroke"/>');
    out.push('<circle cx="' + fmt(x) + '" cy="' + fmt(sy(y)) + '" r="0.12" fill="' +
      (palette.official ? "#4F4F4F" : palette.pin) + '"/>');
    if (pin.Inverted) {
      out.push('<circle cx="' + fmt(ex + dx * 0.35) + '" cy="' + fmt(sy(ey + dy * 0.35)) +
        '" r="0.35" fill="' + palette.background + '" stroke="' + palette.pin +
        '" stroke-width="1" vector-effect="non-scaling-stroke"/>');
    }
    if (pin.Clock) {
      var tip = [ex + dx * 0.7, ey + dy * 0.7];
      var left = [ex - dy * 0.35, ey + dx * 0.35];
      var right = [ex + dy * 0.35, ey - dx * 0.35];
      out.push('<path d="M' + fmt(left[0]) + " " + fmt(sy(left[1])) + " L" + fmt(tip[0]) + " " + fmt(sy(tip[1])) +
        " L" + fmt(right[0]) + " " + fmt(sy(right[1])) + '" fill="none" stroke="' + palette.pin +
        '" stroke-width="1" vector-effect="non-scaling-stroke"/>');
    }
    if (includeText !== false) out.push(pinTextSvg(pin, palette));
    out.push("</g>");
    return out.join("");
  }

  /* 引脚名/号文字（local.54 边框上层时单独置顶，边框描边只压
     引脚线、不压文字）。 */
  function pinTextSvg(pin, palette) {
    if (!pin || pin.Visible === false) return "";
    var x = num(pin.X), y = num(pin.Y), ex = num(pin.EndX), ey = num(pin.EndY);
    var dx = ex - x, dy = ey - y, len = Math.hypot(dx, dy);
    if (len < 0.001) { dx = 1; dy = 0; len = 1; }
    dx /= len; dy /= len;
    var out = [];
    var hideName = palette.hideDuplicate && pin.Name && String(pin.Name).trim() === String(pin.Number).trim();
    if (pin.NameVisible !== false && pin.Name && !hideName) {
      var anchor = dx > 0.5 ? "start" : dx < -0.5 ? "end" : "middle";
      var baseline = dy > 0.5 ? "text-after-edge" : dy < -0.5 ? "text-before-edge" : "central";
      var nameColor = /^[+\-−]$/.test(String(pin.Name).trim()) ? palette.accent : palette.name;
      out.push('<text x="' + fmt(ex + dx * 0.3) + '" y="' + fmt(sy(ey + dy * 0.3)) +
        '" font-size="' + fmt(palette.nameSize) + '" font-family="' + esc(palette.font) +
        '" fill="' + nameColor + '" text-anchor="' + anchor +
        '" dominant-baseline="' + baseline + '">' + esc(pin.Name) + "</text>");
    }
    if (pin.NumberVisible !== false && pin.Number != null && String(pin.Number) !== "") {
      var px = -dy, py = dx;
      if (py < 0 || (py === 0 && px < 0)) { px = -px; py = -py; }
      out.push('<text x="' + fmt((x + ex) / 2 + px * 0.35) + '" y="' + fmt(sy((y + ey) / 2 + py * 0.35)) +
        '" font-size="' + fmt(palette.numberSize) + '" font-family="' + esc(palette.font) +
        '" fill="' + palette.number + '" text-anchor="middle" dominant-baseline="central">' +
        esc(pin.Number) + "</text>");
    }
    return out.join("");
  }

  /* 几何自绘符号（官方 SVG 不可用时的回退；外观参数同上）。
     options.hideLabels 时不画 unit.Texts（位号与型号），预览只留图形。 */
  function buildSymbolSvg(unit, unitIndex, appearance, options) {
    if (!unit) return "";
    var palette = symbolPalette(appearance);
    var hideLabels = !!(options && options.hideLabels);
    var out = [];
    /* local.54 层序：主体填充 -> 内部线条 -> 引脚线 -> 主体边框
       描边（压引脚线）-> 引脚文字 -> 标注文字。填充与描边拆开
       两遍，边框上层但填充不盖引脚名。颜色口径不变（边框
       BorderColor、引脚 PinColor）。 */
    function bodyShapes(fillPass) {
      var shapes = [];
      var passive = isPassivePrefix(unit.Prefix);
      var bodyRect = -1, bodyArea = 0;
      if (!passive) arr(unit.Rectangles).forEach(function (r, i) {
        var area = Math.abs(num(r.Width) * num(r.Height));
        if (area > bodyArea) { bodyArea = area; bodyRect = i; }
      });
      arr(unit.Rectangles).forEach(function (r, i) {
        var isBody = i === bodyRect;
        var w = Math.abs(num(r.Width)), h = Math.abs(num(r.Height));
        var rx = isBody && palette.rounded ? Math.min(palette.cornerMm, w / 4, h / 4) : 0;
        shapes.push('<rect class="body-' + (fillPass ? "fill" : "border") + '" x="' + fmt(r.X) + '" y="' + fmt(sy(num(r.Y) + num(r.Height))) +
          '" width="' + fmt(w) + '" height="' + fmt(h) + '"' +
          (rx > 0 ? ' rx="' + fmt(rx) + '"' : "") +
          ' fill="' + (fillPass ? (isBody ? (palette.fillBody ? palette.body : "none") : (r.Fill ? palette.graphicFill : "none")) : "none") + '" stroke="' +
          (fillPass ? "none" : (isBody ? palette.ink : palette.graphicBorder)) + '" ' +
          symbolStrokeAttrs(r.StrokeWidth, palette) + '/>');
      });
      arr(unit.Circles).forEach(function (c) {
        shapes.push('<circle class="body-' + (fillPass ? "fill" : "border") + '" cx="' + fmt(c.X) + '" cy="' + fmt(sy(c.Y)) + '" r="' + fmt(Math.abs(num(c.Radius))) +
          '" fill="' + (fillPass && c.Fill ? palette.graphicFill : "none") + '" stroke="' +
          (fillPass ? "none" : palette.graphicBorder) + '" ' +
          symbolStrokeAttrs(c.StrokeWidth, palette) + '/>');
      });
      arr(unit.Ellipses).forEach(function (e) {
        shapes.push('<ellipse class="body-' + (fillPass ? "fill" : "border") + '" cx="' + fmt(e.X) + '" cy="' + fmt(sy(e.Y)) + '" rx="' + fmt(Math.abs(num(e.RadiusX))) +
          '" ry="' + fmt(Math.abs(num(e.RadiusY))) + '" fill="' + (fillPass && e.Fill ? palette.graphicFill : "none") +
          '" stroke="' + (fillPass ? "none" : palette.graphicBorder) + '" ' + symbolStrokeAttrs(e.StrokeWidth, palette) + '/>');
      });
      return shapes.join("");
    }
    out.push(bodyShapes(true));
    out.push(symbolLinesSvg(unit.Polylines, palette));
    out.push(symbolLinesSvg(unit.Arcs, palette));
    arr(unit.Pins).forEach(function (pin, i) { out.push(pinSvg(pin, unitIndex || 0, i, palette, false)); });
    out.push(bodyShapes(false));
    arr(unit.Pins).forEach(function (pin) { out.push(pinTextSvg(pin, palette)); });
    if (!hideLabels) {
      arr(unit.Texts).forEach(function (t) {
        if (!t || t.Hidden || !t.Text) return;
        var anchor = t.Anchor === "middle" ? "middle" : t.Anchor === "end" ? "end" : "start";
        var rot = num(t.Rotation);
        var color = /^[+\-−]$/.test(String(t.Text).trim()) ? palette.accent : palette.name;
        out.push('<text x="' + fmt(t.X) + '" y="' + fmt(sy(t.Y)) + '" font-size="' +
          fmt((num(t.FontSize) > 0 ? num(t.FontSize) : 1.27) * (palette.official ? 1 : palette.nameSize)) +
          '" font-family="' + esc(palette.font) + '" fill="' + color +
          '" text-anchor="' + anchor + '" dominant-baseline="central"' +
          (rot ? ' transform="rotate(' + fmt(-rot) + " " + fmt(t.X) + " " + fmt(sy(t.Y)) + ')"' : "") +
          ">" + esc(t.Text) + "</text>");
      });
    }
    out.push('<g class="hl-overlay" data-hl="symbol"></g>');
    return out.join("");
  }

  /* ---------------- 纯逻辑：官方 SVG ----------------
     converter Official.Symbols[]/Footprint（lceda.cn /svgs 原图，
     已在转换器消毒；前端再查一遍主动内容，命中即回退几何自绘）。
     符号直接显示原图（同 Workbench drawings()）；封装原图只作同源
     数据与回退，显示走 Workbench 的详细重绘（见封装一节）。 */

  function parseViewBox(svg) {
    var match = /viewBox\s*=\s*"([^"]+)"/.exec(String(svg || ""));
    if (!match) return null;
    var parts = match[1].replace(/,/g, " ").split(/\s+/).filter(Boolean).map(Number);
    if (parts.length !== 4 || !parts.every(Number.isFinite) || parts[2] <= 0 || parts[3] <= 0) return null;
    return parts;
  }
  function isSafeOfficialSvg(svg) {
    var text = String(svg || "");
    if (!text || text.length > 768000) return false;
    if (/<!|<script|<foreignObject|javascript:|@import|url\s*\(/i.test(text)) return false;
    if (/\son[a-z]+\s*=/i.test(text)) return false;
    if (/(?:xlink:)?href\s*=\s*"(?!#)/i.test(text)) return false;
    return !!parseViewBox(text);
  }
  function officialDrawing(data, unitIndex) {
    var symbols = data && data.Official ? arr(data.Official.Symbols) : [];
    var drawing = symbols[unitIndex || 0];
    if (!drawing || !isSafeOfficialSvg(drawing.Svg)) return null;
    return drawing;
  }

  function getAttr(tag, name) {
    var match = new RegExp("(?:^|\\s)" + name.replace(/:/g, "\\:") + "\\s*=\\s*\"([^\"]*)\"").exec(tag);
    return match ? match[1] : null;
  }
  function setAttr(tag, name, value) {
    var pattern = new RegExp("(\\s" + name.replace(/:/g, "\\:") + "\\s*=\\s*\")[^\"]*\"");
    if (pattern.test(tag)) return tag.replace(pattern, "$1" + value + "\"");
    var selfClose = /\/>$/.test(tag);
    return tag.replace(/\s*\/?>$/, " " + name + "=\"" + value + "\"" + (selfClose ? "/>" : ">"));
  }
  function removeAttr(tag, name) {
    return tag.replace(new RegExp("\\s" + name.replace(/:/g, "\\:") + "\\s*=\\s*\"[^\"]*\""), "");
  }

  /* 现代/自定义外观 → 官方 SVG 样式变换；经典/无外观原样返回。
     映射同转换器 appearance.rs：主体边框 BorderColor、图形边框/填充
     GraphicBorderColor/GraphicFillColor（默认 AD 蓝）、引脚 PinColor、主体填充
     BodyFill（FillBody 关则无填充）、引脚名 TextColor、引脚号
     PinNumberColor、+/- 极性 AccentColor、字体与三档字号、线宽档位、
     矩形主体圆角（无源件不圆角，同转换器 passive 名单）、隐藏与编号
     相同的引脚名（仅自定义）、位号文字（LabelSize 粗体）与型号
     （ShowComment）。整幅背景 rect 直接去掉（网格纸透过来），
     不再换 Background 填色。 */
  function applyAppearanceToOfficialSvg(svg, appearance, options) {
    var a = normalizeAppearance(appearance);
    if (!a || !isSafeOfficialSvg(svg)) return svg;
    var hideLabels = !!(options && options.hideLabels);
    var vb = parseViewBox(svg);
    var factor = appearanceLineFactor(a);
    var para = /c_para="([^"]*)"/.exec(svg);
    var pre = para ? /pre`([^`]+)`/.exec(para[1]) : null;
    var designator = pre ? pre[1] : "";
    var comment = para ? (/name`([^`]+)`/.exec(para[1]) || [])[1] || "" : "";
    var passive = /^(LED|D|ZD|Q|R|C|L|F)\??$/i.test(designator.trim());
    var pinStack = [];
    var topPad = hideLabels ? 0 : a.LabelSize * 1.5;
    var bottomPad = hideLabels ? 0 : (a.ShowComment && comment ? a.PinNameSize * 1.6 : 0);
    var newVb = [vb[0], vb[1] - topPad, vb[2], vb[3] + topPad + bottomPad];
    var tokenPattern = /<text\b[^>]*>[\s\S]*?<\/text>|<[^>]+>|[^<]+/g;
    var out = String(svg).replace(tokenPattern, function (token) {
      if (token[0] !== "<") return token;
      var textMatch = /^<text\b([^>]*)>([\s\S]*)<\/text>$/.exec(token);
      if (textMatch) {
        var attrs = "<text" + textMatch[1] + ">";
        var content = textMatch[2];
        var plain = content.replace(/<[^>]+>/g, "").trim();
        var pin = pinStack.length ? pinStack[pinStack.length - 1] : null;
        var pinNumber = pin ? pin.number : null;
        // 引脚组内第一个 text 是引脚名、其后是引脚号（官方图固定顺序）；
        // 名与号相同时靠顺序区分，才能只隐藏名、保留号。
        var isName = !!pin && pin.texts++ === 0;
        var isNumber = !!pin && !isName;
        if (isName && a.HideDuplicatePinNames && plain === String(pinNumber).trim()) {
          return setAttr(attrs, "display", "none") + content + "</text>";
        }
        var fill = /^[+\-−]$/.test(plain) ? a.AccentColor
          : isNumber ? a.PinNumberColor : a.TextColor;
        var size = isNumber ? a.PinNumberSize : isName ? a.PinNameSize : a.LabelSize;
        attrs = setAttr(attrs, "fill", fill);
        attrs = setAttr(attrs, "font-family", esc(a.FontFamily));
        attrs = setAttr(attrs, "font-size", fmt(size * 0.55)); /* local.22 pt 直用过大，按官方单位缩放 */
        return attrs + content + "</text>";
      }
      var tagMatch = /^<\s*(\/?)\s*([a-zA-Z][\w:]*)/.exec(token);
      if (!tagMatch) return token;
      var closing = tagMatch[1] === "/";
      var name = tagMatch[2].toLowerCase();
      if (name === "g") {
        if (!closing && getAttr(token, "c_partid") === "part_pin") {
          pinStack.push({ number: getAttr(token, "c_spicepin") || "", texts: 0 });
        } else if (closing && pinStack.length) {
          pinStack.pop();
        }
        return token;
      }
      if (closing || name === "svg" || name === "style" || name === "title") {
        if (name === "svg" && !closing) {
          return setAttr(setAttr(token, "viewBox", newVb.map(fmt).join(" ")),
            "height", fmt(newVb[3]));
        }
        return token;
      }
      var tag = token;
      var x = Number(getAttr(tag, "x")), y = Number(getAttr(tag, "y"));
      var w = Number(getAttr(tag, "width")), h = Number(getAttr(tag, "height"));
      var isBackground = name === "rect" && Math.abs(x - vb[0]) < 0.01 && Math.abs(y - vb[1]) < 0.01 &&
        Math.abs(w - vb[2]) < 0.01 && Math.abs(h - vb[3]) < 0.01;
      var isBody = name === "rect" && !isBackground && !passive &&
        getAttr(tag, "c_shapetype") === "line" &&
        w * h >= vb[2] * vb[3] * 0.05;
      if (isBackground) return ""; // 整幅背景去掉，符号落在舞台网格上
      var stroke = getAttr(tag, "stroke");
      // local.56 引脚组内走引脚色，芯片主体走自定义边框色，
      // 非主体图形（电阻/电容/箭头/二极管等）恒 AD 蓝，
      // 不被自定义边框/填充换色。
      var lineColor = pinStack.length ? a.PinColor
        : isBody ? a.BorderColor : a.GraphicBorderColor;
      if (stroke && stroke !== "none") tag = setAttr(tag, "stroke", lineColor);
      var strokeWidth = getAttr(tag, "stroke-width");
      if (strokeWidth != null && Number.isFinite(Number(strokeWidth)) && Number(strokeWidth) > 0) {
        tag = setAttr(tag, "stroke-width", fmt(Number(strokeWidth) * factor));
      }
      var fillValue = getAttr(tag, "fill");
      if (isBody) {
        tag = setAttr(tag, "fill", a.FillBody ? a.BodyFill : "none");
        var radius = a.RoundedCorners && !passive
          ? Math.min(a.CornerRadius / 10, w / 4, h / 4) : 0;
        tag = setAttr(setAttr(tag, "rx", fmt(radius)), "ry", fmt(radius));
      } else if (fillValue && fillValue !== "none") {
        tag = setAttr(tag, "fill",
          pinStack.length ? a.PinColor : a.GraphicFillColor);
      }
      return tag;
    });
    var labels = "";
    if (!hideLabels) {
      if (designator) {
        labels += '<text x="' + fmt(vb[0] + 2) + '" y="' + fmt(vb[1] - topPad + a.LabelSize) +
          '" font-family="' + esc(a.FontFamily) + '" font-size="' + a.LabelSize +
          'pt" font-weight="bold" fill="' + a.TextColor + '">' + esc(designator) + "</text>";
      }
      if (bottomPad && comment) {
        labels += '<text x="' + fmt(vb[0] + vb[2] / 2) + '" y="' + fmt(vb[1] + vb[3] + a.PinNameSize * 1.2) +
          '" font-family="' + esc(a.FontFamily) + '" font-size="' + a.PinNameSize +
          'pt" fill="' + a.TextColor + '" text-anchor="middle">' + esc(comment) + "</text>";
      }
    }
    return labels ? out.replace(/<\/svg>\s*$/, labels + "</svg>") : out;
  }

  /* 去掉官方 SVG 自带的整幅背景 rect（与 viewBox 等大的那块，
     经典外观是纯白）：留着它，符号周围就是一块无网格的白矩形，
     网格只在矩形外可见。只删与 viewBox 精确等大的 rect，
     符号本体 rect（更小）不受影响。 */
  function stripOfficialBackground(svg) {
    var vb = parseViewBox(svg);
    if (!vb) return svg;
    return String(svg).replace(/<rect\b[^>]*(?:\/>|><\/rect>)/g, function (tag) {
      var x = Number(getAttr(tag, "x")), y = Number(getAttr(tag, "y"));
      var w = Number(getAttr(tag, "width")), h = Number(getAttr(tag, "height"));
      var isBackground = Math.abs(x - vb[0]) < 0.01 && Math.abs(y - vb[1]) < 0.01 &&
        Math.abs(w - vb[2]) < 0.01 && Math.abs(h - vb[3]) < 0.01;
      return isBackground ? "" : tag;
    });
  }

  /* 官方符号舞台内容：原图嵌套 svg + 引脚命中线 + 高亮覆盖层，
     坐标全在官方 SVG 单位（Y 向下）；bounds 按舞台 Y 向上约定换算，
     使 viewBoxFor 落回官方 viewBox。
     options.hideLabels 时先隐藏原图里的位号与型号（引脚组外的 text）。 */
  /* 官方 SVG 引脚组内 text（引脚名 VIN/VOUT/GND/EN/NC 与引脚号）：
     按 Workbench 原样尊重源图 display（local.34）。源图本就可见的
     才抽到顶层保 z 序（官方图引脚组在本体黄底 rect 之前，原地
     显示会被黄底盖住，Sato 实测 local.20），缺字号时补（名 4 /
     号 3.5，官方 10 单位引脚距）；display="none" 的原地不动、
     不补字号、不抽层，源图隐藏即隐藏。引脚组外文字不动。 */
  function showOfficialPinText(svg) {
    var pinDepth = 0, texts = 0, lifted = [];
    var tokenPattern = /<text\b[^>]*>[\s\S]*?<\/text>|<[^>]+>|[^<]+/g;
    var out = String(svg).replace(tokenPattern, function (token) {
      if (token[0] !== "<") return token;
      var textMatch = /^<text\b([^>]*)>([\s\S]*)<\/text>$/.exec(token);
      if (textMatch) {
        if (pinDepth === 0) return token;
        var attrs = "<text" + textMatch[1] + ">";
        var index = texts++;
        if (String(getAttr(attrs, "display") || "").trim().toLowerCase() === "none") {
          return token; // 源图隐藏：原样保留，不显示、不补字号
        }
        if (!/font-size\s*=/.test(attrs)) {
          attrs = setAttr(attrs, "font-size", index === 0 ? "4" : "3.5"); /* local.22 小而清晰不盖图（引脚距10单位） */
        }
        lifted.push(attrs + textMatch[2] + "</text>");
        return "";
      }
      var tagMatch = /^<\s*(\/?)\s*([a-zA-Z][\w:]*)/.exec(token);
      if (tagMatch && tagMatch[2].toLowerCase() === "g") {
        if (tagMatch[1] !== "/" && getAttr(token, "c_partid") === "part_pin") { pinDepth++; texts = 0; }
        else if (tagMatch[1] === "/" && pinDepth > 0) pinDepth--;
      }
      return token;
    });
    if (!lifted.length) return out;
    var top = '<g class="pin-text-top">' + lifted.join("") + "</g>";
    return /<\/svg>\s*$/.test(out) ? out.replace(/<\/svg>\s*$/, top + "</svg>") : out + top;
  }
  /* local.54 边框上层（官方 SVG）：主体 rect 原地保留填充，再把
     同一 rect 的描边副本（fill=none）提到引脚文字之下、其余内容
     之上，边框压引脚线、填充不盖引脚名。主体判据同外观变换
     （c_shapetype=line、面积>=viewBox 5%、非整幅背景）；经典与
     现代/自定义同口径，颜色已由外观变换定好、不在此改。 */
  function liftBodyBorder(svg) {
    var vb = parseViewBox(svg);
    if (!vb) return svg;
    var borders = [];
    String(svg).replace(/<rect\b[^>]*(?:\/>|><\/rect>)/g, function (tag) {
      var x = Number(getAttr(tag, "x")), y = Number(getAttr(tag, "y"));
      var w = Number(getAttr(tag, "width")), h = Number(getAttr(tag, "height"));
      var isBackground = Math.abs(x - vb[0]) < 0.01 && Math.abs(y - vb[1]) < 0.01 &&
        Math.abs(w - vb[2]) < 0.01 && Math.abs(h - vb[3]) < 0.01;
      var isBody = !isBackground && getAttr(tag, "c_shapetype") === "line" &&
        w * h >= vb[2] * vb[3] * 0.05;
      if (isBody) borders.push(setAttr(tag, "fill", "none"));
      return tag;
    });
    if (!borders.length) return svg;
    var top = '<g class="body-border-top">' + borders.join("") + "</g>";
    if (svg.indexOf('<g class="pin-text-top">') >= 0)
      return svg.replace('<g class="pin-text-top">', top + '<g class="pin-text-top">');
    return /<\/svg>\s*$/.test(svg) ? svg.replace(/<\/svg>\s*$/, top + "</svg>") : svg + top;
  }
  function officialSymbolContent(data, unitIndex, appearance, options) {
    var drawing = officialDrawing(data, unitIndex);
    if (!drawing) return null;
    var hideLabels = !!(options && options.hideLabels);
    var svg = applyAppearanceToOfficialSvg(drawing.Svg, appearance, options);
    svg = stripOfficialBackground(svg); // 经典原样路径也要去整幅白底
    /* local.27 顺序修复：必须先 hide 后 lift。showOfficialPinText 把
       引脚名/号抽出 part_pin 组拼到顶层 pin-text-top，hideOfficialLabels
       只认 part_pin 组内文字保留；旧顺序（先 lift 后 hide）把已抽出的
       引脚名/号当位号/型号全部 display:none 误杀（Sato 实测不显示）。 */
    if (hideLabels) svg = hideOfficialLabels(svg);
    svg = showOfficialPinText(svg); // 可见引脚文字置顶，display 原样尊重（同 Workbench）
    svg = liftBodyBorder(svg); // local.54 边框描边压引脚线、引脚文字仍在最上
    var vb = parseViewBox(svg);
    if (!vb) return null;
    var inner = svg.replace(/^[\s\S]*?<svg\b[^>]*>/, "").replace(/<\/svg>\s*$/, "");
    var pins = arr(drawing.Pins);
    var hits = pins.map(function (pin, i) {
      return '<g class="pin" data-kind="pin" data-unit="' + (unitIndex || 0) + '" data-index="' + i +
        '" data-number="' + esc(pin.Number) + '" data-name="' + esc(pin.Name) + '">' +
        '<line class="pin-hit" x1="' + fmt(pin.X) + '" y1="' + fmt(pin.Y) + '" x2="' + fmt(pin.EndX) +
        '" y2="' + fmt(pin.EndY) + '" stroke="transparent" stroke-width="14" vector-effect="non-scaling-stroke"/></g>';
    }).join("");
    return {
      markup: '<svg x="' + fmt(vb[0]) + '" y="' + fmt(vb[1]) + '" width="' + fmt(vb[2]) +
        '" height="' + fmt(vb[3]) + '" viewBox="' + vb.map(fmt).join(" ") + '">' + inner + "</svg>" +
        hits + '<g class="hl-overlay" data-hl="symbol"></g>',
      bounds: {
        minX: vb[0], maxX: vb[0] + vb[2],
        minY: -(vb[1] + vb[3]), maxY: -vb[1],
        width: vb[2], height: vb[3], cx: vb[0] + vb[2] / 2, cy: -(vb[1] + vb[3] / 2)
      },
      viewBox: vb, pins: pins
    };
  }
  function officialHighlightSvg(pins, number, locked) {
    var cls = locked ? "hl-locked" : "hl-hover";
    return arr(pins).filter(function (pin) { return pinsMatch(pin.Number, number); })
      .map(function (pin) {
        return '<line class="' + cls + '" x1="' + fmt(pin.X) + '" y1="' + fmt(pin.Y) +
          '" x2="' + fmt(pin.EndX) + '" y2="' + fmt(pin.EndY) +
          '" stroke-width="3" vector-effect="non-scaling-stroke" stroke-linecap="round"/>' +
          '<circle class="' + cls + '" cx="' + fmt(pin.X) + '" cy="' + fmt(pin.Y) +
          '" r="3" stroke-width="2" vector-effect="non-scaling-stroke"/>';
      }).join("");
  }

  /* ---------------- 纯逻辑：封装（Workbench 详细重绘） ----------------
     Workbench 的 PCB 2D 不是官方封装 SVG 原图：panel_backend 把
     drawings() 的官方图换成 detailed_footprint_data()——从官方图提取
     几何后按 Altium 风格重绘（绿外框、紫阻焊晕、红/
     蓝/金焊盘带白色编号、黄丝印、本体洋红斜纹、1 脚洋红圆点）。
     这里逐项复刻 render_detailed_footprint 的配色与公式，几何取
     converter 的 mm 几何（与官方图同源）；官方封装 SVG 仍随数据
     导出（Official.Footprint，含 #FF0000 顶铜层色）作同源校验。 */

  // FP_BG 只剩孔与焊盘编号描边的近黑色，不再作整幅底板：
  // 封装直接落在舞台近黑网格纸上（见 preview.css --drawing-board）。
  var FP_BG = "#050607", FP_COURTYARD = "#00b42a", FP_MASK = "#7c148f";
  var FP_PAD_TOP = "#ff2020", FP_PAD_BOTTOM = "#2e7dff", FP_PAD_MULTI = "#d9b43b";
  var FP_SILK_TOP = "#f5e814", FP_SILK_BOTTOM = "#4ea8ff", FP_BODY = "#ff00ff";

  function layerColor(layer) {
    switch (Number(layer)) {
      case 1: return FP_PAD_TOP; case 2: return FP_PAD_BOTTOM;
      case 3: return FP_SILK_TOP; case 4: return FP_SILK_BOTTOM;
      case 7: return FP_MASK; case 8: return "#7c148f";
      case 11: return FP_COURTYARD; case 12: return FP_COURTYARD;
      case 13: return "#aab7c4"; case 14: return "#aab7c4";
      default: return "#8a8f98";
    }
  }
  function padColor(pad) {
    var layer = Number(pad.Layer);
    if (layer === 12 || (pad.HoleDiameter > 0 && layer !== 1 && layer !== 2)) return FP_PAD_MULTI;
    return layer === 2 ? FP_PAD_BOTTOM : FP_PAD_TOP;
  }
  function boardMargin(bounds) {
    // Workbench 取景边距 max(0.45, span*0.14)，span 取宽高较大者
    return Math.max(0.45, Math.max(bounds.width, bounds.height) * 0.14);
  }
  function footprintViewBounds(fp) {
    var bounds = footprintBounds(fp);
    var margin = boardMargin(bounds);
    return {
      minX: bounds.minX - margin, maxX: bounds.maxX + margin,
      minY: bounds.minY - margin, maxY: bounds.maxY + margin,
      width: bounds.width + margin * 2, height: bounds.height + margin * 2,
      cx: bounds.cx, cy: bounds.cy
    };
  }
  function rectPath(cx, cy, w, h, r) {
    var x = cx - w / 2, y = cy - h / 2;
    if (!(r > 0)) {
      return "M" + fmt(x) + " " + fmt(y) + "H" + fmt(x + w) + "V" + fmt(y + h) +
        "H" + fmt(x) + "Z";
    }
    r = Math.min(r, w / 2, h / 2);
    // 真圆弧（A）而非二次贝塞尔（Q）：r=min(w,h)/2 时 Q 拼出的
    // 胶囊端部会收尖成透镜形，A 才是半圆端（Workbench rect rx 语义）。
    var arc = "A" + fmt(r) + " " + fmt(r) + " 0 0 1 ";
    return "M" + fmt(x + r) + " " + fmt(y) + "H" + fmt(x + w - r) +
      arc + fmt(x + w) + " " + fmt(y + r) +
      "V" + fmt(y + h - r) + arc + fmt(x + w - r) + " " + fmt(y + h) +
      "H" + fmt(x + r) + arc + fmt(x) + " " + fmt(y + h - r) +
      "V" + fmt(y + r) + arc + fmt(x + r) + " " + fmt(y) + "Z";
  }
  function padShapePath(pad, grow) {
    var w = Math.abs(num(pad.Width)) + grow * 2, h = Math.abs(num(pad.Height)) + grow * 2;
    var cx = num(pad.X), cy = sy(num(pad.Y));
    var shape = String(pad.Shape || "").toUpperCase();
    if (shape === "POLYGON" && pad.Points && pad.Points.length >= 3 && !grow) {
      return pathFromPoints(pad.Points, true);
    }
    if (shape === "ELLIPSE" || shape === "CIRCLE") {
      var rx = w / 2, ry = h / 2;
      return "M" + fmt(cx - rx) + " " + fmt(cy) + "a" + fmt(rx) + " " + fmt(ry) +
        " 0 1 0 " + fmt(rx * 2) + " 0a" + fmt(rx) + " " + fmt(ry) + " 0 1 0 " + fmt(-rx * 2) + " 0Z";
    }
    // EasyEDA OVAL 是胶囊形（stadium）：圆角矩形 r=min(w,h)/2，
    // 不是椭圆。画成椭圆会两头收尖（C660942 SOIC 焊盘实测）。
    // 与 Workbench cad_preview.py 及 3D viewer.mjs makePadShape 一致。
    var r = shape === "OVAL" ? Math.min(w, h) / 2 :
      shape === "ROUNDRECT" ? Math.min(w, h) * 0.25 : 0;
    return rectPath(cx, cy, w, h, r);
  }
  function padTransform(pad) {
    var rot = num(pad.Rotation);
    return rot ? ' transform="rotate(' + fmt(-rot) + " " + fmt(pad.X) + " " + fmt(sy(num(pad.Y))) + ')"' : "";
  }

  function buildFootprintSvg(fp) {
    if (!fp) return "";
    var bounds = footprintBounds(fp);
    var pads = arr(fp.Pads);
    var out = [];
    // 本体斜纹（local.43 Sato 对照 AD 原生：现版太稀，
    // 间距 0.35→0.25mm 加密一些别太多，介于现版与 AD
    // 原生密斜纹之间；本体矩形加洋红边框描边）
    out.push('<defs><pattern id="fp-body-hatch" width="0.25" height="0.25" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">' +
      '<rect width="0.25" height="0.25" fill="none"/><line x1="0" y1="0" x2="0" y2="0.25" stroke="' + FP_BODY +
      '" stroke-width="0.06"/></pattern></defs>');
    // 不画整幅底板 rect：旧版按取景范围填纯黑，封装所在就是一块
    // 无网格的黑矩形、网格只在矩形外。舞台网格层铺满整格即可。
    // 绿外框：焊盘包围盒外扩 clamp(span*0.08, 0.18, 0.6)（Workbench courtyard）
    if (pads.length) {
      var padSpan = Math.max(bounds.width, bounds.height);
      var expand = Math.max(0.18, Math.min(0.6, padSpan * 0.08));
      out.push('<rect x="' + fmt(bounds.minX - expand) + '" y="' + fmt(sy(bounds.maxY + expand)) +
        '" width="' + fmt(bounds.width + expand * 2) + '" height="' + fmt(bounds.height + expand * 2) +
        '" fill="none" stroke="' + FP_COURTYARD + '" stroke-width="0.05"/>');
    }
    // 紫阻焊晕：每焊盘外扩 0.12mm、透明度 0.55（Workbench mask halo）
    pads.forEach(function (pad) {
      out.push('<path d="' + padShapePath(pad, 0.12) + '" fill="' + FP_MASK + '" fill-opacity="0.55"' +
        padTransform(pad) + '/>');
    });
    // 丝印/装配线（顶黄底蓝；装配层仅在无顶丝印时画，同 Workbench）
    var silkPaths = arr(fp.Tracks).concat(arr(fp.Arcs));
    var hasTopSilk = silkPaths.some(function (l) { return Number(l.Layer) === 3; }) ||
      arr(fp.Circles).some(function (c) { return Number(c.Layer) === 3; }) ||
      arr(fp.Rectangles).some(function (r) { return Number(r.Layer) === 3; });
    function silkLayer(layer) { return layer === 3 || layer === 4 || (layer === 13 && !hasTopSilk); }
    var silkPts = [];
    silkPaths.forEach(function (line) {
      var layer = Number(line.Layer);
      if (!silkLayer(layer)) return;
      var d = pathFromPoints(line.Points, false);
      if (!d) return;
      if (layer === 3) arr(line.Points).forEach(function (p) { silkPts.push(p); });
      out.push('<path d="' + d + '" fill="none" stroke="' + layerColor(layer) +
        '" stroke-width="' + fmt(Math.max(0.03, num(line.Width, 0.1))) +
        '" stroke-linejoin="round" stroke-linecap="round"/>');
    });
    arr(fp.Circles).forEach(function (c) {
      var layer = Number(c.Layer);
      if (!silkLayer(layer)) return;
      if (layer === 3) silkPts.push([num(c.X) - num(c.Radius), num(c.Y)], [num(c.X) + num(c.Radius), num(c.Y)]);
      out.push('<circle cx="' + fmt(c.X) + '" cy="' + fmt(sy(c.Y)) + '" r="' + fmt(Math.abs(num(c.Radius))) +
        '" fill="' + (c.Fill ? layerColor(layer) : "none") + '" stroke="' + layerColor(layer) +
        '" stroke-width="' + fmt(Math.max(0.03, num(c.Width, 0.1))) + '"/>');
    });
    arr(fp.Rectangles).forEach(function (r) {
      var layer = Number(r.Layer);
      if (!silkLayer(layer)) return;
      if (layer === 3) silkPts.push([num(r.X), num(r.Y)], [num(r.X) + num(r.Width), num(r.Y) + num(r.Height)]);
      out.push('<rect x="' + fmt(r.X) + '" y="' + fmt(sy(num(r.Y) + num(r.Height))) +
        '" width="' + fmt(Math.abs(num(r.Width))) + '" height="' + fmt(Math.abs(num(r.Height))) +
        '" fill="none" stroke="' + layerColor(layer) + '" stroke-width="' +
        fmt(Math.max(0.03, num(r.StrokeWidth, 0.1))) + '"/>');
    });
    // 本体洋红斜纹：顶丝印包围盒内缩（Workbench body hatch）
    if (silkPts.length >= 2) {
      var xs = silkPts.map(function (p) { return num(p[0]); });
      var ys = silkPts.map(function (p) { return num(p[1]); });
      var bx = Math.min.apply(null, xs), bx2 = Math.max.apply(null, xs);
      var by = Math.min.apply(null, ys), by2 = Math.max.apply(null, ys);
      var inset = Math.min(0.25, (bx2 - bx) * 0.08, (by2 - by) * 0.08);
      if (bx2 - bx > inset * 2 && by2 - by > inset * 2) {
        out.push('<rect x="' + fmt(bx + inset) + '" y="' + fmt(sy(by2 - inset)) +
          '" width="' + fmt(bx2 - bx - inset * 2) + '" height="' + fmt(by2 - by - inset * 2) +
          '" fill="url(#fp-body-hatch)" fill-opacity="0.45" stroke="' + FP_BODY +
          '" stroke-width="0.08" stroke-opacity="0.9"/>');
      }
    }
    // 焊盘（红顶/蓝底/金多层）+ 孔（近黑）+ 白色编号
    pads.forEach(function (pad) {
      var group = ['<g class="pad" data-kind="pad" data-number="' + esc(pad.Number) + '">'];
      group.push('<path class="pad-body" d="' + padShapePath(pad, 0) + '" fill="' + padColor(pad) + '"' +
        padTransform(pad) + '/>');
      var hole = num(pad.HoleDiameter);
      if (hole > 0) {
        var slotLen = num(pad.HoleLength);
        if (slotLen > hole + 0.001) {
          group.push('<rect x="' + fmt(num(pad.X) - slotLen / 2) + '" y="' + fmt(sy(num(pad.Y)) - hole / 2) +
            '" width="' + fmt(slotLen) + '" height="' + fmt(hole) + '" rx="' + fmt(hole / 2) +
            '" fill="' + FP_BG + '" transform="rotate(' + fmt(-num(pad.SlotAngle)) + " " +
            fmt(pad.X) + " " + fmt(sy(num(pad.Y))) + ')"/>');
        } else {
          group.push('<circle cx="' + fmt(pad.X) + '" cy="' + fmt(sy(num(pad.Y))) + '" r="' + fmt(hole / 2) +
            '" fill="' + FP_BG + '"/>');
        }
      }
      var label = String(pad.Number == null ? "" : pad.Number);
      if (label) {
        var w = Math.abs(num(pad.Width)), h = Math.abs(num(pad.Height));
        var fontSize = Math.max(0.32, Math.min(0.9, Math.min(w, h) * 0.62, (w * 1.7) / Math.max(1, label.length)));
        group.push('<text x="' + fmt(pad.X) + '" y="' + fmt(sy(num(pad.Y))) + '" font-size="' + fmt(fontSize) +
          '" font-weight="bold" font-family="Arial" fill="#ffffff" stroke="' + FP_BG +
          '" stroke-width="' + fmt(fontSize * 0.16) + '" paint-order="stroke" text-anchor="middle" ' +
          'dominant-baseline="central" pointer-events="none">' + esc(label) + "</text>");
      }
      group.push("</g>");
      out.push(group.join(""));
    });
    // 安装孔（黑孔 + 金环，同 Workbench mounting holes）
    arr(fp.Holes).forEach(function (hole) {
      var d = Math.abs(num(hole.Diameter));
      if (!(d > 0)) return;
      out.push('<circle cx="' + fmt(hole.X) + '" cy="' + fmt(sy(num(hole.Y))) + '" r="' + fmt(d / 2 + 0.12) +
        '" fill="none" stroke="' + FP_PAD_MULTI + '" stroke-width="0.08"/>');
      out.push('<circle cx="' + fmt(hole.X) + '" cy="' + fmt(sy(num(hole.Y))) + '" r="' + fmt(d / 2) +
        '" fill="' + FP_BG + '"/>');
    });
    // 1 脚洋红圆点（≥3 焊盘，同 Workbench pin-1 marker）
    if (pads.length >= 3) {
      var first = pads.filter(function (p) { return String(p.Number) === "1"; })[0] || pads[0];
      var r = Math.max(0.14, Math.min(0.3, Math.min(Math.abs(num(first.Width)), Math.abs(num(first.Height))) * 0.22));
      out.push('<circle cx="' + fmt(num(first.X) - Math.abs(num(first.Width)) / 2 - r * 1.6) +
        '" cy="' + fmt(sy(num(first.Y) + Math.abs(num(first.Height)) / 2 + r * 1.6)) +
        '" r="' + fmt(r) + '" fill="' + FP_BODY + '"/>');
    }
    arr(fp.Texts).forEach(function (t) {
      var layer = Number(t.Layer);
      if (!t || t.Visible === false || !t.Text || !silkLayer(layer)) return;
      out.push('<text x="' + fmt(t.X) + '" y="' + fmt(sy(t.Y)) + '" font-size="' +
        fmt(num(t.FontSize) > 0 ? num(t.FontSize) : 1) + '" fill="' + layerColor(layer) +
        '" text-anchor="middle" dominant-baseline="central">' + esc(t.Text) + "</text>");
    });
    out.push('<g class="hl-overlay" data-hl="footprint"></g>');
    return out.join("");
  }

  /* 高亮覆盖层内容：当前单元内匹配引脚的描边 + 连接点圈；匹配焊盘的外框。 */
  function symbolHighlightSvg(index, number, unitIndex, locked) {
    var cls = locked ? "hl-locked" : "hl-hover";
    return probePin(index, number).pins
      .filter(function (p) { return p.unit === unitIndex; })
      .map(function (p) {
        var pin = p.pin;
        return '<line class="' + cls + '" x1="' + fmt(pin.X) + '" y1="' + fmt(sy(pin.Y)) +
          '" x2="' + fmt(pin.EndX) + '" y2="' + fmt(sy(pin.EndY)) +
          '" stroke-width="3" vector-effect="non-scaling-stroke" stroke-linecap="round"/>' +
          '<circle class="' + cls + '" cx="' + fmt(pin.X) + '" cy="' + fmt(sy(pin.Y)) +
          '" r="0.32" stroke-width="2" vector-effect="non-scaling-stroke"/>';
      }).join("");
  }
  function footprintHighlightSvg(index, number, locked) {
    var cls = locked ? "hl-locked" : "hl-hover";
    return probePin(index, number).pads.map(function (p) {
      var pad = p.pad;
      var w = Math.max(0.2, Math.abs(num(pad.Width))) + 0.24;
      var h = Math.max(0.2, Math.abs(num(pad.Height))) + 0.24;
      var rot = num(pad.Rotation);
      return '<rect class="' + cls + '" x="' + fmt(num(pad.X) - w / 2) + '" y="' + fmt(sy(pad.Y) - h / 2) +
        '" width="' + fmt(w) + '" height="' + fmt(h) + '" rx="0.12" stroke-width="2.5" vector-effect="non-scaling-stroke"' +
        (rot ? ' transform="rotate(' + fmt(-rot) + " " + fmt(pad.X) + " " + fmt(sy(pad.Y)) + ')"' : "") + "/>";
    }).join("");
  }

  function unitLabel(unitIndex, unitCount) {
    var letter = unitIndex < 26 ? String.fromCharCode(65 + unitIndex) : String(unitIndex + 1);
    return "单元 " + letter + " · " + (unitIndex + 1) + "/" + unitCount;
  }

  /* ---------------- 纯逻辑：双颜色主题 ----------------
     用户只选两个颜色：背景色与强调色。其余语义变量全部派生，
     不在控件里硬编码。深色主题面板向白提亮、浅色向黑压暗，
     文字按背景亮度取反色，保证对比度。 */

  var WHITE = { r: 255, g: 255, b: 255 }, BLACK = { r: 0, g: 0, b: 0 };

  function hexToRgb(value) {
    var match = /^#?([0-9a-fA-F]{6})$/.exec(String(value || "").trim());
    if (!match) return null;
    var n = parseInt(match[1], 16);
    return { r: (n >> 16) & 255, g: (n >> 8) & 255, b: n & 255 };
  }
  function rgbToHex(c) {
    function part(v) {
      var s = Math.max(0, Math.min(255, Math.round(v))).toString(16);
      return s.length < 2 ? "0" + s : s;
    }
    return "#" + part(c.r) + part(c.g) + part(c.b);
  }
  function mixColor(a, b, t) {
    return { r: a.r + (b.r - a.r) * t, g: a.g + (b.g - a.g) * t, b: a.b + (b.b - a.b) * t };
  }
  function channelLuminance(v) {
    var s = v / 255;
    return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
  }
  function relativeLuminance(c) {
    return 0.2126 * channelLuminance(c.r) + 0.7152 * channelLuminance(c.g) + 0.0722 * channelLuminance(c.b);
  }
  function contrastRatio(a, b) {
    var la = relativeLuminance(a), lb = relativeLuminance(b);
    return (Math.max(la, lb) + 0.05) / (Math.min(la, lb) + 0.05);
  }

  /* 内置主题预设（local.13 石墨定版，与宿主一致：背景 #1E1E20、
     淡香槟黄强调 #E6D29B 只做标记线；浅灰 #F4F4F1 + #B08D4F），
     其余预设保留名字兼容宿主传参。旧默认整对在 applyTheme 迁移。 */
  var THEME_PRESETS = {
    "Graphite": { background: "#1e1e20", accent: "#e6d29b" },
    "Midnight": { background: "#101012", accent: "#e6d29b" },
    "Warm Dark": { background: "#1c1a18", accent: "#e6d29b" },
    "OLED Black": { background: "#000000", accent: "#e6d29b" },
    "Light": { background: "#f4f4f1", accent: "#b08d4f" }
  };
  var DEFAULT_THEME = THEME_PRESETS["Graphite"];

  /* 由背景色 + 强调色派生全部语义变量。非法输入回落到默认预设。 */
  function deriveTheme(background, accent) {
    var bg = hexToRgb(background) || hexToRgb(DEFAULT_THEME.background);
    var acRaw = hexToRgb(accent) || hexToRgb(DEFAULT_THEME.accent);
    var ac = acRaw;
    var dark = relativeLuminance(bg) < 0.35;
    var pole = dark ? WHITE : BLACK;
    var text = dark ? mixColor(bg, WHITE, 0.916) : mixColor(bg, BLACK, 0.89);
    // 强调色与背景对比不足时推向极色，保证选中态与按钮可辨
    for (var guard = 0; guard < 12 && contrastRatio(ac, bg) < 3; guard++) ac = mixColor(ac, pole, 0.08);
    var derived = {
      "background": rgbToHex(bg),
      // 明度分层与宿主同公式：#1E1E20 派生 #242426/#2A2A2C/#2F2F31/#333335
      "surface": rgbToHex(dark ? mixColor(bg, pole, 0.027) : mixColor(bg, WHITE, 0.55)),
      "surface-secondary": rgbToHex(dark ? mixColor(bg, pole, 0.053) : WHITE),
      "surface-hover": rgbToHex(mixColor(bg, pole, dark ? 0.076 : 0.02)),
      "border": rgbToHex(mixColor(bg, pole, dark ? 0.093 : 0.09)),
      "row-line": rgbToHex(mixColor(bg, pole, dark ? 0.053 : 0.055)),
      "text-primary": rgbToHex(text),
      "text-secondary": rgbToHex(mixColor(text, bg, dark ? 0.354 : 0.29)),
      "text-tertiary": rgbToHex(mixColor(text, bg, dark ? 0.587 : 0.534)),
      "accent": rgbToHex(ac),
      "accent-hover": rgbToHex(mixColor(ac, pole, 0.18)),
      // 选中底微妙明度变化（深中性 #2C2C2E、浅暖 tint），靠强调线识别
      "accent-selected": rgbToHex(dark ? mixColor(bg, pole, 0.062) : mixColor(bg, ac, 0.14)),
      // 主按钮 = 强调色（淡香槟黄底深字，深浅一致，与宿主同口径）
      "primary": rgbToHex(acRaw),
      "on-primary": rgbToHex(contrastRatio(acRaw, BLACK) >= contrastRatio(acRaw, WHITE) ? hexToRgb("#1e1e20") : hexToRgb("#ecece8"))
    };
    // 默认预设精确色值（与宿主一致），自定义背景走公式
    if (derived["background"] === "#1e1e20") {
      derived["surface"] = "#242426"; derived["surface-secondary"] = "#2a2a2c";
      derived["surface-hover"] = "#2f2f31"; derived["border"] = "#333335";
      derived["row-line"] = "#2a2a2c"; derived["text-primary"] = "#ecece8";
      derived["text-secondary"] = "#a3a3a0"; derived["text-tertiary"] = "#737370";
      derived["accent-selected"] = "#2c2c2e";
    } else if (derived["background"] === "#f4f4f1") {
      derived["surface"] = "#fafaf8"; derived["surface-secondary"] = "#ffffff";
      derived["surface-hover"] = "#efefec"; derived["border"] = "#dddcd6";
      derived["row-line"] = "#e7e6e0"; derived["text-primary"] = "#262624";
      derived["text-secondary"] = "#62625e"; derived["text-tertiary"] = "#94948f";
    }
    return derived;
  }

  /* ---------------- 纯逻辑：尺寸标注层 ----------------
     叠加在 2D 封装图上，不占独立视图。坐标用世界 mm（Y 向上），
     字号与描边按 pxPerMm 换算成世界单位，缩放时文字保持约 10px。
     内容：封装外形宽高、焊盘尺寸（焊盘多时只标 1 脚）、1-2 脚间距。 */

  function padExtent(pad) {
    var w = Math.abs(num(pad.Width)), h = Math.abs(num(pad.Height));
    var rot = Math.abs(num(pad.Rotation)) % 180;
    return rot > 45 && rot < 135 ? { w: h, h: w } : { w: w, h: h };
  }

  function buildDimensionSvg(fp, pxPerMm) {
    if (!fp) return "";
    var bounds = footprintBounds(fp);
    var unit = pxPerMm > 0 ? 1 / pxPerMm : 0.05; // 1px 对应的 mm
    var fontMm = 10 * unit, strokeMm = 3 * unit, arrowLen = fontMm * 0.9, arrowHalf = fontMm * 0.32;
    var gap = Math.max(fontMm * 1.9, boardMargin(bounds) * 0.5);
    var out = [];

    function line(cls, x1, y1, x2, y2) {
      out.push('<line class="' + cls + '" x1="' + fmt(x1) + '" y1="' + fmt(sy(y1)) +
        '" x2="' + fmt(x2) + '" y2="' + fmt(sy(y2)) + '"/>');
    }
    function arrow(x, y, dx, dy) {
      var bx = x - dx * arrowLen, by = y - dy * arrowLen;
      var px = -dy * arrowHalf, py = dx * arrowHalf;
      out.push('<path class="dim-arrow" d="M' + fmt(x) + " " + fmt(sy(y)) +
        " L" + fmt(bx + px) + " " + fmt(sy(by + py)) +
        " L" + fmt(bx - px) + " " + fmt(sy(by - py)) + 'Z"/>');
    }
    function text(x, y, value, rotate) {
      out.push('<text class="dim-text" x="' + fmt(x) + '" y="' + fmt(sy(y)) +
        '" font-size="' + fmt(fontMm) + '" stroke-width="' + fmt(strokeMm) +
        '" text-anchor="middle" dominant-baseline="central"' +
        (rotate ? ' transform="rotate(' + rotate + " " + fmt(x) + " " + fmt(sy(y)) + ')"' : "") +
        ">" + esc(value) + "</text>");
    }

    // 外形宽度：下方水平标注
    var yBottom = bounds.minY - gap;
    line("dim-ext", bounds.minX, bounds.minY, bounds.minX, yBottom - fontMm * 0.4);
    line("dim-ext", bounds.maxX, bounds.minY, bounds.maxX, yBottom - fontMm * 0.4);
    line("dim-line", bounds.minX, yBottom, bounds.maxX, yBottom);
    arrow(bounds.minX, yBottom, -1, 0);
    arrow(bounds.maxX, yBottom, 1, 0);
    text(bounds.cx, yBottom - fontMm * 0.95, bounds.width.toFixed(2) + " mm");

    // 外形高度：右侧垂直标注
    var xRight = bounds.maxX + gap;
    line("dim-ext", bounds.maxX, bounds.minY, xRight + fontMm * 0.4, bounds.minY);
    line("dim-ext", bounds.maxX, bounds.maxY, xRight + fontMm * 0.4, bounds.maxY);
    line("dim-line", xRight, bounds.minY, xRight, bounds.maxY);
    arrow(xRight, bounds.minY, 0, -1);
    arrow(xRight, bounds.maxY, 0, 1);
    text(xRight + fontMm * 0.95, bounds.cy, bounds.height.toFixed(2) + " mm", -90);

    // 焊盘尺寸：焊盘不多时全标，否则只标 1 脚
    var pads = arr(fp.Pads);
    var labelled = pads.length <= 16
      ? pads
      : pads.filter(function (p) { return String(p.Number) === "1"; }).slice(0, 1);
    labelled.forEach(function (pad) {
      var size = padExtent(pad);
      if (!(size.w > 0) || !(size.h > 0)) return;
      text(num(pad.X), num(pad.Y) + size.h / 2 + fontMm * 0.75,
        size.w.toFixed(2) + "×" + size.h.toFixed(2));
    });

    // 1-2 脚中心距（引脚间距，选型最常看的值）
    var first = pads.filter(function (p) { return String(p.Number) === "1"; })[0];
    var second = pads.filter(function (p) { return String(p.Number) === "2"; })[0];
    if (first && second && first !== second) {
      var dx = num(second.X) - num(first.X), dy = num(second.Y) - num(first.Y);
      var pitch = Math.hypot(dx, dy);
      if (pitch > 0.01) {
        var yPitch = Math.max(bounds.maxY, num(first.Y), num(second.Y)) + gap * 0.8;
        line("dim-ext", num(first.X), num(first.Y), num(first.X), yPitch);
        line("dim-ext", num(second.X), num(second.Y), num(second.X), yPitch);
        line("dim-line", num(first.X), yPitch, num(second.X), yPitch);
        text((num(first.X) + num(second.X)) / 2, yPitch + fontMm * 0.95, "间距 " + pitch.toFixed(2));
      }
    }
    return out.join("");
  }

  /* ---------------- 纯逻辑：隐藏符号位号与型号 ----------------
     预览只画图形，型号已在标题栏与详情页给出。官方 SVG 里引脚组
     （c_partid="part_pin"）之外的 text 就是位号与型号，整组隐藏。 */
  function hideOfficialLabels(svg) {
    if (!isSafeOfficialSvg(svg)) return svg;
    var pinDepth = 0;
    var tokenPattern = /<text\b[^>]*>[\s\S]*?<\/text>|<[^>]+>|[^<]+/g;
    return String(svg).replace(tokenPattern, function (token) {
      if (token[0] !== "<") return token;
      var textMatch = /^<text\b([^>]*)>([\s\S]*)<\/text>$/.exec(token);
      if (textMatch) {
        if (pinDepth > 0) return token; // 引脚名/引脚号保留
        return setAttr("<text" + textMatch[1] + ">", "display", "none") + textMatch[2] + "</text>";
      }
      var tagMatch = /^<\s*(\/?)\s*([a-zA-Z][\w:]*)/.exec(token);
      if (!tagMatch || tagMatch[2].toLowerCase() !== "g") return token;
      var closing = tagMatch[1] === "/";
      /* pin-text-top 是 showOfficialPinText 抽出的引脚名/号层，
         即使调用顺序再变也不得误杀（local.27 双保险）。 */
      if (!closing && (getAttr(token, "c_partid") === "part_pin" ||
          /(?:^|\s)pin-text-top(?:\s|$)/.test(getAttr(token, "class") || ""))) pinDepth++;
      else if (closing && pinDepth > 0) pinDepth--;
      return token;
    });
  }

  var pure = {
    esc: esc, pinTokens: pinTokens, pinsMatch: pinsMatch,
    buildPinIndex: buildPinIndex, probePin: probePin, pinInfoText: pinInfoText,
    symbolBounds: symbolBounds, footprintBounds: footprintBounds, boardMargin: boardMargin,
    fitView: fitView, viewBoxFor: viewBoxFor, resizeView: resizeView,
    boundsViewBox: boundsViewBox, screenToWorld: screenToWorld,
    worldToScreen: worldToScreen, zoomViewAt: zoomViewAt, gridStepFor: gridStepFor,
    buildSymbolSvg: buildSymbolSvg, buildFootprintSvg: buildFootprintSvg,
    normalizeAppearance: normalizeAppearance, symbolPalette: symbolPalette,
    parseViewBox: parseViewBox, isSafeOfficialSvg: isSafeOfficialSvg,
    applyAppearanceToOfficialSvg: applyAppearanceToOfficialSvg,
    officialSymbolContent: officialSymbolContent, showOfficialPinText: showOfficialPinText,
    liftBodyBorder: liftBodyBorder,
    officialHighlightSvg: officialHighlightSvg,
    footprintViewBounds: footprintViewBounds,
    symbolHighlightSvg: symbolHighlightSvg, footprintHighlightSvg: footprintHighlightSvg,
    unitLabel: unitLabel, layerColor: layerColor,
    hexToRgb: hexToRgb, rgbToHex: rgbToHex, mixColor: mixColor,
    relativeLuminance: relativeLuminance, contrastRatio: contrastRatio,
    THEME_PRESETS: THEME_PRESETS, deriveTheme: deriveTheme,
    padExtent: padExtent, buildDimensionSvg: buildDimensionSvg,
    hideOfficialLabels: hideOfficialLabels,
    stripOfficialBackground: stripOfficialBackground
  };
  if (typeof module !== "undefined" && module.exports) module.exports = pure;

  /* ---------------- DOM wiring（浏览器/WebView2 内） ---------------- */
  if (typeof document === "undefined") return;

  var $ = function (id) { return document.getElementById(id); };
  var els = {
    code: $("cad-code"), status: $("cad-status"),
    symbolCaption: $("cad-symbol-caption"), footprintCaption: $("cad-footprint-caption"),
    unitNav: $("cad-symbol-nav"), unitPrev: $("cad-symbol-prev"),
    unitNext: $("cad-symbol-next"), unitPart: $("cad-symbol-part"),
    symbolStage: $("cad-symbol"), symbolGrid: $("cad-symbol-grid"),
    symbolSvg: $("cad-symbol-svg"), symbolStatus: $("cad-symbol-status"),
    symbolTip: $("cad-symbol-pin-tip"), symbolHint: $("cad-sym-hint"),
    symbolMetrics: $("cad-sym-metrics"),
    fpStage: $("cad-footprint"), fpGrid: $("cad-footprint-grid"),
    fpSvg: $("cad-footprint-svg"), fpStatus: $("cad-footprint-status"),
    fpDims: $("cad-fp-dims"), dimensionToggle: $("cad-dimension-toggle"),
    fpTip: $("cad-footprint-pin-tip"), fpHint: $("cad-fp-hint"), fpMetrics: $("cad-fp-metrics"),
    model: $("cad-model"), viewport: $("cad-viewport"), modelStatus: $("cad-model-status"),
    toggle3d: $("cad-view-3d"), boardOpacity: $("cad-board-opacity"),
    componentOpacity: $("cad-component-opacity"),
    exposureWrap: $("cad-exposure-wrap"), exposure: $("cad-exposure"),
    exposureValue: $("cad-exposure-value"),
    drawings: $("cad-drawings"), splitter: $("cad-splitter")
  };

  var state = {
    data: null, index: null, unit: 0,
    hovered: null, locked: null, show3d: false, appearance: null,
    showDimensions: false, officialPins: null,
    viewerModule: null, viewer: null, viewerLoading: false,
    generation: 0
  };

  /* 2D 舞台：滚轮以光标为中心缩放、拖动平移、双击复位（Workbench attachPanZoom）。
     单击动作延时 240ms 执行、双击取消，避免与双击复位冲突
     （PCB 格单击空白切 3D、单击焊盘锁定，原理图单击引脚锁定/空白解锁）。 */
  function makeStage(stageEl, svgEl, gridEl, callbacks) {
    var view = null, fitScale = 1, bounds = null, userAdjusted = false;
    var drag = null, clickTimer = 0;

    function size() { return { w: stageEl.clientWidth, h: stageEl.clientHeight }; }
    function apply() {
      var s = size();
      if (!view) {
        // setData 时尺寸未就绪、又错过了 resize 通知时，在这里补 fit
        view = resizeView(view, userAdjusted, bounds, s.w, s.h);
        if (view) fitScale = view.scale;
      }
      if (!view || !s.w || !s.h) return;
      svgEl.setAttribute("viewBox", viewBoxFor(view, s.w, s.h));
      svgEl.setAttribute("preserveAspectRatio", "none");
      var step = gridStepFor(view.scale);
      var major = step * view.scale, minor = major / 5;
      var origin = worldToScreen(view, s.w, s.h, 0, 0);
      gridEl.style.backgroundSize =
        major + "px " + major + "px, " + major + "px " + major + "px, " +
        minor + "px " + minor + "px, " + minor + "px " + minor + "px";
      gridEl.style.backgroundPosition =
        (origin.x % major) + "px " + (origin.y % major) + "px, " +
        (origin.x % major) + "px " + (origin.y % major) + "px, " +
        (origin.x % minor) + "px " + (origin.y % minor) + "px, " +
        (origin.x % minor) + "px " + (origin.y % minor) + "px";
      stageEl.classList.toggle("is-zoomed", view.scale > fitScale * 1.02);
      if (callbacks.onApply) callbacks.onApply(view, s.w, s.h);
    }
    function fit() {
      if (!bounds) return;
      userAdjusted = false;
      var s = size();
      if (!s.w || !s.h) return; // 尺寸就绪后由 resize/apply 补 fit
      view = fitView(bounds, s.w, s.h);
      fitScale = view.scale;
      apply();
    }
    function setContent(svgMarkup, contentBounds, keepView) {
      bounds = contentBounds;
      if (!keepView) { view = null; userAdjusted = false; } // 不沿用上一颗元件的视图取景
      svgEl.innerHTML = svgMarkup;
      svgEl.removeAttribute("hidden"); // SVGElement 无 hidden IDL 属性，赋值不移除属性
      gridEl.hidden = false;
      stageEl.classList.remove("is-disabled");
      // 先给包围盒兜底取景，尺寸就绪时 fit 再覆盖
      if (keepView && view) { apply(); return; }
      svgEl.setAttribute("viewBox", boundsViewBox(bounds));
      svgEl.setAttribute("preserveAspectRatio", "xMidYMid meet");
      fit();
    }
    function clearContent() {
      bounds = null; view = null; userAdjusted = false;
      svgEl.innerHTML = "";
      svgEl.setAttribute("hidden", "");
      gridEl.hidden = false; // 空状态也铺网格纸，不留一块纯色底
      stageEl.classList.add("is-disabled");
      stageEl.classList.remove("is-zoomed", "is-pin-hover");
    }
    function cancelPendingClick() {
      if (clickTimer) { clearTimeout(clickTimer); clickTimer = 0; }
    }

    stageEl.addEventListener("wheel", function (event) {
      if (!view) return;
      event.preventDefault();
      var rect = stageEl.getBoundingClientRect();
      var factor = event.deltaY < 0 ? 1.18 : 1 / 1.18;
      view = zoomViewAt(view, rect.width, rect.height,
        event.clientX - rect.left, event.clientY - rect.top,
        factor, fitScale * 0.25, fitScale * 24);
      userAdjusted = true;
      apply();
    }, { passive: false });

    stageEl.addEventListener("pointerdown", function (event) {
      if (!view || event.button !== 0) return;
      drag = { x: event.clientX, y: event.clientY, view: view, moved: false, target: event.target };
    });
    stageEl.addEventListener("pointermove", function (event) {
      if (drag) {
        var dx = event.clientX - drag.x, dy = event.clientY - drag.y;
        if (!drag.moved && Math.hypot(dx, dy) > 4) {
          drag.moved = true;
          stageEl.setPointerCapture(event.pointerId);
          stageEl.classList.add("is-dragging");
          cancelPendingClick();
        }
        if (drag.moved) {
          view = { cx: drag.view.cx - dx / drag.view.scale, cy: drag.view.cy + dy / drag.view.scale, scale: drag.view.scale };
          userAdjusted = true;
          apply();
          return;
        }
      }
      if (view && callbacks.onHover) callbacks.onHover(event);
    });
    stageEl.addEventListener("pointerup", function (event) {
      if (!drag) return;
      var wasDrag = drag.moved, target = drag.target;
      drag = null;
      stageEl.classList.remove("is-dragging");
      if (wasDrag || !view || event.button !== 0) return;
      cancelPendingClick();
      clickTimer = setTimeout(function () {
        clickTimer = 0;
        if (callbacks.onClick) callbacks.onClick(target, event);
      }, 240);
    });
    stageEl.addEventListener("pointercancel", function () {
      drag = null;
      stageEl.classList.remove("is-dragging");
    });
    stageEl.addEventListener("pointerleave", function () {
      if (callbacks.onHover) callbacks.onHover(null);
    });
    stageEl.addEventListener("dblclick", function (event) {
      cancelPendingClick();
      if (view) { event.preventDefault(); fit(); }
    });
    /* 尺寸变化：没手动缩放/平移过就按新尺寸重 fit（setData 时舞台
       可能为 0/极小，之后尺寸正常必须恢复取景，不能只 apply 旧 scale）。 */
    function onResize() {
      var s = size();
      var next = resizeView(view, userAdjusted, bounds, s.w, s.h);
      if (next !== view) { view = next; if (view) fitScale = view.scale; }
      apply();
    }
    if (typeof ResizeObserver !== "undefined") {
      new ResizeObserver(onResize).observe(stageEl);
    }
    if (typeof window !== "undefined" && window.addEventListener) {
      window.addEventListener("resize", onResize);
    }
    return {
      setContent: setContent, clearContent: clearContent, fit: fit, apply: apply,
      cancelPendingClick: cancelPendingClick,
      getView: function () { return view; },
      getSize: size
    };
  }

  function closestNumber(target) {
    var node = target && target.closest ? target.closest("[data-number]") : null;
    if (!node || !node.getAttribute("data-number")) return null;
    return node.getAttribute("data-number");
  }

  var symbolStage = makeStage(els.symbolStage, els.symbolSvg, els.symbolGrid, {
    onHover: function (event) { setHovered(event ? closestNumber(event.target) : null, "symbol"); },
    onClick: function (target) {
      var number = closestNumber(target);
      if (number) toggleLock(number); else setLocked(null);
    }
  });
  var fpStage = makeStage(els.fpStage, els.fpSvg, els.fpGrid, {
    onHover: function (event) { setHovered(event ? closestNumber(event.target) : null, "footprint"); },
    onClick: function (target) {
      var number = closestNumber(target);
      if (number) toggleLock(number);
      else if (hasModel()) setShow3d(true);
      else setLocked(null);
    },
    // 缩放/平移后尺寸标注要按新比例重画，字号才保持恒定 px
    onApply: function () { renderDimensions(); }
  });

  /* 尺寸标注层：与封装 SVG 共用 viewBox，字号按当前 scale 换算成世界单位。
     注意 SVGElement 没有 hidden IDL 属性，赋值不会移除属性，必须用
     setAttribute/removeAttribute（同 makeStage 里 svgEl 的处理）。 */
  function renderDimensions() {
    if (!els.fpDims) return;
    var fp = state.data ? state.data.Footprint : null;
    var view = fpStage.getView();
    var on = state.showDimensions && !state.show3d && !!fp && !!view;
    if (!on) {
      els.fpDims.setAttribute("hidden", "");
      els.fpDims.innerHTML = "";
      return;
    }
    els.fpDims.removeAttribute("hidden");
    els.fpDims.setAttribute("viewBox", els.fpSvg.getAttribute("viewBox") || "");
    els.fpDims.setAttribute("preserveAspectRatio", "none");
    els.fpDims.innerHTML = buildDimensionSvg(fp, view.scale);
  }
  function setShowDimensions(show) {
    state.showDimensions = !!show;
    try { localStorage.setItem("librarysearch.showDimensions", state.showDimensions ? "1" : "0"); } catch (e) { /* 忽略 */ }
    if (els.dimensionToggle) els.dimensionToggle.setAttribute("aria-pressed", state.showDimensions ? "true" : "false");
    renderDimensions();
  }
  try { state.showDimensions = localStorage.getItem("librarysearch.showDimensions") === "1"; } catch (e) { /* 忽略 */ }
  if (els.dimensionToggle) {
    els.dimensionToggle.setAttribute("aria-pressed", state.showDimensions ? "true" : "false");
    els.dimensionToggle.addEventListener("click", function () { setShowDimensions(!state.showDimensions); });
  }

  function units() { return state.data && state.data.Symbol ? arr(state.data.Symbol.Units) : []; }
  function unitCount() {
    var official = state.data && state.data.Official ? arr(state.data.Official.Symbols).length : 0;
    return Math.max(units().length, official);
  }
  function hasModel() {
    var m = state.data && state.data.Model3d;
    return !!(m && arr(m.Vertices).length && arr(m.Faces).length);
  }

  // 预览只画图形：位号与型号在标题栏和详情页已有，默认不画。
  var previewOptions = { hideLabels: true };

  function renderSymbol(keepView) {
    var list = units();
    var unit = list[state.unit] || null;
    var official = state.data ? officialSymbolContent(state.data, state.unit, state.appearance, previewOptions) : null;
    state.officialPins = official ? official.pins : null;
    if (official) {
      symbolStage.setContent(official.markup, official.bounds, keepView);
      els.symbolStatus.hidden = true;
      els.symbolHint.hidden = false;
    } else if (unit) {
      symbolStage.setContent(buildSymbolSvg(unit, state.unit, state.appearance, previewOptions),
        symbolBounds(unit, previewOptions), keepView);
      els.symbolStatus.hidden = true;
      els.symbolHint.hidden = false;
    } else {
      symbolStage.clearContent();
      els.symbolStatus.textContent = state.data ? "该元件暂无原理图符号" : els.symbolStatus.textContent;
      els.symbolStatus.hidden = false;
      els.symbolHint.hidden = true;
    }
    var count = unitCount();
    els.unitNav.hidden = count <= 1;
    if (count > 1) {
      els.unitPart.textContent = unitLabel(state.unit, count);
      els.unitNav.title = "多单元器件（共 " + count + " 个单元）：切换查看各单元符号";
    }
    els.unitPrev.disabled = state.unit <= 0;
    els.unitNext.disabled = state.unit >= count - 1;
    var name = state.data && state.data.Symbol ? state.data.Symbol.Name : "";
    els.symbolCaption.textContent = "原理图" + (name ? " · " + name : "");
    els.symbolMetrics.hidden = !unit;
    if (unit) {
      var b = symbolBounds(unit);
      els.symbolMetrics.textContent = b.width.toFixed(2) + " × " + b.height.toFixed(2) + " mm";
    }
    // 舞台底色走 CSS 网格纸（--drawing-symbol），不再按外观 Background
    // 内联填白——那正是符号周围纯白块的来源之一。
  }

  function renderFootprint() {
    var fp = state.data ? state.data.Footprint : null;
    if (fp) {
      fpStage.setContent(buildFootprintSvg(fp), footprintViewBounds(fp));
      els.fpStatus.hidden = true;
      els.fpHint.hidden = state.show3d;
    } else {
      fpStage.clearContent();
      els.fpStatus.textContent = state.data ? "该元件暂无 PCB 封装" : els.fpStatus.textContent;
      els.fpStatus.hidden = false;
      els.fpHint.hidden = true;
    }
    els.footprintCaption.textContent = "PCB 封装" + (fp && fp.Name ? " · " + fp.Name : "");
    els.fpMetrics.hidden = !fp || state.show3d;
    if (fp) {
      var b = footprintBounds(fp);
      els.fpMetrics.textContent = b.width.toFixed(2) + " × " + b.height.toFixed(2) + " mm";
    }
    updateToggle3d();
  }

  /* 3D 切换按钮与控件显隐，同 Workbench sync3dViewButton / sync3dControlButtons：
     按钮在 2D 显示 3D(3)、在 3D 显示 2D(2)；透明度按钮只在 3D 出现，
     尺寸标注按钮只在 2D 出现。 */
  function updateToggle3d() {
    var ready = hasModel();
    var in3d = state.show3d;
    els.toggle3d.disabled = !ready && !in3d;
    els.toggle3d.setAttribute("aria-pressed", in3d ? "true" : "false");
    els.toggle3d.title = in3d
      ? "回到 2D 封装（快捷键 2，或点击 3D 空白处）"
      : (ready ? "切换到 3D 模型（快捷键 3）" : "该元件暂无 3D 模型");
    els.toggle3d.innerHTML = in3d
      ? "2D"
      : (state.viewerLoading
        ? '<span class="cad-3d-spinner"></span>3D'
        : (ready ? '3D<span class="cad-3d-ready-check" aria-hidden="true">✓</span>'
                 : '3D<span class="cad-3d-unavail-mark" aria-hidden="true">—</span>'));
    // 透明度只在 3D 有意义（Workbench：hidden = !in3d）
    if (els.boardOpacity) els.boardOpacity.hidden = !in3d;
    if (els.componentOpacity) els.componentOpacity.hidden = !in3d;
    if (els.exposureWrap) els.exposureWrap.hidden = !in3d;
    // 尺寸标注叠加在 2D 图上，3D 时隐藏
    if (els.dimensionToggle) els.dimensionToggle.hidden = in3d || !state.data || !state.data.Footprint;
    renderDimensions();
  }

  /* 交叉探测：hover 优先于锁定显示（同 Workbench renderPinCrossProbe）。 */
  function activePin() {
    return {
      number: state.hovered != null ? state.hovered : state.locked,
      locked: state.hovered == null && state.locked != null
    };
  }
  function renderProbe() {
    var active = activePin();
    var number = active.number, locked = active.locked;
    [els.symbolSvg, els.fpSvg].forEach(function (svg) {
      svg.querySelectorAll(".pin,.pad").forEach(function (node) {
        var hit = number != null && pinsMatch(node.getAttribute("data-number"), number);
        node.classList.toggle("is-hl", hit && !locked);
        node.classList.toggle("is-hl-locked", hit && locked);
      });
    });
    var symHl = els.symbolSvg.querySelector('[data-hl="symbol"]');
    if (symHl) symHl.innerHTML = number == null ? ""
      : state.officialPins ? officialHighlightSvg(state.officialPins, number, locked)
      : state.index ? symbolHighlightSvg(state.index, number, state.unit, locked) : "";
    var fpHl = els.fpSvg.querySelector('[data-hl="footprint"]');
    if (fpHl) fpHl.innerHTML = number != null && state.index
      ? footprintHighlightSvg(state.index, number, locked) : "";
    var text = number != null && state.index ? pinInfoText(state.index, number) : "";
    [els.symbolTip, els.fpTip].forEach(function (tip) {
      tip.hidden = !text;
      tip.textContent = text;
      tip.classList.toggle("locked", locked);
    });
    els.symbolStage.classList.toggle("is-pin-hover", number != null);
    els.fpStage.classList.toggle("is-pin-hover", number != null);
    if (state.viewer) state.viewer.setHighlightedPin(number, locked);
  }
  function setHovered(number, _source) {
    if (state.hovered === number) return;
    state.hovered = number;
    renderProbe();
  }
  function setLocked(number) {
    state.locked = number;
    if (number != null && state.index) {
      // 锁定引脚不在当前单元时自动跳到其所在单元（同 Workbench）
      var hit = probePin(state.index, number);
      if (hit.pins.length && !hit.pins.some(function (p) { return p.unit === state.unit; })) {
        state.unit = hit.pins[0].unit;
        renderSymbol();
      }
    }
    renderProbe();
  }
  function toggleLock(number) {
    setLocked(state.locked != null && pinsMatch(state.locked, number) ? null : number);
  }

  /* 3D：懒加载 preview3d/viewer.js（Three.js 打包），数据喂 Model3d 网格
     + Footprint 焊盘，不用 OCCT WASM/STEP worker。 */
  function disposeViewer() {
    if (state.viewer) { try { state.viewer.dispose(); } catch (e) { /* 忽略 */ } state.viewer = null; }
    els.viewport.innerHTML = "";
  }
  function setShow3d(show) {
    if (show === state.show3d) return;
    if (show && !hasModel()) return;
    state.show3d = show;
    var generation = state.generation;
    els.model.hidden = !show;
    els.fpStage.hidden = show;
    els.fpHint.hidden = show || !state.data;
    els.fpMetrics.hidden = show || !state.data;
    if (!show) {
      var viewer = state.viewer;
      state.viewer = null;
      if (viewer && viewer.animateToTop) {
        viewer.animateToTop(220).then(function () { try { viewer.dispose(); } catch (e) {} els.viewport.innerHTML = ""; });
      } else if (viewer) {
        try { viewer.dispose(); } catch (e) {}
        els.viewport.innerHTML = "";
      }
      els.modelStatus.textContent = "";
      fpStage.apply();
      updateToggle3d();
      renderProbe();
      return;
    }
    updateToggle3d();
    renderProbe();
    var model = state.data.Model3d;
    var size = arr(model.Size);
    els.modelStatus.textContent = size.length >= 3
      ? "拖动旋转 · 滚轮缩放 · 双击复位 · 点击空白回 2D　" +
        Number(size[0]).toFixed(2) + " × " + Number(size[1]).toFixed(2) + " × " + Number(size[2]).toFixed(2) + " mm" +
        (model.Truncated ? " · 面数已抽稀（源 " + model.SourceFaceCount + " 面）" : "")
      : "拖动旋转 · 滚轮缩放 · 双击复位 · 点击空白回 2D";
    state.viewerLoading = true;
    updateToggle3d();
    var load = state.viewerModule
      ? Promise.resolve(state.viewerModule)
      : import("./preview3d/viewer.js").then(function (mod) { state.viewerModule = mod; return mod; });
    load.then(function (mod) {
      if (generation !== state.generation || !state.show3d) return null;
      return mod.showModel(els.viewport, state.data, {
        // 3D 底色跟随深灰面板，不再浅灰硬接边（viewer 侧 scene.background
        // 需读此选项；未读时画布仍是其硬编码浅灰，见交付报告）。
        background: currentTheme.background,
        animateFromTop: true,
        highlightedPin: activePin().number,
        highlightedLocked: activePin().locked,
        onPadHover: function (number) { setHovered(number, "model3d"); },
        onPadClick: function (number) {
          // 与 2D 相同：单击延时执行，双击（复位视角）取消
          fpStage.cancelPendingClick();
          pendingModelClick = setTimeout(function () {
            pendingModelClick = 0;
            if (number) toggleLock(number);
            else setShow3d(false);
          }, 240);
        }
      });
    }).then(function (viewer) {
      state.viewerLoading = false;
      if (!viewer) { updateToggle3d(); return; }
      if (generation !== state.generation || !state.show3d) { viewer.dispose(); return; }
      state.viewer = viewer;
      applyOpacity(); applyExposure();
      updateToggle3d();
      renderProbe();
    }).catch(function (error) {
      state.viewerLoading = false;
      if (generation !== state.generation) return;
      els.modelStatus.textContent = "3D 预览加载失败：" + (error && error.message ? error.message : error);
      updateToggle3d();
    });
  }
  var pendingModelClick = 0;
  els.model.addEventListener("dblclick", function () {
    if (pendingModelClick) { clearTimeout(pendingModelClick); pendingModelClick = 0; }
  });
  els.toggle3d.addEventListener("click", function () { setShow3d(!state.show3d); });
  // Workbench 3D 透明度循环钮：PCB 板 (P) / 器件，档位含 45% 与 0%
  var opacityLevels = [1, 0.45, 0];
  var boardOpacityIndex = 0, componentOpacityIndex = 0;
  function applyOpacity() {
    if (els.boardOpacity) els.boardOpacity.textContent =
      "PCB " + Math.round(opacityLevels[boardOpacityIndex] * 100) + "%";
    if (els.componentOpacity) els.componentOpacity.textContent =
      "器件 " + Math.round(opacityLevels[componentOpacityIndex] * 100) + "%";
    if (state.viewer) {
      if (state.viewer.setBoardOpacity) state.viewer.setBoardOpacity(opacityLevels[boardOpacityIndex]);
      if (state.viewer.setComponentOpacity) state.viewer.setComponentOpacity(opacityLevels[componentOpacityIndex]);
    }
  }
  if (els.boardOpacity) els.boardOpacity.addEventListener("click", function () {
    boardOpacityIndex = (boardOpacityIndex + 1) % opacityLevels.length; applyOpacity();
  });
  if (els.componentOpacity) els.componentOpacity.addEventListener("click", function () {
    componentOpacityIndex = (componentOpacityIndex + 1) % opacityLevels.length; applyOpacity();
  });
  // 3D 曝光进度条（local.30，Sato 测试用）：0.20–2.00，默认 1.00，
  // 数值显示在滑杆右侧，调好可报数值定版。viewer 重建后 applyOpacity 同步。
  var exposureValue = 1;
  function applyExposure() {
    if (els.exposureValue) els.exposureValue.textContent = exposureValue.toFixed(2);
    if (state.viewer && state.viewer.setExposure) state.viewer.setExposure(exposureValue);
  }
  if (els.exposure) els.exposure.addEventListener("input", function () {
    exposureValue = parseFloat(els.exposure.value) || 1; applyExposure();
  });
  els.unitPrev.addEventListener("click", function () {
    if (state.unit > 0) { state.unit--; renderSymbol(); renderProbe(); }
  });
  els.unitNext.addEventListener("click", function () {
    if (state.unit < unitCount() - 1) { state.unit++; renderSymbol(); renderProbe(); }
  });
  document.addEventListener("keydown", function (event) {
    if (event.ctrlKey || event.altKey || event.metaKey) return;
    var tag = event.target && event.target.tagName;
    if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT") return;
    var k = String(event.key).toLowerCase();
    if (k === "3" && hasModel() && !state.show3d) setShow3d(true);
    else if (k === "2" && state.show3d) setShow3d(false);
    else if (k === "escape") { setLocked(null); setHovered(null); }
    else if (k === "d" && !state.show3d) setShowDimensions(!state.showDimensions);
    else if (k === "p" && state.show3d) {
      boardOpacityIndex = (boardOpacityIndex + 1) % opacityLevels.length; applyOpacity();
    }
    else if (k === "c" && state.show3d) {
      componentOpacityIndex = (componentOpacityIndex + 1) % opacityLevels.length; applyOpacity();
    }
  });

  function showStatus(text) {
    state.generation++;
    state.data = null; state.index = null;
    state.unit = 0; state.hovered = null; state.locked = null;
    if (state.show3d) { state.show3d = false; els.model.hidden = true; els.fpStage.hidden = false; }
    disposeViewer();
    symbolStage.clearContent();
    fpStage.clearContent();
    els.symbolStatus.textContent = text;
    els.fpStatus.textContent = text;
    els.symbolStatus.hidden = false;
    els.fpStatus.hidden = false;
    els.symbolHint.hidden = true;
    els.fpHint.hidden = true;
    els.symbolMetrics.hidden = true;
    els.fpMetrics.hidden = true;
    els.unitNav.hidden = true;
    els.code.textContent = "";
    els.symbolCaption.textContent = "原理图";
    els.footprintCaption.textContent = "PCB 封装";
    els.modelStatus.textContent = "";
    renderProbe();
    updateToggle3d();
  }

  /* ---------------- 分隔条：原理图 / PCB 封装宽度比例 ----------------
     比例写在 #cad-drawings 的 --split（百分比，15%–85%），持久化到 localStorage。
     指针拖动 + 键盘方向键（同 Workbench #cad-splitter 的可访问性做法）。 */
  var SPLIT_MIN = 0.25, SPLIT_MAX = 0.75, SPLIT_KEY = "librarysearch.split";
  function readSplit() {
    var raw = els.drawings ? els.drawings.style.getPropertyValue("--split") : "";
    var n = parseFloat(raw);
    return Number.isFinite(n) ? n / 100 : 0.5;
  }
  function setSplit(ratio, remember) {
    var r = Math.max(SPLIT_MIN, Math.min(SPLIT_MAX, Number(ratio)));
    if (!Number.isFinite(r)) r = 0.5;
    if (els.drawings) els.drawings.style.setProperty("--split", (Math.round(r * 1000) / 10) + "%");
    if (els.splitter) els.splitter.setAttribute("aria-valuenow", String(Math.round(r * 100)));
    if (remember) {
      try { localStorage.setItem(SPLIT_KEY, String(r)); } catch (e) { /* 忽略 */ }
      // 回报宿主持久化到 PanelLayout.PreviewSplitWidth
      try {
        if (global.chrome && global.chrome.webview)
          global.chrome.webview.postMessage({ split: Math.round(r * 1000) / 10 });
      } catch (e) { /* 忽略 */ }
    }
    return r;
  }
  try {
    var savedSplit = Number(localStorage.getItem(SPLIT_KEY));
    setSplit(Number.isFinite(savedSplit) && savedSplit > 0 ? savedSplit : 0.5, false);
  } catch (e) { setSplit(0.5, false); }
  if (els.splitter && els.drawings) {
    var splitDrag = null;
    els.splitter.addEventListener("pointerdown", function (event) {
      if (event.button !== 0) return;
      // delta 增量：记起点与起始比例，保留抓取偏移不跳变
      splitDrag = { id: event.pointerId, startX: event.clientX, startRatio: readSplit() };
      els.splitter.setPointerCapture(event.pointerId);
      els.splitter.classList.add("is-dragging");
      document.body.classList.add("is-splitting");
      event.preventDefault();
    });
    els.splitter.addEventListener("pointermove", function (event) {
      if (!splitDrag) return;
      var rect = els.drawings.getBoundingClientRect();
      if (rect.width > 0)
        setSplit(splitDrag.startRatio + (event.clientX - splitDrag.startX) / rect.width, false);
    });
    var endSplit = function () {
      if (!splitDrag) return;
      splitDrag = null;
      els.splitter.classList.remove("is-dragging");
      document.body.classList.remove("is-splitting");
      setSplit(readSplit(), true);
    };
    els.splitter.addEventListener("pointerup", endSplit);
    els.splitter.addEventListener("pointercancel", endSplit);
    els.splitter.addEventListener("dblclick", function () { setSplit(0.5, true); });
    els.splitter.addEventListener("keydown", function (event) {
      var steps = { ArrowLeft: -0.02, ArrowRight: 0.02, Home: SPLIT_MIN, End: SPLIT_MAX };
      if (!Object.prototype.hasOwnProperty.call(steps, event.key)) return;
      event.preventDefault();
      setSplit(readSplit() + steps[event.key], true);
    });
  }

  /* ---------------- 主题：背景色 + 强调色 → 语义变量 ----------------
     只改两个颜色，其余全部派生。必须用 CSSOM setProperty：
     CSP 的 style-src 只有 'self'，style="" 内联属性会被拦。 */
  var THEME_KEY = "librarysearch.theme";
  var currentTheme = { background: DEFAULT_THEME.background, accent: DEFAULT_THEME.accent };
  function applyTheme(background, accent, remember) {
    // 旧默认整对迁移到石墨定版（与宿主 UiTheme.Effective 一致）
    var bgLower = String(background).toLowerCase(), acLower = String(accent).toLowerCase();
    if (bgLower === "#1c1c1e" && (acLower === "#f2f2f0" || acLower === "#f5e0a8")) {
      background = "#1e1e20"; accent = "#e6d29b";
    } else if (bgLower === "#f5f5f4" && acLower === "#1c1c1e") {
      background = "#f4f4f1"; accent = "#b08d4f";
    }
    var theme = deriveTheme(background, accent);
    var root = document.documentElement;
    Object.keys(theme).forEach(function (name) {
      root.style.setProperty("--" + name, theme[name]);
    });
    currentTheme = { background: theme["background"], accent: theme["accent"] };
    if (remember) {
      try { localStorage.setItem(THEME_KEY, JSON.stringify(currentTheme)); } catch (e) { /* 忽略 */ }
    }
    return theme;
  }
  try {
    var savedTheme = JSON.parse(localStorage.getItem(THEME_KEY) || "null");
    if (savedTheme && savedTheme.background) applyTheme(savedTheme.background, savedTheme.accent, false);
    else applyTheme(DEFAULT_THEME.background, DEFAULT_THEME.accent, false);
  } catch (e) { applyTheme(DEFAULT_THEME.background, DEFAULT_THEME.accent, false); }

  /* 宿主 C# 接口（WebView2 ExecuteScriptAsync 调用）：
       LibrarySearchPreview.setData(jsonString)  converter --preview-geometry JSON
       LibrarySearchPreview.setStatus(text)      加载中/错误提示（两格同显）
       LibrarySearchPreview.clear()              回到“选择元件后显示预览”
       LibrarySearchPreview.setAppearance(json)  符号外观（经典=官方原图）
       LibrarySearchPreview.setTheme(json)       {background, accent} 或预设名
     setData 也接受已解析对象，便于调试。 */
  global.LibrarySearchPreview = {
    version: 1,
    ready: true,
    setData: function (json) {
      var data = json;
      try {
        if (typeof json === "string") data = JSON.parse(json);
      } catch (e) {
        showStatus("预览数据无效");
        return false;
      }
      if (!data || typeof data !== "object") { showStatus("预览数据无效"); return false; }
      state.generation++;
      state.data = data;
      state.index = buildPinIndex(data);
      state.unit = 0;
      state.hovered = null;
      state.locked = null;
      if (state.show3d) { state.show3d = false; els.model.hidden = true; els.fpStage.hidden = false; }
      disposeViewer();
      els.code.textContent = data.Code ? String(data.Code) : "";
      els.status.textContent = "";
      renderSymbol();
      renderFootprint();
      renderProbe();
      return true;
    },
    setAppearance: function (json) {
      var appearance = json;
      try { if (typeof json === "string") appearance = json ? JSON.parse(json) : null; }
      catch (e) { return false; }
      state.appearance = appearance || null;
      if (state.data) { renderSymbol(true); renderProbe(); }
      return true;
    },
    /* 主题：{background:"#rrggbb", accent:"#rrggbb"}，或预设名（Graphite /
       Midnight / Warm Dark / OLED Black / Light），或 {preset:"名字"}。
       传 null / {} 恢复默认。返回派生出的全部语义变量，供宿主层同步自身配色。 */
    setTheme: function (json) {
      var input = json;
      if (typeof json === "string") {
        // 预设名不是合法 JSON，解析失败要当成预设名而不是报错返回
        try { input = json ? JSON.parse(json) : null; }
        catch (e) { input = { preset: json }; }
      }
      var background = null, accent = null;
      if (typeof input === "string") input = { preset: input };
      if (input && typeof input === "object") {
        var preset = THEME_PRESETS[input.preset || input.Preset];
        if (preset) { background = preset.background; accent = preset.accent; }
        background = input.background || input.Background || background;
        accent = input.accent || input.Accent || accent;
      }
      return applyTheme(background || DEFAULT_THEME.background, accent || DEFAULT_THEME.accent, true);
    },
    getTheme: function () { return { background: currentTheme.background, accent: currentTheme.accent }; },
    /* 中间分隔比例（百分比 25–75），宿主 PanelLayout 下发。 */
    setSplit: function (percent) {
      var n = Number(percent);
      if (Number.isFinite(n)) setSplit(n / 100, false);
    },
    themePresets: function () { return JSON.parse(JSON.stringify(THEME_PRESETS)); },
    setStatus: function (text) { showStatus(text ? String(text) : "选择元件后显示预览"); },
    clear: function () { showStatus("选择元件后显示预览"); }
  };
  try { if (global.chrome && global.chrome.webview) global.chrome.webview.postMessage({ ready: true }); } catch (e) {}
})(typeof window !== "undefined" ? window : globalThis);