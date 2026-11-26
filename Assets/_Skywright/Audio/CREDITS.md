# 《筑天》SKYWRIGHT 音频版权说明

**音乐与部分音效是 CC0 1.0（公有领域）真实录音，其余由本项目程序合成。** CC0 不要求署名，这里仍列出作者以示感谢。

## CC0 真实录音（来源与核实记录见 ArtSource/Audio/CC0/SOURCES.md）
- 标题 BGM《Relics of Past》— Centurion_of_war（OpenGameArt，CC0）
- 局内 / 无尽 BGM《Experimenting with Greek instrument samples》— Spring Spring（OpenGameArt，CC0）
- 石块碰撞 / 碎裂 — rubberduck《75 CC0 breaking / falling / hit sfx》（CC0）
- 天花板碎裂（叠层）— Independent.nu《5 break, crunch impacts》（CC0）
- 巨柱顶出（叠层）— AntumDeluge《Scrapes》（CC0）
- 施法 — JaggedStone《Magic Spell SFX》（CC0）
- 火盆燃烧 — PagDev《Fireplace Sound loop》（CC0）

### 来源明细（2026-11-26 逐页核实授权字段均为 CC0）
| 原件 | 用在 | 来源页 | 作者 |
|---|---|---|---|
| relic_of_past.v2ogg_0.ogg | music_title（标题 / 菜单 BGM） | https://opengameart.org/node/158434 | Centurion_of_war |
| greek instruments_0.ogg | music_play（局内 BGM） | https://opengameart.org/node/92572 | Spring Spring |
| greek boss battle_0.ogg | music_endless（无尽 BGM） | https://opengameart.org/node/92572 | Spring Spring |
| bfh1_rock_falling_02 / bfh1_hit_07 / bfh1_hit_06 / bfh1_rock_breaking_02 | hit_stone_1～3、shatter | https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx | rubberduck |
| impactcrunch05 | ceiling_crack（结尾碎裂，叠在合成裂纹上） | https://opengameart.org/content/5-break-crunch-impacts | Independent.nu |
| scrape-1 / scrape-2（含 scrapes_LICENSE.txt） | burst_rise（降调石头摩擦，叠在合成隆隆上） | https://opengameart.org/content/scrapes | AntumDeluge |
| magical_1_0.ogg | spell_cast | https://opengameart.org/content/magic-spell-sfx | JaggedStone |
| fire.wav | brazier_loop（火盆燃烧循环） | https://opengameart.org/content/fireplace-sound-loop | PagDev |
| boulder_drop_0.ogg | 备用（未接入） | https://opengameart.org/node/115137 | themightyglider |

作者说明里都写明是自己创作，没有翻唱 / 改编。不用的：rock_breaking（Blender Foundation）是 CC-BY 3.0，不是 CC0。
处理脚本：`Tools/audio/cc0_mix.py`（合成原件备份在 `ArtSource/Audio/Synth/`）。
（原件保存在本机 ArtSource/Audio/CC0，不入库。）

以下表格是程序合成音（被真实录音替换或叠层的条目以上面为准）。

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
