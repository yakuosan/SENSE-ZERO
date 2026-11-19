# B01 検査用スイカ球体（TestWatermelon）
# 設計メモ
#   参考：計測機器の校正用の標準球、医療用の訓練模型（工業製品の「スイカ型の検査球体」。本物のスイカではない）
#   部品表（単位 m、原点は球体の中心。床から 0.5m の高さに置かれる前提で、台座は下に伸ばす）
#     Shell     幅 0.32 × 奥行き 0.32 × 高さ 0.28 の楕円球。四角形ベースの球（立方体を分割して球に投影）で、
#               ワイヤーフレームでも格子がきれいに読める。U_TestWatermelon_Shell 1024px。
#               ハイポリ：子午線方向の溝 12 本（幅 6mm × 深さ 2mm）。溝の間は白と暗灰の交互の帯（Object 座標の角度で塗り分け）
#     CoreBand  赤道の帯 幅 1cm（SZ_Accent0）
#     PoleCaps  上下の極のステンレスのキャップ φ3cm（SZ_SteelBrushed）
#     Pedestal  上端がカップ状の φ0.18 の支柱（SZ_PaintDarkGrey）と φ0.32 のベースプレート（SZ_RubberBlack）。床は原点の 0.5m 下
#   Unity 連携：Col_Shell（sphere, tag Watermelon。Raycast で当てるのでトリガーにしない）
#   三角形予算 3,000
import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
from mathutils import Matrix, Vector

ASSET = "TestWatermelon"
sz.begin(ASSET, category="Suikawari", target_scene="Game_Suikawari", purpose="スイカ割りの標的（検査球体）")

RX, RY, RZ = 0.16, 0.16, 0.14
FLOOR = -0.5


def quad_sphere(n, radii):
    """立方体の各面を n×n に分割し、球に投影してから楕円に伸ばす（四角形の流れが整った球）。"""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=n - 1, use_grid_fill=True)
    for v in bm.verts:
        p = v.co.normalized()
        v.co = Vector((p.x * radii[0], p.y * radii[1], p.z * radii[2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def lathe(profile, steps, closed=False):
    bm = bmesh.new()
    verts = [bm.verts.new((r, 0.0, z)) for r, z in profile]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    if closed:
        edges.append(bm.edges.new((verts[-1], verts[0])))
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=2 * math.pi, steps=steps, use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


# ─── 外殻 ───────────────────────────────────────────────────────────────
shell = sz.new_mesh("Shell", quad_sphere(11, (RX, RY, RZ)))
sz.smooth(shell, angle_deg=60, weighted=False)

shell_hi = sz.new_mesh("Shell_high", quad_sphere(40, (RX, RY, RZ)), high=True)
for k in range(12):          # 子午線の溝（閉じた立体を彫る）
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.006, 0.02, 0.36), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, RY - 0.002 + 0.01, 0), verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(2 * math.pi * k / 12, 3, "Z"))
    # 楕円の側面に沿わせるため、X 方向の半径に合わせて少し縮める（RX = RY なので回転だけでよい）
    sz.boolean(shell_hi, sz.new_mesh(f"Groove{k}", bm, high=True))
sz.smooth(shell_hi, angle_deg=40, weighted=False)
sz.bake_from(shell, shell_hi)

mat, nodes, links, bsdf, out = sz.baked_material("U_TestWatermelon_Shell", size=1024,
                                                 cage_extrusion=0.006, max_ray=0.015, ao_distance=0.03)


def m(op, a, b=None):
    n = nodes.new("ShaderNodeMath")
    n.operation = op
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            n.inputs[i].default_value = v
        else:
            links.new(v, n.inputs[i])
    return n.outputs[0]


tc = nodes.new("ShaderNodeTexCoord")
sep = nodes.new("ShaderNodeSeparateXYZ")
links.new(tc.outputs["Object"], sep.inputs["Vector"])
# 帯の番号 = floor(角度 / 30°)。溝は帯の境目（0°, 30°, ...）にあるので、溝で色が切り替わる
ang = m("ARCTAN2", sep.outputs["Y"], sep.outputs["X"])
idx = m("FLOOR", m("DIVIDE", m("ADD", ang, math.pi), 2 * math.pi / 12))
parity = m("MULTIPLY", m("FRACT", m("MULTIPLY", idx, 0.5)), 2.0)
mix = nodes.new("ShaderNodeMixRGB")
mix.inputs["Color1"].default_value = sz.hex_lin("#E8E8E4")
mix.inputs["Color2"].default_value = sz.hex_lin("#3A3C3E")
links.new(parity, mix.inputs["Fac"])
links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 0.40
bsdf.inputs["Metallic"].default_value = 0.0
yuzu = nodes.new("ShaderNodeTexNoise")
yuzu.inputs["Scale"].default_value = 330.0
yuzu.inputs["Detail"].default_value = 1.0
links.new(tc.outputs["Object"], yuzu.inputs["Vector"])
bump = nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.05
bump.inputs["Distance"].default_value = 0.0003
links.new(yuzu.outputs["Fac"], bump.inputs["Height"])
links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
sz.assign(shell, mat)
sz.assign(shell_hi, mat)
sz.uv_unwrap(shell)

# ─── 赤道の帯・極のキャップ ─────────────────────────────────────────────
band = sz.new_mesh("CoreBand", lathe([(RX + 0.0012, -0.005), (RX + 0.0016, 0.0), (RX + 0.0012, 0.005)], 48))
sz.smooth(band, angle_deg=60, weighted=False)
sz.assign(band, sz.lib("SZ_Accent0"))
bm = bmesh.new()
for s in (1, -1):
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.015, radius2=0.013, depth=0.004)
    bmesh.ops.translate(bm, vec=(0, 0, s * (RZ - 0.0005)), verts=r["verts"])
caps = sz.new_mesh("PoleCaps", bm)
sz.smooth(caps, angle_deg=40, weighted=False)
sz.assign(caps, sz.lib("SZ_SteelBrushed"))

# ─── 台座 ───────────────────────────────────────────────────────────────
cup_top = -RZ * 0.72                      # カップの縁（球の下側に触れる高さ）
ped = sz.new_mesh("Pedestal", lathe([(0.0, FLOOR + 0.012), (0.045, FLOOR + 0.012), (0.045, cup_top - 0.06),
                                      (0.09, cup_top - 0.005), (0.09, cup_top), (0.0, cup_top)], 24))
sz.bevel(ped, width=0.002, segments=1, angle_deg=40)
sz.smooth(ped, angle_deg=40)
sz.assign(ped, sz.lib("SZ_PaintDarkGrey"))
base = sz.new_mesh("BasePlate", lathe([(0.0, FLOOR), (0.16, FLOOR), (0.16, FLOOR + 0.012), (0.0, FLOOR + 0.012)], 32))
sz.smooth(base, angle_deg=40, weighted=False)
sz.assign(base, sz.lib("SZ_RubberBlack"))

# ─── 当たり判定 ─────────────────────────────────────────────────────────
sz.collider(sz.new_mesh("Shell", quad_sphere(3, (RX, RY, RZ))), shape="sphere", tag="Watermelon")

sz.preview_camera("product", (0.55, -0.75, 0.25), (0, 0, -0.15), 50.0)
sz.finish(tri_budget=3000, render_samples=96)
