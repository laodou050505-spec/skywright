# 《筑天》封面物件（Blender 程序建模）：标题残碑 / 三级台阶按钮 / 退出碎石。
#   形体：大理石块 + 线脚 + 断口（噪声切面布尔）+ 边角磕缺；
#   刻字：字体轮廓（思源宋体 Heavy / Cinzel，OFL）→ 文字曲线带倒角挤出成“刻刀”→ 布尔差集刻进石面（V 形槽：槽口宽、槽底窄），
#         刻槽内壁自动分到第二个材质槽（金箔），Unity 里单独一个材质，悬停时只点亮字；
#   贴图：stone_shader.py 的大理石（三维程序化 + 缝里积灰）烘焙到自身 UV：颜色 / 粗糙度 / 法线，各 2048。
# 用法：Blender -b --factory-startup -P cover_props.py -- <输出目录> [物件名,逗号分隔] [preview]
# 产出：<输出目录>/<名>.glb、tex/<名>_{albedo,rough,normal}.png、preview/<名>_*.png、report.txt
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix, noise

HERE = os.path.dirname(os.path.abspath(__file__))
PROJ = os.path.abspath(os.path.join(HERE, '..', '..'))
FONTS = os.path.join(PROJ, 'ArtSource', 'Fonts')
SS = {}
exec(open(os.path.join(HERE, 'stone_shader.py')).read(), SS)

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
ONLY = set(argv[1].split(',')) if len(argv) > 1 and argv[1] else None
PREVIEW = 'preview' in argv[2:]
GEOM_ONLY = 'geom' in argv[2:]
SHAPE = 'shape' in argv[2:]    # 只建模 + 查破面 + 素白材质快速预览（调形体用，不烘焙）   # 只建模 + 查破面（不展 UV、不烘焙），调形体时用
TEX = os.path.join(OUT, 'tex'); os.makedirs(TEX, exist_ok=True)
PRE = os.path.join(OUT, 'preview'); os.makedirs(PRE, exist_ok=True)
RES = 2048
REPORT = []


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def link(me, name):
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob


def select_only(ob):
    for o in bpy.context.scene.objects: o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob


def apply_mods(ob):
    select_only(ob)
    for m in list(ob.modifiers):
        with bpy.context.temp_override(object=ob, active_object=ob):
            bpy.ops.object.modifier_apply(modifier=m.name)


def boolean(ob, cutter, op='DIFFERENCE', transfer=False):
    m = ob.modifiers.new('b', 'BOOLEAN'); m.operation = op; m.object = cutter; m.solver = 'EXACT'
    m.use_self = False; m.use_hole_tolerant = True
    if transfer: m.material_mode = 'TRANSFER'
    apply_mods(ob)
    bpy.data.objects.remove(cutter, do_unlink=True)


# ───────── 形体 ─────────
def rect_loft(rings, name):
    """矩形放样：rings = [(半宽 x, 半厚 y, 高 z, y 中心)]，自下而上一圈圈连起来，上下封口。用来做带线脚的碑体 / 台阶"""
    bm = bmesh.new(); loops = []
    for hx, hy, z, cy in rings:
        loops.append([bm.verts.new((sx * hx, cy + sy * hy, z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    for a, b in zip(loops, loops[1:]):
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(list(reversed(loops[0]))); bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    return link(me, name)


def moulding(z0, profile, hx, hy, cy=0.0, steps=6):
    """线脚轮廓 profile = [(外凸量, 高度)]，相邻两点之间若标了 'q' 就按四分之一圆插值（卵形线脚）"""
    rings = []
    for k, p in enumerate(profile):
        if len(p) == 3 and p[2] == 'q' and k > 0:
            (d0, h0), (d1, h1) = profile[k - 1][:2], p[:2]
            for s in range(1, steps + 1):
                t = s / steps; a = t * math.pi / 2
                rings.append((hx + d0 + (d1 - d0) * math.sin(a), hy + d0 + (d1 - d0) * math.sin(a), z0 + h0 + (h1 - h0) * (1 - math.cos(a)), cy))
        else:
            rings.append((hx + p[0], hy + p[0], z0 + p[1], cy))
    return rings


def noisy_cutter(name, size, loc, rot, amp, seed, subdiv=6):
    """断口刻刀：细分立方体 + 三维噪声起伏（只推一个面：断面粗糙，其余面在石头外面不起作用）"""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=subdiv, use_grid_fill=True)
    off = Vector((seed * 7.1, seed * 3.3, seed * 1.7))
    for v in bm.verts:
        if v.co.x < -0.49:   # −x 面 = 断面（朝石头里）
            p = v.co * 3.2 + off
            v.co.x += amp / size[0] * (noise.noise(p) * 1.0 + 0.45 * noise.noise(p * 2.7) + 0.2 * noise.noise(p * 7.0))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = link(me, name); ob.scale = size; ob.location = loc; ob.rotation_euler = rot
    select_only(ob)
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob]):
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return ob


def chip(name, loc, r, seed):
    """边角磕缺：压扁的噪声小球"""
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    off = Vector((seed * 2.3, seed * 5.9, seed * 0.7))
    for v in bm.verts:
        v.co *= 1.0 + 0.35 * noise.noise(v.co * 2.0 + off)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = link(me, name); ob.location = loc
    rnd = random.Random(seed); ob.scale = (r * (0.8 + 0.5 * rnd.random()), r * (0.6 + 0.4 * rnd.random()), r * (0.7 + 0.5 * rnd.random()))
    ob.rotation_euler = (rnd.random() * 3, rnd.random() * 3, rnd.random() * 3)
    return ob


# ───────── 刻字 ─────────
_FONT = {}
def font(fn):
    if fn not in _FONT: _FONT[fn] = bpy.data.fonts.load(os.path.join(FONTS, fn))
    return _FONT[fn]


def glyph_bounds(s, fn, size, spacing=1.0):
    """排版前先量字形的实际包围盒（不是字身框）"""
    ob = text_obj(s, fn, size, spacing, 0, 0)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
    bpy.data.objects.remove(ob, do_unlink=True); bpy.data.meshes.remove(me)
    return min(xs), min(ys), max(xs), max(ys)


def text_obj(s, fn, size, spacing=1.0, extrude=0.0, bevel=0.0, offset=0.0):
    cu = bpy.data.curves.new('txt', 'FONT'); cu.body = s; cu.font = font(fn); cu.size = size
    cu.space_character = spacing; cu.extrude = extrude; cu.bevel_depth = bevel; cu.bevel_resolution = 0; cu.offset = offset
    cu.fill_mode = 'BOTH'
    ob = bpy.data.objects.new('txt', cu); bpy.context.scene.collection.objects.link(ob)
    return ob


def carve_text(stone, items, face_y, gold, depth=0.0022, inset=0.0009):
    """items = [(文字, 字体, 字号, x, z, 字距)]，(x, z) = 字形包围盒左下角。石面在 y = face_y、朝 −y。
    刻刀 = 字形倒角挤出：中段比字形宽 depth、两端收回字形；把刻刀的后倒角段放进石头里 → 槽口宽、槽底窄的 V 形槽，深 = depth"""
    cutters = []
    for s, fn, size, x, z, sp in items:
        x0, y0, _, _ = glyph_bounds(s, fn, size, sp)
        e = 0.01
        ob = text_obj(s, fn, size, sp, extrude=e, bevel=depth, offset=-inset)
        # 曲线在 XY 平面、挤出沿 z → 绕 x 转 90°：字立在 XZ 平面，曲线 z 轴（挤出方向）指向 −y（朝外）
        ob.rotation_euler = (math.radians(90), 0, 0)
        # 曲线局部 z = −e 处（中段的“里”端）正好落在石面上，后倒角段（深 depth）进入石头
        ob.location = (x - x0, face_y - e, z - y0)
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        c = link(me, 'cut_' + s); c.matrix_world = ob.matrix_world.copy()
        bpy.data.objects.remove(ob, do_unlink=True)
        c.data.materials.append(gold)
        cutters.append(c)
    # 合成一把刻刀一次布尔（快，也避免多次布尔累积误差）
    select_only(cutters[0])
    for c in cutters: c.select_set(True)
    with bpy.context.temp_override(active_object=cutters[0], selected_editable_objects=cutters, selected_objects=cutters):
        bpy.ops.object.join()
    cut = cutters[0]
    # 字形倒角挤出会自交（尖角 / 收笔），Cinzel 轮廓本身也有重叠 → 刻刀不封闭，布尔后石头破面（11-25 实测 3608 条非流形边）。
    # 体素重建成封闭实体（0.12 mm，远小于 2.2 mm 的槽深）再减面：封闭刻刀 + 封闭石头 → 结果一定封闭
    rm = cut.modifiers.new('vox', 'REMESH'); rm.mode = 'VOXEL'; rm.voxel_size = 0.00012; rm.adaptivity = 0.0
    apply_mods(cut)
    dc = cut.modifiers.new('dec', 'DECIMATE'); dc.ratio = min(1.0, 160000 / max(1, len(cut.data.polygons)))
    apply_mods(cut)
    cut.data.materials.clear(); cut.data.materials.append(gold)
    boolean(stone, cut, transfer=True)


# ───────── 物件 ─────────
def break_line(name, P, Q, center, amp, seed):
    """沿 XZ 平面上的断线 P→Q 切掉碑的一侧（远离 center 的那侧）：断面粗糙（noisy_cutter 的 −x 面）"""
    px, pz = P; qx, qz = Q
    dx, dz = qx - px, qz - pz; L = math.hypot(dx, dz)
    nx, nz = -dz / L, dx / L                      # 断线的法线（两个方向之一）
    mx, mz = (px + qx) / 2, (pz + qz) / 2
    if (center[0] - mx) * nx + (center[1] - mz) * nz > 0: nx, nz = -nx, -nz   # 让法线朝外（远离碑心）
    th = math.atan2(-nz, nx)                       # 绕 y 转 th：局部 +x → (cos th, 0, −sin th) = 法线
    half = 0.2
    return noisy_cutter(name, (2 * half, 0.4, L + 0.3), (mx + nx * half, 0, mz + nz * half), (0, th, 0), amp, seed)


def stele():
    """标题残碑：先排字、再按字的大小定碑身（四周留边）；顶部檐口线脚；左上角斜断、右侧粗糙断面、边角磕缺。
    字形 = title_layout_v2：“筑”小在左上、“天”大往右下错开、细刻线、宽字距 SKYWRIGHT 右对齐“天”"""
    fz, fe = 'SourceHanSerifCN-Heavy.otf', 'Cinzel.ttf'
    def size_for(s, fn, h, sp=1.0):
        b = glyph_bounds(s, fn, 1.0, sp); return h / (b[3] - b[1])
    s_zh = size_for('筑', fz, 0.100); s_tian = size_for('天', fz, 0.124); s_en = size_for('SKYWRIGHT', fe, 0.022, 1.55)
    bz = glyph_bounds('筑', fz, s_zh); bt = glyph_bounds('天', fz, s_tian); eb = glyph_bounds('SKYWRIGHT', fe, s_en, 1.55)
    zh_w, zh_h = bz[2] - bz[0], bz[3] - bz[1]; t_w, t_h = bt[2] - bt[0], bt[3] - bt[1]; e_w, e_h = eb[2] - eb[0], eb[3] - eb[1]
    # 字组坐标（原点 = 字组左上角，z 向上）
    zx, zz = 0.0, -zh_h
    tx = zh_w + 0.004; tz = -0.030 - t_h            # “天”比“筑”低 3 cm
    rule_z = tz - 0.012                              # 细刻线
    ex = tx + t_w - e_w; ez = rule_z - 0.010 - e_h   # SKYWRIGHT 右对齐“天”
    gx0 = min(zx, ex); gx1 = tx + t_w; gz0 = ez      # 字组包围盒（顶 = 0）
    # 碑身：左右留边（右边多留，给粗糙断面）、上下留边（上面在檐口线脚之下）
    ML, MR, MT, MB = 0.055, 0.080, 0.048, 0.050
    W = (gx1 - gx0) + ML + MR; H = -gz0 + MT + MB; T = 0.07
    hx, hy = W / 2, T / 2
    ox = -hx + ML - gx0; oz = H - MT                 # 字组原点在碑上的位置
    rings = [(hx, hy, 0.0, 0.0), (hx, hy, H, 0.0)]
    rings += moulding(H, [(0.004, 0.0), (0.004, 0.008), (0.012, 0.012), (0.024, 0.030, 'q'), (0.026, 0.030), (0.026, 0.042), (0.020, 0.044), (0.020, 0.046)], hx, hy)
    ob = rect_loft(rings, 'stele')
    marble = bpy.data.materials.new('marble'); gold = bpy.data.materials.new('gold')
    ob.data.materials.append(marble)
    carve_text(ob, [('筑', fz, s_zh, ox + zx, oz + zz, 1.0), ('天', fz, s_tian, ox + tx, oz + tz, 1.0), ('SKYWRIGHT', fe, s_en, ox + ex, oz + ez, 1.55)], -hy, gold)
    # 细刻线：浅槽，左端从“筑”的左下起笔、右端收于“天”字尾（不闭合）
    r0, r1 = ox + zx + 0.006, ox + tx + t_w
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0); me = bpy.data.meshes.new('rule'); bm.to_mesh(me); bm.free()
    rule = link(me, 'rule'); rule.scale = (r1 - r0, 0.0024, 0.0012); rule.location = ((r0 + r1) / 2, -hy, oz + rule_z)
    rule.data.materials.append(gold)
    select_only(rule)
    with bpy.context.temp_override(object=rule, active_object=rule, selected_objects=[rule]):
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    boolean(ob, rule, transfer=True)
    # 断口（只切字外面）：左上角斜断（顶边 7 cm、左边 9 cm 的三角）；右侧略斜的竖向断面（右边留白里）
    ctr = (0.0, H / 2)
    boolean(ob, break_line('brk1', (-hx + 0.070, H + 0.06), (-hx - 0.01, H - 0.09), ctr, 0.010, 3))
    boolean(ob, break_line('brk2', (hx - 0.030, H + 0.06), (hx - 0.048, -0.02), ctr, 0.012, 7))
    # 磕缺：底棱、左棱、檐口前沿几处（都在留边范围里）
    rnd = random.Random(11)
    pts = [(rnd.uniform(-hx + 0.06, hx - 0.09), -hy, 0.0) for _ in range(4)] + [(-hx, -hy, rnd.uniform(0.03, H - 0.12)) for _ in range(2)] + \
          [(rnd.uniform(-hx + 0.1, hx - 0.09), -hy - 0.02, H + 0.046) for _ in range(3)]
    for i, p in enumerate(pts):
        boolean(ob, chip('chip%d' % i, p, rnd.uniform(0.008, 0.015), 40 + i))
    print('STELE 尺寸 %.3f × %.3f m，字组 %.3f × %.3f m' % (W, H + 0.046, gx1 - gx0, -gz0), flush=True)
    return ob


def heightfield_slab(depth_m, grid, T, name, target_tris=220000, gold=None):
    """高度图 → 碑身：正面 = 按深度压下去的网格（朝 −y），挤出到背面成封闭实体。槽里的面（深 > 0.05 mm）分到金箔材质槽。
    网格是一整张连续的面 → 不会有布尔那种碎面 / 长三角；再减面（平的地方几乎全收掉，槽壁保留）"""
    import numpy as np
    ny, nx = depth_m.shape
    W, H = nx * grid, ny * grid
    xs = (np.arange(nx) + 0.5) * grid - W / 2
    zs = H - (np.arange(ny) + 0.5) * grid
    X, Z = np.meshgrid(xs, zs)
    Y = -T / 2 + depth_m
    co = np.stack([X, Y, Z], axis=-1).reshape(-1, 3).astype(np.float32)
    idx = np.arange(nx * ny).reshape(ny, nx)
    a = idx[:-1, :-1]; b = idx[:-1, 1:]; c = idx[1:, 1:]; d = idx[1:, :-1]
    quads = np.stack([a, d, c, b], axis=-1).reshape(-1, 4)          # 绕序 a→d→c→b：法线朝 −y（朝玩家）
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(co)); me.vertices.foreach_set('co', co.ravel())
    me.loops.add(quads.size); me.loops.foreach_set('vertex_index', quads.ravel().astype(np.int32))
    me.polygons.add(len(quads)); me.polygons.foreach_set('loop_start', (np.arange(len(quads)) * 4).astype(np.int32))
    src = gold if gold is not None else (depth_m > 0.00005).astype(np.float64)   # 有金箔蒙版就按蒙版（石面有磨边起伏时深度 > 0 不代表是字）
    fd = (src[:-1, :-1] + src[:-1, 1:] + src[1:, 1:] + src[1:, :-1]).ravel() / 4
    me.polygons.foreach_set('material_index', (fd > 0.5).astype(np.int32))
    me.update(calc_edges=True); me.validate()
    ob = link(me, name)
    dc = ob.modifiers.new('dec', 'DECIMATE'); dc.ratio = min(1.0, target_tris / (2.0 * len(quads))); dc.use_collapse_triangulate = True
    apply_mods(ob)
    # 挤出背面：边界边往 +y 挤出 T，背面补成一片
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bnd = [e for e in bm.edges if e.is_boundary]
    r = bmesh.ops.extrude_edge_only(bm, edges=bnd)
    nv = [g for g in r['geom'] if isinstance(g, bmesh.types.BMVert)]
    for v in nv: v.co.y = T / 2
    nb = [e for e in bm.edges if e.is_boundary]
    fill = bmesh.ops.holes_fill(bm, edges=nb, sides=0)
    bmesh.ops.triangulate(bm, faces=fill['faces'], quad_method='BEAUTY', ngon_method='BEAUTY')
    side = [f for f in bm.faces if abs(f.normal.y) < 0.5]
    for f in fill['faces'] + side: f.material_index = 0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ob.data); bm.free()
    return ob, (nx - 1) * grid / 2, (ny - 1) * grid


def stele_hf(lang='zh'):
    """标题残碑（高度图刻字版）：stele_depth.py 先算好刻字深度（标准 V 形槽）→ 高度图碑身 + 檐口线脚（并集）→ 断口 / 磕缺（差集）"""
    import json, numpy as np
    dd = os.path.join(OUT, 'depth')
    meta = json.load(open(os.path.join(dd, f'stele_{lang}_meta.json')))   # 中英两版：署名文字不同（Tripo XR 出品 / Tripo XR Developers）
    depth = np.load(os.path.join(dd, f'stele_{lang}_depth.npy')).astype(np.float64) / 1000.0
    gp = os.path.join(dd, f'stele_{lang}_gold.npy'); gold = np.load(gp).astype(np.float64) if os.path.exists(gp) else None
    T = 0.07
    ob, hx, Hs = heightfield_slab(depth, meta['grid'], T, 'stele', target_tris=120000, gold=gold)
    hy = T / 2
    marble = bpy.data.materials.new('marble'); gold = bpy.data.materials.new('gold')
    ob.data.materials.append(marble); ob.data.materials.append(gold)
    zb = (meta['ny'] - 0.5) * meta['grid']                     # 碑身底边（最下一行网格点）
    zt = meta['H'] - 0.5 * meta['grid']                          # 碑身顶边
    # 把碑身挪到底边 z = 0
    for v in ob.data.vertices: v.co.z += zb - meta['H']
    for v in ob.data.vertices: v.co.z += 0
    Hs = zt - (meta['H'] - zb)
    # 檐口线脚：先从碑身里面（内缩）起，斜出到碑面外，再按线脚轮廓往上（和碑身相交的面都不共面 → 并集干净）
    prof = [(0.004, 0.0), (0.004, 0.008), (0.012, 0.012), (0.024, 0.030, 'q'), (0.026, 0.030), (0.026, 0.042), (0.020, 0.044), (0.020, 0.046)]
    rings = [(hx - 0.004, hy - 0.004, Hs - 0.006, 0.0)] + moulding(Hs + 0.0008, prof, hx, hy)
    cor = rect_loft(rings, 'cornice'); cor.data.materials.append(marble)
    boolean(ob, cor, op='UNION')
    H = Hs + 0.0008 + 0.046
    ctr = (0.0, Hs / 2)
    boolean(ob, break_line('brk1', (-hx + 0.070, H + 0.02), (-hx - 0.01, H - 0.11), ctr, 0.010, 3))
    boolean(ob, break_line('brk2', (hx - 0.030, H + 0.06), (hx - 0.048, -0.02), ctr, 0.012, 7))
    rnd = random.Random(11)
    pts = [(rnd.uniform(-hx + 0.06, hx - 0.09), -hy, 0.0) for _ in range(4)] + [(-hx, -hy, rnd.uniform(0.03, Hs - 0.12)) for _ in range(2)] + \
          [(rnd.uniform(-hx + 0.1, hx - 0.09), -hy - 0.02, H) for _ in range(3)]
    for i, p in enumerate(pts):
        boolean(ob, chip('chip%d' % i, p, rnd.uniform(0.008, 0.015), 40 + i))
    print('STELE 尺寸 %.3f × %.3f × %.3f m' % (2 * hx, H, T), flush=True)
    return ob


def ink_box(keys, grid, H):
    """几个语言版本刻字范围的并集（米，石面坐标：x 以中心为 0、z 以底边为 0），读 text_depth.py 写在 meta 里的 ink_box"""
    import json
    x0, x1, z0, z1 = 9, -9, 9, -9
    for k in keys:
        b = json.load(open(os.path.join(OUT, 'depth', k + '_meta.json')))['ink_box']
        x0, x1, z0, z1 = min(x0, b[0]), max(x1, b[1]), min(z0, b[2]), max(z1, b[3])
    return x0, x1, z0, z1


def load_depth(key):
    import json, numpy as np
    meta = json.load(open(os.path.join(OUT, 'depth', key + '_meta.json')))
    return np.load(os.path.join(OUT, 'depth', key + '_depth.npy')).astype(np.float64), meta


def slab_from(key, T, name, tris):
    """刻字高度图 → 石块，底边挪到 z = 0；返回 (物体, 半宽, 顶边高, 材质)"""
    depth, meta = load_depth(key)
    gp = os.path.join(OUT, 'depth', key + '_gold.npy')
    import numpy as np
    gold = np.load(gp).astype(np.float64) if os.path.exists(gp) else None
    ob, hx, Hs = heightfield_slab(depth, meta['grid'], T, name, target_tris=tris, gold=gold)
    zb = (meta['ny'] - 0.5) * meta['grid']
    for v in ob.data.vertices: v.co.z += zb - meta['H']
    Hs = (meta['ny'] - 1) * meta['grid']
    marble = bpy.data.materials.new('marble'); gold = bpy.data.materials.new('gold')
    ob.data.materials.append(marble); ob.data.materials.append(gold)
    return ob, hx, Hs, marble, meta


# 台阶：(深度图名, 断口在哪一端, 种子)。中英两版用同一个种子 → 石头形状完全一样，只换刻字
import json as _json
LAYOUT = _json.load(open(os.path.join(HERE, 'cover_layout.json'), encoding='utf-8'))   # 和刻字共用：断口位置 / 深度、封印位置
STEPS = {k: (v['side'], v['seed']) for k, v in LAYOUT['steps'].items()}


def step_block(key, lang):
    """菜单台阶：立面刻字的长条石 + 顶面一圈圆润的踏步边（并集）；一端断掉（断口只到字外 12 mm），边角磕缺"""
    side, seed = STEPS[key]
    Lk = LAYOUT['steps'][key]
    T = Lk.get('T', 0.078)
    ob, hx, Hs, marble, meta = slab_from(f'{key}_{lang}', T, 'step', Lk.get('tris', 40000))
    hy = T / 2
    nos = [(0.0, 0.0), (0.0032, 0.0026, 'q'), (0.0032, 0.0052), (0.0, 0.0080, 'q')]
    rings = [(hx - 0.003, hy - 0.003, Hs - 0.006, 0.0)] + moulding(Hs + 0.0006, nos, hx, hy)
    cap = rect_loft(rings, 'nosing'); cap.data.materials.append(marble)
    boolean(ob, cap, op='UNION')
    top = Hs + 0.0086
    x0, x1, z0, z1 = ink_box([f'{key}_{l}' for l in Lk.get('langs', ('zh', 'en'))], meta['grid'], Hs)
    if 'label_w' in Lk: x0, x1 = -hx, hx   # 设置台阶：右段要放控件，磕缺也避开整个立面中段
    rnd = random.Random(seed)
    L = LAYOUT['steps'][key]; a, b = L['a'] / 1000, L['b'] / 1000   # 断口深度按布局表（刻字已按它把字放进完好石面里居中）
    sg = 1 if side == 'R' else -1
    boolean(ob, break_line('brk', (sg * (hx - b), top + 0.03), (sg * (hx - a), -0.03), (0.0, Hs / 2), 0.006, seed))
    # 磕缺：顶前棱 / 底前棱，避开字的左右范围
    pts = []
    for _ in range(5):
        x = rnd.uniform(-hx + 0.02, hx - 0.02)
        if x0 - 0.01 < x < x1 + 0.01 and rnd.random() < 0.7: continue
        pts.append((x, -hy - 0.002, top if rnd.random() < 0.5 else 0.0))
    for i, p in enumerate(pts):
        boolean(ob, chip('chip%d' % i, p, rnd.uniform(0.005, 0.009), seed * 10 + i))
    print('STEP %s_%s  %.3f × %.3f × %.3f m  断口深 %.0f mm' % (key, lang, 2 * hx, top, T, a * 1000), flush=True)
    return ob


def quit_stone(lang):
    """退出：一块小碎石，立面刻字；四个角各斜断一刀（断线落在字外 8 mm 以外），比台阶厚重、明显是“掉下来的一块”"""
    T = 0.052
    ob, hx, Hs, marble, meta = slab_from(f'quit_{lang}', T, 'quit', 25000)
    x0, x1, z0, z1 = ink_box(['quit_zh', 'quit_en'], meta['grid'], Hs)
    mx0, mx1 = x0 + hx - 0.008, hx - x1 - 0.008                  # 左 / 右 到字（留 8 mm）
    mz0, mz1 = z0 - 0.008, Hs - z1 - 0.008                       # 下 / 上
    rnd = random.Random(31); ctr = (0.0, Hs / 2)
    # 角切：顶点到切线两端的距离 a、b 满足 mx/a + mz/b ≥ 1 时切线不会碰到字
    for i, (sx, sz, mx, mz) in enumerate(((-1, 1, mx0, mz1), (1, 1, mx1, mz1), (1, -1, mx1, mz0), (-1, -1, mx0, mz0))):
        a = max(0.004, mx * rnd.uniform(1.3, 1.9)); b = max(0.004, mz * rnd.uniform(1.3, 1.9))
        cx, cz = sx * hx, (Hs if sz > 0 else 0.0)
        P = (cx - sx * a, cz + sz * 0.01); Q = (cx + sx * 0.01, cz - sz * b)
        boolean(ob, break_line('q%d' % i, P, Q, ctr, 0.004, 40 + i))
    for i in range(4):
        p = (rnd.uniform(-hx, hx), rnd.choice((-T / 2, T / 2)), rnd.choice((0.0, Hs)))
        boolean(ob, chip('c%d' % i, p, rnd.uniform(0.005, 0.009), 60 + i))
    print('QUIT_%s  %.3f × %.3f × %.3f m' % (lang, 2 * hx, Hs, T), flush=True)
    return ob


# 11-26 界面碎石（四角各断一刀 + 边角磕缺，同“退出”）：名 → (厚 m, 减面目标, 种子, 语言, 断角力度, 磕缺半径倍数)
CHIPS = {
    'ui_back': (0.050, 16000, 61, ('zh', 'en'), 1.0, 1.0),
    'ui_pause': (0.046, 14000, 62, ('zh', 'en'), 1.0, 1.0),
    'ui_title_settings': (0.040, 22000, 63, ('zh', 'en'), 0.8, 1.0),
    'ui_title_paused': (0.040, 22000, 64, ('zh', 'en'), 0.8, 1.0),
    'ui_title_won': (0.044, 26000, 65, ('zh', 'en'), 0.7, 1.0),
    'ui_title_lost': (0.044, 26000, 66, ('zh', 'en'), 0.9, 1.0),
    'ui_title_heroes': (0.044, 26000, 67, ('zh', 'en'), 0.7, 1.0),
    'ui_tablet': (0.036, 20000, 68, ('zh',), 0.5, 1.0),
    'ui_lang_zh': (0.018, 8000, 69, ('zh',), 0.6, 0.55),
    'ui_lang_en': (0.018, 8000, 70, ('zh',), 0.6, 0.55),
    'ui_minus': (0.016, 5000, 71, ('zh',), 0.5, 0.45),
    'ui_plus': (0.016, 5000, 72, ('zh',), 0.5, 0.45),
    'ui_title_select': (0.040, 22000, 74, ('zh', 'en'), 0.8, 1.0),
    'ui_title_stand': (0.044, 26000, 75, ('zh', 'en'), 0.7, 1.0),
    'ui_plate': (0.030, 14000, 73, ('zh',), 0.5, 1.0),
    'ui_hint': (0.034, 22000, 77, ('zh',), 0.5, 1.0),
    'ui_title_ending': (0.046, 28000, 76, ('zh', 'en'), 0.7, 1.0),
}


def chip_stone(key, lang):
    """通用碎石：立面刻字，四个角各斜断一刀（断线落在字外 6 mm 以外），边角磕缺"""
    T, tris, seed, langs, brk, chipk = CHIPS[key]
    ob, hx, Hs, marble, meta = slab_from(f'{key}_{lang}', T, key, tris)
    if meta['text']:
        x0, x1, z0, z1 = ink_box([f'{key}_{l}' for l in langs], meta['grid'], Hs)
    else:   # 空白碑：整面都要留给后写的字，只断很浅的角
        x0, x1, z0, z1 = -hx + 0.025, hx - 0.025, 0.025, Hs - 0.025
    m = 0.006
    mx0, mx1 = x0 + hx - m, hx - x1 - m
    mz0, mz1 = z0 - m, Hs - z1 - m
    rnd = random.Random(seed); ctr = (0.0, Hs / 2)
    for i, (sx, sz, mx, mz) in enumerate(((-1, 1, mx0, mz1), (1, 1, mx1, mz1), (1, -1, mx1, mz0), (-1, -1, mx0, mz0))):
        if rnd.random() < 0.2 and brk < 0.9: continue          # 残碑类偶尔留一个完整的角
        a = max(0.003, mx * rnd.uniform(1.2, 1.8) * brk); b = max(0.003, mz * rnd.uniform(1.2, 1.8) * brk)
        a = min(a, mx * 1.9); b = min(b, mz * 1.9)
        cx, cz = sx * hx, (Hs if sz > 0 else 0.0)
        P = (cx - sx * a, cz + sz * 0.01); Q = (cx + sx * 0.01, cz - sz * b)
        boolean(ob, break_line('q%d' % i, P, Q, ctr, 0.004 * chipk, seed * 7 + i))
    for i in range(4 if chipk > 0.8 else 2):
        p = (rnd.uniform(-hx, hx), rnd.choice((-T / 2, T / 2)), rnd.choice((0.0, Hs)))
        boolean(ob, chip('c%d' % i, p, rnd.uniform(0.005, 0.009) * chipk, seed * 11 + i))
    print('CHIP %s_%s  %.3f × %.3f × %.3f m' % (key, lang, 2 * hx, Hs, T), flush=True)
    return ob


def seal():
    """“无尽”台阶上的铜月桂封印：浮雕高度图（seal_depth.py）→ 6 mm 厚的板 → 和圆柱求交成圆章（直径 40 mm）；边上磕一处"""
    depth, meta = load_depth('seal')
    T = 0.006
    ob, hx, Hs = heightfield_slab(depth, meta['grid'], T, 'seal', target_tris=15000)
    for p in ob.data.polygons: p.material_index = 0
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=128, radius1=meta['R'], radius2=meta['R'], depth=T * 4)
    me = bpy.data.meshes.new('disc'); bm.to_mesh(me); bm.free()
    disc = link(me, 'disc'); disc.rotation_euler = (math.radians(90), 0, 0); disc.location = (0, 0, meta['H'] / 2)
    select_only(disc)
    with bpy.context.temp_override(object=disc, active_object=disc, selected_objects=[disc]):
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    boolean(ob, disc, op='INTERSECT')
    for v in ob.data.vertices: v.co.z -= meta['H'] / 2            # 圆心挪到原点
    # 求交时布尔会塞进一个空材质槽（圆柱没有材质）→ 清空重放；封印整块青铜，面的材质编号清零正好
    bronze = bpy.data.materials.new('bronze'); ob.data.materials.clear(); ob.data.materials.append(bronze); ob.data.materials.append(bronze)
    boolean(ob, chip('c0', (meta['R'] * 0.72, -T / 2, -meta['R'] * 0.69), 0.0035, 77))
    print('SEAL 直径 %.0f mm 厚 %.0f mm' % (meta['R'] * 2000, T * 1000), flush=True)
    return ob


# 11-26 卷云 v1～v3.1 用元球 / 椭球拼 + 扫掠卷带程序建模，像奶油、蜗牛壳、面团，还会打穿小孔 → 全部放弃（见进度文档）。
# 11-26 卷云 v4（现行）：程序建模四版都不像概念图 → P2（参考图 ArtSource/Refs/sw_cloud，banana_pro 照 A4 概念图出的单独雕塑）
#   只用 P2 白模的几何，贴图用这里的卡拉拉大理石烘焙（和台阶 / 残碑同一套质感）。
#   摆正：长轴转到 x；正面视图里下层云带偏左、上层偏右 → 转完后下半部分顶点平均 x < 上半部分（转向和正反面就唯一确定，不会镜像）。
P2_CLOUD = os.path.join(PROJ, 'ArtSource', 'ModelsP2', 'sw_cloud', 'white.glb')
CLOUD_W = 0.50     # 导出宽 0.5 m，Unity 里按摆放位置再缩放


def _sphere(name, c, r, seg=24):
    bm_ = bmesh.new(); bmesh.ops.create_uvsphere(bm_, u_segments=seg, v_segments=seg // 2, radius=r)
    for v in bm_.verts: v.co += c
    me = bpy.data.meshes.new(name); bm_.to_mesh(me); bm_.free()
    return link(me, name)


def keep_largest_shell(ob):
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.verts.ensure_lookup_table()
    par = list(range(len(bm.verts)))
    def fd(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for e in bm.edges: par[fd(e.verts[0].index)] = fd(e.verts[1].index)
    cnt = {}
    for i in range(len(bm.verts)): r = fd(i); cnt[r] = cnt.get(r, 0) + 1
    big = max(cnt, key=cnt.get)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if fd(v.index) != big], context='VERTS')
    print('  只留最大壳：去掉 %d 个壳，留 %d 顶点' % (len(cnt) - 1, cnt[big]), flush=True)
    bm.to_mesh(ob.data); bm.free(); ob.data.update()


def p2_cloud():
    bpy.ops.import_scene.gltf(filepath=P2_CLOUD)
    ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for o in bpy.context.scene.objects: o.select_set(o in ms)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = 'cover_cloud'
    select_only(ob); bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in list(bpy.context.scene.objects):
        if o != ob: bpy.data.objects.remove(o, do_unlink=True)
    V = [v.co.copy() for v in ob.data.vertices]
    ext = [max(v[i] for v in V) - min(v[i] for v in V) for i in range(3)]
    zmed = sorted(v.z for v in V)[len(V) // 2]
    best = None
    for ang in ((0, 90, 180, 270) if ext[0] >= ext[1] else (90, 270)):
        c, s_ = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        lo = [v.x * c - v.y * s_ for v in V if v.z < zmed]; hi = [v.x * c - v.y * s_ for v in V if v.z >= zmed]
        score = sum(hi) / len(hi) - sum(lo) / len(lo)       # 上层偏右 − 下层偏左，越大越对
        if ext[0] >= ext[1] and ang in (90, 270): continue
        if best is None or score > best[0]: best = (score, ang)
    print('CLOUD 摆正：绕 z 转', best[1], '°  上下层 x 差', round(best[0], 3), flush=True)
    # 直接转顶点（glTF 导入的物体是四元数旋转模式，改 rotation_euler 不起作用）
    c, s_ = math.cos(math.radians(best[1])), math.sin(math.radians(best[1]))
    for v in ob.data.vertices: v.co = Vector((v.co.x * c - v.co.y * s_, v.co.x * s_ + v.co.y * c, v.co.z))
    V = [v.co for v in ob.data.vertices]
    mn = Vector([min(v[i] for v in V) for i in range(3)]); mx = Vector([max(v[i] for v in V) for i in range(3)])
    k = CLOUD_W / (mx.x - mn.x); ctr = (mn + mx) / 2
    for v in ob.data.vertices: v.co = Vector(((v.co.x - ctr.x) * k, (v.co.y - ctr.y) * k, (v.co.z - mn.z) * k))
    # P2 原网格有开口 / 非流形 / 自穿插 → 体素重建成一整块封闭实体（0.5 m 宽 / 1.4 mm 体素 ≈ 360 格，卷涡刻线保得住）
    # 小开口塞小球（卷心等处 P2 原本开着口 → 重建后成贯通孔、卷心看到小黑洞）。
    #   直接补面会和周围曲面穿插（贯通孔反而从 4 涨到 93）→ 改成在开口处放个球，体素重建时自动并成一体。半径 > 2 cm 的大口不塞（多在底面）
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    be = {e for e in bm.edges if e.is_boundary}; seen = set(); plugs = []; nloop = 0
    for e0 in be:
        if e0 in seen: continue
        stack, loop = [e0], []
        while stack:
            e = stack.pop()
            if e in seen: continue
            seen.add(e); loop.append(e)
            for v in e.verts:
                for e2 in v.link_edges:
                    if e2 in be and e2 not in seen: stack.append(e2)
        nloop += 1; pts = [v.co.copy() for e in loop for v in e.verts]
        c = sum(pts, Vector()) / len(pts); rad = max((p - c).length for p in pts)
        if rad < 0.02: plugs.append((c, max(rad * 1.35, 0.002)))
    bm.free()
    for k_, (c, rad) in enumerate(plugs): _sphere('plug%d' % k_, c, rad)
    if plugs:
        for o in bpy.context.scene.objects: o.select_set(o.name.startswith('plug') or o == ob)
        bpy.context.view_layer.objects.active = ob; bpy.ops.object.join()
    print('  开口 %d 个，塞球 %d 个' % (nloop, len(plugs)), flush=True)
    # 先向内加厚 1.5 个体素（同 Tools/p2/blender_repair.py）：单层壳 / 开口处有了厚度，体素重建才不会打碎（不加厚时最大一块只剩 1000 顶点）
    so = ob.modifiers.new('sol', 'SOLIDIFY'); so.thickness = 0.0014 * 1.5; so.offset = -1.0; so.use_quality_normals = True; apply_mods(ob)
    rm = ob.modifiers.new('rm', 'REMESH'); rm.mode = 'VOXEL'; rm.voxel_size = 0.0014; rm.adaptivity = 0.0; apply_mods(ob)
    keep_largest_shell(ob)        # P2 网格里的夹层 / 碎渣重建后成了内部空腔壳和悬浮小块 → 只留最大的一块
    sm = ob.modifiers.new('sm', 'SMOOTH'); sm.factor = 0.45; sm.iterations = 4; apply_mods(ob)   # 体素台阶感磨掉（2 次时刻线边上有锯齿）
    # 底面切平 3 mm（底下是台阶 / 地面，切平后干净）
    bm_ = bmesh.new(); bmesh.ops.create_cube(bm_, size=1.0); me = bpy.data.meshes.new('cut'); bm_.to_mesh(me); bm_.free()
    cut = link(me, 'cut'); cut.scale = (2, 2, 0.5); cut.location = (0, 0, -0.25 + 0.003)
    boolean(ob, cut)
    for v in ob.data.vertices: v.co.z -= 0.003
    dc = ob.modifiers.new('dc', 'DECIMATE'); dc.ratio = min(1.0, 70000 / max(1, len(ob.data.polygons) * 2)); apply_mods(ob)
    ob.data.materials.clear(); ob.data.materials.append(bpy.data.materials.new('marble'))
    print('CLOUD cover_cloud  %.3f × %.3f × %.3f m' % tuple(ob.dimensions), flush=True)
    return ob


# 11-27 用户（图 4）：破顶落下的碎块不能是简单几何体（原来是 Unity 立方体拉伸）→ 程序生成的不规则碎石：
#   压扁椭球里随机撒点取凸包（有棱有角的石片）→ 轻倒角 → 细分 + 细碎起伏 → 减面到约 300 面；卡拉拉大理石烘焙 256。
#   Unity 里按碎块尺寸非等比缩放（形状本身就不规则，不会显得是拉伸的方块）；天花板灰泥块用同一批形状换灰泥材质。
RUBBLE_N = 8


def rubble(k):
    rnd = random.Random(900 + k)
    sx, sy, sz = rnd.uniform(0.85, 1.15), rnd.uniform(0.6, 1.0), rnd.uniform(0.3, 0.65)
    bm = bmesh.new()
    for _ in range(rnd.randint(11, 17)):
        d = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized()
        r = rnd.uniform(0.55, 1.0)
        bm.verts.new(Vector((d.x * sx * r, d.y * sy * r, d.z * sz * r)) * 0.05)   # 约 10 cm 见方，Unity 里再缩放
    res = bmesh.ops.convex_hull(bm, input=list(bm.verts))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    me = bpy.data.meshes.new(f'rubble{k}'); bm.to_mesh(me); bm.free()
    ob = link(me, f'cover_rubble_{k}')
    bv = ob.modifiers.new('bv', 'BEVEL'); bv.width = 0.0025; bv.segments = 2; bv.limit_method = 'ANGLE'; apply_mods(ob)
    rm = ob.modifiers.new('rm', 'REMESH'); rm.mode = 'VOXEL'; rm.voxel_size = 0.0012; apply_mods(ob)
    tex = bpy.data.textures.new(f'n{k}', 'CLOUDS'); tex.noise_scale = 0.012; tex.noise_depth = 2
    ds = ob.modifiers.new('ds', 'DISPLACE'); ds.texture = tex; ds.strength = 0.0025; ds.mid_level = 0.5; apply_mods(ob)
    dc = ob.modifiers.new('dc', 'DECIMATE'); dc.ratio = min(1.0, 320 / max(1, len(ob.data.polygons) * 2)); apply_mods(ob)
    ob.data.materials.append(bpy.data.materials.new('marble'))
    print('RUBBLE %d  %.3f × %.3f × %.3f m' % (k, *ob.dimensions), flush=True)
    return ob


BUILDERS = {'cover_stele_zh': lambda: stele_hf('zh'), 'cover_stele_en': lambda: stele_hf('en'), 'cover_seal': seal}
for _k in STEPS:
    for _l in LAYOUT['steps'][_k].get('langs', ('zh', 'en')):
        BUILDERS[f'cover_{_k}_{_l}'] = (lambda k=_k, l=_l: step_block(k, l))
for _l in ('zh', 'en'):
    BUILDERS[f'cover_quit_{_l}'] = (lambda l=_l: quit_stone(l))
BUILDERS['cover_cloud'] = p2_cloud
for _k in range(RUBBLE_N):
    BUILDERS[f'cover_rubble_{_k}'] = (lambda k=_k: rubble(k))
for _k, _v in CHIPS.items():
    for _l in _v[3]:
        BUILDERS[f'cover_{_k}_{_l}'] = (lambda k=_k, l=_l: chip_stone(k, l))
RES_OF = {'cover_stele_zh': 2048, 'cover_stele_en': 2048, 'cover_seal': 512, 'cover_cloud': 2048, **{f'cover_ui_tier{i}_zh': 512 for i in range(1, 13)}, **{f'cover_rubble_{i}': 256 for i in range(8)}}
MAT_OF = {'cover_seal': 'bronze_material'}   # 函数在后面才定义，这里先记名字   # 其他（台阶 / 碎石）1024：面积小，0.35 mm / 像素已够头显近看


# ───────── 清理 / 检查 / 展 UV / 烘焙 / 导出 ─────────
def cleanup(ob):
    """布尔在槽口（刻刀面几乎贴着石面）会留下 0.01～0.25 mm 的细碎面和 T 形接缝 → 合并 0.03 mm 内的点、塌掉极短边、
    删掉多出来的面、补小洞，反复到干净（最多 6 轮）"""
    for it in range(6):
        bm = bmesh.new(); bm.from_mesh(ob.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=3e-5 if it else 1e-6)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        short = [e for e in bm.edges if e.calc_length() < 3e-5]
        if short: bmesh.ops.collapse(bm, edges=short, uvs=False)
        bad = [f for f in bm.faces if f.calc_area() < 1e-12]
        if bad:
            es = list({min(f.edges, key=lambda e: e.calc_length()) for f in bad if f.is_valid})
            bmesh.ops.collapse(bm, edges=es, uvs=False)
        # 一条边挂 3 个以上面：删掉挂在上面的最小那片（通常是布尔残片），再补洞
        over = [e for e in bm.edges if len(e.link_faces) > 2]
        kill = {min(e.link_faces, key=lambda f: f.calc_area()) for e in over}
        if kill: bmesh.ops.delete(bm, geom=list(kill), context='FACES')
        loose = [v for v in bm.verts if not v.link_faces]
        if loose: bmesh.ops.delete(bm, geom=loose, context='VERTS')
        bnd = [e for e in bm.edges if e.is_boundary]
        if bnd:
            r = bmesh.ops.holes_fill(bm, edges=bnd, sides=12)
            if r['faces']: bmesh.ops.triangulate(bm, faces=r['faces'])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        n_bad = sum(1 for e in bm.edges if not e.is_manifold) + sum(1 for f in bm.faces if f.calc_area() < 1e-12)
        if n_bad and it >= 2:
            # 兜底：破边周围两圈面挖掉，整洞补平（洞都 < 1 mm，在槽口 / 槽底，补平看不出来）
            seed = {v for e in bm.edges if not e.is_manifold for v in e.verts}
            for _ in range(2): seed |= {w for v in seed for e in v.link_edges for w in e.verts}
            dead = {f for v in seed for f in v.link_faces}
            bmesh.ops.delete(bm, geom=list(dead), context='FACES')
            loose = [v for v in bm.verts if not v.link_faces]
            if loose: bmesh.ops.delete(bm, geom=loose, context='VERTS')
            bnd = [e for e in bm.edges if e.is_boundary]
            r = bmesh.ops.holes_fill(bm, edges=bnd, sides=0)
            if r['faces']: bmesh.ops.triangulate(bm, faces=r['faces'], quad_method='BEAUTY', ngon_method='BEAUTY')
            for f in r['faces']: f.material_index = 1 if any(g.material_index == 1 for e in f.edges for g in e.link_faces if g is not f) else 0
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            n_bad = sum(1 for e in bm.edges if not e.is_manifold) + sum(1 for f in bm.faces if f.calc_area() < 1e-12)
        bm.to_mesh(ob.data); bm.free()
        if n_bad == 0: break


def check(ob):
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.normal_update()
    r = dict(tris=len(bm.faces), nonmanifold=sum(1 for e in bm.edges if not e.is_manifold),
             degenerate=sum(1 for f in bm.faces if f.calc_area() < 1e-12), loose=sum(1 for v in bm.verts if not v.link_faces),
             inside_out=bm.calc_volume(signed=True) < 0, gold_faces=sum(1 for f in bm.faces if f.material_index == 1))
    # 亏格（贯通孔个数）：封闭网格 χ = V − E + F = 2 × 壳数 − 2 × 亏格
    par = list(range(len(bm.verts)))
    def fd(i):
        while par[i] != i: par[i] = par[par[i]]; i = par[i]
        return i
    for e in bm.edges: par[fd(e.verts[0].index)] = fd(e.verts[1].index)
    shells = len({fd(i) for i in range(len(bm.verts))})
    r['genus'] = (2 * shells - (len(bm.verts) - len(bm.edges) + len(bm.faces))) // 2; r['shells'] = shells
    bm.free(); return r


XATLAS_OF = {'cover_cloud'}   # 有机曲面（体素重建的 P2 件）：smart_project 切成成千上万个小岛 → 烘焙后刻线里冒黑点（11-26 卷云暗像素 3.7%）


def unwrap_xatlas(ob, res):
    """xatlas 分块（系统 Python 跑 Tools/p2/xatlas_uv.py，同 blender_repair.py）：先三角化，按三角形顺序把每个角的 UV 读回来"""
    import numpy as np, subprocess, tempfile
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
    if not ob.data.uv_layers: ob.data.uv_layers.new(name='UVMap')
    nv = len(ob.data.vertices); V = np.empty(nv * 3, np.float32); ob.data.vertices.foreach_get('co', V)
    F = np.array([p.vertices[:] for p in ob.data.polygons], np.int32)
    td = tempfile.mkdtemp(); fi, fo = os.path.join(td, 'in.npz'), os.path.join(td, 'out.npz')
    np.savez(fi, verts=V.reshape(-1, 3), faces=F)
    r = subprocess.run(['/usr/bin/env', 'python3', os.path.join(PROJ, 'Tools', 'p2', 'xatlas_uv.py'), fi, fo, str(res), '6'],
                       capture_output=True, text=True, env={k: v for k, v in os.environ.items() if not k.startswith('PYTHON')})
    print(r.stdout.strip(), r.stderr.strip()[-400:], flush=True)
    cu = np.load(fo)['corner_uv'].reshape(-1, 2)
    loop_order = np.array([li for p in ob.data.polygons for li in p.loop_indices])
    uvs = np.empty((len(ob.data.loops), 2), np.float32); uvs[loop_order] = cu
    ob.data.uv_layers.active.data.foreach_set('uv', uvs.ravel())


def unwrap(ob):
    if ob.name in XATLAS_OF: return unwrap_xatlas(ob, RES_OF.get(ob.name, 1024))
    select_only(ob)
    with bpy.context.temp_override(active_object=ob, object=ob, selected_objects=[ob], edit_object=ob):
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(32), island_margin=0.004, area_weight=0.0, scale_to_bounds=True)
        try: bpy.ops.uv.pack_islands(rotate=True, margin=0.004, shape_method='CONCAVE')
        except TypeError: bpy.ops.uv.pack_islands(rotate=True, margin=0.004)
        bpy.ops.object.mode_set(mode='OBJECT')


def carrara_material():
    """封面用卡拉拉白大理石（只用于烘焙）：暖白底 + 淡灰云斑 + 带分叉的灰色主纹脉（fbm 的等值线）+ 极淡细纹 + 微黄包浆；
    半哑光（磨旧的抛光面），不要裂纹（裂纹 / 等高线式细纹在大面积白石上像干裂的漆）。按物体坐标（米）三维采样 → 无接缝。
    返回值和 stone_shader.stone_material 相同：(mat, out, em, pr, col, rough)"""
    mat = bpy.data.materials.new('bake_carrara'); mat.use_nodes = True
    nt = mat.node_tree; N = nt.nodes; L = nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial'); em = N.new('ShaderNodeEmission'); pr = N.new('ShaderNodeBsdfPrincipled')
    tc = N.new('ShaderNodeTexCoord'); P = tc.outputs['Object']
    def noise(scale, detail, rough=0.55, dist=0.0, vec=P):
        n = N.new('ShaderNodeTexNoise'); n.noise_dimensions = '3D'
        n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
        n.inputs['Roughness'].default_value = rough; n.inputs['Distortion'].default_value = dist
        L.new(vec, n.inputs['Vector']); return n.outputs['Fac']
    def m(o, a, b=0.0, clamp=False):
        n = N.new('ShaderNodeMath'); n.operation = o; n.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]
    def rgb(c):
        n = N.new('ShaderNodeRGB'); n.outputs[0].default_value = (*c, 1); return n.outputs[0]
    def mix(a, b, f):
        n = N.new('ShaderNodeMix'); n.data_type = 'RGBA'
        for sock, v in ((n.inputs['Factor'], f), (n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(v, (int, float)): sock.default_value = v
            else: L.new(v, sock)
        return n.outputs[2]
    def vein(scale, width, detail, dist):
        # fbm 在 0.5 附近的等值线 = 一条蜿蜒、自带分叉的细线；width 越大线越细
        return m('SUBTRACT', 1.0, m('MULTIPLY', m('ABSOLUTE', m('SUBTRACT', noise(scale, detail, 0.62, dist), 0.5)), width), clamp=True)
    cloud = noise(5.0, 6, 0.5)
    col = mix(rgb((0.935, 0.920, 0.885)), rgb((0.80, 0.80, 0.80)), m('MULTIPLY', m('SUBTRACT', cloud, 0.32), 2.2, clamp=True))
    v1 = vein(2.2, 42.0, 9, 0.35)          # 主纹脉：细而深（11-25 试过 26 淡得看不见、15 糊成一片）
    halo = vein(2.2, 7.0, 9, 0.35)         # 纹脉外的灰晕（真大理石纹脉边缘是晕开的）
    v1 = m('MULTIPLY', v1, m('SUBTRACT', m('MULTIPLY', noise(1.3, 3), 2.2), 0.55, clamp=True))   # 主纹脉断续、有浓有淡
    v2 = m('MULTIPLY', vein(6.5, 55.0, 8, 0.2), 0.35)                                            # 极淡细纹
    col = mix(col, rgb((0.72, 0.73, 0.74)), m('MULTIPLY', halo, 0.22))
    col = mix(col, rgb((0.36, 0.37, 0.40)), m('MULTIPLY', v1, 0.92))
    col = mix(col, rgb((0.62, 0.63, 0.64)), v2)
    col = mix(col, rgb((0.90, 0.84, 0.72)), m('MULTIPLY', m('SUBTRACT', noise(1.6, 4), 0.45, clamp=True), 0.45))   # 微黄包浆
    grain = noise(380.0, 3, 0.6)
    rough = m('ADD', 0.34, m('ADD', m('MULTIPLY', m('SUBTRACT', noise(9.0, 4), 0.5), 0.16), m('MULTIPLY', v1, 0.08)))
    bump = N.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.06; bump.inputs['Distance'].default_value = 0.0004
    L.new(m('ADD', grain, m('MULTIPLY', v1, -0.4)), bump.inputs['Height'])
    L.new(bump.outputs['Normal'], pr.inputs['Normal'])
    L.new(col, pr.inputs['Base Color'])
    return mat, out, em, pr, col, rough


def bronze_material():
    """铜月桂封印（只用于烘焙）：古铜底色 + 凹处铜绿（AO 找凹处）+ 凸起处被摸亮。返回 7 项：多一个金属度（铜绿处 0）"""
    mat = bpy.data.materials.new('bake_bronze'); mat.use_nodes = True
    nt = mat.node_tree; N = nt.nodes; L = nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial'); em = N.new('ShaderNodeEmission'); pr = N.new('ShaderNodeBsdfPrincipled')
    tc = N.new('ShaderNodeTexCoord')
    def m(o, a, b=0.0, clamp=False):
        n = N.new('ShaderNodeMath'); n.operation = o; n.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]
    def rgb(c):
        n = N.new('ShaderNodeRGB'); n.outputs[0].default_value = (*c, 1); return n.outputs[0]
    def mix(a, b, f):
        n = N.new('ShaderNodeMix'); n.data_type = 'RGBA'
        for sock, v in ((n.inputs['Factor'], f), (n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(v, (int, float)): sock.default_value = v
            else: L.new(v, sock)
        return n.outputs[2]
    ao = N.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value = 0.0018; ao.samples = 16; ao.only_local = True
    nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 260; nz.inputs['Detail'].default_value = 6; L.new(tc.outputs['Object'], nz.inputs['Vector'])
    cav = m('MULTIPLY', m('SUBTRACT', 0.92, ao.outputs['AO']), 4.0, clamp=True)                    # 凹处 → 1
    verd = m('MULTIPLY', cav, m('ADD', 0.55, m('MULTIPLY', nz.outputs['Fac'], 0.7)), clamp=True)   # 铜绿成斑
    col = mix(rgb((0.36, 0.22, 0.11)), rgb((0.55, 0.36, 0.17)), m('SUBTRACT', 1.0, cav, clamp=True))  # 凸起处亮一些（被摸亮）
    col = mix(col, rgb((0.30, 0.50, 0.42)), m('MULTIPLY', verd, 0.85))
    rough = m('ADD', 0.32, m('MULTIPLY', verd, 0.5))
    metal = m('SUBTRACT', 1.0, m('MULTIPLY', verd, 0.9), clamp=True)
    L.new(col, pr.inputs['Base Color'])
    return mat, out, em, pr, col, rough, metal


def bake_self(ob, name, res=RES, mat_fn=None):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 16; sc.cycles.use_denoising = False
    try:
        pref = bpy.context.preferences.addons['cycles'].preferences; pref.compute_device_type = 'METAL'; pref.get_devices()
        for d in pref.devices: d.use = True
        sc.cycles.device = 'GPU'
    except Exception as ex: print('GPU 不可用', ex)
    res7 = (mat_fn or carrara_material)()
    mat, out, em, pr, col, rough = res7[:6]; metal = res7[6] if len(res7) > 6 else None
    # 布尔会往材质槽里塞空槽（刻刀 / 磕缺小球没有材质）→ 空槽补上，保证槽 0 = 石材、槽 1 = 金箔 / 同材质
    while len(ob.data.materials) < 2: ob.data.materials.append(None)
    for i, mm_ in enumerate(ob.data.materials):
        if mm_ is None: ob.data.materials[i] = bpy.data.materials.new('slot%d' % i)
    keep = list(ob.data.materials)
    # 只换槽里的材质、不清空槽：Blender 5.2 里 materials.clear() 会把每个面的材质编号一起清成 0（11-25 金箔槽因此丢了）
    for i in range(len(ob.material_slots)): ob.material_slots[i].material = mat   # 两个槽都用烘焙材质（金槽也要有底色，Unity 里会换掉）
    nt = mat.node_tree
    tn = nt.nodes.new('ShaderNodeTexImage')
    imgs = {}
    for k, srgb in (('albedo', True), ('rough', False), ('normal', False)) + ((('metal', False),) if metal is not None else ()):
        img = bpy.data.images.new(f'{name}_{k}', res, res, alpha=False); img.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'; imgs[k] = img
    bk = sc.render.bake; bk.use_selected_to_active = False; bk.margin = 32; bk.margin_type = 'EXTEND'
    select_only(ob)
    def run(kind, img, src):
        tn.image = img; nt.nodes.active = tn
        for l in list(nt.links):
            if l.to_node == out: nt.links.remove(l)
        if src == 'normal': nt.links.new(pr.outputs[0], out.inputs[0])
        else: nt.links.new(src, em.inputs['Color']); nt.links.new(em.outputs[0], out.inputs[0])
        with bpy.context.temp_override(active_object=ob, object=ob, selected_objects=[ob]):
            if kind == 'NORMAL': bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
            else: bpy.ops.object.bake(type='EMIT')
        img.filepath_raw = os.path.join(TEX, f'{img.name}.png'); img.file_format = 'PNG'; img.save()
    run('EMIT', imgs['albedo'], col)
    rgb = nt.nodes.new('ShaderNodeCombineColor')
    for i in range(3): nt.links.new(rough, rgb.inputs[i])
    run('EMIT', imgs['rough'], rgb.outputs[0])
    run('NORMAL', imgs['normal'], 'normal')
    if metal is not None:
        mc = nt.nodes.new('ShaderNodeCombineColor')
        for i in range(3): nt.links.new(metal, mc.inputs[i])
        run('EMIT', imgs['metal'], mc.outputs[0])
    nt.nodes.remove(tn)
    # 最终材质：大理石 = 烘焙贴图；金箔 = 金属金（Unity 里换成可点亮的金箔材质）
    mm = keep[0]; mm.use_nodes = True; N = mm.node_tree.nodes; Lk = mm.node_tree.links
    for n in list(N): N.remove(n)
    o = N.new('ShaderNodeOutputMaterial'); p = N.new('ShaderNodeBsdfPrincipled'); Lk.new(p.outputs[0], o.inputs[0])
    ta = N.new('ShaderNodeTexImage'); ta.image = imgs['albedo']; Lk.new(ta.outputs['Color'], p.inputs['Base Color'])
    tr = N.new('ShaderNodeTexImage'); tr.image = imgs['rough']; sp = N.new('ShaderNodeSeparateColor'); Lk.new(tr.outputs['Color'], sp.inputs[0]); Lk.new(sp.outputs[0], p.inputs['Roughness'])
    tnm = N.new('ShaderNodeTexImage'); tnm.image = imgs['normal']; nm = N.new('ShaderNodeNormalMap'); Lk.new(tnm.outputs['Color'], nm.inputs['Color']); Lk.new(nm.outputs[0], p.inputs['Normal'])
    gm = keep[1]; gm.use_nodes = True; G = gm.node_tree.nodes
    for n in list(G): G.remove(n)
    go = G.new('ShaderNodeOutputMaterial'); gp = G.new('ShaderNodeBsdfPrincipled'); gm.node_tree.links.new(gp.outputs[0], go.inputs[0])
    gp.inputs['Base Color'].default_value = (0.80, 0.58, 0.24, 1); gp.inputs['Metallic'].default_value = 1.0; gp.inputs['Roughness'].default_value = 0.38
    ob.material_slots[0].material = mm; ob.material_slots[1].material = gm


def preview(ob, name, fast=False):
    """检查用渲染：正面 / 左前 45° / 刻字近景（暖色主光左前方、弱补光，和封面氛围一致）"""
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 64; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1400, 1000
    if fast:   # 调形体：小图、少采样、走 GPU（机器忙时 CPU 渲染会被饿死）
        sc.cycles.samples = 16; sc.render.resolution_x, sc.render.resolution_y = 900, 640
        try:
            pref = bpy.context.preferences.addons['cycles'].preferences; pref.compute_device_type = 'METAL'; pref.get_devices()
            for d in pref.devices: d.use = True
            sc.cycles.device = 'GPU'
        except Exception as ex: print('GPU 不可用', ex)
    w = bpy.data.worlds.new('w'); w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.05, 0.045, 0.04, 1); sc.world = w
    def light(n, loc, e, size, col):
        l = bpy.data.lights.new(n, 'AREA'); l.energy = e; l.size = size; l.color = col
        lo = bpy.data.objects.new(n, l); lo.location = loc; sc.collection.objects.link(lo)
        d = Vector(ob.location) + Vector((0, 0, 0.2)) - Vector(loc); lo.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    light('key', (-0.8, -1.0, 0.9), 60, 0.6, (1.0, 0.86, 0.68)); light('fill', (0.9, -0.8, 0.3), 10, 1.0, (0.7, 0.78, 1.0))
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]; ctr = sum(bb, Vector()) / 8
    for tag, off, lens, tgt in (('front', (0, -1.1, 0.05), 50, ctr), ('angle', (-0.75, -0.8, 0.25), 50, ctr), ('close', (0.05, -0.32, 0.03), 50, ctr + Vector((0.02, 0, 0.0)))):
        if fast and tag == 'close': continue
        cam.data.lens = lens; cam.location = ctr + Vector(off)
        cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(PRE, f'{name}_{tag}.png'); bpy.ops.render.render(write_still=True)


for name, fn in BUILDERS.items():
    if ONLY and name not in ONLY: continue
    reset(); random.seed(1)
    ob = fn()
    cleanup(ob)
    r = check(ob)
    # 平滑着色 + 夹角 > 30° 的边标硬边（槽口 / 断口 / 棱）：顶点能共享，导出量少一半以上（11-25 全平直着色时残碑 58 万顶点）
    for p in ob.data.polygons: p.use_smooth = True
    if name not in XATLAS_OF: ob.data.set_sharp_from_angle(angle=math.radians(30))   # 有机件（卷云）不标硬边：刻线边上的小三角会被逐个标硬，渲出锯齿
    if SHAPE:
        line = f"{name:14s} 三角面 {r['tris']:6d}  非流形边 {r['nonmanifold']}  退化面 {r['degenerate']}  松散点 {r['loose']}  法线朝里 {r['inside_out']}  壳 {r['shells']}  贯通孔 {r['genus']}  尺寸 {[round(d, 3) for d in ob.dimensions]}"
        print(line, flush=True); REPORT.append(line)
        mt = bpy.data.materials.new('white'); mt.use_nodes = True
        bs = mt.node_tree.nodes['Principled BSDF']; bs.inputs['Base Color'].default_value = (0.82, 0.79, 0.74, 1); bs.inputs['Roughness'].default_value = 0.55
        ob.data.materials.clear(); ob.data.materials.append(mt)
        preview(ob, name, fast=True); continue
    if GEOM_ONLY:
        line = f"{name:14s} 三角面 {r['tris']:6d}  非流形边 {r['nonmanifold']}  退化面 {r['degenerate']}  松散点 {r['loose']}  法线朝里 {r['inside_out']}  金箔面 {r['gold_faces']}"
        print(line, flush=True); REPORT.append(line)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, name + '_geom.blend')); continue
    unwrap(ob)
    bake_self(ob, name, RES_OF.get(name, 1024), globals()[MAT_OF[name]] if name in MAT_OF else None)
    select_only(ob)
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + '.glb'), export_format='GLB', use_selection=True)
    line = f"{name:14s} 三角面 {r['tris']:6d}  非流形边 {r['nonmanifold']}  退化面 {r['degenerate']}  松散点 {r['loose']}  法线朝里 {r['inside_out']}  金箔面 {r['gold_faces']}  尺寸 {[round(d, 3) for d in ob.dimensions]}"
    print(line, flush=True); REPORT.append(line)
    if PREVIEW: preview(ob, name)
open(os.path.join(OUT, 'report.txt'), 'w').write('\n'.join(REPORT) + '\n')
print('ALL_DONE', flush=True)
