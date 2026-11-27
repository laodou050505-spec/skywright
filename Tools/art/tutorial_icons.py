#!/usr/bin/env python3
"""第 1 关教学碑上的手势图示（11-27 用户：玩中学要把玩法和手势讲清楚）。
  原图：banana_pro 生成的白底黑线手势图（ArtSource/TutorialIcons/<名>/01_generated_image_url.png）
  → 黑线变成白色蒙版、透明底、按墨迹裁边居中、留 8% 边 → Assets/_Skywright/Art/UI/tut_<名>.png（512²）。
  Unity 里贴成碑面上的金箔线刻（UIKit 的金色材质 + 蒙版透明度）。
用法：python3 tutorial_icons.py <工程根目录>"""
import os, sys
import numpy as np
from PIL import Image, ImageFilter

PROJ = sys.argv[1]
SRC = os.path.join(PROJ, 'ArtSource', 'TutorialIcons'); OUT = os.path.join(PROJ, 'Assets', '_Skywright', 'Art', 'UI')
os.makedirs(OUT, exist_ok=True)
S = 512
for name in sorted(os.listdir(SRC)):
    p = os.path.join(SRC, name, '01_generated_image_url.png')
    if not os.path.exists(p) or name == 'pinch': continue        # pinch 第一版捏着的是石块中间、不像捏合，用 pinch2
    g = np.asarray(Image.open(p).convert('L'), np.float32) / 255.0
    ink = np.clip((0.82 - g) / 0.5, 0, 1)                         # 黑线 → 1，白底 → 0，边缘柔和
    ys, xs = np.where(ink > 0.15)
    y0, y1, x0, x1 = ys.min(), ys.max(), xs.min(), xs.max()
    side = int(max(y1 - y0, x1 - x0) * 1.16)
    cy, cx = (y0 + y1) // 2, (x0 + x1) // 2
    canvas = np.zeros((side, side), np.float32)
    sy0, sx0 = cy - side // 2, cx - side // 2
    for yy in range(side):
        src_y = sy0 + yy
        if 0 <= src_y < ink.shape[0]:
            a, b = max(0, sx0), min(ink.shape[1], sx0 + side)
            canvas[yy, a - sx0:b - sx0] = ink[src_y, a:b]
    m = Image.fromarray((canvas * 255).astype(np.uint8)).resize((S, S), Image.LANCZOS).filter(ImageFilter.GaussianBlur(0.6))
    a = np.asarray(m, np.uint8)
    rgba = np.dstack([np.full_like(a, 255)] * 3 + [a])
    out = os.path.join(OUT, f'tut_{name}.png'); Image.fromarray(rgba, 'RGBA').save(out)
    print('图示', name, '→', out, '墨迹', x1 - x0, '×', y1 - y0)
