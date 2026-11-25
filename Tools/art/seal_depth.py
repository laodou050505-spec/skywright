# 《筑天》封面“无尽”台阶上的铜月桂封印：浮雕高度图（系统 Python：PIL + scipy）。
#   直径 40 mm：外圈凸边 → 一圈月桂（左右两枝、叶子成对斜生、在底部系结、顶端留口）→ 中间罗马数字 XII（通关第十二层才开启）。
#   叶子 / 字的截面做成圆鼓（高度 ∝ √离边距离），不是平台阶。
#   输出 <out>/seal_depth.npy（米；0 = 最高处，越大越凹，供 heightfield_slab 用）、seal_meta.json、seal_preview.png
import json, math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.join(HERE, '..', '..', 'ArtSource', 'Fonts')
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)
PX, GRID = 0.05, 0.15        # 封印很小：排版 0.05 mm / 像素，网格 0.15 mm
D = 44.0                     # 高度图边长（mm），圆章直径 40，四周留 2
R = 20.0
n = int(round(D / PX)); c = n / 2
mm = lambda v: v / PX

def dome(mask, hmax, w):
    """圆鼓截面：高度 = hmax × √(离边距离 / w)，w 以内渐起"""
    d = ndimage.distance_transform_edt(mask) * PX
    return hmax * np.sqrt(np.clip(d / w, 0, 1))

# 外圈凸边（环宽 1.6 mm）
rim = Image.new('L', (n, n), 0); dr = ImageDraw.Draw(rim)
dr.ellipse([c - mm(R), c - mm(R), c + mm(R), c + mm(R)], fill=255)
dr.ellipse([c - mm(R - 1.6), c - mm(R - 1.6), c + mm(R - 1.6), c + mm(R - 1.6)], fill=0)
# 月桂：沿半径 14 mm 的圆弧，左右两枝各 9 对叶子，从底部（-90°）往上长到 ±55°（顶端留口）
leaves = Image.new('L', (n, n), 0)
RR, L, W = 14.0, 5.2, 1.9
def leaf(cx, cy, ang):
    pts = []
    for k in range(25):
        t = k / 24 * 2 - 1                      # 叶片沿长轴 -1..1
        w = W / 2 * (1 - t * t) ** 0.8 * (1 - 0.25 * (t + 1) / 2)
        for sgn in (1, -1) if False else (1,):
            pass
        pts.append((t * L / 2, w))
    pts += [(x, -y) for x, y in reversed(pts)]
    ca, sa = math.cos(ang), math.sin(ang)
    return [(c + mm(cx + x * ca - y * sa), c - mm(cy + x * sa + y * ca)) for x, y in pts]
ld = ImageDraw.Draw(leaves)
for side in (1, -1):
    for i in range(9):
        a = math.radians(-90 + 6 + i * 16.5) if side > 0 else math.radians(-90 - 6 - i * 16.5)
        bx, by = RR * math.cos(a), RR * math.sin(a)
        tang = a + side * math.pi / 2               # 沿枝条往上长
        for off in (0.55, -0.55):                   # 一对：外侧 / 内侧
            la = tang + off * side * 0.9
            cx, cy = bx + math.cos(la) * L * 0.45, by + math.sin(la) * L * 0.45
            ld.polygon(leaf(cx, cy, la), fill=255)
# 枝条（细弧）+ 底部系结
st = Image.new('L', (n, n), 0); sd = ImageDraw.Draw(st)
for side in (1, -1):
    a0, a1 = (-90 + 2, -90 + 6 + 8 * 16.5 + 6) if side > 0 else (-90 - 6 - 8 * 16.5 - 6, -90 - 2)
    sd.arc([c - mm(RR), c - mm(RR), c + mm(RR), c + mm(RR)], start=-a1, end=-a0, fill=255, width=int(mm(0.7)))
sd.ellipse([c - mm(1.3), c + mm(RR) - mm(1.3), c + mm(1.3), c + mm(RR) + mm(1.3)], fill=255)
# 中间 XII（Cinzel 700，字高 9 mm）
f = ImageFont.truetype(os.path.join(FONTS, 'Cinzel.ttf'), 400)
try: f.set_variation_by_axes([700])
except Exception: pass
l, t, r, b = f.getbbox('H'); f = ImageFont.truetype(os.path.join(FONTS, 'Cinzel.ttf'), int(400 * mm(9.0) / (b - t)))
try: f.set_variation_by_axes([700])
except Exception: pass
tx = Image.new('L', (n, n), 0); td = ImageDraw.Draw(tx)
bb = td.textbbox((0, 0), 'XII', font=f)
td.text((c - (bb[0] + bb[2]) / 2, c - (bb[1] + bb[3]) / 2), 'XII', font=f, fill=255)

h = np.zeros((n, n))
h = np.maximum(h, dome(np.array(rim) > 127, 1.3, 0.6))
h = np.maximum(h, dome(np.array(leaves) > 127, 1.25, 0.8))
h = np.maximum(h, dome(np.array(st) > 127, 0.7, 0.3))
h = np.maximum(h, dome(np.array(tx) > 127, 1.0, 0.5))
HMAX = 1.3
depth = (HMAX - h) / 1000.0                         # 0 = 最高处；背景凹下 1.3 mm
k = int(round(GRID / PX)); m_ = n // k
dg = depth[:m_ * k, :m_ * k].reshape(m_, k, m_, k).mean(axis=(1, 3))
np.save(os.path.join(OUT, 'seal_depth.npy'), dg.astype(np.float32))
json.dump(dict(W=m_ * GRID / 1000, H=m_ * GRID / 1000, grid=GRID / 1000, nx=m_, ny=m_, R=R / 1000, relief=HMAX / 1000),
          open(os.path.join(OUT, 'seal_meta.json'), 'w'), indent=1)
Image.fromarray((h / HMAX * 255).astype(np.uint8)).resize((600, 600)).save(os.path.join(OUT, 'seal_preview.png'))
print('封印高度图 %d × %d（%.2f mm 网格）' % (m_, m_, GRID))
