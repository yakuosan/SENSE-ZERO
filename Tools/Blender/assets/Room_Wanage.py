# R4 俯瞰室（輪投げの部屋）
# 設計メモ
#   参考：天井の高い計測ホール、横長のスリットから低い光が差す建築
#   内寸：幅 12（X: -6〜6）× 奥行き 12（Y: 0〜12）× 天井高 8m。部屋の中心は (0, 6, 0)。原点は入口の床中心。
#   部品表
#     Floor        中央の 8 × 8m を深さ 0.05m 下げた床（周りは SZ_FloorResinDark）。WanageFloor がはまる
#     Walls        暗灰の壁（SZ_PaintDarkGrey）。+X の壁だけ、高さ 0.4〜0.7m・長さ 10m のスリットを開ける
#     SlitGlow     スリットの外側の強い発光面（固有材質、発光 10）
#     Ceiling      天井（SZ_PaintDarkGrey）。中央に真下を向く円形のカメラポート φ1.2m と同心円の段差 3 段、縁に SZ_AccentEmit4 のリング
#     EntranceDoor / RoomNumber "04"
#   Unity 連携（仕様どおり）
#     Sock_Sun（低い角度の Directional Light、影は Soft）/ Sock_WanageFloor → WanageFloor / Sock_Pole0〜2 → RingPole
#     Sock_TopCameraMount（真下向き、上は +Y）/ Sock_Observer（天井の隅）/ Sock_Probe
#     WanageController（poles, ringPrefab, throwOrigin, directionalLight）
#   三角形予算 8,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "Room_Wanage"
sz.begin(ASSET, category="Wanage", target_scene="Game_Wanage", purpose="輪投げの部屋（俯瞰室）")
sz.static_environment()

W, D, H, T = 12.0, 12.0, 8.0, 0.2
CY = 6.0
R = 0.05                       # 一段低い所の深さ
SZ0, SZ1 = 0.4, 0.7            # スリットの高さ
SY0, SY1 = 1.0, 11.0           # スリットの範囲（Y）


def add_box(bm, size, center):
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=r["verts"])
    bmesh.ops.translate(bm, vec=center, verts=r["verts"])


def boxes(name, items, mat, bevel=0.0):
    bm = bmesh.new()
    for size, center in items:
        add_box(bm, size, center)
    o = sz.new_mesh(name, bm)
    if bevel:
        sz.bevel(o, width=bevel, segments=2)
        sz.smooth(o)
    if mat:
        sz.assign(o, mat)
    return o


dark = sz.lib("SZ_PaintDarkGrey")

# ─── 床（中央 8 × 8 を一段下げる）─────────────────────────────────────────
F = 8.0
rim = (W - F) / 2           # 一段低い所の外側の床の幅
boxes("Floor", [((W + 2 * T, CY - F / 2 + T, T), (0, (CY - F / 2 - T) / 2, -T / 2)),
                ((W + 2 * T, D - (CY + F / 2) + T, T), (0, (CY + F / 2 + D + T) / 2, -T / 2)),
                ((rim + T, F, T), (-(F / 2 + (rim + T) / 2), CY, -T / 2)),
                ((rim + T, F, T), ((F / 2 + (rim + T) / 2), CY, -T / 2)),
                ((F, F, T), (0, CY, -R - T / 2))], sz.lib("SZ_FloorResinDark"))

# ─── 壁（+X の壁にスリット）───────────────────────────────────────────────
walls = [((T, D, H), (-W / 2 - T / 2, D / 2, H / 2)),
         ((W, T, H), (0, D + T / 2, H / 2)),
         ((W, T, H), (0, -T / 2, H / 2)),
         # +X の壁：スリットの下・上・左右
         ((T, D, SZ0), (W / 2 + T / 2, D / 2, SZ0 / 2)),
         ((T, D, H - SZ1), (W / 2 + T / 2, D / 2, SZ1 + (H - SZ1) / 2)),
         ((T, SY0, SZ1 - SZ0), (W / 2 + T / 2, SY0 / 2, (SZ0 + SZ1) / 2)),
         ((T, D - SY1, SZ1 - SZ0), (W / 2 + T / 2, (SY1 + D) / 2, (SZ0 + SZ1) / 2))]
boxes("Walls", walls, dark)
boxes("SlitGlow", [((0.02, SY1 - SY0, SZ1 - SZ0 + 0.1), (W / 2 + T + 0.3, (SY0 + SY1) / 2, (SZ0 + SZ1) / 2))],
      sz.material("U_Room_Wanage_SlitGlow", base="#FFF6EA", roughness=0.5, emission="#FFF6EA", intensity=10.0))
boxes("SlitReveal", [((T + 0.3, SY1 - SY0, 0.02), (W / 2 + (T + 0.3) / 2, (SY0 + SY1) / 2, SZ0 - 0.01)),
                     ((T + 0.3, SY1 - SY0, 0.02), (W / 2 + (T + 0.3) / 2, (SY0 + SY1) / 2, SZ1 + 0.01))], dark)

# ─── 天井とカメラポート ─────────────────────────────────────────────────
PR = 0.6
bm = bmesh.new()
# 天井の板は、中央の円の外だけ（格子で近似：円にかかる 2m 角は、後で段差の輪で覆う）
for ix in range(6):
    for iy in range(6):
        x0, y0 = -W / 2 + ix * 2, iy * 2
        cx, cy = x0 + 1, y0 + 1
        if abs(cx) < 1.5 and abs(cy - CY) < 1.5:
            continue
        add_box(bm, (2.0, 2.0, T), (cx, cy, H + T / 2))
ceiling = sz.new_mesh("Ceiling", bm)
sz.assign(ceiling, dark)


def ring_step(name, r0, r1, z, depth, mat, seg=48):
    """内径 r0・外径 r1 の、厚み depth の輪（天井の段差）。"""
    bm = bmesh.new()
    pts = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        pts.append((math.cos(a), math.sin(a)))
    def v(r, a, zz):
        return bm.verts.new((r * a[0], CY + r * a[1], zz))
    ob = [v(r1, a, z) for a in pts]; ib = [v(r0, a, z) for a in pts]
    ot = [v(r1, a, z + depth) for a in pts]; it = [v(r0, a, z + depth) for a in pts]
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((ob[i], ob[j], ib[j], ib[i]))
        bm.faces.new((it[i], it[j], ot[j], ot[i]))
        bm.faces.new((ib[i], ib[j], it[j], it[i]))
        bm.faces.new((ot[i], ot[j], ob[j], ob[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = sz.new_mesh(name, bm)
    sz.smooth(o, angle_deg=40, weighted=False)
    sz.assign(o, mat)
    return o


# 中央の穴（天井の板を抜いた所）を、奥のふさぎ板と同心円の段差 3 段で埋める
bm = bmesh.new()
add_box(bm, (3.0, 3.0, T), (0, CY, H + T / 2 + 0.25))   # 穴の奥のふさぎ（段差の上）
plug = sz.new_mesh("CeilingPlug", bm)
sz.assign(plug, dark)
ring_step("PortStep1", PR + 0.6, 2.1, H - 0.06, 0.06 + T, dark, 48)
ring_step("PortStep2", PR + 0.3, PR + 0.6, H + 0.06, 0.08, dark, 48)
ring_step("PortStep3", PR + 0.05, PR + 0.3, H + 0.14, 0.08, dark, 48)
ring_step("PortRing", PR, PR + 0.05, H + 0.2, 0.02, sz.lib("SZ_AccentEmit4"), 48)
ring_step("PortLens", 0.0, PR, H + 0.24, 0.02, sz.lib("SZ_GlassObservation"), 48)

# ─── 入口の扉と部屋番号 ─────────────────────────────────────────────────
boxes("EntranceDoor", [((2.0, 0.02, 3.0), (0, 0.01, 1.5))], sz.lib("SZ_PaintLightGrey"), bevel=0.003)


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


wall_text("RoomNumber", "04", 0.35, (-1.7, 0.0009, 2.2), sz.lib("SZ_PaintLightGrey"))

# ─── ソケット（仕様どおり）────────────────────────────────────────────────
# 光は向いている方向へ出るので、下向き（-Z）にする。仕様の (−0.978, 0, 0.208) は上向きで、床が照らされなかった
sz.socket("Sun", (6.5, CY, 0.55), facing=(-0.978, 0, -0.208))
sz.component("Sock_Sun", "Light", values={"type": "Directional", "intensity": 1.6, "shadows": "Soft", "color": "#FFF6EA"})
# WanageFloor は原点が床の上面なので、ソケットは高さ 0（板は 0.05m 下がった所にはまり、上面が部屋の床とそろう）
sz.socket("WanageFloor", (0, CY, 0), facing=(0, 1, 0), prefab="WanageFloor")
sz.socket("Pole0", (0, CY, 0), facing=(0, 1, 0), prefab="RingPole")
sz.socket("Pole1", (-1.5, 7.0, 0), facing=(0, 1, 0), prefab="RingPole")
sz.socket("Pole2", (1.8, 4.8, 0), facing=(0, 1, 0), prefab="RingPole")
sz.socket("TopCameraMount", (0, CY, 7.6), facing=(0, 0, -1), up=(0, 1, 0))
sz.socket("Observer", (-5.0, 11.0, H), facing=(0, 1, 0), prefab="ObserverUnit")
sz.socket("Probe", (0, CY, H / 2), facing=(0, 1, 0))
sz.component("Sock_Probe", "ReflectionProbe", values={
    "mode": "Baked", "boxProjection": True, "size": f"{W},{H},{D}", "importance": 1})

# ─── 当たり判定 ─────────────────────────────────────────────────────────
bm = bmesh.new()
add_box(bm, (W + 2 * T, D + 2 * T, T), (0, D / 2, -T / 2))
sz.collider(sz.new_mesh("Floor", bm), shape="box")

# ─── ゲームの Controller ────────────────────────────────────────────────
sz.component(None, "WanageController", refs={"poles": "Pole0,Pole1,Pole2", "ringPrefab": "prefab:TestRing",
                                             "throwOrigin": "Sock_ThrowOrigin", "directionalLight": "Sock_Sun"})

sz.preview_camera("eye", (0, 0.6, 1.6), (0, 12.0, 1.0), 24.0)
sz.finish(tri_budget=8000, render_samples=48)
