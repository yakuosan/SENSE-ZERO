# F01 輪投げのポール（RingPole）
# 設計メモ
#   参考：計測機器のような目盛り付きのステンレスのポール、実験室のスタンド
#   部品表（単位 m、原点は台座の底面の中心）
#     Base     φ0.3 × 0.04m の台座。U_RingPole_Base 512px（暗灰の塗装）。ハイポリで上面の放射状の溝 8 本
#     Bumper   台座の縁のゴムのバンパー（SZ_RubberBlack）
#     Shaft    φ0.04 × 0.6m（高さ 0.04〜0.64、SZ_SteelBrushed）
#     Ticks    0.1m ごとの暗灰の目盛りリング（SZ_PaintDarkGrey）
#     TopCap   頂上の半球 φ0.05（SZ_AccentEmit4）
#   ※WanageController がフェーズごとにポールの高さを変える（Shaft と Ticks を Y 方向に伸ばし、TopCap を上下に動かす）。
#     そのため Shaft・Ticks・TopCap は別のオブジェクトにしておく。
#   Unity 連携：Col_Shaft（capsule）
#   三角形予算 1,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "RingPole"
sz.begin(ASSET, category="Wanage", target_scene="Game_Wanage", purpose="輪投げのポール")

BR, BH = 0.15, 0.04
SR, ST, SH = 0.02, 0.04, 0.64        # 半径、下端、上端


def lathe(profile, steps):
    bm = bmesh.new()
    verts = [bm.verts.new((r, 0.0, z)) for r, z in profile]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=2 * math.pi, steps=steps, use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def base_profile(n):
    """台座の断面。上の角は n 段の円弧で丸める（縁はバンパーが覆う）。"""
    corner = [(BR - 0.012 + 0.004 * math.cos(a), BH - 0.004 + 0.004 * math.sin(a))
              for a in [math.pi / 2 * i / n for i in range(n + 1)]]
    return [(0.0, 0.0), (BR - 0.008, 0.0)] + corner + [(0.0, BH)]


base = sz.new_mesh("Base", lathe(base_profile(2), 32))
sz.smooth(base, angle_deg=40)
base_hi = sz.new_mesh("Base_high", lathe(base_profile(4), 96), high=True)
for k in range(8):                       # 上面の放射状の溝（閉じた立体を彫る）
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.004, 0.09, 0.006), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, 0.075, BH), verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(2 * math.pi * k / 8, 3, "Z"))
    sz.boolean(base_hi, sz.new_mesh(f"Groove{k}", bm, high=True))
sz.smooth(base_hi, angle_deg=35, weighted=True)
sz.bake_from(base, base_hi)
mat, nodes, links, bsdf, out = sz.baked_material("U_RingPole_Base", size=512,
                                                 cage_extrusion=0.004, max_ray=0.01, ao_distance=0.02)
bsdf.inputs["Base Color"].default_value = sz.hex_lin("#3A3C3E")
bsdf.inputs["Roughness"].default_value = 0.48
bsdf.inputs["Metallic"].default_value = 0.0
sz.assign(base, mat)
sz.assign(base_hi, mat)
sz.uv_unwrap(base)

bumper = sz.new_mesh("Bumper", lathe([(BR - 0.009, 0.004), (BR, 0.004), (BR + 0.004, 0.012), (BR + 0.004, 0.028),
                                       (BR, 0.036), (BR - 0.009, 0.036), (BR - 0.009, 0.004)], 32))
sz.smooth(bumper, angle_deg=50, weighted=False)
sz.assign(bumper, sz.lib("SZ_RubberBlack"))

shaft = sz.new_mesh("Shaft", lathe([(0.0, ST), (SR, ST), (SR, SH), (0.0, SH)], 16))
sz.smooth(shaft, angle_deg=40, weighted=False)
sz.assign(shaft, sz.lib("SZ_SteelBrushed"))
bm = bmesh.new()
for i in range(1, 6):
    z = ST + 0.1 * i
    r = bmesh.ops.create_cone(bm, cap_ends=False, segments=16, radius1=SR + 0.0008, radius2=SR + 0.0008, depth=0.004)
    bmesh.ops.translate(bm, vec=(0, 0, z), verts=r["verts"])
ticks = sz.new_mesh("Ticks", bm)
sz.smooth(ticks, angle_deg=60, weighted=False)
sz.assign(ticks, sz.lib("SZ_PaintDarkGrey"))
cap = sz.new_mesh("TopCap", lathe([(0.025 * math.cos(a), SH + 0.025 * math.sin(a)) for a in [math.pi / 2 * i / 4 for i in range(5)]] , 16))
sz.smooth(cap, angle_deg=60, weighted=False)
sz.assign(cap, sz.lib("SZ_AccentEmit4"))

bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=SR, radius2=SR, depth=SH)
bmesh.ops.translate(bm, vec=(0, 0, SH / 2), verts=bm.verts)
sz.collider(sz.new_mesh("Shaft", bm), shape="capsule")

sz.preview_camera("top", (0.001, 0.001, 2.2), (0, 0, 0), 35.0)
sz.finish(tri_budget=1000, render_samples=64)
