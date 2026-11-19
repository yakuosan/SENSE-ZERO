# A04 観測ユニット（ObserverUnit）
# 設計メモ
#   参考：空港・研究所の天井のドーム型監視カメラとスピーカーの一体型機器（PoE ドームカメラ＋天井スピーカー）
#   部品表（単位 m、原点は天井の取り付け面の中心、本体は -Z に吊り下がる、正面 +Y）
#     CeilingPlate  φ0.22 × 10mm（SZ_PaintWhite）
#     Pipe          φ0.03 × 0.35m（SZ_SteelBrushed）
#     Housing       φ0.24 × 0.10m のスピーカー筐体。U_ObserverUnit_Housing 1024px（白い粉体塗装）。
#                   ハイポリ：側面の縦スリット 36 本（幅 2mm × 高さ 50mm × 深さ 3mm、奥は暗く AO で落ちる）、
#                   下面の縁 R6、下面のビス 3 本
#     Gasket        ドームと筐体の境目の黒いゴムのパッキン（SZ_RubberBlack）
#     Dome          φ0.20 の半球、黒いスモーク樹脂（SZ_GlassObservation）。中は見えない（不透明の黒い鏡面）
#     IndicatorLamp ドームの縁の前側、φ6mm（SZ_EmitSignal）
#   ※静的な天井の機器なので sz.static_environment()（プレビューで床を置かず、真下から見上げるため）
#   三角形予算 2,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "ObserverUnit"
sz.begin(ASSET, category="Facility", target_scene="全シーン（ハブ、各検査室）", purpose="天井の観測ユニット（検査官の目と声）")
sz.static_environment()

ZT, ZB = -0.36, -0.46          # 筐体の上面・下面
RH = 0.12                      # 筐体の半径
RD = 0.10                      # ドームの半径


def arc(c, r, a0, a1, n):
    return [(c[0] + r * math.cos(a0 + (a1 - a0) * i / n), c[1] + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def lathe(profile, steps):
    bm = bmesh.new()
    verts = [bm.verts.new((r, 0.0, z)) for r, z in profile]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=2 * math.pi, steps=steps, use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-7)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def cyl(name, r, z0, z1, seg=24, high=False):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    bmesh.ops.translate(bm, vec=(0, 0, (z0 + z1) / 2), verts=bm.verts)
    return sz.new_mesh(name, bm, high=high)


def housing_profile(fillet_n):
    """筐体の閉じた断面：上面の中心 → 上の角（R2）→ 側面 → 下の角（R6）→ 下面の中心。"""
    p = [(0.0, ZT)]
    p += arc((RH - 0.002, ZT - 0.002), 0.002, math.pi / 2, 0.0, max(1, fillet_n // 2))
    p += arc((RH - 0.006, ZB + 0.006), 0.006, 0.0, -math.pi / 2, fillet_n)
    p += [(0.0, ZB)]
    return p


# ─── 天井プレート・パイプ ───────────────────────────────────────────────
plate = cyl("CeilingPlate", 0.11, -0.01, 0.0, seg=32)
sz.bevel(plate, width=0.002, segments=2)
sz.smooth(plate)
sz.assign(plate, sz.lib("SZ_PaintWhite"))
pipe = cyl("Pipe", 0.015, ZT, -0.01, seg=16)
sz.smooth(pipe)
sz.assign(pipe, sz.lib("SZ_SteelBrushed"))

# ─── 筐体（ローポリ / ハイポリ）────────────────────────────────────────
housing = sz.new_mesh("Housing", lathe(housing_profile(3), 40))
sz.smooth(housing, angle_deg=40)

housing_hi = sz.new_mesh("Housing_high", lathe(housing_profile(8), 144), high=True)
for i in range(36):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.002, 0.008, 0.050), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, RH - 0.003 + 0.004, (ZT + ZB) / 2), verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(2 * math.pi * i / 36, 3, "Z"))
    sz.boolean(housing_hi, sz.new_mesh(f"Slit{i}", bm, high=True))
# 下面のビス 3 本（ドームの外側、半径 0.108）
bm = bmesh.new()
bm.from_mesh(housing_hi.data)
for i in range(3):
    a = 2 * math.pi * i / 3 + math.pi / 6
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.0035, radius2=0.003, depth=0.0016)
    bmesh.ops.translate(bm, vec=(0.108 * math.cos(a), 0.108 * math.sin(a), ZB - 0.0006), verts=r["verts"])
bm.to_mesh(housing_hi.data)
bm.free()
sz.smooth(housing_hi, angle_deg=35, weighted=True)
sz.bake_from(housing, housing_hi)

mat, nodes, links, bsdf, out = sz.baked_material("U_ObserverUnit_Housing", size=1024,
                                                 cage_extrusion=0.004, max_ray=0.012, ao_distance=0.03)
tc = nodes.new("ShaderNodeTexCoord")
yuzu = nodes.new("ShaderNodeTexNoise")
yuzu.inputs["Scale"].default_value = 330.0       # ~3mm のゆず肌（Object 座標 = m）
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
sz.assign(housing_hi, mat)        # S2A の法線ベイクで、ゆず肌のバンプもハイポリ側から拾う
sz.uv_unwrap(housing)

# ─── パッキン・ドーム・状態ランプ ───────────────────────────────────────
gasket = sz.new_mesh("Gasket", lathe([(RD - 0.002, ZB + 0.0005), (RD + 0.004, ZB + 0.0005),
                                       (RD + 0.004, ZB - 0.005), (RD - 0.002, ZB - 0.005), (RD - 0.002, ZB + 0.0005)], 40))
sz.smooth(gasket, angle_deg=40, weighted=False)
sz.assign(gasket, sz.lib("SZ_RubberBlack"))

zc = ZB - 0.005
dome_prof = [(RD * math.cos(a), zc - RD * math.sin(a)) for a in [math.pi / 2 * i / 8 for i in range(9)]]
dome = sz.new_mesh("Dome", lathe(dome_prof, 32))
sz.smooth(dome, angle_deg=60, weighted=False)
sz.assign(dome, sz.lib("SZ_GlassObservation"))

lamp = cyl("IndicatorLamp", 0.003, ZB - 0.0012, ZB, seg=12)
lamp.data.transform(Matrix.Translation((0, 0.110, 0)))
sz.assign(lamp, sz.lib("SZ_EmitSignal"))

sz.preview_camera("below", (0.25, -0.35, -1.95), (0, 0, -0.42), 50.0)
sz.preview_camera("side", (0.0, -1.0, -0.5), (0, 0, -0.38), 50.0)
sz.finish(tri_budget=2000, render_samples=96)
