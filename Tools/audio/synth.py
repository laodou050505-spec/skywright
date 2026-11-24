#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
《筑天》SKYWRIGHT 音频合成器
用法: python3 Tools/audio/synth.py <工程根目录>
全部音频均由本程序程序化合成，无任何第三方采样素材。
"""

import sys, os, math
import numpy as np
from scipy.signal import butter, sosfilt
import soundfile as sf

SR = 48000
TARGET_PEAK_SFX = 10 ** (-3.0 / 20)
TARGET_PEAK_MUS = 10 ** (-6.0 / 20)

def project_root():
    return sys.argv[1] if len(sys.argv) > 1 else os.path.expanduser("~/Documents/ChatGPT/Skywright")

def sfx_dir(): return os.path.join(project_root(), "Assets/_Skywright/Audio/SFX")
def mus_dir(): return os.path.join(project_root(), "Assets/_Skywright/Audio/Music")

# ── 工具 ──────────────────────────────────────────────────────

def norm(sig, target):
    pk = np.max(np.abs(sig))
    return sig / pk * target if pk > 1e-9 else sig

def save_sfx(name, sig):
    sig = norm(sig, TARGET_PEAK_SFX)
    sig = np.clip(sig, -1.0, 1.0)
    sf.write(os.path.join(sfx_dir(), name+".wav"), (sig*32767).astype(np.int16), SR, subtype='PCM_16')
    print(f"  SFX {name}.wav  {len(sig)/SR:.3f}s  peak={20*math.log10(max(np.max(np.abs(sig)),1e-12)):.1f}dBFS")

def save_mus(name, sig):
    if sig.ndim == 1:
        sig = np.stack([sig, sig], axis=1)
    sig = norm(sig, TARGET_PEAK_MUS)
    sig = np.clip(sig, -1.0, 1.0)
    sf.write(os.path.join(mus_dir(), name+".wav"), (sig*32767).astype(np.int16), SR, subtype='PCM_16')
    print(f"  MUS {name}.wav  {len(sig)/SR:.3f}s  peak={20*math.log10(max(np.max(np.abs(sig)),1e-12)):.1f}dBFS")

def mk(dur): return int(SR * dur)

def tt(dur): return np.linspace(0, dur, mk(dur), endpoint=False)

def exp_env(n, tau): return np.exp(-np.arange(n) / max(1, tau * SR))

def adsr(n, a, d, s, r, sl=0.7):
    env = np.zeros(n)
    a_n, d_n, r_n = int(a*SR), int(d*SR), int(r*SR)
    s_n = max(0, n - a_n - d_n - r_n)
    if a_n: env[:a_n] = np.linspace(0, 1, a_n)
    if d_n: env[a_n:a_n+d_n] = np.linspace(1, sl, d_n)
    if s_n: env[a_n+d_n:a_n+d_n+s_n] = sl
    r_start = a_n+d_n+s_n
    if r_n and r_start < n: env[r_start:] = np.linspace(sl, 0, n-r_start)
    return env

def lp(sig, fc, order=4):
    sos = butter(order, fc/(SR/2), btype='low', output='sos')
    return sosfilt(sos, sig)

def hp(sig, fc, order=2):
    sos = butter(order, fc/(SR/2), btype='high', output='sos')
    return sosfilt(sos, sig)

def bp(sig, lo, hi, order=2):
    sos = butter(order, [lo/(SR/2), hi/(SR/2)], btype='band', output='sos')
    return sosfilt(sos, sig)

def wnoise(n, pink=False):
    rng = np.random.default_rng()
    w = rng.standard_normal(n)
    if pink:
        b = np.array([0.049922035,-0.095993537,0.050612699,-0.004408786])
        a = np.array([1,-2.494956002,2.017265875,-0.522189400])
        from scipy.signal import lfilter
        w = lfilter(b, a, w)
    return w

def reverb(sig, room=0.4, mix=0.25):
    """简单梳状混响（全向量化）"""
    delays = [1429, 1783, 2111, 2143, 2267, 2563]  # 样本数（质数）
    out = sig.copy().astype(np.float64)
    for ds in delays:
        ds = int(ds * (0.8 + room * 0.4))
        pad = np.zeros(ds)
        delayed = np.concatenate([pad, sig[:-ds] if ds < len(sig) else np.zeros(len(sig))])
        delayed = delayed[:len(sig)]
        out += delayed * mix / len(delays)
    return out

def modal(freqs, amps, decays, dur):
    n = mk(dur); t = np.arange(n)/SR
    out = np.zeros(n)
    for f, a, d in zip(freqs, amps, decays):
        out += a * np.sin(2*np.pi*f*t) * np.exp(-t/max(d,0.001))
    return out

# ── 竖琴音（模态近似 KS，全向量化）────────────────────────────

def pluck(freq, dur, brightness=0.6, decay_mul=1.0):
    """模态叠加模拟拨弦，比 KS 快 1000x"""
    n_harmonics = 24
    harmonics = np.arange(1, n_harmonics+1)
    # 谐波包络：模拟拨弦的频谱滚降
    h_amps = brightness**harmonics * (1/harmonics)**0.4
    # 衰减：高次谐波衰减更快
    base_tau = 1.5 * decay_mul / (freq / 220.0)**0.5
    h_decays = base_tau / (1 + harmonics * 0.3)
    freqs = freq * harmonics
    n = mk(dur)
    t = np.arange(n)/SR
    out = np.zeros(n)
    for f, a, d in zip(freqs, h_amps, h_decays):
        if f < SR/2 - 100:
            out += a * np.sin(2*np.pi*f*t) * np.exp(-t/max(d,0.001))
    # 随机起始相位模拟拨弦噪声
    rng = np.random.default_rng(int(freq*100)%9999)
    phases = rng.uniform(0, 2*np.pi, n_harmonics)
    for i, (f, a, d, ph) in enumerate(zip(freqs, h_amps, h_decays, phases)):
        if f < SR/2 - 100:
            out += a * 0.3 * np.sin(2*np.pi*f*t + ph) * np.exp(-t/max(d*0.3,0.001))
    return out

NOTE = {
    'A2':110.00,'B2':123.47,'C3':130.81,'D3':146.83,'E3':164.81,
    'F3':174.61,'G3':196.00,'A3':220.00,'B3':246.94,'C4':261.63,
    'D4':293.66,'E4':329.63,'F4':349.23,'G4':392.00,'A4':440.00,
    'B4':493.88,'C5':523.25,'D5':587.33,'E5':659.25,'F5':698.46,
    'G5':783.99,'A5':880.00,'B5':987.77,'C6':1046.50,'D6':1174.66,
    'E2':82.41, 'G2':98.00,
}

def seq_harp(events, total_dur, decay_mul=1.0, note_dur=4.0):
    """生成竖琴序列，每个音最多 note_dur 秒（避免生成极长信号）"""
    n = mk(total_dur)
    sig = np.zeros(n)
    for (t_start, note_name, vol) in events:
        if note_name not in NOTE or t_start >= total_dur:
            continue
        ring = min(note_dur, total_dur - t_start)
        h = pluck(NOTE[note_name], ring, decay_mul=decay_mul) * vol
        idx = int(t_start*SR)
        end = min(idx+len(h), n)
        sig[idx:end] += h[:end-idx]
    return sig

def str_pad(freqs, dur, vib_rate=5.5, vib_d=0.008):
    n = mk(dur); t = np.arange(n)/SR
    sig = np.zeros(n)
    for f in freqs:
        vib = 1 + vib_d*np.sin(2*np.pi*vib_rate*t)
        raw = np.sin(2*np.pi*f*vib*t) + np.sin(4*np.pi*f*vib*t)*0.4 + np.sin(6*np.pi*f*vib*t)*0.2
        sig += raw
    return lp(sig/max(len(freqs),1), 3500)

def choir_pad(freqs, dur):
    n = mk(dur); t = np.arange(n)/SR
    sig = np.zeros(n)
    for f in freqs:
        vib = 1 + 0.012*np.sin(2*np.pi*5.0*t)
        raw = (np.sin(2*np.pi*f*vib*t) + np.sin(4*np.pi*f*vib*t)*0.6
               + np.sin(6*np.pi*f*vib*t)*0.3 + np.sin(8*np.pi*f*vib*t)*0.15)
        sig += raw
    return lp(sig/max(len(freqs),1), 4000)

def bell_sig(freq, t_start, total_dur, vol=0.5):
    n_total = mk(total_dur)
    n_b = mk(total_dur - t_start)
    t = np.arange(n_b)/SR
    b = np.sin(2*np.pi*freq*t)*np.exp(-t/1.5)*vol
    b += np.sin(2*np.pi*freq*2.76*t)*np.exp(-t/0.8)*vol*0.3
    out = np.zeros(n_total)
    idx = int(t_start*SR); end = min(idx+n_b, n_total)
    out[idx:end] = b[:end-idx]
    return out

def haas_stereo(mono, width=0.3, delay_ms=12):
    ds = int(delay_ms/1000*SR)
    right = np.zeros(len(mono)); right[ds:] = mono[:len(mono)-ds]*(1-width)
    left = mono*(1+width*0.5)
    return np.stack([left, right], axis=1)

def loop_crossfade(stereo, fade_s=3.0):
    f = int(fade_s*SR)
    s = stereo.copy()
    ramp_in  = np.linspace(0,1,f)[:,None]
    ramp_out = np.linspace(1,0,f)[:,None]
    s[:f]  = s[:f]*ramp_in  + s[-f:]*ramp_out
    s[-f:] = s[-f:]*ramp_out
    return s

# ── SFX ───────────────────────────────────────────────────────

def hit_stone(v=1):
    r = np.random.default_rng(42+v)
    base = [280,420,710,1050,1800,3100]
    po = [1.0,1.05,0.97][v-1]
    freqs = [f*po*r.uniform(0.98,1.02) for f in base]
    amps = [1.0,0.6,0.4,0.25,0.15,0.08]
    decays = [0.08,0.06,0.04,0.03,0.02,0.01]
    dur = [0.3,0.4,0.25][v-1]
    sig = modal(freqs, amps, decays, dur)
    n_i = mk(0.015)
    imp = wnoise(n_i)*exp_env(n_i, 0.005); imp = lp(imp, 600)
    sig[:n_i] += imp*2.0
    return lp(sig, 3000)

def hit_jade():
    freqs=[1200,2400,3800,6200,9500]; amps=[1.0,0.5,0.3,0.15,0.08]
    decays=[0.12,0.08,0.06,0.03,0.02]
    return modal(freqs,amps,decays,0.5)

def hit_brass():
    freqs=[320,760,1180,2100,3500,5800]; amps=[1.0,0.7,0.45,0.3,0.2,0.1]
    decays=[0.18,0.12,0.09,0.07,0.04,0.025]
    sig = modal(freqs,amps,decays,0.6)
    n_i=mk(0.01); imp=wnoise(n_i)*exp_env(n_i,0.003); imp=bp(imp,400,2000)
    sig[:n_i]+=imp*1.5; return sig

def hit_terra():
    freqs=[180,350,580,950,1600]; amps=[1.0,0.5,0.3,0.15,0.06]
    decays=[0.06,0.04,0.03,0.02,0.01]
    sig = modal(freqs,amps,decays,0.3)
    n_i=mk(0.012); imp=wnoise(n_i)*exp_env(n_i,0.004); imp=bp(imp,150,600)
    sig[:n_i]+=imp*2.5; return lp(sig,2500)

def hit_ice():
    freqs=[1800,3200,5100,7800,11200]; amps=[0.6,0.9,1.0,0.7,0.4]
    decays=[0.08,0.06,0.05,0.03,0.02]
    sig = modal(freqs,amps,decays,0.4)
    n_c=mk(0.02); crunch=wnoise(n_c)*exp_env(n_c,0.005); crunch=hp(crunch,3000)
    sig[:n_c]+=crunch*0.3; return sig

def hit_iron():
    freqs=[80,150,280,520,900,1600]; amps=[1.0,0.8,0.5,0.3,0.15,0.07]
    decays=[0.15,0.12,0.08,0.05,0.03,0.02]
    sig = modal(freqs,amps,decays,0.5)
    n_i=mk(0.025); imp=wnoise(n_i)*exp_env(n_i,0.008); imp=lp(imp,300)
    sig[:n_i]+=imp*3.0; return sig

def hit_gold():
    freqs=[520,1040,1820,2600,4160]; amps=[1.0,0.6,0.35,0.2,0.1]
    decays=[0.25,0.18,0.12,0.08,0.05]
    return modal(freqs,amps,decays,0.7)

def glue_stick():
    n_b=mk(0.08)
    t=np.arange(n_b)/SR
    bub=np.sin(2*np.pi*np.linspace(300,120,n_b)*t)*exp_env(n_b,0.02)
    bub=lp(bub,800)
    n_c=mk(0.2); t2=np.arange(n_c)/SR
    close=np.sin(2*np.pi*np.linspace(90,60,n_c)*t2)*exp_env(n_c,0.07); close=lp(close,300)
    sig=np.zeros(mk(0.4))
    sig[:n_b]+=bub*1.5; sig[mk(0.05):mk(0.05)+n_c]+=close*0.6
    return sig

def balloon_soft():
    n=mk(0.3); w=lp(wnoise(n,pink=True),400)
    env=adsr(n,0.01,0.05,0.3,0.14)
    t=np.arange(n)/SR
    thud=np.sin(2*np.pi*np.linspace(120,80,n)*t)*exp_env(n,0.04)
    return w*env+thud*0.4

def spring_boing():
    n=mk(0.5); t=np.arange(n)/SR
    freq=800*np.exp(-t*6)
    phase=2*np.pi*np.cumsum(freq)/SR
    sig=np.sin(phase)*exp_env(n,0.12)
    n_m=mk(0.03); met=wnoise(n_m)*exp_env(n_m,0.008); met=bp(met,1000,4000)
    sig[:n_m]+=met*0.5; return sig

def pickup():
    n=mk(0.2); fric=bp(wnoise(n,pink=True),1500,5000)*adsr(n,0.01,0.1,0.1,0.09)
    t=np.arange(n)/SR
    tone=(np.sin(2*np.pi*1800*t)*exp_env(n,0.04)
          +np.sin(2*np.pi*3600*t)*exp_env(n,0.025)*0.4)
    return fric*0.4+tone*0.8

def snap_click():
    n=mk(0.08); imp=bp(wnoise(n)*exp_env(n,0.003),2000,8000)
    t=np.arange(n)/SR; tone=np.sin(2*np.pi*4500*t)*exp_env(n,0.008)
    return imp*0.6+tone

def release():
    n=mk(0.25); env=adsr(n,0.02,0.05,0.4,0.13)
    sig=lp(wnoise(n,pink=True),1800)*env
    t=np.arange(n)/SR
    whistle=np.sin(2*np.pi*np.linspace(600,300,n)*t)*env*0.3
    return sig*0.7+whistle

def spawn():
    n=mk(0.8)
    mist=lp(wnoise(n,pink=True),600)*adsr(n,0.05,0.3,0.2,0.3)*0.5
    h=pluck(293.66, 0.7)*adsr(mk(0.7),0.001,0.1,0.5,0.3)
    idx=mk(0.1); sig=mist.copy(); sig[idx:idx+len(h)]+=h[:n-idx]
    return sig

def wind_warn():
    n=mk(2.0)
    # 木头呀
    nc=mk(0.5); tc=np.arange(nc)/SR
    cf=180+40*np.sin(2*np.pi*3*tc); ph=2*np.pi*np.cumsum(cf)/SR
    creak=lp(np.sin(ph)*adsr(nc,0.05,0.1,0.5,0.25),500)*0.6
    # 渐起风
    w=lp(wnoise(n,pink=True),1200)*np.linspace(0,1,n)**2*0.8
    sig=np.zeros(n); sig[mk(0.3):mk(0.3)+nc]+=creak; sig+=w
    return sig

def wind_loop():
    n=mk(6.0)
    rng=np.random.default_rng(99); w=rng.standard_normal(n)
    sig=bp(w,150,800)*0.6+bp(w,300,1500)*0.4+bp(w,600,2500)*0.2
    mod=0.85+0.15*np.sin(2*np.pi*0.3*np.arange(n)/SR)
    sig=sig*mod
    # 无缝
    f=mk(0.5)
    sig[:f]=sig[:f]*np.linspace(0,1,f)+sig[-f:]*np.linspace(1,0,f)
    sig[-f:]*=np.linspace(1,0,f)
    return sig

def tower_creak():
    n=mk(1.0); t=np.arange(n)/SR
    freq=160+30*np.sin(2*np.pi*4*t)+20*np.sin(2*np.pi*7*t)
    ph=2*np.pi*np.cumsum(freq)/SR
    creak=bp(np.sin(ph),100,600)*adsr(n,0.05,0.1,0.6,0.3)*0.8
    fric=bp(wnoise(n,pink=True),150,800)*adsr(n,0.05,0.1,0.5,0.3)*0.3
    return creak+fric

def life_lost():
    n=mk(1.2); t=np.arange(n)/SR
    hiss=bp(wnoise(n)*exp_env(n,0.08),2000,6000)*0.6
    nb=mk(0.9); tb=np.arange(nb)/SR
    bf=np.linspace(82.4,61.7,nb); bph=2*np.pi*np.cumsum(bf)/SR
    bass=lp((np.sin(bph)+np.sin(2*bph)*0.4)*exp_env(nb,0.3),400)*0.8
    sig=hiss.copy(); sig[mk(0.2):mk(0.2)+nb]+=bass[:n-mk(0.2)]
    return sig

def shatter():
    n=mk(1.0); sig=np.zeros(n)
    crack_n=mk(0.08)
    crack=hp(wnoise(crack_n)*exp_env(crack_n,0.015),1000)*1.2
    sig[:crack_n]+=crack
    for t_hit,fb in zip([0,0.03,0.06,0.09,0.13],[800,1200,650,950,1500]):
        fn=mk(0.05); idx=int(t_hit*SR)
        frag=bp(wnoise(fn)*exp_env(fn,0.008),fb*0.7,fb*1.5)
        end=min(idx+fn,n); sig[idx:end]+=frag[:end-idx]*0.6
    dust_n=mk(0.7)
    dust=hp(wnoise(dust_n,pink=True)*np.linspace(1,0,dust_n)**2,3000)*0.3
    sig[mk(0.1):mk(0.1)+dust_n]+=dust[:n-mk(0.1)]
    return sig

def hold_charge():
    n=mk(3.0); t=np.arange(n)/SR
    env=np.linspace(0.1,1.0,n)**1.5
    hum=(np.sin(2*np.pi*60*t)+np.sin(2*np.pi*120*t)*0.5
         +np.sin(2*np.pi*180*t)*0.3+np.sin(2*np.pi*240*t)*0.15)*env*0.7
    sf_=np.linspace(400,1800,n); sph=2*np.pi*np.cumsum(sf_)/SR
    shimmer=(np.sin(sph)+np.sin(2*sph)*0.3)*np.linspace(0,1,n)**2.5*0.5
    return hum+shimmer

def burst_rise():
    n=mk(3.6); t=np.arange(n)/SR
    att=mk(0.5); env=np.ones(n); env[:att]=np.linspace(0,1,att)
    swell=np.linspace(0.3,1.0,n)
    rumble=lp(wnoise(n,pink=True)*env,200)*1.5
    bass=(np.sin(2*np.pi*45*t)+np.sin(2*np.pi*91.4*t)*0.6)*env
    fric=bp(wnoise(n,pink=True),200,1200)*env*0.5
    return (rumble+bass+fric)*swell

def ceiling_crack():
    n=mk(1.5); sig=np.zeros(n)
    for t_c,amp in zip([0.1,0.3,0.5,0.65,0.8,0.95,1.1],
                        [0.2,0.3,0.4,0.55,0.65,0.8,1.0]):
        cn=mk(0.06); idx=int(t_c*SR)
        c=hp(wnoise(cn)*exp_env(cn,0.012),1500)*amp
        end=min(idx+cn,n); sig[idx:end]+=c[:end-idx]
    for t_d in [1.15,1.25,1.35]:
        dn=mk(0.04); idx=int(t_d*SR)
        d=lp(wnoise(dn)*exp_env(dn,0.01),600)
        end=min(idx+dn,n); sig[idx:end]+=d[:end-idx]*0.5
    return sig

def sky_open():
    dur=6.0; n=mk(dur); t=np.arange(n)/SR
    env=adsr(n,0.8,0.5,0.75,1.0)
    # 合唱大和弦 A major
    choir=np.zeros(n)
    for f,a in zip([220,277.18,329.63,440,554.37,659.25],[1.0,0.8,0.9,0.7,0.5,0.4]):
        vib=1+0.012*np.sin(2*np.pi*5.5*t)
        raw=(np.sin(2*np.pi*f*vib*t)+np.sin(4*np.pi*f*vib*t)*0.6
             +np.sin(6*np.pi*f*vib*t)*0.3+np.sin(8*np.pi*f*vib*t)*0.15)
        choir+=raw*env*a
    choir=lp(choir,4000)*0.4
    # 竖琴琶音
    harp_ev=[(t_,n_,0.8) for t_,n_ in zip(
        [0.3,0.6,0.9,1.2,1.5,1.8,2.1],
        ['A3','C4','E4','A4','C5','E5','A5'])]
    harp=seq_harp(harp_ev, dur)
    # 铜钟
    bell=sum(bell_sig(f,t_,dur,0.5) for f,t_ in zip(
        [880,1174,1319,1760],[2.5,4.0,4.5,3.5]))
    sig=choir+harp*0.5+bell*0.4
    return reverb(sig,0.6,0.25)

def rune_ready():
    n=mk(1.0); sig=np.zeros(n)
    for cf,ct in zip([1047,1319,1568,2093,2637],[0,0.07,0.14,0.21,0.28]):
        cn=mk(1.0-ct); ct_=np.arange(cn)/SR
        c=(np.sin(2*np.pi*cf*ct_)*exp_env(cn,0.18)
           +np.sin(2*np.pi*cf*1.5*ct_)*exp_env(cn,0.1)*0.2)
        idx=int(ct*SR); end=min(idx+cn,n); sig[idx:end]+=c[:end-idx]
    return sig

def spell_cast():
    dur=1.2
    harp_ev=[(t_,n_,0.7) for t_,n_ in zip(
        np.linspace(0,0.7,13),
        ['C4','D4','E4','F4','G4','A4','B4','C5','D5','E5','F5','G5','A5'])]
    harp=seq_harp(harp_ev, dur, note_dur=1.5)
    n=mk(dur); flash_n=mk(0.3); flash_t=np.arange(flash_n)/SR
    flash=(np.sin(2*np.pi*4186*flash_t)*exp_env(flash_n,0.06)
           +np.sin(2*np.pi*5274*flash_t)*exp_env(flash_n,0.04)*0.5)
    sig=harp.copy(); sig[mk(0.6):mk(0.6)+flash_n]+=flash*0.8
    return sig

def ui_hover():
    n=mk(0.08); imp=bp(wnoise(n)*exp_env(n,0.006),2500,7000)
    t=np.arange(n)/SR; tone=np.sin(2*np.pi*3500*t)*exp_env(n,0.01)
    return imp*0.4+tone*0.6

def ui_confirm():
    n=mk(0.6); t=np.arange(n)/SR
    sig=sum(np.sin(2*np.pi*f*t)*exp_env(n,0.15)*a
            for f,a in zip([1047,1319,2093],[1.0,0.5,0.25]))
    n_i=mk(0.01); imp=bp(wnoise(n_i)*exp_env(n_i,0.003),1000,4000)
    sig[:n_i]+=imp*0.4; return sig

def level_win():
    n=mk(2.5); t=np.arange(n)/SR; env=adsr(n,0.1,0.3,0.7,0.5)
    brass=np.zeros(n)
    for k in range(1,8): brass+=np.sin(2*np.pi*220*k*t)/k
    brass=lp(brass,2500)*env*0.5
    choir=np.zeros(n)
    for f in [220,277.18,329.63,440]:
        choir+=np.sin(2*np.pi*f*t)*0.5+np.sin(4*np.pi*f*t)*0.2
    choir=lp(choir,3000)*adsr(n,0.3,0.3,0.6,0.5)*0.5
    return brass+choir

def level_lose():
    dur=2.0
    harp_ev=[(t_,n_,0.7) for t_,n_ in zip(
        np.linspace(0,1.2,6),['E5','D5','C5','B4','A4','G4'])]
    harp=seq_harp(harp_ev, dur)
    n=mk(dur); t=np.arange(n)/SR
    bass=lp(np.sin(2*np.pi*110*t)*adsr(n,0.3,0.5,0.3,0.6),350)*0.5
    return harp+bass

def endless_layer():
    n=mk(2.0); t=np.arange(n)/SR; sig=np.zeros(n)
    for cf,ct in zip([1047,1319,1568,2093,2637],np.linspace(0,0.5,5)):
        bn=mk(2.0-ct); bt=np.arange(bn)/SR
        b=np.sin(2*np.pi*cf*bt)*np.exp(-bt/0.3)*0.6
        idx=int(ct*SR); end=min(idx+bn,n); sig[idx:end]+=b[:end-idx]
    choir=np.zeros(n); choir_env=adsr(n,0.3,0.2,0.6,0.6)
    for f in [523.25,659.25,783.99]:
        choir+=np.sin(2*np.pi*f*t)*0.4+np.sin(4*np.pi*f*t)*0.15
    sig+=lp(choir,3000)*choir_env*0.5; return sig

# ── 音乐 ──────────────────────────────────────────────────────

def build_chord_pad(chord_schedule, total_dur, vol=0.3):
    """chord_schedule: [(t0, t1, [freqs]), ...]"""
    n=mk(total_dur); sig=np.zeros(n)
    for t0,t1,freqs in chord_schedule:
        t1=min(t1, total_dur); dur_seg=t1-t0; ns=mk(dur_seg)
        seg=str_pad(freqs, dur_seg+0.5)[:ns]
        fi=min(int(0.8*SR),ns//4); fo=min(int(1.0*SR),ns//4)
        env=np.ones(ns); env[:fi]=np.linspace(0,1,fi); env[-fo:]=np.linspace(1,0,fo)
        idx=int(t0*SR); end=min(idx+ns,n)
        sig[idx:end]+=(seg*env)[:end-idx]*vol
    return sig

def music_title():
    dur=70.0; bpm=56; b=60/bpm
    # D Dorian 和弦进行 (D-F-A, A-C-E, G-B-D, A-C-E)
    chord_prog=[
        [NOTE['D3'],NOTE['F3'],NOTE['A3']],
        [NOTE['A2'],NOTE['C4'],NOTE['E4']],
        [NOTE['G2'],NOTE['B3'],NOTE['D4']],
        [NOTE['A2'],NOTE['C4'],NOTE['E4']],
    ]
    chord_sched=[]; meas=0
    while meas*4*b < dur:
        t0=meas*4*b; t1=min(t0+4*b,dur)
        chord_sched.append((t0,t1,chord_prog[meas%4]))
        meas+=1
    pad=build_chord_pad(chord_sched, dur, 0.25)
    # 竖琴
    patterns=[
        # D major arpeggio
        [(0,'D3',0.6),(b*0.25,'F3',0.5),(b*0.5,'A3',0.5),(b*0.75,'D4',0.5)],
        # Am
        [(4*b,'A2',0.5),(4*b+b*0.25,'C4',0.45),(4*b+b*0.5,'E4',0.45),(4*b+b*0.75,'A4',0.45)],
        # G
        [(8*b,'G2',0.5),(8*b+b*0.25,'B3',0.45),(8*b+b*0.5,'D4',0.45),(8*b+b*0.75,'G4',0.45)],
        # Am
        [(12*b,'A2',0.5),(12*b+b*0.25,'C4',0.45),(12*b+b*0.5,'E4',0.45),(12*b+b*0.75,'A4',0.45)],
    ]
    harp_ev=[]
    for rep in range(int(dur/(16*b))+1):
        for pat in patterns:
            for (t_,n_,v) in pat:
                ts=t_+rep*16*b
                if ts<dur: harp_ev.append((ts,n_,v))
    harp=seq_harp(harp_ev, dur, note_dur=3.0)
    # 合唱（后段）
    choir_sched=[(t0,t1,[NOTE['D3'],NOTE['F3'],NOTE['A3']])
                  for t0,t1,_ in chord_sched if t0>=28]
    choir=build_chord_pad(choir_sched, dur, 0.0)
    n_tot=mk(dur); choir_sig=np.zeros(n_tot)
    for t0,t1,freqs in chord_sched:
        if t0<28: continue
        t1=min(t1,dur); ds=t1-t0; dns=mk(ds)
        cp=choir_pad(freqs,ds+0.5)[:dns]
        fi=min(int(1.5*SR),dns//4); fo=min(int(1.0*SR),dns//4)
        env=np.ones(dns); env[:fi]=np.linspace(0,1,fi); env[-fo:]=np.linspace(1,0,fo)
        idx=int(t0*SR); end=min(idx+dns,n_tot)
        choir_sig[idx:end]+=(cp*env)[:end-idx]*0.2
    # 铜钟
    bell=np.zeros(n_tot)
    for tb,fn in zip([16*b,24*b,32*b,40*b,48*b,56*b,64*b],
                      ['D5','A4','G4','D5','A4','G5','D6']):
        if tb<dur and fn in NOTE:
            bell+=bell_sig(NOTE[fn],tb,dur,0.4)
    sig=harp*0.7+pad+choir_sig+bell*0.3
    sig=reverb(sig,0.5,0.2)
    fi=mk(2.5); sig[:fi]*=np.linspace(0,1,fi); sig[-fi:]*=np.linspace(1,0,fi)
    return loop_crossfade(haas_stereo(sig,0.25,14), 3.0)

def music_play():
    dur=100.0; bpm=52; b=60/bpm
    melody_notes=['D3','A3','C4','G3','F3','A3','D3','G3',
                  'A3','F3','E3','D3','G3','A3','D4','C4',
                  'A3','G3','F3','E3','D3','F3','A3','D4',
                  'G3','F3','E3','D3','A2','C3','D3','A3']
    harp_ev=[]
    t_now=b*2
    for i,note in enumerate(melody_notes*4):
        if note in NOTE and t_now<dur-2:
            harp_ev.append((t_now,note,0.4))
        t_now+=b*2
    # 低音每4拍
    t_now=0.0
    bass_notes=['D3','A2','G2','A2']
    for i in range(int(dur/(4*b))):
        bn=bass_notes[i%4]
        if bn in NOTE and t_now<dur-2:
            harp_ev.append((t_now,bn,0.35))
        t_now+=4*b
    harp=seq_harp(harp_ev, dur, note_dur=5.0)
    chord_prog=[[NOTE['D3'],NOTE['F3'],NOTE['A3']],[NOTE['A2'],NOTE['C4'],NOTE['E4']],
                [NOTE['G2'],NOTE['B3'],NOTE['D4']],[NOTE['A2'],NOTE['C4'],NOTE['E4']]]
    chord_sched=[]
    meas=0
    while meas*4*b<dur:
        t0=meas*4*b; t1=min(t0+4*b,dur)
        chord_sched.append((t0,t1,chord_prog[meas%4])); meas+=1
    pad=build_chord_pad(chord_sched, dur, 0.12)
    sig=harp*0.65+pad
    sig=reverb(sig,0.55,0.3)
    fi=mk(3.0); sig[:fi]*=np.linspace(0,1,fi); sig[-fi:]*=np.linspace(1,0,fi)
    return loop_crossfade(haas_stereo(sig,0.2,18), 4.0)

def music_endless():
    dur=90.0; bpm=68; b=60/bpm
    # A 自然小调旋律
    melody=['A4','G4','E4','F4','G4','A4','C5','B4',
            'A4','G4','F4','E4','D4','E4','F4','G4',
            'A4','C5','E5','D5','C5','B4','A4','G4',
            'F4','E4','D4','C4','D4','E4','F4','A4']
    harp_ev=[]
    t_now=0.0
    bass_cycle=['A2','E2','A2','G2']
    for i,note in enumerate(melody*3):
        if note in NOTE and t_now<dur-1:
            harp_ev.append((t_now,note,0.55))
            if i%4==0:
                bn=bass_cycle[(i//4)%4]
                if bn in NOTE: harp_ev.append((t_now,bn,0.4))
        t_now+=b
    harp=seq_harp(harp_ev, dur, note_dur=3.0)
    am_chords=[[220.0,261.63,329.63],[196.0,246.94,293.66],
               [174.61,220.0,261.63],[196.0,246.94,293.66]]
    chord_sched=[]
    meas=0
    while meas*4*b<dur:
        t0=meas*4*b; t1=min(t0+4*b,dur)
        chord_sched.append((t0,t1,am_chords[meas%4])); meas+=1
    pad=build_chord_pad(chord_sched, dur, 0.28)
    bell=np.zeros(mk(dur))
    for tb in np.arange(16*b,dur-4,8*b):
        bell+=bell_sig(NOTE['A5'],tb,dur,0.3)
    sig=harp*0.65+pad+bell*0.3
    sig=reverb(sig,0.45,0.2)
    fi=mk(2.0); sig[:fi]*=np.linspace(0,1,fi); sig[-fi:]*=np.linspace(1,0,fi)
    return loop_crossfade(haas_stereo(sig,0.3,10), 3.0)

# ── CREDITS ───────────────────────────────────────────────────

CREDITS = """\
# 《筑天》SKYWRIGHT 音频版权说明

**所有音频文件均由本项目程序自动合成，无任何第三方采样素材。**

- 作者：本项目（Skywright / 筑天 开发团队）
- 授权：随项目授权协议，无第三方资产
- 合成工具：Python 3 + NumPy + SciPy + SoundFile
- 合成脚本：`Tools/audio/synth.py`

---

## 音效（SFX / 单声道 / 48kHz / 16-bit）

| 文件名 | 时长 | 描述 |
|---|---|---|
| hit_stone_1.wav | ~0.30s | 大理石碰撞低沉"咚"，模态合成变体一 |
| hit_stone_2.wav | ~0.40s | 大理石碰撞"嗒"，模态合成变体二（音调偏高） |
| hit_stone_3.wav | ~0.25s | 大理石碰撞"咚"，模态合成变体三（时长最短） |
| hit_jade.wav | ~0.50s | 翡翠清脆"叮"，高频模态 + 温和泛音 |
| hit_brass.wav | ~0.60s | 青铜金属"当"，中频模态 + 轻微余韵 |
| hit_terra.wav | ~0.30s | 陶器空洞"笃"，低中频快速衰减 |
| hit_ice.wav | ~0.40s | 冰晶高频"叮铃"，高亮模态 |
| hit_iron.wav | ~0.50s | 铁块重"哐"，低频主导模态 |
| hit_gold.wav | ~0.70s | 黄金球圆润"铃"，中高频模态 + 长余韵 |
| glue_stick.wav | ~0.40s | 琥珀胶粘住"啵"+ 低频收合 |
| balloon_soft.wav | ~0.30s | 云石气球软落"噗"，粉红噪声塑形 |
| spring_boing.wav | ~0.50s | 弹簧金属弦"嘣～"，调频下扫 |
| pickup.wav | ~0.20s | 拾起碎片，轻石摩擦 + 明亮短音 |
| snap_click.wav | ~0.08s | 90°卡位"咔"，极短清脆 |
| release.wav | ~0.25s | 放手落下，轻微风声 |
| spawn.wav | ~0.80s | 云口吐出新块，云雾"呼" + 单竖琴音 |
| wind_warn.wav | ~2.00s | 风起预警，远处木头"呀"+ 渐起风声 |
| wind_loop.wav | ~6.00s | 风声无缝循环，中等强度，不刺耳 |
| tower_creak.wav | ~1.00s | 塔身摇晃低频木石摩擦"吱" |
| life_lost.wav | ~1.20s | 火盆熄灭"嘶"+ 下行低音 |
| shatter.wav | ~1.00s | 碎片落地粉碎 + 粉尘飘散 |
| hold_charge.wav | ~3.00s | 蓄力3秒，低频嗡鸣渐大 + 升调泛光 |
| burst_rise.wav | ~3.60s | 巨柱升起，低频隆隆 + 石摩擦，渐入 |
| ceiling_crack.wav | ~1.50s | 天花板开裂，由弱到强裂纹 + 碎块落下 |
| sky_open.wav | ~6.00s | 天空开启，合唱大和弦 + 竖琴琶音 + 铜钟 |
| rune_ready.wav | ~1.00s | 符文亮起，C大调五声风铃 |
| spell_cast.wav | ~1.20s | 施法，竖琴上行刮奏 + 高频闪光 |
| ui_hover.wav | ~0.08s | UI悬浮，极短石"嗒" |
| ui_confirm.wav | ~0.60s | UI确认，小铜钟 |
| level_win.wav | ~2.50s | 胜利结算，庄重铜管 + 合唱和弦 |
| level_lose.wav | ~2.00s | 失败结算，温柔下行竖琴 + 低音（安慰感） |
| endless_layer.wav | ~2.00s | 无尽模式新层，明亮铃声 + 合唱 |

## 音乐（Music / 立体声 / 48kHz / 16-bit / 无缝循环）

| 文件名 | 时长 | 描述 |
|---|---|---|
| music_title.wav | ~70s | 标题曲，D 多利亚调式，宏大宁静，竖琴+弦乐pad+合唱+铜钟 |
| music_play.wav | ~100s | 游戏内背景，D 多利亚调式，克制稀疏，仅竖琴+极低音pad |
| music_endless.wav | ~90s | 无尽模式，A 自然小调，比play更有节奏驱动感 |

---
*本文件自动生成，无需人工维护。*
"""

# ── 主函数 ────────────────────────────────────────────────────

def main():
    np.random.seed(2024)
    os.makedirs(sfx_dir(), exist_ok=True)
    os.makedirs(mus_dir(), exist_ok=True)

    print("=== 《筑天》SKYWRIGHT 音频合成 ===")
    print("── 音效 ──")
    save_sfx("hit_stone_1",   hit_stone(1))
    save_sfx("hit_stone_2",   hit_stone(2))
    save_sfx("hit_stone_3",   hit_stone(3))
    save_sfx("hit_jade",      hit_jade())
    save_sfx("hit_brass",     hit_brass())
    save_sfx("hit_terra",     hit_terra())
    save_sfx("hit_ice",       hit_ice())
    save_sfx("hit_iron",      hit_iron())
    save_sfx("hit_gold",      hit_gold())
    save_sfx("glue_stick",    glue_stick())
    save_sfx("balloon_soft",  balloon_soft())
    save_sfx("spring_boing",  spring_boing())
    save_sfx("pickup",        pickup())
    save_sfx("snap_click",    snap_click())
    save_sfx("release",       release())
    save_sfx("spawn",         spawn())
    save_sfx("wind_warn",     wind_warn())
    save_sfx("wind_loop",     wind_loop())
    save_sfx("tower_creak",   tower_creak())
    save_sfx("life_lost",     life_lost())
    save_sfx("shatter",       shatter())
    save_sfx("hold_charge",   hold_charge())
    save_sfx("burst_rise",    burst_rise())
    save_sfx("ceiling_crack", ceiling_crack())
    save_sfx("sky_open",      sky_open())
    save_sfx("rune_ready",    rune_ready())
    save_sfx("spell_cast",    spell_cast())
    save_sfx("ui_hover",      ui_hover())
    save_sfx("ui_confirm",    ui_confirm())
    save_sfx("level_win",     level_win())
    save_sfx("level_lose",    level_lose())
    save_sfx("endless_layer", endless_layer())

    print("── 音乐 ──")
    save_mus("music_title",   music_title())
    save_mus("music_play",    music_play())
    save_mus("music_endless", music_endless())

    cred_path=os.path.join(project_root(),"Assets/_Skywright/Audio/CREDITS.md")
    with open(cred_path,'w',encoding='utf-8') as f: f.write(CREDITS)
    print(f"  CREDITS → {cred_path}")
    print("=== 完成 ===")

if __name__=="__main__":
    main()
