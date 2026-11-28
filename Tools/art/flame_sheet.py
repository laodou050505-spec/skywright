# 火盆火舌序列帧（11-27 用户：火的效果不好看）：4×4 = 16 帧、每格 128 px，一颗粒子一生播一遍：
#   一小团火苗冒出 → 拉长成火舌、边缘翻卷 → 顶端分叉断开、变细散掉。
#   RGB 自带内焰到外焰的冷暖（根部白黄、身子橙、边缘暗红），透明度 = 火的浓度；粒子颜色再按寿命整体变暗变红。
import numpy as np
from PIL import Image
import sys
N, C = 4, 128
rng = np.random.default_rng(7)

# 可平铺的值噪声 + fbm
G = rng.random((64, 64))
def vnoise(x, y):
    xi = np.floor(x).astype(int); yi = np.floor(y).astype(int); xf = x - xi; yf = y - yi
    u = xf * xf * (3 - 2 * xf); v = yf * yf * (3 - 2 * yf)
    a = G[yi % 64, xi % 64]; b = G[yi % 64, (xi + 1) % 64]; c = G[(yi + 1) % 64, xi % 64]; d = G[(yi + 1) % 64, (xi + 1) % 64]
    return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v
def fbm(x, y, o=4):
    s, a, f = 0, 0.5, 1
    for _ in range(o): s += a * vnoise(x * f, y * f); a *= 0.5; f *= 2.03
    return s

ys, xs = np.mgrid[0:C, 0:C].astype(np.float32)
X = (xs + 0.5) / C * 2 - 1          # −1～1
Y = 1 - (ys + 0.5) / C              # 0 底 → 1 顶
out = np.zeros((N * C, N * C, 4), np.float32)
for f in range(N * N):
    t = f / (N * N - 1)              # 0～1 这一颗火的一生
    seed = f * 3.7
    h = 0.55 + 0.40 * np.sin(np.pi * min(1, t * 1.25)) ** 0.7       # 火舌高度：先长高再收
    base = 0.62 * (1 - 0.45 * t)                                    # 根部宽度：越到后面越细
    lift = 0.32 * max(0, t - 0.55) / 0.45                           # 后段整体离开根部（断开往上飘）
    yy = (Y - 0.06 - lift) / max(h, 1e-3)                           # 火舌内部的高度坐标 0～1
    # 左右摆动：越往上越摆，噪声沿时间往上流
    sway = (fbm(Y * 2.2 + 3, seed + t * 2.5, 3) - 0.5) * 0.9 * np.clip(yy, 0, 1.2) ** 1.3
    xx = X - sway
    prof = base * np.clip(1 - yy, 0, 1) ** 0.9 * np.sqrt(np.clip(yy * 3.2 + 0.08, 0, 1))   # 水滴形宽度：底部圆鼓、顶尖
    # 边缘被噪声啃出翻卷的舌头
    edge = (fbm(xx * 3.0 + seed, Y * 4.5 - t * 6.0, 4) - 0.5) * 0.22 * (0.4 + yy)
    d = (prof + edge) - np.abs(xx)
    dens = np.clip(d / (0.10 + 0.10 * yy), 0, 1)
    dens *= np.clip(yy * 9 + 0.1, 0, 1) * np.clip((1.05 - yy) * 3, 0, 1)
    # 顶部分叉：火舌上 40% 有竖向的缝
    split = fbm(xx * 5.5 + seed * 2, Y * 1.6 - t * 3.0, 3)
    dens *= 1 - np.clip((split - 0.55) * 4, 0, 1) * np.clip((yy - 0.45) * 2.5, 0, 1)
    dens = np.clip(dens, 0, 1) ** 1.2
    # 冷暖：内焰（中线下部）白黄、身子橙、边缘与上端暗红
    core = np.clip(1 - np.abs(xx) / (prof * 0.7 + 1e-3), 0, 1) ** 0.7 * np.clip(1.15 - yy * 1.5, 0, 1) * np.clip(yy * 6, 0, 1)
    warm = np.clip(dens * 1.4, 0, 1)
    col = np.stack([0.75 + 0.25 * warm, 0.22 + 0.45 * warm, 0.05 + 0.08 * warm], -1)
    col = col * (1 - core[..., None]) + np.array([1.0, 0.93, 0.70]) * core[..., None]
    a = dens * (1 - 0.35 * t)
    r, c = divmod(f, N)
    tile = np.concatenate([col * a[..., None], a[..., None]], -1)   # 预乘：边缘不会出黑边
    out[r * C:(r + 1) * C, c * C:(c + 1) * C] = tile
img = (np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)
# 存成直通透明度（Unity 导入时 alphaIsTransparency）：把预乘的 RGB 除回去
a = img[..., 3:4].astype(np.float32) / 255
rgb = np.where(a > 0.004, img[..., :3] / np.maximum(a, 1e-3), 0)
Image.fromarray(np.concatenate([np.clip(rgb, 0, 255).astype(np.uint8), img[..., 3:4]], -1), 'RGBA').save(sys.argv[1])
# 预览：黑底上看
pv = (np.clip(out[..., :3], 0, 1) * 255).astype(np.uint8)
Image.fromarray(pv).save(sys.argv[1].replace('.png', '_preview.png') if len(sys.argv) < 3 else sys.argv[2])
