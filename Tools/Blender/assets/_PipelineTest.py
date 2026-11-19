# パイプライン動作確認用のテストアセット（ゲームでは使わない）
import sys
sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib
import bmesh
import sz_pipeline as sz
importlib.reload(sz)

sz.begin("SZPipelineTest", category="_Test", target_scene="(none)", purpose="パイプライン検証")

# 低ポリ本体
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(0.4, 0.3, 0.5), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, 0, 0.25 + 0.02), verts=bm.verts)
body = sz.new_mesh("Body", bm)
sz.bevel(body, width=0.01, segments=3)
sz.smooth(body)

# 高ポリ（溝付き）
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(0.4, 0.3, 0.5), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, 0, 0.27), verts=bm.verts)
high = sz.new_mesh("Body_high", bm, high=True)
sz.bevel(high, width=0.01, segments=6)
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(0.004, 0.02, 0.6), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, -0.15, 0.27), verts=bm.verts)
cut = sz.new_mesh("Cut", bm, high=True)
sz.boolean(high, cut)
sz.smooth(high, weighted=False)
sz.bake_from(body, high)

mat, nodes, links, bsdf, out = sz.baked_material("U_SZPipelineTest_Body", size=1024)
tc = nodes.new("ShaderNodeTexCoord")
noise = nodes.new("ShaderNodeTexNoise")
noise.inputs["Scale"].default_value = 400.0
noise.inputs["Detail"].default_value = 2.0
links.new(tc.outputs["Object"], noise.inputs["Vector"])
bump = nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.08
bump.inputs["Distance"].default_value = 0.0005
links.new(noise.outputs["Fac"], bump.inputs["Height"])
links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
bsdf.inputs["Base Color"].default_value = sz.hex_lin("#E8E8E4")
bsdf.inputs["Roughness"].default_value = 0.42
sz.assign(body, mat)
sz.uv_unwrap(body)

# 発光ストリップ（数値材質、スクリプト制御）
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(0.3, 0.01, 0.03), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, -0.152, 0.42), verts=bm.verts)
strip = sz.new_mesh("Strip", bm)
sz.assign(strip, sz.material("U_SZPipelineTest_Strip", base="#202020", emission="#FFFFFF", intensity=4, scripted=True))

# 足（ライブラリ材質）
for i, (x, y) in enumerate([(-0.15, -0.1), (0.15, -0.1), (-0.15, 0.1), (0.15, 0.1)]):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.02, radius2=0.02, depth=0.02)
    bmesh.ops.translate(bm, vec=(x, y, 0.01), verts=bm.verts)
    f = sz.new_mesh(f"Foot{i}", bm)
    sz.assign(f, sz.lib("SZ_RubberBlack"))

# コライダー・トリガー
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(0.4, 0.3, 0.52), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, 0, 0.26), verts=bm.verts)
sz.collider(sz.new_mesh("Body", bm), shape="box")
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(0.2, 0.2, 0.1), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, 0, 0.6), verts=bm.verts)
sz.collider(sz.new_mesh("Zone", bm), shape="box", trigger=True, tag="Trashcan")

# ピボット・ソケット（座標系の検証用）
neck = sz.empty("Neck", (0, 0, 0.5))
sz.socket("AxisTest", (1, 2, 0.5), facing=(0, -1, 0))
sz.socket("FacePlusX", (0, 0, 1), facing=(1, 0, 0))

sz.component(None, "Rigidbody", values={"mass": 0.5, "isKinematic": True})
sz.component(None, "DarumaEnemy", refs={"neckBone": "Neck", "enemyRenderer": "Strip", "shadowObject": "Sock_AxisTest"})

sz.finish(tri_budget=3000, render_samples=48)
