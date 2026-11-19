"""
SENSE / 0  Blender -> Unity アセットパイプライン共通ヘルパー（Blender 3.6 LTS 専用）

各アセットスクリプトは「形とマテリアル（手続き的ノード）」だけを書き、
ベイク・テクスチャ書き出し・検証・プレビュー・マニフェスト・FBX 書き出しは本モジュールが担う。
Unity 側は Assets/Editor/SZAssetPipeline.cs がマニフェストを読み、
URP マテリアル・コライダー・タグ・コンポーネント・Prefab を自動生成する。

使い方（アセットスクリプトの先頭）:
    import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
    import importlib, sz_pipeline as sz; importlib.reload(sz)
    sz.begin("TestBin", category="Gomibako", target_scene="Game_Gomibako", purpose="...")

座標規約（Unity 2022 + bakeAxisConversion で実測済み）:
    Blender +X → Unity +X、Blender +Y → Unity +Z（前方）、Blender +Z → Unity +Y（上）
    → アセットの「正面」は Blender の +Y 方向に向けて作る。鏡像反転は起きない。
    ... モデリング ...
    sz.finish(tri_budget=3000)

実行:
    /Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/Blender/assets/TestBin.py
"""

import bpy
import bmesh
import json
import math
import os
import re
import time
from mathutils import Vector, Matrix

import numpy as np

PIPELINE_VERSION = 1

UNITY_PROJECT = os.environ.get("SZ_UNITY_PROJECT", "/Users/yakuo/Desktop/Unity系/SENSE ZERO")
TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
ART_REL = "Assets/Art"

# ─── 世界観パレット（sRGB hex）──────────────────────────────────────────────
PALETTE = {
    "White": "#E8E8E4",
    "LightGrey": "#B8BAB8",
    "DarkGrey": "#3A3C3E",
    "Black": "#0E0F10",
}
# ゲーム固有色（index 0〜4 = Suikawari, Daruma, Gomibako, Takkyu, Wanage）
DOMAIN = ["#E0453A", "#F0A030", "#4CC38A", "#8A5CF5", "#3D7FF0"]

# ─── 共通マテリアルライブラリ（M00 でテクスチャを焼く。未生成でも数値で代替表示される）──
#   tile_m: テクスチャ1枚が覆う実寸(m)。アセット側は sz.uv_world(obj, tile_m) で UV を合わせる。
LIBRARY = {
    "SZ_PaintWhite":      dict(base=PALETTE["White"],     metallic=0.0, roughness=0.42, tile_m=1.0, desc="粉体塗装の白い鋼板（微細なゆず肌）"),
    "SZ_PaintLightGrey":  dict(base=PALETTE["LightGrey"], metallic=0.0, roughness=0.45, tile_m=1.0, desc="粉体塗装の明灰"),
    "SZ_PaintDarkGrey":   dict(base=PALETTE["DarkGrey"],  metallic=0.0, roughness=0.48, tile_m=1.0, desc="粉体塗装の暗灰"),
    "SZ_PlasticWhite":    dict(base=PALETTE["White"],     metallic=0.0, roughness=0.58, tile_m=0.5, desc="艶消し成形樹脂（微細シボ）"),
    "SZ_PlasticBlack":    dict(base=PALETTE["Black"],     metallic=0.0, roughness=0.55, tile_m=0.5, desc="黒の成形樹脂"),
    "SZ_RubberBlack":     dict(base="#141516",            metallic=0.0, roughness=0.88, tile_m=0.25, desc="黒い合成ゴム"),
    "SZ_SteelBrushed":    dict(base="#C9CBCC",            metallic=1.0, roughness=0.32, tile_m=0.5, desc="ヘアライン仕上げのステンレス"),
    "SZ_SteelPolished":   dict(base="#D6D8DA",            metallic=1.0, roughness=0.12, tile_m=0.5, desc="鏡面寄りのステンレス"),
    "SZ_FloorResin":      dict(base="#A9ABA9",            metallic=0.0, roughness=0.30, tile_m=2.0, desc="明灰のエポキシ樹脂床"),
    "SZ_FloorResinDark":  dict(base="#2E3032",            metallic=0.0, roughness=0.34, tile_m=2.0, desc="暗灰のエポキシ樹脂床"),
    "SZ_AcousticFoam":    dict(base="#9C9E9C",            metallic=0.0, roughness=0.95, tile_m=0.5, desc="吸音材の表面"),
    "SZ_GlassObservation": dict(base="#040506",           metallic=0.0, roughness=0.04, tile_m=1.0, desc="観測窓の黒い鏡面ガラス"),
    "SZ_GlassClear":      dict(base="#D8E0E4",            metallic=0.0, roughness=0.05, tile_m=1.0, surface="transparent", alpha=0.18, desc="透明ガラス・樹脂"),
    "SZ_EmitWhite":       dict(base="#F4F6F6",            metallic=0.0, roughness=0.5, tile_m=1.0, emission="#FFFFFF", intensity=4.0, desc="乳白拡散カバーの発光"),
    "SZ_EmitSignal":      dict(base="#202224",            metallic=0.0, roughness=0.4, tile_m=1.0, emission="#FFFFFF", intensity=3.0, scripted=True, desc="スクリプトで色や点灯を変える信号灯"),
    "SZ_EmitOff":         dict(base="#1A1B1C",            metallic=0.0, roughness=0.4, tile_m=1.0, emission="#000000", intensity=0.0, scripted=True, desc="消灯状態からスクリプトで点灯させる灯"),
    "SZ_Void":            dict(base="#000000",            metallic=0.0, roughness=1.0, tile_m=1.0, desc="窓の奥などの完全な黒"),
}
for _i, _hex in enumerate(DOMAIN):
    LIBRARY[f"SZ_Accent{_i}"] = dict(base=_hex, metallic=0.0, roughness=0.45, tile_m=1.0, desc=f"ゲーム{_i}の固有色の塗装")
    LIBRARY[f"SZ_AccentEmit{_i}"] = dict(base=_hex, metallic=0.0, roughness=0.4, tile_m=1.0, emission=_hex, intensity=3.0, desc=f"ゲーム{_i}の固有色の発光")

MAP_SUFFIX = {
    "BaseColor": "_BaseColor.png",
    "MetallicSmoothness": "_MetallicSmoothness.png",
    "Normal": "_Normal.png",
    "AO": "_AO.png",
    "Emission": "_Emission.png",
}


# ════════════════════════════════════════════════════════════════════════════
# 内部状態
# ════════════════════════════════════════════════════════════════════════════
class _Ctx:
    def __init__(self, asset, category, target_scene, purpose):
        self.asset = asset
        self.category = category
        self.target_scene = target_scene
        self.purpose = purpose
        self.root = None
        self.materials = {}      # name -> dict(meta)
        self.colliders = {}      # obj name -> dict
        self.sockets = {}        # obj name -> dict
        self.components = []     # list of dict
        self.preview_cams = []   # list of (name, loc, target, lens)
        self.high_pairs = {}     # low name -> high name
        self.static = False
        self.warnings = []
        self.t0 = time.time()


_ctx = None


def _c():
    if _ctx is None:
        raise RuntimeError("sz.begin() を最初に呼んでください")
    return _ctx


def log(msg):
    print(f"[sz] {msg}", flush=True)


def warn(msg):
    _c().warnings.append(msg)
    print(f"[sz][WARN] {msg}", flush=True)


# ════════════════════════════════════════════════════════════════════════════
# 色ユーティリティ
# ════════════════════════════════════════════════════════════════════════════
def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hex_rgb(h):
    """'#RRGGBB' -> sRGB float tuple"""
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def hex_lin(h, a=1.0):
    """'#RRGGBB' -> Blender 用 linear RGBA"""
    r, g, b = hex_rgb(h)
    return (srgb_to_linear(r), srgb_to_linear(g), srgb_to_linear(b), a)


# ════════════════════════════════════════════════════════════════════════════
# シーン初期化
# ════════════════════════════════════════════════════════════════════════════
def _purge():
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.images,
                 bpy.data.cameras, bpy.data.lights, bpy.data.curves, bpy.data.node_groups,
                 bpy.data.worlds, bpy.data.textures):
        for block in list(coll):
            try:
                coll.remove(block)
            except Exception:
                pass
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)


def _setup_cycles():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "METAL"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = True
        scene.cycles.device = "GPU"
    except Exception as e:  # GPU が使えない環境では CPU
        log(f"GPU 設定に失敗、CPU を使用: {e}")
        scene.cycles.device = "CPU"


def begin(asset, category, target_scene="", purpose=""):
    """シーンを空にして、アセット制作を開始する。asset は英数字 PascalCase。"""
    global _ctx
    if not re.fullmatch(r"[A-Z][A-Za-z0-9_]*", asset):
        raise ValueError(f"asset 名は英数字 PascalCase にしてください: {asset}")
    _purge()
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = "METERS"
    _setup_cycles()
    _ctx = _Ctx(asset, category, target_scene, purpose)
    root = bpy.data.objects.new(asset, None)
    root.empty_display_type = "PLAIN_AXES"
    scene.collection.objects.link(root)
    _ctx.root = root
    for name in ("SZ_High", "SZ_Preview"):
        col = bpy.data.collections.new(name)
        scene.collection.children.link(col)
    log(f"begin {asset} ({category}) -> {target_scene}")
    return root


def root():
    return _c().root


# ════════════════════════════════════════════════════════════════════════════
# オブジェクト生成・整形
# ════════════════════════════════════════════════════════════════════════════
def link(obj, parent=None, high=False):
    """オブジェクトをシーンに登録し、親（既定はアセットのルート）にぶら下げる。"""
    col = bpy.data.collections["SZ_High"] if high else bpy.context.scene.collection
    if obj.name not in col.objects:
        col.objects.link(obj)
    if not high:
        p = parent if parent is not None else _c().root
        # 新規オブジェクトの matrix_world は未評価なので、先に評価してからワールド位置を保ったまま親子付けする
        bpy.context.view_layer.update()
        mw = obj.matrix_world.copy()
        obj.parent = p
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.matrix_world = mw
    return obj


def new_mesh(name, bm=None, parent=None, high=False):
    """bmesh から新しいメッシュオブジェクトを作る。"""
    me = bpy.data.meshes.new(name)
    if bm is not None:
        bm.to_mesh(me)
        bm.free()
    obj = bpy.data.objects.new(name, me)
    return link(obj, parent, high)


def empty(name, location=(0, 0, 0), parent=None):
    """回転 0 の Empty（ピボットやグループ用）。location はワールド座標。"""
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_type = "PLAIN_AXES"
    obj.empty_display_size = 0.1
    obj.location = location
    return link(obj, parent)


def select_only(objs, active=None):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active or objs[0]


def apply_modifiers(obj):
    select_only([obj])
    for m in list(obj.modifiers):
        try:
            bpy.ops.object.modifier_apply(modifier=m.name)
        except Exception as e:
            warn(f"{obj.name}: モディファイア {m.name} の適用に失敗 {e}")


def bevel(obj, width=0.004, segments=3, angle_deg=30.0, profile=0.5, apply=True):
    """角度制限付きベベル。実物の工業製品らしいハイライトを作る基本手段。"""
    obj.data.use_auto_smooth = True  # harden_normals に必要
    obj.data.auto_smooth_angle = math.radians(angle_deg)
    m = obj.modifiers.new("SZ_Bevel", "BEVEL")
    m.width = width
    m.segments = segments
    m.limit_method = "ANGLE"
    m.angle_limit = math.radians(angle_deg)
    m.profile = profile
    m.harden_normals = True
    m.use_clamp_overlap = True
    if apply:
        apply_modifiers(obj)
    return m


def subdivide(obj, levels=2, apply=True):
    m = obj.modifiers.new("SZ_Subsurf", "SUBSURF")
    m.levels = levels
    m.render_levels = levels
    if apply:
        apply_modifiers(obj)
    return m


def boolean(obj, cutter, operation="DIFFERENCE", apply=True, remove_cutter=True):
    m = obj.modifiers.new("SZ_Bool", "BOOLEAN")
    m.operation = operation
    m.object = cutter
    m.solver = "EXACT"
    if apply:
        apply_modifiers(obj)
        if remove_cutter:
            bpy.data.objects.remove(cutter, do_unlink=True)
    return m


def smooth(obj, angle_deg=30.0, weighted=True):
    """Blender 3.6 方式のスムーズシェーディング（Auto Smooth + Weighted Normal）。"""
    me = obj.data
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.use_auto_smooth = True
    me.auto_smooth_angle = math.radians(angle_deg)
    if weighted:
        m = obj.modifiers.new("SZ_WeightedNormal", "WEIGHTED_NORMAL")
        m.keep_sharp = True
        m.weight = 50
        apply_modifiers(obj)
    me.update()


def flat(obj):
    obj.data.polygons.foreach_set("use_smooth", [False] * len(obj.data.polygons))
    obj.data.update()


def apply_transform(obj, location=False):
    select_only([obj])
    bpy.ops.object.transform_apply(location=location, rotation=True, scale=True)


def tris(obj):
    deps = bpy.context.evaluated_depsgraph_get()
    me = obj.evaluated_get(deps).to_mesh()
    n = sum(len(p.vertices) - 2 for p in me.polygons)
    obj.evaluated_get(deps).to_mesh_clear()
    return n


# ════════════════════════════════════════════════════════════════════════════
# UV
# ════════════════════════════════════════════════════════════════════════════
def uv_world(obj, tile_m=None, material=None):
    """ライブラリ材質用：実寸に比例したキューブ投影 UV（1 UV = tile_m メートル）。"""
    if tile_m is None:
        mat = material or (obj.active_material.name if obj.active_material else None)
        tile_m = LIBRARY.get(mat, {}).get("tile_m", 1.0)
    select_only([obj])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=tile_m, correct_aspect=True, clip_to_bounds=False, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")


def uv_unwrap(obj, angle_deg=60.0, margin=0.004):
    """ベイク材質用：Smart UV（後で同一マテリアルのオブジェクトをまとめてパックする）。"""
    select_only([obj])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle_deg), island_margin=margin,
                             area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")


# ════════════════════════════════════════════════════════════════════════════
# マテリアル
# ════════════════════════════════════════════════════════════════════════════
def _principled_material(name, base_lin, metallic, roughness, emission_lin=None, intensity=0.0, alpha=1.0):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (400, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (0, 0)
    bsdf.inputs["Base Color"].default_value = base_lin
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission_lin is not None:
        bsdf.inputs["Emission"].default_value = emission_lin
        bsdf.inputs["Emission Strength"].default_value = intensity
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        mat.blend_method = "BLEND"
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def lib(name):
    """共通ライブラリ材質（SZ_*）。テクスチャは M00 で作られ、Unity 側で全アセットに共有される。"""
    if name not in LIBRARY:
        raise KeyError(f"未定義のライブラリ材質: {name}（定義済み: {', '.join(LIBRARY)}）")
    d = LIBRARY[name]
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    em = hex_lin(d["emission"]) if d.get("emission") else None
    mat = _principled_material(name, hex_lin(d["base"]), d["metallic"], d["roughness"], em,
                               d.get("intensity", 0.0), d.get("alpha", 1.0))
    mat["sz_kind"] = "library"
    _c().materials[name] = dict(kind="library")
    return mat


def material(name, base="#E8E8E4", metallic=0.0, roughness=0.5, emission=None, intensity=0.0,
             scripted=False, surface="opaque", alpha=1.0, double_sided=False):
    """テクスチャを持たない数値だけの固有材質（U_<Asset>_<Part>）。小物の発光部などに。"""
    _check_unique_name(name)
    em = hex_lin(emission) if emission else None
    mat = _principled_material(name, hex_lin(base), metallic, roughness, em, intensity, alpha)
    mat["sz_kind"] = "numeric"
    _c().materials[name] = dict(kind="numeric", base=base, metallic=metallic, roughness=roughness,
                                emission=emission, intensity=intensity, scripted=scripted,
                                surface=surface, alpha=alpha, double_sided=double_sided)
    return mat


def baked_material(name, size=2048, maps=("BaseColor", "MetallicSmoothness", "Normal", "AO"),
                   emission_intensity=0.0, scripted=False, surface="opaque", alpha=1.0,
                   double_sided=False, cage_extrusion=0.01, max_ray=0.05, ao_distance=0.2,
                   color_from_high=False):
    """
    手続き的ノードで作り込み、PBR テクスチャに焼き込む固有材質（U_<Asset>_<Part>）。
    戻り値 (mat, nodes, links, bsdf, out)。bsdf の入力にノードをつないで質感を作る。
    テクスチャ座標は Object 座標か UV を使うこと（Generated はベイク・Unity 間でずれるため禁止）。
    color_from_high=True のとき、BaseColor はハイポリ（bake_from の相手）の「Emission の色」から
    Selected to Active で焼く。ハイポリに、面ごとの属性などで模様を描いた発光材質を付けておくこと
    （ローポリの補間では表せない、ハイポリの面に沿った模様のため。例：紙くずの印刷が折り目で折れる）。
    """
    _check_unique_name(name)
    mat = _principled_material(name, hex_lin("#808080"), 0.0, 0.5)
    mat["sz_kind"] = "baked"
    if emission_intensity > 0 and "Emission" not in maps:
        maps = tuple(maps) + ("Emission",)
    _c().materials[name] = dict(kind="baked", size=size, maps=list(maps),
                                emission_intensity=emission_intensity, scripted=scripted,
                                surface=surface, alpha=alpha, double_sided=double_sided,
                                cage_extrusion=cage_extrusion, max_ray=max_ray, ao_distance=ao_distance,
                                color_from_high=color_from_high)
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    return mat, nt.nodes, nt.links, bsdf, out


def _check_unique_name(name):
    a = _c().asset
    if not name.startswith(f"U_{a}_"):
        raise ValueError(f"固有材質名は U_{a}_<Part> にしてください: {name}")


def assign(obj, mat):
    """1 オブジェクト = 1 マテリアル（ベイクのアトラス化と Unity 側の自動割り当てのための規約）。"""
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    return obj


def bake_from(low, high):
    """high（ディテールを作り込んだメッシュ）から low へ法線と AO を焼く組を登録する。"""
    if high.name not in bpy.data.collections["SZ_High"].objects:
        for c in high.users_collection:
            c.objects.unlink(high)
        bpy.data.collections["SZ_High"].objects.link(high)
    high.parent = None
    _c().high_pairs[low.name] = high.name


# ════════════════════════════════════════════════════════════════════════════
# 共通マテリアルライブラリ（M00 専用）
# ════════════════════════════════════════════════════════════════════════════
def library_texture(name, size=1024):
    """
    M00 専用：ライブラリ材質 name のタイル可能な PBR テクスチャを焼くための 1m 四方の板を作る。
    戻り値 (mat, nodes, links, bsdf, out)。模様は必ず sz.tileable_4d() の座標から作ること（継ぎ目が出ないため）。
    テクスチャ 1 枚 = LIBRARY[name]["tile_m"] メートル。
    """
    c = _c()
    if c.category != "MaterialLibrary":
        raise RuntimeError("library_texture は sz.begin('MaterialLibrary', category='MaterialLibrary') の中だけで使う")
    if name not in LIBRARY:
        raise KeyError(name)
    idx = sum(1 for m in c.materials.values() if m["kind"] == "library_baked")
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=0.5, calc_uvs=True)
    bmesh.ops.translate(bm, vec=(idx * 1.2, 0, 0), verts=bm.verts)
    obj = new_mesh(f"Tile_{name}", bm)
    d = LIBRARY[name]
    mat = _principled_material(name, hex_lin(d["base"]), d["metallic"], d["roughness"])
    mat["sz_kind"] = "library_baked"
    c.materials[name] = dict(kind="library_baked", size=size, maps=["BaseColor", "MetallicSmoothness", "Normal"],
                             emission_intensity=0.0, scripted=False, surface=d.get("surface", "opaque"),
                             alpha=d.get("alpha", 1.0), double_sided=False, cage_extrusion=0.01,
                             max_ray=0.05, ao_distance=0.2, pack=False)
    assign(obj, mat)
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    return mat, nt.nodes, nt.links, bsdf, out


def tileable_4d(nodes, links, features_per_tile=10.0):
    """
    UV(0..1) をトーラス上の 4D 座標に写して、端が完全につながるノイズ座標を作る。
    戻り値 (vector_socket, w_socket)。Noise / Voronoi / Musgrave を 4D モードにして Vector と W につなぐ。
    features_per_tile: タイル 1 枚あたりの模様の数（Scale は 1.0 のままにする）。
    """
    r = features_per_tile / (2 * math.pi)
    tc = nodes.new("ShaderNodeTexCoord")
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(tc.outputs["UV"], sep.inputs["Vector"])

    def trig(src, op):
        m1 = nodes.new("ShaderNodeMath"); m1.operation = "MULTIPLY"; m1.inputs[1].default_value = 2 * math.pi
        links.new(src, m1.inputs[0])
        m2 = nodes.new("ShaderNodeMath"); m2.operation = op
        links.new(m1.outputs[0], m2.inputs[0])
        m3 = nodes.new("ShaderNodeMath"); m3.operation = "MULTIPLY"; m3.inputs[1].default_value = r
        links.new(m2.outputs[0], m3.inputs[0])
        return m3.outputs[0]

    cu, su = trig(sep.outputs["X"], "COSINE"), trig(sep.outputs["X"], "SINE")
    cv, sv = trig(sep.outputs["Y"], "COSINE"), trig(sep.outputs["Y"], "SINE")
    comb = nodes.new("ShaderNodeCombineXYZ")
    links.new(cu, comb.inputs["X"]); links.new(su, comb.inputs["Y"]); links.new(cv, comb.inputs["Z"])
    return comb.outputs["Vector"], sv


# ════════════════════════════════════════════════════════════════════════════
# Unity 向けメタデータ
# ════════════════════════════════════════════════════════════════════════════
def collider(obj, shape="box", trigger=False, tag="", layer="", name=None):
    """
    当たり判定メッシュとして登録する。名前は Col_* / Trg_*（trigger=True）に揃える。
    shape: box / sphere / capsule / convex / mesh。Unity ではレンダラーが無効化される。
    """
    prefix = "Trg_" if trigger else "Col_"
    base = name or obj.name
    base = re.sub(r"^(Col_|Trg_)", "", base)
    base = re.sub(r"\.\d+$", "", base)
    obj.name = prefix + base
    obj.data.materials.clear()
    obj.hide_render = True
    obj.display_type = "WIRE"
    _c().colliders[obj.name] = dict(shape=shape, trigger=trigger, tag=tag, layer=layer)
    return obj


def socket(name, location, facing=(0, -1, 0), up=(0, 0, 1), parent=None, prefab=""):
    """
    他のアセットを取り付ける位置／スクリプトが参照する位置（Empty, 名前は Sock_*）。
    facing はワールド方向。Unity ではこのソケットの transform.forward が facing になる。
    prefab を指定すると、その Prefab が生成済みなら Unity で自動的にここへ配置される。
    """
    n = name if name.startswith("Sock_") else "Sock_" + name
    obj = bpy.data.objects.new(n, None)
    obj.empty_display_type = "SINGLE_ARROW"
    obj.empty_display_size = 0.25
    f = Vector(facing).normalized()
    u = Vector(up).normalized()
    if abs(f.dot(u)) > 0.999:
        u = Vector((0, 1, 0)) if abs(f.z) > 0.9 else Vector((0, 0, 1))
    # ローカル +Y を facing、ローカル +Z を up にする（実測: Blender +Y → Unity +Z forward）
    y = f
    x = y.cross(u).normalized()
    z = x.cross(y).normalized()
    rot = Matrix((x, y, z)).transposed()
    obj.matrix_world = Matrix.Translation(Vector(location)) @ rot.to_4x4()
    link(obj, parent)
    _c().sockets[n] = dict(prefab=prefab)
    return obj


def component(target, type_name, values=None, refs=None):
    """
    Unity で target（オブジェクト名。None ならルート）に追加するコンポーネント。
    values: {フィールド名: 値}（数値・bool・文字列・"x,y,z"・"#RRGGBB"）
    refs:   {フィールド名: 参照先オブジェクト名}（Transform / GameObject / Renderer / Component）
    private の [SerializeField] にも設定できる。
    """
    tname = target.name if hasattr(target, "name") else (target or _c().asset)
    _c().components.append(dict(target=tname, type=type_name,
                                values=[dict(key=k, value=str(v)) for k, v in (values or {}).items()],
                                refs=[dict(key=k, target=(v.name if hasattr(v, "name") else v))
                                      for k, v in (refs or {}).items()]))


def static_environment(on=True):
    """建物などの動かない背景。Unity で Static 指定とライトマップ UV 生成が行われる。"""
    _c().static = on


def preview_camera(name, location, target, lens=24.0):
    """プレビュー用カメラ（環境アセットは内部の目線カメラを必ず追加する）。"""
    _c().preview_cams.append((name, tuple(location), tuple(target), lens))


# ════════════════════════════════════════════════════════════════════════════
# ベイク
# ════════════════════════════════════════════════════════════════════════════
def _asset_dir():
    c = _c()
    return os.path.join(UNITY_PROJECT, ART_REL, c.category, c.asset)


def _mesh_objs_with(mat_name):
    return [o for o in bpy.context.scene.collection.all_objects
            if o.type == "MESH" and o.data.materials and o.data.materials[0]
            and o.data.materials[0].name == mat_name
            and o.name not in bpy.data.collections["SZ_High"].objects]


def _pack_uvs(objs, margin):
    for o in objs:
        if not o.data.uv_layers:
            uv_unwrap(o)
    select_only(objs)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(rotate=True, margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")


def _new_image(name, size, non_color):
    img = bpy.data.images.get(name)
    if img:
        bpy.data.images.remove(img)
    img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
    img.colorspace_settings.name = "Non-Color" if non_color else "sRGB"
    img.generated_color = (0, 0, 0, 1)
    return img


def _socket_source(bsdf, socket_name):
    s = bsdf.inputs[socket_name]
    if s.is_linked:
        return s.links[0].from_socket, None
    return None, s.default_value


def _bake_pass(objs, mat, img, bake_type, *, reroute=None, samples=1, margin=16,
               selected_to_active=False, extrusion=0.01, max_ray=0.05, ao_distance=0.2):
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.location = (-600, 600)
    for n in nt.nodes:
        n.select = False
    tex.select = True
    nt.nodes.active = tex

    orig_link_from = out.inputs["Surface"].links[0].from_socket if out.inputs["Surface"].is_linked else None
    emit = None
    if reroute:
        emit = nt.nodes.new("ShaderNodeEmission")
        emit.inputs["Strength"].default_value = 1.0
        src, val = _socket_source(bsdf, reroute)
        if src is not None:
            nt.links.new(src, emit.inputs["Color"])
        else:
            if isinstance(val, float):
                emit.inputs["Color"].default_value = (val, val, val, 1.0)
            else:
                emit.inputs["Color"].default_value = tuple(val)
        nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])

    scene = bpy.context.scene
    scene.cycles.samples = samples
    scene.render.bake.margin = margin
    scene.world.light_settings.distance = ao_distance if scene.world else 0.2

    first = True
    for o in objs:
        hi_name = _c().high_pairs.get(o.name)
        use_s2a = selected_to_active and hi_name is not None
        if use_s2a:
            hi = bpy.data.objects[hi_name]
            hi.hide_render = False
            hi.hide_set(False)
            select_only([hi, o], active=o)
        else:
            select_only([o])
        bpy.ops.object.bake(type=bake_type, margin=margin, use_clear=first,
                            use_selected_to_active=use_s2a, cage_extrusion=extrusion,
                            max_ray_distance=max_ray, normal_space="TANGENT")
        first = False

    if emit is not None:
        nt.nodes.remove(emit)
        if orig_link_from is not None:
            nt.links.new(orig_link_from, out.inputs["Surface"])
    nt.nodes.remove(tex)


def _pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(-1, 4)


def _save_png(img, path):
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def _bake_material(name, meta, tex_dir):
    mat = bpy.data.materials[name]
    objs = _mesh_objs_with(name)
    if not objs:
        warn(f"{name} を使うオブジェクトがないためベイクを省略")
        return {}
    size = meta["size"]
    margin_px = max(8, size // 128)
    if meta.get("pack", True):
        _pack_uvs(objs, margin=margin_px / size * 1.5)
    files = {}
    log(f"bake {name} ({size}px, {len(objs)} objects)")
    if bpy.context.scene.world is None:
        bpy.context.scene.world = bpy.data.worlds.new("SZ_BakeWorld")

    if "BaseColor" in meta["maps"]:
        img = _new_image(f"{name}_BaseColor", size, non_color=False)
        if meta.get("color_from_high"):
            _bake_pass(objs, mat, img, "EMIT", samples=16, margin=margin_px, selected_to_active=True,
                       extrusion=meta["cage_extrusion"], max_ray=meta["max_ray"])
        else:
            _bake_pass(objs, mat, img, "EMIT", reroute="Base Color", margin=margin_px)
        p = os.path.join(tex_dir, name + MAP_SUFFIX["BaseColor"])
        _save_png(img, p)
        files["baseMap"] = p

    if "MetallicSmoothness" in meta["maps"]:
        im_m = _new_image(f"{name}_tmpM", size, non_color=True)
        _bake_pass(objs, mat, im_m, "EMIT", reroute="Metallic", margin=margin_px)
        im_r = _new_image(f"{name}_tmpR", size, non_color=True)
        _bake_pass(objs, mat, im_r, "EMIT", reroute="Roughness", margin=margin_px)
        m = _pixels(im_m)[:, 0]
        r = _pixels(im_r)[:, 0]
        ms = np.stack([m, m, m, 1.0 - r], axis=1).astype(np.float32)
        out = bpy.data.images.new(f"{name}_MetallicSmoothness", size, size, alpha=True, float_buffer=False)
        out.colorspace_settings.name = "Non-Color"
        out.alpha_mode = "STRAIGHT"
        out.pixels.foreach_set(ms.ravel())
        p = os.path.join(tex_dir, name + MAP_SUFFIX["MetallicSmoothness"])
        _save_png(out, p)
        files["metallicGlossMap"] = p
        meta["avg_metallic"] = float(m.mean())
        meta["avg_smoothness"] = float((1 - r).mean())

    if "Normal" in meta["maps"]:
        img = _new_image(f"{name}_Normal", size, non_color=True)
        _bake_pass(objs, mat, img, "NORMAL", samples=4, margin=margin_px, selected_to_active=True,
                   extrusion=meta["cage_extrusion"], max_ray=meta["max_ray"])
        p = os.path.join(tex_dir, name + MAP_SUFFIX["Normal"])
        _save_png(img, p)
        files["normalMap"] = p

    if "AO" in meta["maps"]:
        img = _new_image(f"{name}_AO", size, non_color=True)
        _bake_pass(objs, mat, img, "AO", samples=96, margin=margin_px, selected_to_active=True,
                   extrusion=meta["cage_extrusion"], max_ray=meta["max_ray"], ao_distance=meta["ao_distance"])
        p = os.path.join(tex_dir, name + MAP_SUFFIX["AO"])
        _save_png(img, p)
        files["occlusionMap"] = p

    if "Emission" in meta["maps"]:
        img = _new_image(f"{name}_Emission", size, non_color=False)
        _bake_pass(objs, mat, img, "EMIT", reroute="Emission", margin=margin_px)
        p = os.path.join(tex_dir, name + MAP_SUFFIX["Emission"])
        _save_png(img, p)
        files["emissionMap"] = p

    _rebuild_preview_material(mat, files, meta)
    return files


def _rebuild_preview_material(mat, files, meta):
    """ベイク後、Unity と同じ「テクスチャだけ」の材質に置き換える（プレビューで Unity の見え方を確認するため）。"""
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def tex(path, non_color):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(path, check_existing=False)
        n.image.colorspace_settings.name = "Non-Color" if non_color else "sRGB"
        return n

    if "baseMap" in files:
        t = tex(files["baseMap"], False)
        if "occlusionMap" in files:
            ao = tex(files["occlusionMap"], True)
            mix = nt.nodes.new("ShaderNodeMixRGB")
            mix.blend_type = "MULTIPLY"
            mix.inputs["Fac"].default_value = 1.0
            nt.links.new(t.outputs["Color"], mix.inputs["Color1"])
            nt.links.new(ao.outputs["Color"], mix.inputs["Color2"])
            nt.links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])
        else:
            nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if "metallicGlossMap" in files:
        t = tex(files["metallicGlossMap"], True)
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(t.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1.0
        nt.links.new(t.outputs["Alpha"], inv.inputs[1])
        nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])
    if "normalMap" in files:
        t = tex(files["normalMap"], True)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if "emissionMap" in files:
        t = tex(files["emissionMap"], False)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Emission"])
        bsdf.inputs["Emission Strength"].default_value = meta.get("emission_intensity", 0.0)
    if meta.get("surface") != "opaque":
        bsdf.inputs["Alpha"].default_value = meta.get("alpha", 1.0)
        mat.blend_method = "BLEND"


# ════════════════════════════════════════════════════════════════════════════
# 検証
# ════════════════════════════════════════════════════════════════════════════
def _export_objects():
    c = _c()
    out = [c.root]
    for o in c.root.children_recursive:
        out.append(o)
    return out


def _validate(tri_budget):
    c = _c()
    errors = []
    total = 0
    names = set()
    lines = []
    for o in _export_objects():
        if not re.fullmatch(r"[A-Za-z0-9_]+", o.name):
            errors.append(f"オブジェクト名に英数字と _ 以外が含まれる: {o.name}")
        if o.name in names:
            errors.append(f"オブジェクト名が重複: {o.name}")
        names.add(o.name)
        if o.type == "MESH":
            is_col = o.name in c.colliders
            n = tris(o)
            if not is_col:
                total += n
                mats = [m for m in o.data.materials if m]
                if len(mats) != 1:
                    errors.append(f"{o.name}: マテリアルは 1 つだけにする（現在 {len(mats)}）")
                elif mats[0].name not in c.materials:
                    errors.append(f"{o.name}: sz.lib / sz.material / sz.baked_material 以外の材質 {mats[0].name}")
                if not o.data.uv_layers:
                    errors.append(f"{o.name}: UV がない")
            if any(abs(s - 1.0) > 1e-4 for s in o.scale):
                errors.append(f"{o.name}: scale が 1 ではない {tuple(o.scale)}（sz.apply_transform を使う）")
            if any(abs(a) > 1e-5 for a in o.rotation_euler):
                errors.append(f"{o.name}: rotation が 0 ではない（sz.apply_transform を使う）")
            lines.append(f"  {o.name:<40} {'collider' if is_col else n:>8}")
        elif o.type == "EMPTY" and o.name not in c.sockets and o != c.root:
            if any(abs(a) > 1e-5 for a in o.rotation_euler):
                errors.append(f"{o.name}: ピボット用 Empty の rotation は 0 にする（Unity で回転の基準になるため）")
    # ソケットに配置される Prefab のインスタンス名（Sock_ を除いた名前）も参照先として有効
    nested = {k[5:] for k, v in c.sockets.items() if v.get("prefab")}
    for comp in c.components:
        if comp["target"] not in names and comp["target"] not in nested:
            errors.append(f"component の target が存在しない: {comp['target']}")
        for r in comp["refs"]:
            if r["target"].startswith("prefab:"):
                continue
            for t in [x.strip() for x in r["target"].split(",") if x.strip()]:
                if t in names or t in nested:
                    continue
                if nested:
                    warn(f"{comp['type']}.{r['key']} の参照先 {t} はこのアセットに無い（ソケットの Prefab 内の名前なら問題なし）")
                else:
                    errors.append(f"component {comp['type']}.{r['key']} の参照先が存在しない: {t}")
    log("triangles:\n" + "\n".join(lines))
    log(f"TOTAL TRIANGLES = {total} / budget {tri_budget}")
    if tri_budget and total > tri_budget:
        errors.append(f"三角形数が予算超過: {total} > {tri_budget}")
    return errors, total


# ════════════════════════════════════════════════════════════════════════════
# プレビュー
# ════════════════════════════════════════════════════════════════════════════
def _world_bounds():
    mins = Vector((1e9, 1e9, 1e9))
    maxs = Vector((-1e9, -1e9, -1e9))
    for o in _export_objects():
        if o.type != "MESH" or o.name in _c().colliders:
            continue
        for v in o.bound_box:
            w = o.matrix_world @ Vector(v)
            mins = Vector(map(min, mins, w))
            maxs = Vector(map(max, maxs, w))
    return mins, maxs


def _preview_world():
    """照明と映り込みは同梱の室内 HDRI、カメラに映る背景は無彩色のグレー（評価の邪魔をしないため）。"""
    world = bpy.data.worlds.get("SZ_PreviewWorld") or bpy.data.worlds.new("SZ_PreviewWorld")
    world.use_nodes = True
    wn = world.node_tree
    wn.nodes.clear()
    env = wn.nodes.new("ShaderNodeTexEnvironment")
    hdr = os.path.join(bpy.utils.resource_path("LOCAL"), "datafiles", "studiolights", "world", "interior.exr")
    if os.path.exists(hdr):
        env.image = bpy.data.images.load(hdr, check_existing=True)
    light_bg = wn.nodes.new("ShaderNodeBackground")
    light_bg.inputs["Strength"].default_value = 0.8
    wn.links.new(env.outputs["Color"], light_bg.inputs["Color"])
    cam_bg = wn.nodes.new("ShaderNodeBackground")
    cam_bg.inputs["Color"].default_value = (0.18, 0.18, 0.18, 1.0)
    lp = wn.nodes.new("ShaderNodeLightPath")
    mix = wn.nodes.new("ShaderNodeMixShader")
    wn.links.new(lp.outputs["Is Camera Ray"], mix.inputs["Fac"])
    wn.links.new(light_bg.outputs["Background"], mix.inputs[1])
    wn.links.new(cam_bg.outputs["Background"], mix.inputs[2])
    wo = wn.nodes.new("ShaderNodeOutputWorld")
    wn.links.new(mix.outputs["Shader"], wo.inputs["Surface"])
    bpy.context.scene.world = world
    return world


def _look_at(cam, target):
    d = Vector(target) - cam.location
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def _render_previews(prev_dir, views=None, resolution=1024, samples=96):
    c = _c()
    scene = bpy.context.scene
    pcol = bpy.data.collections["SZ_Preview"]
    for o in bpy.data.collections["SZ_High"].objects:
        o.hide_render = True
    _preview_world()   # 照明・映り込み：同梱 HDRI（Unity の Reflection Probe 相当）、背景：グレー

    mins, maxs = _world_bounds()
    center = (mins + maxs) / 2
    size = max((maxs - mins).length, 0.05)
    radius = size / 2

    # 床（プレビューのみ。FBX には含めない）
    if not c.static and "SZ_PreviewFloor" not in bpy.data.objects:
        bm = bmesh.new()
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=size * 6)
        fl = bpy.data.objects.new("SZ_PreviewFloor", bpy.data.meshes.new("SZ_PreviewFloor"))
        bm.to_mesh(fl.data)
        bm.free()
        fl.location = (center.x, center.y, mins.z)
        fm = _principled_material("SZ_PreviewFloorMat", hex_lin("#8E908E"), 0.0, 0.35)
        fl.data.materials.append(fm)
        pcol.objects.link(fl)
    # キーライト
    if "SZ_PreviewKey" not in bpy.data.objects:
        ld = bpy.data.lights.new("SZ_PreviewKey", "AREA")
        ld.energy = 300 * max(radius, 0.3) ** 2
        ld.size = max(radius, 0.3) * 2
        lo = bpy.data.objects.new("SZ_PreviewKey", ld)
        lo.location = center + Vector((-1.5, -2.0, 2.5)) * max(radius, 0.3)
        _look_at(lo, center)
        lo.rotation_euler = (Vector(center) - lo.location).to_track_quat("-Z", "Y").to_euler()
        pcol.objects.link(lo)

    scene.render.resolution_x = resolution
    scene.render.resolution_y = resolution
    scene.cycles.samples = samples
    try:
        scene.cycles.use_denoising = True
        scene.cycles.denoiser = "OPENIMAGEDENOISE"
    except Exception:
        pass
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.render.image_settings.file_format = "PNG"

    cams = []
    if views is None:
        dist = radius / math.sin(math.radians(39.6 / 2)) * 1.15
        for nm, d in (("front34", (0.55, -1.0, 0.45)), ("back34", (-0.6, 1.0, 0.5))):
            cams.append((nm, tuple(center + Vector(d).normalized() * dist), tuple(center), 50.0))
    cams += c.preview_cams
    if c.static:
        scene.render.resolution_x, scene.render.resolution_y = 1600, 900

    paths = []
    for nm, loc, tgt, lens in cams:
        cd = bpy.data.cameras.new(f"SZ_Cam_{nm}")
        cd.lens = lens
        cd.clip_start = 0.01
        cd.clip_end = 500
        co = bpy.data.objects.new(f"SZ_Cam_{nm}", cd)
        pcol.objects.link(co)
        co.location = loc
        _look_at(co, tgt)
        scene.camera = co
        p = os.path.join(prev_dir, f"{c.asset}_{nm}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
        log(f"preview -> {p}")
    return paths


# ════════════════════════════════════════════════════════════════════════════
# 書き出し
# ════════════════════════════════════════════════════════════════════════════
def _rel(path, base):
    return os.path.relpath(path, base).replace(os.sep, "/")


def _write_manifest(asset_dir, baked_files, total_tris):
    c = _c()
    mats = []
    if c.category == "MaterialLibrary":
        # ライブラリの正式定義：全 SZ_* を出力（焼いたものはテクスチャ付き、それ以外は数値）
        for name, d in LIBRARY.items():
            f = baked_files.get(name, {})
            m = c.materials.get(name, {})
            mats.append(dict(name=name, library=True, surface=d.get("surface", "opaque"),
                             baseColor="#FFFFFF" if "baseMap" in f else d["base"],
                             metallic=round(m.get("avg_metallic", d["metallic"]), 3),
                             smoothness=1.0 if "metallicGlossMap" in f else 1 - d["roughness"],
                             alpha=d.get("alpha", 1.0),
                             emissionColor=d.get("emission", "") or "", emissionIntensity=d.get("intensity", 0.0),
                             emissionControlledByScript=d.get("scripted", False), doubleSided=False,
                             baseMap=_rel(f["baseMap"], asset_dir) if "baseMap" in f else "",
                             metallicGlossMap=_rel(f["metallicGlossMap"], asset_dir) if "metallicGlossMap" in f else "",
                             normalMap=_rel(f["normalMap"], asset_dir) if "normalMap" in f else "",
                             occlusionMap="", emissionMap=""))
    for name, m in ([] if c.category == "MaterialLibrary" else c.materials.items()):
        if m["kind"] == "library":
            d = LIBRARY[name]
            mats.append(dict(name=name, library=True, surface=d.get("surface", "opaque"),
                             baseColor=d["base"], metallic=d["metallic"], smoothness=1 - d["roughness"],
                             alpha=d.get("alpha", 1.0),
                             emissionColor=d.get("emission", "") or "", emissionIntensity=d.get("intensity", 0.0),
                             emissionControlledByScript=d.get("scripted", False), doubleSided=False,
                             baseMap="", metallicGlossMap="", normalMap="", occlusionMap="", emissionMap=""))
        elif m["kind"] == "numeric":
            mats.append(dict(name=name, library=False, surface=m["surface"], baseColor=m["base"],
                             metallic=m["metallic"], smoothness=1 - m["roughness"], alpha=m["alpha"],
                             emissionColor=m["emission"] or "", emissionIntensity=m["intensity"],
                             emissionControlledByScript=m["scripted"], doubleSided=m["double_sided"],
                             baseMap="", metallicGlossMap="", normalMap="", occlusionMap="", emissionMap=""))
        else:
            f = baked_files.get(name, {})
            mats.append(dict(name=name, library=False, surface=m["surface"], baseColor="#FFFFFF",
                             metallic=round(m.get("avg_metallic", 0.0), 3),
                             smoothness=1.0, alpha=m["alpha"],
                             emissionColor="#FFFFFF" if "emissionMap" in f else "",
                             emissionIntensity=m["emission_intensity"],
                             emissionControlledByScript=m["scripted"], doubleSided=m["double_sided"],
                             baseMap=_rel(f["baseMap"], asset_dir) if "baseMap" in f else "",
                             metallicGlossMap=_rel(f["metallicGlossMap"], asset_dir) if "metallicGlossMap" in f else "",
                             normalMap=_rel(f["normalMap"], asset_dir) if "normalMap" in f else "",
                             occlusionMap=_rel(f["occlusionMap"], asset_dir) if "occlusionMap" in f else "",
                             emissionMap=_rel(f["emissionMap"], asset_dir) if "emissionMap" in f else ""))
    manifest = dict(
        pipelineVersion=PIPELINE_VERSION,
        asset=c.asset, category=c.category, targetScene=c.target_scene, purpose=c.purpose,
        fbx="" if c.category == "MaterialLibrary" else f"{c.asset}.fbx", isStatic=c.static, generateLightmapUVs=c.static, triangles=total_tris,
        materials=mats,
        colliders=[dict(name=k, **v) for k, v in c.colliders.items()],
        sockets=[dict(name=k, **v) for k, v in c.sockets.items()],
        components=c.components,
        hierarchy=[dict(name=o.name, parent=o.parent.name) for o in _export_objects()
                   if o != c.root and o.parent is not None and o.parent != c.root],
        generatedAt=time.strftime("%Y-%m-%d %H:%M:%S"),
    )
    p = os.path.join(asset_dir, f"{c.asset}.sz.json")
    with open(p, "w", encoding="utf-8") as fp:
        json.dump(manifest, fp, ensure_ascii=False, indent=2)
    log(f"manifest -> {p}")


def _flatten_for_export():
    """
    Blender 3.6 の FBX 書き出し（bake_space_transform）は 2 段目以降の子の座標変換を誤るため、
    書き出し時は全オブジェクトをルート直下に並べる。本来の親子関係はマニフェストの hierarchy に記録し、
    Unity 側（SZAssetPipeline）がワールド位置を保ったまま組み直す。
    """
    c = _c()
    bpy.context.view_layer.update()
    for o in _export_objects():
        if o != c.root and o.parent is not None and o.parent != c.root:
            mw = o.matrix_world.copy()
            o.parent = c.root
            o.matrix_parent_inverse = Matrix.Identity(4)
            o.matrix_world = mw
    bpy.context.view_layer.update()


def _export_fbx(asset_dir):
    c = _c()
    objs = _export_objects()
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = c.root
    p = os.path.join(asset_dir, f"{c.asset}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=p, use_selection=True, object_types={"MESH", "EMPTY"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,   # 実測で Unity 側の回転が 0 になる組み合わせ
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_tspace=False,
        use_custom_props=False, add_leaf_bones=False, bake_anim=False,
        path_mode="STRIP", embed_textures=False)
    log(f"fbx -> {p}")


def _library_preview(prev_dir, samples):
    """各ライブラリ材質を 3×3 タイルで敷いた板と球に貼り、継ぎ目と質感を確認する。"""
    c = _c()
    pcol = bpy.data.collections["SZ_Preview"]
    names = [n for n, m in c.materials.items() if m["kind"] == "library_baked"]
    for i, n in enumerate(names):
        tile = LIBRARY[n]["tile_m"]
        bm = bmesh.new()
        bm.loops.layers.uv.new("UVMap")
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=0.9, calc_uvs=True)
        uv = bm.loops.layers.uv.active
        for f in bm.faces:
            for l in f.loops:
                l[uv].uv = l[uv].uv * 3.0
        me = bpy.data.meshes.new(f"Prev_{n}")
        bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new(f"Prev_{n}", me)
        o.location = ((i % 6) * 2.0, -(i // 6) * 2.4, 0)
        o.data.materials.append(bpy.data.materials[n])
        pcol.objects.link(o)
        bm = bmesh.new()
        bm.loops.layers.uv.new("UVMap")
        bmesh.ops.create_uvsphere(bm, u_segments=48, v_segments=24, radius=0.35, calc_uvs=True)
        me = bpy.data.meshes.new(f"PrevS_{n}")
        bm.to_mesh(me); bm.free()
        so = bpy.data.objects.new(f"PrevS_{n}", me)
        so.location = (o.location.x + 0.45, o.location.y - 0.45, 0.35)
        so.data.materials.append(bpy.data.materials[n])
        so.data.polygons.foreach_set("use_smooth", [True] * len(so.data.polygons))
        pcol.objects.link(so)
    for o in c.root.children_recursive:
        o.hide_render = True
    cols = min(len(names), 6)
    rows = max(1, math.ceil(len(names) / 6))
    center = Vector(((cols - 1) * 1.0, -(rows - 1) * 1.2, 0))
    span = max(cols * 2.0, rows * 2.4)
    c.preview_cams.append(("library", tuple(center + Vector((0, -0.55, 0.85)) * 1.0 + Vector((0, -span * 0.55, span * 0.85))),
                           tuple(center), 35.0))
    scene = bpy.context.scene
    paths = []
    _preview_world()
    scene.render.resolution_x, scene.render.resolution_y = 1800, 1200
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = "Filmic"
    for nm, loc, tgt, lens in c.preview_cams:
        cd = bpy.data.cameras.new(f"SZ_Cam_{nm}"); cd.lens = lens
        co = bpy.data.objects.new(f"SZ_Cam_{nm}", cd); pcol.objects.link(co)
        co.location = loc; _look_at(co, tgt); scene.camera = co
        p = os.path.join(prev_dir, f"{c.asset}_{nm}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
        log(f"preview -> {p}")
    return paths


def _auto_uv():
    """UV を持たないメッシュに自動で UV を与える（ライブラリ材質は実寸キューブ投影、その他は Smart UV）。"""
    c = _c()
    for o in _export_objects():
        if o.type != "MESH" or o.name in c.colliders or o.data.uv_layers or not o.data.materials:
            continue
        m = o.data.materials[0]
        if m and c.materials.get(m.name, {}).get("kind") == "library":
            uv_world(o, material=m.name)
        else:
            uv_unwrap(o)


def finish(tri_budget=0, preview=True, render_samples=96):
    """検証 → ベイク → マニフェスト → FBX → プレビュー → .blend 保存。エラーがあれば例外で止まる。"""
    c = _c()
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    _auto_uv()
    errors, total = _validate(tri_budget)
    if errors:
        for e in errors:
            print(f"[sz][ERROR] {e}", flush=True)
        raise RuntimeError(f"検証エラー {len(errors)} 件。上の [sz][ERROR] を修正してください。")

    asset_dir = _asset_dir()
    tex_dir = os.path.join(asset_dir, "Textures")
    prev_dir = os.path.join(TOOLS_DIR, "previews")
    blend_dir = os.path.join(TOOLS_DIR, "blend")
    for d in (asset_dir, tex_dir, prev_dir, blend_dir):
        os.makedirs(d, exist_ok=True)

    baked = {}
    for name, meta in c.materials.items():
        if meta["kind"] in ("baked", "library_baked"):
            baked[name] = _bake_material(name, meta, tex_dir)

    _write_manifest(asset_dir, baked, total)   # マニフェストを FBX より先に書く（Unity の取り込み順のため）
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(blend_dir, f"{c.asset}.blend"), copy=True)  # 親子関係を保った状態で保存
    if c.category == "MaterialLibrary":
        paths = _library_preview(prev_dir, render_samples) if preview else []
    else:
        _flatten_for_export()
        _export_fbx(asset_dir)
        paths = _render_previews(prev_dir, samples=render_samples) if preview else []

    log(f"DONE {c.asset}: {total} tris, {len(baked)} baked materials, "
        f"{len(c.warnings)} warnings, {time.time() - c.t0:.1f}s")
    for w in c.warnings:
        log(f"  warning: {w}")
    return paths
