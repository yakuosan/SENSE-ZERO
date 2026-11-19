# F00 施設全体（SenseZeroFacility）：ハブ棟を1つのアセットとして一体生成する
# 設計メモ
#   参考：先端医療研究所のエントランス、クリーンルームの前室、美術館の円形ホール、制御棟の廊下（夜間・無人）
#   区画：到着棟（待機室・スキャンゲート）→ 中央アトリウム（光の柱・端末）→ 検査棟の廊下 5 本（突き当たりに扉）
#         上階は観測回廊（黒い観測窓と観測ユニット）、天井は浅いドームと天窓。全体を外殻で包む。
#   構成：facility/layout.py（寸法・座標）、kit.py（共通の造形）、arrival / atrium / wings / ring / shell / lighting
#   作業中の確認：SZ_SECTIONS="arrival,atrium" で区画を絞り、SZ_UNITY_PROJECT=<scratchpad> で Unity を汚さない。
#   SZ_PREVIEWS="Spawn,Gate" でプレビューのカメラを絞る。
#   名前の扱い（仕様からの変更）：同じ材質の繰り返し部品は1つのオブジェクトにまとめる
#     （例：観測ユニット 11 台 → Observer_Housings / Domes / Lamps / Mounts / Gaskets、扉枠 5 枚 → Wing_DoorFrames）。
#     Unity が参照するもの（Wing_StatusLamp_i、扉のピボットと引き戸、Trg_Corridor_i、Col_*）は個別のまま。
#   三角形予算 70,000
import os
import sys
sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender/assets")
import importlib
import sz_pipeline as sz
importlib.reload(sz)
from facility import layout, kit, arrival, atrium, wings, ring, shell, lighting
for m in (layout, kit, arrival, atrium, wings, ring, shell, lighting):
    importlib.reload(m)

ASSET = "SenseZeroFacility"
ALL = ["arrival", "atrium", "wings", "ring", "shell"]
sections = [s.strip() for s in os.environ.get("SZ_SECTIONS", ",".join(ALL)).split(",") if s.strip()]

sz.begin(ASSET, category="Hub", target_scene="HubScene", purpose="ハブ棟（施設全体）")
sz.static_environment()
kit.reset()

if "arrival" in sections:
    arrival.build()
if "atrium" in sections:
    atrium.build()
if "wings" in sections:
    wings.build()
if "ring" in sections:
    ring.build()
if "shell" in sections:
    shell.build()

objs = kit.flush()
arrival.pair_bakes(objs)
atrium.pair_bakes(objs)
wings.pair_bakes(objs)
if "Observer_Housings" in objs:
    sz.bake_from(objs["Observer_Housings"], objs["Observer_Housings_high"])
lighting.build(sections)

import math
d1, d2 = layout.d(72.0), layout.d(144.0)
cams = [
    ("Spawn", (0, -17, 1.6), (0, -8, 1.6), 24.0),
    ("Gate", (0, -11.5, 1.6), (0, 0, 2.0), 24.0),
    ("AtriumEntry", (0, -7.0, 1.6), (0, 4, 3.0), 18.0),
    ("AtriumCenter", (0, -1.2, 1.6), (0, 18, 1.4), 24.0),
    ("LookUp", (0.6, -0.6, 1.6), (0, 0, 9.5), 16.0),
    ("Wing2", tuple(d2 * 9.0 + layout.Vector((0, 0, 1.6))), tuple(d2 * 18.0 + layout.Vector((0, 0, 1.4))), 24.0),
    ("DoorClose", tuple(d1 * 16.3 + layout.Vector((0, 0, 1.6))), tuple(d1 * 18.0 + layout.Vector((0, 0, 1.4))), 35.0),
    ("Bench", (1.5, -15.5, 1.2), (-3.8, -15.5, 0.6), 35.0),
]
want = [s.strip() for s in os.environ.get("SZ_PREVIEWS", "").split(",") if s.strip()]
for c in cams:
    if not want or c[0] in want:
        sz.preview_camera(*c)

samples = int(os.environ.get("SZ_SAMPLES", "64"))
sz.finish(tri_budget=70000, render_samples=samples)
