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

## 循环接缝
`synth.py` 生成后要再跑一次 `python3 Tools/audio/fix_loops.py <工程根目录>`：
- 三首音乐：裁掉结尾淡出到静音的那几秒，首尾直接相接，没有空拍；
- 风声循环：结尾 1.5 秒交叉淡化进开头后裁掉，循环无咔哒声。
