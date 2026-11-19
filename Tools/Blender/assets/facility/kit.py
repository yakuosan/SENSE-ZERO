# F00 SenseZeroFacility：共通の造形関数
# 形はすべて bmesh で、ワールド座標に直接作る（オブジェクトの回転は 0）。
# 同じ材質の小さな部品は、名前ごとの「まとめ役」（geo）に足していき、最後に flush() で1つのオブジェクトにする。
import math
import bmesh
import bpy
from mathutils import Matrix, Vector
import sz_pipeline as sz
from facility import layout as L

_GEO = {}      # 名前 → dict(bm, mat, smooth, merge, col, high, parent)
_COL = {}      # 当たり判定の名前 → bmesh
_ORDER = []


def reset():
    _GEO.clear()
    _COL.clear()
    _ORDER.clear()


def geo(name, mat, smooth=None, merge=False, col=None, high=False, parent=None, collider=None):
    """名前 name のまとめ役の bmesh を返す（無ければ作る）。mat は材質オブジェクト。"""
    g = _GEO.get(name)
    if g is None:
        g = _GEO[name] = dict(bm=bmesh.new(), mat=mat, smooth=smooth, merge=merge,
                              col=list(col or []), high=high, parent=parent, collider=collider)
        _ORDER.append(name)
    return g["bm"]


def col(name):
    if name not in _COL:
        _COL[name] = bmesh.new()
    return _COL[name]


def _copy_into(dst, src):
    me = bpy.data.meshes.new("_tmp")
    src.to_mesh(me)
    dst.from_mesh(me)
    bpy.data.meshes.remove(me)


def flush():
    """まとめ役をオブジェクトにする。戻り値は 名前 → オブジェクト。"""
    out = {}
    for name in _ORDER:
        g = _GEO[name]
        bm = g["bm"]
        if not bm.verts:
            bm.free()
            continue
        loose = [v for v in bm.verts if not v.link_faces]
        if loose:
            bmesh.ops.delete(bm, geom=loose, context="VERTS")
        if g["merge"]:
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        for c in g["col"]:
            _copy_into(col(c), bm)
        o = sz.new_mesh(name, bm, parent=g["parent"], high=g["high"])
        if g["collider"]:
            sz.collider(o, shape=g["collider"])
            out[o.name] = o
            continue
        if g["mat"] is not None:
            sz.assign(o, g["mat"])
        if g["smooth"] is not None:
            sz.smooth(o, angle_deg=g["smooth"], weighted=False)
        out[name] = o
    for name, bm in _COL.items():
        o = sz.new_mesh(name, bm)
        sz.collider(o, shape="mesh")
        out["Col_" + name] = o
    reset()
    return out


# ════════════════════════════════════════════════════════════════════════════
# 基本形
# ════════════════════════════════════════════════════════════════════════════
def _xf(bm, verts, M):
    if M is not None:
        bmesh.ops.transform(bm, verts=verts, matrix=M)


def box(bm, mn, mx, M=None):
    """最小・最大の角で指定する箱（局所座標）。M で局所 → ワールドに移す。"""
    r = bmesh.ops.create_cube(bm, size=1.0)
    size = [mx[i] - mn[i] for i in range(3)]
    cen = [(mx[i] + mn[i]) / 2 for i in range(3)]
    bmesh.ops.scale(bm, vec=size, verts=r["verts"])
    bmesh.ops.translate(bm, vec=cen, verts=r["verts"])
    _xf(bm, r["verts"], M)
    return r["verts"]


def boxc(bm, size, center, M=None):
    h = [s / 2 for s in size]
    return box(bm, [center[i] - h[i] for i in range(3)], [center[i] + h[i] for i in range(3)], M)


def prism(bm, pts, z0, z1, M=None):
    """XY の多角形（反時計回り）を z0〜z1 に押し出した立体。"""
    bot = [bm.verts.new((x, y, z0)) for x, y in pts]
    top = [bm.verts.new((x, y, z1)) for x, y in pts]
    n = len(pts)
    bm.faces.new(list(reversed(bot)))
    bm.faces.new(top)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    _xf(bm, bot + top, M)
    return bot + top


def cyl(bm, rad, z0, z1, seg=24, cx=0.0, cy=0.0, M=None, r2=None):
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=rad, radius2=rad if r2 is None else r2,
                              depth=z1 - z0)
    bmesh.ops.translate(bm, vec=(cx, cy, (z0 + z1) / 2), verts=r["verts"])
    _xf(bm, r["verts"], M)
    return r["verts"]


def lathe(bm, profile, seg, M=None):
    """(r, z) の断面を Z 軸まわりに回した回転体（閉じた断面なら閉じた立体）。"""
    tmp = bmesh.new()
    verts = [tmp.verts.new((rr, 0.0, z)) for rr, z in profile]
    edges = [tmp.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(tmp, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=2 * math.pi, steps=seg,
                   use_merge=True)
    bmesh.ops.remove_doubles(tmp, verts=tmp.verts, dist=1e-6)
    bmesh.ops.dissolve_degenerate(tmp, edges=tmp.edges, dist=1e-7)
    bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
    if M is not None:
        bmesh.ops.transform(tmp, verts=tmp.verts, matrix=M)
    _copy_into(bm, tmp)
    tmp.free()


def append(bm, src, M=None):
    """別の bmesh を、M で移してから足す（src は変えない）。"""
    tmp = src.copy()
    if M is not None:
        bmesh.ops.transform(tmp, verts=tmp.verts, matrix=M)
    _copy_into(bm, tmp)
    tmp.free()


def T(x, y, z):
    return Matrix.Translation((x, y, z))


def W(phi, x=0.0, y=0.0, z=0.0):
    """方位 φ の局所座標 → ワールド（平行移動つき）。"""
    return T(x, y, z) @ L.frame(phi)


# ════════════════════════════════════════════════════════════════════════════
# 円筒の壁（開口部つき）
# ════════════════════════════════════════════════════════════════════════════
def ring_wall(bm, r0, r1, z0, z1, openings=(), seg=180, faces="in,out,bot,top,cap", arc=None):
    """
    半径 r0〜r1、高さ z0〜z1 の円筒の壁。openings は (φ, 半幅 hu, 下端 zb, 上端 zt) のリスト。
    開口部の小口は、廊下の壁と同じ「u = ±hu の平面」になるように、内面と外面で角度を変える。
    """
    fs = set(faces.split(","))
    ops = []
    for phi, hu, zb, zt in openings:
        ai = math.degrees(math.asin(min(hu / r0, 0.999)))
        ao = math.degrees(math.asin(min(hu / r1, 0.999)))
        ops.append((phi % 360.0, ai, ao, zb, zt))

    def inside(a):
        for k, (phi, ai, ao, zb, zt) in enumerate(ops):
            dd = (a - phi + 180.0) % 360.0 - 180.0
            if abs(dd) < ai - 1e-6:
                return k
        return -1

    # 切れ目：等分の角度（開口部の中は除く）と、開口部の両端
    marks = []          # (角度, 内面の角度, 外面の角度, 端の種類: None / (k, ±1))
    step = 360.0 / seg
    for i in range(seg):
        a = i * step
        if inside(a) < 0:
            marks.append((a, a, a, None))
    for k, (phi, ai, ao, zb, zt) in enumerate(ops):
        marks.append(((phi - ai) % 360.0, (phi - ai) % 360.0, (phi - ao) % 360.0, (k, -1)))
        marks.append(((phi + ai) % 360.0, (phi + ai) % 360.0, (phi + ao) % 360.0, (k, +1)))
        n = max(2, int(2 * ai / step))
        for j in range(1, n):
            t = j / n
            marks.append(((phi - ai + 2 * ai * t) % 360.0, (phi - ai + 2 * ai * t) % 360.0,
                          (phi - ao + 2 * ao * t) % 360.0, (k, 0)))
    marks.sort(key=lambda m: m[0])

    def pt(rad, a, z):
        return bm.verts.new(L.polar(rad, a, z))

    def piece(m0, m1, za, zb_, cap0, cap1):
        a0i, a0o, a1i, a1o = m0[1], m0[2], m1[1], m1[2]
        if a1i < a0i:
            a1i += 360.0
        if a1o < a0o - 180.0:
            a1o += 360.0
        v = [pt(r0, a0i, za), pt(r0, a1i, za), pt(r1, a1o, za), pt(r1, a0o, za),
             pt(r0, a0i, zb_), pt(r0, a1i, zb_), pt(r1, a1o, zb_), pt(r1, a0o, zb_)]
        if "in" in fs:
            bm.faces.new((v[0], v[1], v[5], v[4]))      # 内面（中心を向く）
        if "out" in fs:
            bm.faces.new((v[3], v[7], v[6], v[2]))      # 外面
        if "bot" in fs:
            bm.faces.new((v[3], v[2], v[1], v[0]))      # 下面
        if "top" in fs:
            bm.faces.new((v[4], v[5], v[6], v[7]))      # 上面
        if "cap" not in fs:
            cap0 = cap1 = None
        if cap0:
            ca, cb = cap0
            w = [pt(r0, a0i, ca), pt(r1, a0o, ca), pt(r1, a0o, cb), pt(r0, a0i, cb)]
            bm.faces.new((w[0], w[3], w[2], w[1]))
        if cap1:
            ca, cb = cap1
            w = [pt(r0, a1i, ca), pt(r1, a1o, ca), pt(r1, a1o, cb), pt(r0, a1i, cb)]
            bm.faces.new((w[0], w[1], w[2], w[3]))

    n = len(marks)
    for i in range(n):
        m0, m1 = marks[i], marks[(i + 1) % n]
        k = -1
        mid = (m0[0] + ((m1[0] - m0[0]) % 360.0) / 2) % 360.0
        if arc is not None:
            # arc = (φ0, φ1)：この範囲の部分だけを作る（半円の壁など。範囲は −180〜180 で指定）
            mm = (mid + 180.0) % 360.0 - 180.0
            if not (arc[0] <= mm <= arc[1]):
                continue
        k = inside(mid)
        if k < 0:
            cap0 = cap1 = None
            if m0[3] and m0[3][1] == +1:
                kk = m0[3][0]
                cap0 = (max(z0, ops[kk][3]), min(z1, ops[kk][4]))
            if m1[3] and m1[3][1] == -1:
                kk = m1[3][0]
                cap1 = (max(z0, ops[kk][3]), min(z1, ops[kk][4]))
            if cap0 and cap0[1] <= cap0[0]:
                cap0 = None
            if cap1 and cap1[1] <= cap1[0]:
                cap1 = None
            piece(m0, m1, z0, z1, cap0, cap1)
        else:
            phi, ai, ao, zb, zt = ops[k]
            if zb > z0 + 1e-6:
                piece(m0, m1, z0, min(zb, z1), None, None)
            if zt < z1 - 1e-6:
                piece(m0, m1, max(zt, z0), z1, None, None)


def ring_joints(bm, rad, z0, z1, every_deg, skip=(), width=0.004, depth=0.0006, offset_deg=0.0):
    """円筒の内面に、縦の目地（細い帯）を等間隔に並べる。skip は (φ, 半角) のリスト。"""
    a = offset_deg
    while a < 360.0 - 1e-6:
        ok = all(abs((a - p + 180.0) % 360.0 - 180.0) > h for p, h in skip)
        if ok:
            M = W(a) @ T(0, rad - depth / 2, 0)
            box(bm, (-width / 2, -depth / 2, z0), (width / 2, depth / 2, z1), M)
        a += every_deg


# ════════════════════════════════════════════════════════════════════════════
# 文字（板に貼る薄い文字）
# ════════════════════════════════════════════════════════════════════════════
def text(bm, body, size, origin, right, up, extrude=0.0006, spacing=1.0):
    """文字を、右方向 right・上方向 up の平面に貼る（正面は right × up の向き）。"""
    cu = bpy.data.curves.new("_txt", "FONT")
    cu.body = body
    cu.size = size
    cu.extrude = extrude
    cu.resolution_u = 3
    cu.space_character = spacing
    cu.align_x, cu.align_y = "CENTER", "CENTER"
    ob = bpy.data.objects.new("_txt", cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.curves.remove(cu)
    tmp = bmesh.new()
    tmp.from_mesh(me)
    bpy.data.meshes.remove(me)
    bmesh.ops.remove_doubles(tmp, verts=tmp.verts, dist=1e-6)
    rv, uv = Vector(right).normalized(), Vector(up).normalized()
    nv = rv.cross(uv)
    M = Matrix(((rv.x, uv.x, nv.x, origin[0]), (rv.y, uv.y, nv.y, origin[1]),
                (rv.z, uv.z, nv.z, origin[2]), (0, 0, 0, 1)))
    bmesh.ops.translate(tmp, vec=(0, 0, extrude), verts=tmp.verts)   # 板の面から浮かせる
    bmesh.ops.transform(tmp, verts=tmp.verts, matrix=M)
    _copy_into(bm, tmp)
    tmp.free()


def facing_right(f):
    """f の向きを向いて立つ人の右手（水平）。"""
    f = Vector(f)
    return f.cross(Vector((0, 0, 1))).normalized()


# ════════════════════════════════════════════════════════════════════════════
# 繰り返し出てくる設備
# ════════════════════════════════════════════════════════════════════════════
_MATS = {}


def mat(key):
    """このアセットの固有材質（一度だけ作る）。"""
    if key in _MATS:
        return _MATS[key]
    A = "U_SenseZeroFacility_"
    if key == "Joint":
        m = sz.material(A + "Joint", base="#8C8E8C", roughness=0.6)
    elif key == "Guide":
        m = sz.material(A + "Guide", base="#E8EAEA", roughness=0.5, emission="#FFFFFF", intensity=0.9)
    elif key == "Cove":
        m = sz.material(A + "Cove", base="#F4F6F6", roughness=0.5, emission="#FFFFFF", intensity=2.0)
    elif key == "Shaft":
        # 加算合成なので地の色は黒（照らされた色は足さず、発光だけを足す）
        m = sz.material(A + "Shaft", base="#000000", emission="#FFFFFF", intensity=0.12,
                        surface="additive", double_sided=True)
        # プレビュー（Cycles）でも加算に見えるよう、透明＋発光にする（Unity 側はマニフェストの additive を使う）
        nt = m.node_tree
        outn = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        tr = nt.nodes.new("ShaderNodeBsdfTransparent")
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs["Strength"].default_value = 0.12
        add = nt.nodes.new("ShaderNodeAddShader")
        nt.links.new(tr.outputs[0], add.inputs[0])
        nt.links.new(em.outputs[0], add.inputs[1])
        nt.links.new(add.outputs[0], outn.inputs["Surface"])
        m.blend_method = "BLEND"
    elif key == "Observer":
        m, nodes, links, bsdf, out = sz.baked_material(A + "Observer", size=1024, cage_extrusion=0.004,
                                                       max_ray=0.012, ao_distance=0.03)
        _paint(nodes, links, bsdf, "#E8E8E4", 0.42)
    elif key == "Door":
        m, nodes, links, bsdf, out = sz.baked_material(A + "Door", size=2048, cage_extrusion=0.006,
                                                       max_ray=0.02, ao_distance=0.05)
        _paint(nodes, links, bsdf, "#E8E8E4", 0.42)
    elif key == "ScanGate":
        m, nodes, links, bsdf, out = sz.baked_material(A + "ScanGate", size=1024, cage_extrusion=0.01,
                                                       max_ray=0.04, ao_distance=0.08)
        _paint(nodes, links, bsdf, "#E8E8E4", 0.40)
    elif key == "Pillar":
        m, nodes, links, bsdf, out = sz.baked_material(A + "Pillar", size=1024, cage_extrusion=0.006,
                                                       max_ray=0.02, ao_distance=0.04)
        _paint(nodes, links, bsdf, "#E8E8E4", 0.40)
    elif key == "PillarTop":
        m, nodes, links, bsdf, out = sz.baked_material(A + "PillarTop", size=512, maps=("BaseColor", "MetallicSmoothness"),
                                                       emission_intensity=0.5)
        _pillar_top(nodes, links, bsdf)
    else:
        raise KeyError(key)
    _MATS[key] = m
    return m


def _paint(nodes, links, bsdf, base, rough):
    """白い粉体塗装（細かなゆず肌のバンプ。座標は Object = m）。"""
    tc = nodes.new("ShaderNodeTexCoord")
    yuzu = nodes.new("ShaderNodeTexNoise")
    yuzu.inputs["Scale"].default_value = 300.0
    yuzu.inputs["Detail"].default_value = 1.0
    links.new(tc.outputs["Object"], yuzu.inputs["Vector"])
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.05
    bump.inputs["Distance"].default_value = 0.0004
    links.new(yuzu.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Base Color"].default_value = sz.hex_lin(base)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = 0.0


def _pillar_top(nodes, links, bsdf):
    """黒いガラスの下で、ほのかに光る同心円の模様（中心ほど明るい）。"""
    bsdf.inputs["Base Color"].default_value = sz.hex_lin("#040506")
    bsdf.inputs["Roughness"].default_value = 0.05
    tc = nodes.new("ShaderNodeTexCoord")
    sep = nodes.new("ShaderNodeSeparateXYZ")
    links.new(tc.outputs["Object"], sep.inputs["Vector"])
    # 半径 = sqrt(x² + y²)（Object 座標の原点は、アセットの原点 = 端末の中心の真下）
    mx = nodes.new("ShaderNodeMath"); mx.operation = "MULTIPLY"
    links.new(sep.outputs["X"], mx.inputs[0]); links.new(sep.outputs["X"], mx.inputs[1])
    my = nodes.new("ShaderNodeMath"); my.operation = "MULTIPLY"
    links.new(sep.outputs["Y"], my.inputs[0]); links.new(sep.outputs["Y"], my.inputs[1])
    ad = nodes.new("ShaderNodeMath"); ad.operation = "ADD"
    links.new(mx.outputs[0], ad.inputs[0]); links.new(my.outputs[0], ad.inputs[1])
    rr = nodes.new("ShaderNodeMath"); rr.operation = "SQRT"
    links.new(ad.outputs[0], rr.inputs[0])
    # 同心円：sin(r × 2π / 0.03) を細い線にする
    k = nodes.new("ShaderNodeMath"); k.operation = "MULTIPLY"; k.inputs[1].default_value = 2 * math.pi / 0.03
    links.new(rr.outputs[0], k.inputs[0])
    s = nodes.new("ShaderNodeMath"); s.operation = "SINE"
    links.new(k.outputs[0], s.inputs[0])
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.9
    ramp.color_ramp.elements[0].color = (0, 0, 0, 1)
    ramp.color_ramp.elements[1].position = 0.98
    ramp.color_ramp.elements[1].color = (1, 1, 1, 1)
    links.new(s.outputs[0], ramp.inputs["Fac"])
    # 中心ほど明るく、外周は消える
    fall = nodes.new("ShaderNodeMapRange")
    fall.inputs["From Min"].default_value = 0.17
    fall.inputs["From Max"].default_value = 0.02
    links.new(rr.outputs[0], fall.inputs["Value"])
    mul = nodes.new("ShaderNodeMixRGB"); mul.blend_type = "MULTIPLY"; mul.inputs["Fac"].default_value = 1.0
    links.new(ramp.outputs["Color"], mul.inputs["Color1"])
    links.new(fall.outputs["Result"], mul.inputs["Color2"])
    tint = nodes.new("ShaderNodeMixRGB"); tint.blend_type = "MULTIPLY"; tint.inputs["Fac"].default_value = 1.0
    tint.inputs["Color2"].default_value = (0.85, 0.9, 1.0, 1.0)
    links.new(mul.outputs["Color"], tint.inputs["Color1"])
    links.new(tint.outputs["Color"], bsdf.inputs["Emission"])
    bsdf.inputs["Emission Strength"].default_value = 1.0


# ─── 観測ユニット ───────────────────────────────────────────────────────
_OBS_HIGH = None


def _observer_high():
    """筐体のハイポリ（縦スリット 36 本と下面のビス）。一度だけ作り、各ユニットへ複製する。原点は筐体の上面の中心。"""
    global _OBS_HIGH
    if _OBS_HIGH is not None:
        return _OBS_HIGH
    RH, HH = 0.12, 0.10
    prof = [(0.0, 0.0), (RH - 0.002, 0.0)]
    prof += [(RH - 0.002 + 0.002 * math.sin(a), -0.002 + 0.002 * math.cos(a))
             for a in [math.pi / 2 * i / 4 for i in range(1, 5)]]
    prof += [(RH - 0.006 + 0.006 * math.cos(a), -HH + 0.006 - 0.006 * math.sin(a))
             for a in [math.pi / 2 * i / 8 for i in range(0, 9)]]
    prof += [(0.0, -HH)]
    hi = bmesh.new()
    lathe(hi, prof, 144)
    me = bpy.data.meshes.new("_obs_hi")
    hi.to_mesh(me)
    hi.free()
    ob = bpy.data.objects.new("_obs_hi", me)
    bpy.context.scene.collection.objects.link(ob)
    for i in range(36):
        cb = bmesh.new()
        boxc(cb, (0.002, 0.008, 0.05), (0, RH + 0.001, -HH / 2))
        bmesh.ops.rotate(cb, verts=cb.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(2 * math.pi * i / 36, 3, "Z"))
        cme = bpy.data.meshes.new("_cut")
        cb.to_mesh(cme)
        cb.free()
        cut = bpy.data.objects.new("_cut", cme)
        bpy.context.scene.collection.objects.link(cut)
        m = ob.modifiers.new("b", "BOOLEAN")
        m.operation = "DIFFERENCE"
        m.object = cut
        m.solver = "EXACT"
        sz.apply_modifiers(ob)
        bpy.data.objects.remove(cut, do_unlink=True)
        bpy.data.meshes.remove(cme)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    for i in range(3):
        a = 2 * math.pi * i / 3 + math.pi / 6
        cyl(bm, 0.0035, -HH - 0.0006, -HH + 0.001, seg=16, cx=0.108 * math.cos(a), cy=0.108 * math.sin(a))
    bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.meshes.remove(me)
    _OBS_HIGH = bm
    return bm


def observer(M, pipe=0.15, bracket=0.0):
    """
    観測ユニット1台。M は取り付け面の中心（ローカル +Z が天井側、+Y が正面）。
    bracket > 0 のとき、壁付けのブラケット（ローカル −Y の壁から、長さ bracket のアーム）を付ける。
    """
    RH, HH, RD = 0.12, 0.10, 0.10
    mounts = geo("Observer_Mounts", sz.lib("SZ_SteelBrushed"), smooth=40)
    top = -pipe
    cyl(mounts, 0.11, -0.01, 0.0, seg=20, M=M)
    cyl(mounts, 0.015, top, -0.01, seg=12, M=M)
    if bracket > 0:
        box(mounts, (-0.02, -bracket, -0.04), (0.02, 0.0, 0.0), M)
        box(mounts, (-0.08, -bracket - 0.01, -0.12), (0.08, -bracket, 0.06), M)
    # 筐体（ローポリ）
    prof = [(0.0, 0.0), (RH - 0.002, 0.0), (RH, -0.002), (RH, -HH + 0.006), (RH - 0.0018, -HH + 0.0018),
            (RH - 0.006, -HH), (0.0, -HH)]
    hb = geo("Observer_Housings", mat("Observer"), smooth=40)
    lathe(hb, prof, 24, M=M @ T(0, 0, top))
    hh = geo("Observer_Housings_high", mat("Observer"), smooth=35, high=True)
    append(hh, _observer_high(), M @ T(0, 0, top))
    zb = top - HH
    gk = geo("Observer_Gaskets", sz.lib("SZ_RubberBlack"), smooth=40)
    lathe(gk, [(RD - 0.002, zb + 0.0005), (RD + 0.004, zb + 0.0005), (RD + 0.004, zb - 0.005),
               (RD - 0.002, zb - 0.005), (RD - 0.002, zb + 0.0005)], 20, M=M)
    zc = zb - 0.005
    dm = geo("Observer_Domes", sz.lib("SZ_GlassObservation"), smooth=60)
    lathe(dm, [(RD * math.cos(a), zc - RD * math.sin(a)) for a in [math.pi / 2 * i / 5 for i in range(6)]], 20, M=M)
    lp = geo("Observer_Lamps", sz.lib("SZ_EmitSignal"))
    cyl(lp, 0.003, zb - 0.0012, zb, seg=10, cy=0.110, M=M)


# ─── 天井の埋め込みライン照明 ───────────────────────────────────────────
def line_lamp(M, length=1.2, width=0.12):
    """M はライトの中心（天井面）。長辺はローカル Y。"""
    hl, hw = length / 2, width / 2
    body = geo("Lamp_Bodies", sz.lib("SZ_PaintWhite"))
    box(body, (-hw - 0.015, -hl - 0.015, -0.006), (hw + 0.015, hl + 0.015, 0.0), M)     # 縁（天井面から 6mm）
    cover = geo("Lamp_Covers", sz.lib("SZ_EmitWhite"))
    box(cover, (-hw, -hl + 0.02, -0.004), (hw, hl - 0.02, -0.0058 - 0.0004), M)        # 縁より 0.4mm 下（引っ込んだ発光面の段差）
    caps = geo("Lamp_Caps", sz.lib("SZ_PlasticWhite"))
    for s in (-1, 1):
        y0, y1 = (hl - 0.02, hl) if s > 0 else (-hl, -hl + 0.02)
        box(caps, (-hw, y0, -0.0075), (hw, y1, -0.0005), M)


# ─── 手すり ─────────────────────────────────────────────────────────────
def handrail(M, v0, v1, z=0.9, wall_u=1.0, off=0.07, pitch=1.5):
    """右の壁（u = wall_u）沿いの手すり。M は廊下の局所座標 → ワールド。端は壁へ曲げ戻す。"""
    rr = 0.0175
    u = wall_u - off
    hb = geo("Handrails", sz.lib("SZ_SteelBrushed"), smooth=50)
    # 管：v 方向の 12 角形の筒
    seg = 12
    ring0, ring1 = [], []
    for k in range(seg):
        a = 2 * math.pi * k / seg
        du, dz = rr * math.cos(a), rr * math.sin(a)
        ring0.append(hb.verts.new((u + du, v0, z + dz)))
        ring1.append(hb.verts.new((u + du, v1, z + dz)))
    for k in range(seg):
        j = (k + 1) % seg
        hb.faces.new((ring0[k], ring0[j], ring1[j], ring1[k]))
    _xf(hb, ring0 + ring1, M)
    # 端部：壁へ曲げ戻す（u 方向の短い筒）
    for vv in (v0, v1):
        rb = bmesh.ops.create_cone(hb, cap_ends=True, segments=seg, radius1=rr, radius2=rr, depth=off + rr)
        bmesh.ops.rotate(hb, verts=rb["verts"], cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, "Y"))
        bmesh.ops.translate(hb, vec=(u + (off + rr) / 2 - rr / 2 + 0.0, vv, z), verts=rb["verts"])
        _xf(hb, rb["verts"], M)
    # ブラケット
    n = int((v1 - v0) / pitch)
    for k in range(1, n + 1):
        vv = v0 + k * (v1 - v0) / (n + 1)
        box(hb, (u, vv - 0.006, z - 0.05), (wall_u, vv + 0.006, z - 0.012), M)
        box(hb, (wall_u - 0.006, vv - 0.03, z - 0.08), (wall_u, vv + 0.03, z - 0.0), M)


# ─── 薄いプレート（刻印つき）───────────────────────────────────────────
def plate(center, normal, w, h, body, size, thick=0.004):
    """壁に付けるステンレスのプレートと、暗灰の文字。normal は壁から外へ向く方向。"""
    n = Vector(normal).normalized()
    f = -n                          # 見る人が向く方向
    right = facing_right(f)
    up = Vector((0, 0, 1))
    c = Vector(center)
    pb = geo("Plates", sz.lib("SZ_SteelBrushed"))
    M = Matrix(((right.x, n.x, 0, c.x), (right.y, n.y, 0, c.y), (0, 0, 1, c.z), (0, 0, 0, 1)))
    box(pb, (-w / 2, 0.0, -h / 2), (w / 2, thick, h / 2), M)
    tb = geo("PlateText", sz.lib("SZ_PaintDarkGrey"))
    text(tb, body, size, c + n * thick, right, up, extrude=0.0004)
