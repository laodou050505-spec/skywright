# 《筑天》封面菜单刻字深度图（系统 Python：PIL + scipy）：一行字居中刻在给定大小的石面上。
#   深度 = 笔画内一点到笔画边缘的距离 × 坡度，封顶 DMAX → 标准 V 形槽（同 stele_depth.py）。
#   输出：<out>/<名>_depth.npy（米，float32，行 = 从上到下）、<名>_meta.json、<名>_preview.png
# 用法：python3 text_depth.py <输出目录> [名,逗号分隔]
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.join(HERE, '..', '..', 'ArtSource', 'Fonts')
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)
ONLY = set(sys.argv[2].split(',')) if len(sys.argv) > 2 and sys.argv[2] else None
PX, GRID = 0.1, 0.3          # 排版 0.1 mm / 像素；网格 0.3 mm
ZH, EN = 'SourceHanSerifCN-Heavy.otf', 'Cinzel.ttf'

# 名称: (文字, 字体, 字形高 mm, 字重, 字距（× 字高）, 石面宽 mm, 石面高 mm, 槽深上限 mm, 字组水平偏移 mm)
ITEMS = {
    'step_start_zh':    ('启程', ZH, 36, None, 0.10, 340, 68, 2.6, 0),
    'step_endless_zh':  ('无尽', ZH, 34, None, 0.10, 300, 66, 2.6, -18),   # 右侧留位置给铜月桂封印
    'step_settings_zh': ('设置', ZH, 32, None, 0.10, 262, 64, 2.6, 0),
    'quit_zh':          ('退出', ZH, 26, None, 0.08, 150, 78, 2.2, 0),   # 面比字大一圈：四角能断得狠，像碎下来的一块
    'step_start_en':    ('START', EN, 24, 700, 0.30, 340, 68, 2.2, 0),
    'step_endless_en':  ('ENDLESS', EN, 22, 700, 0.26, 300, 66, 2.2, -18),
    'step_settings_en': ('SETTINGS', EN, 21, 700, 0.24, 262, 64, 2.2, 0),
    'quit_en':          ('QUIT', EN, 18, 700, 0.24, 150, 78, 2.0, 0),
    # ── 11-26 界面石件（字号 / 石面：台阶类由 cover_layout.json 覆盖）──
    'ui_resume_zh': ('继续', ZH, 33, None, 0.10, 0, 0, 2.6, 0),      'ui_resume_en': ('RESUME', EN, 19.5, 700, 0.2, 0, 0, 2.2, 0),
    'ui_retry_zh': ('重来', ZH, 33, None, 0.10, 0, 0, 2.6, 0),       'ui_retry_en': ('RETRY', EN, 19.5, 700, 0.2, 0, 0, 2.2, 0),
    'ui_leave_zh': ('离开', ZH, 33, None, 0.10, 0, 0, 2.6, 0),       'ui_leave_en': ('LEAVE', EN, 19.5, 700, 0.2, 0, 0, 2.2, 0),
    'ui_next_zh': ('下一关', ZH, 33, None, 0.10, 0, 0, 2.6, 0),      'ui_next_en': ('NEXT', EN, 19.5, 700, 0.2, 0, 0, 2.2, 0),
    'ui_endless2_zh': ('无尽', ZH, 33, None, 0.10, 0, 0, 2.6, 0),    'ui_endless2_en': ('ENDLESS', EN, 19.5, 700, 0.2, 0, 0, 2.2, 0),
    'ui_back_step_zh': ('返回', ZH, 33, None, 0.10, 0, 0, 2.6, 0),   'ui_back_step_en': ('BACK', EN, 19.5, 700, 0.2, 0, 0, 2.2, 0),
    'ui_row_music_zh': ('音乐', ZH, 27, None, 0.10, 0, 0, 2.4, 0),   'ui_row_music_en': ('MUSIC', EN, 15.5, 700, 0.2, 0, 0, 2.0, 0),
    'ui_row_sound_zh': ('音效', ZH, 27, None, 0.10, 0, 0, 2.4, 0),   'ui_row_sound_en': ('SOUND', EN, 15.5, 700, 0.2, 0, 0, 2.0, 0),
    'ui_row_ceiling_zh': ('天花板', ZH, 27, None, 0.08, 0, 0, 2.4, 0), 'ui_row_ceiling_en': ('CEILING', EN, 15.5, 700, 0.2, 0, 0, 2.0, 0),
    'ui_row_lang_zh': ('语言', ZH, 27, None, 0.10, 0, 0, 2.4, 0),    'ui_row_lang_en': ('LANGUAGE', EN, 15.5, 700, 0.16, 0, 0, 2.0, 0),
    # 碎石 / 残碑（四角断，同“退出”）
    'ui_back_zh': ('返回', ZH, 26, None, 0.08, 150, 78, 2.2, 0),     'ui_back_en': ('BACK', EN, 18, 700, 0.24, 150, 78, 2.0, 0),
    'ui_pause_zh': ('暂停', ZH, 24, None, 0.08, 136, 70, 2.2, 0),    'ui_pause_en': ('PAUSE', EN, 16, 700, 0.24, 136, 70, 2.0, 0),
    'ui_title_settings_zh': ('设置', ZH, 38, None, 0.18, 240, 86, 2.8, 0), 'ui_title_settings_en': ('SETTINGS', EN, 21, 700, 0.26, 240, 86, 2.4, 0),
    'ui_title_paused_zh': ('暂停', ZH, 38, None, 0.18, 240, 86, 2.8, 0),   'ui_title_paused_en': ('PAUSED', EN, 21, 700, 0.26, 240, 86, 2.4, 0),
    'ui_title_won_zh': ('天穹已开', ZH, 40, None, 0.14, 360, 92, 2.8, 0),  'ui_title_won_en': ('THE SKY IS OPEN', EN, 17.5, 700, 0.2, 360, 92, 2.4, 0),
    'ui_title_lost_zh': ('塔倒了', ZH, 40, None, 0.14, 340, 92, 2.8, 0),   'ui_title_lost_en': ('THE TOWER FELL', EN, 17.5, 700, 0.2, 340, 92, 2.4, 0),
    'ui_title_heroes_zh': ('英灵碑', ZH, 40, None, 0.18, 340, 92, 2.8, 0), 'ui_title_heroes_en': ('HALL OF HEROES', EN, 17.5, 700, 0.2, 340, 92, 2.4, 0),
    # 单语小石子：语言选项（各用自己的文字）、加减
    'ui_lang_zh_zh': ('中文', ZH, 22, None, 0.10, 104, 54, 2.2, 0),
    'ui_lang_en_zh': ('ENGLISH', EN, 13.5, 700, 0.2, 140, 54, 1.8, 0),
    'ui_minus_zh': ('－', ZH, 22, None, 0, 50, 50, 2.2, 0),
    'ui_plus_zh': ('＋', ZH, 22, None, 0, 50, 50, 2.2, 0),
    # 空白碑（英灵碑名次用刻字着色器写在上面）
    'ui_tablet_zh': ('', ZH, 20, None, 0, 230, 190, 2.0, 0),
    # ── 11-26 晚：选关页 / 站立提醒页（用户：选关面板太丑、要有设计感高级感）──
    'ui_title_select_zh': ('选一层', ZH, 38, None, 0.16, 330, 86, 2.8, 0), 'ui_title_select_en': ('CHOOSE A TIER', EN, 17.5, 700, 0.2, 330, 86, 2.4, 0),
    'ui_title_stand_zh': ('请站着玩', ZH, 40, None, 0.14, 350, 92, 2.8, 0), 'ui_title_stand_en': ('PLEASE STAND', EN, 19, 700, 0.2, 350, 92, 2.4, 0),
    'ui_ready_zh': ('站好了', ZH, 33, None, 0.10, 0, 0, 2.6, 0),     'ui_ready_en': ('READY', EN, 19.5, 700, 0.2, 0, 0, 2.2, 0),
    'ui_title_ending_zh': ('天穹已筑成', ZH, 40, None, 0.14, 380, 96, 2.8, 0), 'ui_title_ending_en': ('THE SKY IS BUILT', EN, 18, 700, 0.2, 380, 96, 2.4, 0),   # 结局碑
    'ui_plate_zh': ('', ZH, 20, None, 0, 290, 72, 2.0, 0),
    'ui_hint_zh': ('', ZH, 20, None, 0, 320, 180, 2.0, 0),   # 11-27 提示碑（横向两栏：左图示 / 右字）   # 空白名牌：选关时刻上关名（TMP 刻字）
    'ui_tier1_zh': ('I', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier2_zh': ('II', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier3_zh': ('III', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier4_zh': ('IV', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier5_zh': ('V', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier6_zh': ('VI', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier7_zh': ('VII', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier8_zh': ('VIII', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier9_zh': ('IX', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier10_zh': ('X', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier11_zh': ('XI', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
    'ui_tier12_zh': ('XII', EN, 20, 700, 0.12, 0, 0, 2.4, 0),
}
REF = {'ui_minus_zh': '＋', 'ui_plus_zh': '＋'}   # 加减号按“＋”的高度定字号（减号本身只有一道横，按它定会巨大）
SLOPE = 1.15
# 台阶：字号、石面、断口、封印统一从 cover_layout.json 读（11-26 用户：注意按钮里文字的排版位置）
LAYOUT = json.load(open(os.path.join(HERE, 'cover_layout.json'), encoding='utf-8'))
for _k, _v in LAYOUT['steps'].items():
    for _lang in _v.get('langs', ('zh', 'en')):
        _t, _fn, _h, _w, _tr, _W, _H, _d, _x = ITEMS[f'{_k}_{_lang}']
        _zh, _en = _v.get('zh_h', LAYOUT['zh_h']), _v.get('en_h', LAYOUT['en_h'])
        ITEMS[f'{_k}_{_lang}'] = (_t, _fn, _zh if _lang == 'zh' else _en, _w, _tr if _lang == 'zh' else LAYOUT['en_track'], _v['W'], _v['H'], _d, 0)


def text_span(name, Wmm, Hmm):
    """字组可放的范围 [x0, x1]（毫米，从石面左端起，阅读方向）：断口那端扣掉断口在字高中部的位置，无尽再扣掉封印；其他件整面"""
    key = name.rsplit('_', 1)[0]
    L = LAYOUT['steps'].get(key)
    if not L: return 0.0, float(Wmm)
    if 'label_w' in L: return 8.0, float(L['label_w'])   # 设置台阶：标签只在左端这一段里居中，右段留给控件
    brk = (L['a'] + L['b']) / 2                      # 断线在立面中部的位置
    x0, x1 = (brk, float(Wmm)) if L['side'] == 'L' else (0.0, Wmm - brk)
    return x0, x1   # 无尽：字 + 封印作为一组在这个范围里居中（见下面），不再把封印钉在右端（11-26：钉在右端时字和封印之间空太大，看着不居中）


def font(fn, size, wght):
    f = ImageFont.truetype(os.path.join(FONTS, fn), size)
    if wght:
        try: f.set_variation_by_axes([wght])
        except Exception: pass
    return f


def glyph(ch, fn, h_mm, wght, ref='H'):
    """按“参考字形高度 = h_mm”定字号（英文用大写 H 的高度当基准，所有字母共用同一字号、按基线对齐）"""
    f0 = font(fn, 1000, wght)
    l, t, r, b = f0.getbbox(ref if fn == EN else ch)
    size = int(round(1000 * h_mm / PX / (b - t)))
    return font(fn, size, wght)


def smooth_noise(h, w, cell_mm, seed):
    """低频随机起伏（-1..1）：粗网格随机数双三次放大"""
    rng = np.random.default_rng(seed)
    gh, gw = max(2, int(h * PX / cell_mm) + 2), max(2, int(w * PX / cell_mm) + 2)
    g = rng.uniform(-1, 1, (gh, gw))
    return np.array(Image.fromarray(g.astype(np.float32)).resize((w, h), Image.BICUBIC))


def wear(h, w, seed, r_mm=4.5, undul_mm=0.3):
    """石面的“旧”：① 四边磨圆（圆角半径沿边随机 1.5～4.5 mm，像用久了磨的，不是匀称倒角）② 手凿的低频起伏（±0.3 mm）"""
    ys = np.arange(h)[:, None] * PX; xs = np.arange(w)[None, :] * PX
    d_edge = np.minimum(np.minimum(ys, h * PX - ys), np.minimum(xs, w * PX - xs))     # 到最近边的距离（mm）
    r = r_mm * (0.62 + 0.38 * smooth_noise(h, w, 25.0, seed))                         # 圆角半径随位置变化
    r = np.clip(r, 1.5, r_mm)
    t = np.clip(1 - d_edge / r, 0, 1)
    roll = r * (1 - np.sqrt(np.clip(1 - t * t, 0, 1)))                                # 四分之一圆：边上卷进 r
    und = undul_mm * (0.5 + 0.5 * smooth_noise(h, w, 18.0, seed + 7))
    return roll + und


for name, (text, fn, h, wght, track, Wmm, Hmm, dmax, xoff) in ITEMS.items():
    if ONLY and name not in ONLY: continue
    Wpx, Hpx = int(round(Wmm / PX)), int(round(Hmm / PX))
    canvas = Image.new('L', (Wpx, Hpx), 0); d = ImageDraw.Draw(canvas)
    if not text:   # 空白石面：只有磨边和起伏
        depth = wear(Hpx, Wpx, sum(map(ord, name.rsplit('_', 1)[0])))
        k = int(round(GRID / PX)); Hk, Wk = depth.shape[0] // k, depth.shape[1] // k
        dg = depth[:Hk * k, :Wk * k].reshape(Hk, k, Wk, k).mean(axis=(1, 3)) / 1000.0
        np.save(os.path.join(OUT, name + '_depth.npy'), dg.astype(np.float32))
        np.save(os.path.join(OUT, name + '_gold.npy'), np.zeros_like(dg, dtype=np.float32))   # 没有字：金箔蒙版全 0（否则按深度 > 0 判字，磨边起伏会让整面变成金箔）
        json.dump(dict(W=Wk * GRID / 1000, H=Hk * GRID / 1000, grid=GRID / 1000, nx=Wk, ny=Hk, text='', ink_mm=[0, 0],
                       ink_box=[-0.001, 0.001, Hmm / 2000 - 0.001, Hmm / 2000 + 0.001], seal_x=None), open(os.path.join(OUT, name + '_meta.json'), 'w'), indent=1)
        print('%-18s 空白石面 %d × %d mm' % (name, Wmm, Hmm)); continue
    f = glyph(REF.get(name, text[0]), fn, h, wght)
    # 逐字排：字距 = 字高 × track；整组水平居中（+ 偏移），竖直按墨迹居中
    adv = [f.getlength(c) for c in text]; gap = h * track / PX
    total = sum(adv) + gap * (len(text) - 1)
    tmp = Image.new('L', (int(total + 400), int(h / PX * 3)), 0); td = ImageDraw.Draw(tmp)
    x = 200
    for c, a in zip(text, adv):
        td.text((x, int(h / PX)), c, font=f, fill=255); x += a + gap
    bb = tmp.getbbox(); ink = tmp.crop(bb)
    sx0, sx1 = text_span(name, Wmm, Hmm)
    Lk = LAYOUT['steps'].get(name.rsplit('_', 1)[0], {})
    seal_read = None
    if 'seal_d' in Lk:
        gw = ink.width * PX + LAYOUT['gap_to_seal'] + Lk['seal_d']            # 字组 = 字 + 间距 + 封印
        g0 = (sx0 + sx1) / 2 - gw / 2
        px0 = int(round(g0 / PX))
        seal_read = g0 + ink.width * PX + LAYOUT['gap_to_seal'] + Lk['seal_d'] / 2 - Wmm / 2   # 封印中心离石面中心（毫米，阅读方向向右为正）
        sx1 = g0 + gw   # 留边按整组算
    else:
        px0 = int(round(((sx0 + sx1) / 2) / PX - ink.width / 2 + xoff / PX))   # 在完好石面里居中
    py0 = int(round((Hpx - ink.height) / 2 - 1.0 / PX))                      # 竖直居中再往上 1 mm（视觉中心比几何中心略高）
    margin_l, margin_r = px0 * PX - sx0, sx1 - (px0 + ink.width) * PX
    canvas.paste(ink, (px0, py0), ink)
    mask = np.array(canvas) > 127
    depth = np.minimum(ndimage.distance_transform_edt(mask) * PX * SLOPE, dmax)
    textd = depth.copy()                       # 只有字的深度（金箔蒙版用；磨边和起伏不算字）
    depth = np.maximum(depth, wear(Hpx, Wpx, sum(map(ord, name.rsplit('_', 1)[0]))))   # 中英两版同一种子：石面一样，只换字
    k = int(round(GRID / PX)); Hk, Wk = depth.shape[0] // k, depth.shape[1] // k
    dg = depth[:Hk * k, :Wk * k].reshape(Hk, k, Wk, k).mean(axis=(1, 3)) / 1000.0
    np.save(os.path.join(OUT, name + '_depth.npy'), dg.astype(np.float32))
    gm = (textd[:Hk * k, :Wk * k] > 0.05).reshape(Hk, k, Wk, k).mean(axis=(1, 3))
    np.save(os.path.join(OUT, name + '_gold.npy'), gm.astype(np.float32))   # 每格被字覆盖的比例
    # 字的范围（米，石面坐标：x 以中心为 0，z 以底边为 0）：Blender 里断口 / 磕缺要避开它（石面有磨边和起伏，不能再按“深度 > 0”找字）
    ix0 = (px0 * PX - Wmm / 2) / 1000; iz1 = (Hmm - py0 * PX) / 1000
    json.dump(dict(W=Wk * GRID / 1000, H=Hk * GRID / 1000, grid=GRID / 1000, nx=Wk, ny=Hk, text=text,
                   ink_mm=[ink.width * PX, ink.height * PX],
                   ink_box=[ix0, ix0 + ink.width * PX / 1000, iz1 - ink.height * PX / 1000, iz1],
                   seal_x=(seal_read / 1000 if seal_read is not None else None)), open(os.path.join(OUT, name + '_meta.json'), 'w'), indent=1)
    Image.fromarray((255 - dg / (dmax / 1000) * 255).clip(0, 255).astype(np.uint8)).save(os.path.join(OUT, name + '_preview.png'))
    print('%-18s %-8s 石面 %d × %d mm  字组 %.0f × %.0f mm  完好区 %.0f～%.0f  左右留边 %.0f / %.0f mm' % (name, text, Wmm, Hmm, ink.width * PX, ink.height * PX, sx0, sx1, margin_l, margin_r))
