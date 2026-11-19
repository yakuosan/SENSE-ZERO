# E04 卓球の球と残像（TestBall / TestBallGhost）
# 設計メモ
#   TestBall       直径 40mm の白い ABS 樹脂の球（SZ_PlasticWhite）。赤道の接合線は、細い暗灰の帯で表す（ごく薄い）。
#                  Col_Ball（sphere, tag Ball）、Rigidbody（mass 2.7g、ContinuousDynamic、Interpolate）
#   TestBallGhost  同じ形の半透明の紫（ゲーム 3 の固有色 #8A5CF5）。コマ送りの間に、直前の位置に残る残像。当たり判定なし。
#   原点はどちらも球の中心。三角形予算 各 300。
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)

R = 0.02


def sphere(name, subdiv=2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv + 1, radius=R)   # 3.6 の subdivisions=3 で 320 三角形 → 2 で 80 なので 1 段上げる
    o = sz.new_mesh(name, bm)
    sz.smooth(o, angle_deg=80, weighted=False)
    return o


# ─── TestBall ───────────────────────────────────────────────────────────
sz.begin("TestBall", category="Takkyu", target_scene="Game_Takkyu", purpose="卓球の球（物理演算）")
ball = sphere("Ball", 1)
sz.assign(ball, sz.lib("SZ_PlasticWhite"))
bm = bmesh.new()
res = bmesh.ops.create_cone(bm, cap_ends=False, segments=24, radius1=R * 1.002, radius2=R * 1.002, depth=0.0006)
seam = sz.new_mesh("Seam", bm)
sz.smooth(seam, angle_deg=80, weighted=False)
sz.assign(seam, sz.material("U_TestBall_Seam", base="#B8BAB8", roughness=0.5))
bm = bmesh.new()
bmesh.ops.create_icosphere(bm, subdivisions=1, radius=R)
sz.collider(sz.new_mesh("Ball", bm), shape="sphere", tag="Ball")
sz.component(None, "Rigidbody", values={"mass": 0.0027, "drag": 0.1, "collisionDetectionMode": "ContinuousDynamic",
                                        "interpolation": "Interpolate"})
sz.finish(tri_budget=300, render_samples=64)

# ─── TestBallGhost ──────────────────────────────────────────────────────
sz.begin("TestBallGhost", category="Takkyu", target_scene="Game_Takkyu", purpose="卓球の球の残像")
ghost = sphere("Ghost", 1)
sz.assign(ghost, sz.material("U_TestBallGhost_Body", base="#8A5CF5", emission="#8A5CF5", intensity=1.5,
                             surface="transparent", alpha=0.4))
sz.finish(tri_budget=300, render_samples=64)
