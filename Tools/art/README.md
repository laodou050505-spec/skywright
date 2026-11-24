# 碎块美术生成脚本（Blender 5.2）

1. 烘焙低模 + 贴图：`Blender -b --factory-startup -P pieces_lod.py -- <输出目录> [形状,逗号分隔]`
   （会自动读取同目录的 pieces_hd.py 建高模、stone_shader.py 做石材；产出 <输出目录>/<name>.glb、tex/、report.txt）
2. 转成 Unity 数据：`python3 glb_to_unity.py <输出目录> <Unity 工程根目录>`
3. Unity 菜单 Skywright/Import Piece Art

规矩：外形 = 格子尺寸（1 格 = 5 cm），顶 / 底面平整；report.txt 里非流形边 / 退化面 / 松散点必须为 0。

## 布景 / 特效（11-24）
- 布景件：`Blender -b --factory-startup -P pieces_lod.py -- <输出目录> wellrim,laurel,brazier`，然后执行 `python3 glb_to_unity.py <输出目录> <工程根目录> Props`，最后在 Unity 里点菜单 Skywright/Import Prop Art。
- 天空：`python3 sky_equirect.py ArtSource/Sky/dawn.png Assets/_Skywright/Art/Sky/sky_dawn.png`（dusk、night 同理）。原图由 Tripo banana_pro 生成，放在 ArtSource/Sky，不入库。
- 刻铭 / 火焰 / 光雾 / 星芒 / 光带 / 冲击波：`python3 fx_textures.py <工程根目录>`。刻铭用 ArtSource/Fonts/GFSDidot-Regular.ttf（OFL 许可，已入库）。
- 石台嵌饰：`python3 platform_tex.py <工程根目录>`。
- 绘画云：`python3 cloud_extract.py ArtSource/Clouds/clouds_2x2.png <工程根目录>`。原图由 Tripo banana_pro 生成，产出 cloud0～3 和 cloud_atlas。
