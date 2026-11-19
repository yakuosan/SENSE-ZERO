# F00 SenseZeroFacility：到着棟（Arrival_*）
# ワールド座標で直接作る（-Y 方向。通路 Y = −8.2〜−12、待機室 Y = −12〜−20、X = −4〜+4）。
import math
import bmesh
import bpy
from mathutils import Matrix, Vector
import sz_pipeline as sz
from facility import layout as L
from facility import kit as K
from facility import wings

PHW, RH = L.ARR_HW, L.ARR_H
Y1, Y2 = -L.ARR_V1, -L.ROOM_V1          # −12、−20
RX = L.ROOM_HW
TT = L.T
PY0 = -L.arc_v(L.R_OUT, PHW)            # 通路の内壁がアトリウムの外面に出る位置（−8.06）
GY = -L.GATE_V
_HIGH = {}


def build():
    white = sz.lib("SZ_PaintWhite")
    lgrey = sz.lib("SZ_PaintLightGrey")
    dgrey = sz.lib("SZ_PaintDarkGrey")
    steel = sz.lib("SZ_SteelBrushed")
    MA = K.W(L.ARR_ANGLE)

    # ─── 床（通路の手前はアトリウムの外面の円弧に沿う）と 0.5m の目地 ─────────
    fb = K.geo("Arrival_Floor", sz.lib("SZ_FloorResin"), col=["Floor"])
    K.prism(fb, wings.floor_poly(PHW + TT, L.ARR_V1), -0.2, 0.0, MA)
    K.box(fb, (-RX - TT, Y2 - TT, -0.2), (RX + TT, Y1, 0.0))
    jt = K.geo("Arrival_FloorJoints", K.mat("Joint"))
    for k in range(1, 16):
        x = -RX + 0.5 * k
        K.box(jt, (x - 0.0015, Y2, -0.001), (x + 0.0015, Y1, 0.0004))
    for k in range(1, 16):
        y = Y2 + 0.5 * k
        K.box(jt, (-RX, y - 0.0015, -0.001), (RX, y + 0.0015, 0.0004))
    for x in (-1.0, -0.5, 0.5, 1.0):
        K.box(jt, (x - 0.0015, Y1, -0.001), (x + 0.0015, PY0, 0.0004))
    for y in (-8.5, -9.0, -9.5, -10.5, -11.0, -11.5):
        K.box(jt, (-PHW, y - 0.0015, -0.001), (PHW, y + 0.0015, 0.0004))
    # 床の排水口（ステンレスのグレーチング 0.3 × 0.3m、細いスリット 12 本）
    dr = K.geo("Arrival_Drain", steel)
    K.box(dr, (-0.15, -16.15, -0.001), (0.15, -15.85, 0.0015))
    dv = K.geo("Arrival_DrainSlits", sz.lib("SZ_Void"))
    for k in range(12):
        x = -0.132 + k * 0.024
        K.box(dv, (x - 0.004, -16.12, 0.0), (x + 0.004, -15.88, 0.0018))

    # ─── 壁・天井 ───────────────────────────────────────────────────────────
    wb = K.geo("Arrival_Walls", white, col=["Walls"])
    for s in (-1, 1):
        x0, x1 = sorted((s * PHW, s * (PHW + TT)))
        K.box(wb, (x0, Y1 + TT, 0.0), (x1, PY0, RH + TT))                # 通路（待機室の手前の壁と重ねない）
        x0, x1 = sorted((s * RX, s * (RX + TT)))
        K.box(wb, (x0, Y2 - TT, 0.0), (x1, Y1 + TT, RH + TT))           # 待機室の左右
        x0, x1 = sorted((s * PHW, s * (RX + TT)))
        K.box(wb, (x0, Y1, 0.0), (x1, Y1 + TT, RH + TT))                 # 待機室の手前（通路の両側）
    K.box(wb, (-RX - TT, Y2 - TT, 0.0), (RX + TT, Y2, RH + TT))          # 奥の壁
    cb = K.geo("Arrival_Ceiling", white)
    K.prism(cb, wings.floor_poly(PHW + TT, L.ARR_V1), RH, RH + TT, MA)
    K.box(cb, (-RX - TT, Y2 - TT, RH), (RX + TT, Y1, RH + TT))

    # 2m × 3m のパネルの目地、天井の 2m グリッド、巾木
    jw = K.geo("Arrival_WallJoints", K.mat("Joint"))
    for y in (-13.0, -15.0, -17.0, -19.0):
        for s in (-1, 1):
            K.box(jw, (s * RX - 0.0006, y - 0.0015, 0.1), (s * RX + 0.0006, y + 0.0015, RH), )
        K.box(jw, (-RX, y - 0.0015, RH - 0.0006), (RX, y + 0.0015, RH + 0.0006))
    for x in (-3.0, -1.0, 1.0, 3.0):
        K.box(jw, (x - 0.0015, Y2 - 0.0006, 0.1), (x + 0.0015, Y2 + 0.0006, RH))
        K.box(jw, (x - 0.0015, Y2, RH - 0.0006), (x + 0.0015, Y1, RH + 0.0006))
    for y in (-9.0, -11.0):
        for s in (-1, 1):
            K.box(jw, (s * PHW - 0.0006, y - 0.0015, 0.1), (s * PHW + 0.0006, y + 0.0015, RH))
    for s in (-1, 1):
        K.box(jw, (s * RX - 0.0006, Y2, 2.999), (s * RX + 0.0006, Y1, 3.002))
        K.box(jw, (s * PHW - 0.0006, Y1, 2.999), (s * PHW + 0.0006, PY0, 3.002))
    K.box(jw, (-RX, Y2 - 0.0006, 2.999), (RX, Y2 + 0.0006, 3.002))
    bb = K.geo("Arrival_Baseboards", dgrey)
    for s in (-1, 1):
        x0, x1 = sorted((s * (RX - 0.01), s * RX))
        K.box(bb, (x0, Y2, 0.0), (x1, Y1, 0.1))
        x0, x1 = sorted((s * (PHW - 0.01), s * PHW))
        K.box(bb, (x0, Y1, 0.0), (x1, PY0 - 0.1, 0.1))
        x0, x1 = sorted((s * PHW, s * RX))
        K.box(bb, (x0, Y1 - 0.01, 0.0), (x1, Y1, 0.1))
    K.box(bb, (-RX, Y2, 0.0), (-1.03, Y2 + 0.01, 0.1))
    K.box(bb, (1.03, Y2, 0.0), (RX, Y2 + 0.01, 0.1))

    # ─── 天井の埋め込み照明 2 × 2 枚（1.2 × 1.2m）────────────────────────────
    cp = K.geo("Arrival_CeilingPanels", sz.lib("SZ_EmitWhite"))
    cf = K.geo("Arrival_CeilingPanelFrames", white)
    for x in (-2.0, 2.0):
        for y in (-14.0, -18.0):
            K.box(cp, (x - 0.6, y - 0.6, RH - 0.0052), (x + 0.6, y + 0.6, RH - 0.0045))
            for a, b in (((-0.64, -0.64), (0.64, -0.6)), ((-0.64, 0.6), (0.64, 0.64)),
                         ((-0.64, -0.6), (-0.6, 0.6)), ((0.6, -0.6), (0.64, 0.6))):
                K.box(cf, (x + a[0], y + a[1], RH - 0.012), (x + b[0], y + b[1], RH))

    # ─── 左右の壁の間接照明（高さ 2.4m。棚の上に隠した発光帯が、上の壁だけを照らす）─
    ld = K.geo("Arrival_CoveLedges", lgrey)
    cv = K.geo("Arrival_Cove", K.mat("Cove"))
    for s in (-1, 1):
        x0, x1 = sorted((s * (RX - 0.07), s * RX))
        K.box(ld, (x0, Y2 + 0.2, 2.37), (x1, Y1 - 0.2, 2.40))
        x0, x1 = sorted((s * (RX - 0.05), s * (RX - 0.005)))
        K.box(cv, (x0, Y2 + 0.25, 2.40), (x1, Y1 - 0.25, 2.403))
        x0, x1 = sorted((s * (RX - 0.07), s * (RX - 0.064)))
        K.box(ld, (x0, Y2 + 0.2, 2.40), (x1, Y1 - 0.2, 2.43))       # 発光帯を隠す立ち上がり

    # ─── 閉ざされた外扉・インターホン ───────────────────────────────────────
    door = K.geo("Arrival_SealedEntrance", lgrey, smooth=30)
    K.box(door, (-1.0, Y2 - 0.04, 0.0), (1.0, Y2 + 0.02, 2.6))
    sl = K.geo("Arrival_Seal", sz.lib("SZ_RubberBlack"))
    for a, b in (((-1.022, 0.0), (-1.002, 2.622)), ((1.002, 0.0), (1.022, 2.622)), ((-1.022, 2.602), (1.022, 2.622))):
        K.box(sl, (a[0], Y2 - 0.01, a[1]), (b[0], Y2 + 0.008, b[1]))
    lp = K.geo("Arrival_DoorLamp", sz.lib("SZ_EmitOff"))
    K.box(lp, (-0.1, Y2, 2.78), (0.1, Y2 + 0.015, 2.82))
    lph = K.geo("Arrival_DoorLampHousing", dgrey)
    K.box(lph, (-0.115, Y2, 2.765), (0.115, Y2 + 0.012, 2.835))
    csd = K.geo("SealedEntrance", None, collider="box")
    K.box(csd, (-1.0, Y2 - 0.04, 0.0), (1.0, Y2 + 0.02, 2.6))
    ic = K.geo("Arrival_Intercom", steel, smooth=30)
    IX, IZ = -1.66, 1.4
    K.box(ic, (IX - 0.06, Y2, IZ - 0.1), (IX + 0.06, Y2 + 0.012, IZ + 0.1))
    ih = K.geo("Arrival_IntercomHoles", sz.lib("SZ_Void"))
    for a in range(4):
        for b in range(5):
            x = IX - 0.03 + a * 0.02
            z = IZ + 0.01 + b * 0.016
            K.box(ih, (x - 0.002, Y2 + 0.0115, z - 0.002), (x + 0.002, Y2 + 0.0125, z + 0.002))
    iw = K.geo("Arrival_IntercomWindow", sz.lib("SZ_GlassObservation"))
    K.box(iw, (IX - 0.03, Y2 + 0.011, IZ - 0.07), (IX + 0.03, Y2 + 0.0135, IZ - 0.035))

    # ─── 片持ちのベンチと、その上のプレート ─────────────────────────────────
    bm = bmesh.new()
    K.box(bm, (-RX + 0.002, -17.0, 0.41), (-RX + 0.45, -14.0, 0.45))
    seat = sz.new_mesh("Arrival_Bench", bm)
    sz.bevel(seat, width=0.015, segments=4, angle_deg=40)
    sz.smooth(seat, angle_deg=40, weighted=False)
    sz.assign(seat, sz.lib("SZ_PlasticWhite"))
    br = K.geo("Arrival_BenchBrackets", steel, smooth=30)
    for y in (-14.35, -15.5, -16.65):
        K.box(br, (-RX, y - 0.04, 0.22), (-RX + 0.008, y + 0.04, 0.41))           # 壁のプレート
        K.box(br, (-RX, y - 0.012, 0.385), (-RX + 0.40, y + 0.012, 0.41))         # 腕
        v = K.box(br, (0.0, -0.01, -0.012), (0.24, 0.01, 0.012))                  # 斜めの支え（壁から腕の下へ）
        bmesh.ops.rotate(br, verts=v, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(-36), 3, "Y"))
        bmesh.ops.translate(br, vec=(-RX + 0.006, y, 0.25), verts=v)
    cbn = K.geo("Bench", None, collider="box")
    K.box(cbn, (-RX, -17.0, 0.0), (-RX + 0.45, -14.0, 0.45))
    K.plate((-RX + 0.001, -15.5, 1.6), (1, 0, 0), 0.25, 0.08, "SZ-001 ARRIVAL", 0.026)

    # ─── 観測ユニット（待機室の天井の隅。生まれた場所から、前を見上げると目に入る）──
    K.observer(K.T(3.2, -12.8, RH) @ Matrix.Rotation(math.pi, 4, "Z"), pipe=0.15)

    # ─── スキャンゲート（Y = −10、くぐる門）──────────────────────────────────
    scan_gate()

    # ─── 誘導ライン ─────────────────────────────────────────────────────────
    gd = K.geo("Arrival_GuideStrip", K.mat("Guide"))
    K.box(gd, (-0.03, -15.75, 0.0), (0.03, PY0 + 0.1, 0.001))
    K.box(gd, (-0.03, PY0 + 0.1, 0.0), (0.03, -L.R_IN, 0.001))


GI_HW, GI_H = 1.2, 3.0          # ゲートの内寸の半幅・高さ
GM, GD = 0.3, 0.5               # 部材の太さ・奥行き


def _gate_prism(bm):
    """門型の輪郭（X–Z の逆 U 字）を、Y 方向に奥行き GD だけ押し出した1つの立体。"""
    o, i = GI_HW + GM, GI_HW
    pts = [(-o, 0.0), (-i, 0.0), (-i, GI_H), (i, GI_H), (i, 0.0), (o, 0.0), (o, GI_H + GM), (-o, GI_H + GM)]
    M = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # 局所 (x, z, −y) → ワールド
    K.prism(bm, pts, -(GY + GD / 2), -(GY - GD / 2), M)


def scan_gate():
    mat = K.mat("ScanGate")
    lo = K.geo("Arrival_ScanGate", mat, smooth=40, col=["Walls"])
    _gate_prism(lo)
    # ハイポリ：面取りした枠と、左右の柱の内側の縦スリット（5 本ずつ × 前後）
    bm = bmesh.new()
    _gate_prism(bm)
    me = bpy.data.meshes.new("Arrival_ScanGate_high")
    bm.to_mesh(me)
    bm.free()
    hi = bpy.data.objects.new("Arrival_ScanGate_high", me)
    bpy.context.scene.collection.objects.link(hi)
    sz.bevel(hi, width=0.012, segments=3, angle_deg=40)
    cut = bmesh.new()
    for s in (-1, 1):
        for k in range(10):
            y = GY + (-0.20 + 0.035 * k if k < 5 else 0.06 + 0.035 * (k - 5))
            K.boxc(cut, (0.024, 0.008, 1.6), (s * GI_HW, y, 1.45))
    cme = bpy.data.meshes.new("_gcut")
    cut.to_mesh(cme)
    cut.free()
    cobj = bpy.data.objects.new("_gcut", cme)
    bpy.context.scene.collection.objects.link(cobj)
    sz.boolean(hi, cobj)
    sz.smooth(hi, angle_deg=35, weighted=False)
    sz.assign(hi, mat)
    sz.link(hi, high=True)
    _HIGH["gate"] = hi
    # 内側の全周の発光ライン（幅 3cm、奥行きの中央）
    ln = K.geo("Arrival_ScanGateLine", sz.lib("SZ_EmitSignal"))
    K.box(ln, (-GI_HW - 0.0, GY - 0.015, 0.0), (-GI_HW + 0.002, GY + 0.015, GI_H))
    K.box(ln, (GI_HW - 0.002, GY - 0.015, 0.0), (GI_HW, GY + 0.015, GI_H))
    K.box(ln, (-GI_HW, GY - 0.015, GI_H - 0.002), (GI_HW, GY + 0.015, GI_H))
    # 上部の黒いガラスのセンサー窓（手前の面）
    sw = K.geo("Arrival_ScanGateSensor", sz.lib("SZ_GlassObservation"), smooth=30)
    K.box(sw, (-0.5, GY - GD / 2 - 0.004, GI_H + 0.08), (0.5, GY - GD / 2 + 0.002, GI_H + 0.22))


def pair_bakes(objs):
    if "gate" in _HIGH and "Arrival_ScanGate" in objs:
        sz.bake_from(objs["Arrival_ScanGate"], _HIGH.pop("gate"))
