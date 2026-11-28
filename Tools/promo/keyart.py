#!/usr/bin/env python3
"""《筑天》海报 2560×1440：AI 主视觉（banana_pro，以定稿图标 + 游戏里破顶实拍为参考）+ 游戏里的金色字标 + TRIPO 署名。
用法：keyart.py <主视觉图> <输出.jpg>
字不让生成模型画：标题用游戏封面同一张金字标（Art/UI/wordmark_zh/en_albedo.png），署名照品牌规则（TRIPO 图标 + “Tripo XR 出品”）。
版式：左侧墙面留白处，中文字标为主、英文字标压在下面对齐，一句竖排小字靠在标题右侧；不加色条 / 卡片 / 描边。"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
src, out = sys.argv[1:3]
W, H = 2560, 1440
bg = Image.open(src).convert('RGB')
# 等比裁成 16:9 再缩放（生成图是 2752×1536，比例接近）
s = max(W / bg.width, H / bg.height); bg = bg.resize((round(bg.width * s), round(bg.height * s)), Image.LANCZOS)
bg = bg.crop(((bg.width - W) // 2, (bg.height - H) // 2, (bg.width - W) // 2 + W, (bg.height - H) // 2 + H))
img = bg.convert('RGBA')

def place(layer, x, y, shadow=0.55, blur=18, off=(10, 16)):
    a = np.asarray(layer.split()[3], dtype=np.float32) * shadow
    sh = Image.new('RGBA', layer.size, (38, 24, 14, 0)); sh.putalpha(Image.fromarray(a.astype(np.uint8)))
    img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(blur)), (x + off[0], y + off[1]))
    img.alpha_composite(layer, (x, y))

# 标题区背后的墙面轻轻压暗一点（柔和的晕，不是色块），让金字立得住
mask = Image.new('L', (W, H), 0); md = ImageDraw.Draw(mask)
md.ellipse((-260, 120, 1240, 1180), fill=95)
mask = mask.filter(ImageFilter.GaussianBlur(160))
dark = Image.new('RGBA', (W, H), (40, 28, 18, 0)); dark.putalpha(mask)
img.alpha_composite(dark)

zh = Image.open(os.path.join(ROOT, 'Assets/_Skywright/Art/UI/wordmark_zh_albedo.png')).convert('RGBA')
en = Image.open(os.path.join(ROOT, 'Assets/_Skywright/Art/UI/wordmark_en_albedo.png')).convert('RGBA')
zw = 880; zh = zh.resize((zw, round(zh.height * zw / zh.width)), Image.LANCZOS)
ew = zw - 40; en = en.resize((ew, round(en.height * ew / en.width)), Image.LANCZOS)
tx, ty = 190, 330
place(zh, tx, ty)
place(en, tx + 20, ty + zh.height + 46, shadow=0.45, blur=12, off=(6, 10))

# 竖排一句：在中文字标右侧，读起来是标题的注脚
d = ImageDraw.Draw(img)
serif = os.path.join(ROOT, 'Assets/_Skywright/Fonts/SourceHanSerifCN-Bold.otf')
ink = (246, 226, 190, 255)
f = ImageFont.truetype(serif, 40)
# 竖排从右往左读：第一句在右列，第二句在左列、往下错开一个字（像碑文落款）
x0 = tx + zw + 46
for col, (line, dy) in enumerate([('叠起古老的石块', 0), ('顶开你家的天花板', 54)]):
    x = x0 + 62 * (1 - col); yy = ty + 26 + dy
    for ch in line:
        d.text((x, yy), ch, font=f, fill=ink); yy += 54

# 署名：左下角，TRIPO 图标 + “Tripo XR 出品”（品牌规则：只有 TRIPO 一个标志，底下不垫底色）
mark = Image.open(os.path.join(ROOT, 'ArtSource/Brand/tripo_mark_147.png')).convert('RGBA')
mh = 74; mark = mark.resize((round(mark.width * mh / mark.height), mh), Image.LANCZOS)
mx, my = 190, H - 120 - mh
img.alpha_composite(mark, (mx, my))
sans = os.path.join(ROOT, 'Assets/_Skywright/Fonts/NotoSansSC-Bold.otf')
fc = ImageFont.truetype(sans, 34)
d = ImageDraw.Draw(img)
d.text((mx + mark.width + 22, my + (mh - 46) / 2), 'Tripo XR 出品', font=fc, fill=(240, 228, 210, 255))
img.convert('RGB').save(out, quality=94)
print(out)
