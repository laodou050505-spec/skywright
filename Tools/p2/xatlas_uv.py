"""用 xatlas 给三角网格分 UV 块并紧凑排布（系统 Python，xatlas 0.0.11）。blender_repair.py 在 UV_XATLAS=1 时调用。
  python3 xatlas_uv.py <输入.npz：verts (N,3) float32、faces (M,3) int32> <输出.npz：corner_uv (M,3,2) float32> [贴图边长=4096] [间距像素=4]
Blender 自带 smart_project 在体素重建后的雕像（15 万面、法线很毛）上会切出成千上万个小岛，覆盖率只有 9%～25%；
xatlas 按曲率和接缝长度合并成大块，覆盖率一般 70% 以上。输出按输入三角形顺序、每个角一个 UV。"""
import sys, time
import numpy as np
import xatlas

src, dst = sys.argv[1], sys.argv[2]
res = int(sys.argv[3]) if len(sys.argv) > 3 else 4096
pad = int(sys.argv[4]) if len(sys.argv) > 4 else 4
d = np.load(src)
verts, faces = d['verts'].astype(np.float32), d['faces'].astype(np.uint32)
t = time.time()
atlas = xatlas.Atlas()
atlas.add_mesh(verts, faces)
co = xatlas.ChartOptions(); co.max_iterations = 2
po = xatlas.PackOptions(); po.resolution = res; po.padding = pad; po.bilinear = True; po.blockAlign = True; po.bruteForce = False
atlas.generate(co, po)
vmap, idx, uvs = atlas[0]
assert len(idx) == len(faces), (len(idx), len(faces))
corner = uvs[idx].astype(np.float32)                  # (M,3,2)
# 覆盖率（UV 三角形面积和）
a = corner[:, 1] - corner[:, 0]; b = corner[:, 2] - corner[:, 0]
cov = float(np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum() / 2)
np.savez(dst, corner_uv=corner)
print('XATLAS charts %d  覆盖 %.1f%%  用时 %.0fs' % (atlas.chart_count, cov * 100, time.time() - t), flush=True)
