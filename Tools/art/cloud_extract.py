#!/usr/bin/env python3
"""把生图的 2×2 黑底云团切成透明贴图，拼成图集。
用法：python3 cloud_extract.py <工程根目录> <输出名> <原图1> [原图2 …]
  每张原图切 4 朵（左上、右上、左下、右下），按顺序排进 4 列的图集（每格 512²）：
  图集第 i 格（从左上起按行）= 粒子贴图动画的第 i 帧。
  透明度按亮度算（黑底 = 透明），颜色反预乘回来；外圈 4% 强制透明。
现在的图集：
  cloud_atlas（4×4）：0～3 积云、4～7 卷云 / 流云、8～11 塔状积云、12～15 小团云
  dust_atlas（2×2）：灰泥 / 石粉烟尘
"""
import sys, os
import numpy as np
from PIL import Image, ImageFilter
root, name, srcs = sys.argv[1], sys.argv[2], sys.argv[3:]
OUT = os.path.join(root, 'Assets/_Skywright/Art/FX')
tiles = []
for src in srcs:
    im = np.asarray(Image.open(src).convert('RGB'), np.float32) / 255
    H, W = im.shape[:2]
    for k in range(4):
        y0, x0 = (k // 2) * H // 2, (k % 2) * W // 2
        q = im[y0:y0 + H // 2, x0:x0 + W // 2]
        lum = q.max(-1)
        a = np.clip((lum - 0.05) / 0.45, 0, 1) ** 0.9
        a = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)), np.float32) / 255
        rgb = np.clip(q / np.maximum(a[..., None], 0.05), 0, 1)
        h, w = a.shape; yy, xx = np.mgrid[0:h, 0:w]
        edge = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx)) / (float(os.environ.get("EDGE", "0.04")) * h)   # 外圈渐隐宽度（素材碰边时调大）
        a *= np.clip(edge, 0, 1)
        tiles.append(Image.fromarray((np.dstack([rgb, a]) * 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS))
cols = 4 if len(tiles) > 4 else 2
rows = (len(tiles) + cols - 1) // cols
at = Image.new('RGBA', (cols * 512, rows * 512))
for i, t in enumerate(tiles): at.paste(t, ((i % cols) * 512, (i // cols) * 512))
at.save(os.path.join(OUT, name + '.png'))
if name == 'cloud_atlas':
    for k in range(4): tiles[k].save(os.path.join(OUT, f'cloud{k}.png'))
print('ok', name, len(tiles), 'tiles', at.size)
