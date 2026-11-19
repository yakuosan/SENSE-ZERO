# F00 SenseZeroFacility：観測回廊と天井（Ring_*）
import math
import bmesh
from mathutils import Matrix
import sz_pipeline as sz
from facility import layout as L
from facility import kit as K


def window_openings():
    return [(phi, L.WIN_HW, L.WIN_Z0, L.WIN_Z1) for phi in L.WING_ANGLES]


def build():
    white = sz.lib("SZ_PaintWhite")
    lgrey = sz.lib("SZ_PaintLightGrey")
    dgrey = sz.lib("SZ_PaintDarkGrey")
    steel = sz.lib("SZ_SteelBrushed")
    glass = sz.lib("SZ_GlassObservation")

    # ─── 上階の壁（観測窓の開口部つき）─────────────────────────────────────
    ub = K.geo("Ring_UpperWall", white, smooth=30, merge=True)
    K.ring_wall(ub, L.R_IN, L.R_OUT, L.H1, L.H2, window_openings())
    jw = K.geo("Ring_WallJoints", K.mat("Joint"))
    skip = [(phi, math.degrees(math.asin((L.WIN_HW + 0.12) / L.R_IN))) for phi in L.WING_ANGLES]
    K.ring_joints(jw, L.R_IN, L.DECK_Z1, L.H2, 15.0, skip=skip, offset_deg=7.5)

    # ─── 張り出した床（デッキ）と裏面の目地・ダウンライト ───────────────────
    db = K.geo("Ring_Deck", white, smooth=30)
    K.lathe(db, [(L.DECK_R0, L.DECK_Z0), (L.R_IN + 0.05, L.DECK_Z0), (L.R_IN + 0.05, L.DECK_Z1),
                 (L.DECK_R0, L.DECK_Z1), (L.DECK_R0, L.DECK_Z0)], 144)
    dj = K.geo("Ring_DeckJoints", K.mat("Joint"))
    K.ring_wall(dj, 7.248, 7.252, L.DECK_Z0 - 0.0006, L.DECK_Z0 + 0.001, seg=96, faces="bot")
    for k in range(24):
        a = k * 15.0
        K.box(dj, (-0.0015, L.DECK_R0 + 0.02, L.DECK_Z0 - 0.0006), (0.0015, L.R_IN, L.DECK_Z0 + 0.001), K.W(a))
    # 鼻先の見切り（明灰）
    K.ring_wall(K.geo("Ring_DeckEdge", lgrey, smooth=30, merge=True), L.DECK_R0 - 0.012, L.DECK_R0 + 0.001,
                L.DECK_Z0 - 0.002, L.DECK_Z1 + 0.002, seg=120, faces="in,bot,top")
    dl = K.geo("Ring_Downlights", sz.lib("SZ_EmitWhite"))
    dr = K.geo("Ring_DownlightRims", steel, smooth=40)
    for k in range(15):
        a = k * 24.0 + 12.0
        c = L.polar(7.25, a)
        K.cyl(dl, 0.075, L.DECK_Z0 - 0.0035, L.DECK_Z0 - 0.002, seg=16, cx=c.x, cy=c.y)
        K.lathe(dr, [(0.075, L.DECK_Z0 + 0.001), (0.075, L.DECK_Z0 - 0.004), (0.092, L.DECK_Z0 - 0.004),
                     (0.092, L.DECK_Z0 + 0.001), (0.075, L.DECK_Z0 + 0.001)], 16, M=K.T(c.x, c.y, 0))

    # ─── デッキの手すり（支柱 2m 間隔、笠木、下の横桟、黒いスモークのパネル）────
    RR = L.DECK_R0 + 0.06
    rb = K.geo("Ring_Railing", steel, smooth=40, merge=True)
    n = int(round(2 * math.pi * RR / 2.0))
    for k in range(n):
        a = 360.0 * k / n
        K.box(rb, (-0.02, RR - 0.02, L.DECK_Z1), (0.02, RR + 0.02, L.DECK_Z1 + 1.06), K.W(a))
    K.ring_wall(rb, RR - 0.03, RR + 0.03, L.DECK_Z1 + 1.06, L.DECK_Z1 + 1.10, seg=96, faces="in,out,bot,top")
    K.ring_wall(rb, RR - 0.012, RR + 0.012, L.DECK_Z1 + 0.10, L.DECK_Z1 + 0.13, seg=96, faces="in,out,bot,top")
    gp = K.geo("Ring_RailGlass", glass, smooth=30, merge=True)
    K.ring_wall(gp, RR - 0.005, RR + 0.005, L.DECK_Z1 + 0.13, L.DECK_Z1 + 1.03, seg=96, faces="in,out")

    # ─── 観測窓（各廊下の真上）と、その上の観測ユニット ──────────────────────
    wf = K.geo("Ring_ObsWindowFrames", dgrey, smooth=30)
    wg = K.geo("Ring_ObsWindows", glass)
    wv = K.geo("Ring_ObsWindowVoid", sz.lib("SZ_Void"))
    for phi in L.WING_ANGLES:
        M = K.W(phi)
        hu, z0, z1 = L.WIN_HW, L.WIN_Z0, L.WIN_Z1
        ve = L.arc_v(L.R_IN, hu)
        K.box(wg, (-hu, 8.04, z0), (hu, 8.05, z1), M)
        K.box(wv, (-hu - 0.1, L.R_OUT + 0.03, z0 - 0.1), (hu + 0.1, L.R_OUT + 0.05, z1 + 0.1), M)
        f = 0.1
        for s in (-1, 1):
            u0, u1 = sorted((s * hu, s * (hu + f)))
            K.box(wf, (u0, ve - 0.05, z0 - f), (u1, 8.05, z1 + f), M)
        K.box(wf, (-hu - f, ve - 0.05, z1), (hu + f, 8.05, z1 + f), M)
        K.box(wf, (-hu - f, ve - 0.05, z0 - f), (hu + f, 8.05, z0), M)
        # 窓の小口（壁の厚みの中）も暗灰で包む
        for s in (-1, 1):
            u0, u1 = sorted((s * (hu - 0.01), s * hu))
            K.box(wf, (u0, 8.05, z0), (u1, L.R_OUT + 0.03, z1), M)
        K.box(wf, (-hu, 8.05, z1 - 0.01), (hu, L.R_OUT + 0.03, z1), M)
        K.box(wf, (-hu, 8.05, z0), (hu, L.R_OUT + 0.03, z0 + 0.01), M)
        # 壁付けのブラケットに吊った観測ユニット（窓の上、高さ 6.8m。正面はアトリウムの中心）
        Mo = M @ K.T(0.0, L.R_IN - 0.36, 6.95) @ Matrix.Rotation(math.pi, 4, "Z")
        K.observer(Mo, pipe=0.05, bracket=0.36)

    # ─── ドーム・リブ・天窓・光の柱 ─────────────────────────────────────────
    prof = []
    N = 9
    for k in range(N + 1):
        rr = L.SKY_R + 0.2 + (L.R_OUT - L.SKY_R - 0.2) * k / N
        prof.append((rr, L.dome_z(min(rr, L.R_IN))))
    outer = [(L.R_OUT, prof[-1][1] + 0.2), (prof[0][0], prof[0][1] + 0.2)]     # 外面は見えないので 2 点
    dome = K.geo("Ring_Dome", white, smooth=30)
    K.lathe(dome, prof + outer + [prof[0]], 96)
    ribs = K.geo("Ring_DomeRibs", lgrey, smooth=30)
    for k in range(12):
        a = 30.0 * k + 15.0
        M = K.W(a)
        rs = [L.SKY_R + 0.2 + (L.R_IN - L.SKY_R - 0.2) * j / 7 for j in range(8)]
        vb = []
        for rr in rs:
            z = L.dome_z(rr)
            vb.append([ribs.verts.new((u, rr, zz)) for u, zz in ((-0.04, z + 0.01), (0.04, z + 0.01),
                                                               (0.04, z - 0.09), (-0.04, z - 0.09))])
        for j in range(len(rs) - 1):
            a0, a1 = vb[j], vb[j + 1]
            for q in range(4):
                p = (q + 1) % 4
                ribs.faces.new((a0[q], a0[p], a1[p], a1[q]))
        ribs.faces.new(vb[0])
        ribs.faces.new(list(reversed(vb[-1])))
        bmesh.ops.transform(ribs, verts=[v for ring in vb for v in ring], matrix=M)
    for rr in (3.5, 6.0):
        z = L.dome_z(rr)
        K.lathe(ribs, [(rr - 0.04, z + 0.01), (rr - 0.04, z - 0.09), (rr + 0.04, z - 0.09),
                       (rr + 0.04, z + 0.01), (rr - 0.04, z + 0.01)], 72)
    zs = L.dome_z(L.SKY_R + 0.2)
    sf = K.geo("Ring_SkylightFrame", lgrey, smooth=30)
    K.lathe(sf, [(L.SKY_R, zs + 0.15), (L.SKY_R + 0.22, zs - 0.02), (L.SKY_R + 0.26, zs - 0.02),
                 (L.SKY_R + 0.26, zs + 0.25), (L.SKY_R, zs + 0.25), (L.SKY_R, zs + 0.15)], 96)
    sk = K.geo("Ring_Skylight", sz.lib("SZ_EmitWhite"))
    K.cyl(sk, L.SKY_R + 0.01, zs + 0.15, zs + 0.17, seg=64)
    sh = K.geo("Ring_LightShaft", K.mat("Shaft"))
    seg = 48
    lo = [sh.verts.new(tuple(L.polar(L.SKY_R, 360.0 * k / seg, 0.1))) for k in range(seg)]
    hi = [sh.verts.new(tuple(L.polar(L.SKY_R, 360.0 * k / seg, L.H2))) for k in range(seg)]
    for k in range(seg):
        j = (k + 1) % seg
        sh.faces.new((lo[k], lo[j], hi[j], hi[k]))
