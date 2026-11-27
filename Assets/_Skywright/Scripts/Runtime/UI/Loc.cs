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
            ["已到天顶"] = "Sky reached",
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
            ["捏着石块拧一下手腕，\n它会自己转 90°。\n左右拧、前后翻、\n水平转都可以；\n手腕回正不会转回去"] = "Pinch, then give\nyour wrist a twist:\nthe stone turns 90°.\nTwist, tilt or spin.\nTurning back is free",
            ["对准井口"] = "Aim at the well",
            ["把石块拿到\n中间井口的正上方，\n塔顶会出现金色落点"] = "Hold the stone\nabove the well.\nA golden shadow\nshows where it lands",
            ["放下"] = "Let go",
            ["张开手指，石块落下。\n在井口外张手，\n石块会停在半空，\n等你再来捏"] = "Open your fingers\nto drop it.\nAway from the well\nit waits in the air",
            ["目标"] = "The goal",
            ["一块块往上叠，\n叠到右边罗马柱的高度；\n塔稳住 3 秒，\n就会顶破天花板"] = "Stack up to the\nheight of the column\non your right.\nHold 3 seconds\nto break the sky",
            ["累了就歇一歇"] = "Take a break",
            ["伸出食指，\n戳一下右边的\n“暂停”石，\n时间会停下来，\n塔也不会倒"] = "Tap the PAUSE\nstone on your right\nwith one finger:\ntime stops and\nthe tower stays",
        };
    }
}
