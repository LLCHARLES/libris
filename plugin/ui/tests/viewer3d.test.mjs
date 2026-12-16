// 3D 预览对位测试：构造 Placement 数据断言模型中心落焊盘中心附近、
// 旋转后长轴与焊盘列一致、底面落在源 z、基板不被模型撑大。
// 运行（需先在 preview3d 里 npm ci 拿到 three）：
//   node --test plugin/ui/tests/viewer3d.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import {
    buildModelGroup, cameraFitDistance, footprintBoardBounds, LIGHTING,
    placedModelBounds, rotatePoint,
} from "../preview3d/viewer.mjs";

// 以包围盒中心为原点的长方体网格（同 converter 导出约定）
function boxModel(sx, sy, sz, placement) {
    const vertices = [];
    for (const x of [-sx / 2, sx / 2])
        for (const y of [-sy / 2, sy / 2])
            for (const z of [-sz / 2, sz / 2]) vertices.push([x, y, z]);
    return {
        Vertices: vertices,
        Faces: [[0, 1, 2, -1], [5, 6, 7, -1]],
        Materials: [],
        Size: [sx, sy, sz],
        Placement: placement,
    };
}

function approx(actual, expected, eps = 1e-6) {
    assert.ok(Math.abs(actual - expected) <= eps, `${actual} != ${expected}`);
}

test("C48997937 式 c_rotation z=90：长轴转到焊盘列方向，中心对焊盘中心，底面 z=-3.5", () => {
    // 原始 OBJ 9.5(X)×4.8(Y)×15(Z)，焊盘沿 Y 列、中心原点；
    // 源 c_rotation=0,0,90、z=-3.5mm（通孔脚在板下）。
    const pads = [[0, -2.54], [0, 0], [0, 2.54]];
    const padCenter = [
        pads.reduce((s, p) => s + p[0], 0) / pads.length,
        pads.reduce((s, p) => s + p[1], 0) / pads.length,
    ];
    const model = boxModel(9.5, 4.8, 15, {
        Translation: [0, 0, -3.5],
        Rotation: [0, 0, 90],
        Projection: [[-2.4, -4.75], [2.4, 4.75]],
    });
    const placed = placedModelBounds(model);
    approx(placed.size[0], 4.8, 1e-9);
    approx(placed.size[1], 9.5, 1e-9);
    approx(placed.size[2], 15, 1e-9);
    approx(placed.center[0], padCenter[0], 1e-9);
    approx(placed.center[1], padCenter[1], 1e-9);
    approx(placed.min[2], -3.5, 1e-9);

    const group = buildModelGroup(model);
    assert.equal(group.rotation.order, "ZYX");
    approx(group.rotation.z, Math.PI / 2, 1e-12);
    approx(group.position.z, placed.offset[2], 1e-12);
});

test("C7512 式无旋转：中心落投影中心，底面坐在 z=0", () => {
    const model = boxModel(9.9, 6.0059, 1.9004, {
        Translation: [0.1, -0.2, 0],
        Rotation: [0, 0, 0],
        Projection: [[-4.85, -3.2029], [5.05, 2.8029]],
    });
    const placed = placedModelBounds(model);
    approx(placed.center[0], 0.1, 1e-9);
    approx(placed.center[1], -0.2, 1e-9);
    approx(placed.min[2], 0, 1e-9);
    approx(placed.size[0], 9.9, 1e-9);
});

test("旋转应用序 Rx→Ry→Rz（同 AD 放置 / Euler ZYX）", () => {
    assert.deepEqual(rotatePoint([1, 0, 0], [0, 0, 90]).map(v => Math.round(v)), [0, 1, 0]);
    assert.deepEqual(rotatePoint([0, 1, 0], [90, 0, 0]).map(v => Math.round(v)), [0, 0, 1]);
    // Rx 先行时 (1,0,0) 不受 Rx 影响，再 Rz→(0,1,0)；
    // 若 Rz 先行则 (1,0,0)→(0,1,0)→Rx→(0,0,1)，结果不同。
    assert.deepEqual(rotatePoint([1, 0, 0], [90, 0, 90]).map(v => Math.round(v)), [0, 1, 0]);
    assert.deepEqual(rotatePoint([0, 0, 1], [0, 90, 0]).map(v => Math.round(v)), [1, 0, 0]);
});

test("无 Placement 的旧数据回退居中、底面 z=0", () => {
    const placed = placedModelBounds(boxModel(4, 2, 1, undefined));
    assert.deepEqual(placed.center, [0, 0, 0.5]);
    approx(placed.min[2], 0, 1e-12);
});

test("基板按封装几何+投影+边距，不被模型包围盒撑大", () => {
    const footprint = {
        Pads: [
            { X: 0, Y: -2.54, Width: 1.6, Height: 1.6, Points: [] },
            { X: 0, Y: 2.54, Width: 1.6, Height: 1.6, Points: [] },
        ],
        Holes: [], Tracks: [], Arcs: [], Rectangles: [], Circles: [],
    };
    const bounds = footprintBoardBounds(footprint, [[-2.4, -4.75], [2.4, 4.75]]);
    approx(bounds.spanX, 4.8, 1e-9);
    approx(bounds.spanY, 9.5, 1e-9);
    approx(bounds.margin, Math.min(3.5, 9.5 * 0.18), 1e-9);
    approx(bounds.boardW, 4.8 + bounds.margin * 2, 1e-9);
    approx(bounds.boardCx, 0, 1e-9);
    // 异常巨大的投影不撑基板
    const guarded = footprintBoardBounds(footprint, [[-500, -500], [500, 500]]);
    assert.ok(guarded.boardW < 10 && guarded.boardH < 12);
    // 边距钳制：小封装取下限 1.2
    const small = footprintBoardBounds(
        { Pads: [{ X: 0, Y: 0, Width: 0.5, Height: 0.5, Points: [] }] }, null);
    approx(small.margin, 1.2, 1e-12);
});

test("相机 fit 距离保证包围球不裁剪，窄窗格更远", () => {
    const size = [10, 8, 15];
    const radius = Math.hypot(...size) / 2;
    for (const aspect of [2, 1, 0.5]) {
        const dist = cameraFitDistance(size, 38, aspect);
        const vFov = 38 * Math.PI / 180;
        const hFov = 2 * Math.atan(Math.tan(vFov / 2) * aspect);
        assert.ok(dist * Math.sin(Math.min(vFov, hFov) / 2) >= radius);
    }
    assert.ok(cameraFitDistance(size, 38, 0.5) > cameraFitDistance(size, 38, 2));
});

test("local.28 3D 光照按成熟产品/PCB 预览配方（删 Ambient、曝光 1.0、envMap .6），器件材质默认不透明", () => {
    assert.deepEqual(LIGHTING, {
        ambient: 0, hemisphere: 0.25, key: 1.2, fill: 0.4,
        exposure: 1.0, environmentIntensity: 1, envMapIntensity: 0.6,
    });
    const group = buildModelGroup(boxModel(5, 5, 1, null));
    const mat = group.children[0].material;
    assert.equal(mat.transparent, false);
    assert.equal(mat.opacity, 1);
    assert.equal(mat.side, 2); // DoubleSide：源面片朝向不一致也不成鬼影
    assert.equal(mat.depthWrite, true);
    assert.equal(mat.roughness, 0.45);
    assert.equal(mat.metalness, 0.22);
});
