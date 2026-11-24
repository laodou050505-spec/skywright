#!/usr/bin/env python3
"""界面小图标：铜脚印（站立提醒，左右各一只，古希腊凉鞋底的轮廓）、无字地球（切换语言）。白 = 图形，透明底。
用法：python3 ui_icons.py <工程根目录>"""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
OUT = os.path.join(sys.argv[1], 'Assets/_Skywright/Art/UI'); os.makedirs(OUT, exist_ok=True)
S = 512
def save(im, name):
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255
    Image.fromarray((np.dstack([np.ones_like(a), np.ones_like(a), np.ones_like(a), a]) * 255).astype(np.uint8)).save(os.path.join(OUT, name + '.png'))
# 脚印：鞋底轮廓（前宽后窄的长圆）+ 五个脚趾 + 凉鞋绑带两道（镂空）
im = Image.new('L', (S, S)); d = ImageDraw.Draw(im)
d.ellipse([170, 150, 340, 330], fill=255)            # 前掌
d.ellipse([195, 300, 315, 470], fill=255)            # 后跟
d.polygon([(180, 260), (330, 260), (310, 400), (200, 400)], fill=255)
for k, (x, y, r) in enumerate([(205, 120, 30), (245, 100, 27), (282, 102, 24), (314, 116, 21), (338, 140, 18)]):
    d.ellipse([x - r, y - r, x + r, y + r], fill=255)
d.line([(175, 250), (335, 230)], fill=0, width=12); d.line([(195, 360), (315, 350)], fill=0, width=12)
save(im, 'footprint')
# 地球：外圈 + 两道纬线 + 一道经线椭圆 + 赤道（线条，不带字）
im = Image.new('L', (S, S)); d = ImageDraw.Draw(im); c = S / 2; R = 200; W = 26
d.ellipse([c - R, c - R, c + R, c + R], outline=255, width=W)
d.ellipse([c - R * 0.45, c - R, c + R * 0.45, c + R], outline=255, width=W - 4)
d.line([(c, c - R), (c, c + R)], fill=255, width=W - 4)
d.line([(c - R, c), (c + R, c)], fill=255, width=W - 4)
for yy in (-0.55, 0.55):
    half = R * math.sqrt(1 - yy * yy)
    d.line([(c - half, c + yy * R), (c + half, c + yy * R)], fill=255, width=W - 8)
save(im, 'globe')
print('ok')
