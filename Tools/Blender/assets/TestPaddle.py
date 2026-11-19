# E02 ラケット（TestPaddle）
# 設計メモ
#   参考：競技用ではない、施設の検査用パドル。ラバーは無地の黒と暗灰。
#   部品表（単位 m、原点はブレードの中心、ブレードの面は +Y（相手側）、グリップは -Z（下）に伸びる）
#     Blade        0.15（X）× 0.16（Z）の楕円、厚さ 6mm の白い樹脂（SZ_PlasticWhite）
#     EdgeTape     縁の暗灰のテープ（SZ_PaintDarkGrey）
#     RubberFront  +Y 面の黒いラバー 2mm（SZ_RubberBlack） / RubberBack  -Y 面の暗灰のラバー 2mm（SZ_PaintDarkGrey）
#     Handle       長さ 0.1m のグリップ（U_TestPaddle_Handle 1024px）。ハイポリで人差し指の凹みと、
#                  被験者側（-Y）の面に "SZ-300" の刻印
#     Accent       ブレードとグリップの境目のリング 幅 6mm（SZ_Accent3）
#   Unity 連携：Col_Blade（box 0.16 × 0.03 × 0.17）、Rigidbody（kinematic）、RacketController、RacketHitReporter
#   三角形予算 1,500
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "TestPaddle"
sz.begin(ASSET, category="Takkyu", target_scene="Game_Takkyu", purpose="卓球のラケット（検査用パドル）")

RX, RZ = 0.075, 0.08          # ブレードの半径（X・Z）
SEG = 32


def ellipse_slab(name, rx, rz, y0, y1, seg=SEG, cz=0.0):
    """Y 方向に厚みのある楕円の板（両面と側面）。"""
    bm = bmesh.new()
    f = [bm.verts.new((rx * math.cos(2 * math.pi * i / seg), y1, cz + rz * math.sin(2 * math.pi * i / seg))) for i in range(seg)]
    b = [bm.verts.new((v.co.x, y0, v.co.z)) for v in f]
    bm.faces.new(f)
    bm.faces.new(list(reversed(b)))
    for i in range(seg):
        bm.faces.new((b[i], b[(i + 1) % seg], f[(i + 1) % seg], f[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return sz.new_mesh(name, bm)


blade = ellipse_slab("Blade", RX, RZ, -0.003, 0.003)
sz.smooth(blade, angle_deg=40)
sz.assign(blade, sz.lib("SZ_PlasticWhite"))
rf = ellipse_slab("RubberFront", RX - 0.001, RZ - 0.001, 0.003, 0.005)
sz.smooth(rf, angle_deg=40, weighted=False)
sz.assign(rf, sz.lib("SZ_RubberBlack"))
rb = ellipse_slab("RubberBack", RX - 0.001, RZ - 0.001, -0.005, -0.003)
sz.smooth(rb, angle_deg=40, weighted=False)
sz.assign(rb, sz.lib("SZ_PaintDarkGrey"))
# 縁のテープ：ブレードの外周を少しだけ太らせた帯
bm = bmesh.new()
o1 = [bm.verts.new(((RX + 0.0008) * math.cos(2 * math.pi * i / SEG), 0.0035, (RZ + 0.0008) * math.sin(2 * math.pi * i / SEG))) for i in range(SEG)]
o0 = [bm.verts.new((v.co.x, -0.0035, v.co.z)) for v in o1]
for i in range(SEG):
    bm.faces.new((o0[i], o0[(i + 1) % SEG], o1[(i + 1) % SEG], o1[i]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for fc in bm.faces:
    c = fc.calc_center_median()
    if fc.normal.dot(Vector((c.x, 0, c.z))) < 0:
        fc.normal_flip()
tape = sz.new_mesh("EdgeTape", bm)
sz.smooth(tape, angle_deg=60, weighted=False)
sz.assign(tape, sz.lib("SZ_PaintDarkGrey"))

# ─── グリップ ───────────────────────────────────────────────────────────
GZ0, GZ1 = -RZ + 0.005, -RZ - 0.10      # グリップの上端・下端
GW, GD = 0.026, 0.032                    # 幅（X）・奥行き（Y）


def handle_mesh(res, high):
    bm = bmesh.new()
    seg = 12 if res == 0 else 48
    rings = []
    steps = 4 if res == 0 else 24
    for k in range(steps + 1):
        z = GZ0 + (GZ1 - GZ0) * k / steps
        flare = 1.0 + 0.10 * (k / steps) ** 2               # 下に向かって少し太る
        ring = [bm.verts.new((GW / 2 * flare * math.cos(2 * math.pi * i / seg) ** 1 * 1.0,
                              GD / 2 * flare * math.sin(2 * math.pi * i / seg), z)) for i in range(seg)]
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return sz.new_mesh("Handle_high" if high else "Handle", bm, high=high)


handle = handle_mesh(0, False)
sz.smooth(handle, angle_deg=60, weighted=False)
handle_hi = handle_mesh(1, True)
# 人差し指の凹み（+Y 面の上寄り。閉じた立体を球で彫る）
bm = bmesh.new()
bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=0.02)
bmesh.ops.scale(bm, vec=(1.0, 0.5, 1.4), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0.0, GD / 2 + 0.006, GZ0 - 0.028), verts=bm.verts)
sz.boolean(handle_hi, sz.new_mesh("FingerCut", bm, high=True))


def text_cutter(name, text, size, center, e=0.0005):
    """-Y 向きの面に彫る文字。(u, v, d) → (u, -d, v) の回転だけの写像（-Y 側から読める）。"""
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = e
    cu.resolution_u = 4
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.transform(bm, verts=bm.verts, matrix=Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0))).to_4x4())
    # 縦向き（グリップの長さ方向）に読ませるため、Y 軸まわりに 90° 回す
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return sz.new_mesh(name, bm, high=True)


sz.boolean(handle_hi, text_cutter("TextCut", "SZ-300", 0.007, (0.0, -GD / 2 * 1.05, (GZ0 + GZ1) / 2 - 0.01)))
sz.smooth(handle_hi, angle_deg=40, weighted=True)
sz.bake_from(handle, handle_hi)
mat, nodes, links, bsdf, out = sz.baked_material("U_TestPaddle_Handle", size=1024,
                                                 cage_extrusion=0.004, max_ray=0.01, ao_distance=0.01)
bsdf.inputs["Base Color"].default_value = sz.hex_lin("#E8E8E4")
bsdf.inputs["Roughness"].default_value = 0.55
bsdf.inputs["Metallic"].default_value = 0.0
sz.assign(handle, mat)
sz.uv_unwrap(handle)

bm = bmesh.new()
seg = 16
top = [bm.verts.new((GW / 2 * 1.08 * math.cos(2 * math.pi * i / seg), GD / 2 * 1.08 * math.sin(2 * math.pi * i / seg), GZ0 + 0.003)) for i in range(seg)]
bot = [bm.verts.new((v.co.x, v.co.y, GZ0 - 0.003)) for v in top]
for i in range(seg):
    bm.faces.new((bot[i], bot[(i + 1) % seg], top[(i + 1) % seg], top[i]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for fc in bm.faces:
    c = fc.calc_center_median()
    if fc.normal.dot(Vector((c.x, c.y, 0))) < 0:
        fc.normal_flip()
acc = sz.new_mesh("Accent", bm)
sz.smooth(acc, angle_deg=60, weighted=False)
sz.assign(acc, sz.lib("SZ_Accent3"))

# ─── Unity 連携 ─────────────────────────────────────────────────────────
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(0.16, 0.03, 0.17), verts=bm.verts)
sz.collider(sz.new_mesh("Blade", bm), shape="box")
sz.component(None, "Rigidbody", values={"isKinematic": True, "useGravity": False, "interpolation": "Interpolate"})
sz.component(None, "RacketController")
sz.component(None, "RacketHitReporter")

sz.preview_camera("player", (0.12, -0.7, 0.08), (0, 0, -0.04), 35.0)
sz.preview_camera("front", (-0.25, 0.45, 0.1), (0, 0, -0.04), 35.0)
sz.finish(tri_budget=1500, render_samples=96)
