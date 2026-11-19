# F03 輪投げの床（WanageFloor）
# 設計メモ
#   8 × 8m の床。真上から見下ろされ、浅い角度の光で影が長く伸びる前提。原点は中心（床の上面が原点の高さ）。
#   部品表
#     Plate      8 × 8 × 0.05m（SZ_FloorResin）。部屋の一段低い所（深さ 0.05）にはまり、上面が部屋の床と同じ高さになる
#     Joints     1m グリッドのごく浅い目地（幅 6mm、暗めの明灰、表面から 0.3mm）
#     CenterMark 中心の十字の刻印（暗灰、0.4m）
#     ThrowZone  手前（-Y 端）の 2 × 0.6m の暗灰のプレートと、白い "THROW"
#     EdgeLine   外周の幅 2cm の、ごく弱い発光ライン（固有材質、発光の強さ 0.6）
#   Unity 連携：Sock_ThrowOrigin (0, -3.7, 1.2) +Y 向き。sz.static_environment()
#   三角形予算 1,500
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)

ASSET = "WanageFloor"
sz.begin(ASSET, category="Wanage", target_scene="Game_Wanage", purpose="輪投げの床（8 × 8m）")
sz.static_environment()

S = 8.0


def boxes(name, items, mat):
    bm = bmesh.new()
    for size, center in items:
        r = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=size, verts=r["verts"])
        bmesh.ops.translate(bm, vec=center, verts=r["verts"])
    o = sz.new_mesh(name, bm)
    sz.assign(o, mat)
    return o


boxes("Plate", [((S, S, 0.05), (0, 0, -0.025))], sz.lib("SZ_FloorResin"))
joints = []
for i in range(1, int(S)):
    c = -S / 2 + i
    joints.append(((0.006, S - 0.04, 0.0006), (c, 0, 0.0003)))
    joints.append(((S - 0.04, 0.006, 0.0006), (0, c, 0.0003)))
boxes("Joints", joints, sz.material("U_WanageFloor_Joint", base="#8E908E", roughness=0.5))
boxes("CenterMark", [((0.4, 0.012, 0.0008), (0, 0, 0.0004)), ((0.012, 0.4, 0.0008), (0, 0, 0.0004))], sz.lib("SZ_PaintDarkGrey"))
boxes("ThrowZone", [((2.0, 0.6, 0.002), (0, -3.7, 0.001))], sz.lib("SZ_PaintDarkGrey"))
e = 0.02
boxes("EdgeLine", [((S, e, 0.001), (0, S / 2 - e / 2, 0.0005)), ((S, e, 0.001), (0, -S / 2 + e / 2, 0.0005)),
                   ((e, S, 0.001), (S / 2 - e / 2, 0, 0.0005)), ((e, S, 0.001), (-S / 2 + e / 2, 0, 0.0005))],
      sz.material("U_WanageFloor_Edge", base="#D8DAD8", roughness=0.5, emission="#FFFFFF", intensity=0.6))

# "THROW"（+Y を向いて立つ人から読める向き。床に貼った薄い文字）
cu = bpy.data.curves.new("ThrowText", "FONT")
cu.body = "THROW"
cu.size = 0.22
cu.extrude = 0.0004
cu.resolution_u = 3
cu.space_character = 1.15
cu.align_x, cu.align_y = "CENTER", "CENTER"
ob = bpy.data.objects.new("ThrowText", cu)
bpy.context.scene.collection.objects.link(ob)
bpy.context.view_layer.update()
me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
bpy.data.objects.remove(ob, do_unlink=True)
bm = bmesh.new()
bm.from_mesh(me)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
bmesh.ops.translate(bm, vec=(0, -3.7, 0.0026), verts=bm.verts)
txt = sz.new_mesh("ThrowText", bm)
sz.assign(txt, sz.lib("SZ_PaintWhite"))

sz.socket("ThrowOrigin", (0, -3.7, 1.2), facing=(0, 1, 0))
sz.preview_camera("top", (0.001, 0.001, 12.0), (0, 0, 0), 35.0)
sz.finish(tri_budget=1500, render_samples=48)
