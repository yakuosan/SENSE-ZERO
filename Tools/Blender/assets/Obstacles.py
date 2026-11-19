# B03 障害ブロック 3 種（ObstacleCube / ObstaclePillar / ObstacleBarrier）
# 設計メモ
#   参考：可搬式の区画材、重い樹脂の回転成形品（角は大きく丸い）
#   共通：基本は SZ_PlasticWhite、溝やラインの部分だけ SZ_PaintDarkGrey（表面から 0.5mm の薄い帯で表す）。
#         ワイヤーフレームで読みやすいよう、ベベルとグリッドの四角形のトポロジーにする（ブーリアンは使わない）。
#         原点は接地面の中心。当たり判定は box。1 つあたり 600 三角形以下。
#   1 つのスクリプトで begin〜finish を 3 回くり返す。
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector


def rounded_box(name, size, center, radius, segments=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    o = sz.new_mesh(name, bm)
    sz.bevel(o, width=radius, segments=segments, angle_deg=30)
    sz.smooth(o, angle_deg=40)
    return o


def strips(name, items, mat):
    bm = bmesh.new()
    for size, center in items:
        r = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=size, verts=r["verts"])
        bmesh.ops.translate(bm, vec=center, verts=r["verts"])
    o = sz.new_mesh(name, bm)
    sz.assign(o, mat)
    return o


def cyl(name, r, z0, z1, seg=24, cap=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    bmesh.ops.translate(bm, vec=(0, 0, (z0 + z1) / 2), verts=bm.verts)
    return sz.new_mesh(name, bm)


def box_collider(size, center):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    sz.collider(sz.new_mesh("Body", bm), shape="box")


WHITE, DARK, RUBBER = "SZ_PlasticWhite", "SZ_PaintDarkGrey", "SZ_RubberBlack"

# ─── ObstacleCube：0.6m の立方体（R30mm）、上面に持ち上げ用の凹み 4 つ、側面に十字のパネルライン ──
sz.begin("ObstacleCube", category="Suikawari", target_scene="Game_Suikawari", purpose="スイカ割りの障害物（立方体）")
S = 0.6
sz.assign(rounded_box("Body", (S, S, S), (0, 0, S / 2), 0.03, 2), sz.lib(WHITE))
e = S / 2 + 0.0005
cross = []
for ax in ("x", "y"):
    for sgn in (-1, 1):
        if ax == "x":   # ±X の面
            cross += [((0.001, 0.008, S - 0.08), (sgn * e, 0, S / 2)), ((0.001, S - 0.08, 0.008), (sgn * e, 0, S / 2))]
        else:           # ±Y の面
            cross += [((0.008, 0.001, S - 0.08), (0, sgn * e, S / 2)), ((S - 0.08, 0.001, 0.008), (0, sgn * e, S / 2))]
strips("PanelLines", cross, sz.lib(DARK))
strips("LiftRecesses", [((0.12, 0.05, 0.001), (sx * 0.15, sy * 0.15, S + 0.0005)) for sx in (-1, 1) for sy in (-1, 1)], sz.lib(DARK))
box_collider((S, S, S), (0, 0, S / 2))
sz.finish(tri_budget=600, render_samples=64)

# ─── ObstaclePillar：φ0.4 × 1.2m、0.3m ごとの水平の溝、上面にゴムのキャップ ──────────────
sz.begin("ObstaclePillar", category="Suikawari", target_scene="Game_Suikawari", purpose="スイカ割りの障害物（柱）")
R, Hh = 0.2, 1.2
body = cyl("Body", R, 0.0, Hh - 0.02, seg=20)
sz.bevel(body, width=0.02, segments=2, angle_deg=40)
sz.smooth(body, angle_deg=40)
sz.assign(body, sz.lib(WHITE))
bm = bmesh.new()
for z in (0.3, 0.6, 0.9):
    r = bmesh.ops.create_cone(bm, cap_ends=False, segments=20, radius1=R + 0.0006, radius2=R + 0.0006, depth=0.008)
    bmesh.ops.translate(bm, vec=(0, 0, z), verts=r["verts"])
rings = sz.new_mesh("Grooves", bm)
sz.smooth(rings, angle_deg=60, weighted=False)
sz.assign(rings, sz.lib(DARK))
cap = cyl("Cap", R * 0.82, Hh - 0.02, Hh, seg=20)
sz.bevel(cap, width=0.006, segments=1, angle_deg=40)
sz.smooth(cap, angle_deg=40)
sz.assign(cap, sz.lib(RUBBER))
box_collider((2 * R, 2 * R, Hh), (0, 0, Hh / 2))
sz.finish(tri_budget=600, render_samples=64)

# ─── ObstacleBarrier：幅 1.2 × 高さ 0.8 × 厚さ 0.2 の衝立、下にゴムの足 2 本 ──────────────
sz.begin("ObstacleBarrier", category="Suikawari", target_scene="Game_Suikawari", purpose="スイカ割りの障害物（衝立）")
BW, BH, BT, FH = 1.2, 0.8, 0.2, 0.06
sz.assign(rounded_box("Body", (BW, BT, BH), (0, 0, FH + BH / 2), 0.03, 2), sz.lib(WHITE))
strips("PanelLines", [((BW - 0.1, 0.001, 0.008), (0, s * (BT / 2 + 0.0005), FH + BH * 0.62)) for s in (-1, 1)], sz.lib(DARK))
feet = strips("Feet", [((0.22, BT + 0.06, FH), (sx * 0.4, 0, FH / 2)) for sx in (-1, 1)], sz.lib(RUBBER))
box_collider((BW, BT + 0.06, BH + FH), (0, 0, (BH + FH) / 2))
sz.finish(tri_budget=600, render_samples=64)
