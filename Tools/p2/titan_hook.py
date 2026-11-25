# 《筑天》封面巨神：断柱崩口（blender_repair.py 的 POST_REMESH 钩子，作用在体素重建后的实心网格 new 上）
#   用法：POST_REMESH=Tools/p2/titan_hook.py Blender -b -P Tools/p2/blender_repair.py -- model.glb repaired.glb 60000 0.0016 4096
# 刻刀 = 以柱轴为中心、半径 RADIUS 的圆柱：
#   顶面 = 参差的崩口（Z_MID ± AMP，两层噪声 + 沿圆周的锯齿，外圈更碎）；
#   底面 = 贴着头发表面往上 4 mm（头发 = 低于 HAIR_MAX 的点），没有头发的地方降到 Z_FLOOR；
# 切掉断柱最下面几厘米和原来插在头发里的底盖，头顶和断柱之间留出一道缝（同参考图）。
import numpy as np
from mathutils import Vector, noise
Z_MID, AMP, RADIUS, HAIR_MAX, Z_FLOOR = 0.272, 0.013, 0.145, 0.2395, 0.21   # 断柱外半径实测 0.13，刻刀要比它大，否则凹槽外沿留下“冰柱”
CORE_R, CORE_Z0, CORE_Z1 = 0.118, 0.252, 0.335   # P2 的断柱是空心管：先填一根实心芯再切，断面才是实的

# 先减到 40 万面再切（260 万面上做精确布尔太慢；之后脚本还会再减到上限）
if len(new.data.polygons) > 400000:
    m = new.modifiers.new('pre', 'DECIMATE'); m.decimate_type = 'COLLAPSE'; m.ratio = 400000 / len(new.data.polygons)
    for o in bpy.context.scene.objects: o.select_set(o == new)
    bpy.context.view_layer.objects.active = new
    bpy.ops.object.modifier_apply(modifier=m.name)

co = np.array([v.co for v in new.data.vertices])
# 柱轴 = 断柱一圈点拟合的圆心（11-25：用顶板顶点均值会偏 3 cm——顶点分布不均）
t = co[co[:, 2] > co[:, 2].max() - 0.02]; cx0, cy0 = (t[:, 0].min() + t[:, 0].max()) / 2, (t[:, 1].min() + t[:, 1].max()) / 2
s_ = co[(co[:, 2] > 0.27) & (co[:, 2] < 0.31) & (np.hypot(co[:, 0] - cx0, co[:, 1] - cy0) < 0.15)]
A = np.c_[2 * s_[:, 0], 2 * s_[:, 1], np.ones(len(s_))]; ax, ay, _c = np.linalg.lstsq(A, s_[:, 0] ** 2 + s_[:, 1] ** 2, rcond=None)[0]
ax, ay = float(ax), float(ay)
# 实心芯：并进去
bmc = bmesh.new(); bmesh.ops.create_cone(bmc, cap_ends=True, segments=96, radius1=CORE_R, radius2=CORE_R, depth=CORE_Z1 - CORE_Z0)
for v in bmc.verts: v.co += Vector((ax, ay, (CORE_Z0 + CORE_Z1) / 2))
cmc = bpy.data.meshes.new('core'); bmc.to_mesh(cmc); bmc.free()
core = bpy.data.objects.new('core', cmc); bpy.context.scene.collection.objects.link(core)
mu = new.modifiers.new('core', 'BOOLEAN'); mu.operation = 'UNION'; mu.object = core; mu.solver = 'EXACT'
for o in bpy.context.scene.objects: o.select_set(o == new)
bpy.context.view_layer.objects.active = new
bpy.ops.object.modifier_apply(modifier=mu.name)
bpy.data.objects.remove(core, do_unlink=True)
co = np.array([v.co for v in new.data.vertices])
R0 = RADIUS + 0.012
below = co[(co[:, 2] < HAIR_MAX) & (co[:, 2] > Z_FLOOR - 0.03) & (np.hypot(co[:, 0] - ax, co[:, 1] - ay) < R0)]
cell = 0.003; nb = int(2 * R0 / cell) + 2
hmap = np.full((nb, nb), -1.0)
np.maximum.at(hmap, (((below[:, 0] - ax + R0) / cell).astype(int), ((below[:, 1] - ay + R0) / cell).astype(int)), below[:, 2])
h2 = hmap.copy()
for dx in (-2, -1, 0, 1, 2):
    for dy in (-2, -1, 0, 1, 2):
        h2 = np.maximum(h2, np.roll(np.roll(hmap, dx, 0), dy, 1))

def z_top(r, th):
    p = Vector((ax + r * math.cos(th), ay + r * math.sin(th), 0)) * 18.0
    jag = 0.45 * math.sin(th * 7 + 1.3) + 0.3 * math.sin(th * 13 + 0.4)
    n = noise.noise(p) + 0.5 * noise.noise(p * 2.6) + 0.25 * noise.noise(p * 6.0)
    return Z_MID + AMP * (0.55 * n + 0.45 * jag * (r / RADIUS) ** 2)

def z_bottom(x, y, zt):
    a_, b_ = int((x - ax + R0) / cell), int((y - ay + R0) / cell)
    h = h2[a_, b_] if 0 <= a_ < nb and 0 <= b_ < nb else -1
    return min(zt - 0.006, max(Z_FLOOR, h + 0.004))

NR, NS = 16, 120
bm = bmesh.new()
ct = bm.verts.new((ax, ay, z_top(0, 0)))
rings = [[bm.verts.new((ax + RADIUS * i / NR * math.cos(2 * math.pi * k / NS), ay + RADIUS * i / NR * math.sin(2 * math.pi * k / NS),
                        z_top(RADIUS * i / NR, 2 * math.pi * k / NS))) for k in range(NS)] for i in range(1, NR + 1)]
cb = bm.verts.new((ax, ay, z_bottom(ax, ay, ct.co.z)))
brings = [[bm.verts.new((v.co.x, v.co.y, z_bottom(v.co.x, v.co.y, v.co.z))) for v in ring] for ring in rings]
for k in range(NS):
    j = (k + 1) % NS
    bm.faces.new((ct, rings[0][k], rings[0][j])); bm.faces.new((cb, brings[0][j], brings[0][k]))
    for i in range(NR - 1):
        bm.faces.new((rings[i][k], rings[i + 1][k], rings[i + 1][j], rings[i][j]))
        bm.faces.new((brings[i][k], brings[i][j], brings[i + 1][j], brings[i + 1][k]))
    bm.faces.new((rings[-1][k], brings[-1][k], brings[-1][j], rings[-1][j]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
cm = bpy.data.meshes.new('cut'); bm.to_mesh(cm); bm.free()
cut = bpy.data.objects.new('cut', cm); bpy.context.scene.collection.objects.link(cut)
m = new.modifiers.new('frac', 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.object = cut; m.solver = 'EXACT'
for o in bpy.context.scene.objects: o.select_set(o == new)
bpy.context.view_layer.objects.active = new
bpy.ops.object.modifier_apply(modifier=m.name)
bpy.data.objects.remove(cut, do_unlink=True)
n_isl, n_kill = strip_islands(new, 0.2)       # 雕像应该只剩一整块：其余（切下来的渣、原来插在头发里的底盖残片）全删
print('TITAN_HOOK axis', round(ax, 3), round(ay, 3), 'hair top', round(float(h2.max()), 4), 'islands', n_isl, 'killed', n_kill, flush=True)
