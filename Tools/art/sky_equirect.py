#!/usr/bin/env python3
"""把生图的“仰视天空”宽图（约 2.36:1）铺成 4096×2048 经纬度全景图（Unity 当 Cubemap 导入）。
左右镜像接成 360°（无接缝），图片底边 = 仰角 10°，顶边 = 天顶；地平线以下用底边颜色模糊延伸并渐暗。
天顶：宽图的顶边不是天顶，硬拉到天顶会挤出放射条纹。所以另给一张“正对头顶仰拍”的方图（中心 = 天顶，
内切圆边缘 = 离天顶 CAP_DEG°），仰角 90-CAP_DEG+12 以上全用它，往下 12° 内和全景柔和过渡。
用法：python3 sky_equirect.py <输入图> <输出 png> [底边仰角，默认 10] [天顶图] [天顶图有效圆半径，默认 0.5]"""
import sys
import numpy as np
from PIL import Image, ImageFilter
src, dst = sys.argv[1], sys.argv[2]
e0 = float(sys.argv[3]) if len(sys.argv) > 3 else 10.0
cap = sys.argv[4] if len(sys.argv) > 4 else None
CAP_R = float(sys.argv[5]) if len(sys.argv) > 5 else 0.5   # 天顶图有效圆的半径（图是圆形带白角时调小）
CAP_DEG = 50.0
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
if cap:
    ci = np.asarray(Image.open(cap).convert('RGB'), np.float32)
    ch, cw = ci.shape[:2]
    ys = np.arange(H, dtype=np.float32)[:, None]; xs = np.arange(W, dtype=np.float32)[None, :]
    elev = 90 - (ys + 0.5) / H * 180                      # 每行的仰角
    az = (xs + 0.5) / W * 2 * np.pi                         # 方位角
    rr = (90 - elev) / CAP_DEG * CAP_R                      # 天顶图里离中心的距离（CAP_R = 有效圆边）
    u = 0.5 + rr * np.cos(az); v = 0.5 + rr * np.sin(az)
    ui = np.clip(u * (cw - 1), 0, cw - 1); vi = np.clip(v * (ch - 1), 0, ch - 1)
    # 双线性采样
    x0 = np.floor(ui).astype(int); y0 = np.floor(vi).astype(int); x1 = np.minimum(x0 + 1, cw - 1); y1 = np.minimum(y0 + 1, ch - 1)
    fx = (ui - x0)[..., None]; fy = (vi - y0)[..., None]
    capc = (ci[y0, x0] * (1 - fx) * (1 - fy) + ci[y0, x1] * fx * (1 - fy) + ci[y1, x0] * (1 - fx) * fy + ci[y1, x1] * fx * fy)
    lo = 90 - CAP_DEG; w = np.clip((elev - lo) / 12.0, 0, 1)[..., None]   # 仰角 lo 以下全景，lo+12 以上全用天顶图
    w = w * w * (3 - 2 * w)
    out = out * (1 - w) + capc * w
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(dst)
print('ok', dst, rows)
