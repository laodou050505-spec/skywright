# 《筑天》标题残碑：刻字深度图（系统 Python：PIL + scipy）。
#   英文版（11-26）：SKY 左上 / WRIGHT 右下错开 + 细刻线 + 标志署名行；中文版排版 = title_layout_v2：“筑”小在左上、“天”大往右下错开 3 cm、细刻线、宽字距 SKYWRIGHT 右对齐“天”；
#   深度 = 笔画内一点到笔画边缘的距离 × 坡度，封顶 DMAX → 每一笔都是标准 V 形槽（粗笔画槽底平、细笔画尖底），刻线同理；
#   碑面尺寸由字组 + 四周留边决定。输出：<out>/stele_depth.npy（毫米，float32，行 = 从上到下）、stele_meta.json、stele_depth_preview.png
# 用法：python3 stele_depth.py <输出目录>
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.join(HERE, '..', '..', 'ArtSource', 'Fonts')
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)
LANG = sys.argv[2] if len(sys.argv) > 2 else 'zh'   # 署名文字分中英：Tripo XR 出品 / Tripo XR Developers
BRAND = os.path.join(HERE, '..', '..', 'ArtSource', 'Brand')
PX = 0.1            # 排版精度：0.1 mm / 像素
GRID = 0.3          # 网格间距（mm），Blender 里按这个采样
SLOPE, DMAX = 1.15, 3.0     # V 槽坡度（深 / 横）、最深 3 mm
H_ZH, H_TIAN, H_EN = 100.0, 124.0, 22.0   # 字形高度（mm）
TRACK = 0.55        # SKYWRIGHT 字距 = 字高 × 0.55
ML, MR, MT, MB = 55.0, 80.0, 48.0, 50.0   # 碑面留边（mm）：右边多留给粗糙断面，上边在檐口线脚之下

def font(fn, size, wght):
    f = ImageFont.truetype(os.path.join(FONTS, fn), size)
    if wght:
        try: f.set_variation_by_axes([wght])   # Cinzel 是可变字体，默认 400 太细，刻出来槽浅、显弱
        except Exception: pass
    return f

def glyph(ch, fn, h_mm, wght=None):
    """把一个字按“字形实际高度 = h_mm”栅格化，返回裁到墨迹的灰度图（255 = 笔画）"""
    f0 = font(fn, 1000, wght)
    l, t, r, b = f0.getbbox(ch)
    size = int(round(1000 * h_mm / PX / (b - t)))
    f = font(fn, size, wght)
    l, t, r, b = f.getbbox(ch)
    im = Image.new('L', (r - l + 4, b - t + 4), 0)
    ImageDraw.Draw(im).text((2 - l, 2 - t), ch, font=f, fill=255)
    return im.crop(im.getbbox())

def word(text, h_mm, track_k, wght=700):
    """一行大写字母：逐个字母按字高栅格化、等字距排开（Cinzel 大写无下伸，顶对齐即基线对齐）"""
    ls = [glyph(c, 'Cinzel.ttf', h_mm, wght) for c in text]
    tr = h_mm * track_k / PX
    im = Image.new('L', (int(sum(l.width for l in ls) + tr * (len(ls) - 1)) + 2, max(l.height for l in ls)), 0); x = 0
    for l in ls: im.paste(l, (int(round(x)), 0), l); x += l.width + tr
    return im

if LANG == 'en':
    # 11-26 用户：英文版标题也得是英文。沿用中文版的错落：SKY 在左上、WRIGHT 往右下错开（同“筑”小“天”大），
    # 细刻线下一行 = TRIPO 标志 + Tripo XR Developers（占中文版 SKYWRIGHT 那一行的位置，右对齐）。字组宽和中文版相当，碑不变大。
    H1, H2 = 70.0, 30.0                                    # SKY（天）大、WRIGHT（筑）小：大小关系和中文版的字义对应
    sky, wri = word('SKY', H1, 0.12), word('WRIGHT', H2, 0.34)   # 小字拉宽字距（同中文版的 SKYWRIGHT）
    mm = lambda v: v / PX
    sx, sy = 0, 0
    wx = sky.width + mm(34) - wri.width; wy = sky.height + mm(11)   # WRIGHT 右端比 SKY 多伸出 34 mm、在 SKY 下 11 mm（右下错开）
    if wx < mm(30): sx = mm(30) - wx; wx = mm(30)
    rule_y = wy + wri.height + mm(12)
    logo = Image.open(os.path.join(BRAND, 'tripo_logo_h_800_black.png')).convert('RGBA').split()[-1]
    logo = logo.crop(logo.getbbox()); lw = mm(40.0); logo = logo.resize((int(lw), int(lw * logo.height / logo.width)), Image.LANCZOS)
    fo = ImageFont.truetype(os.path.join(FONTS, 'Outfit[wght].ttf'), 400)
    try: fo.set_variation_by_axes([600])
    except Exception: pass
    ct = Image.new('L', (6000, 900), 0); ImageDraw.Draw(ct).text((100, 200), 'Tripo XR Developers', font=fo, fill=255); ct = ct.crop(ct.getbbox())
    l_, t_, r_, b_ = fo.getbbox('T'); kk = mm(5.6) / (b_ - t_); ct = ct.resize((max(1, int(ct.width * kk)), max(1, int(ct.height * kk))), Image.LANCZOS)
    gx0 = 0; gx1 = max(sx + sky.width, wx + wri.width)
    cy = rule_y + mm(10); row_h = max(logo.height, ct.height)
    gy1 = cy + row_h
    Wpx = int(round(gx1 - gx0 + mm(ML) + mm(MR))); Hpx = int(round(gy1 + mm(MT) + mm(MB)))
    ox = mm(ML) - gx0; oy = mm(MT)
    canvas = Image.new('L', (Wpx, Hpx), 0)
    canvas.paste(sky, (int(round(ox + sx)), int(round(oy + sy))), sky)
    canvas.paste(wri, (int(round(ox + wx)), int(round(oy + wy))), wri)
    # 署名行：标志 + 一个字宽的空 + 署名，整行右对齐 WRIGHT 末端，竖向居中
    rx = ox + gx1; gap = mm(5.0)
    canvas.paste(ct, (int(round(rx - ct.width)), int(round(oy + cy + (row_h - ct.height) / 2))), ct)
    canvas.paste(logo, (int(round(rx - ct.width - gap - logo.width)), int(round(oy + cy + (row_h - logo.height) / 2))), logo)
    d = ImageDraw.Draw(canvas)
    d.rectangle([ox + sx + mm(6), oy + rule_y - mm(0.8), ox + gx1, oy + rule_y + mm(0.8)], fill=255)   # 细刻线（同中文版 1.6 mm）
    print('英文字组 %.0f × %.0f mm（SKY %.0f mm 宽，WRIGHT %.0f mm 宽）' % ((gx1 - gx0) * PX, gy1 * PX, sky.width * PX, wri.width * PX))
else:
    zh = glyph('筑', 'SourceHanSerifCN-Heavy.otf', H_ZH)
    tian = glyph('天', 'SourceHanSerifCN-Heavy.otf', H_TIAN)
    letters = [glyph(c, 'Cinzel.ttf', H_EN, 620) for c in 'SKYWRIGHT']
    # 英文字母按大写字高对齐基线：各字母裁剪后高度相同（大写无下伸），直接顶对齐
    track = H_EN * TRACK / PX
    e_w = sum(im.width for im in letters) + track * (len(letters) - 1)
    mm = lambda v: v / PX
    # 字组坐标（像素，原点 = 字组左上，y 向下）
    zx, zy = 0, 0
    tx = zh.width + mm(4); ty = mm(30)
    rule_y = ty + tian.height + mm(12)
    ex = tx + tian.width - e_w; ey = rule_y + mm(10)
    gx0 = min(zx, ex); gx1 = tx + tian.width; gy1 = ey + letters[0].height
    Wpx = int(round(gx1 - gx0 + mm(ML) + mm(MR))); Hpx = int(round(gy1 + mm(MT) + mm(MB)))
    ox = mm(ML) - gx0; oy = mm(MT)
    canvas = Image.new('L', (Wpx, Hpx), 0)
    canvas.paste(zh, (int(round(ox + zx)), int(round(oy + zy))), zh)
    canvas.paste(tian, (int(round(ox + tx)), int(round(oy + ty))), tian)
    x = ox + ex
    for im in letters:
        canvas.paste(im, (int(round(x)), int(round(oy + ey))), im); x += im.width + track
    # 署名（11-26 用户：标题左边空着，把标志和标题排在一起）：在“筑”下方、“天”左腿左边那块空白里，
    # 上面 TRIPO 标志（官方横版原样，不改形）、下面一行署名（品牌字体：英文 Outfit、中文思源黑体），一起刻成金箔槽，居中于这块空白
    pocket_x0, pocket_x1 = ox + zx, ox + tx - mm(6)
    pocket_y0, pocket_y1 = oy + zh.height + mm(8), oy + rule_y - mm(8)
    logo = Image.open(os.path.join(BRAND, 'tripo_logo_h_800_black.png')).convert('RGBA').split()[-1]
    logo = logo.crop(logo.getbbox())
    lw = mm(58.0); logo = logo.resize((int(lw), int(lw * logo.height / logo.width)), Image.LANCZOS)
    cred = 'Tripo XR 出品' if LANG == 'zh' else 'Tripo XR Developers'
    fo = ImageFont.truetype(os.path.join(FONTS, 'Outfit[wght].ttf'), 400)
    try: fo.set_variation_by_axes([600])
    except Exception: pass
    fz = ImageFont.truetype(os.path.join(FONTS, 'NotoSansSC-Bold.otf'), 400)
    def credit_img(text, cap_mm):
        # 拉丁部分用 Outfit、汉字用思源黑体，按大写字高定字号；整行裁到墨迹
        tmp = Image.new('L', (6000, 900), 0); td = ImageDraw.Draw(tmp); x = 100
        for ch in text:
            f = fz if ord(ch) > 0x2E80 else fo
            td.text((x, 200), ch, font=f, fill=255); x += f.getlength(ch)
        im = tmp.crop(tmp.getbbox())
        l, t, r, b = fo.getbbox('T'); k = mm(cap_mm) / (b - t)
        return im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.LANCZOS)
    ctext = credit_img(cred, 6.0 if LANG == 'zh' else 5.2)
    gap = mm(5.0)
    bh = logo.height + gap + ctext.height
    by = (pocket_y0 + pocket_y1) / 2 - bh / 2
    cx = (pocket_x0 + pocket_x1) / 2
    canvas.paste(logo, (int(round(cx - logo.width / 2)), int(round(by))), logo)
    canvas.paste(ctext, (int(round(cx - ctext.width / 2)), int(round(by + logo.height + gap))), ctext)
    print('署名块 %.0f × %.0f mm，空白区 %.0f × %.0f mm' % (max(logo.width, ctext.width) * PX, bh * PX, (pocket_x1 - pocket_x0) * PX, (pocket_y1 - pocket_y0) * PX))
    # 细刻线：1.6 mm 宽，左端从“筑”左下起笔、右端收于“天”字尾
    d = ImageDraw.Draw(canvas)
    d.rectangle([ox + zx + mm(6), oy + rule_y - mm(0.8), ox + tx + tian.width, oy + rule_y + mm(0.8)], fill=255)
mask = np.array(canvas) > 127
# 距离变换：笔画内每点到边缘的距离（mm）→ 深度
dist = ndimage.distance_transform_edt(mask) * PX
depth = np.minimum(dist * SLOPE, DMAX).astype(np.float32)
textd = depth.copy()                       # 只有字（金箔蒙版）
# 石面的“旧”：四边磨圆（半径沿边 2～6 mm 随机）+ 手凿低频起伏 ±0.35 mm（同 text_depth.wear）
def _sn(h, w, cell_mm, seed):
    rng = np.random.default_rng(seed); gh, gw = max(2, int(h * PX / cell_mm) + 2), max(2, int(w * PX / cell_mm) + 2)
    return np.array(Image.fromarray(rng.uniform(-1, 1, (gh, gw)).astype(np.float32)).resize((w, h), Image.BICUBIC))
hh, ww = depth.shape
ys = np.arange(hh)[:, None] * PX; xs = np.arange(ww)[None, :] * PX
d_edge = np.minimum(np.minimum(ys, hh * PX - ys), np.minimum(xs, ww * PX - xs))
rr = np.clip(6.0 * (0.62 + 0.38 * _sn(hh, ww, 35.0, 5)), 2.0, 6.0)
t = np.clip(1 - d_edge / rr, 0, 1)
depth = np.maximum(depth, rr * (1 - np.sqrt(np.clip(1 - t * t, 0, 1))) + 0.35 * (0.5 + 0.5 * _sn(hh, ww, 22.0, 12)))
# 抗锯齿：先在 0.1 mm 上算，再按网格间距平均下采样（槽口边缘不留台阶）
k = int(round(GRID / PX))
Hk, Wk = depth.shape[0] // k, depth.shape[1] // k
dg = depth[:Hk * k, :Wk * k].reshape(Hk, k, Wk, k).mean(axis=(1, 3))
np.save(os.path.join(OUT, f'stele_{LANG}_depth.npy'), dg.astype(np.float32))
np.save(os.path.join(OUT, f'stele_{LANG}_gold.npy'), (textd[:Hk * k, :Wk * k] > 0.05).reshape(Hk, k, Wk, k).mean(axis=(1, 3)).astype(np.float32))
meta = dict(W=Wk * GRID / 1000, H=Hk * GRID / 1000, grid=GRID / 1000, nx=Wk, ny=Hk, dmax=DMAX / 1000,
            text_box_mm=[ML, MT, (gx1 - gx0) * PX + ML, gy1 * PX + MT])
json.dump(meta, open(os.path.join(OUT, f'stele_{LANG}_meta.json'), 'w'), indent=1)
Image.fromarray((255 - dg / DMAX * 255).astype(np.uint8)).save(os.path.join(OUT, f'stele_{LANG}_depth_preview.png'))
print('碑面 %.3f × %.3f m，网格 %d × %d，字组 %.0f × %.0f mm' % (meta['W'], meta['H'], Wk, Hk, (gx1 - gx0) * PX, gy1 * PX))
