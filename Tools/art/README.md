# 碎块美术生成脚本（Blender 5.2）

1. 烘焙低模 + 贴图：`Blender -b --factory-startup -P pieces_lod.py -- <输出目录> [形状,逗号分隔]`
   （会自动读取同目录的 pieces_hd.py 建高模、stone_shader.py 做石材；产出 <输出目录>/<name>.glb、tex/、report.txt）
2. 转成 Unity 数据：`python3 glb_to_unity.py <输出目录> <Unity 工程根目录>`
3. Unity 菜单 Skywright/Import Piece Art

规矩：外形 = 格子尺寸（1 格 = 5 cm），顶 / 底面平整；report.txt 里非流形边 / 退化面 / 松散点必须为 0。
