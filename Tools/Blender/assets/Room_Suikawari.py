# R0 暗室（スイカ割りの部屋）
# 設計メモ
#   参考：無響室・暗室。光を完全に排除し、ソナーのワイヤーフレームで一瞬だけ形が浮かぶ。
#   内寸：幅 12（X: -6〜6）× 奥行き 16（Y: 0〜16、奥の壁は中央で +1.6m ふくらむ）× 天井高 4m。原点は入口の床中心。
#   方針：ワイヤーフレームで見たときに美しく、空間が読めることが最優先。
#         床は 0.5m、壁は 1m の整った四角形の格子。細長い面や乱れた三角形は作らない。
#   部品表
#     Floor        0.5m の格子（24 × 32）。SZ_FloorResinDark
#     WallL/R      1m の格子（16 × 4）。SZ_PaintDarkGrey。4m 間隔の柱型の凸部（幅 0.6、出 0.3）
#     WallBack     緩い凹曲面（半径 12m。仕様の 6m では幅 12m の壁が半円になり「緩い」と合わないため）。1m 幅 × 4 段の格子
#     WallEntrance 1m の格子。入口の閉じた扉パネル（2 × 3m）、部屋番号 "00"
#     Ceiling      1m 角の吸音パネルの格子（深さ 0.1m の凹凸）。暗い固有材質
#     照明・発光する材質は使わない（Light も無し）
#   Unity 連携
#     Sock_PlayerStart (0, 1.5, 0) / Sock_Watermelon → TestWatermelon（スクリプトが localPosition を動かす）
#     Sock_Obstacle0〜3 → ObstacleCube / ObstaclePillar / ObstacleBarrier / ObstacleCube / Sock_Observer → ObserverUnit
#     SonarRevealController、SuikawariController（参照はこの順で設定）
#   三角形予算 9,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "Room_Suikawari"
sz.begin(ASSET, category="Suikawari", target_scene="Game_Suikawari", purpose="スイカ割りの部屋（暗室）")
sz.static_environment()

W, D, H, T = 12.0, 16.0, 4.0, 0.2
ARC_R = 12.0
SAG = ARC_R - math.sqrt(ARC_R ** 2 - (W / 2) ** 2)      # 奥の壁のふくらみ（約 1.6m）


def back_y(x):
    """奥の壁の Y（中央がいちばん奥）。"""
    return D + math.sqrt(ARC_R ** 2 - x ** 2) - (ARC_R - SAG)


def grid(name, nu, nv, fn, mat, flip=False):
    """fn(u, v) → (x, y, z) の格子（u, v は 0..1）。四角形だけで作る。"""
    bm = bmesh.new()
    vs = [[bm.verts.new(fn(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
    for i in range(nu):
        for j in range(nv):
            q = (vs[i][j], vs[i + 1][j], vs[i + 1][j + 1], vs[i][j + 1])
            bm.faces.new(tuple(reversed(q)) if flip else q)
    o = sz.new_mesh(name, bm)
    sz.flat(o)
    sz.assign(o, mat)
    return o


def add_box(bm, size, center):
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=r["verts"])
    bmesh.ops.translate(bm, vec=center, verts=r["verts"])


def box(name, size, center, mat=None):
    bm = bmesh.new()
    add_box(bm, size, center)
    o = sz.new_mesh(name, bm)
    if mat:
        sz.assign(o, mat)
    return o


wall_mat = sz.lib("SZ_PaintDarkGrey")
floor_mat = sz.lib("SZ_FloorResinDark")
ceil_mat = sz.material("U_Room_Suikawari_Ceiling", base="#1E1F20", roughness=0.95)

# ─── 床・壁（部屋の内側を向く面だけの格子）──────────────────────────────
# 床は奥の壁のふくらみまで含めて、Y を 0〜D+SAG で張る（ふくらみの外は壁の向こうなので見えない）
grid("Floor", 24, int((D + SAG) / 0.5), lambda u, v: (-W / 2 + W * u, (D + SAG) * v, 0.0), floor_mat)
grid("WallL", 16, 4, lambda u, v: (-W / 2, D * u, H * v), wall_mat)
grid("WallR", 16, 4, lambda u, v: (W / 2, D * u, H * v), wall_mat, flip=True)
grid("WallEntrance", 12, 4, lambda u, v: (-W / 2 + W * u, 0.0, H * v), wall_mat, flip=True)
grid("WallBack", 12, 4, lambda u, v: (-W / 2 + W * u, back_y(-W / 2 + W * u), H * v), wall_mat)
grid("CeilingBase", 12, int((D + SAG) / 1.0), lambda u, v: (-W / 2 + W * u, (D + SAG) * v, H), ceil_mat, flip=True)

# 面の向きを部屋の内側にそろえる（格子の向きの取り違えを防ぐ）
CENTER = Vector((0, D / 2, H / 2))
for o in list(sz.root().children):
    if o.type != "MESH" or not o.name.startswith(("Floor", "Wall", "Ceiling")):
        continue
    me = o.data
    bm = bmesh.new()
    bm.from_mesh(me)
    for f in bm.faces:
        if f.normal.dot(CENTER - f.calc_center_median()) < 0:
            f.normal_flip()
    bm.to_mesh(me)
    bm.free()

# 外側の厚み（壁の裏が見えないよう、外周を 0.2m のソリッドで囲う。中からは見えない）
box("Shell", (W + 2 * T, D + SAG + 2 * T, T), (0, (D + SAG) / 2, H + T / 2 + 0.001), ceil_mat)

# ─── 柱型の凸部（左右の壁、4m 間隔）──────────────────────────────────────
bm = bmesh.new()
for s in (-1, 1):
    for y in (4.0, 8.0, 12.0):
        add_box(bm, (0.3, 0.6, H), (s * (W / 2 - 0.15), y, H / 2))
pil = sz.new_mesh("WallPillars", bm)
sz.flat(pil)
sz.assign(pil, wall_mat)

# ─── 天井の吸音パネル（1m 角、深さ 0.1m の凹凸）──────────────────────────
bm = bmesh.new()
for i in range(int(W)):
    for j in range(int(D + SAG)):
        x, y = -W / 2 + i + 0.5, j + 0.5
        if y > back_y(x) - 0.5:
            continue
        add_box(bm, (0.9, 0.9, 0.1), (x, y, H - 0.05))
panels = sz.new_mesh("CeilingPanels", bm)
sz.flat(panels)
sz.assign(panels, ceil_mat)

# ─── 入口の扉と部屋番号 ─────────────────────────────────────────────────
box("EntranceDoor", (2.0, 0.02, 3.0), (0, 0.01, 1.5), sz.lib("SZ_PaintDarkGrey"))


def wall_text(name, text, size, center, mat):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = 0.0008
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
    bmesh.ops.transform(bm, verts=bm.verts, matrix=Matrix(((-1, 0, 0), (0, 0, 1), (0, 1, 0))).to_4x4())
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    o = sz.new_mesh(name, bm)
    sz.assign(o, mat)
    return o


wall_text("RoomNumber", "00", 0.35, (-1.7, 0.0009, 2.2), sz.lib("SZ_PaintLightGrey"))

# ─── ソケット ───────────────────────────────────────────────────────────
sz.socket("PlayerStart", (0, 1.5, 0), facing=(0, 1, 0))
sz.socket("Watermelon", (0, 1.5, 0), facing=(0, 1, 0), prefab="TestWatermelon")
sz.socket("Obstacle0", (-2.0, 6.0, 0), facing=(0, 1, 0), prefab="ObstacleCube")
sz.socket("Obstacle1", (2.5, 8.0, 0), facing=(0, 1, 0), prefab="ObstaclePillar")
sz.socket("Obstacle2", (-1.0, 10.0, 0), facing=(0, 1, 0), prefab="ObstacleBarrier")
sz.socket("Obstacle3", (3.0, 12.0, 0), facing=(0, 1, 0), prefab="ObstacleCube")
sz.socket("Observer", (0, D / 2, H - 0.1), facing=(0, 1, 0), prefab="ObserverUnit")

# ─── 当たり判定 ─────────────────────────────────────────────────────────
sz.collider(box("Floor", (W + 2 * T, D + SAG + 2 * T, T), (0, (D + SAG) / 2, -T / 2)), shape="box")
sz.collider(box("WallL", (T, D + SAG, H), (-W / 2 - T / 2, (D + SAG) / 2, H / 2)), shape="box")
sz.collider(box("WallR", (T, D + SAG, H), (W / 2 + T / 2, (D + SAG) / 2, H / 2)), shape="box")
sz.collider(box("WallEntrance", (W, T, H), (0, -T / 2, H / 2)), shape="box")
bm = bmesh.new()
for s in (-1, 1):
    for y in (4.0, 8.0, 12.0):
        add_box(bm, (0.3, 0.6, H), (s * (W / 2 - 0.15), y, H / 2))
sz.collider(sz.new_mesh("WallPillars", bm), shape="mesh")
bm = bmesh.new()
n = 12
for i in range(n):          # 奥の曲面の壁は、厚みのある板を 12 枚並べた近似
    x0, x1 = -W / 2 + W * i / n, -W / 2 + W * (i + 1) / n
    p0, p1 = Vector((x0, back_y(x0), 0)), Vector((x1, back_y(x1), 0))
    v = [bm.verts.new(p0 + Vector((0, 0, z))) for z in (0, H)] + [bm.verts.new(p1 + Vector((0, 0, z))) for z in (0, H)]
    w = [bm.verts.new(q.co + Vector((0, T, 0))) for q in v]
    for a, b, c, d in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (1, 3, 7, 5), (0, 4, 6, 2)):
        bm.faces.new(((v + w)[a], (v + w)[b], (v + w)[c], (v + w)[d]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
sz.collider(sz.new_mesh("WallBack", bm), shape="mesh")

# ─── ゲームの Controller（この順で）──────────────────────────────────────
sz.component(None, "SonarRevealController")
sz.component(None, "SuikawariController", refs={
    "playerStartPos": "Sock_PlayerStart", "watermelonPivot": "Watermelon", "sonarReveal": ASSET,
    "obstacleObjects": "Obstacle0,Obstacle1,Obstacle2,Obstacle3"})

sz.preview_camera("eye", (0, 0.5, 1.6), (0, D, 1.2), 24.0)
sz.preview_camera("overview", (-4.5, 0.8, 3.6), (1.5, 12.0, 0.2), 18.0)
sz.finish(tri_budget=9000, render_samples=32)

# ─── 追加プレビュー：ワイヤーフレーム表示（ゲームのソナーの見え方の確認用。書き出しの後なので FBX には影響しない）──
wire_mat = bpy.data.materials.new("SZ_PreviewWire")
wire_mat.use_nodes = True
wn = wire_mat.node_tree
wn.nodes.clear()
em = wn.nodes.new("ShaderNodeEmission")
em.inputs["Color"].default_value = (0.75, 0.80, 0.78, 1.0)
em.inputs["Strength"].default_value = 1.5
wo = wn.nodes.new("ShaderNodeOutputMaterial")
wn.links.new(em.outputs["Emission"], wo.inputs["Surface"])
for o in sz.root().children_recursive:
    if o.type != "MESH" or o.name.startswith(("Col_", "Trg_")) or o.name == "Shell":
        o.hide_render = o.type == "MESH" and (o.name.startswith(("Col_", "Trg_")) or o.name == "Shell")
        continue
    o.hide_render = False
    mod = o.modifiers.new("SZ_Wire", "WIREFRAME")
    mod.thickness = 0.012
    mod.use_replace = True
    mod.use_even_offset = True
    o.data.materials.clear()
    o.data.materials.append(wire_mat)
scene = bpy.context.scene
w = bpy.data.worlds.new("SZ_Black")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs["Color"].default_value = (0, 0, 0, 1)
scene.world = w
for o in list(bpy.data.collections["SZ_Preview"].objects):
    if o.type in ("MESH", "LIGHT"):
        o.hide_render = True
cam = bpy.data.objects.get("SZ_Cam_eye")
scene.camera = cam
scene.cycles.samples = 16
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
scene.render.filepath = f"{sz.TOOLS_DIR}/previews/{ASSET}_wire.png"
bpy.ops.render.render(write_still=True)
sz.log(f"preview -> {scene.render.filepath}")
