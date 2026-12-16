// LibrarySearch 3D 预览渲染器。
//
// 渲染部分（PCB 基板/金焊盘/丝印/光照/OrbitControls/焊盘拾取高亮/相机动画）
// 抄 LCSC Workbench（ufuksimsek/lcsc-workbench，MIT）
// panel/preview3d/viewer.mjs，字段名适配 converter --preview-geometry
// 几何 JSON（plugin/src/PreviewPane.cs DTO，mm、Y 向上）。
//
// 与 Workbench 的数据路线不同：Workbench 在浏览器里用 OCCT WASM 解析
// STEP、OBJLoader 解析 OBJ；本页直接吃 converter 已三角化的
// Model3d{Vertices,Faces,Materials,Placement} 网格 + Footprint 焊盘，
// 不带 OCCT WASM / STEP worker。Model3d 顶点以包围盒中心为原点
// （converter preview.rs）；Placement{Translation,Rotation,Projection}
// 给出源 SVGNODE 的对位：先按 c_rotation 旋转（Rx→Ry→Rz 应用序，
// 同 converter 的 AD 放置与 Workbench OBJ normalize 的 Euler "ZYX"），
// 再平移使旋转后包围盒 XY 中心落在 Translation XY（源 3D 外形
// 投影中心，无投影时 c_origin）、最低点落在 Translation Z
// （源 z，贴片件为 0 即坐在基板顶面 z=-0.02 上方，通孔件可为负）。
// 无 Placement 的旧数据回退到中心对原点、底面 z=0。
//
// 打包：见 ../README.md（esbuild --bundle --minify --format=esm）。
import {
    ACESFilmicToneMapping, Box3, BufferGeometry, BufferAttribute, Color, CylinderGeometry,
    DirectionalLight, DoubleSide, Euler, ExtrudeGeometry, Group, HemisphereLight, MathUtils, Mesh,
    MeshBasicMaterial, MeshStandardMaterial, Path, PerspectiveCamera, PMREMGenerator, Raycaster, Scene,
    Shape, SRGBColorSpace, Vector2, Vector3, WebGLRenderer
} from "three";
import { OrbitControls } from "three/addons/controls/OrbitControls.js";
import { RoomEnvironment } from "three/addons/environments/RoomEnvironment.js";

/* local.28 3D 光照按成熟 Three.js 产品/PCB 预览做法，不照
   Workbench 叠满（env 全强+Ambient .55+Hemi .75+Key 1.35+Fill .65
   +曝光 1.08 是发白根源）：
   - MakeStack PCBA Inspector：PMREM RoomEnvironment 环境光 +
     DirectionalLight 深度
     https://makestack.phinalabs.com/stack/web-gerber-viewer/
   - 成熟渲染设计：ACES 曝光 1.0、RoomEnvironment IBL、删
     AmbientLight（env 替代）、单 DirectionalLight 1.2
     https://github.com/al4st41r/openeditablebimformat/blob/HEAD/docs/superpowers/specs/2026-03-16-rendering-quality-design.md
   - 产品查看器：RoomEnvironment + 一盏 directional，
     hemi/ambient 只抬暗部，曝光 1.0
     https://dubralex.com/blog/lighting-3d-products-for-the-web
   - studio 配方 envMapIntensity 0.6、曝光 1.0
     https://www.skillleaderboard.com/skill/feimacode/3d-scene-2d72e19a578a
   落地：ambient 0（不建 AmbientLight）、hemisphere .25 只抬暗部、
   key 1.2、fill .4、exposure 1.0、environmentIntensity 1、
   envMapIntensity .6。 */
export const LIGHTING = {
    ambient: 0, hemisphere: 0.25, key: 1.2, fill: 0.4,
    exposure: 1.0, environmentIntensity: 1, envMapIntensity: 0.6,
};
const BOARD_THICKNESS = 1.6;
const BOARD_TOP_Z = -0.02;
const BOARD_BOTTOM_Z = BOARD_TOP_Z - BOARD_THICKNESS;
const PAD_THICKNESS = 0.04;
const SILK_TOP_Z = 0.025;
const SILK_BOTTOM_Z = BOARD_BOTTOM_Z - 0.025;

// EasyEDA 层号：1 顶铜 2 底铜 3 顶丝印 4 底丝印 11 多层 13-15 装配
const LAYER = { TOP: 1, BOTTOM: 2, TOP_SILK: 3, BOTTOM_SILK: 4, MULTI: 11 };

function finiteVec(value, length) {
    if (!Array.isArray(value) || value.length < length) return null;
    const out = value.slice(0, length).map(Number);
    return out.every(Number.isFinite) ? out : null;
}

// Model3d.Placement 归一化；缺失/无效返回 null（旧数据回退居中放置）。
export function modelPlacement(model) {
    const placement = model && model.Placement;
    if (!placement) return null;
    const translation = finiteVec(placement.Translation, 3);
    const rotation = finiteVec(placement.Rotation, 3);
    if (!translation || !rotation) return null;
    let projection = null;
    if (Array.isArray(placement.Projection) && placement.Projection.length >= 2) {
        const min = finiteVec(placement.Projection[0], 2);
        const max = finiteVec(placement.Projection[1], 2);
        if (min && max && max[0] > min[0] && max[1] > min[1]) projection = [min, max];
    }
    return { translation, rotation, projection };
}

// 点绕 X、再 Y、再 Z 轴旋转（度）。应用序与 converter
// step_bounds_3d 的 AD 放置约定一致，等价于 Three Euler(rx,ry,rz,"ZYX")
// 的矩阵 Rz·Ry·Rx，也同 Workbench addObj 的 normalize 旋转。
export function rotatePoint(point, rotationDeg) {
    const [rx, ry, rz] = rotationDeg.map(v => MathUtils.degToRad(v || 0));
    const [x, y, z] = point;
    const y1 = Math.cos(rx) * y - Math.sin(rx) * z;
    const z1 = Math.sin(rx) * y + Math.cos(rx) * z;
    const x2 = Math.cos(ry) * x + Math.sin(ry) * z1;
    const z2 = -Math.sin(ry) * x + Math.cos(ry) * z1;
    return [
        Math.cos(rz) * x2 - Math.sin(rz) * y1,
        Math.sin(rz) * x2 + Math.cos(rz) * y1,
        z2,
    ];
}

// 模型放置后的包围盒与变换：旋转后按 Placement 对齐中心/底面；
// 无 Placement 时中心对原点、底面抬到 z=0（旧行为）。
// 返回 {rotation, offset, min, max, center, size}（mm，封装坐标）。
export function placedModelBounds(model) {
    const vertices = (model && model.Vertices) || [];
    const placement = modelPlacement(model);
    const rotation = placement ? placement.rotation : [0, 0, 0];
    const min = [Infinity, Infinity, Infinity];
    const max = [-Infinity, -Infinity, -Infinity];
    for (const vertex of vertices) {
        const v = finiteVec(vertex, 3);
        if (!v) continue;
        const p = rotatePoint(v, rotation);
        for (let axis = 0; axis < 3; axis++) {
            min[axis] = Math.min(min[axis], p[axis]);
            max[axis] = Math.max(max[axis], p[axis]);
        }
    }
    if (!Number.isFinite(min[0])) return null;
    const offset = placement
        ? [
            placement.translation[0] - (min[0] + max[0]) / 2,
            placement.translation[1] - (min[1] + max[1]) / 2,
            placement.translation[2] - min[2],
        ]
        : [-(min[0] + max[0]) / 2, -(min[1] + max[1]) / 2, -min[2]];
    const placedMin = min.map((v, axis) => v + offset[axis]);
    const placedMax = max.map((v, axis) => v + offset[axis]);
    return {
        rotation,
        offset,
        min: placedMin,
        max: placedMax,
        center: placedMin.map((v, axis) => (v + placedMax[axis]) / 2),
        size: placedMin.map((v, axis) => placedMax[axis] - v),
    };
}

function isSilkOrFab(layer) {
    const value = Number(layer);
    return value === LAYER.TOP_SILK || value === LAYER.BOTTOM_SILK ||
        (value >= 13 && value <= 15);
}

// 基板范围只按封装几何（焊盘/孔/丝印/装配层图形 + 源 3D 外形投影）
// 加边距，不按放置后的模型包围盒，避免模型外伸或旧数据错位把基板
// 撑大；边距同 Workbench：最大跨度 18%，钳 1.2–3.5mm。
export function footprintBoardBounds(footprint, projection) {
    if (!footprint) return null;
    let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
    const expand = (x, y, pad = 0) => {
        if (!Number.isFinite(x) || !Number.isFinite(y)) return;
        minX = Math.min(minX, x - pad);
        maxX = Math.max(maxX, x + pad);
        minY = Math.min(minY, y - pad);
        maxY = Math.max(maxY, y + pad);
    };
    for (const p of footprint.Pads || []) {
        expand(p.X, p.Y, Math.hypot(p.Width || 0, p.Height || 0) / 2);
        if (Array.isArray(p.Points)) {
            for (const point of p.Points) if (point && point.length >= 2) expand(point[0], point[1], 0.1);
        }
    }
    for (const h of footprint.Holes || []) expand(h.X, h.Y, (h.Diameter || 0) / 2);
    for (const line of [...(footprint.Tracks || []), ...(footprint.Arcs || [])]) {
        if (!isSilkOrFab(line.Layer)) continue;
        for (const point of line.Points || []) {
            if (point && point.length >= 2) expand(point[0], point[1], (Number(line.Width) || 0.15) / 2);
        }
    }
    for (const rect of footprint.Rectangles || []) {
        if (!isSilkOrFab(rect.Layer)) continue;
        const pad = (Number(rect.StrokeWidth) || 0.15) / 2;
        expand(rect.X, rect.Y, pad);
        expand(rect.X + (Number(rect.Width) || 0), rect.Y + (Number(rect.Height) || 0), pad);
    }
    for (const circle of footprint.Circles || []) {
        if (!isSilkOrFab(circle.Layer)) continue;
        expand(circle.X, circle.Y, (Number(circle.Radius) || 0) + (Number(circle.Width) || 0.15) / 2);
    }
    const hasFootprint = Number.isFinite(minX);
    if (projection) {
        const [[px0, py0], [px1, py1]] = projection;
        // 投影明显大于封装本体时视为源数据异常，不拿它撑基板
        // （本体仍由相机 fit 保证不裁剪）。
        const spanX = hasFootprint ? maxX - minX : 0;
        const spanY = hasFootprint ? maxY - minY : 0;
        if (!hasFootprint || (px1 - px0 <= spanX + 10 && py1 - py0 <= spanY + 10)) {
            expand(px0, py0);
            expand(px1, py1);
        }
    }
    if (!Number.isFinite(minX)) return null;
    const spanX = Math.max(1, maxX - minX);
    const spanY = Math.max(1, maxY - minY);
    const margin = Math.max(1.2, Math.min(3.5, Math.max(spanX, spanY) * 0.18));
    return {
        minX, maxX, minY, maxY, spanX, spanY, margin,
        boardW: spanX + margin * 2,
        boardH: spanY + margin * 2,
        boardCx: (minX + maxX) / 2,
        boardCy: (minY + maxY) / 2,
    };
}

// 包围球相机距离：按垂直/水平 FOV 中较小者 fit，窄窗格不裁剪。
export function cameraFitDistance(size, fovDeg, aspect) {
    const radius = Math.hypot(size[0] || 0, size[1] || 0, size[2] || 0) / 2;
    if (!(radius > 0)) return 1;
    const vFov = MathUtils.degToRad(fovDeg);
    const hFov = 2 * Math.atan(Math.tan(vFov / 2) * Math.max(0.1, aspect || 1));
    return radius / Math.sin(Math.min(vFov, hFov) / 2) * 1.05;
}

function roundedRectShape(w, h, r) {
    const shape = new Shape();
    const hw = w / 2, hh = h / 2;
    const rad = Math.max(0, Math.min(r, hw - 1e-4, hh - 1e-4));
    if (rad <= 1e-4) {
        shape.moveTo(-hw, -hh);
        shape.lineTo(hw, -hh);
        shape.lineTo(hw, hh);
        shape.lineTo(-hw, hh);
        shape.closePath();
        return shape;
    }
    shape.moveTo(-hw + rad, -hh);
    shape.lineTo(hw - rad, -hh);
    shape.absarc(hw - rad, -hh + rad, rad, -Math.PI / 2, 0, false);
    shape.lineTo(hw, hh - rad);
    shape.absarc(hw - rad, hh - rad, rad, 0, Math.PI / 2, false);
    shape.lineTo(-hw + rad, hh);
    shape.absarc(-hw + rad, hh - rad, rad, Math.PI / 2, Math.PI, false);
    shape.lineTo(-hw, -hh + rad);
    shape.absarc(-hw + rad, -hh + rad, rad, Math.PI, Math.PI * 1.5, false);
    shape.closePath();
    return shape;
}

function stadiumPath(w, h, cx = 0, cy = 0, rotRad = 0) {
    const path = new Path();
    const r = Math.min(w, h) / 2;
    const steps = 16;
    const pts = [];
    if (Math.abs(w - h) < 1e-3) {
        for (let i = 0; i < steps; i++) {
            const a = (i / steps) * Math.PI * 2;
            pts.push([Math.cos(a) * r, Math.sin(a) * r]);
        }
    } else if (w > h) {
        const dx = (w - h) / 2;
        for (let i = 0; i <= steps / 2; i++) {
            const a = -Math.PI / 2 + (i / (steps / 2)) * Math.PI;
            pts.push([dx + Math.cos(a) * r, Math.sin(a) * r]);
        }
        for (let i = 0; i <= steps / 2; i++) {
            const a = Math.PI / 2 + (i / (steps / 2)) * Math.PI;
            pts.push([-dx + Math.cos(a) * r, Math.sin(a) * r]);
        }
    } else {
        const dy = (h - w) / 2;
        for (let i = 0; i <= steps / 2; i++) {
            const a = (i / (steps / 2)) * Math.PI;
            pts.push([Math.cos(a) * r, dy + Math.sin(a) * r]);
        }
        for (let i = 0; i <= steps / 2; i++) {
            const a = Math.PI + (i / (steps / 2)) * Math.PI;
            pts.push([Math.cos(a) * r, -dy + Math.sin(a) * r]);
        }
    }
    const cos = Math.cos(rotRad), sin = Math.sin(rotRad);
    pts.forEach(([px, py], index) => {
        const rx = cx + px * cos - py * sin;
        const ry = cy + px * sin + py * cos;
        if (index === 0) path.moveTo(rx, ry);
        else path.lineTo(rx, ry);
    });
    path.closePath();
    return path;
}

function pinTokens(value) {
    return String(value || "").toUpperCase().split(/[,/\s]+/).filter(Boolean);
}

function pinsMatch(a, b) {
    const sa = String(a || "").trim().toUpperCase();
    const sb = String(b || "").trim().toUpperCase();
    if (!sa || !sb) return false;
    if (sa === sb) return true;
    const ta = pinTokens(sa);
    const tb = pinTokens(sb);
    return ta.some(x => tb.includes(x));
}

// pad 为 PreviewPad DTO：Number/X/Y/Width/Height/Shape(大写)/Rotation(度，Y 向上)/
// HoleDiameter/HoleLength/SlotAngle/Layer/Plated/Points(世界坐标)
function makePadShape(pad, grow = 0) {
    const w = Math.max(0.05, (Number(pad.Width) || 0) + grow * 2);
    const h = Math.max(0.05, (Number(pad.Height) || 0) + grow * 2);
    const shapeName = String(pad.Shape || "RECT").toUpperCase();
    if (Array.isArray(pad.Points) && pad.Points.length >= 3) {
        const clean = [];
        for (const point of pad.Points) {
            if (!point || point.length < 2) continue;
            let lx = point[0] - pad.X, ly = point[1] - pad.Y;
            if (grow) {
                lx *= 1 + grow / Math.max(0.25, (Number(pad.Width) || 0) / 2);
                ly *= 1 + grow / Math.max(0.25, (Number(pad.Height) || 0) / 2);
            }
            const prev = clean[clean.length - 1];
            if (!prev || Math.hypot(lx - prev[0], ly - prev[1]) > 1e-4) clean.push([lx, ly]);
        }
        if (clean.length > 2 && Math.hypot(clean[0][0] - clean[clean.length - 1][0], clean[0][1] - clean[clean.length - 1][1]) <= 1e-4) {
            clean.pop();
        }
        if (clean.length >= 3) {
            const shape = new Shape();
            clean.forEach(([lx, ly], i) => (i === 0 ? shape.moveTo(lx, ly) : shape.lineTo(lx, ly)));
            shape.closePath();
            return shape;
        }
    }
    if (shapeName === "ELLIPSE" || shapeName === "CIRCLE") {
        const shape = new Shape();
        shape.absellipse(0, 0, w / 2, h / 2, 0, Math.PI * 2, false, 0);
        return shape;
    }
    if (shapeName === "OVAL") {
        return roundedRectShape(w, h, Math.min(w, h) / 2);
    }
    return roundedRectShape(w, h, Math.min(w, h) * 0.04);
}

// lines 为 PreviewPolyline[]（Tracks/Arcs，Points 已离散），z 为贴面高度
function buildSilkscreenMesh(lines, z, material) {
    const positions = [];
    const normals = [];
    const indices = [];
    const nz = z >= 0 ? 1 : -1;

    const pushTri = (ax, ay, bx, by, cx, cy) => {
        const base = positions.length / 3;
        positions.push(ax, ay, z, bx, by, z, cx, cy, z);
        normals.push(0, 0, nz, 0, 0, nz, 0, 0, nz);
        if (nz > 0) indices.push(base, base + 1, base + 2);
        else indices.push(base, base + 2, base + 1);
    };

    const addCap = (cx, cy, r) => {
        const segs = 8;
        for (let i = 0; i < segs; i++) {
            const a0 = (i / segs) * Math.PI * 2;
            const a1 = ((i + 1) / segs) * Math.PI * 2;
            pushTri(cx, cy, cx + Math.cos(a0) * r, cy + Math.sin(a0) * r, cx + Math.cos(a1) * r, cy + Math.sin(a1) * r);
        }
    };

    const addSegment = (x1, y1, x2, y2, halfW) => {
        const dx = x2 - x1, dy = y2 - y1;
        const len = Math.hypot(dx, dy);
        if (len < 1e-5) {
            addCap(x1, y1, halfW);
            return;
        }
        const nx = (-dy / len) * halfW;
        const ny = (dx / len) * halfW;
        pushTri(x1 + nx, y1 + ny, x1 - nx, y1 - ny, x2 - nx, y2 - ny);
        pushTri(x1 + nx, y1 + ny, x2 - nx, y2 - ny, x2 + nx, y2 + ny);
    };

    for (const line of lines) {
        const pts = line && line.Points;
        if (!Array.isArray(pts) || pts.length < 2) continue;
        const width = Number(line.Width) > 0 ? Number(line.Width) : Number(line.StrokeWidth) || 0.15;
        const halfW = Math.max(0.05, Math.min(0.6, width / 2));
        for (let i = 0; i < pts.length - 1; i++) {
            addSegment(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], halfW);
            addCap(pts[i][0], pts[i][1], halfW);
        }
        addCap(pts[pts.length - 1][0], pts[pts.length - 1][1], halfW);
    }

    if (!positions.length) return null;
    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(new Float32Array(positions), 3));
    geometry.setAttribute("normal", new BufferAttribute(new Float32Array(normals), 3));
    geometry.setIndex(indices);
    return new Mesh(geometry, material);
}

function buildFootprintGroup(footprint, projection) {
    if (!footprint) return null;
    const pads = footprint.Pads || [];
    const holes = footprint.Holes || [];
    const lines = [...(footprint.Tracks || []), ...(footprint.Arcs || [])];
    if (!pads.length && !holes.length && !lines.length) return null;

    // 基板按封装几何 + 边距，不被放置后的模型包围盒撑大
    const bounds = footprintBoardBounds(footprint, projection);
    if (!bounds) return null;
    const { boardW, boardH, boardCx, boardCy } = bounds;
    const cornerR = Math.min(0.8, Math.min(boardW, boardH) * 0.08);

    const group = new Group();

    // Collect deduplicated drill holes for the PCB substrate cutout
    const boardHoles = [];
    const addBoardHole = (x, y, d, slot = 0, rot = 0, w = 0, h = 0) => {
        if (!(d > 0.08)) return;
        const lx = x - boardCx, ly = y - boardCy;
        const maxR = Math.max(d, slot) / 2;
        if (Math.abs(lx) + maxR >= boardW / 2 - 0.15 || Math.abs(ly) + maxR >= boardH / 2 - 0.15) return;
        for (const existing of boardHoles) {
            if (Math.hypot(existing.lx - lx, existing.ly - ly) < (existing.maxR + maxR) * 0.95) return;
        }
        boardHoles.push({ lx, ly, d, slot, rot, w, h, maxR });
    };
    for (const p of pads) {
        if ((p.HoleDiameter || 0) > 0.08) {
            addBoardHole(p.X, p.Y, p.HoleDiameter, p.HoleLength || 0, p.SlotAngle || 0, p.Width || 0, p.Height || 0);
        }
    }
    for (const h of holes) addBoardHole(h.X, h.Y, h.Diameter, 0, 0, h.Diameter, h.Diameter);

    // Build PCB board substrate with actual drilled holes
    const boardShape = roundedRectShape(boardW, boardH, cornerR);
    for (const bh of boardHoles) {
        const hw = bh.slot > bh.d ? (bh.w >= bh.h ? bh.slot : bh.d) : bh.d;
        const hh = bh.slot > bh.d ? (bh.w >= bh.h ? bh.d : bh.slot) : bh.d;
        boardShape.holes.push(stadiumPath(hw, hh, bh.lx, bh.ly, MathUtils.degToRad(bh.rot)));
    }
    const boardGeo = new ExtrudeGeometry(boardShape, { depth: BOARD_THICKNESS, bevelEnabled: false, curveSegments: 16 });
    const soldermaskMat = new MeshStandardMaterial({ color: 0x1b5e38, roughness: 0.48, metalness: 0.08, envMapIntensity: LIGHTING.envMapIntensity });
    const fr4EdgeMat = new MeshStandardMaterial({ color: 0x62744a, roughness: 0.72, metalness: 0.05, envMapIntensity: LIGHTING.envMapIntensity });
    const boardMesh = new Mesh(boardGeo, [soldermaskMat, fr4EdgeMat]);
    boardMesh.position.set(boardCx, boardCy, BOARD_BOTTOM_Z);
    boardMesh.renderOrder = 0;
    group.add(boardMesh);

    // Copper pads (ENIG gold finish) & plated barrels
    const padMat = new MeshStandardMaterial({ color: 0xd9b35c, roughness: 0.28, metalness: 0.82, envMapIntensity: LIGHTING.envMapIntensity });
    const barrelMat = new MeshStandardMaterial({ color: 0xc99f47, roughness: 0.34, metalness: 0.8, side: DoubleSide, envMapIntensity: LIGHTING.envMapIntensity });
    const hoverPadMat = new MeshBasicMaterial({ color: 0x00f0ff, toneMapped: false });
    const lockPadMat = new MeshBasicMaterial({ color: 0xffa600, toneMapped: false });
    const hoverBarrelMat = new MeshBasicMaterial({ color: 0x00f0ff, toneMapped: false, side: DoubleSide });
    const lockBarrelMat = new MeshBasicMaterial({ color: 0xffa600, toneMapped: false, side: DoubleSide });
    const padRecords = [];
    const padMeshes = [];
    const highlightGroup = new Group();
    highlightGroup.renderOrder = 6;
    group.add(highlightGroup);

    const makeRingBorderGeo = (pad, padShape, border, depth) => {
        const outer = makePadShape(pad, border);
        const innerPts = padShape.getPoints(16);
        if (innerPts.length >= 3) {
            const holePath = new Path();
            innerPts.forEach((pt, idx) => (idx === 0 ? holePath.moveTo(pt.x, pt.y) : holePath.lineTo(pt.x, pt.y)));
            holePath.closePath();
            outer.holes.push(holePath);
        }
        return new ExtrudeGeometry(outer, { depth, bevelEnabled: false, curveSegments: 16 });
    };

    for (const pad of pads) {
        const padNum = String(pad.Number || "").trim();
        const hole = Number(pad.HoleDiameter) || 0;
        const slot = Number(pad.HoleLength) || 0;
        const layer = Number(pad.Layer);
        const baseShape = makePadShape(pad);
        const shape = makePadShape(pad);
        const rotRad = MathUtils.degToRad(Number(pad.Rotation) || 0);
        if (hole > 0.08) {
            const minDim = Math.min(pad.Width || hole, pad.Height || hole);
            if (hole < minDim - 0.04) {
                const hw = slot > hole ? (pad.Width >= pad.Height ? slot : hole) : hole;
                const hh = slot > hole ? (pad.Width >= pad.Height ? hole : slot) : hole;
                shape.holes.push(stadiumPath(hw, hh, 0, 0, MathUtils.degToRad((Number(pad.SlotAngle) || 0) - (Number(pad.Rotation) || 0))));
            }
        }
        const padGeo = new ExtrudeGeometry(shape, { depth: PAD_THICKNESS, bevelEnabled: false, curveSegments: 16 });
        const meshes = [];
        const barrels = [];
        const placeRing = (zBase) => {
            const mesh = new Mesh(padGeo, padMat);
            mesh.position.set(pad.X, pad.Y, zBase);
            // Points 焊盘的形状已含世界朝向（makePadShape 相对中心），
            // 其余形状靠 Rotation 转到朝向
            mesh.rotation.z = Array.isArray(pad.Points) && pad.Points.length >= 3 ? 0 : rotRad;
            mesh.renderOrder = 2;
            mesh.userData.padNum = padNum;
            group.add(mesh);
            meshes.push(mesh);
            if (padNum) padMeshes.push(mesh);
        };
        if (layer === LAYER.TOP || layer === LAYER.MULTI) placeRing(-0.005);
        if (layer === LAYER.BOTTOM || layer === LAYER.MULTI) placeRing(BOARD_BOTTOM_Z - PAD_THICKNESS + 0.005);
        if (!meshes.length) placeRing(-0.005);

        if (layer === LAYER.MULTI && hole > 0.08 && pad.Plated !== false && !(slot > hole + 0.05)) {
            const barrelGeo = new CylinderGeometry(hole / 2, hole / 2, BOARD_THICKNESS + PAD_THICKNESS, 18, 1, true);
            barrelGeo.rotateX(Math.PI / 2);
            const barrel = new Mesh(barrelGeo, barrelMat);
            barrel.position.set(pad.X, pad.Y, (BOARD_TOP_Z + BOARD_BOTTOM_Z) / 2);
            barrel.renderOrder = 2;
            barrel.userData.padNum = padNum;
            group.add(barrel);
            barrels.push(barrel);
            if (padNum) padMeshes.push(barrel);
        }
        padRecords.push({ pad, padNum, baseShape, rotRad, meshes, barrels });
    }

    const clearHighlightMeshes = () => {
        while (highlightGroup.children.length) {
            const child = highlightGroup.children.pop();
            child.geometry?.dispose?.();
            child.material?.dispose?.();
        }
    };

    const setHighlightedPin = (pinNum, locked = false) => {
        clearHighlightMeshes();
        const activePadMat = locked ? lockPadMat : hoverPadMat;
        const activeBarrelMat = locked ? lockBarrelMat : hoverBarrelMat;
        const coreColor = locked ? 0xff9f00 : 0x00e5ff;
        const ringColor = locked ? 0xffe600 : 0x00ffff;
        let matched = false;
        for (const rec of padRecords) {
            const hit = Boolean(pinNum && rec.padNum && pinsMatch(rec.padNum, pinNum));
            for (const m of rec.meshes) m.material = hit ? activePadMat : padMat;
            for (const b of rec.barrels) b.material = hit ? activeBarrelMat : barrelMat;
            if (hit) {
                matched = true;
                const minDim = Math.max(0.25, Math.min(rec.pad.Width || 0.5, rec.pad.Height || 0.5));
                const border = Math.max(0.16, Math.min(0.42, minDim * 0.34));
                const depth = Math.max(0.16, Math.min(0.34, minDim * 0.28));
                const zBase = Number(rec.pad.Layer) === LAYER.BOTTOM
                    ? (BOARD_BOTTOM_Z - depth)
                    : -0.02;
                const rotZ = Array.isArray(rec.pad.Points) && rec.pad.Points.length >= 3 ? 0 : rec.rotRad;

                // Thick 3D neon border frame (visible from every angle and through opaque component bodies)
                const frameGeo = makeRingBorderGeo(rec.pad, rec.baseShape, border, depth);
                const frameMat = new MeshBasicMaterial({
                    color: ringColor,
                    toneMapped: false,
                    depthTest: false,
                    depthWrite: false,
                    transparent: true,
                    opacity: 0.94,
                });
                const frameMesh = new Mesh(frameGeo, frameMat);
                frameMesh.position.set(rec.pad.X, rec.pad.Y, zBase);
                frameMesh.rotation.z = rotZ;
                frameMesh.renderOrder = 8;

                // Vivid X-ray pad fill cap so hidden pads under IC packages glow unmistakably
                const xrayCapGeo = new ExtrudeGeometry(rec.baseShape, { depth: depth * 0.7, bevelEnabled: false, curveSegments: 16 });
                const xrayCapMat = new MeshBasicMaterial({
                    color: coreColor,
                    toneMapped: false,
                    depthTest: false,
                    depthWrite: false,
                    transparent: true,
                    opacity: 0.52,
                });
                const xrayCap = new Mesh(xrayCapGeo, xrayCapMat);
                xrayCap.position.set(rec.pad.X, rec.pad.Y, zBase);
                xrayCap.rotation.z = rotZ;
                xrayCap.renderOrder = 7;

                highlightGroup.add(xrayCap, frameMesh);
            }
        }
        return matched;
    };

    const disposeExtraMaterials = () => {
        clearHighlightMeshes();
        hoverPadMat.dispose();
        lockPadMat.dispose();
        hoverBarrelMat.dispose();
        lockBarrelMat.dispose();
    };

    // Silkscreen layers (renderOrder 3 so translucent PCB never tints silkscreen)
    const silkMat = new MeshStandardMaterial({ color: 0xf2f4f7, roughness: 0.55, metalness: 0.04, envMapIntensity: LIGHTING.envMapIntensity });
    const fabMat = new MeshStandardMaterial({ color: 0xaab7c4, roughness: 0.65, metalness: 0.04, envMapIntensity: LIGHTING.envMapIntensity });

    const topSilkMesh = buildSilkscreenMesh(lines.filter(l => Number(l.Layer) === LAYER.TOP_SILK), SILK_TOP_Z, silkMat);
    if (topSilkMesh) { topSilkMesh.renderOrder = 3; group.add(topSilkMesh); }

    const bottomSilkMesh = buildSilkscreenMesh(lines.filter(l => Number(l.Layer) === LAYER.BOTTOM_SILK), SILK_BOTTOM_Z, silkMat);
    if (bottomSilkMesh) { bottomSilkMesh.renderOrder = 3; group.add(bottomSilkMesh); }

    const fabMesh = buildSilkscreenMesh(
        lines.filter(l => Number(l.Layer) >= 13 && Number(l.Layer) <= 15), SILK_TOP_Z, fabMat);
    if (fabMesh) { fabMesh.renderOrder = 3; group.add(fabMesh); }

    // Workbench setBoardOpacity 原样：0% 隐藏基板且丝印转灰，45% 半透明
    const setBoardOpacity = (value) => {
        const alpha = Math.max(0, Math.min(1, Number(value)));
        if (alpha <= 0.01) {
            boardMesh.visible = false;
            silkMat.color.setHex(0x475569);
            fabMat.color.setHex(0x64748b);
            return;
        }
        boardMesh.visible = true;
        silkMat.color.setHex(0xf2f4f7);
        fabMat.color.setHex(0xaab7c4);
        const isTranslucent = alpha < 0.99;
        for (const mat of [soldermaskMat, fr4EdgeMat]) {
            mat.transparent = isTranslucent;
            mat.opacity = isTranslucent ? alpha : 1;
            mat.depthWrite = !isTranslucent;
            mat.needsUpdate = true;
        }
    };

    return { group, setBoardOpacity, setHighlightedPin, padMeshes, disposeExtraMaterials };
}

// Model3d 网格 → 按材质分组的非索引三角面（平面法线，STEP 式观感）。
// Faces 为 [i,j,k,materialIndex]，Materials 为 [r,g,b]（0–1）。
// 放置见 placedModelBounds：Euler "ZYX" 旋转 + 中心/底面对齐偏移。
export function buildModelGroup(model) {
    const vertices = model.Vertices || [];
    const faces = model.Faces || [];
    const materials = model.Materials || [];
    const byMaterial = new Map();
    for (const face of faces) {
        if (!face || face.length < 3) continue;
        const [a, b, c] = face;
        if (!(a >= 0 && b >= 0 && c >= 0 && a < vertices.length && b < vertices.length && c < vertices.length)) continue;
        const materialIndex = face.length > 3 ? face[3] : -1;
        if (!byMaterial.has(materialIndex)) byMaterial.set(materialIndex, []);
        const positions = byMaterial.get(materialIndex);
        for (const index of [a, b, c]) {
            const v = vertices[index] || [0, 0, 0];
            positions.push(Number(v[0]) || 0, Number(v[1]) || 0, Number(v[2]) || 0);
        }
    }
    if (!byMaterial.size) throw new Error("该元件暂无 3D 模型");
    const group = new Group();
    for (const [materialIndex, positions] of byMaterial) {
        const geometry = new BufferGeometry();
        geometry.setAttribute("position", new BufferAttribute(new Float32Array(positions), 3));
        geometry.computeVertexNormals();
        const rgb = materialIndex >= 0 && materialIndex < materials.length ? materials[materialIndex] : null;
        const material = new MeshStandardMaterial({
            color: rgb && rgb.length >= 3
                ? new Color().setRGB(rgb[0], rgb[1], rgb[2], SRGBColorSpace)
                : new Color(0x7a8fa8),
            /* 器件材质 roughness .45 / metalness .22；DoubleSide 防源 OBJ
               面片朝向不一致时正面被剔除、只剩内部鬼影 */
            roughness: 0.45, metalness: 0.22, envMapIntensity: LIGHTING.envMapIntensity,
            side: DoubleSide
        });
        const mesh = new Mesh(geometry, material);
        mesh.renderOrder = 4;
        group.add(mesh);
    }
    const placed = placedModelBounds(model);
    if (placed) {
        group.rotation.copy(new Euler(
            ...placed.rotation.map(v => MathUtils.degToRad(v)), "ZYX"));
        group.position.fromArray(placed.offset);
    }
    return group;
}

// container: 宿主 div；data: --preview-geometry JSON 对象；
// options: {animateFromTop, highlightedPin, highlightedLocked, onPadHover, onPadClick}
// 返回 {dispose, hasFootprint, setHighlightedPin, animateToTop}
export async function showModel(container, data, options = {}) {
    const model = data && data.Model3d;
    if (!model || !(model.Vertices || []).length || !(model.Faces || []).length) {
        throw new Error("该元件暂无 3D 模型");
    }

    const scene = new Scene();
    scene.background = new Color(options.background || 0x242426);
    const root = new Group();
    const cadGroup = buildModelGroup(model);
    root.add(cadGroup);

    const disposeGroup = (group) => {
        const disposedGeos = new Set();
        const disposedMats = new Set();
        group.traverse(object => {
            if (object.geometry && !disposedGeos.has(object.geometry)) {
                disposedGeos.add(object.geometry);
                object.geometry.dispose();
            }
            const mats = Array.isArray(object.material) ? object.material : [object.material];
            for (const material of mats) {
                if (material && !disposedMats.has(material)) {
                    disposedMats.add(material);
                    material.dispose();
                }
            }
        });
    };

    let renderer, controls, resize, envTexture, footprintRef;
    let onContextMenu, onDblClick, onControlStart, onPointerMove, onPointerLeave, onPointerDown, onPointerUp;
    let animFrame = 0;
    let finishAnim = null;
    const cancelAnimation = () => {
        if (animFrame) {
            cancelAnimationFrame(animFrame);
            animFrame = 0;
        }
        if (finishAnim) {
            const done = finishAnim;
            finishAnim = null;
            done();
        }
    };
    const dispose = () => {
        cancelAnimation();
        resize?.disconnect();
        if (renderer?.domElement) {
            if (onContextMenu) renderer.domElement.removeEventListener("contextmenu", onContextMenu);
            if (onDblClick) renderer.domElement.removeEventListener("dblclick", onDblClick);
            if (onPointerMove) renderer.domElement.removeEventListener("pointermove", onPointerMove);
            if (onPointerLeave) renderer.domElement.removeEventListener("pointerleave", onPointerLeave);
            if (onPointerDown) renderer.domElement.removeEventListener("pointerdown", onPointerDown);
            if (onPointerUp) renderer.domElement.removeEventListener("pointerup", onPointerUp);
        }
        if (controls && onControlStart) controls.removeEventListener("start", onControlStart);
        controls?.dispose();
        footprintRef?.disposeExtraMaterials?.();
        disposeGroup(root);
        envTexture?.dispose();
        renderer?.dispose();
        renderer?.forceContextLoss();
        renderer?.domElement.remove();
    };
    try {
        const cadBounds = new Box3().setFromObject(cadGroup);
        const cadSize = cadBounds.getSize(new Vector3()).length();
        if (!Number.isFinite(cadSize) || cadSize <= 0) throw new Error("3D 模型没有可见几何");

        const cadMaterialDefaults = new Map();
        cadGroup.traverse((object) => {
            if (!object.isMesh || !object.material) return;
            const mats = Array.isArray(object.material) ? object.material : [object.material];
            for (const mat of mats) {
                if (mat && !cadMaterialDefaults.has(mat)) {
                    cadMaterialDefaults.set(mat, {
                        transparent: Boolean(mat.transparent),
                        opacity: typeof mat.opacity === "number" ? mat.opacity : 1,
                        depthWrite: mat.depthWrite !== false,
                    });
                }
            }
        });
        const applyComponentOpacity = (value) => {
            const alpha = Math.max(0, Math.min(1, Number(value)));
            if (alpha <= 0.01) { cadGroup.visible = false; return; }
            cadGroup.visible = true;
            const isTranslucent = alpha < 0.99;
            for (const [mat, orig] of cadMaterialDefaults) {
                if (isTranslucent) {
                    mat.transparent = true;
                    mat.opacity = Math.min(orig.opacity, alpha);
                    mat.depthWrite = false;
                } else {
                    mat.transparent = orig.transparent;
                    mat.opacity = orig.opacity;
                    mat.depthWrite = orig.depthWrite;
                }
                mat.needsUpdate = true;
            }
        };
        if (options.componentOpacity !== undefined) applyComponentOpacity(options.componentOpacity);

        const placement = modelPlacement(model);
        const footprint = buildFootprintGroup(data.Footprint, placement?.projection);
        footprintRef = footprint;
        const footprintGroup = footprint?.group || null;
        if (footprintGroup) {
            if (options.boardOpacity !== undefined) footprint.setBoardOpacity(options.boardOpacity);
            if (options.highlightedPin) footprint.setHighlightedPin(options.highlightedPin, Boolean(options.highlightedLocked));
            root.add(footprintGroup);
        }

        // 相机按总包围盒（基板 + 本体）fit，取景中心取总包围盒中心，
        // 本体外伸出基板或高件也不会被裁剪。
        const totalBounds = new Box3().setFromObject(footprintGroup ? root : cadGroup);
        const totalSize = totalBounds.getSize(new Vector3());
        const size = totalSize.length();
        root.position.sub(totalBounds.getCenter(new Vector3()));

        scene.add(root, new HemisphereLight(0xffffff, 0xc8d2dc, LIGHTING.hemisphere));
        const keyLight = new DirectionalLight(0xffffff, LIGHTING.key);
        keyLight.position.set(1.6, -1.3, 2.4);
        const fillLight = new DirectionalLight(0xe6f0ff, LIGHTING.fill);
        fillLight.position.set(-1.6, 1.4, -0.8);
        scene.add(keyLight, fillLight);

        const origin = new Vector3(0, 0, 0);
        const aspect = container.clientWidth && container.clientHeight
            ? container.clientWidth / container.clientHeight : 1;
        const fitDistance = cameraFitDistance(totalSize.toArray(), 38, aspect);
        const isoPos = new Vector3(0.95, -1.25, 1.05).normalize().multiplyScalar(fitDistance);
        const topPos = new Vector3(0, -0.001, 1).normalize().multiplyScalar(fitDistance);

        const camera = new PerspectiveCamera(38, aspect, size / 1000, fitDistance + size * 20);
        camera.up.set(0, 0, 1);
        camera.position.copy(isoPos);
        renderer = new WebGLRenderer({ antialias: true });
        renderer.toneMapping = ACESFilmicToneMapping;
        renderer.toneMappingExposure = LIGHTING.exposure;
        renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
        const pmrem = new PMREMGenerator(renderer);
        const room = new RoomEnvironment();
        envTexture = pmrem.fromScene(room, 0.04).texture;
        scene.environment = envTexture;
        scene.environmentIntensity = LIGHTING.environmentIntensity;
        room.dispose();
        pmrem.dispose();
        renderer.domElement.setAttribute("aria-label", "3D 模型预览。左键拖动旋转，右键拖动平移，滚轮缩放，双击复位，点击空白回 2D。");
        container.append(renderer.domElement);
        controls = new OrbitControls(camera, renderer.domElement);
        controls.enableRotate = true;
        controls.enableZoom = true;
        controls.enablePan = true;
        controls.screenSpacePanning = true;
        controls.zoomSpeed = 1.15;
        controls.panSpeed = 1.0;
        controls.minDistance = size * 0.12;
        controls.maxDistance = Math.max(size * 12, fitDistance * 3);
        controls.target.copy(origin);
        controls.update();
        controls.saveState();
        const render = () => renderer.render(scene, camera);

        const reducedMotion = Boolean(window.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches);
        const toSphericalZ = (offset) => {
            const r = Math.max(size * 0.05, offset.length());
            const polar = Math.acos(MathUtils.clamp(offset.z / r, -1, 1));
            const azim = Math.atan2(offset.y, offset.x);
            return { r, polar, azim };
        };
        const animateCamera = (endPos, endTarget, durationMs = 360) => {
            cancelAnimation();
            if (reducedMotion || durationMs <= 0) {
                controls.target.copy(endTarget);
                camera.position.copy(endPos);
                controls.update();
                render();
                return Promise.resolve();
            }
            const startTarget = controls.target.clone();
            const startS = toSphericalZ(camera.position.clone().sub(startTarget));
            const endS = toSphericalZ(endPos.clone().sub(endTarget));
            let dAzim = endS.azim - startS.azim;
            while (dAzim > Math.PI) dAzim -= Math.PI * 2;
            while (dAzim < -Math.PI) dAzim += Math.PI * 2;
            const t0 = performance.now();
            return new Promise(resolve => {
                finishAnim = resolve;
                const step = (now) => {
                    const p = Math.min(1, (now - t0) / durationMs);
                    const ease = 1 - Math.pow(1 - p, 3);
                    const r = MathUtils.lerp(startS.r, endS.r, ease);
                    const polar = MathUtils.lerp(startS.polar, endS.polar, ease);
                    const azim = startS.azim + dAzim * ease;
                    const sinP = Math.sin(polar);
                    controls.target.lerpVectors(startTarget, endTarget, ease);
                    camera.position.set(
                        controls.target.x + r * sinP * Math.cos(azim),
                        controls.target.y + r * sinP * Math.sin(azim),
                        controls.target.z + r * Math.cos(polar)
                    );
                    controls.update();
                    render();
                    if (p < 1) {
                        animFrame = requestAnimationFrame(step);
                    } else {
                        animFrame = 0;
                        const done = finishAnim;
                        finishAnim = null;
                        done?.();
                    }
                };
                animFrame = requestAnimationFrame(step);
            });
        };

        onControlStart = () => cancelAnimation();
        controls.addEventListener("start", onControlStart);
        onContextMenu = event => event.preventDefault();
        onDblClick = () => {
            animateCamera(isoPos, origin, 280);
        };
        const raycaster = new Raycaster();
        const pointerNdc = new Vector2();
        let lastHoveredPad = null;
        let clickStart = null;
        const pickPadNum = (event) => {
            if (!footprint?.padMeshes?.length) return null;
            const rect = renderer.domElement.getBoundingClientRect();
            if (!rect.width || !rect.height) return null;
            pointerNdc.set(
                ((event.clientX - rect.left) / rect.width) * 2 - 1,
                -((event.clientY - rect.top) / rect.height) * 2 + 1
            );
            raycaster.setFromCamera(pointerNdc, camera);
            const hits = raycaster.intersectObjects(footprint.padMeshes, false);
            return hits.length ? (hits[0].object.userData.padNum || null) : null;
        };
        onPointerMove = event => {
            if (event.buttons !== 0) return;
            const num = pickPadNum(event);
            renderer.domElement.style.cursor = num ? "pointer" : "";
            if (num !== lastHoveredPad) {
                lastHoveredPad = num;
                options.onPadHover?.(num);
            }
        };
        onPointerLeave = () => {
            renderer.domElement.style.cursor = "";
            if (lastHoveredPad !== null) {
                lastHoveredPad = null;
                options.onPadHover?.(null);
            }
        };
        onPointerDown = event => {
            if (event.button === 0) clickStart = { x: event.clientX, y: event.clientY };
        };
        onPointerUp = event => {
            if (event.button !== 0 || !clickStart) return;
            const moved = Math.hypot(event.clientX - clickStart.x, event.clientY - clickStart.y);
            clickStart = null;
            if (moved <= 4) {
                const num = pickPadNum(event);
                options.onPadClick?.(num);
            }
        };
        renderer.domElement.addEventListener("contextmenu", onContextMenu);
        renderer.domElement.addEventListener("dblclick", onDblClick);
        renderer.domElement.addEventListener("pointermove", onPointerMove);
        renderer.domElement.addEventListener("pointerleave", onPointerLeave);
        renderer.domElement.addEventListener("pointerdown", onPointerDown);
        renderer.domElement.addEventListener("pointerup", onPointerUp);
        const fit = () => {
            const width = container.clientWidth, height = container.clientHeight;
            if (!width || !height) return;
            camera.aspect = width / height;
            camera.updateProjectionMatrix();
            renderer.setSize(width, height, false);
            render();
        };
        controls.addEventListener("change", render);
        resize = new ResizeObserver(fit);
        resize.observe(container);
        if (options.animateFromTop !== false && !reducedMotion) {
            camera.position.copy(topPos);
            controls.target.copy(origin);
            controls.update();
            fit();
            animateCamera(isoPos, origin, 380);
        } else {
            fit();
        }
        return {
            dispose,
            hasFootprint: Boolean(footprint),
            setHighlightedPin(pinNum, locked = false) {
                if (!footprint) return false;
                const matched = footprint.setHighlightedPin(pinNum, locked);
                render();
                return matched;
            },
            setBoardOpacity(value) {
                if (footprint) footprint.setBoardOpacity(value);
                render();
            },
            setComponentOpacity(value) {
                applyComponentOpacity(value);
                render();
            },
            setExposure(value) {
                renderer.toneMappingExposure = Math.max(0.05, Math.min(4, Number(value) || LIGHTING.exposure));
                render();
            },
            animateToTop(durationMs = 260) {
                return animateCamera(topPos, origin, durationMs);
            },
        };
    } catch (error) {
        dispose();
        throw error;
    }
}
