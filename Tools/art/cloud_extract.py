#!/usr/bin/env python3
"""把生图的 2×2 黑底云团切成 4 张透明贴图（Art/FX/cloud0～3.png，512²）。
透明度按亮度算（黑底 = 透明），颜色反预乘回来，边缘柔和。用法：python3 cloud_extract.py <原图> <工程根目录>"""
import sys, os
import numpy as np
from PIL import Image, ImageFilter
src, root = sys.argv[1], sys.argv[2]
OUT = os.path.join(root, 'Assets/_Skywright/Art/FX')
im = np.asarray(Image.open(src).convert('RGB'), np.float32) / 255
H, W = im.shape[:2]
for k in range(4):
    y0, x0 = (k // 2) * H // 2, (k % 2) * W // 2
    q = im[y0:y0 + H // 2, x0:x0 + W // 2]
    lum = q.max(-1)
    a = np.clip((lum - 0.05) / 0.45, 0, 1) ** 0.9
    a = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)), np.float32) / 255
    rgb = np.clip(q / np.maximum(a[..., None], 0.05), 0, 1)
    # 外圈 4% 强制透明（防止切块边缘有残留）
    h, w = a.shape; yy, xx = np.mgrid[0:h, 0:w]
    edge = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx)) / (0.04 * h)
    a *= np.clip(edge, 0, 1)
    out = np.dstack([rgb, a])
    Image.fromarray((out * 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, f'cloud{k}.png'))
print('ok')
# 2×2 图集（粒子用贴图动画的随机起始帧挑一朵）
at = Image.new('RGBA', (1024, 1024))
for k in range(4): at.paste(Image.open(os.path.join(OUT, f'cloud{k}.png')), ((k % 2) * 512, (1 - k // 2) * 512))
at.save(os.path.join(OUT, 'cloud_atlas.png'))
print('atlas ok')
