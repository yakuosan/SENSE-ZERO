# E03 自動サーブ機（ServeMachine）
# 設計メモ
#   参考：卓球の練習用ロボット、ラボの自動分注装置（無表情な精密機械。目や顔に見えないこと）
#   部品表（単位 m、原点は床の中心、正面 +Y が射出方向）
#     Base       床の十字ベースと 4 本の脚の先（SZ_PaintDarkGrey、SZ_RubberBlack）
#     Column     1 本柱のスタンド（SZ_SteelBrushed）
#     Housing    幅 0.5 × 奥行き 0.4 × 高さ 0.45 の箱、中心の高さ 0.95。U_ServeMachine_Housing 2048px（白い粉体塗装）
#                ハイポリ：大きな面取り（R 40mm）、両側面の通気スリット 8 本、正面の点検パネルの溝とビス 4 本、型番の凹み文字
#     Hopper     上面の透明なホッパー（SZ_GlassClear）と、中の白い球 14 個（低ポリ）
#     Barrel     正面の射出筒（内径 44mm、SZ_PaintDarkGrey）と根元の SZ_AccentEmit3 のリング
#     StatusLamps 背面の状態ランプ 3 つ（SZ_EmitSignal）
#   顔に見えないよう、射出筒は正面の下寄りに置き、点検パネルは上に寄せる（中央に円が 1 つだと「一つ目」に見えたため）。
#   Unity 連携：Sock_BallSpawn（射出筒の先端から 5cm 前、+Y 向き）
#   三角形予算 5,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math, random; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "ServeMachine"
sz.begin(ASSET, category="Takkyu", target_scene="Game_Takkyu", purpose="卓球の自動サーブ機（対戦相手）")

HW, HD, HH, HC = 0.5, 0.4, 0.45, 0.95       # 筐体の幅・奥行き・高さ・中心の高さ
ZB, ZT = HC - HH / 2, HC + HH / 2
BZ = HC - 0.11                               # 射出筒の高さ（正面の下寄り）
PZ = HC + 0.08                               # 点検パネルの中心の高さ（上寄り）


def add_box(bm, size, center):
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=r["verts"])
    bmesh.ops.translate(bm, vec=center, verts=r["verts"])
    return r["verts"]


def cyl(bm, r, p0, p1, seg=16, r2=None):
    p0, p1 = Vector(p0), Vector(p1)
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=(p1 - p0).length)
    rot = Vector((0, 0, 1)).rotation_difference((p1 - p0).normalized()).to_matrix()
    bmesh.ops.rotate(bm, verts=res["verts"], cent=(0, 0, 0), matrix=rot)
    bmesh.ops.translate(bm, vec=(p0 + p1) / 2, verts=res["verts"])


def housing_box(name, high):
    bm = bmesh.new()
    add_box(bm, (HW, HD, HH), (0, 0, HC))
    o = sz.new_mesh(name, bm, high=high)
    sz.bevel(o, width=0.04, segments=6 if high else 3, angle_deg=30)
    return o


# ─── 筐体 ───────────────────────────────────────────────────────────────
housing = housing_box("Housing", False)
sz.smooth(housing, angle_deg=40)
housing_hi = housing_box("Housing_high", True)
cuts = []
for s in (-1, 1):                    # 両側面の通気スリット
    for i in range(8):
        cuts.append(((0.02, 0.012, 0.16), (s * HW / 2, -0.10 + i * 0.03, HC + 0.04)))
for z in (PZ - 0.07, PZ + 0.07):     # 正面の点検パネルの溝（上下）
    cuts.append(((0.34, 0.01, 0.003), (0, HD / 2, z)))
for x in (-0.17, 0.17):              # 点検パネルの溝（左右）
    cuts.append(((0.003, 0.01, 0.14), (x, HD / 2, PZ)))
for i, (size, c) in enumerate(cuts):
    bm = bmesh.new()
    add_box(bm, size, c)
    sz.boolean(housing_hi, sz.new_mesh(f"Cut{i}", bm, high=True))
bm = bmesh.new()
bm.from_mesh(housing_hi.data)
for x, z in ((-0.155, PZ - 0.055), (0.155, PZ - 0.055), (-0.155, PZ + 0.055), (0.155, PZ + 0.055)):   # パネルのビス
    cyl(bm, 0.004, (x, HD / 2 - 0.0005, z), (x, HD / 2 + 0.0015, z), seg=12, r2=0.0035)
bm.to_mesh(housing_hi.data)
bm.free()
sz.smooth(housing_hi, angle_deg=35, weighted=True)
sz.bake_from(housing, housing_hi)

mat, nodes, links, bsdf, out = sz.baked_material("U_ServeMachine_Housing", size=2048,
                                                 cage_extrusion=0.008, max_ray=0.02, ao_distance=0.05)
tc = nodes.new("ShaderNodeTexCoord")
yuzu = nodes.new("ShaderNodeTexNoise")
yuzu.inputs["Scale"].default_value = 330.0
yuzu.inputs["Detail"].default_value = 1.0
links.new(tc.outputs["Object"], yuzu.inputs["Vector"])
bump = nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.06
bump.inputs["Distance"].default_value = 0.0004
links.new(yuzu.outputs["Fac"], bump.inputs["Height"])
links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
bsdf.inputs["Base Color"].default_value = sz.hex_lin("#E8E8E4")
bsdf.inputs["Roughness"].default_value = 0.42
bsdf.inputs["Metallic"].default_value = 0.0
sz.assign(housing, mat)
sz.assign(housing_hi, mat)
sz.uv_unwrap(housing)

# ─── スタンドとベース ───────────────────────────────────────────────────
bm = bmesh.new()
cyl(bm, 0.035, (0, 0, 0.05), (0, 0, ZB + 0.01), seg=16)
col = sz.new_mesh("Column", bm)
sz.smooth(col, angle_deg=40, weighted=False)
sz.assign(col, sz.lib("SZ_SteelBrushed"))
bm = bmesh.new()
add_box(bm, (0.62, 0.06, 0.04), (0, 0, 0.04))
add_box(bm, (0.06, 0.62, 0.04), (0, 0, 0.04))
cyl(bm, 0.06, (0, 0, 0.02), (0, 0, 0.08), seg=16)
base = sz.new_mesh("Base", bm)
sz.bevel(base, width=0.004, segments=1)
sz.smooth(base)
sz.assign(base, sz.lib("SZ_PaintDarkGrey"))
bm = bmesh.new()
for x, y in ((0.29, 0), (-0.29, 0), (0, 0.29), (0, -0.29)):
    cyl(bm, 0.025, (x, y, 0.0), (x, y, 0.02), seg=12)
feet = sz.new_mesh("Feet", bm)
sz.assign(feet, sz.lib("SZ_RubberBlack"))

# ─── ホッパーと球 ───────────────────────────────────────────────────────
bm = bmesh.new()
res = bmesh.ops.create_cone(bm, cap_ends=False, segments=24, radius1=0.08, radius2=0.14, depth=0.16)
bmesh.ops.translate(bm, vec=(0, -0.04, ZT + 0.08), verts=res["verts"])
hop = sz.new_mesh("Hopper", bm)
sz.smooth(hop, angle_deg=60, weighted=False)
sz.assign(hop, sz.lib("SZ_GlassClear"))
random.seed(303)
bm = bmesh.new()
for i in range(14):
    a = random.uniform(0, 2 * math.pi)
    r = random.uniform(0.0, 0.07)
    z = ZT + 0.025 + (i // 6) * 0.035
    r2 = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.02)
    bmesh.ops.translate(bm, vec=(r * math.cos(a), -0.04 + r * math.sin(a), z), verts=r2["verts"])
balls = sz.new_mesh("HopperBalls", bm)
sz.smooth(balls, angle_deg=80, weighted=False)
sz.assign(balls, sz.lib("SZ_PlasticWhite"))

# ─── 射出筒・リング・状態ランプ ─────────────────────────────────────────
BY = HD / 2
bm = bmesh.new()
outer = bmesh.ops.create_cone(bm, cap_ends=False, segments=24, radius1=0.034, radius2=0.034, depth=0.12)
rot = Vector((0, 0, 1)).rotation_difference(Vector((0, 1, 0))).to_matrix()
bmesh.ops.rotate(bm, verts=outer["verts"], cent=(0, 0, 0), matrix=rot)
bmesh.ops.translate(bm, vec=(0, BY + 0.06 - 0.01, BZ), verts=outer["verts"])
inner = bmesh.ops.create_cone(bm, cap_ends=False, segments=24, radius1=0.022, radius2=0.022, depth=0.12)
bmesh.ops.rotate(bm, verts=inner["verts"], cent=(0, 0, 0), matrix=rot)
bmesh.ops.translate(bm, vec=(0, BY + 0.06 - 0.01, BZ), verts=inner["verts"])
bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if all(v in inner["verts"] for v in f.verts)])
# 先端の縁（外と内をつなぐリング面）
tip_o = sorted([v for v in outer["verts"] if v.co.y > BY + 0.1], key=lambda v: math.atan2(v.co.z - BZ, v.co.x))
tip_i = sorted([v for v in inner["verts"] if v.co.y > BY + 0.1], key=lambda v: math.atan2(v.co.z - BZ, v.co.x))
for k in range(len(tip_o)):
    bm.faces.new((tip_o[k], tip_o[(k + 1) % len(tip_o)], tip_i[(k + 1) % len(tip_i)], tip_i[k]))
bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if not all(v in inner["verts"] for v in f.verts)])
barrel = sz.new_mesh("Barrel", bm)
sz.smooth(barrel, angle_deg=40, weighted=False)
sz.assign(barrel, sz.lib("SZ_PaintDarkGrey"))
bm = bmesh.new()
cyl(bm, 0.05, (0, BY - 0.002, BZ), (0, BY + 0.008, BZ), seg=24)
ring = sz.new_mesh("BarrelRing", bm)
sz.assign(ring, sz.lib("SZ_AccentEmit3"))
bm = bmesh.new()
for i, x in enumerate((-0.06, 0.0, 0.06)):
    cyl(bm, 0.008, (x, -BY - 0.002, HC + 0.15), (x, -BY + 0.003, HC + 0.15), seg=12)
lamps = sz.new_mesh("StatusLamps", bm)
sz.assign(lamps, sz.lib("SZ_EmitSignal"))

sz.socket("BallSpawn", (0, BY + 0.11 + 0.05, BZ), facing=(0, 1, 0))

sz.preview_camera("player", (0.3, 3.0, 1.3), (0, 0, 0.9), 40.0)
sz.preview_camera("back", (-0.8, -1.4, 1.3), (0, 0, 0.9), 40.0)
sz.finish(tri_budget=5000, render_samples=96)
