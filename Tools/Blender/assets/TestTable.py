# E01 卓球台（TestTable）
# 設計メモ
#   参考：競技用ではなく、検査用の精度の高い台。脚とフレームは医療機器のような鋼管構造。
#   部品表（単位 m、原点は台の中心の真下の床、長辺は Y）
#     Top        2.74 × 1.525 × 25mm、天面の高さ 0.76。U_TestTable_Top 2048px。
#                天面は暗灰の艶消し（粗さ 0.6）、ライン（エンド・サイド 20mm、センター 3mm）は白い塗装で少し艶を変える。
#                ハイポリ：天板の縁の面取り
#     Frame      天板の下の角管の枠、鋼管の脚 4 本、筋交い（SZ_PaintDarkGrey）、アジャスター（SZ_RubberBlack）
#     Net        支柱 2 本（SZ_SteelBrushed）、高さ 15.25cm のネット（半透明の暗灰、両面）、上端の白い帯、支柱の頭の SZ_Accent3 のリング
#   Unity 連携：Col_Top（box）、Col_Net（box）
#   三角形予算 3,500
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Vector

ASSET = "TestTable"
sz.begin(ASSET, category="Takkyu", target_scene="Game_Takkyu", purpose="卓球台（検査用）")

L, Wd, TH, H = 2.74, 1.525, 0.025, 0.76
NET_H = 0.1525


def add_box(bm, size, center):
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=r["verts"])
    bmesh.ops.translate(bm, vec=center, verts=r["verts"])


def box(name, size, center, high=False):
    bm = bmesh.new()
    add_box(bm, size, center)
    return sz.new_mesh(name, bm, high=high)


def cyl(bm, r, p0, p1, seg=12):
    p0, p1 = Vector(p0), Vector(p1)
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=(p1 - p0).length)
    rot = Vector((0, 0, 1)).rotation_difference((p1 - p0).normalized()).to_matrix()
    bmesh.ops.rotate(bm, verts=res["verts"], cent=(0, 0, 0), matrix=rot)
    bmesh.ops.translate(bm, vec=(p0 + p1) / 2, verts=res["verts"])


# ─── 天板 ───────────────────────────────────────────────────────────────
top = box("Top", (Wd, L, TH), (0, 0, H - TH / 2))
sz.bevel(top, width=0.002, segments=1)
sz.smooth(top)
top_hi = box("Top_high", (Wd, L, TH), (0, 0, H - TH / 2), high=True)
sz.bevel(top_hi, width=0.003, segments=3)
sz.smooth(top_hi, weighted=True)
sz.bake_from(top, top_hi)

mat, nodes, links, bsdf, out = sz.baked_material("U_TestTable_Top", size=2048,
                                                 cage_extrusion=0.004, max_ray=0.01, ao_distance=0.05)


def m(op, a, b=None):
    n = nodes.new("ShaderNodeMath")
    n.operation = op
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            n.inputs[i].default_value = v
        else:
            links.new(v, n.inputs[i])
    return n.outputs[0]


tc = nodes.new("ShaderNodeTexCoord")
sep = nodes.new("ShaderNodeSeparateXYZ")
links.new(tc.outputs["Object"], sep.inputs["Vector"])
ax, ay, az = m("ABSOLUTE", sep.outputs["X"]), m("ABSOLUTE", sep.outputs["Y"]), sep.outputs["Z"]
on_top = m("GREATER_THAN", az, H - 0.001)                               # 天面だけに線を引く
end_line = m("GREATER_THAN", ay, L / 2 - 0.020)
side_line = m("GREATER_THAN", ax, Wd / 2 - 0.020)
center_line = m("LESS_THAN", ax, 0.0015)
lines = m("MULTIPLY", on_top, m("MINIMUM", m("ADD", m("ADD", end_line, side_line), center_line), 1.0))
mix = nodes.new("ShaderNodeMixRGB")
mix.inputs["Color1"].default_value = sz.hex_lin("#2C2F31")              # 暗灰の天面
mix.inputs["Color2"].default_value = sz.hex_lin("#E8E8E4")              # 白い線
links.new(lines, mix.inputs["Fac"])
links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])
links.new(m("SUBTRACT", 0.60, m("MULTIPLY", lines, 0.15)), bsdf.inputs["Roughness"])
bsdf.inputs["Metallic"].default_value = 0.0
grain = nodes.new("ShaderNodeTexNoise")
grain.inputs["Scale"].default_value = 600.0
grain.inputs["Detail"].default_value = 1.0
links.new(tc.outputs["Object"], grain.inputs["Vector"])
bump = nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.04
bump.inputs["Distance"].default_value = 0.0003
links.new(grain.outputs["Fac"], bump.inputs["Height"])
links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
sz.assign(top, mat)
sz.assign(top_hi, mat)
sz.uv_unwrap(top)

# ─── フレーム・脚 ───────────────────────────────────────────────────────
bm = bmesh.new()
FZ = H - TH - 0.02
for s in (-1, 1):   # 長辺の枠
    add_box(bm, (0.04, L - 0.2, 0.04), (s * (Wd / 2 - 0.1), 0, FZ))
for s in (-1, 1):   # 短辺の枠
    add_box(bm, (Wd - 0.2, 0.04, 0.04), (0, s * (L / 2 - 0.1), FZ))
add_box(bm, (Wd - 0.2, 0.04, 0.04), (0, 0, FZ))      # 中央の梁
legs = [(sx * (Wd / 2 - 0.15), sy * (L / 2 - 0.2)) for sx in (-1, 1) for sy in (-1, 1)]
for x, y in legs:
    cyl(bm, 0.025, (x, y, 0.03), (x, y, FZ - 0.02), seg=12)
for sx in (-1, 1):  # 脚の間の筋交い（長辺方向）
    x = sx * (Wd / 2 - 0.15)
    cyl(bm, 0.012, (x, -(L / 2 - 0.2), 0.25), (x, L / 2 - 0.2, 0.25), seg=8)
frame = sz.new_mesh("Frame", bm)
sz.smooth(frame, angle_deg=40, weighted=False)
sz.assign(frame, sz.lib("SZ_PaintDarkGrey"))
bm = bmesh.new()
for x, y in legs:
    cyl(bm, 0.032, (x, y, 0.0), (x, y, 0.03), seg=12)
feet = sz.new_mesh("Adjusters", bm)
sz.smooth(feet, angle_deg=40, weighted=False)
sz.assign(feet, sz.lib("SZ_RubberBlack"))

# ─── ネット ─────────────────────────────────────────────────────────────
PX = Wd / 2 + 0.1525
bm = bmesh.new()
for s in (-1, 1):
    cyl(bm, 0.011, (s * PX, 0, H - 0.04), (s * PX, 0, H + NET_H), seg=10)
    add_box(bm, (0.05, 0.05, 0.04), (s * (PX - 0.01), 0, H - 0.02))     # 天板の縁を挟むクランプ
    add_box(bm, (0.16, 0.025, 0.012), (s * (PX - 0.08), 0, H - 0.031))
posts = sz.new_mesh("NetPosts", bm)
sz.smooth(posts, angle_deg=40, weighted=False)
sz.assign(posts, sz.lib("SZ_SteelBrushed"))
bm = bmesh.new()
for s in (-1, 1):
    cyl(bm, 0.0125, (s * PX, 0, H + NET_H - 0.012), (s * PX, 0, H + NET_H), seg=10)
rings = sz.new_mesh("NetPostRings", bm)
sz.assign(rings, sz.lib("SZ_Accent3"))
net = box("Net", (2 * PX, 0.002, NET_H - 0.015), (0, 0, H + (NET_H - 0.015) / 2))
sz.assign(net, sz.material("U_TestTable_Net", base="#1A1B1C", roughness=0.8, surface="transparent", alpha=0.55, double_sided=True))
band = box("NetBand", (2 * PX, 0.004, 0.015), (0, 0, H + NET_H - 0.0075))
sz.assign(band, sz.lib("SZ_PaintWhite"))

# ─── 当たり判定 ─────────────────────────────────────────────────────────
sz.collider(box("Top", (Wd, L, TH), (0, 0, H - TH / 2)), shape="box")
sz.collider(box("Net", (2 * PX, 0.01, NET_H), (0, 0, H + NET_H / 2)), shape="box")

sz.preview_camera("player", (0, -2.4, 1.4), (0, 0.5, 0.7), 35.0)
sz.finish(tri_budget=3500, render_samples=96)
