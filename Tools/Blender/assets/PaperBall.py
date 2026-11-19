# D02 紙くず（PaperBall）
# 設計メモ
#   参考：コピー用紙（上質紙 64g/m²）を手で丸めたもの。施設の試験用紙（罫線と回答枠の薄いグレー印刷）。
#   形：ランダムな平面の集合で作る。平面の集合 A・B・D それぞれの「最も内側の平面」（min）は凸の多面体で、
#       その max を取ると、凸の折り目（min 由来）と凹の折り目（max 由来）が混ざった、平らな面と
#       まっすぐな折り目だけの形になる（紙の折り目は直線で、面は平ら）。さらに局所的な短い折り目を 60 本重ね、
#       全体を少しつぶして非球形にする。
#       ※3D Voronoi の F1 での変位は、球面で切ると折り目が曲線になり、大理石の模様に見えたのでやめた。
#   ハイポリ：icosphere subdivisions=7（81,920 三角形）→ ローポリ：subdivisions=3（320 三角形）へ、法線と AO を焼く。
#   印刷：面（その形を決めている平面）ごとに、罫線の向き・位置・種類（罫線 / 回答枠 / 余白線）を決め、
#         ハイポリの面の属性に入れて描く。線は面の上でまっすぐ、折り目で向きが変わる（折った紙の印刷と同じ）。
#         BaseColor はハイポリから焼く（sz.baked_material の color_from_high）。
#         ※最初は八面体写像の座標で描いたが、8 つの領域で線の向きが反転し、規則的な菱形の網目に見えた。
#   Unity 連携：Col_Ball（球, tag Ball）、Rigidbody、PaperBall
#   三角形予算 400
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math, random; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Vector

ASSET = "PaperBall"
sz.begin(ASSET, category="Gomibako", target_scene="Game_Gomibako", purpose="ゴミ箱投げで投げる紙くず")

R0 = 0.040
SQUASH = Vector((1.0, 0.93, 0.86))
random.seed(2101)


def rand_dir(rng=random):
    return Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))).normalized()


def plane_set(n, h_lo, h_hi):
    return [(rand_dir(), random.uniform(h_lo, h_hi)) for _ in range(n)]


PLANES_A = plane_set(80, 0.74, 1.00)
PLANES_B = plane_set(80, 0.74, 1.00)
PLANES_D = plane_set(80, 0.74, 1.00)
PLANES_C = plane_set(260, 0.88, 1.02)     # 小さい折り目（外側を少しだけ削る）
ALL_PLANES = PLANES_A + PLANES_B + PLANES_D + PLANES_C


def crease_set(n):
    """局所的な折り目：中心 mc の近く（角度の半径 sig）だけで、大円に沿った細い尾根（a>0）か谷（a<0）を作る。"""
    out = []
    for _ in range(n):
        mc = rand_dir()
        t = rand_dir()
        nrm = (t - mc * t.dot(mc)).normalized()           # 折り目の線は mc を通る大円（nrm ⊥ mc）
        a = random.choice((-1, 1)) * random.uniform(0.18, 0.38)
        out.append((mc, nrm, random.uniform(0.05, 0.11), random.uniform(0.25, 0.55), a))
    return out


CREASES = crease_set(60)

# 面ごとの印刷：平面ごとに、罫線の向き（面内の接線）、位置のずれ、種類を決める
_prng = random.Random(77)
PRINT = []
for n, _h in ALL_PLANES:
    t = rand_dir(_prng)
    t = (t - n * t.dot(n)).normalized()
    kind = 1.0 if _prng.random() < 0.15 else (2.0 if _prng.random() < 0.10 else 0.0)   # 1 回答枠 / 2 余白線 / 0 罫線
    PRINT.append((t, n.cross(t).normalized(), _prng.random(), kind))


def polytope(d, planes, base):
    """方向 d に進んだとき最初に当たる平面までの距離と、その平面の番号（ALL_PLANES での通し番号）。"""
    best, idx = 1.25, -1
    for i, (n, h) in enumerate(planes):
        c = d.dot(n)
        if c > 1e-4 and h / c < best:
            best, idx = h / c, base + i
    return best, idx


def crumple(d):
    """単位方向 d → (表面の半径, 表面を決めている平面の番号)。"""
    na, nb, nd = len(PLANES_A), len(PLANES_B), len(PLANES_D)
    r, idx = max(polytope(d, PLANES_A, 0), polytope(d, PLANES_B, na), polytope(d, PLANES_D, na + nb))  # 凹の折り目
    rc, ic = polytope(d, PLANES_C, na + nb + nd)
    if rc < r:
        r, idx = rc, ic
    k = 0.0
    for mc, nrm, w, sig, a in CREASES:
        fall = 1.0 - (1.0 - d.dot(mc)) / sig
        if fall <= 0.0:
            continue
        tent = w - abs(d.dot(nrm))
        if tent > 0.0:
            k += a * tent * fall * fall
    return R0 * r * (1.0 + k), idx


def ball(subdiv):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    for v in bm.verts:
        d = v.co.normalized()
        p = d * crumple(d)[0]
        v.co = Vector((p.x * SQUASH.x, p.y * SQUASH.y, p.z * SQUASH.z))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


# ─── ローポリ / ハイポリ ─────────────────────────────────────────────────
low = sz.new_mesh("Paper", ball(3))     # 3.6 の create_icosphere は subdivisions=3 で 320 三角形
sz.smooth(low, angle_deg=180, weighted=False)   # フラットだと 320 三角形の辺が陰影に出て、宝石のように見えたため
sz.uv_unwrap(low, angle_deg=66)

high = sz.new_mesh("Paper_high", ball(7), high=True)   # 81,920 三角形
sz.flat(high)          # 折り目を鋭く保つため、ハイポリはフラットシェーディング（三角形が十分に細かい）
me = high.data
# 属性を追加すると、それ以前に取得した属性の参照は無効になる。全部作ってから名前で取り直し、foreach_set でまとめて書く
for nm, typ in (("print_t", "FLOAT_VECTOR"), ("print_b", "FLOAT_VECTOR"), ("print_phase", "FLOAT"), ("print_kind", "FLOAT")):
    me.attributes.new(nm, typ, "FACE")
vt, vb, vp, vk = [], [], [], []
for poly in me.polygons:
    c = poly.center
    d = Vector((c.x / SQUASH.x, c.y / SQUASH.y, c.z / SQUASH.z)).normalized()
    t, b, ph, kind = PRINT[crumple(d)[1]]
    vt += t[:]
    vb += b[:]
    vp.append(ph)
    vk.append(kind)
me.attributes["print_t"].data.foreach_set("vector", vt)
me.attributes["print_b"].data.foreach_set("vector", vb)
me.attributes["print_phase"].data.foreach_set("value", vp)
me.attributes["print_kind"].data.foreach_set("value", vk)
sz.bake_from(low, high)

# ─── ハイポリの印刷（BaseColor の焼き元）────────────────────────────────
mh = bpy.data.materials.new("PaperHighPrint")
mh.use_nodes = True
nt = mh.node_tree
nt.nodes.clear()
N, L = nt.nodes, nt.links


def m(op, a, b=None):
    n = N.new("ShaderNodeMath")
    n.operation = op
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            n.inputs[i].default_value = v
        else:
            L.new(v, n.inputs[i])
    return n.outputs[0]


def attr(name):
    a = N.new("ShaderNodeAttribute")
    a.attribute_type = "GEOMETRY"
    a.attribute_name = name
    return a


geo = N.new("ShaderNodeNewGeometry")


def coord(vec_attr, spacing, phase=None):
    dot = N.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    L.new(geo.outputs["Position"], dot.inputs[0])
    L.new(attr(vec_attr).outputs["Vector"], dot.inputs[1])
    c = m("DIVIDE", dot.outputs["Value"], spacing)
    return m("ADD", c, phase) if phase is not None else c


def thin(c, width):
    """c の整数ごとの細い線（1 = 線の上）。width は間隔に対する線幅の比。"""
    return m("LESS_THAN", m("ABSOLUTE", m("SUBTRACT", m("FRACT", c), 0.5)), width * 0.5)


phase = attr("print_phase").outputs["Fac"]
kind = attr("print_kind").outputs["Fac"]
rules = thin(coord("print_t", 0.008, phase), 0.07)                         # 罫線 8mm 間隔、線幅 ~0.5mm
is_box = m("COMPARE", kind, 1.0)
is_margin = m("COMPARE", kind, 2.0)
box_lines = m("MAXIMUM", thin(coord("print_b", 0.012, phase), 0.05), rules)  # 回答枠：罫線＋直交する線
margin = thin(coord("print_b", 0.06, phase), 0.012)                         # 余白の縦線（まばら）
ink = m("MAXIMUM", m("MAXIMUM", rules, m("MULTIPLY", is_box, box_lines)), m("MULTIPLY", is_margin, margin))
mix = N.new("ShaderNodeMixRGB")
mix.inputs["Color1"].default_value = sz.hex_lin("#ECECE8")          # 紙の白
mix.inputs["Color2"].default_value = sz.hex_lin("#A4A7A6")          # 薄いグレーの印刷
L.new(m("MULTIPLY", ink, 0.6), mix.inputs["Fac"])
emit = N.new("ShaderNodeEmission")
L.new(mix.outputs["Color"], emit.inputs["Color"])
out_h = N.new("ShaderNodeOutputMaterial")
L.new(emit.outputs["Emission"], out_h.inputs["Surface"])
high.data.materials.append(mh)

# ─── ローポリの材質（粗さ・金属はここから、色はハイポリから焼く）─────────
mat, nodes, links, bsdf, out = sz.baked_material("U_PaperBall_Paper", size=512, color_from_high=True,
                                                 cage_extrusion=0.006, max_ray=0.02, ao_distance=0.012)
bsdf.inputs["Base Color"].default_value = sz.hex_lin("#ECECE8")
bsdf.inputs["Roughness"].default_value = 0.82
bsdf.inputs["Metallic"].default_value = 0.0
sz.assign(low, mat)

# ─── Unity 連携 ─────────────────────────────────────────────────────────
bm = bmesh.new()
bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=8, radius=0.04)
sz.collider(sz.new_mesh("Ball", bm), shape="sphere", tag="Ball")
sz.component(None, "Rigidbody", values={"mass": 0.02, "drag": 0.4, "angularDrag": 0.2,
                                        "collisionDetectionMode": "ContinuousDynamic"})
sz.component(None, "PaperBall")

sz.preview_camera("closeup", (0.11, -0.13, 0.07), (0, 0, 0), 85.0)
sz.finish(tri_budget=400, render_samples=128)
