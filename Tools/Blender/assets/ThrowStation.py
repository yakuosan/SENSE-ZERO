# D03 投てき台（ThrowStation）
# 設計メモ
#   参考：工場の床に埋め込むステンレスの縞鋼板（チェッカープレート）、医療用の器械台（1 本脚、円形ベース）
#   部品表（単位 m、原点は被験者が立つ床の中心、正面 +Y = ゴミ箱の方向）
#     StandPlate 1.2 × 0.8 × 厚さ 15mm。縞鋼板（突起は手続き的なバンプ → 法線に焼く）。前端 55mm は平らな帯で、
#                凹み文字 "THROW"（高さ 40mm、深さ 0.6mm、ハイポリから焼く）。U_ThrowStation_Plate 1024px、Metallic 1。
#     PlateLine  前端の細いライン 1.1m × 4mm（SZ_Accent2）。見える面積の約 0.5%。
#     TrayBase   円形ベース φ300 × 12mm（SZ_PaintDarkGrey）＋ゴムの敷き（SZ_RubberBlack）
#     TrayPost   支柱 φ32（SZ_SteelBrushed）、上下にカラー
#     TrayTop    天板 0.30 × 0.20 × 25mm、高さ 0.9m。深さ 12mm の浅い凹み（SZ_PaintWhite）
#   Unity 連携：Sock_ThrowOrigin (0.25, 0.4, 1.45) 正面 +Y、当たり判定（床プレート・天板・支柱）
#   三角形予算 2,500
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Vector

ASSET = "ThrowStation"
sz.begin(ASSET, category="Gomibako", target_scene="Game_Gomibako", purpose="ゴミ箱投げの立ち位置と紙くずのトレイ")

PT = 0.015                      # 床プレートの厚さ
TX, TY = 0.45, 0.20             # トレイの位置
TOP_Z = 0.90                    # 天板の上面


def box(name, size, center, high=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return sz.new_mesh(name, bm, high=high)


def cyl(name, r, z0, z1, x=0.0, y=0.0, seg=24, high=False):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    bmesh.ops.translate(bm, vec=(x, y, (z0 + z1) / 2), verts=bm.verts)
    return sz.new_mesh(name, bm, high=high)


def text_cutter(name, text, size, center, e=0.0006):
    """上向きの面に彫る文字。テキストの表は +Z、+Y から見て（立つ人の目線で）読める向き。"""
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = e
    cu.space_character = 1.15
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(me)
    # フォントから作ったメッシュは重複頂点と潰れた面を含み、そのまま EXACT で削ると板の大きな範囲が欠ける
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    nm = sum(1 for e in bm.edges if not e.is_manifold)
    if nm:
        sz.warn(f"{name}: 文字のカッターに非多様体の辺が {nm} 本")
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    return sz.new_mesh(name, bm, high=True)


# ─── 床プレート ─────────────────────────────────────────────────────────
# ローポリは面取り無しのフラットな箱。1.2m の上面 1 枚に、面取りの傾いた頂点法線が補間されると、
# ベイクのレイが斜めになって対角線の段差と文字のにじみが出たため。面取りのハイライトは法線マップが受け持つ。
plate = box("StandPlate", (1.2, 0.8, PT), (0, 0, PT / 2))
sz.flat(plate)

plate_hi = box("StandPlate_high", (1.2, 0.8, PT), (0, 0, PT / 2), high=True)
sz.bevel(plate_hi, width=0.003, segments=4)
sz.boolean(plate_hi, text_cutter("TextCut", "THROW", 0.040, (0, 0.368, PT)))
# 文字を抜いた上面は大きな n 角形になる。面取りの傾いた頂点法線が面全体に補間されて扇形の陰が出るので、
# Weighted Normal で大きな面の向きを優先させる（ハイポリの陰影はそのまま法線マップに焼かれる）
sz.smooth(plate_hi, angle_deg=35, weighted=True)
sz.bake_from(plate, plate_hi)

mat, nodes, links, bsdf, out = sz.baked_material("U_ThrowStation_Plate", size=1024,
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


# 縞鋼板：ピッチ 32mm のセルごとに、±45° の細長い突起（25 × 6mm）を市松に向きを変えて並べる
tc = nodes.new("ShaderNodeTexCoord")
sxyz = nodes.new("ShaderNodeSeparateXYZ")
links.new(tc.outputs["Object"], sxyz.inputs["Vector"])
X, Y = sxyz.outputs["X"], sxyz.outputs["Y"]
PITCH = 0.032
px, py = m("DIVIDE", X, PITCH), m("DIVIDE", Y, PITCH)
cx, cy = m("FLOOR", px), m("FLOOR", py)
fx, fy = m("SUBTRACT", m("SUBTRACT", px, cx), 0.5), m("SUBTRACT", m("SUBTRACT", py, cy), 0.5)
parity = m("MULTIPLY", m("FRACT", m("MULTIPLY", m("ADD", cx, cy), 0.5)), 2.0)    # 0 / 1（負の座標でも正しい）
a = m("ADD", fx, m("MULTIPLY", m("SUBTRACT", fy, fx), parity))
b = m("ADD", fy, m("MULTIPLY", m("SUBTRACT", fx, fy), parity))
uu = m("MULTIPLY", m("ADD", a, b), 0.7071)
vv = m("MULTIPLY", m("SUBTRACT", a, b), 0.7071)
dist = m("ADD", m("DIVIDE", m("ABSOLUTE", uu), 0.40), m("DIVIDE", m("ABSOLUTE", vv), 0.095))
lug = nodes.new("ShaderNodeMapRange")
lug.clamp = True
lug.inputs["From Min"].default_value, lug.inputs["From Max"].default_value = 0.75, 1.0
lug.inputs["To Min"].default_value, lug.inputs["To Max"].default_value = 1.0, 0.0
links.new(dist, lug.inputs["Value"])
# 前端 55mm の帯（文字の場所）と、縁から 12mm は突起なし
band = m("LESS_THAN", Y, 0.4 - 0.055)
inside = m("MULTIPLY", m("LESS_THAN", m("ABSOLUTE", X), 0.6 - 0.012), m("GREATER_THAN", Y, -0.4 + 0.012))
height = m("MULTIPLY", m("MULTIPLY", lug.outputs["Result"], band), inside)
bump = nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 1.0
bump.inputs["Distance"].default_value = 0.0012       # 突起の高さ 1.2mm
links.new(height, bump.inputs["Height"])
lf = nodes.new("ShaderNodeTexNoise")
lf.inputs["Scale"].default_value = 2.5
lf.inputs["Detail"].default_value = 1.0
links.new(tc.outputs["Object"], lf.inputs["Vector"])
hair = nodes.new("ShaderNodeTexNoise")                # 圧延方向（X）の弱いヘアライン
hair.inputs["Scale"].default_value = 60.0
hair.inputs["Detail"].default_value = 3.0
mapping = nodes.new("ShaderNodeMapping")
mapping.inputs["Scale"].default_value = (0.05, 20.0, 1.0)
links.new(tc.outputs["Object"], mapping.inputs["Vector"])
links.new(mapping.outputs["Vector"], hair.inputs["Vector"])
rough = m("ADD", m("ADD", 0.30, m("MULTIPLY", m("SUBTRACT", lf.outputs["Fac"], 0.5), 0.08)),
          m("MULTIPLY", m("SUBTRACT", hair.outputs["Fac"], 0.5), 0.06))
links.new(rough, bsdf.inputs["Roughness"])
bsdf.inputs["Base Color"].default_value = sz.hex_lin("#C4C6C7")
bsdf.inputs["Metallic"].default_value = 1.0
links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
sz.assign(plate, mat)
sz.assign(plate_hi, mat)      # 縞の突起（バンプ）を、S2A の法線ベイクでハイポリ側から拾うため
sz.uv_unwrap(plate)

line = box("PlateLine", (1.1, 0.004, 0.0004), (0, 0.395 - 0.012, PT + 0.0002))
sz.assign(line, sz.lib("SZ_Accent2"))

# ─── トレイ（器械台）────────────────────────────────────────────────────
base = cyl("TrayBase", 0.15, PT + 0.004, PT + 0.016, TX, TY, seg=32)
sz.bevel(base, width=0.003, segments=2)
sz.smooth(base)
sz.assign(base, sz.lib("SZ_PaintDarkGrey"))
pad = cyl("TrayPad", 0.146, PT, PT + 0.004, TX, TY, seg=32)
sz.assign(pad, sz.lib("SZ_RubberBlack"))

collar_lo = cyl("PostCollarLow", 0.024, PT + 0.016, PT + 0.046, TX, TY, seg=20)
sz.bevel(collar_lo, width=0.002, segments=2)
sz.smooth(collar_lo)
post = cyl("TrayPost", 0.016, PT + 0.046, TOP_Z - 0.055, TX, TY, seg=16)
sz.smooth(post)
collar_hi = cyl("PostCollarHigh", 0.024, TOP_Z - 0.055, TOP_Z - 0.025, TX, TY, seg=20)
sz.bevel(collar_hi, width=0.002, segments=2)
sz.smooth(collar_hi)
for o in (collar_lo, post, collar_hi):
    sz.assign(o, sz.lib("SZ_SteelBrushed"))

top = box("TrayTop", (0.30, 0.20, 0.025), (TX, TY, TOP_Z - 0.0125))
pan = box("PanCut", (0.27, 0.17, 0.03), (TX, TY, TOP_Z - 0.012 + 0.015))
sz.boolean(top, pan)
sz.bevel(top, width=0.003, segments=2, angle_deg=40)
sz.smooth(top)
sz.assign(top, sz.lib("SZ_PaintWhite"))

# ─── Unity 連携 ─────────────────────────────────────────────────────────
sz.socket("ThrowOrigin", (0.25, 0.4, 1.45), facing=(0, 1, 0))
sz.collider(box("Plate", (1.2, 0.8, PT), (0, 0, PT / 2)), shape="box")
sz.collider(box("TrayTop", (0.30, 0.20, 0.025), (TX, TY, TOP_Z - 0.0125)), shape="box")
sz.collider(box("TrayPost", (0.05, 0.05, TOP_Z - PT), (TX, TY, (TOP_Z + PT) / 2)), shape="box")

sz.preview_camera("eye", (0.0, -0.05, 1.6), (0.15, 0.9, 0.25), 18.0)
sz.preview_camera("plate", (-0.35, -0.55, 0.9), (0.0, 0.15, 0.0), 35.0)
sz.finish(tri_budget=2500, render_samples=96)
