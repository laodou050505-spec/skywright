// 中英双语（规范第 8 条）：以中文原文为键查英文；语言存在 PlayerPrefs，默认跟系统语言。切换时触发 Changed，所有文字各自重画。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public static class Loc
    {
        const string Key = "sw_lang";
        static int lang = -1;   // 0 中文 1 英文
        public static event Action Changed;
        public static bool En
        {
            get
            {
                if (lang < 0) lang = PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetInt(Key) : (Application.systemLanguage is SystemLanguage.Chinese or SystemLanguage.ChineseSimplified or SystemLanguage.ChineseTraditional ? 0 : 1);
                return lang == 1;
            }
            set { int v = value ? 1 : 0; if (v == lang) return; lang = v; PlayerPrefs.SetInt(Key, v); PlayerPrefs.Save(); Changed?.Invoke(); }
        }
        public static void Toggle() => En = !En;
        public static string T(string zh) => En && Table.TryGetValue(zh, out var e) ? e : zh;
        public static string F(string zh, params object[] args) => string.Format(T(zh), args);
        /// <summary>表里所有中英文 + 数字标点（编辑器烘焙字体图集用）</summary>
        public static string AllText()
        {
            var sb = new System.Text.StringBuilder("0123456789.,:;!?·—-+%/()[]×'\" ");
            foreach (var kv in Table) sb.Append(kv.Key).Append(kv.Value).Append(kv.Value.ToUpperInvariant());
            foreach (var l in Levels.All) sb.Append(l.zh).Append(l.en).Append(l.en.ToUpperInvariant());
            sb.Append("ⅠⅡⅢⅣⅤⅥⅦⅧⅨⅩⅪⅫIVXLC");
            return sb.ToString();
        }

        static readonly Dictionary<string, string> Table = new()
        {
            // 标题 / 署名
            ["筑天"] = "SKYWRIGHT",
            ["Tripo XR 出品"] = "Tripo XR Developers",
            ["叠起古老的石块，顶开你家的天花板"] = "Stack the ancient stones. Break through your ceiling.",
            // 站立提醒
            ["请站着玩"] = "Please play standing",
            ["面前留出一臂宽的空地"] = "Clear an arm's length around you",
            ["我站好了"] = "I'm standing",
            ["坐着也能玩，站起来手更容易够到"] = "You can play seated, but standing makes it easier to reach",
            // 标题按钮
            ["启程"] = "Begin",
            ["无尽"] = "Endless",
            ["设置"] = "Settings",
            ["语言"] = "Language",
            ["通关第十二关后开启"] = "Unlocks after Level 12",
            // 选关
            ["选一层"] = "Choose a tier",
            ["冰块"] = "Ice",
            ["冰块很滑，\n放在平的地方，\n别压在斜面上"] = "Ice is slippery.\nSet it on flat tops,\nnot on a slope",
            ["琥珀块"] = "Amber",
            ["琥珀块落下一秒后，\n会粘住碰到的块；\n压在晃的地方，\n塔就稳了"] = "A second after it\nlands, amber sticks\nto what it touches.\nUse it to steady",
            ["云石"] = "Cloudstone",
            ["云石很轻，\n会慢慢往上浮；\n放在塔的上面，\n别垫在底下"] = "Cloudstone is light\nand floats upward.\nKeep it near the top,\nnot underneath",
            ["铁块"] = "Iron",
            ["铁块很重，\n放在塔的下面，\n塔就更稳"] = "Iron is heavy.\nSet it low in the\ntower to anchor it",
            ["弹簧块"] = "Spring",
            ["落在弹簧块上的块\n会被弹起来；\n别往它上面放，\n冻住它就不弹了"] = "A spring bounces\nwhatever lands on it.\nKeep its top clear -\nor freeze it to stop it",
            ["金球"] = "Golden orb",
            ["把金球放稳，\n就攒下一份能量；\n罗马柱前的符文\n会亮起来"] = "Set a golden orb\nsteady to store\npower: the runes by\nthe column light up",
            ["善咒"] = "Blessings",
            ["捏一下亮起的符文：\n雪花冻住晃的块，\n铅垂扶正歪的块，\n箭头换掉这一块"] = "Pinch a lit rune:\nsnowflake freezes,\nplumb straightens,\narrow swaps a stone",
            ["起风了"] = "Wind!",
            ["风纹从哪边来，\n风就往哪边吹；\n起风时先别放块，\n等风停了再放"] = "Streaks show where\nthe wind comes from.\nHold your stone\nuntil it calms",
            ["雪花符文"] = "Snowflake rune",
            ["罗马柱前亮着雪花符文，\n捏一下，塔顶会动的\n块就被冻住；\n起风前用最好"] = "A snowflake rune glows\nby the column. Pinch it\nto freeze the loose top\nstones - best before wind",
            ["精打细算"] = "Every Stone Counts",
            ["这一层只有 {0} 块，\n云口下面刻着\n还剩几块；\n每一块都要放稳"] = "Only {0} stones\nthis tier - the\ncount is carved\nbelow the cloud",
            ["定数"] = "The Fixed Order",
            ["这一层出块顺序固定；\n看云口旁的预告块，\n提前想好放哪"] = "Stones come in a\nfixed order here.\nWatch the next one\nbeside the cloud",
            ["还剩 {0} 块"] = "{0} left",
            ["再试一次"] = "One more try",
            ["这一层放宽了一点：\n目标矮了一些，\n慢慢来"] = "This tier is eased:\nthe goal is a little\nlower. Take your time",
            ["已到天顶"] = "Sky reached",
            ["封顶"] = "Crown it",
            ["把金色柱头放到塔顶"] = "Set the gold capital on top",
            ["稳住三息，先别放块"] = "Hold steady - no more stones",
            ["塔在晃，等它停下"] = "The tower sways - wait for it",
            ["已登顶"] = "Crowned",
            ["下一层"] = "Next to raise",
            ["尚未开启"] = "Still sealed",
            ["返回"] = "Back",
            ["第 {0} 关"] = "Level {0}",
            ["未开启"] = "Locked",
            // 局内
            ["离开"] = "Leave",
            ["把手抬到眼前"] = "Raise your hands into view",
            ["稳住"] = "Hold steady",
            // 结算
            ["天穹已开"] = "The sky is open",
            ["塔倒了"] = "The tower fell",
            ["下一关"] = "Next",
            ["重来"] = "Retry",
            ["十二层都已登顶"] = "All twelve tiers are crowned",
            ["无尽模式已开启"] = "Endless mode unlocked",
            // 设置
            ["音乐"] = "Music",
            ["音效"] = "Sound",
            ["天花板高度"] = "Ceiling height",
            ["{0} 米"] = "{0} m",
            ["读不到天花板时用这个高度"] = "Used when the ceiling can't be detected",
            // 无尽
            ["高度"] = "Height",
            ["得分"] = "Score",
            ["最高"] = "Best",
            ["最高 {0}"] = "Best {0}",
            ["第 {0} 层天空"] = "Sky layer {0}",
            ["英灵碑"] = "Hall of Heroes",
            ["本局得分 {0}"] = "Score {0}",
            ["用块 {0} / {1}"] = "Stones {0} / {1}",
            ["新纪录"] = "New record",
            // 善咒
            ["冻结"] = "Freeze",
            ["扶正"] = "Straighten",
            ["换块"] = "Swap",
            // 11-26 设置 / 结算
            // 11-26 第 1 关边玩边学
            ["捏住石块"] = "Pinch a stone",
            ["手伸到左边云口，\n拇指和食指指尖\n捏在一起，\n就能拿起石块"] = "Reach the cloud\nmouth on your left.\nTouch thumb and\nindex fingertips\nto pick up a stone",
            ["转动石块"] = "Turn the stone",
            ["捏着石块直接转，\n松手会自动摆正；\n井口上的金色虚影，\n就是落下的样子"] = "Turn the stone in\nyour hand; it squares\nup when you let go.\nThe gold ghost shows\nhow it will land",
            ["对准井口"] = "Aim at the well",
            ["把石块拿到\n中间井口的正上方，\n塔顶会出现金色落点"] = "Hold the stone\nabove the well.\nA golden shadow\nshows where it lands",
            ["放下"] = "Let go",
            ["张开手指，石块落下。\n在井口外张手，\n石块会停在半空，\n等你再来捏"] = "Open your fingers\nto drop it.\nAway from the well\nit waits in the air",
            ["目标"] = "The goal",
            ["右边的罗马柱是进度：\n塔长高一截，它长一节；\n长到柱头，放上金柱头\n稳住三息，就顶破天花板"] = "The column on your\nright is your progress:\nfill it, crown the tower\nwith the gold capital",
            ["累了就歇一歇"] = "Take a break",
            ["用食指戳一下\n右边的“暂停”石，\n时间就停下来，\n塔也不会倒"] = "Tap the PAUSE stone\non your right with\none finger: time stops\nand the tower stays",
        };
    }
}
