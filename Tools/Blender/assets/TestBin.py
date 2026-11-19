# D01 検査用ゴミ箱（TestBin）
# 設計メモ
#   参考：病院の医療廃棄物用の円筒容器（ペダル無し、粉体塗装の鋼板、上端は板金のカール）
#   部品表（単位 m、原点は底面の中心、正面 +Y）
#     Body     外径 0.50 × 高さ 0.65、肉厚 10mm。外壁・外底・上端のカール（ビード径 13mm）。
#              U_TestBin_Body 1024px（粉体塗装の白）。ハイポリ：縦のパネルライン 4 本（幅 1.5mm 深さ 0.8mm）、
#              正面の凹み文字 "SZ-210"（高さ 28mm、深さ 0.6mm）。
#     Inner    内壁と内底。U_TestBin_Inner 512px（明灰の塗装＋内底の AO）。
#              ※ライブラリ材質には AO を焼けないため、指定の SZ_PaintLightGrey ではなく固有材質にした。
#     RimLight カールの直下に埋め込んだ発光リング 幅 12mm（SZ_AccentEmit2）。面積は外観の約 2%。
#     Bumper   下端のゴムのバンパー 高さ 40mm（SZ_RubberBlack）
#     Foot0-3  底のゴムの足 φ32 × 8mm（SZ_RubberBlack）
#   Unity 連携
#     Col_Body   16 分割の厚みのある簡易メッシュ（上が開いていて中に落ちる）。tag Trashcan
#                （PaperBall は Trashcan 以外に当たると即「外れ」にするため、縁で跳ねて入る球を外れにしない）
#     Trg_HitZone φ0.42 × 0.30m、底から 0.05m。convex trigger、tag Trashcan
#   三角形予算 3,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "TestBin"
sz.begin(ASSET, category="Gomibako", target_scene="Game_Gomibako", purpose="ゴミ箱投げの標的")

R, RI = 0.25, 0.24          # 外径・内径（肉厚 10mm）
ZB = 0.008                  # 外底の高さ（足の分だけ浮く）
ZF = ZB + 0.010             # 内底
BEAD_C, BEAD_R = (0.245, 0.6435), 0.0065   # カールの断面円


def arc(c, r, a0, a1, n):
    return [(c[0] + r * math.cos(a0 + (a1 - a0) * i / n), c[1] + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def solid_profile(fillet_n, bead_n):
    """外底の中心 → 外壁 → カール → 内壁 → 内底の中心。閉じた回転体の断面（r, z）。"""
    p = [(0.0, ZB)]
    p += arc((R - 0.006, ZB + 0.006), 0.006, -math.pi / 2, 0.0, fillet_n)        # 外底の角の R6
    p += [(R, 0.636)]
    p += arc(BEAD_C, BEAD_R, -0.25, math.pi + 0.25, bead_n)                     # カール（外 → 上 → 内）
    p += [(RI, 0.636)]
    p += arc((RI - 0.004, ZF + 0.004), 0.004, 0.0, -math.pi / 2, fillet_n)[0:]   # 内底の角の R4
    p += [(0.0, ZF)]
    return p


def lathe(profile, steps, closed=False):
    """断面を Z 軸まわりに回した bmesh。"""
    bm = bmesh.new()
    verts = [bm.verts.new((r, 0.0, z)) for r, z in profile]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    if closed:
        edges.append(bm.edges.new((verts[-1], verts[0])))
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1),
                   angle=2 * math.pi, steps=steps, use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-7)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def is_inner(f):
    c = f.calc_center_median()
    r = math.hypot(c.x, c.y)
    return ZB + 0.005 < c.z < 0.6372 and r < 0.2449


def split(bm, inner):
    """閉じた回転体を、外側（Body）と内側（Inner）に分ける。"""
    kill = [f for f in bm.faces if is_inner(f) != inner]
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    return bm


# ─── Body / Inner（ローポリ 32 分割）───────────────────────────────────
prof_lo = solid_profile(2, 6)
body = sz.new_mesh("Body", split(lathe(prof_lo, 32), inner=False))
inner = sz.new_mesh("Inner", split(lathe(prof_lo, 32), inner=True))
for o in (body, inner):
    sz.smooth(o, angle_deg=40)

# ─── ハイポリ（128 分割＋パネルライン＋凹み文字）────────────────────────
prof_hi = solid_profile(6, 16)
# ブーリアンは閉じた回転体に対して行い、最後に外側だけを残す（開いた殻を削ると、溝や文字の底ができず穴になる）
body_hi = sz.new_mesh("Body_high", lathe(prof_hi, 128), high=True)
for k, ang in enumerate((45, 135, 225, 315)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.0015, 0.004, 0.53), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, R - 0.0008 + 0.002, 0.065 + 0.265), verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(ang), 3, "Z"))
    sz.boolean(body_hi, sz.new_mesh(f"Groove{k}", bm, high=True))


def wrapped_text(name, text, size, zc, depth=0.0006, e=0.0015):
    """正面（+Y）の円筒面に巻き付けた凹み文字のカッター。"""
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = e
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    for v in bm.verts:
        u, w, d = v.co
        # 文字の表（+d）を外向きにした回転の写像（鏡像にすると面が裏返り、EXACT ブーリアンで底が内向きになる）
        rr = R - depth + e + d            # d=-e が文字の底（深さ depth）、d=+e は外側
        th = u / R
        v.co = Vector((-rr * math.sin(th), rr * math.cos(th), zc + w))   # +Y から見て左から右へ読める
    return sz.new_mesh(name, bm, high=True)


sz.boolean(body_hi, wrapped_text("TextCut", "SZ-210", 0.028, 0.47))
_bm = bmesh.new()
_bm.from_mesh(body_hi.data)
split(_bm, inner=False).to_mesh(body_hi.data)
_bm.free()
sz.smooth(body_hi, angle_deg=35, weighted=False)
sz.bake_from(body, body_hi)

# ─── 材質 ────────────────────────────────────────────────────────────────
def powder(mat_name, base_hex, rough_c, size, maps):
    mat, nodes, links, bsdf, out = sz.baked_material(mat_name, size=size, maps=maps,
                                                     cage_extrusion=0.006, max_ray=0.02, ao_distance=0.25)
    tc = nodes.new("ShaderNodeTexCoord")
    yuzu = nodes.new("ShaderNodeTexNoise")
    yuzu.inputs["Scale"].default_value = 330.0       # Object 座標（m）で ~3mm のゆず肌
    yuzu.inputs["Detail"].default_value = 1.0
    links.new(tc.outputs["Object"], yuzu.inputs["Vector"])
    lf = nodes.new("ShaderNodeTexNoise")
    lf.inputs["Scale"].default_value = 3.0
    lf.inputs["Detail"].default_value = 1.0
    links.new(tc.outputs["Object"], lf.inputs["Vector"])
    col = nodes.new("ShaderNodeMapRange")
    col.inputs["From Min"].default_value, col.inputs["From Max"].default_value = 0.3, 0.7
    col.inputs["To Min"].default_value, col.inputs["To Max"].default_value = 0.985, 1.015
    links.new(lf.outputs["Fac"], col.inputs["Value"])
    mix = nodes.new("ShaderNodeMixRGB")
    mix.blend_type = "MULTIPLY"
    mix.inputs["Fac"].default_value = 1.0
    mix.inputs["Color1"].default_value = sz.hex_lin(base_hex)
    links.new(col.outputs["Result"], mix.inputs["Color2"])
    links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])
    ro = nodes.new("ShaderNodeMapRange")
    ro.inputs["From Min"].default_value, ro.inputs["From Max"].default_value = 0.3, 0.7
    ro.inputs["To Min"].default_value, ro.inputs["To Max"].default_value = rough_c - 0.025, rough_c + 0.025
    links.new(lf.outputs["Fac"], ro.inputs["Value"])
    links.new(ro.outputs["Result"], bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = 0.0
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.06
    bump.inputs["Distance"].default_value = 0.0004
    links.new(yuzu.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


mat_body = powder("U_TestBin_Body", "#E8E8E4", 0.42, 1024, ("BaseColor", "MetallicSmoothness", "Normal", "AO"))
sz.assign(body, mat_body)
sz.assign(body_hi, mat_body)       # 法線の S2A ベイクで、ゆず肌のバンプもハイポリ側から拾うため
mat_inner = powder("U_TestBin_Inner", "#B8BABB", 0.45, 512, ("BaseColor", "MetallicSmoothness", "Normal", "AO"))
sz.assign(inner, mat_inner)


def unwrap_lathe(obj, loop_z):
    """回転体の UV：継ぎ目は背面（-Y）の縦 1 本と、指定した高さの水平ループ。正面の文字を継ぎ目から外すため。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for e in bm.edges:
        a, b = e.verts[0].co, e.verts[1].co
        back = all(abs(v.x) < 1e-4 and v.y < 0 for v in (a, b))
        loop = any(abs(a.z - z) < 1e-4 and abs(b.z - z) < 1e-4 for z in loop_z)
        e.seam = back or loop
    bm.to_mesh(obj.data)
    bm.free()
    sz.select_only([obj])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")


unwrap_lathe(body, (ZB + 0.006, 0.636))
unwrap_lathe(inner, (ZF + 0.004,))

# ─── 発光リング・バンパー・足 ─────────────────────────────────────────
ring = sz.new_mesh("RimLight", lathe([(0.2494, 0.622), (0.2506, 0.6223), (0.2506, 0.6337), (0.2494, 0.634)], 48, closed=True))
sz.assign(ring, sz.lib("SZ_AccentEmit2"))
sz.smooth(ring, angle_deg=40, weighted=False)

bump_prof = [(0.2492, ZB)] + arc((0.2525, ZB + 0.003), 0.003, -math.pi / 2, 0.0, 2) + \
            arc((0.2525, ZB + 0.037), 0.003, 0.0, math.pi / 2, 2) + [(0.2492, ZB + 0.040)]
bumper = sz.new_mesh("Bumper", lathe(bump_prof, 32, closed=True))
sz.assign(bumper, sz.lib("SZ_RubberBlack"))
sz.smooth(bumper, angle_deg=40, weighted=False)

for i in range(4):
    a = math.radians(45 + 90 * i)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.016, radius2=0.014, depth=ZB)
    bmesh.ops.translate(bm, vec=(0.18 * math.cos(a), 0.18 * math.sin(a), ZB / 2), verts=bm.verts)
    f = sz.new_mesh(f"Foot{i}", bm)
    sz.assign(f, sz.lib("SZ_RubberBlack"))
    sz.smooth(f, angle_deg=40, weighted=False)

# ─── 当たり判定 ─────────────────────────────────────────────────────────
col_prof = [(0.0, 0.0), (R, 0.0), (R, 0.65), (RI, 0.65), (RI, ZF), (0.0, ZF)]
sz.collider(sz.new_mesh("Body", lathe(col_prof, 16)), shape="mesh", tag="Trashcan")
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.21, radius2=0.21, depth=0.30)
bmesh.ops.translate(bm, vec=(0, 0, 0.05 + 0.15), verts=bm.verts)
sz.collider(sz.new_mesh("HitZone", bm), shape="convex", trigger=True, tag="Trashcan")

sz.preview_camera("eye10m", (1.2, 10.0, 1.6), (0, 0, 0.35), 50.0)
sz.finish(tri_budget=3000, render_samples=96)

# ─── 追加プレビュー：被写界深度で強くぼかした見え方（ゲーム中の想定）────────
scene = bpy.context.scene
cd = bpy.data.cameras.new("SZ_Cam_dof")
cd.lens = 50.0
cd.dof.use_dof = True
cd.dof.focus_distance = 2.0
cd.dof.aperture_fstop = 1.4
co = bpy.data.objects.new("SZ_Cam_dof", cd)
bpy.data.collections["SZ_Preview"].objects.link(co)
co.location = (0.8, 8.0, 1.6)
co.rotation_euler = (Vector((0, 0, 0.35)) - co.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = co
scene.render.resolution_x, scene.render.resolution_y = 1280, 720
scene.render.filepath = f"{sz.TOOLS_DIR}/previews/{ASSET}_dof.png"
bpy.ops.render.render(write_still=True)
sz.log(f"preview -> {scene.render.filepath}")
