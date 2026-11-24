#!/usr/bin/env python3
"""《筑天》特效贴图：井口刻铭（希腊文，GFS Didot，OFL）、云团、火焰、光雾。
刻铭：R = 字（实心），G = 字的光晕（模糊），A = 1；绕石圈一圈铺两遍。
用法：python3 fx_textures.py <工程根目录>"""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
ROOT = sys.argv[1]
OUT = os.path.join(ROOT, 'Assets/_Skywright/Art/FX'); os.makedirs(OUT, exist_ok=True)
FONT = os.path.join(ROOT, 'ArtSource/Fonts/GFSDidot-Regular.ttf')

# ── 刻铭 ── 半圈一段：“向着天空 · 认识你自己 · 凡事勿过度”
TEXT = 'ΠΡΟΣ ΤΟΝ ΟΥΡΑΝΟΝ  ·  ΓΝΩΘΙ ΣΑΥΤΟΝ  ·  ΜΗΔΕΝ ΑΓΑΝ  ·  '
W, H = 4096, 128
f = ImageFont.truetype(FONT, 84)
# 字间距：把整段撑满 W
chars = list(TEXT); widths = [f.getlength(c) for c in chars]
extra = (W - sum(widths)) / len(chars)
im = Image.new('L', (W, H), 0); d = ImageDraw.Draw(im)
x = extra / 2
for c, w in zip(chars, widths):
    d.text((x, H / 2), c, font=f, fill=255, anchor='lm'); x += w + extra
core = np.asarray(im, np.float32) / 255
halo = np.asarray(im.filter(ImageFilter.GaussianBlur(10)), np.float32) / 255
halo = np.clip(halo * 2.2, 0, 1)
rgba = np.stack([core, halo, np.zeros_like(core), np.ones_like(core)], -1)
Image.fromarray((rgba * 255).astype(np.uint8)).save(os.path.join(OUT, 'runes.png'))

rng = np.random.default_rng(7)
def fbm(n, octaves=5, seed=0):
    r = np.random.default_rng(seed); acc = np.zeros((n, n), np.float32); amp = 1; tot = 0
    for o in range(octaves):
        s = 4 * 2 ** o
        g = r.random((s + 1, s + 1)).astype(np.float32)
        acc += amp * np.asarray(Image.fromarray((g * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC), np.float32) / 255
        tot += amp; amp *= 0.5
    return acc / tot

N = 256
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / (N - 1) * 2 - 1
r = np.sqrt(xx ** 2 + yy ** 2)
# ── 云团（旧的程序版，已被 cloud_extract.py 的绘画云替换；要重新跑这里会覆盖 cloud0～3，跑完再跑一次 cloud_extract.py）：软圆 × 噪声，边缘蓬松；RGB 带一点自上而下的明暗（顶亮底暗由着色器再乘颜色）
for k in range(4):
    nz = fbm(N, 5, 10 + k)
    a = np.clip(1 - r * (1.05 + 0.5 * (nz - 0.5)), 0, 1) ** 1.6
    a = np.clip(a * (0.65 + 0.7 * nz), 0, 1)
    shade = np.clip(0.75 + 0.35 * (-yy) + 0.25 * (nz - 0.5), 0, 1)
    img = np.stack([shade, shade, shade, a], -1)
    Image.fromarray((img * 255).astype(np.uint8)).save(os.path.join(OUT, f'cloud{k}.png'))
# ── 火焰：下宽上尖的泪滴形 × 竖向噪声；白芯
yy2 = (yy + 1) / 2   # 0 上 1 下
w = 0.15 + 0.5 * yy2 ** 0.8
nz = fbm(N, 5, 33)
a = np.clip(1 - np.abs(xx) / np.maximum(w, 1e-3), 0, 1) * np.clip(yy2 * 1.6, 0, 1) * np.clip((1 - yy2) * 6, 0, 1)
a = np.clip(a * (0.7 + 0.6 * nz), 0, 1) ** 1.3
core = np.clip(a * 1.6 - 0.6, 0, 1)
img = np.stack([np.ones_like(a), 0.55 + 0.45 * core, 0.2 + 0.8 * core, a], -1)
Image.fromarray((img * 255).astype(np.uint8)).save(os.path.join(OUT, 'flame.png'))
# ── 光雾：径向柔光 + 少量涡卷
nz = fbm(N, 4, 51)
a = np.clip(1 - r, 0, 1) ** 2 * (0.6 + 0.8 * nz)
img = np.stack([np.ones_like(a), np.ones_like(a), np.ones_like(a), np.clip(a, 0, 1)], -1)
Image.fromarray((img * 255).astype(np.uint8)).save(os.path.join(OUT, 'mist.png'))
# ── 光点（金色微粒 / 星芒）
a = np.clip(1 - r, 0, 1) ** 3 + 0.6 * np.clip(1 - np.abs(xx) * 12, 0, 1) * np.clip(1 - np.abs(yy), 0, 1) ** 3 + 0.6 * np.clip(1 - np.abs(yy) * 12, 0, 1) * np.clip(1 - np.abs(xx), 0, 1) ** 3
img = np.stack([np.ones_like(a), np.ones_like(a), np.ones_like(a), np.clip(a, 0, 1)], -1)
Image.fromarray((img * 255).astype(np.uint8)).save(os.path.join(OUT, 'spark.png'))
print('ok', os.listdir(OUT))
# ── 冲击波圆环（桌面上荡开的金圈）
r = np.sqrt(xx ** 2 + yy ** 2)
a = np.exp(-((r - 0.86) / 0.05) ** 2) + 0.35 * np.exp(-((r - 0.75) / 0.12) ** 2) * (r < 0.86)
img = np.stack([np.ones_like(a)] * 3 + [np.clip(a, 0, 1)], -1)
Image.fromarray((img * 255).astype(np.uint8)).save(os.path.join(OUT, 'ring.png'))
