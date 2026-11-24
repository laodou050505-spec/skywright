#!/usr/bin/env python3
"""把生图的“仰视天空”宽图（约 2.36:1）铺成 4096×2048 经纬度全景图（Unity 当 Cubemap 导入）。
左右镜像接成 360°（无接缝），图片底边 = 仰角 10°，顶边 = 天顶；地平线以下用底边颜色模糊延伸并渐暗。
用法：python3 sky_equirect.py <输入图> <输出 png> [底边仰角，默认 10]"""
import sys
import numpy as np
from PIL import Image, ImageFilter
src, dst = sys.argv[1], sys.argv[2]
e0 = float(sys.argv[3]) if len(sys.argv) > 3 else 10.0
W, H = 4096, 2048
im = Image.open(src).convert('RGB')
pano = Image.new('RGB', (im.width * 2, im.height)); pano.paste(im, (0, 0)); pano.paste(im.transpose(Image.FLIP_LEFT_RIGHT), (im.width, 0))
rows = int(round((90 - e0) / 180 * H))                  # 图片占的行数（天顶 → 仰角 e0）
top = np.asarray(pano.resize((W, rows), Image.LANCZOS), dtype=np.float32)
out = np.zeros((H, W, 3), np.float32); out[:rows] = top
# 仰角 e0 以下：底边几行的颜色（横向模糊）往下延伸，越往下越暗、越平
edge = np.asarray(Image.fromarray(top[-6:].astype(np.uint8)).filter(ImageFilter.GaussianBlur(40)), np.float32).mean(0)
flat = edge.mean(0)
for y in range(rows, H):
    t = (y - rows) / (H - rows)
    out[y] = (edge * (1 - min(1, t * 3)) + flat * min(1, t * 3)) * (1 - 0.6 * t)
# 接缝处（第 rows 行）上下 12 行柔化
k = 12
for y in range(rows - k, rows + k):
    a = (y - (rows - k)) / (2 * k)
    out[y] = out[y] * 0.5 + (out[rows - k - 1] * (1 - a) + out[min(H - 1, rows + k)] * a) * 0.5
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(dst)
print('ok', dst, rows)
