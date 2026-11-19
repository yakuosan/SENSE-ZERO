# R2 奥行きギャラリー（ゴミ箱投げの部屋）
# 設計メモ
#   参考：美術館の収蔵庫の長い通路、計測室の廊下（等間隔の柱、梁のライン照明、エポキシの床）
#   内寸：幅 10（X: -5〜5）× 奥行き 22（Y: 0〜22）× 天井高 4.5m。原点は入口の床中心、奥は +Y。
#   部品表
#     Floor / Ceiling / WallL / WallR / WallEntrance  厚み 0.2m のソリッド（床 SZ_FloorResin、天井 SZ_PaintWhite、壁 SZ_PaintLightGrey）
#     WallBack     奥の壁。ぼけた画面でゴミ箱の緑の縁が映えるよう、ほぼ黒の固有材質
#     Pillars      左右の壁沿いに 2m 間隔の角柱 0.4m 角（壁から 0.5m）×11 本ずつ（SZ_PaintWhite）
#     PillarLamps  各柱の部屋側の面、高さ 2.2m の φ8cm 円形ランプ（SZ_EmitWhite）＋ステンレスの縁（LampBezels）
#     Beams        天井の横方向の梁（2m 間隔 ×10、幅 0.3 × せい 0.4m）、下面にライン照明（BeamLights）
#     FloorLines   投てき位置（Y=1.5）からの 1m ごとの距離ライン。5 / 10 / 15m は太く、端に SZ_Accent2 のマーカー
#     Window       右の壁の高い位置（3.2〜3.9m）の横長の観測窓（SZ_GlassObservation、奥は SZ_Void）
#     EntranceDoor 入口の壁の閉じた扉パネル 2 × 3m（SZ_PaintLightGrey）と枠（SZ_SteelBrushed）
#     RoomNumber   入口の内側の壁の "02"（暗灰の薄い文字）
#   Unity 連携
#     Sock_PlayerStart (0, 1.5, 0) / Sock_ThrowStation → ThrowStation / Sock_Trashcan → TestBin（Z を 5〜15m に動かす）
#     Sock_Observer（天井中央、ObserverUnit は後で作る）/ Sock_BeamLight0〜9（Rectangle・Baked）/ Sock_Probe（ReflectionProbe）
#     GomibakoController（trashcanTransform, paperBallPrefab, throwOrigin）
#     当たり判定：床・4 面の壁・天井（box）、柱と梁（mesh）
#   三角形予算 10,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "Room_Gomibako"
sz.begin(ASSET, category="Gomibako", target_scene="Game_Gomibako", purpose="ゴミ箱投げの部屋（奥行きギャラリー）")
sz.static_environment()

W, D, H, T = 10.0, 22.0, 4.5, 0.2
THROW_Y = 1.5


def add_box(bm, size, center):
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    bmesh.ops.scale(bm, vec=size, verts=vs)
    bmesh.ops.translate(bm, vec=center, verts=vs)
    return vs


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
    """同じ材質の箱をまとめて 1 オブジェクトにする（オブジェクト数とドローコールを減らす）。"""
    bm = bmesh.new()
    for size, center in items:
        add_box(bm, size, center)
    o = sz.new_mesh(name, bm)
    if bevel:
        sz.bevel(o, width=bevel, segments=2)
        sz.smooth(o)
    sz.assign(o, mat)
    return o


# ─── 建物（床・壁・天井）────────────────────────────────────────────────
box("Floor", (W + 2 * T, D + 2 * T, T), (0, D / 2, -T / 2), sz.lib("SZ_FloorResin"))
box("Ceiling", (W + 2 * T, D + 2 * T, T), (0, D / 2, H + T / 2), sz.lib("SZ_PaintWhite"))
box("WallL", (T, D, H), (-W / 2 - T / 2, D / 2, H / 2), sz.lib("SZ_PaintLightGrey"))
box("WallR", (T, D, H), (W / 2 + T / 2, D / 2, H / 2), sz.lib("SZ_PaintLightGrey"))
box("WallEntrance", (W, T, H), (0, -T / 2, H / 2), sz.lib("SZ_PaintLightGrey"))
box("WallBack", (W, T, H), (0, D + T / 2, H / 2),
    sz.material("U_Room_Gomibako_BackWall", base="#141516", roughness=0.7))

# ─── 柱とランプ ─────────────────────────────────────────────────────────
PX = W / 2 - 0.5 - 0.2                # 柱の中心（壁から 0.5m 離す）
PILLAR_Y = [1.0 + 2.0 * i for i in range(11)]
boxes("Pillars", [((0.4, 0.4, H), (s * PX, y, H / 2)) for s in (-1, 1) for y in PILLAR_Y],
      sz.lib("SZ_PaintWhite"), bevel=0.006)


def disc_x(bm, center, radius, depth, facing, seg=16):
    """X 方向を向いた円盤（柱の側面に付けるランプ）。"""
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=radius, radius2=radius, depth=depth)
    vs = r["verts"]
    bmesh.ops.rotate(bm, verts=vs, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90 * facing), 3, "Y"))
    bmesh.ops.translate(bm, vec=center, verts=vs)


bm_lamp, bm_bezel = bmesh.new(), bmesh.new()
for s in (-1, 1):
    face_x = s * (PX - 0.2)           # 柱の、部屋の中央側の面
    for y in PILLAR_Y:
        disc_x(bm_bezel, (face_x - s * 0.004, y, 2.2), 0.052, 0.008, s)
        disc_x(bm_lamp, (face_x - s * 0.009, y, 2.2), 0.040, 0.004, s)
lamps = sz.new_mesh("PillarLamps", bm_lamp)
sz.assign(lamps, sz.lib("SZ_EmitWhite"))
bezels = sz.new_mesh("LampBezels", bm_bezel)
sz.assign(bezels, sz.lib("SZ_SteelBrushed"))
sz.smooth(bezels, angle_deg=40, weighted=False)

# ─── 梁とライン照明 ─────────────────────────────────────────────────────
BEAM_Y = [2.0 + 2.0 * i for i in range(10)]
boxes("Beams", [((W, 0.3, 0.4), (0, y, H - 0.2)) for y in BEAM_Y], sz.lib("SZ_PaintWhite"), bevel=0.004)
boxes("BeamLights", [((W - 2.0, 0.06, 0.004), (0, y, H - 0.4 - 0.002)) for y in BEAM_Y], sz.lib("SZ_EmitWhite"))
for i, y in enumerate(BEAM_Y):
    sz.socket(f"BeamLight{i}", (0, y, H - 0.41), facing=(0, 0, -1))
    sz.component(f"Sock_BeamLight{i}", "Light", values={
        "type": "Rectangle", "lightmapBakeType": "Baked", "areaSize": "8,0.06",
        "intensity": 4.0, "color": "#FFFFFF"})

# ─── 床の距離ライン ─────────────────────────────────────────────────────
thin, thick, marks = [], [], []
for d in range(1, 21):
    y = THROW_Y + d
    if y > D - 0.3:
        break
    major = d in (5, 10, 15)
    (thick if major else thin).append(((7.6, 0.04 if major else 0.012, 0.001), (0, y, 0.0005)))
    if major:
        for s in (-1, 1):
            marks.append(((0.08, 0.08, 0.0012), (s * 3.9, y, 0.0006)))
line_mat = sz.material("U_Room_Gomibako_FloorLine", base="#3A3C3E", roughness=0.5)
boxes("FloorLines", thin, line_mat)
boxes("FloorLinesMajor", thick, line_mat)
boxes("FloorMarkers", marks, sz.lib("SZ_Accent2"))

# ─── 観測窓（右の壁の高い位置）──────────────────────────────────────────
WX = W / 2
box("WindowVoid", (0.02, 8.0, 0.7), (WX + 0.09, 12.0, 3.55), sz.lib("SZ_Void"))
box("WindowGlass", (0.01, 8.0, 0.7), (WX - 0.005, 12.0, 3.55), sz.lib("SZ_GlassObservation"))
boxes("WindowFrame", [((0.06, 8.1, 0.05), (WX - 0.02, 12.0, 3.55 + 0.375)),
                      ((0.06, 8.1, 0.05), (WX - 0.02, 12.0, 3.55 - 0.375)),
                      ((0.06, 0.05, 0.8), (WX - 0.02, 12.0 - 4.025, 3.55)),
                      ((0.06, 0.05, 0.8), (WX - 0.02, 12.0 + 4.025, 3.55))],
      sz.lib("SZ_PaintDarkGrey"), bevel=0.003)

# ─── 入口の扉と部屋番号 ─────────────────────────────────────────────────
box("EntranceDoor", (2.0, 0.02, 3.0), (0, 0.01, 1.5), sz.lib("SZ_PaintLightGrey"), bevel=0.003)
boxes("DoorFrame", [((2.12, 0.04, 0.06), (0, 0.02, 3.03)),
                    ((0.06, 0.04, 3.06), (-1.03, 0.02, 1.53)),
                    ((0.06, 0.04, 3.06), (1.03, 0.02, 1.53))],
      sz.lib("SZ_SteelBrushed"), bevel=0.003)


def wall_text(name, text, size, center, mat):
    """入口の壁（+Y 向きの面）に貼る薄い文字。部屋の中から読める向き。"""
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = 0.0008
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    # (u, v, d) → (-u, d, v)：回転だけの写像（文字の表が +Y を向き、+Y 側から読める）
    bmesh.ops.transform(bm, verts=bm.verts, matrix=Matrix(((-1, 0, 0), (0, 0, 1), (0, 1, 0))).to_4x4())
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    o = sz.new_mesh(name, bm)
    sz.assign(o, mat)
    return o


wall_text("RoomNumber", "02", 0.35, (-1.7, 0.0009, 2.2), sz.lib("SZ_PaintDarkGrey"))

# ─── ソケット ───────────────────────────────────────────────────────────
sz.socket("PlayerStart", (0, THROW_Y, 0), facing=(0, 1, 0))
sz.socket("ThrowStation", (0, THROW_Y, 0), facing=(0, 1, 0), prefab="ThrowStation")
sz.socket("Trashcan", (0, THROW_Y, 0), facing=(0, 1, 0), prefab="TestBin")
sz.socket("Observer", (0, D / 2, H - 0.4), facing=(0, 1, 0), prefab="ObserverUnit")
sz.socket("Probe", (0, D / 2, H / 2), facing=(0, 1, 0))
sz.component("Sock_Probe", "ReflectionProbe", values={
    "mode": "Baked", "boxProjection": True, "size": f"{W},{H},{D}", "importance": 1})

# ─── 当たり判定 ─────────────────────────────────────────────────────────
sz.collider(box("Floor", (W + 2 * T, D + 2 * T, T), (0, D / 2, -T / 2)), shape="box")
sz.collider(box("Ceiling", (W + 2 * T, D + 2 * T, T), (0, D / 2, H + T / 2)), shape="box")
sz.collider(box("WallL", (T, D, H), (-W / 2 - T / 2, D / 2, H / 2)), shape="box")
sz.collider(box("WallR", (T, D, H), (W / 2 + T / 2, D / 2, H / 2)), shape="box")
sz.collider(box("WallEntrance", (W, T, H), (0, -T / 2, H / 2)), shape="box")
sz.collider(box("WallBack", (W, T, H), (0, D + T / 2, H / 2)), shape="box")
bm = bmesh.new()
for s in (-1, 1):
    for y in PILLAR_Y:
        add_box(bm, (0.4, 0.4, H), (s * PX, y, H / 2))
sz.collider(sz.new_mesh("Pillars", bm), shape="mesh")
bm = bmesh.new()
for y in BEAM_Y:
    add_box(bm, (W, 0.3, 0.4), (0, y, H - 0.2))
sz.collider(sz.new_mesh("Beams", bm), shape="mesh")

# ─── ゲームの Controller ────────────────────────────────────────────────
sz.component(None, "GomibakoController", refs={
    "trashcanTransform": "Trashcan", "paperBallPrefab": "prefab:PaperBall", "throwOrigin": "Sock_ThrowOrigin"})

sz.preview_camera("eye", (0, 0.5, 1.6), (0, D, 1.4), 24.0)
sz.preview_camera("overview", (-2.6, 0.6, 3.9), (1.5, 14.0, 0.4), 18.0)
sz.finish(tri_budget=10000, render_samples=64)
