# C02 ダルマ用の床マーカー（DarumaFieldMarkers）
# 設計メモ
#   参考：検査施設・工場の床のラインテープ、床埋め込みのステンレスの銘板、計測エリアのポール
#   部品表（単位 m、原点はスタート位置の床、距離は +Y 方向）
#     StartPad      φ0.8 の床埋め込みプレート（暗灰の樹脂 SZ_FloorResinDark）＋ステンレスの縁。中央に白い "START"
#                   被験者はこの上に立ってスタートする（部屋の Sock_PlayerStart と同じ位置）
#     StartLine     プレートの前の縁に接する 6m × 0.08m × 1mm のラインテープ（SZ_PaintWhite、両端を丸める）
#     DistanceMarker_05/_10/_15  右側（X=+2.0）の床に、0.4 × 0.15m のステンレス銘板と暗灰の数字
#     LanePost ×4   左右 2.5m、前後 0m / 20m。φ0.05 × 0.9m（SZ_SteelBrushed）、上端に SZ_Accent1 の帯 1.5cm、足元に座金
#   すべて床の上 0〜1.2mm に収め、浮いて見えないようにする。sz.static_environment()
#   三角形予算 2,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Vector

ASSET = "DarumaFieldMarkers"
sz.begin(ASSET, category="Daruma", target_scene="Game_Daruma", purpose="ダルマのスタートラインと距離表示")
sz.static_environment()


def disc(name, r, z0, z1, seg=40, cap=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    bmesh.ops.translate(bm, vec=(0, 0, (z0 + z1) / 2), verts=bm.verts)
    return sz.new_mesh(name, bm)


def rounded_strip(name, length, width, h, center):
    """両端が半円のラインテープ。"""
    bm = bmesh.new()
    r = width / 2
    pts = []
    for i in range(9):                                   # 右端の半円
        a = -math.pi / 2 + math.pi * i / 8
        pts.append((length / 2 - r + r * math.cos(a), r * math.sin(a)))
    for i in range(9):                                   # 左端の半円
        a = math.pi / 2 + math.pi * i / 8
        pts.append((-length / 2 + r + r * math.cos(a), r * math.sin(a)))
    bot = [bm.verts.new((center[0] + x, center[1] + y, 0.0)) for x, y in pts]
    top = [bm.verts.new((center[0] + x, center[1] + y, h)) for x, y in pts]
    bm.faces.new(top)
    bm.faces.new(list(reversed(bot)))
    n = len(pts)
    for i in range(n):
        bm.faces.new((bot[i], bot[(i + 1) % n], top[(i + 1) % n], top[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return sz.new_mesh(name, bm)


def flat_text(name, text, size, center, mat, h=0.0006):
    """床に貼った薄い文字（+Y を向いて立つ人から読める向き）。"""
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = h / 2
    cu.space_character = 1.1
    cu.resolution_u = 3          # 既定の 12 だと文字だけで 1,000 三角形近くになる
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.translate(bm, vec=center, verts=bm.verts)
    o = sz.new_mesh(name, bm)
    sz.assign(o, mat)
    return o


# ─── スタートのプレートとライン ─────────────────────────────────────────
pad = disc("StartPad", 0.385, 0.0, 0.0008, seg=32)
sz.assign(pad, sz.lib("SZ_FloorResinDark"))
# 縁は、内外 2 つの円の間のリング面と外周の側面で作る
bm = bmesh.new()
outer = [bm.verts.new((0.40 * math.cos(2 * math.pi * i / 48), 0.40 * math.sin(2 * math.pi * i / 48), 0.0010)) for i in range(48)]
inner = [bm.verts.new((0.385 * math.cos(2 * math.pi * i / 48), 0.385 * math.sin(2 * math.pi * i / 48), 0.0010)) for i in range(48)]
for i in range(48):
    bm.faces.new((inner[i], outer[i], outer[(i + 1) % 48], inner[(i + 1) % 48]))
outer_b = [bm.verts.new((v.co.x, v.co.y, 0.0)) for v in outer]
for i in range(48):
    bm.faces.new((outer_b[i], outer_b[(i + 1) % 48], outer[(i + 1) % 48], outer[i]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
rim = sz.new_mesh("StartPadRim", bm)
sz.smooth(rim, angle_deg=40, weighted=False)
sz.assign(rim, sz.lib("SZ_SteelBrushed"))
flat_text("StartText", "START", 0.11, (0, 0, 0.0011), sz.lib("SZ_PaintWhite"))
line = rounded_strip("StartLine", 6.0, 0.08, 0.001, (0, 0.44, 0))
sz.assign(line, sz.lib("SZ_PaintWhite"))

# ─── 距離の銘板 ─────────────────────────────────────────────────────────
for d in (5, 10, 15):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.40, 0.15, 0.0012), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(2.0, 0.44 + d, 0.0006), verts=bm.verts)
    plate = sz.new_mesh(f"DistanceMarker_{d:02d}", bm)
    sz.bevel(plate, width=0.0004, segments=1)
    sz.assign(plate, sz.lib("SZ_SteelBrushed"))
    flat_text(f"DistanceText_{d:02d}", f"{d:02d}", 0.09, (2.0, 0.44 + d, 0.0013), sz.lib("SZ_PaintDarkGrey"))

# ─── ポール ─────────────────────────────────────────────────────────────
for i, (x, y) in enumerate([(-2.5, 0.44), (2.5, 0.44), (-2.5, 20.44), (2.5, 20.44)]):
    post = disc(f"LanePost{i}", 0.025, 0.004, 0.885, seg=16)
    post.data.transform(__import__("mathutils").Matrix.Translation((x, y, 0)))
    sz.smooth(post, angle_deg=40, weighted=False)
    sz.assign(post, sz.lib("SZ_SteelBrushed"))
    band = disc(f"LanePostBand{i}", 0.0255, 0.885, 0.900, seg=12)
    band.data.transform(__import__("mathutils").Matrix.Translation((x, y, 0)))
    sz.smooth(band, angle_deg=40, weighted=False)
    sz.assign(band, sz.lib("SZ_Accent1"))
    foot = disc(f"LanePostFoot{i}", 0.06, 0.0, 0.004, seg=12)
    foot.data.transform(__import__("mathutils").Matrix.Translation((x, y, 0)))
    sz.assign(foot, sz.lib("SZ_SteelBrushed"))

sz.preview_camera("eye", (0, -0.3, 1.6), (0, 8.0, 0.0), 24.0)
sz.preview_camera("pad", (0.6, -1.0, 1.1), (0, 0.1, 0.0), 35.0)
sz.finish(tri_budget=2000, render_samples=64)
