#!/usr/bin/env python3
"""循环音频接缝修正（synth.py 生成之后跑一次）。
synth.py 的音乐结尾是淡出到静音、开头已经混进了结尾的内容：裁掉结尾那段淡出，循环就首尾相接、没有空拍和咔哒声。
风声循环没有现成的接缝：把结尾 1.5 秒等功率交叉淡化进开头，再裁掉这 1.5 秒（结尾最后一个采样正好接上开头第一个）。
用法：python3 Tools/audio/fix_loops.py <工程根目录>（重复跑会再裁一次，所以只在重新合成后跑一次）"""
import sys, os
import numpy as np, soundfile as sf
A = os.path.join(sys.argv[1], 'Assets/_Skywright/Audio')
def trim(f, sec):
    x, sr = sf.read(f); sf.write(f, x[:len(x) - int(sec * sr)], sr, subtype='PCM_16')
def wrap(f, sec):
    x, sr = sf.read(f); n = int(sec * sr); t = np.linspace(0, 1, n)
    if x.ndim > 1: t = t[:, None]
    y = x[:len(x) - n].copy(); y[:n] = x[:n] * np.sqrt(t) + x[len(x) - n:] * np.sqrt(1 - t)
    sf.write(f, y, sr, subtype='PCM_16')
trim(os.path.join(A, 'Music/music_play.wav'), 4.0)
trim(os.path.join(A, 'Music/music_title.wav'), 3.0)
trim(os.path.join(A, 'Music/music_endless.wav'), 3.0)
wrap(os.path.join(A, 'SFX/wind_loop.wav'), 1.5)
for f in ['Music/music_play.wav', 'Music/music_title.wav', 'Music/music_endless.wav', 'SFX/wind_loop.wav']:
    x, sr = sf.read(os.path.join(A, f)); print(f, f'{len(x) / sr:.2f}s', '首尾跳变', np.round(np.abs(x[-1] - x[0]).max(), 4))
