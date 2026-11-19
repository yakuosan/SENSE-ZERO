# R3 ストロボ室（卓球の部屋）
# 設計メモ
#   参考：計測用の暗室、ストロボ撮影スタジオ。閃光のたびに部屋の輪郭が白く浮かぶ。
#   内寸：幅 8（X: -4〜4）× 奥行き 10（Y: 0〜10）× 天井高 3.2m。原点は入口の床中心。
#   部品表
#     Floor / PlayArea  暗灰の床（SZ_FloorResinDark）と、台の周りだけ 3 × 6m の明灰のプレイエリア（SZ_FloorResin）
#     Walls             暗灰のパネル（SZ_PaintDarkGrey）。継ぎ目に明灰の細い見切り材 1cm（Trims、SZ_PaintLightGrey）
#     Ceiling           低い天井（SZ_PaintDarkGrey）、1m の格子の梁（CeilingGrid）、0.3m 角のストロボ照明 4 × 5 個
#                       （StrobeFrames：SZ_SteelBrushed の枠、StrobeLights：SZ_EmitSignal の発光面。StrobeController が閃光に合わせて光らせる）
#     ClockDial         奥の壁の、針も文字盤も無い円形の装置 φ1.2m（暗灰の円盤と縁）。12 本の目盛りだけ（12 時だけ SZ_Accent3）
#     EntranceDoor / RoomNumber "03"
#   Unity 連携（仕様どおり）
#     Sock_Table → TestTable / Sock_ServeMachine（-Y 向き）→ ServeMachine / Sock_CameraMount（固定カメラ）
#     Sock_Racket → TestPaddle / Sock_Ball → TestBall / Sock_BallGhost → TestBallGhost / Sock_Observer / Sock_Probe
#     Trg_BallBounds（台の周りの床を覆う 6 × 8 × 0.3m のトリガー）＋ BallBoundsChecker
#     StrobeController、TakkyuController
#     照明：天井に Rectangle / Baked の Light を 4 つ（ふだんの暗い明るさ。閃光はポストプロセスで出す）
#   三角形予算 8,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "Room_Takkyu"
sz.begin(ASSET, category="Takkyu", target_scene="Game_Takkyu", purpose="卓球の部屋（ストロボ室）")
sz.static_environment()

W, D, H, T = 8.0, 10.0, 3.2, 0.2
TABLE_Y = 5.0


def add_box(bm, size, center):
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=r["verts"])
    bmesh.ops.translate(bm, vec=center, verts=r["verts"])


def box(name, size, center, mat=None, bevel=0.0):
    bm = bmesh.new()
    add_box(bm, size, center)
    o = sz.new_mesh(name, bm)
    if bevel:
        sz.bevel(o, width=bevel, segments=2)
        sz.smooth(o)
    if mat:
        sz.assign(o, mat)
    return o


def boxes(name, items, mat):
    bm = bmesh.new()
    for size, center in items:
        add_box(bm, size, center)
    o = sz.new_mesh(name, bm)
    sz.assign(o, mat)
    return o


dark = sz.lib("SZ_PaintDarkGrey")

# ─── 建物 ───────────────────────────────────────────────────────────────
box("Floor", (W + 2 * T, D + 2 * T, T), (0, D / 2, -T / 2), sz.lib("SZ_FloorResinDark"))
box("PlayArea", (3.0, 6.0, 0.002), (0, TABLE_Y, 0.001), sz.lib("SZ_FloorResin"))
box("Ceiling", (W + 2 * T, D + 2 * T, T), (0, D / 2, H + T / 2), dark)
boxes("Walls", [((T, D, H), (-W / 2 - T / 2, D / 2, H / 2)), ((T, D, H), (W / 2 + T / 2, D / 2, H / 2)),
                ((W, T, H), (0, D + T / 2, H / 2)), ((W, T, H), (0, -T / 2, H / 2))], dark)

# 壁の継ぎ目の見切り材（1.25m 間隔の縦の線と、高さ 2.4m の横の線）
trims = []
for i in range(1, 8):
    y = i * 1.25
    for s in (-1, 1):
        trims.append(((0.006, 0.01, H), (s * (W / 2 - 0.003), y, H / 2)))
for i in range(1, 7):
    x = -W / 2 + i * (W / 7)
    trims.append(((0.01, 0.006, H), (x, D - 0.003, H / 2)))
for s in (-1, 1):
    trims.append(((0.006, D, 0.01), (s * (W / 2 - 0.003), D / 2, 2.4)))
trims.append(((W, 0.006, 0.01), (0, D - 0.003, 2.4)))
boxes("Trims", trims, sz.lib("SZ_PaintLightGrey"))

# ─── 天井の格子とストロボ照明 ───────────────────────────────────────────
grid = []
for i in range(1, int(W)):
    grid.append(((0.04, D, 0.08), (-W / 2 + i, D / 2, H - 0.04)))
for j in range(1, int(D)):
    grid.append(((W, 0.04, 0.08), (0, j, H - 0.04)))
boxes("CeilingGrid", grid, dark)
SX = [-1.5, -0.5, 0.5, 1.5]
SY = [3.0, 4.0, 5.0, 6.0, 7.0]
boxes("StrobeFrames", [((0.34, 0.34, 0.03), (x, y, H - 0.095)) for x in SX for y in SY], sz.lib("SZ_SteelBrushed"))
boxes("StrobeLights", [((0.30, 0.30, 0.004), (x, y, H - 0.112)) for x in SX for y in SY], sz.lib("SZ_EmitSignal"))
for i, (x, y) in enumerate([(-1.0, 3.5), (1.0, 3.5), (-1.0, 6.5), (1.0, 6.5)]):
    sz.socket(f"CeilingLight{i}", (x, y, H - 0.13), facing=(0, 0, -1))
    sz.component(f"Sock_CeilingLight{i}", "Light", values={
        "type": "Rectangle", "lightmapBakeType": "Baked", "areaSize": "1.2,1.2", "intensity": 1.2, "color": "#FFFFFF"})

# ─── 奥の壁の円形の装置（針も文字盤も無い、目盛りだけ）────────────────────
CY, CZ, CR = D - 0.02, 1.9, 0.6
bm = bmesh.new()
res = bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=CR, radius2=CR, depth=0.03)
bmesh.ops.rotate(bm, verts=res["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
bmesh.ops.translate(bm, vec=(0, CY - 0.015, CZ), verts=res["verts"])
dial = sz.new_mesh("ClockDial", bm)
sz.bevel(dial, width=0.006, segments=2, angle_deg=40)
sz.smooth(dial, angle_deg=40)
sz.assign(dial, sz.lib("SZ_PlasticBlack"))
ticks, accent = [], []
for k in range(12):
    a = math.radians(90 - 30 * k)         # 12 時から時計回り
    r0, r1 = CR * 0.78, CR * 0.92
    cx, cz = (r0 + r1) / 2 * math.cos(a), (r0 + r1) / 2 * math.sin(a)
    bm_t = ((0.022, 0.006, r1 - r0), (cx, CY - 0.033, CZ + cz), a)
    (accent if k == 0 else ticks).append(bm_t)


def tick_mesh(name, items, mat):
    bm = bmesh.new()
    for size, c, a in items:
        r = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=size, verts=r["verts"])
        bmesh.ops.rotate(bm, verts=r["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(-(math.pi / 2 - a), 3, "Y"))
        bmesh.ops.translate(bm, vec=c, verts=r["verts"])
    o = sz.new_mesh(name, bm)
    sz.assign(o, mat)
    return o


tick_mesh("DialTicks", ticks, sz.lib("SZ_PaintLightGrey"))
tick_mesh("DialTick12", accent, sz.lib("SZ_Accent3"))

# ─── 入口の扉と部屋番号 ─────────────────────────────────────────────────
box("EntranceDoor", (2.0, 0.02, 2.6), (0, 0.01, 1.3), sz.lib("SZ_PaintLightGrey"), bevel=0.003)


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


wall_text("RoomNumber", "03", 0.3, (-1.6, 0.0009, 2.0), sz.lib("SZ_PaintLightGrey"))

# ─── ソケット（仕様どおり）────────────────────────────────────────────────
sz.socket("Table", (0, TABLE_Y, 0), facing=(0, 1, 0), prefab="TestTable")
sz.socket("ServeMachine", (0, 7.4, 0), facing=(0, -1, 0), prefab="ServeMachine")
sz.socket("CameraMount", (0, 2.6, 1.4), facing=(0, 0.978, -0.208))
sz.socket("Racket", (0, 3.25, 1.05), facing=(0, 1, 0), prefab="TestPaddle")
sz.socket("Ball", (0, 7.0, 1.0), facing=(0, 1, 0), prefab="TestBall")
sz.socket("BallGhost", (0, 7.0, 1.0), facing=(0, 1, 0), prefab="TestBallGhost")
sz.socket("Observer", (0, D / 2, H - 0.12), facing=(0, 1, 0), prefab="ObserverUnit")
sz.socket("Probe", (0, D / 2, H / 2), facing=(0, 1, 0))
sz.component("Sock_Probe", "ReflectionProbe", values={
    "mode": "Baked", "boxProjection": True, "size": f"{W},{H},{D}", "importance": 1})

# ─── 当たり判定 ─────────────────────────────────────────────────────────
sz.collider(box("Floor", (W + 2 * T, D + 2 * T, T), (0, D / 2, -T / 2)), shape="box")
sz.collider(box("BallBounds", (6.0, 8.0, 0.3), (0, TABLE_Y, 0.15)), shape="box", trigger=True)
sz.component("Trg_BallBounds", "BallBoundsChecker")

# ─── ゲームの Controller（この順で）──────────────────────────────────────
sz.component(None, "StrobeController")
sz.component(None, "TakkyuController", refs={"strobe": ASSET, "racket": "Racket", "ballRb": "Ball",
                                             "ballGhost": "BallGhost", "ballSpawnPoint": "Sock_BallSpawn"})

sz.preview_camera("camera", (0, 2.6, 1.4), (0, 9.0, 0.0), 30.0)
sz.preview_camera("overview", (-3.2, 0.5, 2.9), (0.8, 7.0, 0.6), 20.0)
sz.finish(tri_budget=8000, render_samples=48)
