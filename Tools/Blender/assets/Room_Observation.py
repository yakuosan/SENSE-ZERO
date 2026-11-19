# R5 観測室（Room_Observation）— エンディングの空間（Docs/EndingPlan.md）
# 設計メモ
#   参考：放送局の副調整室、管制塔の運用室、手術室の見学室。夜間、モニターだけが灯る無人の運用卓。
#   5 つの検査室の観測窓の「裏側」にあたる、検査官の席が並ぶ部屋。席には誰もいない。
#   原点は入口（半円の弦の中央）の床。部屋は +Y へ半径 8m の半円に広がる。天井高 6m。
#   部品表
#     Floor / Ceiling / ArcWall / ChordWall   暗い床（SZ_FloorResinDark）、暗灰の壁と天井（SZ_PaintDarkGrey）
#     観測口 5 つ（φ = −72, −36, 0, +36, +72°。φ は +Y から時計回り。枠は明灰で、暗い中でも輪郭が読める）
#       −72 / −36 / +36 / +72：幅 2.4 × 高さ 1.4m、下端 1.2m の観測窓（SZ_GlassObservation、奥は SZ_Void）
#       0：FinalDoor がはまる開口部（3.4 × 4.6m）と、その真上の小窓（1.6 × 0.3m、下端 4.8m）
#       各観測口の上に、ゲームの色が灯るランプ（PortLamp_k、SZ_EmitOff）と、Spot（Sock_DomainLight_k、強さ 0）
#       k はゲーム番号（0〜4）を、左から順に φ = −72, −36, 0, +36, +72 に割り当てる
#     観測卓：中央 1 台（FinalDoor の正面、半径 5.2m）＋端 4 台（各観測窓の前、半径 6.4m）
#       天板 1.8 × 0.7 × 0.75m（SZ_PaintLightGrey）、脚は板（SZ_PaintDarkGrey）、モニター 2 枚（枠 SZ_PlasticBlack、画面 SZ_EmitOff）、
#       ボタン列（SZ_PlasticBlack）。画面の中央に Sock_Screen_<卓>_<a>（文字を出す位置、見る人の側を向く）
#     椅子 5 脚：中央の席はまっすぐ引かれ、真上に Sock_SeatLight（Spot、強さ 0）。端の席は斜めに引かれている
#     足元の間接照明（Cove、ごく弱い発光）。入口の扉（閉じたパネル）と、SZ-000 OBSERVATION のプレート
#   Unity 連携
#     Sock_PlayerStart (0, 1.5, 0) +Y / Sock_FinalDoor (0, 8, 0) −Y → FinalDoor / Sock_Observer / Sock_Probe
#     Trg_Seat_<卓>：各椅子の前の着席判定（box ＋ EndingSeat）。ルートに EndingController（ランプ・ライト・扉の参照）
#   三角形予算 12,000
import sys, os
sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender/assets")
import importlib, bmesh, bpy, math
import sz_pipeline as sz; importlib.reload(sz)
from facility import layout as L, kit as K
importlib.reload(L); importlib.reload(K)
from mathutils import Matrix, Vector

ASSET = "Room_Observation"
sz.begin(ASSET, category="Ending", target_scene="EndingScene", purpose="エンディングの観測室")
sz.static_environment()
K.reset()

R, H, T = 8.0, 6.0, 0.2
PORTS = [-72.0, -36.0, 0.0, 36.0, 72.0]         # k = 0〜4（ゲーム番号）
WIN_HW, WIN_Z0, WIN_Z1 = 1.2, 1.2, 2.6
DOOR_HW, DOOR_H = 1.7, 4.6
SMALL_HW, SMALL_Z0, SMALL_Z1 = 0.8, 4.8, 5.1

dark = sz.lib("SZ_PaintDarkGrey")
lgrey = sz.lib("SZ_PaintLightGrey")
black = sz.lib("SZ_PlasticBlack")
steel = sz.lib("SZ_SteelBrushed")
glass = sz.lib("SZ_GlassObservation")
void = sz.lib("SZ_Void")
cove_mat = sz.material("U_Room_Observation_Cove", base="#F4F6F6", roughness=0.5, emission="#FFFFFF", intensity=5.0)   # 2026-10-19：0.8 では暗すぎた（画面の 9 割以上がほぼ黒）
joint_mat = sz.material("U_Room_Observation_Joint", base="#2A2C2E", roughness=0.6)


# ─── 床・天井 ───────────────────────────────────────────────────────────
fl = K.geo("Floor", sz.lib("SZ_FloorResinDark"), col=["Floor"])
# 輪郭：弦の外側 (R+T, −T) → 半円（反時計回り）→ (−(R+T), −T)
outline = [((R + T), -T)] + [((R + T) * math.cos(math.pi * i / 64), (R + T) * math.sin(math.pi * i / 64))
                             for i in range(65)] + [(-(R + T), -T)]
K.prism(fl, outline, -T, 0.0)
cl = K.geo("Ceiling", dark)
K.prism(cl, outline, H, H + T)
# 床の同心円の目地（半径 2 / 4 / 6m）と、天井の放射状の梁
jt = K.geo("FloorJoints", joint_mat)
for rad in (2.0, 4.0, 6.0):
    K.ring_wall(jt, rad - 0.003, rad + 0.003, -0.001, 0.0005, seg=96, faces="top", arc=(-90.0, 90.0))
bm_beam = K.geo("CeilingBeams", dark)
for a in (-72.0, -36.0, 0.0, 36.0, 72.0):
    K.box(bm_beam, (-0.08, 0.6, H - 0.3), (0.08, R, H), K.W(a))
K.ring_wall(bm_beam, 2.4, 2.6, H - 0.3, H, seg=96, faces="in,out,bot", arc=(-90.0, 90.0))

# ─── 半円の壁（観測口つき）と、弦の壁（入口）─────────────────────────────
ops = [(a, WIN_HW, WIN_Z0, WIN_Z1) for a in PORTS if a != 0.0]
ops.append((0.0, DOOR_HW, 0.0, DOOR_H))
aw = K.geo("ArcWall", dark, smooth=30, merge=True, col=["Walls"])
K.ring_wall(aw, R, R + T, 0.0, H, ops, seg=180, arc=(-90.0, 90.0))
cw = K.geo("ChordWall", dark, col=["Walls"])
K.box(cw, (-(R + T), -T, 0.0), (-1.0, 0.0, H))
K.box(cw, (1.0, -T, 0.0), (R + T, 0.0, H))
K.box(cw, (-1.0, -T, 3.0), (1.0, 0.0, H))
ed = K.geo("EntranceDoor", lgrey, smooth=30)
K.box(ed, (-1.0, -0.06, 0.0), (1.0, 0.0, 3.0))
K.plate((1.6, 0.0, 1.6), (0, 1, 0), 0.34, 0.08, "SZ-000 OBSERVATION", 0.024)

# 扉の真上の小窓：壁の面に、枠・黒いガラス・奥の SZ_Void の板を重ねて作る（壁は貫通させない）
M0 = K.W(0.0)
ve = L.arc_v(R, SMALL_HW)
sw = K.geo("SmallWindowVoid", void)
K.box(sw, (-SMALL_HW, ve - 0.06, SMALL_Z0), (SMALL_HW, ve - 0.05, SMALL_Z1), M0)
sg = K.geo("ObsGlass", glass)
K.box(sg, (-SMALL_HW, ve - 0.09, SMALL_Z0), (SMALL_HW, ve - 0.085, SMALL_Z1), M0)
fr = K.geo("ObsFrames", lgrey, smooth=30)   # 暗い部屋でも、観測口の輪郭が読めるように明灰
f = 0.06
for s in (-1, 1):
    u0, u1 = sorted((s * SMALL_HW, s * (SMALL_HW + f)))
    K.box(fr, (u0, ve - 0.12, SMALL_Z0 - f), (u1, ve - 0.04, SMALL_Z1 + f), M0)
K.box(fr, (-SMALL_HW - f, ve - 0.12, SMALL_Z1), (SMALL_HW + f, ve - 0.04, SMALL_Z1 + f), M0)
K.box(fr, (-SMALL_HW - f, ve - 0.12, SMALL_Z0 - f), (SMALL_HW + f, ve - 0.04, SMALL_Z0), M0)

# 観測窓 4 つ：黒いガラス、奥の SZ_Void、暗い枠
for a in PORTS:
    if a == 0.0:
        continue
    M = K.W(a)
    ve = L.arc_v(R, WIN_HW)
    K.box(sg, (-WIN_HW, R + 0.06, WIN_Z0), (WIN_HW, R + 0.07, WIN_Z1), M)
    K.box(sw, (-WIN_HW - 0.05, R + T + 0.02, WIN_Z0 - 0.05), (WIN_HW + 0.05, R + T + 0.04, WIN_Z1 + 0.05), M)
    for s in (-1, 1):
        u0, u1 = sorted((s * WIN_HW, s * (WIN_HW + f)))
        K.box(fr, (u0, ve - 0.04, WIN_Z0 - f), (u1, R + 0.07, WIN_Z1 + f), M)
    K.box(fr, (-WIN_HW - f, ve - 0.04, WIN_Z1), (WIN_HW + f, R + 0.07, WIN_Z1 + f), M)
    K.box(fr, (-WIN_HW - f, ve - 0.04, WIN_Z0 - f), (WIN_HW + f, R + 0.07, WIN_Z0), M)
    # 窓の下の、奥行き 0.25m の窓台（暗灰）
    K.box(fr, (-WIN_HW - f, ve - 0.25, WIN_Z0 - f - 0.04), (WIN_HW + f, R, WIN_Z0 - f), M)

# ─── 観測口の上のランプと Spot（ゲームの色が灯る）──────────────────────────
for k, a in enumerate(PORTS):
    M = K.W(a)
    z = (SMALL_Z1 + 0.25) if a == 0.0 else (WIN_Z1 + 0.35)
    v = L.arc_v(R, 0.3) - 0.02
    lb = K.geo(f"PortLamp_{k}", sz.lib("SZ_EmitOff"))
    K.box(lb, (-0.3, v - 0.015, z - 0.02), (0.3, v, z + 0.02), M)
    lh = K.geo("PortLampHousings", black)
    K.box(lh, (-0.32, v - 0.002, z - 0.035), (0.32, R, z + 0.035), M)
    pos = L.P(a, 0, R - 0.6, H - 0.35)
    tgt = L.P(a, 0, R - 3.5, 0.0)
    sz.socket(f"DomainLight_{k}", tuple(pos), facing=tuple((tgt - pos).normalized()))
    sz.component(f"Sock_DomainLight_{k}", "Light", values={
        "type": "Spot", "lightmapBakeType": "Realtime", "intensity": 0, "range": 9, "spotAngle": 70,
        "color": "#FFFFFF", "shadows": "Soft"})

# ─── 足元の間接照明（床と壁の境目、ごく弱く）────────────────────────────
cv = K.geo("Cove", cove_mat, smooth=30, merge=True)
K.ring_wall(cv, R - 0.004, R - 0.001, 0.02, 0.05, [(0.0, DOOR_HW + 0.05, 0.0, DOOR_H)], seg=120, faces="in", arc=(-90.0, 90.0))
cl2 = K.geo("CoveLedge", dark, smooth=30, merge=True)
K.ring_wall(cl2, R - 0.04, R, 0.05, 0.065, [(0.0, DOOR_HW + 0.05, 0.0, DOOR_H)], seg=120,
            faces="in,top,bot,cap", arc=(-90.0, 90.0))
K.box(cv, (-R, 0.001, 0.02), (-1.05, 0.004, 0.05))
K.box(cv, (1.05, 0.001, 0.02), (R, 0.004, 0.05))
K.box(cl2, (-R, 0.0, 0.05), (-1.05, 0.04, 0.065))
K.box(cl2, (1.05, 0.0, 0.05), (R, 0.04, 0.065))


# ─── 観測卓と椅子 ───────────────────────────────────────────────────────
def desk(name, M):
    """観測卓。局所座標：操作する人は −v 側に座り、+v を向く。原点は天板の手前の辺の中央の床。"""
    top = K.geo("DeskTops", lgrey, smooth=30)
    K.box(top, (-0.9, 0.0, 0.72), (0.9, 0.7, 0.75), M)
    legs = K.geo("DeskLegs", dark)
    for s in (-1, 1):
        u0, u1 = sorted((s * 0.86, s * 0.82))
        K.box(legs, (u0, 0.05, 0.0), (u1, 0.65, 0.72), M)
    K.box(legs, (-0.82, 0.55, 0.15), (0.82, 0.58, 0.72), M)                 # 幕板
    btn = K.geo("DeskButtons", black)
    K.box(btn, (-0.5, 0.06, 0.75), (0.5, 0.2, 0.765), M)                    # ボタン列の台
    for j in range(16):
        x = -0.45 + j * 0.06
        K.box(btn, (x - 0.018, 0.09, 0.765), (x + 0.018, 0.13, 0.775), M)
    bez = K.geo("Monitors", black, smooth=30)
    scr = K.geo(f"Screens_{name}", sz.lib("SZ_EmitOff"))
    tilt = Matrix.Rotation(math.radians(-10), 4, "X")
    for a_i, ux in enumerate((-0.42, 0.42)):
        Mm = M @ K.T(ux, 0.55, 0.79) @ tilt
        K.box(bez, (-0.33, -0.02, 0.06), (0.33, 0.0, 0.48), Mm)            # 枠（正面は −v）
        K.box(scr, (-0.31, -0.022, 0.08), (0.31, -0.019, 0.46), Mm)        # 画面
        K.box(bez, (-0.03, 0.0, -0.03), (0.03, 0.05, 0.12), Mm)            # 支柱
        K.box(bez, (-0.12, -0.05, 0.75), (0.12, 0.12, 0.765), M @ K.T(ux, 0.55, 0.0))   # 台座
        c = Mm @ Vector((0.0, -0.023, 0.27))
        fw = (M.to_3x3() @ (tilt.to_3x3() @ Vector((0, -1, 0)))).normalized()
        sz.socket(f"Screen_{name}_{a_i}", tuple(c), facing=tuple(fw))
    # モニターの光（弱く冷たい点光源を焼き込む）：卓のまわりにだけ光だまりができ、暗い部屋でも卓と床の形が読める
    glow = M @ Vector((0.0, 0.35, 1.05))
    sz.socket(f"DeskGlow_{name}", tuple(glow), facing=(0, 0, -1))
    sz.component(f"Sock_DeskGlow_{name}", "Light", values={
        "type": "Point", "lightmapBakeType": "Baked", "intensity": 1.6, "range": 4.0, "color": "#A8BCC8", "shadows": "Soft"})
    cd = K.geo(f"Desk_{name}", None, collider="box")
    K.box(cd, (-0.9, 0.0, 0.0), (0.9, 0.7, 0.75), M)


def chair(M):
    """事務用の回転椅子（原点は床、正面は +v）。座面 0.47m。"""
    cb = K.geo("ChairBodies", black, smooth=40)
    seat = K.box(cb, (-0.24, -0.23, 0.42), (0.24, 0.23, 0.48), M)
    back = K.box(cb, (-0.22, -0.03, 0.0), (0.22, 0.0, 0.52), None)
    bmesh.ops.transform(cb, verts=back, matrix=M @ K.T(0, -0.25, 0.56) @ Matrix.Rotation(math.radians(-8), 4, "X"))
    K.box(cb, (-0.02, -0.27, 0.46), (0.02, -0.24, 0.62), M)                   # 背もたれの支柱
    cs = K.geo("ChairFrames", steel, smooth=40)
    K.cyl(cs, 0.025, 0.08, 0.42, seg=12, M=M)
    for j in range(5):
        a = 2 * math.pi * j / 5
        Mj = M @ Matrix.Rotation(a, 4, "Z")
        K.box(cs, (-0.018, 0.0, 0.05), (0.018, 0.32, 0.08), Mj)
        K.cyl(cs, 0.025, 0.0, 0.05, seg=8, cy=0.30, M=Mj)


D_C = 5.2           # 中央の卓の手前の辺（半径）
desk("C", K.W(0.0) @ K.T(0, D_C, 0))
chair(K.W(0.0) @ K.T(0, D_C - 0.75, 0))
sz.socket("SeatC", tuple(L.P(0.0, 0, D_C - 0.75, 0.0)), facing=(0, 1, 0))
sz.socket("SeatLight", tuple(L.P(0.0, 0, D_C - 0.6, H - 0.3)), facing=(0, 0.2, -1))
sz.component("Sock_SeatLight", "Light", values={"type": "Spot", "lightmapBakeType": "Realtime", "intensity": 0,
                                               "range": 8, "spotAngle": 34, "color": "#FFFFFF", "shadows": "Soft"})
SIDE = {0: -72.0, 1: -36.0, 3: 36.0, 4: 72.0}
for k, a in SIDE.items():
    Md = K.W(a) @ K.T(0, 6.2, 0)
    desk(str(k), Md)
    # 椅子は斜めに引かれ、少し脇へ寄っている（誰かが立ち去ったあと）
    off = 1 if a > 0 else -1
    chair(K.W(a) @ K.T(0.35 * off, 5.25, 0) @ Matrix.Rotation(math.radians(28 * off), 4, "Z"))
    sz.socket(f"Seat{k}", tuple(L.P(a, 0.35 * off, 5.25, 0.0)), facing=tuple(L.d(a)))

# 着席の判定（各椅子の前、1.2 × 1.0 × 2.0m）
for k, a, v in [("C", 0.0, D_C - 0.75)] + [(str(k), a, 5.25) for k, a in SIDE.items()]:
    tb = bmesh.new()
    K.box(tb, (-0.6, -0.9, 0.0), (0.6, 0.1, 2.0), K.W(a) @ K.T(0, v, 0))
    t = sz.collider(sz.new_mesh(f"Seat_{k}_trg", tb), shape="box", trigger=True, name=f"Seat_{k}")
    sz.component(t, "EndingSeat", values={"seatId": k}, refs={"seatPoint": f"Sock_Seat{k}"})

# ─── 落下を防ぐ当たり判定（2026-10-19：入口の扉を通り抜けて、床の端から落ちる場所があった）──────────
# 見た目は変えず、Col_Walls / Col_Floor にだけ足す。
cw_col = K.col("Walls")
K.box(cw_col, (-1.0, -T, 0.0), (1.0, 0.0, 3.0))                       # 入口の扉（閉じたパネルに判定が無かった）
for a in PORTS:                                                       # 観測窓 4 つと、扉の上の小窓
    M = K.W(a)
    if a == 0.0:
        ve = L.arc_v(R, SMALL_HW)
        K.box(cw_col, (-SMALL_HW - 0.06, ve - 0.12, SMALL_Z0 - 0.06), (SMALL_HW + 0.06, R + T, SMALL_Z1 + 0.06), M)
    else:
        ve = L.arc_v(R, WIN_HW)
        K.box(cw_col, (-WIN_HW - 0.06, ve - 0.25, WIN_Z0 - 0.1), (WIN_HW + 0.06, R + T + 0.05, WIN_Z1 + 0.1), M)
# 最終扉の奥（発光面のさらに後ろ）をふさぐ板。左右の引き戸の判定は中央で接しているだけなので、その線の向こうを閉じる
#（扉は奥へ開くが、開くのは着席の演出の中なので、この板は邪魔にならない）
K.box(cw_col, (-1.6, R + 0.62, 0.0), (1.6, R + 0.72, 4.8))
# 部屋の下全体に、一回り大きい床（上面は床と同じ高さ 0）。壁の継ぎ目や外へ抜けても、下に落ちない
K.box(K.col("Floor"), (-(R + 1.0), -1.5, -0.4), ((R + 1.0), R + 1.0, 0.0))

objs = K.flush()

# ─── ソケット ───────────────────────────────────────────────────────────
sz.socket("PlayerStart", (0, 1.5, 0), facing=(0, 1, 0))
sz.socket("FinalDoor", (0, R, 0), facing=(0, -1, 0), prefab="FinalDoor")
sz.socket("Observer", (-5.2, 1.0, H), facing=(0, 1, 0), prefab="ObserverUnit")
sz.socket("Probe", (0, R / 2, H / 2), facing=(0, 1, 0))
sz.component("Sock_Probe", "ReflectionProbe", values={
    "mode": "Baked", "boxProjection": True, "size": f"{2 * R + 0.4},{H},{R + 0.4}", "importance": 1})

# ─── プレビューだけの再現（書き出さない）─────────────────────────────────
# 部屋はとても暗く、最終扉は Unity でソケットに配置される入れ子の Prefab なので、そのままでは形を判断できない。
# FinalDoor の .blend を読み込んで開口部に置き、5 つのランプがゲームの色で灯った瞬間（本来の結末）の照明を再現する。
pcol = bpy.data.collections["SZ_Preview"]
fd_blend = "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender/blend/FinalDoor.blend"
if os.path.exists(fd_blend):
    with bpy.data.libraries.load(fd_blend, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if not n.startswith("SZ_")]
    fd_root = None
    for o in dst.objects:
        if o is None:
            continue
        pcol.objects.link(o)
        if o.name.startswith("Col_"):
            o.hide_render = True
        if o.parent is None:
            fd_root = o
    if fd_root is not None:
        fd_root.location = (0, R, 0)
        fd_root.rotation_euler = (0, 0, math.pi)
for k, a in enumerate(PORTS):
    pos = L.P(a, 0, R - 0.6, H - 0.35)
    ld = bpy.data.lights.new(f"PV_Domain{k}", "SPOT")
    ld.energy = 900
    ld.spot_size = math.radians(70)
    ld.spot_blend = 0.5
    ld.color = sz.hex_rgb(sz.DOMAIN[k])
    lo = bpy.data.objects.new(f"PV_Domain{k}", ld)
    lo.location = pos
    lo.rotation_euler = (L.P(a, 0, R - 3.5, 0.0) - pos).to_track_quat("-Z", "Y").to_euler()
    pcol.objects.link(lo)
ld = bpy.data.lights.new("PV_Seat", "SPOT")
ld.energy = 500
ld.spot_size = math.radians(34)
lo = bpy.data.objects.new("PV_Seat", ld)
lo.location = tuple(L.P(0.0, 0, D_C - 0.6, H - 0.3))
pcol.objects.link(lo)

# ─── エンディングの進行（Docs/EndingPlan.md）───────────────────────────────
sz.component(None, "EndingController", refs={
    "portLamps": ",".join(f"PortLamp_{k}" for k in range(5)),
    "domainLights": ",".join(f"Sock_DomainLight_{k}" for k in range(5)),
    "doorLamps": ",".join(f"DomainLamp_{k}" for k in range(5)),      # FinalDoor（入れ子）の中の名前
    "doorPivotL": "DoorPivot_L", "doorPivotR": "DoorPivot_R",
    "doorLight": "Sock_DoorLight", "seatLight": "Sock_SeatLight"})

sz.preview_camera("entry", (0, 0.6, 1.6), (0, 8.0, 2.0), 20.0)
sz.preview_camera("seat", (1.6, 3.0, 1.5), (0, 5.6, 0.9), 30.0)
sz.preview_camera("side", (-2.0, 3.0, 1.6), (-6.0, 2.0, 1.4), 28.0)
sz.finish(tri_budget=12000, render_samples=48)
