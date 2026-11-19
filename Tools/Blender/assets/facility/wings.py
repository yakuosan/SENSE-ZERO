# F00 SenseZeroFacility：検査棟の廊下（Wing_*_i、i = 0〜4）
# 部品は局所座標 (u: 右, v: 奥, z) で作り、K.W(φ) でワールドへ移す。
import math
import bmesh
import bpy
from mathutils import Matrix, Vector
import sz_pipeline as sz
from facility import layout as L
from facility import kit as K

HW, H, TT = L.WING_HW, L.WING_H, L.T
V0 = L.WING_V0
VD = L.WING_END - L.DOOR_D          # 扉枠の手前の面（17.75）
OPEN_HW, OPEN_H = 0.7, 2.4          # 扉の開口部
LEAF_V0, LEAF_V1 = VD + 0.09, VD + 0.15

_HIGH = {}


def floor_poly(hw, v1, radius=L.R_OUT, n=8):
    """手前の辺がアトリウムの外面（円弧）に沿う、廊下の床・天井の輪郭（反時計回り）。"""
    pts = []
    for k in range(n + 1):
        u = -hw + 2 * hw * k / n
        pts.append((u, L.arc_v(radius, u)))
    pts += [(hw, v1), (-hw, v1)]
    return pts


def _door_high_local():
    """扉枠のハイポリ（面取りした枠と、開口部まわりの M4 の皿ビス）。局所座標、1 回だけ作る。"""
    if "door" in _HIGH:
        return _HIGH["door"]
    bm = bmesh.new()
    for mn, mx in _frame_boxes():
        K.box(bm, mn, mx)
    me = bpy.data.meshes.new("_door_hi")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("_door_hi", me)
    bpy.context.scene.collection.objects.link(ob)
    sz.bevel(ob, width=0.006, segments=3, angle_deg=40)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.meshes.remove(me)
    # 皿ビス（φ8mm、頭がわずかに出る）：開口部の左右と上、300mm ピッチ
    def screw(u, z):
        r = bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.004, radius2=0.0032, depth=0.0008)
        bmesh.ops.rotate(bm, verts=r["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "X"))
        bmesh.ops.translate(bm, vec=(u, VD - 0.0004, z), verts=r["verts"])
        # 十字の溝の代わりの小さなくぼみ
        c = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(0.0045, 0.0003, 0.0009), verts=c["verts"])
        bmesh.ops.translate(bm, vec=(u, VD - 0.0009, z), verts=c["verts"])
        c = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(0.0009, 0.0003, 0.0045), verts=c["verts"])
        bmesh.ops.translate(bm, vec=(u, VD - 0.0009, z), verts=c["verts"])
    z = 0.15
    while z < OPEN_H + 0.01:
        for s in (-1, 1):
            screw(s * (OPEN_HW + 0.06), z)
            screw(s * (HW - 0.05), z)
        z += 0.3
    u = -0.9
    while u < 0.91:
        screw(u, OPEN_H + 0.06)
        screw(u, H - 0.05)
        u += 0.3
    _HIGH["door"] = bm
    return bm


def _frame_boxes():
    return [((-HW, VD, 0.0), (-OPEN_HW, L.WING_END, H)),
            ((OPEN_HW, VD, 0.0), (HW, L.WING_END, H)),
            ((-OPEN_HW, VD, OPEN_H), (OPEN_HW, L.WING_END, H))]


def build():
    white = sz.lib("SZ_PaintWhite")
    lgrey = sz.lib("SZ_PaintLightGrey")
    dgrey = sz.lib("SZ_PaintDarkGrey")
    steel = sz.lib("SZ_SteelBrushed")
    for i, phi in enumerate(L.WING_ANGLES):
        M = K.W(phi)
        # ─── 床・壁・天井 ─────────────────────────────────────────────────
        fb = K.geo(f"Wing_Floor_{i}", sz.lib("SZ_FloorResin"), col=["Floor"])
        K.prism(fb, floor_poly(HW + TT, L.WING_END + 0.3), -0.2, 0.0, M)
        wb = K.geo(f"Wing_Walls_{i}", white, col=["Walls"])
        for s in (-1, 1):
            u0, u1 = sorted((s * HW, s * (HW + TT)))
            K.box(wb, (u0, V0, 0.0), (u1, L.WING_END, H + TT), M)
        cb = K.geo(f"Wing_Ceiling_{i}", white)
        K.prism(cb, floor_poly(HW + TT, L.WING_END + 0.3), H, H + TT, M)
        # 2m ごとのパネルの目地（壁と天井）と、巾木
        jb = K.geo("Wing_Joints", K.mat("Joint"))
        for v in (10.0, 12.0, 14.0, 16.0):
            for s in (-1, 1):
                K.box(jb, (s * HW - 0.0006, v - 0.0015, 0.1), (s * HW + 0.0006, v + 0.0015, H), M)
            K.box(jb, (-HW, v - 0.0015, H - 0.0006), (HW, v + 0.0015, H + 0.0006), M)
        bb = K.geo("Wing_Baseboards", dgrey)
        for s in (-1, 1):
            u0, u1 = sorted((s * (HW - 0.01), s * HW))
            K.box(bb, (u0, 8.4, 0.0), (u1, VD, 0.1), M)

        # ─── 入口の枠（明灰の内張り）と部屋番号・状態ランプ ─────────────────
        pb = K.geo("Wing_Portals", lgrey)
        for s in (-1, 1):
            u0, u1 = sorted((s * (HW - 0.04), s * HW))
            K.box(pb, (u0, 7.96, 0.0), (u1, 8.4, H - 0.04), M)
        K.box(pb, (-HW, 8.0, H - 0.04), (HW, 8.4, H), M)
        K.plate(L.P(phi, 0.0, L.R_IN - 0.001, 3.38), -L.d(phi), 0.30, 0.12, f"0{i + 1}", 0.075)
        lb = K.geo(f"Wing_StatusLamp_{i}", sz.lib("SZ_EmitSignal"))
        K.box(lb, (0.20, 7.968, 3.36), (0.50, 7.992, 3.40), M)
        lh = K.geo("Wing_StatusLampHousings", lgrey)
        K.box(lh, (0.185, 7.975, 3.345), (0.515, 7.996, 3.415), M)

        # ─── 誘導ライン・手すり・刻印のプレート ───────────────────────────
        gd = K.geo("Wing_GuideStrips", K.mat("Guide"))
        K.box(gd, (-0.03, L.R_IN, 0.0), (0.03, VD - 0.15, 0.001), M)
        K.handrail(M, 8.7, VD - 0.4, wall_u=HW)
        K.plate(L.P(phi, -HW, 13.2, 1.5), L.r(phi), 0.5, 0.15, f"EXAM 0{i + 1}", 0.06)

        # ─── 天井のライン照明・観測ユニット ───────────────────────────────
        for v in L.LAMP_V:
            K.line_lamp(M @ K.T(0, v, H))
        K.observer(M @ K.T(0.72, 13.2, H) @ Matrix.Rotation(math.pi, 4, "Z"), pipe=0.12)

        # ─── 突き当たりの扉 ───────────────────────────────────────────────
        fr = K.geo("Wing_DoorFrames", K.mat("Door"), smooth=40)
        for mn, mx in _frame_boxes():
            K.box(fr, mn, mx, M)
        frh = K.geo("Wing_DoorFrames_high", K.mat("Door"), smooth=40, high=True)
        K.append(frh, _door_high_local(), M)
        cdoor = K.geo(f"Door_{i}", None, collider="mesh")
        K.box(cdoor, (-HW, VD, 0.0), (HW, L.WING_END, H), M)
        st = K.geo("Wing_DoorStatus", sz.lib("SZ_EmitSignal"))
        K.box(st, (-0.6, VD - 0.003, OPEN_H + 0.10), (0.6, VD + 0.001, OPEN_H + 0.13), M)
        ec = K.geo("Wing_EndCaps", sz.lib("SZ_Void"))
        K.box(ec, (-HW - TT, L.WING_END, 0.0), (HW + TT, L.WING_END + 0.3, H + TT), M)
        # 引き戸 2 枚（原点は、閉じ合わせ側の下端の Empty）
        for side, s in (("L", -1), ("R", 1)):
            pv = L.P(phi, s * 0.0015, (LEAF_V0 + LEAF_V1) / 2, 0.0)
            piv = sz.empty(f"Wing_DoorPivot_{side}_{i}", location=tuple(pv))
            u0, u1 = sorted((s * 0.0015, s * OPEN_HW))
            leaf = K.geo(f"Wing_DoorLeaf_{side}_{i}", lgrey, parent=piv)
            K.box(leaf, (u0, LEAF_V0, 0.004), (u1, LEAF_V1, OPEN_H - 0.004), M)
            kick = K.geo(f"Wing_DoorKick_{side}_{i}", steel, parent=piv)
            K.box(kick, (u0 + 0.01 * (1 if s < 0 else 0), LEAF_V0 - 0.0012, 0.02),
                  (u1 - 0.01 * (1 if s > 0 else 0), LEAF_V1 + 0.0012, 0.27), M)
            if side == "L":
                # 合わせ目のゴムのシール材と、片側だけの細い覗き窓
                seal = K.geo(f"Wing_DoorSeal_{i}", sz.lib("SZ_RubberBlack"), parent=piv)
                K.box(seal, (-0.0015, LEAF_V0 + 0.01, 0.004), (0.0015, LEAF_V1 - 0.01, OPEN_H - 0.004), M)
                win = K.geo(f"Wing_DoorWindow_{i}", sz.lib("SZ_GlassObservation"), parent=piv)
                K.box(win, (-0.12 - 0.06, LEAF_V0 - 0.001, 1.1 - 0.2), (-0.12, LEAF_V1 + 0.001, 1.1 + 0.2), M)
        # 入室トリガー（半径 16.5、2.0 × 1.5 × 2.0m）
        tb = bmesh.new()
        K.box(tb, (-HW, L.TRIGGER_V - 0.75, 0.0), (HW, L.TRIGGER_V + 0.75, 2.0), M)
        t = sz.new_mesh(f"Corridor_{i}", tb)
        t = sz.collider(t, name=f"Corridor_{i}", shape="box", trigger=True)
        sz.component(t, "CorridorTrigger", values={"gameIndex": i}, refs={"corridorRenderer": f"Wing_StatusLamp_{i}",
                                                                          "doorLeft": f"Wing_DoorPivot_L_{i}",
                                                                          "doorRight": f"Wing_DoorPivot_R_{i}"})


def pair_bakes(objs):
    if "Wing_DoorFrames" in objs and "Wing_DoorFrames_high" in objs:
        sz.bake_from(objs["Wing_DoorFrames"], objs["Wing_DoorFrames_high"])
