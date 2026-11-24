#!/usr/bin/env python3
"""善咒符文贴图（R = 刻线，G = 光晕）：冻结（六瓣雪花）、扶正（铅垂）、换块（两道回旋箭头）。256²，线条按古典刻纹的粗细画。
用法：python3 glyphs.py <工程根目录>"""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
OUT = os.path.join(sys.argv[1], 'Assets/_Skywright/Art/FX'); N = 256; c = N / 2; W = 13
def save(name, im):
    core = np.asarray(im.filter(ImageFilter.GaussianBlur(1.0)), np.float32) / 255
    halo = np.clip(np.asarray(im.filter(ImageFilter.GaussianBlur(14)), np.float32) / 255 * 2.4, 0, 1)
    Image.fromarray((np.stack([core, halo, np.zeros_like(core), np.ones_like(core)], -1) * 255).astype(np.uint8)).save(os.path.join(OUT, name + '.png'))
# 冻结：六瓣雪花
im = Image.new('L', (N, N)); d = ImageDraw.Draw(im)
for k in range(6):
    a = k * math.pi / 3; ex, ey = c + 88 * math.cos(a), c + 88 * math.sin(a)
    d.line([(c, c), (ex, ey)], fill=255, width=W)
    for t, L in ((0.55, 30), (0.8, 20)):
        bx, by = c + 88 * t * math.cos(a), c + 88 * t * math.sin(a)
        for s in (1, -1):
            b = a + s * math.pi / 4; d.line([(bx, by), (bx + L * math.cos(b), by + L * math.sin(b))], fill=255, width=W - 3)
d.ellipse([c - 14, c - 14, c + 14, c + 14], outline=255, width=W - 4)
save('glyph_freeze', im)
# 扶正：铅垂（挂绳 + 横梁 + 倒三角锤）
im = Image.new('L', (N, N)); d = ImageDraw.Draw(im)
d.line([(c - 70, 48), (c + 70, 48)], fill=255, width=W); d.line([(c, 48), (c, 150)], fill=255, width=W - 4)
d.polygon([(c - 34, 150), (c + 34, 150), (c, 214)], outline=255, width=W - 2)
d.line([(c - 70, 48), (c - 70, 70)], fill=255, width=W - 4); d.line([(c + 70, 48), (c + 70, 70)], fill=255, width=W - 4)
save('glyph_straighten', im)
# 换块：两道回旋箭头
im = Image.new('L', (N, N)); d = ImageDraw.Draw(im)
R = 74
for start in (200, 20):
    d.arc([c - R, c - R, c + R, c + R], start, start + 130, fill=255, width=W)
    a = math.radians(start + 130); hx, hy = c + R * math.cos(a), c + R * math.sin(a)
    t = a + math.pi / 2
    d.polygon([(hx + 26 * math.cos(t), hy + 26 * math.sin(t)), (hx + 20 * math.cos(t - 2.3), hy + 20 * math.sin(t - 2.3)), (hx + 20 * math.cos(t + 2.3), hy + 20 * math.sin(t + 2.3))], fill=255)
save('glyph_swap', im)
print('ok')
