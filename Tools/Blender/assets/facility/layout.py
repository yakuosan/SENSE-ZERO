# F00 SenseZeroFacility：寸法の定数と座標の変換
# 座標は Blender（単位 m、上 +Z）。原点は中央アトリウムの床の中心。
# 方位 φ（度）は +Y から時計回り。方向 d(φ) = (sin φ, cos φ, 0)、右手 r(φ) = (cos φ, −sin φ, 0)。
# 廊下や到着棟の部品は、局所座標 (u: 右, v: 奥, z) で作り、frame(φ) の行列でワールドへ移す。
import math
from mathutils import Matrix, Vector

# ─── アトリウム ─────────────────────────────────────────────────────────
R_IN, R_OUT = 8.0, 8.2           # 壁の内面・外面の半径
H1 = 4.5                         # 1 階の天井（観測回廊の床の下面）
H2 = 9.0                         # 上階の壁の上端（ドームの立ち上がり）
DOME_RISE = 1.2
DOME_RS = (R_IN ** 2 + DOME_RISE ** 2) / (2 * DOME_RISE)   # ドームの球の半径
SKY_R = 1.5                      # 天窓の半径
DAIS_R, DAIS_H = 1.5, 0.05

# ─── 検査棟の廊下 ───────────────────────────────────────────────────────
WING_ANGLES = [72.0 * i for i in range(5)]
WING_HW, WING_H = 1.0, 3.0       # 内寸の半幅・高さ
T = 0.2                          # 壁厚
WING_END = 18.0                  # 突き当たり（扉の外面）
DOOR_D = 0.25                    # 扉枠の奥行き
WING_V0 = math.sqrt(R_OUT ** 2 - WING_HW ** 2)   # 廊下の内壁が、アトリウムの外面に出る位置（8.139）
LAMP_V = [9.5, 12.0, 14.5, 17.0]
TRIGGER_V = 16.5

# ─── 到着棟（φ = 180°。局所 u = −X、v = −Y）────────────────────────────
ARR_ANGLE = 180.0
ARR_HW, ARR_H = 1.5, 4.0         # 通路の内寸の半幅・高さ
ARR_V1 = 12.0                    # 通路の終わり（待機室の始まり）
ROOM_V1 = 20.0                   # 待機室の奥の壁
ROOM_HW, ROOM_H = 4.0, 4.0
GATE_V = 10.0

# ─── 観測回廊 ───────────────────────────────────────────────────────────
DECK_R0, DECK_Z0, DECK_Z1 = 6.5, 4.5, 4.8
WIN_HW, WIN_Z0, WIN_Z1 = 1.5, 5.3, 6.5

# ─── 外殻 ───────────────────────────────────────────────────────────────
SHELL_GAP, SHELL_T = 0.05, 0.2


def d(phi):
    a = math.radians(phi)
    return Vector((math.sin(a), math.cos(a), 0.0))


def r(phi):
    a = math.radians(phi)
    return Vector((math.cos(a), -math.sin(a), 0.0))


def frame(phi):
    """局所 (u, v, z) → ワールドの 4×4 行列（回転だけ）。"""
    rv, dv = r(phi), d(phi)
    return Matrix(((rv.x, dv.x, 0, 0), (rv.y, dv.y, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))


def P(phi, u, v, z):
    return d(phi) * v + r(phi) * u + Vector((0, 0, z))


def polar(rad, phi, z=0.0):
    a = math.radians(phi)
    return Vector((rad * math.sin(a), rad * math.cos(a), z))


def dome_z(rad):
    """ドーム内面の高さ（半径 rad の位置）。r = R_IN で H2、中心で H2 + DOME_RISE。"""
    return H2 + math.sqrt(DOME_RS ** 2 - rad ** 2) - math.sqrt(DOME_RS ** 2 - R_IN ** 2)


def arc_v(radius, hw):
    """半径 radius の円と、u = hw の直線が交わる位置の v。"""
    return math.sqrt(max(radius ** 2 - hw ** 2, 0.0))
