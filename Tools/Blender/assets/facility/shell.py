# F00 SenseZeroFacility：外殻（Shell_*）
# 各区画を、0.05m の隙間をあけて厚さ 0.2m で包む（ライトマップの焼き込みで、外の光が漏れないように）。
# 外から見えることはないので、材質は暗灰の1つだけにする。
import sz_pipeline as sz
from facility import layout as L
from facility import kit as K

G, S = L.SHELL_GAP, L.SHELL_T


def build():
    mat = sz.lib("SZ_PaintDarkGrey")
    # アトリウム：円筒（廊下と到着棟の通る穴つき）、床下の円盤、天井の蓋
    zb, zt = -0.2 - G - S, 10.6
    wh = L.WING_HW + L.T + G + S
    ah = L.ARR_HW + L.T + G + S
    ops = [(phi, wh, zb, L.WING_H + L.T + G + S) for phi in L.WING_ANGLES]
    ops.append((L.ARR_ANGLE, ah, zb, L.ARR_H + L.T + G + S))
    a = K.geo("Shell_Atrium", mat)
    r0 = L.R_OUT + G
    K.ring_wall(a, r0, r0 + S, zb, zt, ops, seg=72)
    K.lathe(a, [(0.0, zb), (r0 + S, zb), (r0 + S, zb + S), (0.0, zb + S)], 72)
    K.lathe(a, [(0.0, zt), (r0 + S, zt), (r0 + S, zt + S), (0.0, zt + S)], 72)

    # 廊下：床・天井・左右・突き当たり
    for i, phi in enumerate(L.WING_ANGLES):
        M = K.W(phi)
        w = K.geo(f"Shell_Wing_{i}", mat)
        hw = L.WING_HW + L.T
        v0, v1 = 8.3, L.WING_END + 0.3 + G
        top = L.WING_H + L.T + G
        K.box(w, (-hw - G - S, v0, zb), (hw + G + S, v1 + S, zb + S), M)
        K.box(w, (-hw - G - S, v0, top), (hw + G + S, v1 + S, top + S), M)
        for s in (-1, 1):
            u0, u1 = sorted((s * (hw + G), s * (hw + G + S)))
            K.box(w, (u0, v0, zb), (u1, v1 + S, top + S), M)
        K.box(w, (-hw - G - S, v1, zb), (hw + G + S, v1 + S, top + S), M)

    # 到着棟：通路と待機室
    ar = K.geo("Shell_Arrival", mat)
    MA = K.W(L.ARR_ANGLE)
    hw = L.ARR_HW + L.T
    top = L.ARR_H + L.T + G
    v0, v1 = 8.3, L.ARR_V1 - L.T - G       # 待機室の手前の壁の外まで
    K.box(ar, (-hw - G - S, v0, zb), (hw + G + S, v1, zb + S), MA)
    K.box(ar, (-hw - G - S, v0, top), (hw + G + S, v1, top + S), MA)
    for s in (-1, 1):
        u0, u1 = sorted((s * (hw + G), s * (hw + G + S)))
        K.box(ar, (u0, v0, zb), (u1, v1, top + S), MA)
    X, Y1, Y2 = L.ROOM_HW + L.T + G, -(L.ARR_V1 - L.T - G), -(L.ROOM_V1 + L.T + G)
    K.box(ar, (-X - S, Y2 - S, zb), (X + S, Y1, zb + S))
    K.box(ar, (-X - S, Y2 - S, top), (X + S, Y1, top + S))
    for s in (-1, 1):
        x0, x1 = sorted((s * X, s * (X + S)))
        K.box(ar, (x0, Y2 - S, zb), (x1, Y1, top + S))
        x0, x1 = sorted((s * (hw + G + S), s * (X + S)))
        K.box(ar, (x0, Y1, zb), (x1, Y1 + S, top + S))
    K.box(ar, (-X - S, Y2 - S, zb), (X + S, Y2, top + S))
