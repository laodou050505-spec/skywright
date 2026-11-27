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
            ["伸手到云口，用拇指和食指\n捏住刚落下的石块"] = "Reach to the cloud mouth and\npinch the stone with thumb and index",
            ["转动石块"] = "Turn the stone",
            ["像拧门把手那样转手腕：侧翻\n像拧旋钮那样水平转：转向\n每次 90°，转过一半就会吸过去"] = "Twist like a door handle: tip it over\nTurn like a dial: spin it around\n90° steps - past halfway it snaps",
            ["对准井口"] = "Aim at the well",
            ["把石块拿到井口正上方\n塔顶会出现金色的落点"] = "Hold the stone above the well\nA golden shadow marks where it lands",
            ["放下"] = "Let go",
            ["张开手指，石块落到落点上\n在井口外松手，石块会停在半空，\n可以换个手势再捏"] = "Open your fingers to drop it\nLet go away from the well and it floats,\nso you can re-grip and turn further",
            ["目标"] = "The goal",
            ["一块块叠高，直到罗马柱标尺长到顶\n塔稳住 3 秒，就会顶破天花板"] = "Stack until the column gauge is complete\nHold steady for 3 seconds\nand the tower breaks the ceiling",
            ["累了就歇一歇"] = "Take a break",
            ["伸出食指，戳一下右前方的“暂停”石，\n时间会停下来，塔也不会倒"] = "Tap the PAUSE stone on your right\nwith one finger - time stops, the tower stays put",
        };
    }
}
