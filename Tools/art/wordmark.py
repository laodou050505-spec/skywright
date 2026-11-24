#!/usr/bin/env python3
"""《筑天》标题字标（规范第 8 条：中英各设计一个字标，不直接用现成字体打字了事）。
中文“筑天”：思源宋体 Heavy；“天”的第一横换成古希腊神庙的三角山花（“天”就是一座神殿）。
英文“SKYWRIGHT”：Cinzel 宽字距；“I”换成一根爱奥尼克柱（涡卷柱头 + 凹槽柱身 + 柱础）。
产出（Assets/_Skywright/Art/UI/）：wordmark_<zh|en>_mask.png（字形，白 = 字）、_albedo.png（金箔：渐变 + 细颗粒 + 磨损）、_normal.png（浮雕斜面）。
用法：python3 wordmark.py <工程根目录>"""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
ROOT = sys.argv[1]; F = os.path.join(ROOT, 'ArtSource/Fonts'); OUT = os.path.join(ROOT, 'Assets/_Skywright/Art/UI'); os.makedirs(OUT, exist_ok=True)

def glyph(ch, font, size):
    f = ImageFont.truetype(font, size); bb = f.getbbox(ch)
    im = Image.new('L', (bb[2] - bb[0] + 40, bb[3] - bb[1] + 40)); ImageDraw.Draw(im).text((20 - bb[0], 20 - bb[1]), ch, font=f, fill=255)
    return np.asarray(im, np.float32) / 255

def pediment(w, h, t):
    """三角山花：外轮廓三角 + 底梁 + 里面一道细线（门楣）"""
    im = Image.new('L', (w, h)); d = ImageDraw.Draw(im)
    apex = (w / 2, 0); L = (0, h - t); R = (w, h - t)
    d.polygon([apex, R, L], fill=255)
    # 鼓室（山花里面的三角）镂空：内三角和外三角平行，斜边框粗约 0.8 t
    k = 1.25 * t; slope = math.atan2(h - t, w / 2)
    off_x = k / math.sin(slope); off_y = k / math.cos(slope)
    d.polygon([(w / 2, off_y), (w - off_x - k * 0.6, h - t - k * 0.55), (off_x + k * 0.6, h - t - k * 0.55)], fill=0)
    d.rectangle([0, h - t * 1.25, w, h], fill=255)                                                             # 檐口横梁
    r0 = (h - t) * 0.22; cx0, cy0 = w / 2, (h - t) * 0.62                                                       # 鼓室中间一枚圆形饰（盾徽）
    d.ellipse([cx0 - r0, cy0 - r0, cx0 + r0, cy0 + r0], fill=255); d.ellipse([cx0 - r0 * 0.5, cy0 - r0 * 0.5, cx0 + r0 * 0.5, cy0 + r0 * 0.5], fill=0)
    return np.asarray(im, np.float32) / 255

def tian_temple(size):
    g = glyph('天', os.path.join(F, 'SourceHanSerifCN-Heavy.otf'), size)
    rows = (g > 0.5).sum(1); r = np.nonzero(rows)[0]
    # 第一横 = 从上往下第一段“比全字宽 60% 还宽”的行（宋体的横画右端有三角形笔锋，第一横还和下面的撇连着，不能按空行切）
    wide = rows > 0.6 * rows.max()
    a0 = int(np.argmax(wide)); a1 = a0
    while a1 < len(rows) and wide[a1]: a1 += 1
    cols = np.nonzero((g[a0:a1] > 0.5).sum(0))[0]; x0, x1 = cols[0], cols[-1]
    out = g.copy(); out[: a1 + 1, :] = 0          # 第一横和它上面的笔锋都去掉（撇在横画以上的那一小截也一起去掉，被山花盖住）
    top, end = a0, a1
    t = end - top
    pw = int((x1 - x0) * 1.12); ph = int(pw * 0.26)
    ped = pediment(pw, ph, t)
    pad = ph + 10
    big = np.zeros((g.shape[0] + pad, g.shape[1] + 40), np.float32); big[pad:, 20:20 + g.shape[1]] = out
    cx = 20 + (x0 + x1) // 2; px = cx - pw // 2; py = pad + end - ph
    big[py:py + ph, px:px + pw] = np.maximum(big[py:py + ph, px:px + pw], ped)
    return big

def ionic_column(h, w):
    im = Image.new('L', (int(w * 2.2), h)); d = ImageDraw.Draw(im); W = im.width; c = W / 2
    cap_h = h * 0.16; base_h = h * 0.08
    shaft = (c - w / 2, cap_h, c + w / 2, h - base_h)
    d.rectangle(shaft, fill=255)
    for k in range(1, 4):   # 凹槽
        x = c - w / 2 + w * k / 4; d.line([(x, cap_h + 6), (x, h - base_h - 6)], fill=0, width=max(2, int(w * 0.07)))
    d.rectangle([c - W * 0.46, cap_h * 0.18, c + W * 0.46, cap_h * 0.46], fill=255)     # 顶板
    for s in (-1, 1):                                                                       # 涡卷
        cx = c + s * W * 0.33; cy = cap_h * 0.62; R = cap_h * 0.38
        d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=255); d.ellipse([cx - R * 0.55, cy - R * 0.55, cx + R * 0.55, cy + R * 0.55], fill=0)
        d.ellipse([cx - R * 0.22, cy - R * 0.22, cx + R * 0.22, cy + R * 0.22], fill=255)
    d.rectangle([c - w * 0.62, cap_h * 0.6, c + w * 0.62, cap_h * 1.02], fill=255)        # 柱颈
    d.rectangle([c - w * 0.8, h - base_h, c + w * 0.8, h - base_h * 0.45], fill=255)      # 柱础
    d.rectangle([c - w * 0.95, h - base_h * 0.45, c + w * 0.95, h], fill=255)
    return np.asarray(im, np.float32) / 255

def compose(parts, gap):
    H = max(p.shape[0] for p in parts); W = sum(p.shape[1] for p in parts) + gap * (len(parts) - 1)
    out = np.zeros((H, W), np.float32); x = 0
    for p in parts: out[H - p.shape[0]:, x:x + p.shape[1]] = p; x += p.shape[1] + gap
    return out

def trim(m, pad=60):
    ys, xs = np.nonzero(m > 0.05); m = m[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    o = np.zeros((m.shape[0] + 2 * pad, m.shape[1] + 2 * pad), np.float32); o[pad:-pad, pad:-pad] = m; return o

def finish(mask, name):
    mask = np.clip(mask, 0, 1)
    img = Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    m = np.asarray(img, np.float32) / 255
    # 浮雕高度：离边缘越远越高（斜面），再加细颗粒
    dist = np.asarray(img.filter(ImageFilter.GaussianBlur(7)), np.float32) / 255
    rng = np.random.default_rng(3); grain = np.asarray(Image.fromarray((rng.random(m.shape) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7)), np.float32) / 255
    h = dist * m + grain * 0.04 * m
    gx = np.roll(h, -1, 1) - np.roll(h, 1, 1); gy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
    nx, ny, nz = -gx * 6, gy * 6, np.ones_like(h); l = np.sqrt(nx * nx + ny * ny + nz * nz)
    nrm = np.stack([nx / l, ny / l, nz / l], -1) * 0.5 + 0.5
    Image.fromarray((nrm * 255).astype(np.uint8)).save(os.path.join(OUT, f'wordmark_{name}_normal.png'))
    # 金箔：上亮下暗的渐变 + 磨损（低频噪声让个别地方金箔薄、露出暗金）
    yy = np.linspace(0, 1, m.shape[0])[:, None] * np.ones_like(m)
    wear = np.asarray(Image.fromarray((rng.random((m.shape[0] // 24 + 1, m.shape[1] // 24 + 1)) * 255).astype(np.uint8)).resize(m.shape[::-1], Image.BICUBIC), np.float32) / 255
    base = np.stack([0.98 - 0.12 * yy, 0.80 - 0.16 * yy, 0.42 - 0.14 * yy], -1)
    base *= (0.82 + 0.18 * wear)[..., None] * (0.94 + 0.06 * grain)[..., None]
    rgba = np.dstack([np.clip(base, 0, 1), m])
    Image.fromarray((rgba * 255).astype(np.uint8)).save(os.path.join(OUT, f'wordmark_{name}_albedo.png'))
    Image.fromarray((m * 255).astype(np.uint8)).save(os.path.join(OUT, f'wordmark_{name}_mask.png'))
    print(name, m.shape)

# 中文
zhu = glyph('筑', os.path.join(F, 'SourceHanSerifCN-Heavy.otf'), 420)
tian = tian_temple(420)
finish(trim(compose([zhu, tian], 8)), 'zh')
# 英文：SKYWR + 柱 + GHT
cz = os.path.join(F, 'Cinzel.ttf')
letters = [glyph(ch, cz, 300) for ch in 'SKYWR'] + [None] + [glyph(ch, cz, 300) for ch in 'GHT']
capH = letters[0].shape[0] - 40
letters[5] = ionic_column(capH + 40, int(capH * 0.16))
finish(trim(compose(letters, 46)), 'en')
