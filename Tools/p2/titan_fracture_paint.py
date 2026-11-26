"""《筑天》封面巨神：给断柱崩口的断面重新上色（在 Blender 里运行，作用在修复后的 repaired.glb + repaired_albedo.png 上）。
  Blender -b -P Tools/p2/titan_fracture_paint.py -- <repaired.glb> <repaired_albedo.png>
崩口断面在 Tripo 原模型上没有对应表面：烘焙取不到颜色，补黑缝时又从旁边随便拿色，近看是一块块错乱碎片（11-26 用户截图）。
做法：找出断面的面（柱轴附近、头顶以上、朝下或朝侧面），把它们在贴图里的三角形重新涂成“新鲜断开的大理石”：
  底色 = 断柱完好表面的中位色再提亮一点，叠细颗粒（晶粒感）和少量浅灰纹，三角形外扩 3 像素防接缝。"""
import bpy, sys, math
import numpy as np

a = sys.argv[sys.argv.index('--') + 1:]
glb, png = a[0], a[1]
AX, AY = 0.005, -0.004            # 柱轴（断柱一圈点拟合的圆心，见 titan_hook.py）
Z0, Z1, R = 0.245, 0.300, 0.150   # 头顶最高点约 0.2395（+4 mm 才是刻刀底）→ 0.245 以上才是断面

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
ob = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
me = ob.data; mw = ob.matrix_world; nm = mw.to_3x3()
uv = me.uv_layers.active.data
# Blender 自带 Python 没有 PIL：用 Blender 的图片接口（像素自下而上存，值 = 字节 / 255，不做色彩转换）
bimg = bpy.data.images.load(png); W, H = bimg.size
im = (np.array(bimg.pixels[:], dtype=np.float32).reshape(H, W, 4)[..., :3] * 255.0)

frac, ring = [], []
for p in me.polygons:
    c = mw @ p.center; n = (nm @ p.normal).normalized()
    r = math.hypot(c.x - AX, c.y - AY)
    if r < R and Z0 < c.z < Z1:
        if n.z < -0.3: frac.append(p)                      # 断面 = 朝下的崩口底面（朝侧面的是完好的凹槽柱身，别涂）
    elif R < r < R + 0.05 and 0.27 < c.z < 0.33:
        ring.append(p)                                     # 断柱完好表面（取底色）
print('FRACTURE faces', len(frac), 'ring faces', len(ring), flush=True)

def uvpix(p):
    return np.array([[uv[i].uv.x * W, uv[i].uv.y * H] for i in p.loop_indices])   # 像素自下而上，v 直接对应

# 底色：完好表面像素的中位色
samples = []
for p in ring[:4000]:
    q = uvpix(p).mean(0).astype(int)
    if 0 <= q[0] < W and 0 <= q[1] < H: samples.append(im[q[1], q[0]])
base = np.percentile(np.array(samples), 85, axis=0) if samples else np.array([214, 206, 194], np.float32)   # 取亮色（Tripo 贴图烘了阴影，中位色偏暗褐）
base = np.clip(base * 1.06 + 4, 0, 255)                    # 新鲜断面略亮
print('BASE', base.round(1), flush=True)

rng = np.random.default_rng(7)
grain = rng.normal(0, 1, (H // 2 + 2, W // 2 + 2)).astype(np.float32)
def paint_tri(t):
    x0, y0 = np.floor(t.min(0) - 3).astype(int); x1, y1 = np.ceil(t.max(0) + 3).astype(int)
    x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W - 1), min(y1, H - 1)
    if x1 < x0 or y1 < y0: return 0
    ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1]; P = np.stack([xs + 0.5, ys + 0.5], -1)
    (ax_, ay_), (bx, by), (cx, cy) = t
    den = (by - cy) * (ax_ - cx) + (cx - bx) * (ay_ - cy)
    if abs(den) < 1e-9: return 0
    l1 = ((by - cy) * (P[..., 0] - cx) + (cx - bx) * (P[..., 1] - cy)) / den
    l2 = ((cy - ay_) * (P[..., 0] - cx) + (ax_ - cx) * (P[..., 1] - cy)) / den
    l3 = 1 - l1 - l2
    # 外扩 3 像素：到三角形的“负重心坐标”允许一点余量（按三角形大小折算）
    span = max(t.max(0) - t.min(0)).max() if hasattr(max(t.max(0) - t.min(0)), 'max') else max(t.max(0) - t.min(0))
    tol = 3.0 / max(span, 1.0)
    m = (l1 > -tol) & (l2 > -tol) & (l3 > -tol)
    if not m.any(): return 0
    g = grain[ys[m] // 2, xs[m] // 2]
    fine = rng.normal(0, 1, m.sum()).astype(np.float32)
    col = base[None, :] * (1 + 0.018 * g[:, None] + 0.012 * fine[:, None])   # 细颗粒、弱（4 像素一格时看得出方块）
    im[ys[m], xs[m]] = np.clip(col, 0, 255)
    return int(m.sum())

n = 0
for p in frac:
    pts = uvpix(p)
    for k in range(1, len(pts) - 1):
        n += paint_tri(np.array([pts[0], pts[k], pts[k + 1]]))
out = np.concatenate([im / 255.0, np.ones((H, W, 1), np.float32)], -1)
bimg.pixels.foreach_set(out.ravel()); bimg.filepath_raw = png; bimg.file_format = 'PNG'; bimg.save()
print('PAINTED pixels', n, flush=True)
