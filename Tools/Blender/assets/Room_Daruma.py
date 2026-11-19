# R1 無響ホール（ダルマの部屋）
# 設計メモ
#   参考：無響室（壁一面の楔形吸音材）、測定ホール。音が無いことを空間そのもので表す。
#   内寸：幅 10（X: -5〜5）× 奥行き 28（Y: 0〜28）× 天井高 6m。原点は入口の床中心、奥は +Y。
#   部品表
#     Floor（SZ_FloorResin）/ Ceiling（SZ_PaintLightGrey）/ WallBack・WallEntrance（SZ_PaintLightGrey）
#     WallLowerL/R  高さ 0〜1.2m の白いパネルの壁（SZ_PaintWhite）と巾木 0.1m（SZ_PaintDarkGrey）
#     WedgesL/R     高さ 1.2〜6m の楔形吸音材。底辺 0.4m × 出 0.3m の四角錐を 0.4m ピッチで敷き詰める（SZ_AcousticFoam）
#                   全長を実際の形状で作る（予算内に収まるため、手前だけ実形状にする簡略化は不要）
#     WedgeBackerL/R 楔の奥の壁面（SZ_AcousticFoam、楔のすき間から見える面）
#     Stage         奥の中央、4 × 3m × 高さ 0.3m（SZ_PaintDarkGrey）、前の縁に SZ_Accent1 のライン
#     CeilingLights 2m 間隔で縦方向に 5 列のライン照明（SZ_EmitWhite）＋各列の Rectangle / Baked の Light
#     Window        右の壁、高さ 4m、長さ 8m × 高さ 0.8m（奥寄り）。窓の範囲だけ楔を抜く
#     EntranceDoor / RoomNumber "01"
#   Unity 連携
#     Sock_PlayerStart (0, 2, 0) / Sock_Markers → DarumaFieldMarkers / Sock_Oni (0, 24, 0.3) → OniMannequin（+Y を向く＝被験者に背）
#     Sock_Observer (0, 14, 6) → ObserverUnit / Sock_Probe（ReflectionProbe）/ Sock_CeilingLight0〜4
#     DarumaController（enemy = Oni、playerStart = Sock_PlayerStart）
#   三角形予算 14,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "Room_Daruma"
sz.begin(ASSET, category="Daruma", target_scene="Game_Daruma", purpose="ダルマの部屋（無響ホール）")
sz.static_environment()

W, D, H, T = 10.0, 28.0, 6.0, 0.2
LOW = 1.2                 # 白いパネルの壁の高さ（その上が楔）
PITCH, DEPTH = 0.4, 0.3   # 楔の底辺と出
WIN = dict(y0=16.0, y1=24.0, z0=3.6, z1=4.4)   # 右の壁の観測窓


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


def boxes(name, items, mat, bevel=0.0):
    bm = bmesh.new()
    for size, center in items:
        add_box(bm, size, center)
    o = sz.new_mesh(name, bm)
    if bevel:
        sz.bevel(o, width=bevel, segments=2)
        sz.smooth(o)
    sz.assign(o, mat)
    return o


# ─── 建物 ───────────────────────────────────────────────────────────────
box("Floor", (W + 2 * T, D + 2 * T, T), (0, D / 2, -T / 2), sz.lib("SZ_FloorResin"))
box("Ceiling", (W + 2 * T, D + 2 * T, T), (0, D / 2, H + T / 2), sz.lib("SZ_PaintLightGrey"))
box("WallBack", (W, T, H), (0, D + T / 2, H / 2), sz.lib("SZ_PaintLightGrey"))
box("WallEntrance", (W, T, H), (0, -T / 2, H / 2), sz.lib("SZ_PaintLightGrey"))
boxes("WallLower", [((T, D, LOW), (s * (W / 2 + T / 2), D / 2, LOW / 2)) for s in (-1, 1)], sz.lib("SZ_PaintWhite"))
boxes("Baseboard", [((0.012, D, 0.10), (s * (W / 2 - 0.006), D / 2, 0.05)) for s in (-1, 1)],
      sz.lib("SZ_PaintDarkGrey"), bevel=0.002)
# 楔の奥の壁（楔の付け根の面。1.2〜6m）
boxes("WedgeBacker", [((T, D, H - LOW), (s * (W / 2 + T / 2), D / 2, LOW + (H - LOW) / 2)) for s in (-1, 1)],
      sz.lib("SZ_AcousticFoam"))


# ─── 楔形吸音材 ─────────────────────────────────────────────────────────
def in_window(s, y, zc):
    return s > 0 and WIN["y0"] - 0.2 <= y <= WIN["y1"] + 0.2 and WIN["z0"] - 0.2 <= zc <= WIN["z1"] + 0.2


bm = bmesh.new()
rows = int(round((H - LOW) / PITCH))
cols = int(round(D / PITCH))
for s in (-1, 1):
    x0 = s * (W / 2)                     # 壁の面
    xa = s * (W / 2 - DEPTH)             # 楔の先端
    for i in range(cols):
        y0, y1 = i * PITCH, (i + 1) * PITCH
        for j in range(rows):
            z0, z1 = LOW + j * PITCH, LOW + (j + 1) * PITCH
            yc, zc = (y0 + y1) / 2, (z0 + z1) / 2
            if in_window(s, yc, zc):
                continue
            a = bm.verts.new((xa, yc, zc))
            c = [bm.verts.new((x0, y0, z0)), bm.verts.new((x0, y1, z0)),
                 bm.verts.new((x0, y1, z1)), bm.verts.new((x0, y0, z1))]
            for k in range(4):
                f = bm.faces.new((c[k], c[(k + 1) % 4], a))
                # 部屋の内側（-s 方向）を向かせる
                if f.normal.x * -s < 0:
                    f.normal_flip()
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
wedges = sz.new_mesh("Wedges", bm)
sz.flat(wedges)
sz.assign(wedges, sz.lib("SZ_AcousticFoam"))

# ─── 観測窓（右の壁の、楔を抜いた範囲）──────────────────────────────────
WX = W / 2
wy, wz = (WIN["y0"] + WIN["y1"]) / 2, (WIN["z0"] + WIN["z1"]) / 2
wl, wh = WIN["y1"] - WIN["y0"], WIN["z1"] - WIN["z0"]
box("WindowVoid", (0.02, wl, wh), (WX + 0.09, wy, wz), sz.lib("SZ_Void"))
box("WindowGlass", (0.01, wl, wh), (WX - 0.005, wy, wz), sz.lib("SZ_GlassObservation"))
boxes("WindowFrame", [((0.32, wl + 0.8, 0.2), (WX - 0.16, wy, WIN["z1"] + 0.3)),
                      ((0.32, wl + 0.8, 0.2), (WX - 0.16, wy, WIN["z0"] - 0.3)),
                      ((0.32, 0.2, wh + 0.8), (WX - 0.16, WIN["y0"] - 0.3, wz)),
                      ((0.32, 0.2, wh + 0.8), (WX - 0.16, WIN["y1"] + 0.3, wz))],
      sz.lib("SZ_PaintDarkGrey"), bevel=0.004)

# ─── ステージ ───────────────────────────────────────────────────────────
STAGE_Y, STAGE_H = 24.0, 0.3
box("Stage", (4.0, 3.0, STAGE_H), (0, STAGE_Y, STAGE_H / 2), sz.lib("SZ_PaintDarkGrey"), bevel=0.006)
box("StageLine", (4.0, 0.02, 0.012), (0, STAGE_Y - 1.5 - 0.004, STAGE_H - 0.02), sz.lib("SZ_Accent1"))

# ─── 天井のライン照明 ───────────────────────────────────────────────────
LX = [-4.0, -2.0, 0.0, 2.0, 4.0]
boxes("CeilingLights", [((0.10, D - 2.0, 0.006), (x, D / 2, H - 0.003)) for x in LX], sz.lib("SZ_EmitWhite"))
boxes("CeilingLightFrames", [((0.14, D - 1.96, 0.004), (x, D / 2, H - 0.002)) for x in LX], sz.lib("SZ_SteelBrushed"))
for i, x in enumerate(LX):
    sz.socket(f"CeilingLight{i}", (x, D / 2, H - 0.01), facing=(0, 0, -1))
    sz.component(f"Sock_CeilingLight{i}", "Light", values={
        "type": "Rectangle", "lightmapBakeType": "Baked", "areaSize": f"0.1,{D - 2.0}",
        "intensity": 3.0, "color": "#FFFFFF"})

# ─── 入口の扉と部屋番号 ─────────────────────────────────────────────────
box("EntranceDoor", (2.0, 0.02, 3.0), (0, 0.01, 1.5), sz.lib("SZ_PaintLightGrey"), bevel=0.003)
boxes("DoorFrame", [((2.12, 0.04, 0.06), (0, 0.02, 3.03)),
                    ((0.06, 0.04, 3.06), (-1.03, 0.02, 1.53)),
                    ((0.06, 0.04, 3.06), (1.03, 0.02, 1.53))],
      sz.lib("SZ_SteelBrushed"), bevel=0.003)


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
    # (u, v, d) → (-u, d, v)：回転だけの写像（文字の表が +Y を向き、部屋の中から読める）
    bmesh.ops.transform(bm, verts=bm.verts, matrix=Matrix(((-1, 0, 0), (0, 0, 1), (0, 1, 0))).to_4x4())
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    o = sz.new_mesh(name, bm)
    sz.assign(o, mat)
    return o


wall_text("RoomNumber", "01", 0.35, (-1.7, 0.0009, 2.2), sz.lib("SZ_PaintDarkGrey"))

# ─── ソケット ───────────────────────────────────────────────────────────
sz.socket("PlayerStart", (0, 2.0, 0), facing=(0, 1, 0))
sz.socket("Markers", (0, 2.0, 0), facing=(0, 1, 0), prefab="DarumaFieldMarkers")
sz.socket("Oni", (0, STAGE_Y, STAGE_H), facing=(0, 1, 0), prefab="OniMannequin")
# 唱え声のランプ（2026-10-19、Docs/GameplayRedesign.md §1）：奥の壁、鬼の頭の上に見える高さ。被験者の側（−Y）を向く
sz.socket("ChantBoard", (0, D, 3.4), facing=(0, -1, 0), prefab="ChantBoard")
sz.socket("Observer", (0, 14.0, H), facing=(0, 1, 0), prefab="ObserverUnit")
sz.socket("Probe", (0, D / 2, H / 2), facing=(0, 1, 0))
sz.component("Sock_Probe", "ReflectionProbe", values={
    "mode": "Baked", "boxProjection": True, "size": f"{W},{H},{D}", "importance": 1})

# ─── 当たり判定 ─────────────────────────────────────────────────────────
sz.collider(box("Floor", (W + 2 * T, D + 2 * T, T), (0, D / 2, -T / 2)), shape="box")
sz.collider(box("Ceiling", (W + 2 * T, D + 2 * T, T), (0, D / 2, H + T / 2)), shape="box")
# 左右の壁は楔の先端の位置に置く（楔に体がめり込まないように）
sz.collider(box("WallL", (T, D, H), (-(W / 2 - DEPTH) - T / 2, D / 2, H / 2)), shape="box")
sz.collider(box("WallR", (T, D, H), ((W / 2 - DEPTH) + T / 2, D / 2, H / 2)), shape="box")
sz.collider(box("WallBack", (W, T, H), (0, D + T / 2, H / 2)), shape="box")
sz.collider(box("WallEntrance", (W, T, H), (0, -T / 2, H / 2)), shape="box")
sz.collider(box("Stage", (4.0, 3.0, STAGE_H), (0, STAGE_Y, STAGE_H / 2)), shape="box")

# ─── ゲームの Controller ────────────────────────────────────────────────
sz.component(None, "DarumaController", refs={"enemy": "Oni", "playerStart": "Sock_PlayerStart"})

sz.preview_camera("eye", (0, 0.6, 1.6), (0, D, 1.6), 24.0)
sz.preview_camera("overview", (-3.0, 1.0, 5.2), (1.0, 18.0, 0.5), 18.0)
sz.finish(tri_budget=14000, render_samples=48)
