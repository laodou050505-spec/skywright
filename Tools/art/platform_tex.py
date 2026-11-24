#!/usr/bin/env python3
"""井内底座石台的顶面贴图：大理石 + 金箔嵌饰（十六芒太阳、金珠圈、细金线）。
产出 Art/FX/platform_albedo.png、platform_ms.png（R 金属度，A 光滑度）、platform_normal.png（切线空间）。
UV：圆盘顶面 u,v ∈ [0,1]，圆心在 (0.5, 0.5)，半径 0.5 = 石台边缘。用法：python3 platform_tex.py <工程根目录>"""
import sys, os, math
import numpy as np
from PIL import Image, ImageFilter
OUT = os.path.join(sys.argv[1], 'Assets/_Skywright/Art/FX')
N = 1024
y, x = (np.mgrid[0:N, 0:N].astype(np.float32) + 0.5) / N - 0.5
r = np.sqrt(x * x + y * y) * 2; a = np.arctan2(y, x)

def fbm(n, octaves, seed, base=4):
    rg = np.random.default_rng(seed); acc = np.zeros((n, n), np.float32); amp = 1; tot = 0
    for o in range(octaves):
        s = base * 2 ** o; g = rg.random((s + 1, s + 1)).astype(np.float32)
        acc += amp * np.asarray(Image.fromarray((g * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC), np.float32) / 255; tot += amp; amp *= 0.55
    return acc / tot
# 大理石：暖白底 + 灰色细纹脉 + 斑驳
f1 = fbm(N, 6, 3, 3); f2 = fbm(N, 5, 9, 6)
vein = np.abs(np.sin((x * 3.1 + y * 1.3) * 9 + f1 * 9.0))
vein = np.clip(1 - vein / 0.16, 0, 1) ** 2.2 * (0.35 + 0.65 * f2)
base = np.stack([0.90 - 0.05 * f2, 0.87 - 0.05 * f2, 0.81 - 0.06 * f2], -1)
alb = base * (1 - 0.16 * vein[..., None]) + np.array([0.55, 0.53, 0.52]) * 0.0
# 金箔遮罩
def smooth(d, w): return np.clip(0.5 - d / w, 0, 1)
aa = 1.5 / N * 2
m = np.zeros((N, N), np.float32)
# 十六芒太阳：长短芒交替（Vergina 太阳样式），中心圆
for k in range(16):
    ang = k * math.pi / 8; L = 0.62 if k % 2 == 0 else 0.48
    da = np.angle(np.exp(1j * (a - ang)))
    width = 0.075 * (1 - r / L)            # 三角形芒：越往外越尖
    ray = (r < L) & (np.abs(da) * np.maximum(r, 1e-3) < width * 0.55 + 0.0)
    m = np.maximum(m, ray.astype(np.float32))
m = np.maximum(m, (r < 0.12).astype(np.float32))
m *= (np.abs(r - 0.075) > 0.012)          # 中心圆里一道细线（镂空）
# 金珠圈 + 细金线
for k in range(48):
    ang = k * 2 * math.pi / 48; cx, cy = 0.5 * 0.78 * math.cos(ang), 0.5 * 0.78 * math.sin(ang)
    m = np.maximum(m, ((x - cx) ** 2 + (y - cy) ** 2 < 0.0085 ** 2).astype(np.float32))
m = np.maximum(m, (np.abs(r - 0.7) < 0.006).astype(np.float32))
m = np.maximum(m, (np.abs(r - 0.86) < 0.006).astype(np.float32))
m = np.maximum(m, (np.abs(r - 0.94) < 0.012).astype(np.float32))
m = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255
# 金色：带一点磨损（低频噪声让部分金箔变薄，露出底色）
wear = np.clip((fbm(N, 5, 21, 8) - 0.28) * 3, 0, 1)
gm = m * (0.75 + 0.25 * wear)
gold = np.stack([0.95 - 0.1 * f2, 0.74 - 0.1 * f2, 0.36 - 0.08 * f2], -1)
alb = alb * (1 - gm[..., None]) + gold * gm[..., None]
# 积灰：嵌饰边缘和外圈略暗
ao = 1 - 0.12 * np.clip((r - 0.9) / 0.1, 0, 1)
alb *= ao[..., None]
Image.fromarray((np.clip(alb, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, 'platform_albedo.png'))
smooth_ = 0.55 + 0.1 * f2 - 0.15 * vein
smooth_ = smooth_ * (1 - gm) + 0.8 * gm
ms = np.stack([gm, np.zeros_like(gm), np.zeros_like(gm), smooth_], -1)
Image.fromarray((np.clip(ms, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, 'platform_ms.png'))
# 法线：金箔嵌饰略凸 + 大理石微起伏
h = m * 1.0 + fbm(N, 6, 33, 16) * 0.15
h = np.asarray(Image.fromarray((h / h.max() * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255
gx = np.roll(h, -1, 1) - np.roll(h, 1, 1); gy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
s = 3.0
nx, ny, nz = -gx * s, gy * s, np.ones_like(h)      # 图像 y 向下，Unity 的 v 向上：y 分量取反
l = np.sqrt(nx * nx + ny * ny + nz * nz)
nrm = np.stack([nx / l, ny / l, nz / l], -1) * 0.5 + 0.5
Image.fromarray((nrm * 255).astype(np.uint8)).save(os.path.join(OUT, 'platform_normal.png'))
# 上升光带：竖向渐隐 + 横向光丝
W, H = 512, 128
u = np.arange(W, dtype=np.float32)[None, :] / W; v = np.arange(H, dtype=np.float32)[:, None] / H   # v=0 图像顶 = 光带顶
streak = 0.55 + 0.45 * (np.asarray(Image.fromarray((np.random.default_rng(5).random((1, 64)) * 255).astype(np.uint8)).resize((W, 1), Image.BICUBIC), np.float32) / 255)
alpha = (v ** 2.2) * streak
beam = np.stack([np.ones((H, W)), np.ones((H, W)), np.ones((H, W)), alpha], -1)
Image.fromarray((np.clip(beam, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, 'beam.png'))
print('ok')
# ── 可平铺的大理石（巨柱用，镜像平铺）：同样的纹脉算法，不带嵌饰
M = 1024
yy2, xx2 = (np.mgrid[0:M, 0:M].astype(np.float32) + 0.5) / M
f1 = fbm(M, 6, 5, 3); f2 = fbm(M, 5, 13, 6)
vein = np.abs(np.sin((xx2 * 2.1 + yy2 * 5.3) * 6 + f1 * 8.0)); vein = np.clip(1 - vein / 0.16, 0, 1) ** 2.2 * (0.35 + 0.65 * f2)
alb = np.stack([0.90 - 0.06 * f2, 0.87 - 0.06 * f2, 0.80 - 0.07 * f2], -1) * (1 - 0.18 * vein[..., None])
Image.fromarray((np.clip(alb, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, 'marble_tile.png'))
h = fbm(M, 6, 77, 16) * 0.4 + vein * 0.2
h = np.asarray(Image.fromarray((h / h.max() * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.0)), np.float32) / 255
gx = np.roll(h, -1, 1) - np.roll(h, 1, 1); gy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
nx, ny, nz = -gx * 2.0, gy * 2.0, np.ones_like(h); l = np.sqrt(nx * nx + ny * ny + nz * nz)
Image.fromarray(((np.stack([nx / l, ny / l, nz / l], -1) * 0.5 + 0.5) * 255).astype(np.uint8)).save(os.path.join(OUT, 'marble_tile_n.png'))
print('marble tile ok')
