// 界面资源表（Resources/UIArt.asset，菜单 Skywright/Import UI 生成）：TMP 字体（中文思源宋体、英文 Cinzel、署名 Outfit + 思源黑体）、
// 标题字标、Tripo 标志、脚印 / 地球图标。全部是开源字体（OFL），打包进游戏。
using TMPro;
using UnityEngine;

namespace Skywright
{
    public class UIArt : ScriptableObject
    {
        public TMP_FontAsset fontZh, fontEn, fontBrandEn, fontBrandZh;
        public Texture2D wordmarkZh, wordmarkZhN, wordmarkEn, wordmarkEnN;
        public Texture2D tripoLogo, footprint, globe;
        public Texture2D tutPinch, tutTwist, tutDrop, tutTap, tutGoal, tutWind, tutLimit, tutOrder;   // 11-27 第 1 关教学碑上的手势图示（白色蒙版，Tools/art/tutorial_icons.py）
        static UIArt cached; static bool tried;
        public static UIArt I { get { if (!cached && !tried) { tried = true; cached = Resources.Load<UIArt>("UIArt"); } return cached; } }
    }
}
