# F00 SenseZeroFacility：ソケット、Unity のライト、反射プローブ、プレビュー用の Blender ライト
# Unity のライトはソケット＋ sz.component("Sock_...", "Light")。値は Unity の Light のプロパティ名。
# プレビューで同じ照明の様子を確かめるため、同じ位置に Blender のライトも置く（SZ_Preview にだけ入り、書き出さない）。
import math
import bpy
from mathutils import Vector
import sz_pipeline as sz
from facility import layout as L

DOWN = (0, 0, -1)


def _preview_light(name, kind, loc, power, size=(1.0, 1.0), spot_deg=None, color=(1, 1, 1)):
    ld = bpy.data.lights.new(name, kind)
    ld.energy = power
    ld.color = color
    if kind == "AREA":
        ld.shape = "RECTANGLE"
        ld.size, ld.size_y = size
    if kind == "SPOT":
        ld.spot_size = math.radians(spot_deg)
        ld.spot_blend = 0.4
        ld.shadow_soft_size = 0.2
    ob = bpy.data.objects.new(name, ld)
    ob.location = loc
    ob.rotation_euler = (0, 0, 0)          # ライトは −Z（真下）を向く
    bpy.data.collections["SZ_Preview"].objects.link(ob)
    return ob


def _area(name, loc, up, size_xy, intensity, color, preview_w, soft=False):
    sz.socket(name, loc, facing=DOWN, up=up)
    vals = {"type": "Rectangle", "lightmapBakeType": "Baked", "areaSize": f"{size_xy[0]},{size_xy[1]}",
            "intensity": intensity, "color": color}
    if soft:
        vals["shadows"] = "Soft"
    sz.component("Sock_" + name, "Light", values=vals)
    # Blender の面光源は、ローカル X が size。up が X 軸になるよう、Z まわりに回す
    ob = _preview_light("PV_" + name, "AREA", loc, preview_w, size=size_xy)
    rx = Vector(up).cross(Vector(DOWN))      # Unity の右手方向（= Blender の面光源の X）
    ob.rotation_euler = (0, 0, math.atan2(rx.y, rx.x))


def _spot(name, loc, angle, rng, intensity, preview_w):
    sz.socket(name, loc, facing=DOWN, up=(0, 1, 0))
    sz.component("Sock_" + name, "Light", values={
        "type": "Spot", "lightmapBakeType": "Baked", "spotAngle": angle, "range": rng,
        "intensity": intensity, "color": "#FFFFFF", "shadows": "Soft"})
    _preview_light("PV_" + name, "SPOT", loc, preview_w, spot_deg=angle)


def _probe(name, loc, size):
    sz.socket(name, loc, facing=(0, 1, 0))
    sz.component("Sock_" + name, "ReflectionProbe", values={
        "mode": "Baked", "boxProjection": True, "size": f"{size[0]:.2f},{size[1]:.2f},{size[2]:.2f}", "importance": 1})


def build(sections):
    sz.socket("PlayerSpawn", (0, -17, 0), facing=(0, 1, 0))

    if "arrival" in sections:
        k = 0
        for x in (-2.0, 2.0):
            for y in (-14.0, -18.0):
                _area(f"ArrivalPanel{k}", (x, y, L.ARR_H - 0.01), (0, 1, 0), (1.1, 1.1), 2.5, "#EEF3F7", 80, soft=True)
                k += 1
        _probe("ProbeArrival", (0, -16, 2), (8, 4, 8))
        # 通路のプローブ（ゲートの白い映り込み用）
        _probe("ProbePassage", (0, -10, 2), (3.4, 4, 4))

    if "wings" in sections:
        for i, phi in enumerate(L.WING_ANGLES):
            for j, v in enumerate(L.LAMP_V):
                _area(f"WingLamp_{i}_{j}", tuple(L.P(phi, 0, v, L.WING_H - 0.012)), tuple(L.r(phi)),
                      (1.15, 0.1), 3.0, "#F4F6F8", 22)
            # 廊下の中間（半径 13.1、高さ 1.5）の、廊下を囲むワールド軸の外接箱
            dv, rv = L.d(phi), L.r(phi)
            sx = abs(dv.x) * 9.8 + abs(rv.x) * 2.0
            sy = abs(dv.y) * 9.8 + abs(rv.y) * 2.0
            _probe(f"ProbeWing_{i}", tuple(L.P(phi, 0, 13.1, 1.5)), (sx, 3.0, sy))

    if "ring" in sections:
        _spot("Skylight", (0, 0, 9.8), 40, 14, 8, 2600)
        for k in range(15):
            a = k * 24.0 + 12.0
            _spot(f"Downlight{k}", tuple(L.polar(7.25, a, L.DECK_Z0 - 0.01)), 70, 6, 1.2, 60)

    if "atrium" in sections:
        _probe("ProbeAtrium", (0, 0, 4.5), (16.4, 10.5, 16.4))
