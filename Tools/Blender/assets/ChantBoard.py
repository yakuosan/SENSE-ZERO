# C03 唱え声のランプ（ChantBoard）— ダルマ（聴覚）の検査（Docs/GameplayRedesign.md §1）
# 設計メモ
#   音の無い検査室で、鬼の「だるまさんがころんだ」を、音の代わりに光で唱える装置。
#   参考：駅の発車標の点灯列、放送局の ON AIR 表示、試験場のカウントダウン灯。
#   原点は板の背面の中心（壁に付く面）。正面は +Y（被験者の側）。部屋の奥の壁の Sock_ChantBoard（−Y 向き）に付く。
#   部品表（単位 m）
#     Panel        6.0 × 1.0 × 0.06m の暗灰の板（SZ_PaintDarkGrey）。縁を 6mm 面取り
#     Frame        板の外周の明灰の細い枠（見付け 2cm、SZ_PaintLightGrey）
#     ChantLamp_0〜9  φ0.32 の円形のランプ（SZ_EmitOff）。ChantBoard が、唱え声に合わせて 1 つずつ固有色 #F0A030 で灯す
#     LampRims     ランプのステンレスの縁（内径 0.32、外径 0.38、出 1.5cm）
#     Kana         ランプの下に「だ る ま さ ん が こ ろ ん だ」（明灰、文字の大きさ 0.3m。22m 先から読める大きさ）
#   動かない装置だが、部屋のライトマップを焼き直さずに追加できるよう、static_environment にはしない（ライトプローブで照らす）。
#   三角形予算 4,000（かな 10 文字の形が複雑なため）
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix

ASSET = "ChantBoard"
sz.begin(ASSET, category="Daruma", target_scene="Game_Daruma", purpose="ダルマの唱え声のランプ（音の代わりに光で唱える）")

W, H, D = 6.0, 1.0, 0.06
N = 10
PITCH = 0.56
LAMP_R, RIM_R = 0.16, 0.19
LAMP_Z = 0.13
KANA = ["だ", "る", "ま", "さ", "ん", "が", "こ", "ろ", "ん", "だ"]
FONT = "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Assets/Fonts/NotoSansJP/NotoSansJP-Regular.ttf"


def box(bm, mn, mx):
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=[mx[i] - mn[i] for i in range(3)], verts=r["verts"])
    bmesh.ops.translate(bm, vec=[(mx[i] + mn[i]) / 2 for i in range(3)], verts=r["verts"])


# ─── 板と枠 ─────────────────────────────────────────────────────────────
bm = bmesh.new()
box(bm, (-W / 2, 0.0, -H / 2), (W / 2, D, H / 2))
panel = sz.new_mesh("Panel", bm)
sz.bevel(panel, width=0.006, segments=2, angle_deg=40)
sz.smooth(panel, angle_deg=40)
sz.assign(panel, sz.lib("SZ_PaintDarkGrey"))

bm = bmesh.new()
f, t = 0.02, 0.008
for mn, mx in (((-W / 2, D, H / 2 - f), (W / 2, D + t, H / 2)), ((-W / 2, D, -H / 2), (W / 2, D + t, -H / 2 + f)),
               ((-W / 2, D, -H / 2), (-W / 2 + f, D + t, H / 2)), ((W / 2 - f, D, -H / 2), (W / 2, D + t, H / 2))):
    box(bm, mn, mx)
frame = sz.new_mesh("Frame", bm)
sz.assign(frame, sz.lib("SZ_PaintLightGrey"))

# ─── ランプ 10 個と縁 ───────────────────────────────────────────────────
rot_y = Matrix.Rotation(math.pi / 2, 4, "X")     # 円柱の軸（Z）を、正面の向き（Y）へ
rims = bmesh.new()
for k in range(N):
    x = PITCH * (N - 1) / 2 - PITCH * k        # 正面から見て左から順（正面の右手は −X）
    bm = bmesh.new()
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=32, radius1=LAMP_R, radius2=LAMP_R, depth=0.01)
    bmesh.ops.transform(bm, verts=r["verts"], matrix=Matrix.Translation((x, D + 0.009, LAMP_Z)) @ rot_y)
    lamp = sz.new_mesh(f"ChantLamp_{k}", bm)
    sz.smooth(lamp, angle_deg=40, weighted=False)
    sz.assign(lamp, sz.lib("SZ_EmitOff"))
    # 縁：内径 LAMP_R・外径 RIM_R の輪（出 1.5cm）
    seg = 20
    ring = []
    for j in range(seg):
        a = 2 * math.pi * j / seg
        ring.append([rims.verts.new((x + rr * math.cos(a), D + yy, LAMP_Z + rr * math.sin(a)))
                     for rr, yy in ((LAMP_R, 0.015), (RIM_R, 0.015), (RIM_R, 0.0))])
    for j in range(seg):
        a, b = ring[j], ring[(j + 1) % seg]
        rims.faces.new((a[0], a[1], b[1], b[0]))     # 正面
        rims.faces.new((a[1], a[2], b[2], b[1]))     # 外側（見えない裏と内側の面は作らない）
rim_o = sz.new_mesh("LampRims", rims)
sz.smooth(rim_o, angle_deg=40, weighted=False)
sz.assign(rim_o, sz.lib("SZ_SteelBrushed"))

# ─── かな（だ る ま さ ん が こ ろ ん だ）──────────────────────────────────
font = bpy.data.fonts.load(FONT)
kana_bm = bmesh.new()
for k, ch in enumerate(KANA):
    x = PITCH * (N - 1) / 2 - PITCH * k
    cu = bpy.data.curves.new(f"_kana{k}", "FONT")
    cu.body = ch
    cu.font = font
    cu.size = 0.3
    cu.extrude = 0.0          # 厚みを付けない（正面の面だけ。かな 10 文字の三角形を減らす）
    cu.resolution_u = 1
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    ob = bpy.data.objects.new(f"_kana{k}", cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    tb = bmesh.new()
    tb.from_mesh(me)
    bmesh.ops.remove_doubles(tb, verts=tb.verts, dist=1e-6)
    # 文字の面（XY）を、正面（+Y）を向く板の面へ。正面から見た右（文字の +X）は −X、上（文字の +Y）は +Z、
    # 文字の表（+Z）は +Y（回転だけで、鏡像にしない）
    bmesh.ops.transform(tb, verts=tb.verts, matrix=Matrix(((-1, 0, 0, x), (0, 0, 1, D + 0.004), (0, 1, 0, -0.27), (0, 0, 0, 1))))
    tme = bpy.data.meshes.new("_kme")
    tb.to_mesh(tme)
    kana_bm.from_mesh(tme)
    tb.free()
kana = sz.new_mesh("Kana", kana_bm)
sz.assign(kana, sz.lib("SZ_PaintLightGrey"))

# ─── Unity 連携 ─────────────────────────────────────────────────────────
sz.component(None, "ChantBoard", refs={"lamps": ",".join(f"ChantLamp_{k}" for k in range(N))})

sz.preview_camera("front", (0.0, 9.0, 0.3), (0.0, 0.0, 0.0), 35.0)
sz.preview_camera("far", (0.0, 22.0, -2.0), (0.0, 0.0, 0.0), 35.0)
sz.finish(tri_budget=4000, render_samples=48)
