# C01 検査用マネキン「鬼」（OniMannequin）
# 設計メモ
#   参考：自動車の衝突試験用ダミー（関節の露出）、ブティックの抽象マネキン（のっぺりした卵形の頭）、医療用シミュレーター
#   部品表（単位 m、原点は両足の間の床、正面 +Y、身長 1.75m ＋ 台座 3cm）
#     Body        胴（骨盤〜肩を 1 本の断面ロフト）と、上腕・前腕・手・大腿・すね・足の細長い楕円体のセグメントで構成（U_OniMannequin_Body 2048px、白い艶消し樹脂）
#                 ハイポリ：胸の正面の縦のパネルライン、背中の四角いパネルライン、胸のビス 4 本
#     Joints      肩・肘・手首・股・膝・足首の球状ジョイント（暗灰の金属）
#     Neck        首の付け根の Empty（高さ 1.51m、回転 0）。子に NeckMesh（金属）、Head（樹脂、後頭部に通気スリット 3 本）、SensorBand
#     SensorBand  頭の正面を横切る幅 2.5cm、160° の帯（SZ_EmitOff。振り返るとスクリプトが赤く光らせる）
#     BasePlate   φ0.6 × 3cm の円形スタンド（SZ_PaintDarkGrey）＋縁の SZ_Accent1 のライン
#     ShadowDisc  床の高さの Empty。子に ShadowMesh（φ1.0 の楕円、半透明の黒）
#   Unity 連携：Trg_Tag（capsule trigger, φ1.2 × 2m）、Rigidbody（kinematic）、DarumaEnemy
#   三角形予算 8,000、テクスチャ 2048 × 1 組
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "OniMannequin"
sz.begin(ASSET, category="Daruma", target_scene="Game_Daruma", purpose="だるまさんが転んだの鬼（検査用マネキン）")

B = 0.03            # 台座の厚さ（体はこの上に立つ）


def ellipsoid(bm, center, radii, seg=(16, 10), axis=None):
    """楕円体を bm に追加。axis を与えると、楕円体の Z 軸をその向きに回す。"""
    r = bmesh.ops.create_uvsphere(bm, u_segments=seg[0], v_segments=seg[1], radius=1.0)
    vs = r["verts"]
    bmesh.ops.scale(bm, vec=radii, verts=vs)
    if axis is not None:
        rot = Vector((0, 0, 1)).rotation_difference(Vector(axis).normalized()).to_matrix()
        bmesh.ops.rotate(bm, verts=vs, cent=(0, 0, 0), matrix=rot)
    bmesh.ops.translate(bm, vec=center, verts=vs)
    return vs


def segment(bm, p0, p1, r, seg=(14, 10)):
    """2 点の間の細長いセグメント（関節の球の間を埋める）。"""
    p0, p1 = Vector(p0), Vector(p1)
    half = (p1 - p0).length / 2
    return ellipsoid(bm, (p0 + p1) / 2, (r, r, half + r * 0.15), seg, axis=p1 - p0)


def z(v):
    return v + B


# 関節の位置（左右対称、X の符号で左右）
J = {
    "shoulder": (0.200, 0.0, z(1.38)), "elbow": (0.245, 0.0, z(1.07)), "wrist": (0.255, 0.01, z(0.81)),
    "hip": (0.095, 0.0, z(0.90)), "knee": (0.092, 0.01, z(0.50)), "ankle": (0.088, 0.0, z(0.09)),
}


def side(p, s):
    return (p[0] * s, p[1], p[2])


def build_body(res):
    """res=0 ローポリ、1 ハイポリ。樹脂の外装セグメントをまとめた bmesh を返す。"""
    q = (lambda a, b: (a, b)) if res == 0 else (lambda a, b: (a * 3, b * 3))
    bm = bmesh.new()
    for s in (-1, 1):
        sh, el, wr = side(J["shoulder"], s), side(J["elbow"], s), side(J["wrist"], s)
        hp, kn, an = side(J["hip"], s), side(J["knee"], s), side(J["ankle"], s)
        segment(bm, sh, el, 0.037, q(12, 8))                                  # 上腕
        segment(bm, el, wr, 0.031, q(12, 8))                                  # 前腕
        ellipsoid(bm, (wr[0], 0.010, wr[2] - 0.085), (0.019, 0.040, 0.082), q(12, 8))  # 手（指の無いミトン）
        segment(bm, hp, kn, 0.058, q(14, 8))                                  # 大腿
        segment(bm, kn, an, 0.042, q(12, 8))                                  # すね
        ellipsoid(bm, (an[0], 0.050, B + 0.026), (0.040, 0.112, 0.026), q(12, 8))     # 足
    return bm


# 胴の断面（高さ, 半幅）。骨盤 → くびれ → 胸 → 肩口を 1 本のなめらかな形にする（楕円体を積むと玩具の人形に見えたため）
TORSO = [(0.850, 0.000), (0.860, 0.070), (0.890, 0.128), (0.950, 0.150), (1.020, 0.136), (1.090, 0.118),
         (1.170, 0.138), (1.260, 0.166), (1.340, 0.166), (1.400, 0.145), (1.445, 0.100), (1.465, 0.050), (1.470, 0.000)]


def build_chest(res):
    """胴（骨盤から肩まで）。断面は奥行きが幅の 0.62 倍の楕円。両端は点で閉じた立体（ブーリアンのため）。"""
    seg, sub = (20, 1) if res == 0 else (96, 4)
    prof = []
    for i in range(len(TORSO) - 1):
        (z0, w0), (z1, w1) = TORSO[i], TORSO[i + 1]
        for k in range(sub):
            t = k / sub
            prof.append((z0 + (z1 - z0) * t, w0 + (w1 - w0) * t))
    prof.append(TORSO[-1])
    bm = bmesh.new()
    rings = []
    for zz, w in prof:
        if w == 0.0:
            rings.append([bm.verts.new((0, 0, z(zz)))])
            continue
        rings.append([bm.verts.new((w * math.cos(2 * math.pi * j / seg), 0.62 * w * math.sin(2 * math.pi * j / seg), z(zz)))
                      for j in range(seg)])
    for a, b in zip(rings, rings[1:]):
        for j in range(seg):
            if len(a) == 1:
                bm.faces.new((a[0], b[j], b[(j + 1) % seg]))
            elif len(b) == 1:
                bm.faces.new((a[j], a[(j + 1) % seg], b[0]))
            else:
                bm.faces.new((a[j], a[(j + 1) % seg], b[(j + 1) % seg], b[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def build_joints():
    bm = bmesh.new()
    for s in (-1, 1):
        for k, r in (("shoulder", 0.044), ("elbow", 0.034), ("wrist", 0.025),
                     ("hip", 0.050), ("knee", 0.044), ("ankle", 0.031)):
            ellipsoid(bm, side(J[k], s), (r, r, r), (12, 8))
    return bm


# ─── 体（ローポリ）──────────────────────────────────────────────────────
bm_low = build_body(0)
bm_c = build_chest(0)
tmp = bpy.data.meshes.new("tmp")
bm_c.to_mesh(tmp)
bm_low.from_mesh(tmp)
bm_c.free()
body = sz.new_mesh("Body", bm_low)
sz.smooth(body, angle_deg=60, weighted=False)

# ─── 体（ハイポリ）：胸だけを閉じた立体のまま彫り、他のセグメントと合わせる ──
chest_hi = sz.new_mesh("Chest_high", build_chest(1), high=True)
cut_specs = [
    ((0.002, 0.05, 0.24), (0.0, 0.104, z(1.27))),                    # 正面の縦のパネルライン
    ((0.18, 0.05, 0.002), (0.0, -0.10, z(1.38))),                    # 背中のパネル（上辺）
    ((0.18, 0.05, 0.002), (0.0, -0.10, z(1.17))),                    # 背中のパネル（下辺）
    ((0.002, 0.05, 0.21), (-0.09, -0.095, z(1.275))),                # 背中のパネル（左辺）
    ((0.002, 0.05, 0.21), (0.09, -0.095, z(1.275))),                 # 背中のパネル（右辺）
]
for i, (size, c) in enumerate(cut_specs):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.translate(bm, vec=c, verts=bm.verts)
    sz.boolean(chest_hi, sz.new_mesh(f"PanelCut{i}", bm, high=True))
bm_hi = build_body(1)
bm_hi.from_mesh(chest_hi.data)
for x, zz in ((-0.06, z(1.33)), (0.06, z(1.33)), (-0.06, z(1.19)), (0.06, z(1.19))):   # 胸のビス
    r = bmesh.ops.create_cone(bm_hi, cap_ends=True, segments=12, radius1=0.004, radius2=0.0035, depth=0.003)
    rot = Vector((0, 0, 1)).rotation_difference(Vector((0, 1, 0))).to_matrix()
    bmesh.ops.rotate(bm_hi, verts=r["verts"], cent=(0, 0, 0), matrix=rot)
    yy = 0.104 * math.sqrt(max(0.0, 1 - (x / 0.168) ** 2 - ((zz - z(1.27)) / 0.19) ** 2))
    bmesh.ops.translate(bm_hi, vec=(x, yy, zz), verts=r["verts"])
bpy.data.objects.remove(chest_hi, do_unlink=True)
body_hi = sz.new_mesh("Body_high", bm_hi, high=True)
sz.smooth(body_hi, angle_deg=60, weighted=False)
sz.bake_from(body, body_hi)

# ─── 関節 ───────────────────────────────────────────────────────────────
joints = sz.new_mesh("Joints", build_joints())
sz.smooth(joints, angle_deg=60, weighted=False)
joint_mat = sz.material("U_OniMannequin_Joint", base="#4A4C4E", metallic=1.0, roughness=0.32)
sz.assign(joints, joint_mat)

# ─── 首と頭（Neck の子）─────────────────────────────────────────────────
neck = sz.empty("Neck", (0, 0, z(1.48)))
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.040, radius2=0.034, depth=0.16)   # 胸の中から頭の中まで通し、隙間を見せない
bmesh.ops.translate(bm, vec=(0, 0, z(1.49)), verts=bm.verts)
neck_mesh = sz.new_mesh("NeckMesh", bm, parent=neck)
sz.smooth(neck_mesh, angle_deg=40, weighted=False)
sz.assign(neck_mesh, joint_mat)

HEAD_C, HEAD_R = Vector((0, 0.0, z(1.635))), Vector((0.088, 0.100, 0.122))
bm = bmesh.new()
ellipsoid(bm, HEAD_C, HEAD_R, (24, 16))
head = sz.new_mesh("Head", bm, parent=neck)
sz.smooth(head, angle_deg=60, weighted=False)

head_hi = sz.new_mesh("Head_high", bmesh.new(), high=True)
bm = bmesh.new()
ellipsoid(bm, HEAD_C, HEAD_R, (72, 48))
bm.to_mesh(head_hi.data)
bm.free()
for i, dz in enumerate((0.03, 0.0, -0.03)):          # 後頭部の通気スリット 3 本
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.07, 0.03, 0.004), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, -HEAD_R.y, HEAD_C.z + dz), verts=bm.verts)
    sz.boolean(head_hi, sz.new_mesh(f"SlitCut{i}", bm, high=True))
sz.smooth(head_hi, angle_deg=60, weighted=False)
sz.bake_from(head, head_hi)

# センサー帯：頭の楕円体の表面に沿って、正面（+Y）の ±80°、幅 2.5cm
bm = bmesh.new()
rows, cols = 2, 32
grid = []
for j in range(rows):
    zz = HEAD_C.z + 0.008 + (j - 0.5) * 0.025
    t = (zz - HEAD_C.z) / HEAD_R.z
    k = math.sqrt(max(0.0, 1 - t * t)) + 0.0025 / HEAD_R.x
    row = []
    for i in range(cols + 1):
        a = math.radians(-80 + 160 * i / cols)        # +Y からの角度
        row.append(bm.verts.new((HEAD_R.x * k * math.sin(a), HEAD_R.y * k * math.cos(a), zz)))
    grid.append(row)
for i in range(cols):
    bm.faces.new((grid[0][i], grid[0][i + 1], grid[1][i + 1], grid[1][i]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for f in bm.faces:          # 外向きにそろえる
    if f.normal.dot(f.calc_center_median() - HEAD_C) < 0:
        f.normal_flip()
band = sz.new_mesh("SensorBand", bm, parent=neck)
sz.smooth(band, angle_deg=60, weighted=False)
sz.assign(band, sz.lib("SZ_EmitOff"))

# ─── 樹脂の材質（体と頭で共有の 2048 アトラス）──────────────────────────
mat, nodes, links, bsdf, out = sz.baked_material("U_OniMannequin_Body", size=2048,
                                                 cage_extrusion=0.01, max_ray=0.03, ao_distance=0.15)
tc = nodes.new("ShaderNodeTexCoord")
sibo = nodes.new("ShaderNodeTexNoise")                # ごく弱い梨地（~1mm）
sibo.inputs["Scale"].default_value = 900.0
sibo.inputs["Detail"].default_value = 1.0
links.new(tc.outputs["Object"], sibo.inputs["Vector"])
bump = nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.05
bump.inputs["Distance"].default_value = 0.0003
links.new(sibo.outputs["Fac"], bump.inputs["Height"])
links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
bsdf.inputs["Base Color"].default_value = sz.hex_lin("#E8E8E4")
bsdf.inputs["Roughness"].default_value = 0.56
bsdf.inputs["Metallic"].default_value = 0.0
for o in (body, head, body_hi, head_hi):
    sz.assign(o, mat)
sz.uv_unwrap(body)
sz.uv_unwrap(head)

# ─── 台座 ───────────────────────────────────────────────────────────────
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=0.30, radius2=0.30, depth=B)
bmesh.ops.translate(bm, vec=(0, 0, B / 2), verts=bm.verts)
plate = sz.new_mesh("BasePlate", bm)
sz.bevel(plate, width=0.003, segments=2)
sz.smooth(plate)
sz.assign(plate, sz.lib("SZ_PaintDarkGrey"))
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=False, segments=48, radius1=0.3005, radius2=0.3005, depth=0.01)
bmesh.ops.translate(bm, vec=(0, 0, B * 0.5), verts=bm.verts)
ring = sz.new_mesh("BaseLine", bm)
sz.smooth(ring, angle_deg=60, weighted=False)
sz.assign(ring, sz.lib("SZ_Accent1"))

# ─── 影（ShadowDisc の子）───────────────────────────────────────────────
shadow_root = sz.empty("ShadowDisc", (0, 0, 0))
bm = bmesh.new()
bmesh.ops.create_circle(bm, cap_ends=True, segments=32, radius=0.5)
bmesh.ops.scale(bm, vec=(1.0, 0.7, 1.0), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, 0, 0.002), verts=bm.verts)
shadow = sz.new_mesh("ShadowMesh", bm, parent=shadow_root)
sz.assign(shadow, sz.material("U_OniMannequin_Shadow", base="#000000", roughness=1.0,
                              surface="transparent", alpha=0.35))

# ─── Unity 連携 ─────────────────────────────────────────────────────────
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.6, radius2=0.6, depth=2.0)
bmesh.ops.translate(bm, vec=(0, 0, 1.0), verts=bm.verts)
sz.collider(sz.new_mesh("Tag", bm), shape="capsule", trigger=True)
sz.component(None, "Rigidbody", values={"isKinematic": True, "useGravity": False})
sz.component(None, "DarumaEnemy", refs={"neckBone": "Neck", "enemyRenderer": "SensorBand", "shadowObject": "ShadowDisc"})

sz.preview_camera("back", (0.4, -3.2, 1.5), (0, 0, 1.0), 50.0)
sz.preview_camera("front", (-0.6, 3.0, 1.5), (0, 0, 1.0), 50.0)
sz.preview_camera("headback", (0.15, -0.9, 1.75), (0, 0, 1.62), 70.0)
sz.finish(tri_budget=8000, render_samples=96)
