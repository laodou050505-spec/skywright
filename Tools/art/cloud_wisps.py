# 天花板云海用的柔边云气（11-27 用户：天上的云一块一块的不好看）：2×2 图集、每格 256 px。
#   每片都是多层噪声做的扁云气，边缘按椭圆高斯慢慢淡到 0（没有轮廓线、没有抠图灰边），
#   上沿亮、下沿略灰（像被上方的光照着）；很多片低透明度叠起来就是一整圈连续的云海，看不出单片。
import numpy as np
from PIL import Image
import sys
N, C = 2, 256
rng = np.random.default_rng(3)
G = rng.random((128, 128))
def vnoise(x, y):
    xi = np.floor(x).astype(int); yi = np.floor(y).astype(int); xf = x - xi; yf = y - yi
    u = xf * xf * (3 - 2 * xf); v = yf * yf * (3 - 2 * yf)
    a = G[yi % 128, xi % 128]; b = G[yi % 128, (xi + 1) % 128]; c = G[(yi + 1) % 128, xi % 128]; d = G[(yi + 1) % 128, (xi + 1) % 128]
    return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v
def fbm(x, y, o=5):
    s, a, f = 0, 0.5, 1
    for i in range(o): s += a * vnoise(x * f + i * 31.7, y * f + i * 17.9); a *= 0.5; f *= 2.07   # 每层错开（否则各层都以原点为中心缩放，出放射纹）
    return s
ys, xs = np.mgrid[0:C, 0:C].astype(np.float32)
X = (xs + 0.5) / C * 2 - 1; Y = (ys + 0.5) / C * 2 - 1   # Y 向下为正（图片坐标）
out = np.zeros((N * C, N * C, 4), np.float32)
shapes = [(0.92, 0.55), (0.85, 0.70), (0.95, 0.48), (0.80, 0.62)]   # 椭圆半径（横、竖）：都偏扁
for k in range(4):
    rx, ry = shapes[k]; ox, oy = k * 17.3, k * 9.1
    r2 = (X / rx) ** 2 + (Y / ry) ** 2
    env = np.exp(-r2 * 2.6)                               # 高斯包络：边缘自然淡到 0
    n = fbm(X * 2.4 + ox, Y * 3.2 + oy)                     # 大团块
    d = fbm(X * 6.5 + ox * 2, Y * 8.0 + oy, 4)              # 细碎的絮
    dens = np.clip(0.70 + (n - 0.5) * 1.4 + (d - 0.5) * 0.6, 0, 1) * env ** 0.85   # 噪声只调浓淡（不挖洞），包络管边缘
    # 光照：上方亮、下方略灰；浓的地方略暗（有体积感）
    shade = 0.86 + 0.14 * np.clip(-Y * 0.9 + 0.2, -1, 1) - 0.08 * np.clip(dens - 0.5, 0, 1)
    col = np.stack([shade, shade * 0.995, shade * 0.985], -1)
    r, c = divmod(k, N)
    out[r * C:(r + 1) * C, c * C:(c + 1) * C, :3] = col
    out[r * C:(r + 1) * C, c * C:(c + 1) * C, 3] = dens
# 边缘 2 px 强制透明（防止图集相邻格互相渗）
for i in range(N + 1):
    out[max(0, i * C - 2):i * C + 2, :, 3] = 0; out[:, max(0, i * C - 2):i * C + 2, 3] = 0
img = (np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)
Image.fromarray(img).save(sys.argv[1])
pv = np.clip(out[..., :3] * out[..., 3:4] + np.array([0.33, 0.30, 0.27]) * (1 - out[..., 3:4]), 0, 1)
Image.fromarray((pv * 255).astype(np.uint8)).save(sys.argv[2])
