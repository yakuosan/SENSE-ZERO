# F02 輪（TestRing）
# 設計メモ
#   外径 0.3m、断面は幅 25 × 高さ 15mm の角丸長方形。円周方向 64 分割。原点はリングの中心。
#   上面（RingTop、SZ_PlasticWhite）と、側面と底面（RingBody、SZ_PaintDarkGrey）をオブジェクトで分ける。
#   上面に 90° 間隔で 4 か所、固有色の刻み（Notches、SZ_Accent4、幅 1cm）。真上から回転の様子が分かる。
#   WanageController が、高さに応じて Unity 側で大きさを変える（平行投影で失われる奥行きの手がかり）。
#   三角形予算 1,200
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)

ASSET = "TestRing"
sz.begin(ASSET, category="Wanage", target_scene="Game_Wanage", purpose="輪投げの輪")

RO = 0.15
W, H = 0.025, 0.015
RI = RO - W
C = 0.004           # 上の角の丸み
SEG = 64


def lathe(profile, steps=SEG):
    bm = bmesh.new()
    verts = [bm.verts.new((r, 0.0, z)) for r, z in profile]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=2 * math.pi, steps=steps, use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    return bm


def outward(bm, center_r):
    """断面の中心（半径 center_r、高さ 0）から外へ向くように面をそろえる。"""
    for f in bm.faces:
        c = f.calc_center_median()
        r = math.hypot(c.x, c.y)
        d = ((r - center_r) * c.x / max(r, 1e-6), (r - center_r) * c.y / max(r, 1e-6), c.z)
        if f.normal.x * d[0] + f.normal.y * d[1] + f.normal.z * d[2] < 0:
            f.normal_flip()
    return bm


RC = (RO + RI) / 2
top_prof = [(RI, H / 2 - C), (RI + C, H / 2), (RO - C, H / 2), (RO, H / 2 - C)]
body_prof = [(RO, H / 2 - C), (RO, -H / 2), (RI, -H / 2), (RI, H / 2 - C)]
top = sz.new_mesh("RingTop", outward(lathe(top_prof), RC))
sz.smooth(top, angle_deg=50, weighted=False)
sz.assign(top, sz.lib("SZ_PlasticWhite"))
body = sz.new_mesh("RingBody", outward(lathe(body_prof), RC))
sz.smooth(body, angle_deg=50, weighted=False)
sz.assign(body, sz.lib("SZ_PaintDarkGrey"))

bm = bmesh.new()
for k in range(4):
    a = math.pi / 2 * k
    ca, sa = math.cos(a), math.sin(a)
    w = 0.005
    pts = [(RI + C, -w), (RO - C, -w), (RO - C, w), (RI + C, w)]
    vs = [bm.verts.new((r * ca - t * sa, r * sa + t * ca, H / 2 + 0.0004)) for r, t in pts]
    bm.faces.new(vs)
notches = sz.new_mesh("Notches", bm)
sz.assign(notches, sz.lib("SZ_Accent4"))

sz.preview_camera("top", (0.001, 0.001, 0.9), (0, 0, 0), 35.0)
sz.finish(tri_budget=1200, render_samples=64)
