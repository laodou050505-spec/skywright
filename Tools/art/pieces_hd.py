# 《筑天》15 种碎块精模（Blender 程序化建模 + 做旧），导出 GLB 给 Three.js 样张和 Unity 共用。
# 规矩：外形包围盒 = 格子尺寸（1 格 = 5 cm，原点在包围盒最小角）；顶面 / 底面保持平整（叠放接触面），雕刻只在侧面。
# 坐标：用“游戏坐标” (x, 高度 y, z) 建模，换算到 Blender：(x, -z, y)；导出 glTF 时 Blender 的 Z 向上 → y 向上，正好还原。
# 用法：Blender -b --factory-startup -P pieces_hd.py -- <输出目录> [只做哪些形状，逗号分隔]
import bpy, bmesh, math, random, sys, os
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
ONLY = set(argv[1].split(',')) if len(argv) > 1 and argv[1] else None
os.makedirs(OUT, exist_ok=True)
U = 0.05

def B(x, y, z):
    return Vector((x * U, -z * U, y * U))

def reset():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for c in (bpy.data.meshes, bpy.data.curves, bpy.data.textures, bpy.data.collections):
        for d in list(c):
            if d.users == 0: c.remove(d)

def link(me, name):
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob

# ── 基本体（游戏坐标、格为单位）──
def box(x0, y0, z0, x1, y1, z1, parts):
    bm = bmesh.new()
    vs = [bm.verts.new(B(x, y, z)) for x, y, z in [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]]
    for f in [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]: bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('b'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))

def prism_xy(pts, z0, z1, parts):
    """截面 (x, y) 沿 z 从 z0 挤到 z1"""
    bm = bmesh.new()
    f = [bm.verts.new(B(x, y, z0)) for x, y in pts]; b = [bm.verts.new(B(x, y, z1)) for x, y in pts]
    bm.faces.new(f); bm.faces.new(list(reversed(b)))
    n = len(pts)
    for i in range(n): j = (i + 1) % n; bm.faces.new((f[i], f[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('p'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))

def prism_zy(pts, x0, x1, parts):
    """截面 (z, y) 沿 x 从 x0 挤到 x1（线脚类）"""
    bm = bmesh.new()
    f = [bm.verts.new(B(x0, y, z)) for z, y in pts]; b = [bm.verts.new(B(x1, y, z)) for z, y in pts]
    bm.faces.new(f); bm.faces.new(list(reversed(b)))
    n = len(pts)
    for i in range(n): j = (i + 1) % n; bm.faces.new((f[i], f[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('p'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))

def lathe(cx, cz, prof, parts, seg=72, rfun=None):
    """绕竖直轴车削：prof = [(r, y), ...]；rfun(r, y, angle) 可改半径（凹槽 / 收分）"""
    bm = bmesh.new()
    rings = []
    for (r, y) in prof:
        ring = []
        for k in range(seg):
            a = 2 * math.pi * k / seg
            rr = rfun(r, y, a) if rfun and r > 1e-6 else r
            ring.append(bm.verts.new(B(cx + rr * math.cos(a), y, cz + rr * math.sin(a))))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(seg):
            a, b2 = rings[i][k], rings[i][(k + 1) % seg]; c, d = rings[i + 1][(k + 1) % seg], rings[i + 1][k]
            try: bm.faces.new((a, b2, c, d))
            except ValueError: pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-7)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('l'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))

def leaf(base, d, L, W, T, parts, hd=True, twist=0.0, lo_u=8):
    """披针形叶片（游戏坐标、格为单位）：base = 叶柄处，d = 叶尖方向。
    UV 球按长轴压扁 → 两头收尖（宽度 ∝ (1 - s²)^0.75）→ 沿中脉折成浅 V 形 → 叶尖略下垂；封闭、无破面。"""
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=20 if hd else lo_u, v_segments=12 if hd else 6, radius=1)   # 低模 u 段 = 叶片轮廓点数，8 段会变成菱形尖片
    d = Vector(d).normalized(); up0 = Vector((0, 1, 0))
    side = up0.cross(d); side = side.normalized() if side.length > 1e-6 else Vector((1, 0, 0))
    up = d.cross(side).normalized()
    # 绕叶片长轴扭一点
    side, up = side * math.cos(twist) + up * math.sin(twist), up * math.cos(twist) - side * math.sin(twist)
    for v in bm.verts:
        sx, sy, sz = v.co                                  # sx 沿长度（-1～1），sy 宽，sz 厚
        t = (sx + 1) / 2                                   # 0 叶柄 → 1 叶尖
        w = (max(0.0, 1 - sx * sx)) ** 0.75 * W * (1.0 - 0.25 * t)
        y = sy / max(1e-6, math.sqrt(max(1e-9, 1 - sx * sx))) * w if abs(sx) < 0.999 else 0.0
        y = max(-W, min(W, y))
        z = sz * T + 0.35 * abs(y) - 0.10 * t * t          # 中脉折痕 + 叶尖下垂
        p = Vector(base) + d * (t * L) + side * y + up * z
        v.co = B(p.x, p.y, p.z)
    me = bpy.data.meshes.new('leaf'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))

def ellipsoid(c, r, parts, rot=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=1)
    m = Matrix.Diagonal((r[0] * U, r[2] * U, r[1] * U, 1))
    if rot: m = rot @ m
    bmesh.ops.transform(bm, matrix=Matrix.Translation(B(*c)) @ m, verts=bm.verts)
    me = bpy.data.meshes.new('e'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))

def torus(c, R, r, parts, axis='y', scale=(1, 1, 1)):
    bm = bmesh.new()
    seg, side = 48, 12
    vs = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; row = []
        for j in range(side):
            b2 = 2 * math.pi * j / side
            p = Vector(((R + r * math.cos(b2)) * math.cos(a), r * math.sin(b2), (R + r * math.cos(b2)) * math.sin(a)))   # 游戏坐标，环绕竖直轴
            if axis == 'z': p = Vector((p.x, p.z, -p.y))      # 环面朝前（绕 z 轴）
            if axis == 'x': p = Vector((p.y, p.x, p.z))
            p = Vector((p.x * scale[0], p.y * scale[1], p.z * scale[2]))
            row.append(bm.verts.new(B(c[0] + p.x, c[1] + p.y, c[2] + p.z)))
        vs.append(row)
    for i in range(seg):
        for j in range(side):
            bm.faces.new((vs[i][j], vs[(i + 1) % seg][j], vs[(i + 1) % seg][(j + 1) % side], vs[i][(j + 1) % side]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('t'); bm.to_mesh(me); bm.free(); parts.append(link(me, 'part'))

def spiral(center, r0, turns, tube, parts, axis='z', sign=1, shrink=0.55):
    """涡卷螺旋线（贴在端面上的凸起螺旋带）；axis = 螺旋所在平面的法线方向（游戏坐标）"""
    cu = bpy.data.curves.new('sp', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = tube * U; cu.bevel_resolution = 3
    sp = cu.splines.new('POLY'); n = int(turns * 48)
    sp.points.add(n - 1)
    for i in range(n):
        t = i / (n - 1); a = sign * t * turns * 2 * math.pi
        rr = r0 * (1 - shrink * t)
        if axis == 'z': p = (center[0] + rr * math.cos(a), center[1] + rr * math.sin(a), center[2])
        else: p = (center[0], center[1] + rr * math.sin(a), center[2] + rr * math.cos(a))
        sp.points[i].co = (*B(*p), 1)
    ob = bpy.data.objects.new('sp', cu); bpy.context.scene.collection.objects.link(ob)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bpy.data.objects.remove(ob)
    parts.append(link(me, 'part'))

# ── 各形状（尺寸见方案 5.1 / Unity PieceShapes）──
def rustic(x0, y0, z0, x1, y1, z1, P, m=0.09, d=0.05):
    """粗琢石块：芯块四边内缩 d，四个侧面各一块凸起的面板（四周留出 m 宽的凹边框）"""
    box(x0 + d, y0, z0 + d, x1 - d, y1, z1 - d, P)
    box(x0 + m, y0 + m, z0, x1 - m, y1 - m, z1, P)      # 前后面板
    box(x0, y0 + m, z0 + m, x1, y1 - m, z1 - m, P)      # 左右面板

def build(name):
    P = []
    if name == 'cube':
        rustic(0, 0, 0, 1, 1, 1, P)
    elif name == 'bar':
        # 多立克檐壁：上下两条带 + 中间檐壁，前后两面各 3 块三竖槽板、2 块带浮雕圆饰的间板
        box(0, 0, 0.08, 3, 1, 0.92, P)                      # 芯
        box(0, 0.84, 0, 3, 1, 1, P); box(0, 0, 0.03, 3, 0.12, 0.97, P)   # 檐带 / 底带
        for z0, z1, sgn in [(0, 0.08, -1), (0.92, 1, 1)]:
            for k in range(3):
                cx = 0.25 + k * 1.25
                for s in range(3):                          # 三竖槽 = 三根竖条
                    box(cx - 0.18 + s * 0.13, 0.14, z0 if sgn < 0 else 0.92, cx - 0.08 + s * 0.13, 0.82, 0.92 + 0.0 if sgn > 0 else 0.08, P) if False else None
                box(cx - 0.18, 0.14, z0, cx - 0.14, 0.82, z1, P); box(cx - 0.05, 0.14, z0, cx - 0.01, 0.82, z1, P)
                box(cx + 0.08, 0.14, z0, cx + 0.12, 0.82, z1, P); box(cx - 0.2, 0.74, z0, cx + 0.14, 0.82, z1, P)
                for g in range(3): ellipsoid((cx - 0.14 + g * 0.11, 0.12, z0 + (0.04 if sgn < 0 else 0.04)), (0.03, 0.025, 0.03), P)   # 水滴饰
            for m in range(2):
                mx = 0.875 + m * 1.25
                torus((mx, 0.47, 0.08 if sgn < 0 else 0.92), 0.17, 0.035, P, axis='z')
                for p in range(8):
                    a = p * math.pi / 4
                    ellipsoid((mx + 0.11 * math.cos(a), 0.47 + 0.11 * math.sin(a), 0.07 if sgn < 0 else 0.93), (0.06, 0.035, 0.035), P,
                              rot=Matrix.Rotation(-a if sgn < 0 else a, 4, 'Y'))
    elif name == 'slab':
        # 檐口板：下层齿饰、上层枭混线脚，两长边各一排
        box(0.12, 0, 0.12, 2.88, 0.5, 1.88, P)
        prism_zy([(0, 0.3), (2, 0.3), (2, 0.38), (1.96, 0.42), (1.96, 0.5), (0.04, 0.5), (0.04, 0.42), (0, 0.38)], 0, 3, P)
        box(0, 0, 0.06, 3, 0.08, 1.94, P)
        for side in (0, 1):
            for k in range(13):
                x = 0.12 + k * 0.215
                box(x, 0.1, 0.0 if side == 0 else 1.88, x + 0.12, 0.28, 0.12 if side == 0 else 2.0, P)
        for side in (0, 1):
            for k in range(8):
                z = 0.12 + k * 0.22
                box(0.0 if side == 0 else 2.88, 0.1, z, 0.12 if side == 0 else 3.0, 0.28, z + 0.12, P)
    elif name == 'lcorner':
        prism_xy_l = [(0, 0), (2, 0), (2, 1), (1, 1), (1, 2), (0, 2)]
        # 芯（内缩）+ 外侧两面的檐口线脚和齿饰
        box(0.06, 0, 0.06, 2, 1, 0.94, P); box(0.06, 0, 0.94, 0.94, 1, 2, P)
        box(0, 0.78, 0, 2, 1, 1, P); box(0, 0.78, 1, 1, 1, 2, P)                   # 顶部檐带（满尺寸）
        box(0, 0, 0, 2, 0.12, 1, P); box(0, 0, 1, 1, 0.12, 2, P)                   # 底部带
        for k in range(8): x = 0.1 + k * 0.24; box(x, 0.55, 0, x + 0.13, 0.72, 0.06, P)
        for k in range(8): z = 0.1 + k * 0.24; box(0, 0.55, z, 0.06, 0.72, z + 0.13, P)
    elif name == 'zbrick':
        rustic(0, 0, 0, 2, 0.5, 1, P, m=0.06, d=0.035); rustic(1, 0.5, 0, 3, 1, 1, P, m=0.06, d=0.035)
    elif name == 'pillar':
        box(0, 0, 0, 1, 0.16, 1, P); box(0.04, 0.16, 0.04, 0.96, 0.24, 0.96, P)
        box(0.1, 0.24, 0.1, 0.9, 1.74, 0.9, P)
        for (x0, z0, x1, z1) in [(0.18, 0.06, 0.82, 0.1), (0.18, 0.9, 0.82, 0.94), (0.06, 0.18, 0.1, 0.82), (0.9, 0.18, 0.94, 0.82)]:
            box(x0, 0.32, z0, x1, 0.36, z1, P); box(x0, 1.62, z0, x1, 1.66, z1, P)   # 壁板上下框
            box(x0, 0.32, z0, x0 + 0.04 if x1 - x0 > 0.1 else x1, 1.66, z1 if x1 - x0 > 0.1 else z0 + 0.04, P)
            box(x1 - 0.04 if x1 - x0 > 0.1 else x0, 0.32, z0 if x1 - x0 > 0.1 else z1 - 0.04, x1, 1.66, z1, P)
        box(0.04, 1.74, 0.04, 0.96, 1.82, 0.96, P); box(0, 1.82, 0, 1, 2, 1, P)
    elif name == 'column':
        box(0, 0, 0, 1, 0.12, 1, P)                                               # 方础
        lathe(0.5, 0.5, [(0, 0.12), (0.47, 0.12), (0.49, 0.15), (0.47, 0.2), (0.43, 0.22), (0.4, 0.25), (0.42, 0.28), (0.45, 0.3), (0.42, 0.34), (0.4, 0.36), (0, 0.36)], P)
        h0, h1 = 0.36, 2.86
        def flute(r, y, a):
            t = (y - h0) / (h1 - h0)
            base = 0.385 * (1 + 0.035 * math.sin(math.pi * t)) - 0.045 * t          # 收分 + 微鼓
            return base * (1 - 0.07 * max(0.0, math.cos(a * 20)) ** 2)
        lathe(0.5, 0.5, [(0, h0)] + [(0.38, h0 + (h1 - h0) * k / 30) for k in range(31)] + [(0, h1)], P, seg=200, rfun=flute)
        lathe(0.5, 0.5, [(0, 2.84), (0.37, 2.84), (0.4, 2.87), (0.37, 2.9), (0.39, 2.92), (0.42, 3.0), (0, 3.0)], P)
    elif name == 'capital':
        lathe(1, 1, [(0, 0), (0.37, 0), (0.4, 0.04), (0.37, 0.08), (0.36, 0.2), (0, 0.2)], P)       # 柱颈 + 圆箍
        lathe(1, 1, [(0, 0.2), (0.4, 0.2), (0.55, 0.3), (0.66, 0.42), (0.7, 0.5), (0, 0.5)], P)    # 馒形线脚（卵饰的底）
        for k in range(14):                                                                         # 卵箭饰
            a = 2 * math.pi * k / 14
            ellipsoid((1 + 0.6 * math.cos(a), 0.37, 1 + 0.6 * math.sin(a)), (0.075, 0.1, 0.06), P, rot=Matrix.Rotation(-a, 4, 'Z'))
        box(0.15, 0.5, 0.15, 1.85, 0.76, 1.85, P)                                                   # 涡卷枕
        for x in (0.25, 1.75):
            sgn = -1 if x < 1 else 1
            lathe_c = None
            # 涡卷筒（沿 z 贯穿）+ 两端面的螺旋带
            bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=40, radius1=0.235 * U, radius2=0.235 * U, depth=1.84 * U)
            bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
            bmesh.ops.translate(bm, verts=bm.verts, vec=B(x, 0.5, 1))
            me = bpy.data.meshes.new('vol'); bm.to_mesh(me); bm.free(); P.append(link(me, 'part'))
            for z in (0.07, 1.93):
                spiral((x, 0.5, z), 0.2, 2.2, 0.035, P, axis='z', sign=sgn)
                ellipsoid((x, 0.5, z), (0.06, 0.06, 0.04), P)                                        # 涡卷眼
        box(0, 0.76, 0, 2, 0.82, 2, P); box(0.06, 0.82, 0.06, 1.94, 0.88, 1.94, P); box(0, 0.88, 0, 2, 1, 2, P)   # 顶板（满尺寸、平）
    elif name == 'corbel':
        prism_xy([(0.06, 0), (0.94, 0), (0.94, 0.55), (1.1, 0.72), (1.35, 0.86), (1.6, 0.94), (1.94, 1.0), (1.94, 1.36), (0.06, 1.36)], 0.12, 0.88, P)
        box(0, 1.36, 0, 2, 1.5, 1, P); box(0, 0, 0, 1, 0.1, 1, P)
        for z in (0.12, 0.88):                                                                       # 两侧 S 形涡卷
            spiral((0.98, 0.36, z), 0.3, 1.6, 0.05, P, axis='z', sign=1)
            spiral((1.62, 1.12, z), 0.18, 1.4, 0.045, P, axis='z', sign=-1)
        for k in range(3): ellipsoid((1.2 + k * 0.25, 0.92 + k * 0.05, 0.5), (0.14, 0.05, 0.16), P)  # 正面叶饰
    elif name == 'arch':
        cx, ri, ro = 1.5, 0.6, 0.92
        def P2(r, deg): return (cx + r * math.cos(math.radians(deg)), r * math.sin(math.radians(deg)))
        def arc(r, a0, a1, n=10): return [P2(r, a0 + (a1 - a0) * k / n) for k in range(n + 1)]
        cuts = [180, 155, 129, 103]
        for side in (0, 1):
            for i in range(3):
                a0, a1 = cuts[i], cuts[i + 1]
                if side: a0, a1 = 180 - a0, 180 - a1
                AG = globals().get('ARCH_GAP', 0.45)   # 拱石之间的缝（度）；低模用负值让拱石略微重叠，并成一整块
                prism_xy(arc(ri + 0.015, a0 - (AG if not side else -AG), a1 + (AG if not side else -AG)) + arc(ro, a1 + (AG if not side else -AG), a0 - (AG if not side else -AG)), 0.04, 0.96, P)
        kL, kR = P2(ro, 103), P2(ro, 77)
        prism_xy(arc(ri + 0.015, 77.6, 102.4) + [P2(ro, 102.4), (kL[0] + 0.005, 1.0), (kR[0] - 0.005, 1.0), P2(ro, 77.6)], 0.0, 1.0, P)   # 拱心石（前后凸出）
        spL = [(0, 0), P2(ro + 0.01, 180)] + arc(ro + 0.01, 180, 103.2)[1:] + [(kL[0] - 0.005, 1), (0, 1)]
        prism_xy(spL, 0.06, 0.94, P); prism_xy([(3 - x, y) for x, y in reversed(spL)], 0.06, 0.94, P)
        for z in (0.04, 0.96):                                                                       # 拱券线脚（沿外弧一圈凸带）
            for k in range(40):
                a = 180 - 180 * k / 39
                if 99 < a < 81 or 77 < a < 103: continue
                ellipsoid((*P2(ro + 0.02, a), z), (0.05, 0.05, 0.045), P)
            torus((0.42, 0.62, z), 0.12, 0.025, P, axis='z'); torus((2.58, 0.62, z), 0.12, 0.025, P, axis='z')   # 拱肩圆饰
        ellipsoid((1.5, 0.8, 0.03), (0.07, 0.11, 0.03), P); ellipsoid((1.5, 0.8, 0.97), (0.07, 0.11, 0.03), P)   # 拱心石上的叶饰
        box(0, 0, 0.06, 0.9, 0.06, 0.94, P); box(2.1, 0, 0.06, 3, 0.06, 0.94, P)
    elif name == 'stair':
        for i, h in enumerate([0.5, 1.0, 1.5]):
            box(i, 0, 0.03, i + 1, h - 0.06, 0.97, P)
            lathe_n = None
            prism_zy([(0.0, h - 0.06), (1.0, h - 0.06), (1.0, h - 0.02), (0.98, h), (0.02, h), (0.0, h - 0.02)], i, i + 1, P)   # 踏步石板
            box(i + 0.92, h - 0.12, 0.0, i + 1.0, h - 0.06, 1.0, P) if i < 2 else None
    elif name == 'wedge':
        # 山花一角：三角主体（内缩）+ 斜面上两道平行斜檐（截面直接挤出）+ 底下一条横檐
        prism_xy([(0, 0.1), (1.7, 0.1), (0, 0.85)], 0.08, 0.92, P)
        prism_xy([(0, 0.85), (1.7, 0.1), (1.86, 0.1), (0, 0.92)], 0.03, 0.97, P)
        prism_xy([(0, 0.92), (1.86, 0.1), (2.0, 0.1), (2.0, 0.13), (0, 1.0)], 0.0, 1.0, P)
        box(0, 0, 0, 2, 0.1, 1, P)
        torus((0.42, 0.38, 0.08), 0.1, 0.022, P, axis='z'); torus((0.42, 0.38, 0.92), 0.1, 0.022, P, axis='z')   # 山花里的圆饰
    elif name == 'keystone':
        prism_xy([(0.3, 0), (1.1, 0), (1.4, 1), (0, 1)], 0.05, 0.95, P)
        for z in (0.05, 0.95):
            box(0.12, 0.84, z - 0.03 if z < 0.5 else z, 1.28, 0.92, z + 0.0 if z < 0.5 else z + 0.03, P) if False else None
            ellipsoid((0.7, 0.5, z), (0.13, 0.36, 0.035), P)                     # 竖长叶
            for k in range(5):                                                  # 叶脉两侧的小叶
                yy = 0.25 + k * 0.12
                ellipsoid((0.58, yy, z), (0.07, 0.035, 0.03), P, rot=Matrix.Rotation(0.5, 4, 'Y'))
                ellipsoid((0.82, yy, z), (0.07, 0.035, 0.03), P, rot=Matrix.Rotation(-0.5, 4, 'Y'))
        box(0.02, 0.86, 0.0, 1.38, 1.0, 1.0, P)                                 # 顶上一条盖板
        box(0, 0.9, 0, 1.4, 1, 1, P) if False else None
    elif name == 'dome':
        lathe(1, 1, [(0, 0), (1, 0), (1, 0.06), (0.95, 0.1)] + [(0.93 * math.cos(math.radians(a)), 0.1 + 0.8 * math.sin(math.radians(a))) for a in range(5, 90, 5)] + [(0.1, 0.9), (0.1, 0.96), (0.06, 1.0), (0, 1.0)], P, seg=96)
        for k in range(8):                                                                            # 肋
            a = k * math.pi / 4
            for j in range(18):
                t = math.radians(5 + j * 4.6)
                ellipsoid((1 + 0.94 * math.cos(t) * math.cos(a), 0.1 + 0.81 * math.sin(t), 1 + 0.94 * math.cos(t) * math.sin(a)), (0.05, 0.05, 0.05), P)
        torus((1, 0.12, 1), 0.95, 0.04, P)
    elif name == 'wellrim':
        # 井口石圈：中心 (4.3, *, 4.3)；y = 0 为井内深处，y = 1.2 为桌面，石圈顶 y = 1.7
        C = 4.3
        prof = [(3.4, 0.0), (3.4, 1.58), (3.44, 1.66), (3.52, 1.7), (4.08, 1.7), (4.18, 1.67), (4.22, 1.6), (4.17, 1.56), (4.16, 1.5),
                (4.16, 1.27), (4.24, 1.24), (4.3, 1.2), (3.6, 1.2), (3.6, 0.0), (3.4, 0.0)]
        lathe(C, C, prof, P, seg=160)
        if globals().get('DETAIL', True):
            # 外侧回纹饰带（y 1.29～1.47）：按 8×8 回纹格子沿圆周排小凸块
            KEY = ['########', '#.......', '#.#####.', '#.#...#.', '#.#.#.#.', '#...#.#.', '#####.#.', '......#.']
            R0 = 4.16; cells = 224; ch = 0.18 / 8
            for k in range(cells):
                a0 = 2 * math.pi * k / cells; col = k % 8
                for row in range(8):
                    if KEY[row][col] != '#': continue
                    y = 1.29 + (7 - row) * ch
                    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
                    w = 2 * math.pi * R0 / cells * 1.02
                    bmesh.ops.scale(bm, vec=(0.08 * U, w * U, ch * 1.02 * U), verts=bm.verts)
                    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(-a0, 3, 'Z'))
                    bmesh.ops.translate(bm, verts=bm.verts, vec=B(C + (R0 + 0.03) * math.cos(a0), y + ch / 2, C + (R0 + 0.03) * math.sin(a0)))
                    me = bpy.data.meshes.new('mk'); bm.to_mesh(me); bm.free(); P.append(link(me, 'part'))
    elif name == 'laurel':
        # 月桂花环：中心 (1.8, 0.3, 1.8)，枝条半径 1.5。叶子 = 两头尖的披针形 + 中脉折痕（真实结构，不是椭球疙瘩），
        # 成对长在枝条上：沿枝条方向、一片朝外一片朝里各斜 32°、略微上翘；每隔几对一颗月桂果。左右两枝在正前方交汇。
        C = 1.8; Rr = 1.5; hd = globals().get('DETAIL', True)
        torus((C, 0.3, C), Rr, 0.045, P)
        n = 28   # 11-25：40 对短宽叶挤在一起像鳞片 → 28 对细长叶
        for k in range(n):
            a0 = 2 * math.pi * (k + 0.5) / n
            sgn = 1 if k < n // 2 else -1                     # 两枝从后往前长，叶尖朝前方交汇处
            base = Vector((C + Rr * math.cos(a0), 0.3, C + Rr * math.sin(a0)))
            tang = Vector((-math.sin(a0), 0, math.cos(a0))) * sgn
            radial = Vector((math.cos(a0), 0, math.sin(a0)))
            for side in (1, -1):
                # 11-25：斜 32° 时一圈叶尖朝外像尖刺 / 鳞片 → 贴着枝条斜 20°，叶片稍宽稍短（椭圆披针形）
                # 外侧叶上翘多、内侧少：从侧面看得到叶面，而不是一排叶尖
                d = (tang * math.cos(0.42) + radial * side * math.sin(0.42)); d.y = 0.42 if side > 0 else 0.2; d.normalize()
                L = 0.74 + 0.08 * math.sin(k * 2.3 + side)    # 月桂叶长宽比约 3:1（W 是半宽）
                leaf(base + radial * side * 0.035, d, L, 0.12, 0.03, P, hd, twist=side * 0.3, lo_u=12)
            if k % 4 == 2:
                ellipsoid(tuple(base + Vector((0, 0.09, 0)) + radial * 0.02), (0.065, 0.065, 0.065), P)
    elif name == 'brazier':
        # 三足火盆：碗口 y 1.1，三条腿落地
        lathe(0.6, 0.6, [(0, 0.62), (0.18, 0.62), (0.36, 0.7), (0.5, 0.86), (0.58, 1.02), (0.6, 1.1), (0.52, 1.1), (0.46, 0.95), (0.3, 0.8), (0, 0.76)], P, seg=48)
        torus((0.6, 0.98, 0.6), 0.56, 0.035, P)
        for k in range(3):
            a0 = 2 * math.pi * k / 3 + 0.3
            top = (0.6 + 0.34 * math.cos(a0), 0.7, 0.6 + 0.34 * math.sin(a0)); bot = (0.6 + 0.5 * math.cos(a0), 0.06, 0.6 + 0.5 * math.sin(a0))
            d = Vector(B(*bot)) - Vector(B(*top)); L2 = d.length
            bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.035 * U, radius2=0.05 * U, depth=L2)
            q = Vector((0, 0, 1)).rotation_difference(d.normalized())
            bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=q.to_matrix())
            bmesh.ops.translate(bm, verts=bm.verts, vec=(Vector(B(*top)) + Vector(B(*bot))) * 0.5)
            me = bpy.data.meshes.new('leg'); bm.to_mesh(me); bm.free(); P.append(link(me, 'part'))
            ellipsoid(bot, (0.09, 0.06, 0.09), P)                                   # 狮爪脚
    elif name == 'orb':
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=64, v_segments=32, radius=0.45 * U); bmesh.ops.translate(bm, verts=bm.verts, vec=B(0.5, 0.5, 0.5))
        me = bpy.data.meshes.new('orb'); bm.to_mesh(me); bm.free(); P.append(link(me, 'part'))
        torus((0.5, 0.5, 0.5), 0.47, 0.03, P)                                                          # 赤道环
        torus((0.5, 0.5, 0.5), 0.47, 0.025, P, axis='z')                                               # 子午环
        torus((0.5, 0.5, 0.5), 0.47, 0.025, P, axis='x')
    return P

def apply(ob, m):
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob]):
        bpy.ops.object.modifier_apply(modifier=m.name)

def finish(name, P, size, voxel=0.00055, target=24000, erode=1.0, seed=1, chips_col=None):
    random.seed(seed)
    for o in P: o.select_set(True)
    bpy.context.view_layer.objects.active = P[0]
    with bpy.context.temp_override(active_object=P[0], selected_editable_objects=P, selected_objects=P):
        bpy.ops.object.join()
    ob = P[0]; ob.name = name
    # 1) 体素重建：所有部件合成一个封闭表面
    m = ob.modifiers.new('rm', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel; m.adaptivity = 0; apply(ob, m)
    # 2) 边角磕缺：在侧棱 / 顶边随机放几块“碎石”做布尔减
    sx, sy, sz = size
    if erode <= 0: return fit(ob, size)
    chips = chips_col or make_chips(size, seed, erode)
    m = ob.modifiers.new('bo', 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.operand_type = 'COLLECTION'; m.collection = chips
    try: m.solver = 'MANIFOLD'
    except Exception: m.solver = 'EXACT'
    apply(ob, m)
    if not chips_col:
        for o in list(chips.objects): bpy.data.objects.remove(o)
        bpy.data.collections.remove(chips)
    return _erode(ob, size, erode, target)

def make_chips(size, seed, erode):
    """边角磕缺用的“碎石”集合（高模和低模共用同一组，烘焙才对得上）"""
    random.seed(seed * 7919)
    sx, sy, sz = size
    chips = bpy.data.collections.new('chips'); bpy.context.scene.collection.children.link(chips)
    nchip = int(5 + 6 * erode * (sx * sz) ** 0.5)     # 11-24 用户：要更残缺 → 磕缺数量翻倍、尺寸加大
    nbig = (1 if erode < 0.7 else 2) if erode > 0 else 0   # 大断茬：每块 1～2 处，落在竖棱或顶角
    for i in range(nchip + nbig):
        big = i >= nchip
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
        for v in bm.verts: v.co *= 1 + 0.35 * noise.noise(v.co * 2.3 + Vector((i * 1.7, seed * 0.37, 0)))
        r = random.uniform(0.08, 0.22) * erode
        if big:
            # 大断茬：顶角整块崩掉（顶面只缺一角，中间仍平）或竖棱中段断掉一大块
            r = random.uniform(0.3, 0.45) * min(1.0, erode + 0.3) * min(1.0, min(sx, sz) / 1.0)
            x = random.choice([0, sx]); z = random.choice([0, sz])
            y = sy if random.random() < 0.55 else random.uniform(0.3 * sy, 0.7 * sy)
            bmesh.ops.transform(bm, matrix=Matrix.Translation(B(x, y, z)) @ Matrix.Diagonal((r * U, r * U * random.uniform(0.7, 1.1), r * U * random.uniform(0.8, 1.3), 1)), verts=bm.verts)
            me = bpy.data.meshes.new('chip'); bm.to_mesh(me); bm.free()
            co = bpy.data.objects.new('chip', me); chips.objects.link(co)
            continue
        # 随机一条竖棱或顶面外沿
        if random.random() < 0.6:
            x = random.choice([0, sx]); z = random.choice([0, sz]); y = random.uniform(0.1, sy - 0.1)
        else:
            y = random.choice([0, sy]);
            if random.random() < 0.5: x = random.uniform(0, sx); z = random.choice([0, sz])
            else: z = random.uniform(0, sz); x = random.choice([0, sx])
        bmesh.ops.transform(bm, matrix=Matrix.Translation(B(x, y, z)) @ Matrix.Diagonal((r * U, r * U * random.uniform(0.6, 1.2), r * U, 1)), verts=bm.verts)
        me = bpy.data.meshes.new('chip'); bm.to_mesh(me); bm.free()
        co = bpy.data.objects.new('chip', me); chips.objects.link(co)
    return chips

def _erode(ob, size, erode, target):
    sx, sy, sz = size
    # 3) 风化：只侵蚀侧面（顶 / 底面保持平），细碎侵蚀 + 大片起伏
    me = ob.data; me.update()
    vg = ob.vertex_groups.new(name='side')
    for v in me.vertices:
        w = 1.0 - abs(v.normal.z) ** 4
        # 离顶 / 底面很近的点也不动（保证接触面平）
        h = v.co.z / U
        if h < 0.03 or h > sy - 0.03: w = 0.0
        vg.add([v.index], w, 'REPLACE')
    for (kind, scale, strength) in [('CLOUDS', 0.0045, 0.00055 * erode), ('VORONOI', 0.006, 0.00035 * erode)]:
        tx = bpy.data.textures.new('t', kind); tx.noise_scale = scale
        if kind == 'CLOUDS': tx.noise_depth = 4
        m = ob.modifiers.new('d', 'DISPLACE'); m.texture = tx; m.strength = strength; m.mid_level = 0.5; m.vertex_group = 'side'; m.texture_coords = 'LOCAL'
        apply(ob, m)
    # 4) 减面
    nf = len(ob.data.polygons) * 2
    if nf > target:
        m = ob.modifiers.new('dc', 'DECIMATE'); m.decimate_type = 'COLLAPSE'; m.ratio = target / nf; apply(ob, m)
    for p in ob.data.polygons: p.use_smooth = True
    try:
        m = ob.modifiers.new('wn', 'WEIGHTED_NORMAL'); m.keep_sharp = True; apply(ob, m)
    except Exception: pass
    return fit(ob, size)

def fit(ob, size):
    """精确对齐到格子尺寸：包围盒最小角 = 原点，三边 = 格子尺寸（装饰略超出的部分按比例收回，保证叠放不穿插）"""
    me = ob.data
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    tx = (size[0] * U, size[2] * U, size[1] * U)
    lo = (min(xs), max(ys), min(zs)); ext = (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))
    for v in me.vertices:
        v.co.x = (v.co.x - lo[0]) / ext[0] * tx[0]
        v.co.y = (v.co.y - lo[1]) / ext[1] * tx[1]
        v.co.z = (v.co.z - lo[2]) / ext[2] * tx[2]
    me.update()
    for p in ob.data.polygons: p.use_smooth = True
    return ob

def vertex_colors(ob, size, seed, poly=True):
    """顶点色 = 缝里积灰（环境光遮蔽）× 石面深浅变化 × 竖向水渍。Three.js / Unity 里乘到材质颜色上"""
    dg = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(ob, dg)
    me = ob.data
    col = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
    rnd = random.Random(seed)
    dirs = []
    for i in range(14):   # 半球方向（斐波那契）
        z = 1 - (i + 0.5) / 14; r = math.sqrt(1 - z * z); a = i * 2.39996
        dirs.append(Vector((r * math.cos(a), r * math.sin(a), z)))
    off = Vector((rnd.random() * 10, rnd.random() * 10, rnd.random() * 10))
    for v in me.vertices:
        n = v.normal
        t = n.orthogonal().normalized(); bt = n.cross(t)
        occ = 0
        for d in dirs:
            w = t * d.x + bt * d.y + n * d.z
            hit = bvh.ray_cast(v.co + n * 0.0002, w, 0.012)
            if hit[0] is not None: occ += 1
        oc = occ / len(dirs)
        ao = 1.0 - 0.78 * oc ** 1.1
        p = v.co / U
        tone = 0.88 + 0.16 * noise.noise(p * 0.9 + off) + 0.05 * noise.noise(p * 4 + off)
        streak = max(0.0, noise.noise(Vector((p.x * 2.5, p.y * 2.5, p.z * 0.35)) + off)) ** 2   # 竖向拉长的噪声 = 水渍
        top_dirt = 0.0 if n.z < 0.6 else 0.06 * max(0.0, noise.noise(p * 2 + off))
        r_, g_, b_ = ao * tone, ao * tone, ao * tone
        r_ *= 1 - 0.26 * streak; g_ *= 1 - 0.32 * streak; b_ *= 1 - 0.42 * streak          # 水渍偏黄褐
        # 古希腊石刻的彩绘残迹：只在凹处、成片出现，褪成淡赭红 / 灰蓝
        pig = noise.noise(p * 0.7 + off * 3)
        if poly and oc > 0.22 and abs(pig) > 0.32:
            k2 = min(1.0, (oc - 0.22) * 3) * 0.55
            tint = (0.86, 0.52, 0.42) if pig > 0 else (0.52, 0.62, 0.74)
            r_ *= 1 - k2 + k2 * tint[0]; g_ *= 1 - k2 + k2 * tint[1]; b_ *= 1 - k2 + k2 * tint[2]
        r_ -= top_dirt; g_ -= top_dirt; b_ -= top_dirt * 1.2
        col.data[v.index].color = (max(0, r_), max(0, g_), max(0, b_), 1.0)
    me.color_attributes.active_color = col

def uv(ob):
    """智能展开，再统一缩放成“1 个 UV 单位 = 1 米”，各块贴图密度一致"""
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    with bpy.context.temp_override(active_object=ob, object=ob, selected_objects=[ob], edit_object=ob):
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.003)
        bpy.ops.object.mode_set(mode='OBJECT')
    me = ob.data; uvl = me.uv_layers.active.data
    a3 = sum(p.area for p in me.polygons)
    a2 = 0
    for p in me.polygons:
        pts = [uvl[i].uv for i in p.loop_indices]
        s = 0
        for i in range(len(pts)): j = (i + 1) % len(pts); s += pts[i].x * pts[j].y - pts[j].x * pts[i].y
        a2 += abs(s) / 2
    k = math.sqrt(a3 / max(a2, 1e-12))
    for l in uvl: l.uv *= k

SIZES = {'cube': (1, 1, 1), 'bar': (3, 1, 1), 'slab': (3, 0.5, 2), 'lcorner': (2, 1, 2), 'zbrick': (3, 1, 1), 'pillar': (1, 2, 1),
         'column': (1, 3, 1), 'capital': (2, 1, 2), 'corbel': (2, 1.5, 1), 'arch': (3, 1, 1), 'stair': (3, 1.5, 1), 'wedge': (2, 1, 1),
         'keystone': (1.4, 1, 1), 'dome': (2, 1, 2), 'orb': (1, 1, 1),
         # 布景件（追加在末尾，不改变前 15 块的随机种子）
         'wellrim': (8.6, 1.7, 8.6), 'laurel': (3.6, 0.2, 3.6), 'brazier': (1.2, 1.1, 1.2)}
ERODE = {'wellrim': 0.25, 'laurel': 0.0, 'brazier': 0.3, 'orb': 0.0, 'capital': 0.8, 'column': 0.8, 'dome': 0.6}

if __name__ == '__main__':
    for i, name in enumerate(SIZES):
        if ONLY and name not in ONLY: continue
        reset()
        P = build(name)
        P = [p for p in P if p is not None]
        e = ERODE.get(name, 1.0)
        ob = finish(name, P, SIZES[name], erode=e, seed=i + 3, target=30000 if name in ('capital', 'column', 'arch', 'bar', 'dome', 'corbel', 'slab') else 16000)
        vertex_colors(ob, SIZES[name], i + 11, poly=name not in ('orb', 'dome'))
        uv(ob)
        for o in bpy.data.objects: o.select_set(o == ob)
        bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + '.glb'), use_selection=True, export_format='GLB',
                                  export_vertex_color='ACTIVE', export_normals=True, export_texcoords=True, export_apply=True, export_materials='NONE')
        print('PIECE', name, len(ob.data.polygons), 'faces', [round(d / U, 2) for d in ob.dimensions])
    print('ALL_DONE')
