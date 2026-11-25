# 《筑天》碎块：高模烘焙到低模（游戏用）。
#   高模 = pieces_hd.py 的精模（全部雕刻 + 做旧 + 顶点色积灰），只当烘焙源；
#   低模 = 只保留撑起轮廓的大结构，布尔并集成一个封闭整体（几十～一千多个三角面），逐块做破面检查；
#   烘焙 = 颜色（三维程序化石材 × 积灰水渍彩绘 × 边角磨亮）、粗糙度、切线空间法线，各 1024²。
# 产出：<OUT>/<name>.glb（低模 + 贴图，Three.js / Unity 共用）、<OUT>/tex/<name>_{albedo,rough,normal}.png、<OUT>/report.txt
# 用法：Blender -b --factory-startup -P pieces_lod.py -- <输出目录> [形状,逗号分隔]
import bpy, bmesh, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
G = {'__name__': 'lib'}
exec(open(os.path.join(HERE, 'pieces_hd.py')).read(), G)
U, B, box, prism_xy, prism_zy, lathe, torus, link = (G[k] for k in ('U', 'B', 'box', 'prism_xy', 'prism_zy', 'lathe', 'torus', 'link'))
build, finish, vertex_colors, reset, SIZES, ERODE, apply = (G[k] for k in ('build', 'finish', 'vertex_colors', 'reset', 'SIZES', 'ERODE', 'apply'))
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]; ONLY = set(argv[1].split(',')) if len(argv) > 1 and argv[1] else None
TEX = os.path.join(OUT, 'tex'); os.makedirs(TEX, exist_ok=True)
RES = 2048
SS = {}
exec(open(os.path.join(HERE, 'stone_shader.py')).read(), SS)   # 多层细节石材（只用于烘焙）

# 每种形状的石材（和 Three.js 的 byShape 一致）
STONE = {'wellrim': 'marble', 'laurel': 'gold', 'brazier': 'gold', 'column': 'marble', 'capital': 'marble', 'keystone': 'marble', 'slab': 'marble', 'bar': 'travertine', 'pillar': 'travertine',
         'cube': 'limestone', 'lcorner': 'limestone', 'corbel': 'limestone', 'arch': 'sandstone', 'zbrick': 'sandstone', 'stair': 'sandstone',
         'wedge': 'terracotta', 'dome': 'bronze', 'orb': 'gold'}
METAL = {'bronze': 0.35, 'gold': 1.0}

# ───────── 低模：保留轮廓结构（真实几何），只把 < 2 mm 的细浮雕交给法线贴图 ─────────
def _patch_low():
    """把 pieces_hd 的基本体换成低分段版本；小装饰（花瓣、水滴饰、卵饰、肋珠）直接跳过"""
    import bmesh as _bm
    hd_lathe, hd_torus = G['lathe'], G['torus']
    def lathe_low(cx, cz, prof, parts, seg=72, rfun=None):
        if len(prof) > 12 and seg < 120:   # 圆柱收分那种细密截面：抽稀（大圆环类布景件 seg ≥ 120，截面原样保留）
            keep = [prof[0]] + prof[1:-1][::5] + [prof[-1]]
            prof = keep
        seg2 = 60 if rfun else (96 if seg >= 120 else min(seg, 24))   # 有凹槽的柱身留 60 段（20 条凹槽要看得出），其余 24 段
        return hd_lathe(cx, cz, prof, parts, seg=seg2, rfun=rfun)
    def ellipsoid_low(c, r, parts, rot=None):
        if max(r) < 0.12: return            # 小浮雕：交给法线贴图
        bm = _bm.new(); _bm.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=1)
        m = Matrix.Diagonal((r[0] * U, r[2] * U, r[1] * U, 1))
        if rot: m = rot @ m
        _bm.ops.transform(bm, matrix=Matrix.Translation(B(*c)) @ m, verts=bm.verts)
        me = bpy.data.meshes.new('e'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))
    def torus_low(c, R, r, parts, axis='y', scale=(1, 1, 1)):
        bm = _bm.new(); seg, side = max(16, int(R * 16)), 5   # 大圆环多给段数
        vs = []
        for i in range(seg):
            a = 2 * math.pi * i / seg; row = []
            for j in range(side):
                b2 = 2 * math.pi * j / side
                p = Vector(((R + r * math.cos(b2)) * math.cos(a), r * math.sin(b2), (R + r * math.cos(b2)) * math.sin(a)))
                if axis == 'z': p = Vector((p.x, p.z, -p.y))
                if axis == 'x': p = Vector((p.y, p.x, p.z))
                row.append(bm.verts.new(B(c[0] + p.x, c[1] + p.y, c[2] + p.z)))
            vs.append(row)
        for i in range(seg):
            for j in range(side):
                bm.faces.new((vs[i][j], vs[(i + 1) % seg][j], vs[(i + 1) % seg][(j + 1) % side], vs[i][(j + 1) % side]))
        _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new('t'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))
    def spiral_low(center, r0, turns, tube, parts, axis='z', sign=1, shrink=0.55):
        cu = bpy.data.curves.new('sp', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = tube * U; cu.bevel_resolution = 0; cu.use_fill_caps = True
        sp = cu.splines.new('POLY'); n = max(8, int(turns * 12)); sp.points.add(n - 1)
        for i in range(n):
            t = i / (n - 1); a = sign * t * turns * 2 * math.pi; rr = r0 * (1 - shrink * t)
            p = (center[0] + rr * math.cos(a), center[1] + rr * math.sin(a), center[2]) if axis == 'z' else (center[0], center[1] + rr * math.sin(a), center[2] + rr * math.cos(a))
            sp.points[i].co = (*B(*p), 1)
        ob = bpy.data.objects.new('sp', cu); bpy.context.scene.collection.objects.link(ob)
        me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(ob)
        bm = _bm.new(); bm.from_mesh(me); _bm.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6); bm.to_mesh(me); bm.free()
        parts.append(link(me, 'part'))
    def spiral_none(*a, **k): return   # 螺旋凸起不到 2 mm：只靠法线贴图（低模四棱管和高模圆管对不上，烘焙会出交叉纹）
    G['lathe'], G['ellipsoid'], G['torus'], G['spiral'] = lathe_low, ellipsoid_low, torus_low, spiral_none
    G['ARCH_GAP'] = -0.3
    G['DETAIL'] = False
    return hd_lathe, G['ellipsoid'], hd_torus

HD_FUNCS = {k: G[k] for k in ('lathe', 'ellipsoid', 'torus', 'spiral')}   # leaf() 自己看 DETAIL 决定分段

def low_build(name):
    """低模 = 同一份 build()，换成低分段基本体，再并成一个封闭整体、加几处磕缺"""
    _patch_low()
    try:
        if name == 'orb':
            P = []
            bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=0.45 * U); bmesh.ops.translate(bm, verts=bm.verts, vec=B(0.5, 0.5, 0.5))
            me = bpy.data.meshes.new('orb'); bm.to_mesh(me); bm.free(); P.append(link(me, 'part'))
            G['torus']((0.5, 0.5, 0.5), 0.47, 0.03, P); G['torus']((0.5, 0.5, 0.5), 0.47, 0.025, P, axis='z'); G['torus']((0.5, 0.5, 0.5), 0.47, 0.025, P, axis='x')
        else:
            P = [p for p in build(name) if p is not None]
    finally:
        G.update(HD_FUNCS); G['ARCH_GAP'] = 0.45; G['DETAIL'] = True
    return P

def low_chips(ob, size, seed, n=4):
    """低模也带几处真实的磕角（轮廓上看得见），用低分段碎石做布尔减"""
    import random as _r
    _r.seed(seed); sx, sy, sz = size
    col = bpy.data.collections.new('lchips'); bpy.context.scene.collection.children.link(col)
    for i in range(n):
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1)
        r = _r.uniform(0.07, 0.12)
        x = _r.choice([0, sx]); z = _r.choice([0, sz]); y = _r.uniform(0.15, sy - 0.15) if sy > 0.4 else sy * 0.5
        bmesh.ops.transform(bm, matrix=Matrix.Translation(B(x, y, z)) @ Matrix.Diagonal((r * U, r * U, r * U * 1.4, 1)), verts=bm.verts)
        me = bpy.data.meshes.new('c'); bm.to_mesh(me); bm.free(); co = bpy.data.objects.new('c', me); col.objects.link(co)
    m = ob.modifiers.new('ch', 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.operand_type = 'COLLECTION'; m.collection = col
    try: m.solver = 'MANIFOLD'
    except Exception: m.solver = 'EXACT'
    apply(ob, m)
    for o in list(col.objects): bpy.data.objects.remove(o)
    bpy.data.collections.remove(col)

# ───────── （旧）极简低模，保留作对照 ─────────
def low_parts(name):
    P = []
    if name in ('cube', 'bar'): box(0, 0, 0, *SIZES[name], P) if False else box(0, 0, 0, SIZES[name][0], SIZES[name][1], SIZES[name][2], P)
    elif name == 'slab':
        prism_zy([(0, 0), (2, 0), (2, 0.3), (2, 0.38), (1.96, 0.42), (1.96, 0.5), (0.04, 0.5), (0.04, 0.42), (0, 0.38), (0, 0.3)], 0, 3, P)
    elif name == 'lcorner':
        prism_xy_l = None
        bm_pts = [(0, 0), (2, 0), (2, 1), (1, 1), (1, 2), (0, 2)]
        # 平面 L（x, z）沿高度挤出：用两块盒子并集
        box(0, 0, 0, 2, 1, 1, P); box(0, 0, 1, 1, 1, 2, P)
    elif name == 'zbrick':
        prism_xy([(0, 0), (2, 0), (2, 0.5), (3, 0.5), (3, 1), (1, 1), (1, 0.5), (0, 0.5)], 0, 1, P)
    elif name == 'pillar':
        box(0, 0, 0, 1, 0.24, 1, P); box(0.1, 0.2, 0.1, 0.9, 1.78, 0.9, P); box(0, 1.74, 0, 1, 2, 1, P)
    elif name == 'column':
        box(0, 0, 0, 1, 0.12, 1, P)
        prof = [(0, 0.1), (0.47, 0.1), (0.49, 0.15), (0.45, 0.22), (0.41, 0.26), (0.45, 0.3), (0.41, 0.36)]
        h0, h1 = 0.36, 2.86
        for k in range(1, 7):
            t = k / 6; prof.append((0.385 * (1 + 0.035 * math.sin(math.pi * t)) - 0.045 * t, h0 + (h1 - h0) * t))
        prof += [(0.4, 2.87), (0.38, 2.9), (0.42, 3.0), (0, 3.0)]
        lathe(0.5, 0.5, prof, P, seg=24)
    elif name == 'capital':
        lathe(1, 1, [(0, 0), (0.4, 0), (0.4, 0.08), (0.37, 0.12), (0.4, 0.2), (0.55, 0.3), (0.68, 0.45), (0.7, 0.5), (0, 0.5)], P, seg=24)
        box(0.15, 0.48, 0.15, 1.85, 0.78, 1.85, P)
        for x in (0.25, 1.75):
            bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.26 * U, radius2=0.26 * U, depth=1.96 * U)
            bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
            bmesh.ops.translate(bm, verts=bm.verts, vec=B(x, 0.5, 1))
            me = bpy.data.meshes.new('vol'); bm.to_mesh(me); bm.free(); P.append(link(me, 'part'))
        box(0, 0.76, 0, 2, 1, 2, P)
    elif name == 'corbel':
        prism_xy([(0, 0), (1, 0), (1, 0.55), (1.1, 0.72), (1.35, 0.86), (1.6, 0.94), (2, 1.0), (2, 1.5), (0, 1.5)], 0, 1, P)
    elif name == 'arch':
        cx, ri = 1.5, 0.6
        pts = [(0, 0), (0.9, 0)] + [(cx + ri * math.cos(math.pi - math.pi * k / 16), ri * math.sin(math.pi - math.pi * k / 16)) for k in range(1, 16)] + [(2.1, 0), (3, 0), (3, 1), (0, 1)]
        prism_xy(pts, 0, 1, P)
    elif name == 'stair':
        prism_xy([(0, 0), (3, 0), (3, 1.5), (2, 1.5), (2, 1), (1, 1), (1, 0.5), (0, 0.5)], 0, 1, P)
    elif name == 'wedge':
        prism_xy([(0, 0), (2, 0), (2, 0.13), (0, 1)], 0, 1, P)
    elif name == 'keystone':
        prism_xy([(0.3, 0), (1.1, 0), (1.4, 1), (0, 1)], 0, 1, P)
    elif name == 'dome':
        lathe(1, 1, [(0, 0), (1, 0), (1, 0.08)] + [(0.95 * math.cos(math.radians(a)), 0.1 + 0.82 * math.sin(math.radians(a))) for a in range(10, 90, 10)] + [(0.1, 0.92), (0.1, 0.97), (0.06, 1.0), (0, 1.0)], P, seg=24)
    elif name == 'orb':
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=0.45 * U); bmesh.ops.translate(bm, verts=bm.verts, vec=B(0.5, 0.5, 0.5))
        me = bpy.data.meshes.new('orb'); bm.to_mesh(me); bm.free(); P.append(link(me, 'part'))
    return P

def union(P, name):
    base = P[0]
    if len(P) > 1:
        col = bpy.data.collections.new('uni'); bpy.context.scene.collection.children.link(col)
        for o in P[1:]:
            bpy.context.scene.collection.objects.unlink(o); col.objects.link(o)
        m = base.modifiers.new('u', 'BOOLEAN'); m.operation = 'UNION'; m.operand_type = 'COLLECTION'; m.collection = col
        try: m.solver = 'MANIFOLD'
        except Exception: m.solver = 'EXACT'
        apply(base, m)
        for o in list(col.objects): bpy.data.objects.remove(o)
        bpy.data.collections.remove(col)
    base.name = name + '_low'
    bm = bmesh.new(); bm.from_mesh(base.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(base.data); bm.free()
    base.data.set_sharp_from_angle(angle=math.radians(38))
    return base

def check(ob):
    """破面检查：非流形边、退化面、零长边、法线朝里、松散点"""
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.normal_update()
    nm = sum(1 for e in bm.edges if not e.is_manifold)
    deg = sum(1 for f in bm.faces if f.calc_area() < 1e-10)
    loose = sum(1 for v in bm.verts if not v.link_faces)
    # 法线朝外：体积为正
    vol = bm.calc_volume(signed=True)
    tris = sum(len(f.verts) - 2 for f in bm.faces)
    bm.free()
    return {'tris': tris, 'nonmanifold': nm, 'degenerate': deg, 'loose': loose, 'inside_out': vol < 0}

def unwrap(ob):
    for o in list(bpy.data.objects): o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    with bpy.context.temp_override(active_object=ob, object=ob, selected_objects=[ob], edit_object=ob):
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(50), island_margin=0.008, area_weight=0.0, scale_to_bounds=True)
        try:   # 紧凑排布：允许旋转、按实际形状排（同样分辨率下每个面分到更多像素）
            bpy.ops.uv.pack_islands(rotate=True, margin=0.008, shape_method='CONCAVE')   # 岛间留 16 像素（2048 下）
        except TypeError:
            bpy.ops.uv.pack_islands(rotate=True, margin=0.008)
        bpy.ops.object.mode_set(mode='OBJECT')

# ───────── 程序化石材（三维，按物体坐标采样 → 烘焙无接缝）─────────
def stone_material(kind):
    mat = bpy.data.materials.new('bake_' + kind); mat.use_nodes = True
    nt = mat.node_tree; N = nt.nodes; L = nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial')
    tc = N.new('ShaderNodeTexCoord')
    sc = N.new('ShaderNodeVectorMath'); sc.operation = 'SCALE'; sc.inputs[3].default_value = 20.0   # 1 单位 = 5 cm
    L.new(tc.outputs['Object'], sc.inputs[0]); P = sc.outputs[0]
    def noise(scale, detail=6, rough=0.55, dist=0.0, w=None):
        n = N.new('ShaderNodeTexNoise'); n.noise_dimensions = '3D'; n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
        n.inputs['Roughness'].default_value = rough; n.inputs['Distortion'].default_value = dist; L.new(w or P, n.inputs['Vector']); return n.outputs['Fac']
    def ramp(fac, stops):
        r = N.new('ShaderNodeValToRGB'); cr = r.color_ramp
        cr.elements[0].position, cr.elements[0].color = stops[0][0], (*stops[0][1], 1)
        cr.elements[1].position, cr.elements[1].color = stops[-1][0], (*stops[-1][1], 1)
        for pos, c in stops[1:-1]: e = cr.elements.new(pos); e.color = (*c, 1)
        L.new(fac, r.inputs['Fac']); return r.outputs['Color']
    def mix(a, b, fac, mode='MIX'):
        m = N.new('ShaderNodeMix'); m.data_type = 'RGBA'; m.blend_type = mode
        L.new(fac, m.inputs['Factor']) if not isinstance(fac, float) else m.inputs['Factor'].__setattr__('default_value', fac)
        L.new(a, m.inputs[6]); L.new(b, m.inputs[7]); return m.outputs[2]
    def val(v): n = N.new('ShaderNodeValue'); n.outputs[0].default_value = v; return n.outputs[0]
    def math_(op, a, b):
        m = N.new('ShaderNodeMath'); m.operation = op
        for i, x in enumerate((a, b)):
            if isinstance(x, float): m.inputs[i].default_value = x
            else: L.new(x, m.inputs[i])
        return m.outputs[0]
    def wave_z(scale, dist):
        w = N.new('ShaderNodeTexWave'); w.wave_type = 'BANDS'; w.bands_direction = 'Z'; w.inputs['Scale'].default_value = scale
        w.inputs['Distortion'].default_value = dist; w.inputs['Detail'].default_value = 4; L.new(P, w.inputs['Vector']); return w.outputs['Fac']
    def voro(scale, feat='F1'):
        v = N.new('ShaderNodeTexVoronoi'); v.feature = feat; v.inputs['Scale'].default_value = scale; L.new(P, v.inputs['Vector']); return v.outputs['Distance']
    if kind == 'marble':
        base = ramp(noise(0.9, 6), [(0.3, (0.86, 0.82, 0.74)), (0.7, (0.74, 0.69, 0.59))])
        warp = noise(0.5, 4, dist=2.0)
        w = N.new('ShaderNodeTexWave'); w.inputs['Scale'].default_value = 0.6; w.inputs['Distortion'].default_value = 9; w.inputs['Detail'].default_value = 8
        L.new(P, w.inputs['Vector'])
        vein = ramp(w.outputs['Fac'], [(0.0, (0, 0, 0)), (0.46, (0, 0, 0)), (0.5, (1, 1, 1)), (0.54, (0, 0, 0)), (1.0, (0, 0, 0))])
        col = mix(base, ramp(noise(3, 2), [(0, (0.5, 0.49, 0.47)), (1, (0.6, 0.58, 0.55))]), math_('MULTIPLY', N.new('ShaderNodeRGBToBW').outputs[0] if False else vein_bw(N, L, vein), 0.55))
        rough = math_('ADD', 0.32, math_('MULTIPLY', noise(6, 4), 0.2))
    elif kind == 'travertine':
        bands = wave_z(1.4, 3.0)
        base = ramp(bands, [(0.2, (0.80, 0.72, 0.57)), (0.8, (0.67, 0.58, 0.44))])
        pores = math_('LESS_THAN', voro(7.0), 0.12)
        col = mix(base, ramp(noise(2), [(0, (0.36, 0.31, 0.25)), (1, (0.46, 0.40, 0.32))]), math_('MULTIPLY', pores, 0.85))
        rough = math_('ADD', 0.78, math_('MULTIPLY', noise(8, 3), 0.15))
    elif kind == 'sandstone':
        layer = wave_z(2.2, 1.5)
        base = ramp(math_('ADD', math_('MULTIPLY', layer, 0.5), math_('MULTIPLY', noise(1.2, 6), 0.5)), [(0.25, (0.74, 0.58, 0.41)), (0.75, (0.60, 0.45, 0.32))])
        grain = noise(60, 2)
        col = mix(base, ramp(grain, [(0, (0.5, 0.38, 0.27)), (1, (0.85, 0.72, 0.55))]), 0.18)
        rough = math_('ADD', 0.86, math_('MULTIPLY', grain, 0.1))
    elif kind == 'limestone':
        base = ramp(noise(1.0, 6), [(0.3, (0.77, 0.73, 0.64)), (0.7, (0.63, 0.59, 0.51))])
        pits = math_('LESS_THAN', voro(9.0), 0.08)
        col = mix(base, ramp(noise(3), [(0, (0.42, 0.39, 0.33)), (1, (0.5, 0.47, 0.4))]), math_('MULTIPLY', pits, 0.7))
        rough = math_('ADD', 0.82, math_('MULTIPLY', noise(10, 3), 0.12))
    elif kind == 'terracotta':
        base = ramp(noise(1.2, 6), [(0.3, (0.58, 0.28, 0.17)), (0.7, (0.68, 0.36, 0.22))])
        # 黑釉带：按高度画两条细带（陶器上的装饰带）
        z = N.new('ShaderNodeSeparateXYZ'); L.new(P, z.inputs[0])
        band = math_('LESS_THAN', math_('PINGPONG', z.outputs['Z'], 0.5), 0.07)
        col = mix(base, ramp(noise(4), [(0, (0.10, 0.07, 0.05)), (1, (0.16, 0.11, 0.08))]), math_('MULTIPLY', band, 0.85))
        rough = math_('ADD', 0.7, math_('MULTIPLY', noise(8), 0.12))
    elif kind == 'bronze':
        base = ramp(noise(1.5, 6), [(0.3, (0.24, 0.49, 0.41)), (0.7, (0.36, 0.60, 0.50))])
        col = base
        rough = math_('ADD', 0.55, math_('MULTIPLY', noise(6), 0.2))
    else:  # gold
        col = ramp(noise(3, 4), [(0, (0.80, 0.60, 0.22)), (1, (0.92, 0.74, 0.35))])
        rough = math_('ADD', 0.2, math_('MULTIPLY', noise(8), 0.12))
    # 积灰 / 水渍 / 彩绘残迹：全部在着色器里算（Cycles 烘焙时用 GPU 求环境光遮蔽）
    aon = N.new('ShaderNodeAmbientOcclusion'); aon.samples = 16; aon.inputs['Distance'].default_value = 0.012
    occ = math_('SUBTRACT', 1.0, aon.outputs['AO'])
    grime = math_('SUBTRACT', 1.0, math_('MULTIPLY', math_('POWER', occ, 1.1), 0.78))
    gcol = N.new('ShaderNodeCombineColor'); L.new(grime, gcol.inputs[0]); L.new(grime, gcol.inputs[1]); L.new(grime, gcol.inputs[2])
    col = mix(col, gcol.outputs[0], 1.0, 'MULTIPLY')
    mp = N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (2.5, 2.5, 0.35); L.new(P, mp.inputs['Vector'])
    st = math_('POWER', math_('MAXIMUM', math_('SUBTRACT', noise(1.0, 3, w=mp.outputs[0]), 0.5), 0.0), 1.0)
    stain = ramp(math_('MULTIPLY', st, 2.0), [(0, (1, 1, 1)), (1, (0.74, 0.66, 0.55))])
    col = mix(col, stain, 1.0, 'MULTIPLY')
    if kind == 'marble':
        pig = noise(0.7, 2)
        sel = math_('GREATER_THAN', math_('ABSOLUTE', math_('SUBTRACT', pig, 0.5), 0.0), 0.16)
        amt = math_('MULTIPLY', math_('MULTIPLY', sel, math_('MINIMUM', math_('MULTIPLY', math_('MAXIMUM', math_('SUBTRACT', occ, 0.25), 0.0), 3.0), 1.0)), 0.3)
        tint = mix(ramp(N.new('ShaderNodeValue').outputs[0], [(0, (0.84, 0.66, 0.6)), (1, (0.84, 0.66, 0.6))]), ramp(N.new('ShaderNodeValue').outputs[0], [(0, (0.64, 0.7, 0.76)), (1, (0.64, 0.7, 0.76))]), math_('GREATER_THAN', pig, 0.5))
        col = mix(col, mix(col, tint, 1.0, 'MULTIPLY'), amt)
    # 边角磨亮（凸出的棱更浅、更光滑），铜器磨出铜色
    geo = N.new('ShaderNodeNewGeometry')
    edge = ramp(geo.outputs['Pointiness'], [(0.5, (0, 0, 0)), (0.58, (1, 1, 1))])
    ebw = vein_bw(N, L, edge)
    if kind == 'bronze':
        col = mix(col, ramp(noise(5), [(0, (0.55, 0.36, 0.18)), (1, (0.70, 0.48, 0.26))]), math_('MULTIPLY', ebw, 0.9))
    elif kind != 'gold':
        col = mix(col, mix(col, ramp(noise(5), [(0, (1, 1, 1)), (1, (1, 1, 1))]), 0.18), ebw)
    rough = math_('SUBTRACT', rough, math_('MULTIPLY', ebw, 0.15))
    # 细颗粒凹凸
    bump = N.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.35; bump.inputs['Distance'].default_value = 0.0004
    L.new(noise(45 if kind not in ('gold', 'marble') else 20, 3), bump.inputs['Height'])
    pr = N.new('ShaderNodeBsdfPrincipled'); L.new(bump.outputs['Normal'], pr.inputs['Normal'])
    em = N.new('ShaderNodeEmission')
    mat['col'] = 0
    return mat, out, em, pr, col, rough

def vein_bw(N, L, c):
    bw = N.new('ShaderNodeRGBToBW'); L.new(c, bw.inputs[0]); return bw.outputs[0]

BAKE_INFO = {}

def find_cage(high, low):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 1
    m = bpy.data.materials.new('flat'); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    o = nt.nodes.new('ShaderNodeOutputMaterial'); e = nt.nodes.new('ShaderNodeEmission'); e.inputs['Color'].default_value = (1, 0, 0, 1); nt.links.new(e.outputs[0], o.inputs[0])
    keep = list(high.data.materials); high.data.materials.clear(); high.data.materials.append(m)
    lm = bpy.data.materials.new('probe'); lm.use_nodes = True; lkeep = list(low.data.materials); low.data.materials.clear(); low.data.materials.append(lm)
    img = bpy.data.images.new('probe', 512, 512); tn = lm.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = img; lm.node_tree.nodes.active = tn
    for ob in list(bpy.data.objects): ob.select_set(ob in (high, low))
    bpy.context.view_layer.objects.active = low
    bk = sc.render.bake; bk.use_selected_to_active = True; bk.margin = 0
    import numpy as np
    n = 512 * 512
    def probe(cage):
        bk.cage_extrusion = cage; bk.max_ray_distance = cage + 0.008
        with bpy.context.temp_override(active_object=low, object=low, selected_objects=[high, low]):
            bpy.ops.object.bake(type='EMIT', use_selected_to_active=True)
        px = np.empty(n * 4, dtype=np.float32); img.pixels.foreach_get(px)
        return px[0::4] > 0.5
    cover = probe(0.02)                       # 覆盖图：外推很大时几乎都能打到 → 红色 = UV 岛内
    best = None
    for cage in (0.003, 0.0045, 0.0065, 0.009, 0.012):
        hit = probe(cage)
        miss = int(np.count_nonzero(cover & ~hit))   # 岛内、这一档却没打到
        if best is None or miss < best[1]: best = (cage, miss)
        if miss <= 30: break
    high.data.materials.clear(); [high.data.materials.append(x) for x in keep]
    low.data.materials.clear(); [low.data.materials.append(x) for x in lkeep]
    bpy.data.images.remove(img); bpy.data.materials.remove(m); bpy.data.materials.remove(lm)
    sc.cycles.samples = 8
    return best

def gold_inlay(mat, col, rough):
    """井口石圈：外侧回纹饰带上凸出的回纹 → 金箔（颜色 / 粗糙度 / 金属度）。按物体坐标算半径和高度（圆心在 4.3 格）"""
    nt = mat.node_tree; N = nt.nodes; L = nt.links
    tc = N.new('ShaderNodeTexCoord'); sp = N.new('ShaderNodeSeparateXYZ'); L.new(tc.outputs['Object'], sp.inputs[0])
    def m(o, a, b=0.0):
        n = N.new('ShaderNodeMath'); n.operation = o
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]
    c = 4.3 * U
    dx = m('SUBTRACT', sp.outputs['X'], c); dy = m('ADD', sp.outputs['Y'], c)
    r = m('SQRT', m('ADD', m('MULTIPLY', dx, dx), m('MULTIPLY', dy, dy)))
    h = sp.outputs['Z']
    mask = m('MULTIPLY', m('GREATER_THAN', r, 4.185 * U), m('MULTIPLY', m('GREATER_THAN', h, 1.275 * U), m('LESS_THAN', h, 1.475 * U)))
    gold = N.new('ShaderNodeRGB'); gold.outputs[0].default_value = (0.86, 0.66, 0.28, 1)
    nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 60; L.new(tc.outputs['Object'], nz.inputs['Vector'])
    gmix = N.new('ShaderNodeMix'); gmix.data_type = 'RGBA'; gmix.inputs['Factor'].default_value = 0.25
    L.new(gold.outputs[0], gmix.inputs[6]); L.new(nz.outputs['Color'], gmix.inputs[7]); gmix.blend_type = 'MULTIPLY'
    mx = N.new('ShaderNodeMix'); mx.data_type = 'RGBA'; L.new(mask, mx.inputs['Factor']); L.new(col, mx.inputs[6]); L.new(gmix.outputs[2], mx.inputs[7])
    rr = N.new('ShaderNodeMix'); rr.data_type = 'FLOAT'; L.new(mask, rr.inputs['Factor']); L.new(rough, rr.inputs[2]); rr.inputs[3].default_value = 0.28
    return mx.outputs[2], rr.outputs[0], mask

def bake(high, low, name, kind):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 8; sc.cycles.use_denoising = False
    try:
        pref = bpy.context.preferences.addons['cycles'].preferences; pref.compute_device_type = 'METAL'; pref.get_devices()
        for d in pref.devices: d.use = True
        sc.cycles.device = 'GPU'
    except Exception as ex: print('GPU 不可用', ex)
    print('BAKE_DEVICE', sc.cycles.device, [d.name for d in bpy.context.preferences.addons['cycles'].preferences.devices if d.use])
    mat, out, em, pr, col, rough = SS['stone_material'](kind)
    metal_mask = None
    if name == 'wellrim':
        col, rough, metal_mask = gold_inlay(mat, col, rough)
    high.data.materials.clear(); high.data.materials.append(mat)
    nt = mat.node_tree
    # 低模的烘焙目标
    lm = bpy.data.materials.new(name + '_low'); lm.use_nodes = True; low.data.materials.clear(); low.data.materials.append(lm)
    imgs = {}
    for k, srgb in (('albedo', True), ('rough', False), ('normal', False)):
        img = bpy.data.images.new(f'{name}_{k}', RES, RES, alpha=False, float_buffer=False)
        img.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
        imgs[k] = img
    tn = lm.node_tree.nodes.new('ShaderNodeTexImage')
    for o in list(bpy.data.objects): o.select_set(o in (high, low))
    bpy.context.view_layer.objects.active = low
    bk = sc.render.bake; bk.use_selected_to_active = True
    # 先用纯色试烘，自动找“射线起点外推”的距离：高模凸出低模越多，起点要推得越远，否则射线从高模内部出发会打空（烘出黑点）
    cage, misses = find_cage(high, low)
    bk.cage_extrusion = cage; bk.max_ray_distance = cage + 0.008
    bk.margin = 32; bk.margin_type = 'EXTEND'   # 岛边颜色往外延伸 32 像素：贴图缩小采样时不会混进黑底（否则棱边 / 接缝出黑线）
    BAKE_INFO[name] = (cage, misses)
    def run(kind_, img, link_from):
        tn.image = img; lm.node_tree.nodes.active = tn
        for l in list(nt.links):
            if l.to_node == out: nt.links.remove(l)
        if link_from == 'normal': nt.links.new(pr.outputs[0], out.inputs[0])
        else:
            nt.links.new(link_from, em.inputs['Color']); nt.links.new(em.outputs[0], out.inputs[0])
        with bpy.context.temp_override(active_object=low, object=low, selected_objects=[high, low]):
            if kind_ == 'NORMAL': bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', use_selected_to_active=True)
            else: bpy.ops.object.bake(type='EMIT', use_selected_to_active=True)
        img.filepath_raw = os.path.join(TEX, f'{img.name}.png'); img.file_format = 'PNG'; img.save()
    run('EMIT', imgs['albedo'], col)
    rgb = nt.nodes.new('ShaderNodeCombineColor')
    nt.links.new(rough, rgb.inputs[0]); nt.links.new(rough, rgb.inputs[1]); nt.links.new(rough, rgb.inputs[2])
    run('EMIT', imgs['rough'], rgb.outputs[0])
    run('NORMAL', imgs['normal'], 'normal')
    if metal_mask is not None:
        mimg = bpy.data.images.new(f'{name}_metal', RES, RES, alpha=False, float_buffer=False); mimg.colorspace_settings.name = 'Non-Color'
        mc = nt.nodes.new('ShaderNodeCombineColor')
        for k in range(3): nt.links.new(metal_mask, mc.inputs[k])
        run('EMIT', mimg, mc.outputs[0])
    # 低模最终材质：标准 PBR（glTF 能导出）
    N = lm.node_tree.nodes; Lk = lm.node_tree.links
    for n in list(N): N.remove(n)
    o = N.new('ShaderNodeOutputMaterial'); p = N.new('ShaderNodeBsdfPrincipled'); Lk.new(p.outputs[0], o.inputs[0])
    ta = N.new('ShaderNodeTexImage'); ta.image = imgs['albedo']; Lk.new(ta.outputs['Color'], p.inputs['Base Color'])
    tr = N.new('ShaderNodeTexImage'); tr.image = imgs['rough']; sep = N.new('ShaderNodeSeparateColor'); Lk.new(tr.outputs['Color'], sep.inputs[0]); Lk.new(sep.outputs[1], p.inputs['Roughness'])
    tnm = N.new('ShaderNodeTexImage'); tnm.image = imgs['normal']; nm = N.new('ShaderNodeNormalMap'); Lk.new(tnm.outputs['Color'], nm.inputs['Color']); Lk.new(nm.outputs[0], p.inputs['Normal'])
    p.inputs['Metallic'].default_value = METAL.get(kind, 0.0)

REPORT = []
for i, name in enumerate(SIZES):
    if ONLY and name not in ONLY: continue
    reset()
    for im in list(bpy.data.images): bpy.data.images.remove(im)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    # 高模（烘焙源）
    P = [p for p in build(name) if p is not None]
    e = ERODE.get(name, 1.0)
    chips = G['make_chips'](SIZES[name], i + 3, e) if e > 0 else None
    high = finish(name, P, SIZES[name], voxel=0.00038, erode=e, seed=i + 3, target=400000, chips_col=chips)
    # 低模
    low = union(low_build(name), name)
    if chips:   # 和高模同一组磕缺
        m = low.modifiers.new('ch', 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.operand_type = 'COLLECTION'; m.collection = chips
        try: m.solver = 'MANIFOLD'
        except Exception: m.solver = 'EXACT'
        apply(low, m)
        for o in list(chips.objects): bpy.data.objects.remove(o)
        bpy.data.collections.remove(chips)
    G['fit'](low, SIZES[name])
    # 清理：合并重合点、溶解退化面（布尔在棱上会留下面积为零的细三角），反复到干净为止
    for it in range(8):
        bm = bmesh.new(); bm.from_mesh(low.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-5)
        bad = [f for f in bm.faces if f.calc_area() < 1e-10]
        if bad and it < 2: bmesh.ops.dissolve_faces(bm, faces=bad)
        elif bad:
            # 兜底：溶解不掉的细长零面积三角（三点共线），把最短边塌成一点
            es = list({min(f.edges, key=lambda e: e.calc_length()) for f in bad if f.is_valid})
            bmesh.ops.collapse(bm, edges=es, uvs=False)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(low.data); bm.free()
        r0 = check(low)
        if r0['nonmanifold'] or r0['loose']:
            # 修补：删松散点 / 线，补边界洞（几十片薄叶互相穿插时，布尔并集偶尔留下小缝）
            bm = bmesh.new(); bm.from_mesh(low.data)
            loose = [v for v in bm.verts if not v.link_faces]
            if loose: bmesh.ops.delete(bm, geom=loose, context='VERTS')
            le = [e for e in bm.edges if not e.link_faces]
            if le: bmesh.ops.delete(bm, geom=le, context='EDGES')
            bnd = [e for e in bm.edges if e.is_boundary]
            if bnd: bmesh.ops.holes_fill(bm, edges=bnd, sides=0)
            bad = [e for e in bm.edges if len(e.link_faces) > 2]
            if bad: bmesh.ops.split_edges(bm, edges=bad)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6) if not bad else None
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(low.data); bm.free()
            continue
        if r0['degenerate'] == 0: break
    for p in low.data.polygons: p.use_smooth = True
    low.data.set_sharp_from_angle(angle=math.radians(38))
    r = check(low)
    unwrap(low)
    bake(high, low, name, STONE[name])
    bpy.data.objects.remove(high)
    for o in list(bpy.data.objects): o.select_set(o == low)
    bpy.context.view_layer.objects.active = low
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + '.glb'), use_selection=True, export_format='GLB', export_normals=True,
                              export_texcoords=True, export_tangents=True, export_materials='EXPORT', export_image_format='WEBP', export_image_quality=92, export_apply=True)
    cg, ms = BAKE_INFO.get(name, (0, -1))
    line = f"{name:9s} 三角面 {r['tris']:5d}  非流形边 {r['nonmanifold']}  退化面 {r['degenerate']}  松散点 {r['loose']}  法线朝里 {r['inside_out']}  烘焙漏点 {ms}（外推 {cg * 1000:.1f} mm）  尺寸 {[round(d / U, 2) for d in low.dimensions]}"
    print('LOD', line); REPORT.append(line)
open(os.path.join(OUT, 'report.txt' if not ONLY else 'report_' + '_'.join(sorted(ONLY)) + '.txt'), 'w').write('\n'.join(REPORT) + '\n')
print('ALL_DONE')
