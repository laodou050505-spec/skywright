# 筑天 SKYWRIGHT

PICO 头显上的混合现实（MR）叠塔游戏：你家桌上出现一口发光的大理石井，云口一块块吐出古希腊建筑残片（柱头、拱石、檐壁、穹顶、金球……），捏起、转好、放到井里的塔顶。塔越叠越高、慢慢沉进井里；稳住 3 秒，一根巨大的大理石柱从井里把整座塔顶起来，顶破你家的天花板，露出云上神殿的天空。中英双语。

- 引擎：Unity **6000.5.5f1** + URP 17.5，PICO Unity Integration SDK **6.0.0**（手势追踪 + 眼动追踪 + 视频透视）
- 包名：`com.skywright.game`，应用名：中文系统“筑天”，英文系统“SKYWRIGHT”
- 命名空间 `Skywright`，全部脚本在 `Assets/_Skywright/`

## 怎么玩（只用捏和手的位置，站着玩）

| 想做什么 | 做法 |
|---|---|
| 拿起碎块 | 手伸到云口的碎块上捏住（拇指和食指指尖靠拢） |
| 搬运 + 转向 | 捏着移动、转手，碎块位置和角度都跟手 |
| 转更大的角度 | 在井口范围外松手 → 碎块悬停原地；手回正再捏，接着转（像拧瓶盖） |
| 对齐 | 接近 90° 整数倍时自动吸过去，轻“咔”一声 |
| 放下 | 移到井口正上方（塔顶出现淡金色虚影 + 一条金线 = 会落在这里），松手 |
| 善咒（第 8 关起） | 放稳金球攒能量；捏罗马柱前亮起的徽章：雪花 = 冻结、铅垂 = 扶正、回旋箭头 = 换块 |
| 按界面石板 | 手指凑近石板捏一下；或眼睛看着石板（没有眼动时用头朝向）+ 任一只手捏 |

- **赢**：右边的罗马柱一节节长到天花板（= 本关目标）后，稳住 3 秒 → 破顶。
- **输**：累计 3 块碎块从塔上掉下去（三座火盆依次熄灭）。失败后自己选“重来 / 返回”。
- 闯关 12 关只算过关；第 12 关通关后开启**无尽模式**（计分，每顶破一次天花板就换一层天，本机前 5 名刻在英灵碑上）。

## 第一次拉下来

1. 装 Unity 6000.5.5f1，勾选 Android Build Support（含 OpenJDK、Android SDK & NDK）。
2. **PICO SDK 不在仓库里**（PICO 的许可证不允许分发）。把 PICO Unity Integration SDK 6.0.0 里的 `XR` 文件夹放到工程根目录下：

   ```
   Skywright/
     Assets/  Packages/  ProjectSettings/ ...
     PICO-SDK/
       XR/            ← package.json 在这一层
   ```

   `Packages/manifest.json` 用相对路径 `file:../PICO-SDK/XR` 找它。
3. **用 `-buildTarget Android` 启动编辑器**（否则 PICO 处理清单的代码不编译，打出来是平面应用）：

   ```
   /Applications/Unity/Hub/Editor/6000.5.5f1/Unity.app/Contents/MacOS/Unity -projectPath <工程路径> -buildTarget Android
   ```
4. 打开主场景 `Assets/_Skywright/Scenes/Main.unity`。
5. 一键打包：菜单 `Skywright/Build APK`，产物在 `Builds/`。新克隆的工程打包前先删掉 `Library/Bee`（里面有旧的绝对路径）。

## 没有头显时在编辑器里玩

进入运行模式后自动搭一个占位房间（模拟透视画面）。按住鼠标右键拖动 = 转头，鼠标 = 手，左键 = 捏，Q/E R/F Z/C = 转手，滚轮 = 远近，Tab = 换手。F5 重开本关，F6 下一关。

## 可调参数

| 资源 | 内容 |
|---|---|
| `Assets/_Skywright/Resources/InputTuning.asset` | 捏合阈值（4.0 / 5.5 cm 滞回）、抓取半径、吸附角度、对缝距离、手跟丢时间 |
| `Assets/_Skywright/Resources/GameTuning.asset` | 悬停时间、命数、稳住秒数、下沉速度、塔顶高度比例、风力、特殊材质参数 |
| `Assets/_Skywright/Scripts/Runtime/Game/Levels.cs` | 12 关的目标高度和出块袋子 |
| 设置页 | 音乐、音效音量；天花板高度（读不到扫描时用） |

## 工程结构

| 路径 | 内容 |
|---|---|
| `Assets/_Skywright/Scripts/Runtime/Core` | 碎块形状（格子制 1 格 = 5 cm）、材质、网格工具 |
| `Assets/_Skywright/Scripts/Runtime/Game` | 塔（下沉 / 冻结 / 爆发）、抓取、出块、关卡、风、善咒、主流程 |
| `Assets/_Skywright/Scripts/Runtime/Visual` | 布景（井口、标尺罗马柱、火盆、云口）、破顶演出 |
| `Assets/_Skywright/Scripts/Runtime/UI` | 双语文本表、实物化界面（大理石石板 / 铜牌）、游戏流程 |
| `Assets/_Skywright/Scripts/Runtime/Audio` | 音效 / 音乐播放 |
| `Assets/_Skywright/Scripts/Runtime/Sim` | 编辑器模拟手、自动测试机器人（独立物理场景试放） |
| `Assets/_Skywright/Shaders` | 柔光、刻铭、遮挡体、破顶天空、裂纹 |
| `Tools/art` | 碎块 / 布景 Blender 程序化建模与烘焙、贴图生成、字标、天空全景 |
| `Tools/audio` | 程序合成全部音效和音乐（无外部素材） |
| `Docs/进度.md` | 每天做了什么、怎么验证的、踩过的坑 |

素材来源与许可证：音频见 `Assets/_Skywright/Audio/CREDITS.md`（全部程序合成）；字体（思源宋体、Cinzel、GFS Didot、Outfit、思源黑体）均为 SIL OFL，许可证在 `ArtSource/Fonts/`；天空和云的图片由 Tripo banana_pro 生成。

## 真机检查清单（装机后 5～10 分钟逐项打勾）

（待补）
