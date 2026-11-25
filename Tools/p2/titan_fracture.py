"""《筑天》封面巨神：给柱头下的断柱补一刀不规则崩口（在 Blender 里运行，作用在 Tripo 原始 model.glb 上，之后再跑 blender_repair.py）。
  Blender -b -P Tools/p2/titan_fracture.py -- <model.glb> <输出.glb> [z_bot z_mid amp radius]
做法：
  1. 刻刀 = 以柱轴为中心的圆柱（半径 radius），底在 z_bot（头顶上方），顶面是参差的断面：z_mid ± amp，
     由两层噪声 + 沿圆周的锯齿组成（像石头崩开的茬口，不是平切）；
  2. 刻刀所有 UV 指向柱头顶面（纯大理石）的一点 → 布尔后新断面的颜色 = 大理石本色；
  3. 精确布尔差集（容洞模式，Tripo 原模型不是封闭的），材质 / UV 用刻刀的（TRANSFER）；
  4. 导出 GLB（带原 8K 贴图），交给 blender_repair.py 做体素重建 + 重烘。"""
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector, noise

argv = sys.argv[sys.argv.index('--') + 1:]
src, dst = argv[0], argv[1]
z_bot, z_mid, amp, radius = (float(x) for x in argv[2:6]) if len(argv) >= 6 else (0.252, 0.274, 0.013, 0.115)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in bpy.context.scene.objects: o.select_set(o in meshes)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1: bpy.ops.object.join()
ob = bpy.context.view_layer.objects.active
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM'); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = ob.data
co = np.array([v.co for v in me.vertices])
top = co[co[:, 2] > co[:, 2].max() - 0.01]; ax, ay = float(top[:, 0].mean()), float(top[:, 1].mean())

# 柱头顶面（朝上、最高处）一个三角形的 UV 中心 = 纯大理石取色点
uvl = me.uv_layers.active
best = None
for p in me.polygons:
    if p.normal.z > 0.97 and p.center.z > co[:, 2].max() - 0.006 and p.area > 1e-5:
        best = p; break
uv0 = sum((uvl.data[li].uv for li in best.loop_indices), Vector((0, 0))) / best.loop_total
print('PATCH uv', tuple(round(x, 4) for x in uv0), 'axis', round(ax, 3), round(ay, 3), flush=True)

# 刻刀：极坐标网格（NR 圈 × NS 段），顶面参差，底面平
NR, NS = 14, 96
def z_top(r, th):
    p = Vector((ax + r * math.cos(th), ay + r * math.sin(th), 0)) * 18.0
    jag = 0.45 * math.sin(th * 7 + 1.3) + 0.3 * math.sin(th * 13 + 0.4)            # 沿圆周的锯齿
    n = noise.noise(p) + 0.5 * noise.noise(p * 2.6) + 0.25 * noise.noise(p * 6.0)
    edge = (r / radius) ** 2                                                       # 外圈起伏更大（崩口在边上更碎）
    return z_mid + amp * (0.55 * n + 0.45 * jag * edge)
bm = bmesh.new()
center_t = bm.verts.new((ax, ay, z_top(0, 0)))
rings = []
for i in range(1, NR + 1):
    r = radius * i / NR
    rings.append([bm.verts.new((ax + r * math.cos(2 * math.pi * k / NS), ay + r * math.sin(2 * math.pi * k / NS), z_top(r, 2 * math.pi * k / NS))) for k in range(NS)])
# 刻刀底面贴着头发走：量出断柱底下每一处头发的最高点（3 mm 网格，往外扩 2 格保守一点），底面 = 头发 + 4 mm；
# 没有头发的地方降到 z_floor，把断柱原来那层底板整个削掉（11-25 第一刀底面是平的 z_bot，比底板高，留下一层薄板）
z_floor = 0.21
R0 = radius + 0.012
below = co[(co[:, 2] < z_bot - 0.0045) & (co[:, 2] > z_floor - 0.03) & (np.hypot(co[:, 0] - ax, co[:, 1] - ay) < R0)]
cell = 0.003; nb = int(2 * R0 / cell) + 2
hmap = np.full((nb, nb), -1.0)
ix = ((below[:, 0] - ax + R0) / cell).astype(int); iy = ((below[:, 1] - ay + R0) / cell).astype(int)
np.maximum.at(hmap, (ix, iy), below[:, 2])
h2 = hmap.copy()
for dx in (-2, -1, 0, 1, 2):
    for dy in (-2, -1, 0, 1, 2):
        h2 = np.maximum(h2, np.roll(np.roll(hmap, dx, 0), dy, 1))
def z_bottom(x, y, zt):
    a_, b_ = int((x - ax + R0) / cell), int((y - ay + R0) / cell)
    h = h2[a_, b_] if 0 <= a_ < nb and 0 <= b_ < nb else -1
    return min(zt - 0.006, max(z_floor, h + 0.004))
print('HAIR top', round(float(h2.max()), 4), flush=True)
center_b = bm.verts.new((ax, ay, z_bottom(ax, ay, center_t.co.z)))
brings = [[bm.verts.new((v.co.x, v.co.y, z_bottom(v.co.x, v.co.y, v.co.z))) for v in ring] for ring in rings]
for k in range(NS):
    j = (k + 1) % NS
    bm.faces.new((center_t, rings[0][k], rings[0][j]))
    bm.faces.new((center_b, brings[0][j], brings[0][k]))
    for i in range(NR - 1):
        bm.faces.new((rings[i][k], rings[i + 1][k], rings[i + 1][j], rings[i][j]))
        bm.faces.new((brings[i][k], brings[i][j], brings[i + 1][j], brings[i + 1][k]))
    bm.faces.new((rings[-1][k], brings[-1][k], brings[-1][j], rings[-1][j]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
cm = bpy.data.meshes.new('cut'); bm.to_mesh(cm); bm.free()
cut = bpy.data.objects.new('cut', cm); bpy.context.scene.collection.objects.link(cut)
cm.uv_layers.new(name=uvl.name)
for d in cm.uv_layers[0].data: d.uv = uv0
for m in me.materials: cm.materials.append(m)

mod = ob.modifiers.new('frac', 'BOOLEAN'); mod.operation = 'DIFFERENCE'; mod.object = cut; mod.solver = 'EXACT'
mod.use_hole_tolerant = True; mod.material_mode = 'TRANSFER'
for o in bpy.context.scene.objects: o.select_set(o == ob)
bpy.context.view_layer.objects.active = ob
bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.data.objects.remove(cut, do_unlink=True)
# 断柱原来有一层“底盖”插在头发里（z ≈ 0.24，半径到 0.13），布尔切不干净：切完后它是独立的扁片 → 按连通块找出来删掉
bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
seen = set(); killed = 0
for f in bm.faces:
    if f.index in seen: continue
    stack, grp = [f], []; seen.add(f.index)
    while stack:
        g = stack.pop(); grp.append(g)
        for e in g.edges:
            for nf in e.link_faces:
                if nf.index not in seen: seen.add(nf.index); stack.append(nf)
    vs = {v for g in grp for v in g.verts}
    zs = [v.co.z for v in vs]; rs = [math.hypot(v.co.x - ax, v.co.y - ay) for v in vs]
    if max(zs) - min(zs) < 0.008 and min(zs) > 0.215 and max(zs) < 0.275 and max(rs) < 0.15:
        bmesh.ops.delete(bm, geom=grp, context='FACES'); killed += len(grp)
loose = [v for v in bm.verts if not v.link_faces]
if loose: bmesh.ops.delete(bm, geom=loose, context='VERTS')
bm.to_mesh(me); bm.free()
print('PLATE removed faces', killed, flush=True)
for o in bpy.context.scene.objects: o.select_set(o == ob)
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True)
print('FRACTURE_DONE faces', len(me.polygons), flush=True)
