# G01 最終扉（FinalDoor）
# 設計メモ
#   参考：美術館や式場の大扉、原子力施設の重い防護扉。装飾を削ぎ落とし、段の陰影と合わせ目の光だけで厳かさを出す。
#   原点は床の中心。正面（+Y）は観測室の側。扉は奥（−Y）へ開き、その先から白い光があふれる。
#   部品表（単位 m）
#     Frame        外寸 3.4 × 4.6、奥行き 0.5。正面から奥へ 3 段で細くなる枠（開口 3.0×4.36 → 2.7×4.18 → 2.4×4.0）。
#                  段付きの断面を、逆 U 字の経路（左の縦枠 → 上枠 → 右の縦枠）に沿って回した、継ぎ目のない 1 つの立体。
#                  U_FinalDoor_Frame（2048px、白い粉体塗装。ゆず肌のバンプと、段の入隅の AO を焼く）
#     DoorPivot_L / DoorPivot_R  蝶番の軸の Empty（扉の奥側の外端、回転 0）。子に Leaf_L / Leaf_R（各 1.2 × 4.0 × 0.12、SZ_PaintWhite）
#     SeamLight    合わせ目（隙間 6mm）の奥の、縦長の発光板（U_FinalDoor_Seam、発光 20）
#     Backlight    扉の奥 0.3m の発光面と、枠の裏から発光面までを囲む光の井戸（U_FinalDoor_Backlight、発光 6）
#     DomainLamp_0〜4  上枠の正面に、φ0.08 の円形ランプ 5 つ（SZ_EmitOff、エンディングでゲームの色が順に灯る）と、ステンレスの縁
#   Unity 連携
#     Sock_DoorLight：扉の奥から観測室へ向く Spot（Realtime、強さ 0。EndingController が扉の開きに合わせて上げる）
#     当たり判定：Col_Frame（mesh）、Col_Leaf_L / Col_Leaf_R（box、ピボットの子なので扉と一緒に動く）
#   三角形予算 4,500
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "FinalDoor"
sz.begin(ASSET, category="Ending", target_scene="EndingScene", purpose="エンディングの最終扉")
sz.static_environment()

W, H = 3.4, 4.6                 # 枠の外寸
Y0, Y1 = 0.25, -0.25            # 枠の正面・背面
OW, OH = 2.4, 4.0               # 開口部
HEAD_K = (H - OH) / ((W - OW) / 2)   # 上枠の幅 ÷ 縦枠の幅（0.6 / 0.5 = 1.2）
# 断面：(縦枠の外端からの内側への距離 d, y)。正面の外角から時計回りに一周
STEP = [(0.0, Y0), (0.2, Y0), (0.2, 0.10), (0.35, 0.10), (0.35, -0.05), (0.5, -0.05), (0.5, Y1), (0.0, Y1)]
LEAF_Y0, LEAF_Y1 = -0.19, -0.07  # 引き戸の背面・正面
GAP = 0.003                      # 合わせ目の半分（隙間 6mm）


def frame_mesh(bm, prof):
    """段付きの断面 prof を、逆 U 字の経路に沿って回した立体。角は留め（45°ではなく、上枠の幅の比で決まる斜め）。"""
    rings = []
    for d, y in prof:
        x, z = W / 2 - d, H - d * HEAD_K
        rings.append([bm.verts.new((-x, y, 0.0)), bm.verts.new((-x, y, z)),
                      bm.verts.new((x, y, z)), bm.verts.new((x, y, 0.0))])
    n = len(rings)
    for i in range(n):
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(3):
            bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
    bm.faces.new([r[0] for r in rings])          # 左の縦枠の下端
    bm.faces.new([r[3] for r in reversed(rings)])   # 右の縦枠の下端
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def box(bm, mn, mx):
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=[mx[i] - mn[i] for i in range(3)], verts=r["verts"])
    bmesh.ops.translate(bm, vec=[(mx[i] + mn[i]) / 2 for i in range(3)], verts=r["verts"])
    return r["verts"]


def obj(name, bm, mat=None, parent=None, high=False):
    o = sz.new_mesh(name, bm, parent=parent, high=high)
    if mat is not None:
        sz.assign(o, mat)
    return o


# ─── 枠 ─────────────────────────────────────────────────────────────────
# 平らな面が主役なので、ハイポリからは焼かない（形の差が大きいと、細長い面の上で光線が外れ、筋とうねりが出た）。
# ローポリそのものに 8mm の面取りを作り込み、AO はこの形自身から焼く（段の入隅に陰が入る）。
bm = bmesh.new()
frame_mesh(bm, STEP)
frame = obj("Frame", bm)
sz.bevel(frame, width=0.008, segments=3, angle_deg=40)
sz.smooth(frame, angle_deg=40)

mat, nodes, links, bsdf, out = sz.baked_material("U_FinalDoor_Frame", size=2048, cage_extrusion=0.012,
                                                 max_ray=0.03, ao_distance=0.15)
tc = nodes.new("ShaderNodeTexCoord")
yuzu = nodes.new("ShaderNodeTexNoise")
yuzu.inputs["Scale"].default_value = 260.0
yuzu.inputs["Detail"].default_value = 1.0
links.new(tc.outputs["Object"], yuzu.inputs["Vector"])
bump = nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.04
bump.inputs["Distance"].default_value = 0.0004
links.new(yuzu.outputs["Fac"], bump.inputs["Height"])
links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
bsdf.inputs["Base Color"].default_value = sz.hex_lin("#E8E8E4")
bsdf.inputs["Roughness"].default_value = 0.40
sz.assign(frame, mat)
sz.uv_unwrap(frame)

# ─── 引き戸 2 枚（蝶番の軸の Empty の子）─────────────────────────────────
white = sz.lib("SZ_PaintWhite")
for side, s in (("L", -1), ("R", 1)):
    piv = sz.empty(f"DoorPivot_{side}", location=(s * OW / 2, LEAF_Y0, 0.0))
    bm = bmesh.new()
    x0, x1 = sorted((s * OW / 2, s * GAP))
    box(bm, (x0 + (0.002 if s < 0 else 0), LEAF_Y0, 0.006), (x1 - (0.002 if s > 0 else 0), LEAF_Y1, OH - 0.006))
    leaf = obj(f"Leaf_{side}", bm, parent=piv)
    sz.bevel(leaf, width=0.003, segments=2, angle_deg=40)
    sz.smooth(leaf, angle_deg=40)
    sz.assign(leaf, white)
    bm = bmesh.new()
    box(bm, (x0, LEAF_Y0, 0.0), (x1, LEAF_Y1, OH))
    sz.collider(obj(f"Leaf_{side}_col", bm, parent=piv), shape="box", name=f"Leaf_{side}")

# ─── 合わせ目の光・奥の発光面と光の井戸 ─────────────────────────────────
bm = bmesh.new()
box(bm, (-0.02, LEAF_Y0 - 0.012, 0.02), (0.02, LEAF_Y0 - 0.008, OH - 0.02))
obj("SeamLight", bm, sz.material("U_FinalDoor_Seam", base="#FFFFFF", roughness=0.5, emission="#FFFFFF", intensity=20.0))
back = sz.material("U_FinalDoor_Backlight", base="#FFFFFF", roughness=0.5, emission="#FFFFFF", intensity=6.0)
BY = LEAF_Y0 - 0.30
bm = bmesh.new()
bw, bh = OW / 2 + 0.2, OH + 0.2
box(bm, (-bw, BY - 0.02, -0.05), (bw, BY, bh))                      # 奥の発光面
box(bm, (-bw, BY, -0.05), (-bw + 0.02, Y1, bh))                       # 光の井戸：左右と上
box(bm, (bw - 0.02, BY, -0.05), (bw, Y1, bh))
box(bm, (-bw, BY, bh - 0.02), (bw, Y1, bh))
obj("Backlight", bm, back)

# ─── 上枠の 5 つのランプ ────────────────────────────────────────────────
LZ = H - 0.12
rim = bmesh.new()
for k in range(5):
    x = -0.6 + 0.3 * k
    bm = bmesh.new()
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.04, radius2=0.04, depth=0.006)
    bmesh.ops.rotate(bm, verts=r["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "X"))
    bmesh.ops.translate(bm, vec=(x, Y0 + 0.003, LZ), verts=r["verts"])
    lamp = obj(f"DomainLamp_{k}", bm, sz.lib("SZ_EmitOff"))
    sz.smooth(lamp, angle_deg=40, weighted=False)
    # ステンレスの縁（内径 0.04、外径 0.05、出 8mm）
    ring_v = []
    seg = 24
    for j in range(seg):
        a = 2 * math.pi * j / seg
        ring_v.append([rim.verts.new((x + rr * math.cos(a), yy, LZ + rr * math.sin(a)))
                       for rr, yy in ((0.04, Y0 + 0.008), (0.05, Y0 + 0.008), (0.05, Y0), (0.04, Y0))])
    for j in range(seg):
        a, b = ring_v[j], ring_v[(j + 1) % seg]
        for q in range(4):
            p = (q + 1) % 4
            rim.faces.new((a[q], b[q], b[p], a[p]))
rim_o = obj("DomainLampRims", rim, sz.lib("SZ_SteelBrushed"))
bmesh_tmp = bmesh.new(); bmesh_tmp.from_mesh(rim_o.data)
bmesh.ops.recalc_face_normals(bmesh_tmp, faces=bmesh_tmp.faces); bmesh_tmp.to_mesh(rim_o.data); bmesh_tmp.free()
sz.smooth(rim_o, angle_deg=40, weighted=False)

# ─── Unity 連携 ─────────────────────────────────────────────────────────
sz.socket("DoorLight", (0, BY + 0.05, OH / 2), facing=(0, 1, 0))
sz.component("Sock_DoorLight", "Light", values={"type": "Spot", "lightmapBakeType": "Realtime", "spotAngle": 110,
                                                "range": 16, "intensity": 0, "color": "#FFFFFF", "shadows": "Soft"})
bm = bmesh.new()
frame_mesh(bm, STEP)
sz.collider(obj("Frame_col", bm), shape="mesh", name="Frame")

sz.preview_camera("front", (0.0, 7.5, 1.6), (0.0, 0.0, 2.3), 28.0)
sz.preview_camera("seam", (1.6, 2.4, 1.5), (0.0, 0.0, 2.0), 35.0)
sz.preview_camera("lamps", (0.5, 1.6, 3.6), (0.0, 0.25, 4.45), 50.0)
sz.finish(tri_budget=4500, render_samples=64)
