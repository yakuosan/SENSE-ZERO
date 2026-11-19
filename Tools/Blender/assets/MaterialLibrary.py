# M00 共通マテリアルライブラリ（SZ_*）
# 設計メモ
#   参考：粉体塗装の鋼板筐体（医療・計測機器）、ABS 射出成形の梨地シボ、NBR 成形ゴム脚、
#         SUS304 #400 ヘアライン / #800 鏡面、エポキシ塗り床（クリーンルーム）、メラミン吸音材
#   方針：模様の座標はすべて UV をトーラスに写した 4D 座標（継ぎ目ゼロ）。
#         ベイク板は 1m 四方で UV 0..1 = タイル 1 枚。Bump の Distance は「板の上での模様の大きさ」に合わせて 1/N にする。
#         テクスチャの解像度より細かい模様（< 2px）は作らない（エイリアスになるだけなので、粗さで表現する）。
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)

sz.begin("MaterialLibrary", category="MaterialLibrary", target_scene="全シーン", purpose="共通質感")


# ─── ノードの小さなヘルパー ──────────────────────────────────────────────
def torus_aniso(nodes, links, nu, nv):
    """U 方向に nu 個、V 方向に nv 個の模様が並ぶタイル可能な 4D 座標（ヘアライン・流れ模様用）。"""
    tc = nodes.new("ShaderNodeTexCoord")
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(tc.outputs["UV"], sep.inputs["Vector"])

    def trig(src, op, r):
        a = math_node(nodes, links, "MULTIPLY", src, 2 * math.pi)
        b = math_node(nodes, links, op, a)
        return math_node(nodes, links, "MULTIPLY", b, r)

    ru, rv = nu / (2 * math.pi), nv / (2 * math.pi)
    comb = nodes.new("ShaderNodeCombineXYZ")
    links.new(trig(sep.outputs["X"], "COSINE", ru), comb.inputs["X"])
    links.new(trig(sep.outputs["X"], "SINE", ru), comb.inputs["Y"])
    links.new(trig(sep.outputs["Y"], "COSINE", rv), comb.inputs["Z"])
    return comb.outputs["Vector"], trig(sep.outputs["Y"], "SINE", rv)


def math_node(nodes, links, op, a, b=None):
    m = nodes.new("ShaderNodeMath")
    m.operation = op
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            m.inputs[i].default_value = v
        else:
            links.new(v, m.inputs[i])
    return m.outputs[0]


def noise(nodes, links, coords, detail=2.0, rough=0.5, distortion=0.0):
    vec, w = coords
    n = nodes.new("ShaderNodeTexNoise")
    n.noise_dimensions = "4D"
    n.inputs["Scale"].default_value = 1.0
    n.inputs["Detail"].default_value = detail
    n.inputs["Roughness"].default_value = rough
    n.inputs["Distortion"].default_value = distortion
    links.new(vec, n.inputs["Vector"])
    links.new(w, n.inputs["W"])
    return n.outputs["Fac"]


def voronoi(nodes, links, coords, feature="F1"):
    vec, w = coords
    v = nodes.new("ShaderNodeTexVoronoi")
    v.voronoi_dimensions = "4D"
    v.feature = feature
    v.inputs["Scale"].default_value = 1.0
    links.new(vec, v.inputs["Vector"])
    links.new(w, v.inputs["W"])
    return v.outputs["Distance"], v.outputs["Color"]


def remap(nodes, links, src, a, b, c, d):
    m = nodes.new("ShaderNodeMapRange")
    m.clamp = True
    m.inputs["From Min"].default_value = a
    m.inputs["From Max"].default_value = b
    m.inputs["To Min"].default_value = c
    m.inputs["To Max"].default_value = d
    links.new(src, m.inputs["Value"])
    return m.outputs["Result"]


def tint(nodes, links, hex_color, factor):
    """base 色 × factor（factor は 1±k のスカラー）。"""
    mix = nodes.new("ShaderNodeMixRGB")
    mix.blend_type = "MULTIPLY"
    mix.inputs["Fac"].default_value = 1.0
    mix.inputs["Color1"].default_value = sz.hex_lin(hex_color)
    links.new(factor, mix.inputs["Color2"])
    return mix.outputs["Color"]


def bump_chain(nodes, links, layers):
    """layers: [(height_socket, strength, n_features)]。Distance は板の上の模様の大きさ 1/N。"""
    prev = None
    for height, strength, n in layers:
        b = nodes.new("ShaderNodeBump")
        b.inputs["Strength"].default_value = strength
        b.inputs["Distance"].default_value = 1.0 / n
        links.new(height, b.inputs["Height"])
        if prev is not None:
            links.new(prev, b.inputs["Normal"])
        prev = b.outputs["Normal"]
    return prev


def low_freq(nodes, links, n=3.0):
    """タイル 1 枚に数個の、ごく弱いムラ（完全に均一な面を避ける）。"""
    return noise(nodes, links, sz.tileable_4d(nodes, links, features_per_tile=n), detail=1.0)


# ─── 粉体塗装（ゆず肌）─────────────────────────────────────────────────
def powder_paint(name, size, yuzu_n, rough_c, strength=0.08):
    mat, nodes, links, bsdf, out = sz.library_texture(name, size=size)
    base = sz.LIBRARY[name]["base"]
    # ゆず肌：直径 ~3mm の丸い凹凸＋その半分の細かさの弱い凹凸
    yuzu = noise(nodes, links, sz.tileable_4d(nodes, links, yuzu_n), detail=1.0, rough=0.4)
    yuzu2 = noise(nodes, links, sz.tileable_4d(nodes, links, yuzu_n * 0.4), detail=0.0)
    lf = low_freq(nodes, links, 3.0)
    lf_col = low_freq(nodes, links, 4.0)
    links.new(tint(nodes, links, base, remap(nodes, links, lf_col, 0.3, 0.7, 0.985, 1.015)), bsdf.inputs["Base Color"])
    rough = math_node(nodes, links, "ADD", remap(nodes, links, lf, 0.3, 0.7, rough_c - 0.025, rough_c + 0.025),
                      remap(nodes, links, yuzu, 0.3, 0.7, -0.012, 0.012))
    links.new(rough, bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = 0.0
    links.new(bump_chain(nodes, links, [(yuzu2, strength * 0.6, yuzu_n * 0.4), (yuzu, strength, yuzu_n)]),
              bsdf.inputs["Normal"])


for n in ("SZ_PaintWhite", "SZ_PaintLightGrey", "SZ_PaintDarkGrey"):
    # 1m / 1024px ≒ 1mm/px → ゆず肌 3mm（N=330）
    powder_paint(n, 1024, 330, sz.LIBRARY[n]["roughness"])


# ─── 成形樹脂（梨地シボ）───────────────────────────────────────────────
def plastic(name, rough_lo, rough_hi):
    mat, nodes, links, bsdf, out = sz.library_texture(name, size=1024)
    base = sz.LIBRARY[name]["base"]
    # 0.5m / 1024px ≒ 0.5mm/px → シボの点は ~1.1mm（N=450）。それより細かい分は粗さが受け持つ
    d, _ = voronoi(nodes, links, sz.tileable_4d(nodes, links, 450))
    pits = remap(nodes, links, d, 0.0, 0.55, 0.0, 1.0)
    fine = noise(nodes, links, sz.tileable_4d(nodes, links, 900), detail=0.0)
    lf = low_freq(nodes, links, 3.0)
    links.new(tint(nodes, links, base, remap(nodes, links, lf, 0.3, 0.7, 0.99, 1.01)), bsdf.inputs["Base Color"])
    rough = math_node(nodes, links, "ADD", remap(nodes, links, lf, 0.3, 0.7, rough_lo, rough_hi),
                      remap(nodes, links, fine, 0.3, 0.7, -0.02, 0.02))
    links.new(rough, bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = 0.0
    links.new(bump_chain(nodes, links, [(pits, 0.10, 450)]), bsdf.inputs["Normal"])


plastic("SZ_PlasticWhite", 0.56, 0.62)
plastic("SZ_PlasticBlack", 0.55, 0.60)


# ─── ゴム（梨地＋弱い成形の流れ）───────────────────────────────────────
mat, nodes, links, bsdf, out = sz.library_texture("SZ_RubberBlack", size=512)
grain = noise(nodes, links, sz.tileable_4d(nodes, links, 200), detail=1.0)          # 0.25m/200 ≒ 1.25mm
flow = noise(nodes, links, torus_aniso(nodes, links, 3, 14), detail=2.0, distortion=1.5)
lf = low_freq(nodes, links, 3.0)
links.new(tint(nodes, links, "#141516", remap(nodes, links, flow, 0.3, 0.7, 0.96, 1.04)), bsdf.inputs["Base Color"])
links.new(math_node(nodes, links, "ADD", remap(nodes, links, lf, 0.3, 0.7, 0.85, 0.90),
                    remap(nodes, links, grain, 0.3, 0.7, -0.015, 0.015)), bsdf.inputs["Roughness"])
bsdf.inputs["Metallic"].default_value = 0.0
links.new(bump_chain(nodes, links, [(flow, 0.03, 14), (grain, 0.12, 200)]), bsdf.inputs["Normal"])


# ─── ステンレス：ヘアライン（U 方向）──────────────────────────────────
mat, nodes, links, bsdf, out = sz.library_texture("SZ_SteelBrushed", size=1024)
hair = noise(nodes, links, torus_aniso(nodes, links, 5, 420), detail=4.0, rough=0.55)   # 線の間隔 ~1.2mm
hair2 = noise(nodes, links, torus_aniso(nodes, links, 2, 110), detail=2.0)               # 研磨ベルトの太いムラ
lf = low_freq(nodes, links, 3.0)
links.new(tint(nodes, links, "#C9CBCC", remap(nodes, links, hair2, 0.3, 0.7, 0.975, 1.025)), bsdf.inputs["Base Color"])
rough = math_node(nodes, links, "ADD", remap(nodes, links, lf, 0.3, 0.7, 0.29, 0.34),
                  remap(nodes, links, hair, 0.25, 0.75, -0.03, 0.03))
links.new(rough, bsdf.inputs["Roughness"])
bsdf.inputs["Metallic"].default_value = 1.0
links.new(bump_chain(nodes, links, [(hair2, 0.04, 110), (hair, 0.14, 420)]), bsdf.inputs["Normal"])


# ─── ステンレス：鏡面寄り ───────────────────────────────────────────────
mat, nodes, links, bsdf, out = sz.library_texture("SZ_SteelPolished", size=512)
lf = low_freq(nodes, links, 3.0)
wave = noise(nodes, links, sz.tileable_4d(nodes, links, 25), detail=1.0)   # 研磨のごく弱いうねり（~2cm）
links.new(tint(nodes, links, "#D6D8DA", remap(nodes, links, lf, 0.3, 0.7, 0.99, 1.01)), bsdf.inputs["Base Color"])
links.new(remap(nodes, links, lf, 0.3, 0.7, 0.10, 0.14), bsdf.inputs["Roughness"])
bsdf.inputs["Metallic"].default_value = 1.0
links.new(bump_chain(nodes, links, [(wave, 0.015, 25)]), bsdf.inputs["Normal"])


# ─── エポキシ塗り床（コテむら＋まばらな骨材）────────────────────────────
def floor_resin(name, base, rough_lo, rough_hi, speck_k):
    mat, nodes, links, bsdf, out = sz.library_texture(name, size=2048)
    # コテむら：~40cm の大きな波。Detail を上げると細かい成分で傾きが増え、しわに見えるので 1 に抑える
    trowel = noise(nodes, links, sz.tileable_4d(nodes, links, 5), detail=1.0, rough=0.45)
    ripple = noise(nodes, links, sz.tileable_4d(nodes, links, 18), detail=1.0)
    # 骨材：2m/2048 ≒ 1mm/px。細かいノイズの山の頂上だけを拾い、まばらな 1〜2px の点にする
    # （4D Voronoi は 2D の面がシードの近くを通らないため、小さな点が作れない）
    grit = noise(nodes, links, sz.tileable_4d(nodes, links, 700), detail=0.0)
    speck = remap(nodes, links, grit, 0.74, 0.78, 0.0, 1.0)
    shade = math_node(nodes, links, "ADD", remap(nodes, links, trowel, 0.3, 0.7, 0.985, 1.015),
                      math_node(nodes, links, "MULTIPLY", speck, speck_k))
    links.new(tint(nodes, links, base, shade), bsdf.inputs["Base Color"])
    rough = math_node(nodes, links, "ADD", remap(nodes, links, trowel, 0.25, 0.75, rough_lo, rough_hi),
                      math_node(nodes, links, "MULTIPLY", speck, 0.08))
    links.new(rough, bsdf.inputs["Roughness"])
    bsdf.inputs["Metallic"].default_value = 0.0
    links.new(bump_chain(nodes, links, [(trowel, 0.012, 5), (ripple, 0.008, 18), (speck, 0.05, 700)]),
              bsdf.inputs["Normal"])


floor_resin("SZ_FloorResin", "#A9ABA9", 0.26, 0.34, -0.06)
floor_resin("SZ_FloorResinDark", "#2E3032", 0.27, 0.34, 0.25)


# ─── 吸音材（多孔質）────────────────────────────────────────────────────
mat, nodes, links, bsdf, out = sz.library_texture("SZ_AcousticFoam", size=1024)
d, _ = voronoi(nodes, links, sz.tileable_4d(nodes, links, 420))           # セル ~1.2mm
d2, _ = voronoi(nodes, links, sz.tileable_4d(nodes, links, 170))
pores = math_node(nodes, links, "MULTIPLY", remap(nodes, links, d, 0.0, 0.5, 0.0, 1.0),
                  remap(nodes, links, d2, 0.0, 0.6, 0.6, 1.0))
lf = low_freq(nodes, links, 3.0)
shade = math_node(nodes, links, "MULTIPLY", remap(nodes, links, pores, 0.0, 1.0, 0.90, 1.03),
                  remap(nodes, links, lf, 0.3, 0.7, 0.985, 1.015))
links.new(tint(nodes, links, "#9C9E9C", shade), bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.95
bsdf.inputs["Metallic"].default_value = 0.0
links.new(bump_chain(nodes, links, [(d2, 0.10, 170), (pores, 0.22, 420)]), bsdf.inputs["Normal"])


# ─── ゲーム固有色の塗装（ゆず肌は粉体塗装と同じ見え方。512px なので模様は少し大きめ）──
for i in range(5):
    powder_paint(f"SZ_Accent{i}", 512, 220, sz.LIBRARY[f"SZ_Accent{i}"]["roughness"])

sz.finish(render_samples=96)
