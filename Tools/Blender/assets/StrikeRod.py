# B02 打撃棒（StrikeRod）
# 設計メモ
#   参考：医療用の打腱器、計測用のテストバー（木の棒ではなく、精度のある支給品）
#   部品表（単位 m、原点はグリップの下端＝振るときの回転軸、棒は +Y に全長 1.0m）
#     Grip      長さ 0.25m、φ0.035。ハイポリで 1.5cm ピッチの環状の溝を作り焼く（黒いゴム）
#     Shaft     φ0.028 → 先端 φ0.036 の先太り（白い樹脂）
#               ※グリップとシャフトは 1 つの固有材質 U_StrikeRod_Body（1024px）を共有し、高さ（Object 座標の Y）で塗り分ける
#     Collar    境目のリング 幅 5mm（SZ_Accent0）
#     TipCap    先端のステンレスのキャップ（SZ_SteelBrushed）
#     ModelText 型番 "SZ-100" の薄い印刷（暗灰、表面から 0.2mm）
#   三角形予算 1,200
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "StrikeRod"
sz.begin(ASSET, category="Suikawari", target_scene="Game_Suikawari（一人称の手元）", purpose="スイカ割りで振る打撃棒")

GL = 0.25          # グリップの長さ
L = 1.0


def lathe_y(profile, steps):
    """(半径, Y) の断面を Y 軸まわりに回す。"""
    bm = bmesh.new()
    verts = [bm.verts.new((r, y, 0.0)) for r, y in profile]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 1, 0), angle=2 * math.pi, steps=steps, use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def grip_profile(res):
    e = 0.003
    return [(0.0, 0.0), (0.0175 - e, 0.0), (0.0175, e), (0.0175, GL), (0.0, GL)]


def shaft_profile():
    return [(0.0, GL), (0.014, GL), (0.018, L - 0.03), (0.0, L - 0.03)]


grip = sz.new_mesh("Grip", lathe_y(grip_profile(0), 16))
sz.smooth(grip, angle_deg=40, weighted=False)
shaft = sz.new_mesh("Shaft", lathe_y(shaft_profile(), 16))
sz.smooth(shaft, angle_deg=40, weighted=False)

# ハイポリ：グリップの環状の溝（閉じた立体を、輪のカッターで彫る）
grip_hi = sz.new_mesh("Grip_high", lathe_y([(0.0, 0.0), (0.0145, 0.0), (0.0175, 0.003), (0.0175, GL), (0.0, GL)], 64), high=True)
for i in range(1, 16):
    y = 0.012 + i * 0.015
    if y > GL - 0.012:
        break
    cutter = sz.new_mesh(f"Ring{i}", lathe_y([(0.0160, y - 0.0015), (0.03, y - 0.0015), (0.03, y + 0.0015), (0.0160, y + 0.0015), (0.0160, y - 0.0015)], 48), high=True)
    sz.boolean(grip_hi, cutter)
sz.smooth(grip_hi, angle_deg=40, weighted=False)
sz.bake_from(grip, grip_hi)
shaft_hi = sz.new_mesh("Shaft_high", lathe_y(shaft_profile(), 64), high=True)
sz.smooth(shaft_hi, angle_deg=40, weighted=False)
sz.bake_from(shaft, shaft_hi)

mat, nodes, links, bsdf, out = sz.baked_material("U_StrikeRod_Body", size=1024,
                                                 cage_extrusion=0.003, max_ray=0.008, ao_distance=0.01)
tc = nodes.new("ShaderNodeTexCoord")
sep = nodes.new("ShaderNodeSeparateXYZ")
links.new(tc.outputs["Object"], sep.inputs["Vector"])
is_grip = nodes.new("ShaderNodeMath")
is_grip.operation = "LESS_THAN"
is_grip.inputs[1].default_value = GL
links.new(sep.outputs["Y"], is_grip.inputs[0])
col = nodes.new("ShaderNodeMixRGB")
col.inputs["Color1"].default_value = sz.hex_lin("#E8E8E4")       # 白い樹脂
col.inputs["Color2"].default_value = sz.hex_lin("#141516")       # 黒いゴム
links.new(is_grip.outputs[0], col.inputs["Fac"])
links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
rough = nodes.new("ShaderNodeMapRange")
rough.inputs["To Min"].default_value, rough.inputs["To Max"].default_value = 0.50, 0.86
links.new(is_grip.outputs[0], rough.inputs["Value"])
links.new(rough.outputs["Result"], bsdf.inputs["Roughness"])
bsdf.inputs["Metallic"].default_value = 0.0
sz.assign(grip, mat)
sz.assign(shaft, mat)
sz.uv_unwrap(grip)
sz.uv_unwrap(shaft)

collar = sz.new_mesh("Collar", lathe_y([(0.0, GL - 0.0025), (0.0182, GL - 0.0025), (0.0182, GL + 0.0025), (0.0, GL + 0.0025)], 16))
sz.smooth(collar, angle_deg=40, weighted=False)
sz.assign(collar, sz.lib("SZ_Accent0"))
tip = sz.new_mesh("TipCap", lathe_y([(0.0, L - 0.032), (0.0185, L - 0.032), (0.0185, L - 0.008), (0.012, L - 0.0015), (0.0, L)], 16))
sz.smooth(tip, angle_deg=50, weighted=False)
sz.assign(tip, sz.lib("SZ_SteelBrushed"))


# 型番の印刷：シャフトの上面（Blender +Z = Unity +Y。構えたときにカメラに見える側）に巻き付けた薄い文字
def printed_text(name, text, size, y_center, r):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = 0.0
    cu.resolution_u = 3
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    for v in bm.verts:
        u, w, _ = v.co                     # 文字は棒の長さ方向（Y）に沿って読む
        th = w / r
        v.co = Vector((-r * math.sin(th), y_center + u, r * math.cos(th)))   # X を反転しないと鏡文字になる
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:                     # 外向き（+Z 側）にそろえる
        if f.normal.dot(Vector((f.calc_center_median().x, 0, f.calc_center_median().z))) < 0:
            f.normal_flip()
    return sz.new_mesh(name, bm)


ry = 0.014 + (0.018 - 0.014) * ((0.62 - GL) / (L - 0.03 - GL)) + 0.0002
txt = printed_text("ModelText", "SZ-100", 0.012, 0.62, ry)
sz.assign(txt, sz.material("U_StrikeRod_Print", base="#5A5C5E", roughness=0.5))

sz.preview_camera("closeup", (0.12, 0.08, 0.20), (0, 0.24, 0), 50.0)
sz.preview_camera("print", (0.05, 0.50, 0.16), (0, 0.62, 0), 50.0)
sz.preview_camera("whole", (0.45, 0.5, 0.9), (0, 0.5, 0), 50.0)
sz.finish(tri_budget=1200, render_samples=96)
