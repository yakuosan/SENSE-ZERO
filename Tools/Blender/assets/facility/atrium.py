# F00 SenseZeroFacility：中央アトリウム（Atrium_*）
import math
import bmesh
import sz_pipeline as sz
from mathutils import Matrix
from facility import layout as L
from facility import kit as K


def openings_l1():
    """1 階の壁の開口部：廊下 5 本と到着棟。"""
    ops = [(phi, L.WING_HW, 0.0, L.WING_H) for phi in L.WING_ANGLES]
    ops.append((L.ARR_ANGLE, L.ARR_HW, 0.0, L.ARR_H))
    return ops


def _skip(extra_u=0.0):
    """開口部の範囲（目地などを置かない角度）。"""
    out = []
    for phi, hu, zb, zt in openings_l1():
        out.append((phi, math.degrees(math.asin((hu + 0.1 + extra_u) / L.R_IN))))
    return out


def build():
    white = sz.lib("SZ_PaintWhite")
    lgrey = sz.lib("SZ_PaintLightGrey")
    dgrey = sz.lib("SZ_PaintDarkGrey")

    # ─── 床（半径 8.2 まで。壁の下にもぐる）と同心円の目地 ──────────────────
    fl = K.geo("Atrium_Floor", sz.lib("SZ_FloorResin"), col=["Floor"])
    K.lathe(fl, [(0.0, -0.2), (L.R_OUT, -0.2), (L.R_OUT, 0.0), (0.0, 0.0)], 144)
    jt = K.geo("Atrium_FloorJoints", K.mat("Joint"))
    for rad in (2.0, 4.0, 6.0):
        K.ring_wall(jt, rad - 0.002, rad + 0.002, -0.001, 0.0004, seg=96, faces="top")

    # ─── 1 階の壁 ───────────────────────────────────────────────────────────
    wb = K.geo("Atrium_Wall", white, smooth=30, merge=True, col=["Walls"])
    K.ring_wall(wb, L.R_IN, L.R_OUT, 0.0, L.H1, openings_l1())
    jw = K.geo("Atrium_WallJoints", K.mat("Joint"))
    K.ring_joints(jw, L.R_IN, 0.10, L.H1, 15.0, skip=_skip(), offset_deg=7.5)
    # 高さ 3.6m の水平の見切り材（出 1cm。到着棟の開口部だけ切る）
    tb = K.geo("Atrium_WallTrim", lgrey, smooth=30, merge=True)
    K.ring_wall(tb, L.R_IN - 0.01, L.R_IN + 0.01, 3.585, 3.615,
                [(L.ARR_ANGLE, L.ARR_HW + 0.08, 0.0, L.ARR_H + 0.08)], seg=120, faces="in,top,bot,cap")
    # 巾木（暗灰、高さ 0.1、出 1cm）
    bb = K.geo("Atrium_Baseboard", dgrey, smooth=30, merge=True)
    K.ring_wall(bb, L.R_IN - 0.01, L.R_IN + 0.01, 0.0, 0.10,
                [(phi, hu + 0.08, 0.0, zt) for phi, hu, zb, zt in openings_l1()], seg=120, faces="in,cap")
    # 足元の間接照明：巾木の上の、出 3cm の小さな庇の下に隠れた発光帯（床だけを照らす）
    cv = K.geo("Atrium_BaseCove", K.mat("Cove"), smooth=30, merge=True)
    K.ring_wall(cv, L.R_IN - 0.012, L.R_IN - 0.009, 0.03, 0.09,
                [(phi, hu + 0.08, 0.0, zt) for phi, hu, zb, zt in openings_l1()], seg=120, faces="in")
    K.ring_wall(bb, L.R_IN - 0.035, L.R_IN, 0.10, 0.115,
                [(phi, hu + 0.08, 0.0, zt) for phi, hu, zb, zt in openings_l1()], seg=120, faces="in,top,bot,cap")

    # ─── 開口部の枠（暗灰、見付け 0.08）──────────────────────────────────────
    pt = K.geo("Atrium_PortalTrims", dgrey, smooth=30)
    for phi, hu, zb, zt in openings_l1():
        M = K.W(phi)
        ve = L.arc_v(L.R_IN, hu)           # 開口部の端での壁の内面
        vc = L.R_IN                         # 中央（上枠）の位置
        f = 0.08
        for s in (-1, 1):
            u0, u1 = sorted((s * (hu - 0.04), s * (hu + 0.04)))
            K.box(pt, (u0, ve - 0.035, 0.0), (u1, ve + 0.03, zt + 0.04), M)
        K.box(pt, (-hu - 0.04, ve - 0.035, zt - 0.04), (hu + 0.04, vc + 0.03, zt + f - 0.04), M)

    # ─── 通気グリル（開口部の間、床から 0.3m）────────────────────────────────
    gs = K.geo("Atrium_Grilles", sz.lib("SZ_SteelBrushed"))
    gv = K.geo("Atrium_GrilleVoid", sz.lib("SZ_Void"))
    for i in range(5):
        phi = L.WING_ANGLES[i] + 36.0
        if abs(((phi - L.ARR_ANGLE) + 180) % 360 - 180) < 20:
            phi = L.WING_ANGLES[i] + 16.0
        M = K.W(phi)
        v = L.R_IN - 0.016           # 壁の弦の中央より少し手前の平面
        z0, z1 = 0.3, 0.7
        K.box(gv, (-0.5, v + 0.004, z0), (0.5, v + 0.01, z1), M)
        for u0, u1, a, b in ((-0.5, 0.5, z0, z0 + 0.03), (-0.5, 0.5, z1 - 0.03, z1),
                             (-0.5, -0.47, z0, z1), (0.47, 0.5, z0, z1)):
            K.box(gs, (u0, v - 0.012, a), (u1, v + 0.004, b), M)
        for k in range(12):
            zz = z0 + 0.03 + (k + 0.5) * (z1 - z0 - 0.06) / 12
            vs = K.box(gs, (-0.47, -0.008, -0.0012), (0.47, 0.008, 0.0012))
            bmesh.ops.rotate(gs, verts=vs, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-35), 3, "X"))
            bmesh.ops.transform(gs, verts=vs, matrix=M @ K.T(0, v - 0.002, zz))

    # ─── 中央の台座と端末 ───────────────────────────────────────────────────
    dz = K.geo("Atrium_Dais", lgrey, smooth=40)
    K.lathe(dz, [(0.0, 0.0), (L.DAIS_R, 0.0), (L.DAIS_R, L.DAIS_H - 0.005),
                 (L.DAIS_R - 0.0015, L.DAIS_H - 0.0015), (L.DAIS_R - 0.005, L.DAIS_H), (0.0, L.DAIS_H)], 96)
    rg = K.geo("Atrium_DaisRing", sz.lib("SZ_EmitWhite"))
    K.ring_wall(rg, L.DAIS_R + 0.02, L.DAIS_R + 0.05, -0.001, 0.0012, seg=96, faces="top")
    cd = K.geo("Dais", None, collider="mesh")
    K.cyl(cd, L.DAIS_R, 0.0, L.DAIS_H, seg=24)

    pillar(L.DAIS_H)

    # ─── 誘導ライン（台座の縁から各開口部へ）───────────────────────────────
    gd = K.geo("Atrium_GuideStrips", K.mat("Guide"))
    for phi in L.WING_ANGLES + [L.ARR_ANGLE]:
        K.box(gd, (-0.03, L.DAIS_R + 0.15, 0.0), (0.03, L.R_IN, 0.001), K.W(phi))


def pillar(z0):
    """中央の端末（φ0.4 × 1.1m）。側面に縦のスピーカースリット、上面は黒いガラスの下でほのかに光る円。"""
    R, H = 0.2, 1.1
    z1 = z0 + H
    prof_lo = [(0.0, z0), (R, z0), (R, z1 - 0.012), (R - 0.004, z1 - 0.003), (R - 0.012, z1), (0.17, z1),
               (0.17, z1 - 0.004), (0.0, z1 - 0.004)]
    lo = K.geo("Atrium_InfoPillar", K.mat("Pillar"), smooth=35)
    K.lathe(lo, prof_lo, 64)
    # ハイポリ：縁の丸みを細かく、側面の高さ 0.45〜0.95m に縦スリット 30 本、下端に浅い溝
    import bpy
    hi_bm = bmesh.new()
    prof_hi = [(0.0, z0), (R, z0), (R, z0 + 0.06), (R - 0.003, z0 + 0.062), (R - 0.003, z0 + 0.066), (R, z0 + 0.068),
               (R, z1 - 0.012)]
    prof_hi += [(R - 0.012 + 0.012 * math.cos(a), z1 - 0.012 + 0.012 * math.sin(a))
                for a in [math.pi / 2 * i / 8 for i in range(1, 9)]]
    prof_hi += [(0.17, z1), (0.17, z1 - 0.004), (0.0, z1 - 0.004)]
    K.lathe(hi_bm, prof_hi, 192)
    me = bpy.data.meshes.new("Atrium_InfoPillar_high")
    hi_bm.to_mesh(me)
    hi_bm.free()
    hi = bpy.data.objects.new("Atrium_InfoPillar_high", me)
    sz.link(hi, high=True)
    cut_bm = bmesh.new()
    for k in range(30):
        a = 2 * math.pi * k / 30
        vs = K.boxc(cut_bm, (0.004, 0.012, 0.5), (0, R, z0 + 0.7))
        bmesh.ops.rotate(cut_bm, verts=vs, cent=(0, 0, 0), matrix=Matrix.Rotation(a, 3, "Z"))
    cme = bpy.data.meshes.new("_pcut")
    cut_bm.to_mesh(cme)
    cut_bm.free()
    cut = bpy.data.objects.new("_pcut", cme)
    bpy.context.scene.collection.objects.link(cut)
    sz.boolean(hi, cut)
    sz.smooth(hi, angle_deg=35, weighted=False)
    sz.assign(hi, K.mat("Pillar"))
    _PILLAR["high"] = hi
    top = K.geo("Atrium_InfoPillarTop", K.mat("PillarTop"))
    K.cyl(top, 0.17, z1 - 0.006, z1 - 0.003, seg=48)
    cp = K.geo("Pillar", None, collider="mesh")
    K.cyl(cp, R, z0, z1, seg=16)


_PILLAR = {}


def pair_bakes(objs):
    """flush 後に、ローポリとハイポリを組にする。"""
    if "high" in _PILLAR and "Atrium_InfoPillar" in objs:
        sz.bake_from(objs["Atrium_InfoPillar"], _PILLAR.pop("high"))
