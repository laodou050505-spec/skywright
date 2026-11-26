#!/usr/bin/env python3
"""《筑天》真实录音音频（CC0，来源见 ArtSource/Audio/CC0/SOURCES.md）→ Assets/_Skywright/Audio。
  python3 Tools/audio/cc0_mix.py
覆盖同名的程序合成音（Tools/audio/synth.py 可重新生成合成版）。做法：
  - 统一 48 kHz；音效转单声道，峰值对齐到被替换的合成音（游戏里的相对音量不变）；
  - 音乐：响度对齐到 −20 dBFS（峰值限 −1 dB），结尾 2 秒等功率交叉淡入开头 → 无缝循环；
  - 叠层：天花板碎裂 = 合成的“由弱到强”裂纹 + 结尾真实碎裂；巨柱顶出 = 合成隆隆 + 两段降调石头摩擦。
"""
import os
import numpy as np, soundfile as sf
from scipy.signal import resample_poly
from math import gcd

HERE = os.path.dirname(os.path.abspath(__file__)); PROJ = os.path.abspath(os.path.join(HERE, '..', '..'))
SRC = os.path.join(PROJ, 'ArtSource', 'Audio', 'CC0')
SFX = os.path.join(PROJ, 'Assets', '_Skywright', 'Audio', 'SFX'); MUS = os.path.join(PROJ, 'Assets', '_Skywright', 'Audio', 'Music')
SR = 48000
BASE = os.path.join(PROJ, 'ArtSource', 'Audio', 'Synth')   # 被覆盖前的合成原件（叠层 / 峰值参照都从这里读，重复运行结果不变）


def load(name, mono=True):
    x, sr = sf.read(os.path.join(SRC, name), always_2d=True)
    if mono: x = x.mean(1, keepdims=True)
    if sr != SR: g = gcd(SR, sr); x = resample_poly(x, SR // g, sr // g, axis=0)
    return x.astype(np.float64)


def synth(name):
    return sf.read(os.path.join(BASE, name + '.wav'), always_2d=True)[0].mean(1, keepdims=True)


def trim(x, thr=0.004, tail=0.05):
    a = np.abs(x).max(1); idx = np.where(a > thr * a.max())[0]
    s, e = max(0, idx[0] - int(0.003 * SR)), min(len(x), idx[-1] + int(tail * SR))
    y = x[s:e].copy(); n = min(len(y), int(0.02 * SR)); y[-n:] *= np.linspace(1, 0, n)[:, None]   # 尾巴 20 ms 淡出，不咔
    return y


def peak(x): return np.abs(x).max() + 1e-9


def write_sfx(name, x, ref_peak=None):
    path = os.path.join(SFX, name + '.wav')
    if ref_peak is None: ref_peak = peak(synth(name)) if os.path.exists(os.path.join(BASE, name + '.wav')) else 0.7
    x = x * (min(ref_peak, 0.89) / peak(x))
    sf.write(path, x.astype(np.float32), SR, subtype='PCM_16')
    print(f'SFX  {name:16s} {len(x) / SR:5.2f}s  峰 {20 * np.log10(peak(x)):5.1f} dB')


def seamless(x, xf):
    n = int(xf * SR); t = np.linspace(0, np.pi / 2, n)[:, None]
    y = x[:-n].copy(); y[:n] = x[:n] * np.sin(t) + x[-n:] * np.cos(t)   # 等功率：结尾淡出叠在开头淡入上
    return y


def write_music(name, x, rms_db=-20.0):
    x = seamless(x, 2.0)
    r = np.sqrt(np.mean(x ** 2)); x = x * (10 ** (rms_db / 20) / r)
    p = peak(x)
    if p > 0.89: x = x * (0.89 / p)   # 峰值不超过 −1 dB（宁可整体略轻，也不削波）
    path = os.path.join(MUS, name + '.wav'); sf.write(path, x.astype(np.float32), SR, subtype='PCM_16')
    print(f'MUS  {name:16s} {len(x) / SR:6.1f}s  RMS {20 * np.log10(np.sqrt(np.mean(x ** 2))):5.1f} dB  峰 {20 * np.log10(peak(x)):5.1f} dB')


def stretch(x, rate):
    """变速变调（rate < 1 = 更慢更低）"""
    up, dn = 100, int(round(100 * rate)); g = gcd(up, dn)
    return resample_poly(x, up // g, dn // g, axis=0)


# ── 音效 ──
for name, src in (('hit_stone_1', 'bfh1_rock_falling_02.ogg'), ('hit_stone_2', 'bfh1_hit_07.ogg'), ('hit_stone_3', 'bfh1_hit_06.ogg')):
    write_sfx(name, trim(load(src)))
write_sfx('shatter', trim(load('bfh1_rock_breaking_02.ogg'), tail=0.2))
write_sfx('spell_cast', trim(load('magical_1_0.ogg'), tail=0.3))
# 天花板碎裂：合成裂纹（预告）+ 结尾 0.25 s 前落下真实碎裂
cc = synth('ceiling_crack'); cr = trim(load('impactcrunch05.mp3.flac'), tail=0.3)
out = np.zeros((max(len(cc), len(cc) - int(0.25 * SR) + len(cr)), 1)); out[:len(cc)] += cc / peak(cc) * 0.55
o = len(cc) - int(0.25 * SR) - len(cr) // 3; out[o:o + len(cr)] += cr / peak(cr) * 0.8
write_sfx('ceiling_crack', out, ref_peak=peak(cc))
# 巨柱顶出：合成隆隆 + 两段降调石头摩擦（慢、低、沉）
br = synth('burst_rise')
s1 = stretch(trim(load('scrape-1.wav')), 0.55); s2 = stretch(trim(load('scrape-2.wav')), 0.5)
out = br / peak(br) * 0.7
for s, at in ((s1, 0.35), (s2, 1.6)):
    o = int(at * SR); n = min(len(s), len(out) - o)
    env = np.minimum(1, np.minimum(np.arange(n) / (0.25 * SR), (n - np.arange(n)) / (0.4 * SR)))[:, None]   # 缓起缓收，不突兀
    out[o:o + n] += s[:n] / peak(s) * 0.45 * env
write_sfx('burst_rise', out, ref_peak=peak(br))
# 火盆燃烧循环（新）：29 秒壁炉录音，单声道、无缝
fire = load('fire.wav'); write_sfx('brazier_loop', seamless(fire, 1.5), ref_peak=0.5)

# ── 音乐 ──
write_music('music_title', load('relic_of_past.v2ogg_0.ogg', mono=False))
write_music('music_play', load('greek instruments_0.ogg', mono=False), -21.0)
write_music('music_endless', load('greek boss battle_0.ogg', mono=False), -20.0)
