// 关卡数据（方案第 8 节）。目标高度按“塔的总高度”定（米），和房间高度无关；标尺按比例显示。
// 11-25 按机器人实测重调：一层层往上盖平均每块净涨 2～3 cm，目标定在 10～25 块左右（第 1 关约 6 块）。
// 袋子 = 这一关会出哪些块、各几块；抽完再装（避免连出坏块）。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public struct BagItem { public Shape shape; public Mat mat; public int count; public BagItem(Shape s, Mat m, int c) { shape = s; mat = m; count = c; } }

    public class LevelDef
    {
        public int index;
        public string zh, en;
        public float targetHeight;      // 米
        /// <summary>第三颗星的用块目标（12-11：按目标高度定，约每 3.3 cm 一块）</summary>
        public int Par => fixedSequence != null ? fixedSequence.Count : Mathf.Max(5, Mathf.CeilToInt(targetHeight * 100f / 3.3f));
        public List<BagItem> bag = new();
        public int pieceLimit;          // 0 = 不限
        public bool wind;
        public float windScale = 1f;    // 风力倍数（11-27：第 4 关第一次起风减半，当作风的教学关）
        public bool goldSpells;
        public List<(Shape, Mat)> fixedSequence;   // 第 10 关：固定出块
    }

    public static class Levels
    {
        static List<LevelDef> all;
        public static IReadOnlyList<LevelDef> All { get { if (all == null) Build(); return all; } }
        public static LevelDef Get(int i) => All[Mathf.Clamp(i, 0, All.Count - 1)];

        static readonly Mat[] Looks = { Mat.Stone, Mat.Stone, Mat.Jade, Mat.Terra, Mat.Brass };

        static void Basic(LevelDef l, int k = 1)
        {
            l.bag.Add(new BagItem(Shape.Cube, Mat.Stone, 3 * k));
            l.bag.Add(new BagItem(Shape.Bar, Mat.Terra, 2 * k));
            l.bag.Add(new BagItem(Shape.Slab, Mat.Stone, 1 * k));
            l.bag.Add(new BagItem(Shape.LCorner, Mat.Jade, 2 * k));
        }

        /// <summary>无尽模式（11-27 用户：无尽就是一局到底、一直往上放，放的东西不能和最后一关一样）。
        ///   一局不断：塔每长过一道刻度就“升一层”，云口换一套新石料（五套主题轮换，都不是第 12 关那副全家桶）；
        ///   第 0 层没风，之后有风且一层比一层大（上限 1.3 倍）。</summary>
        public static readonly (string zh, string en)[] EndlessThemes =
        {
            ("玉阶", "Jade Steps"), ("铜与铁", "Bronze and Iron"), ("冰与琥珀", "Ice and Amber"), ("陶拱", "Terracotta Arches"), ("云中金", "Gold in the Clouds"),
        };
        public static string EndlessTheme(int stage, bool en) { var t = EndlessThemes[stage % EndlessThemes.Length]; return en ? t.en : t.zh; }

        public static LevelDef EndlessSeg(int stage)
        {
            var t = EndlessThemes[stage % EndlessThemes.Length];
            var l = new LevelDef { index = -1, zh = t.zh, en = t.en, targetHeight = 1f, goldSpells = true,
                                   wind = stage >= 1, windScale = Mathf.Min(1.3f, 0.5f + 0.12f * (stage - 1)) };
            void A(Shape s, Mat m, int n) => l.bag.Add(new BagItem(s, m, n));
            switch (stage % EndlessThemes.Length)
            {
                case 0: A(Shape.Cube, Mat.Jade, 3); A(Shape.Bar, Mat.Jade, 2); A(Shape.Slab, Mat.Stone, 2); A(Shape.Stair, Mat.Jade, 2); A(Shape.Pillar, Mat.Jade, 2); A(Shape.Keystone, Mat.Jade, 1); break;
                case 1: A(Shape.Bar, Mat.Iron, 2); A(Shape.Cube, Mat.Iron, 2); A(Shape.Slab, Mat.Iron, 1); A(Shape.Column, Mat.Brass, 2); A(Shape.Capital, Mat.Brass, 2); A(Shape.Corbel, Mat.Brass, 1); A(Shape.Cube, Mat.Stone, 2); break;
                case 2: A(Shape.Slab, Mat.Ice, 2); A(Shape.Bar, Mat.Ice, 2); A(Shape.Pillar, Mat.Ice, 1); A(Shape.LCorner, Mat.Glue, 2); A(Shape.Cube, Mat.Glue, 2); A(Shape.Cube, Mat.Stone, 2); break;
                case 3: A(Shape.Arch, Mat.Terra, 2); A(Shape.Dome, Mat.Terra, 1); A(Shape.Wedge, Mat.Terra, 2); A(Shape.ZBrick, Mat.Terra, 2); A(Shape.Bar, Mat.Terra, 2); A(Shape.Cube, Mat.Stone, 2); A(Shape.Keystone, Mat.Terra, 1); break;
                default: A(Shape.Slab, Mat.Balloon, 1); A(Shape.Cube, Mat.Balloon, 1); A(Shape.Cube, Mat.Spring, 1); A(Shape.Orb, Mat.Gold, 2); A(Shape.Cube, Mat.Stone, 3); A(Shape.Bar, Mat.Stone, 2); A(Shape.LCorner, Mat.Jade, 1); break;
            }
            return l;
        }

        // 12-12 用户：每关要叠的块再多一些、整体再难一点 → 先试 +4～6 cm，机器人扫描在 30 cm 以上大面积塌顶（第 2、3 关 1/3）→ 改为在 12-11 基础上 +2 cm 左右（第 1 关 0.22、第 9 关 0.29 / 24 块、第 10 关 0.26 固定 15 块、第 12 关 0.36；第 2、6、7 关扫描 1/3 → 再各降 1 cm），另加封顶那一枚柱头。
        // 12-11 PICO 测试反馈“玩了几关感觉偏简单”：第 2 关 +1 cm、第 3～12 关各 +2 cm（教学的第 1 关不动），另加三颗星（Par）给会玩的人追。扫描后第 9 关 0.27 / 22 块（0.28 / 20 块时 1/3）、第 10 关固定顺序退回 0.24（+2 cm 时 0/3）。
        // 11-28 改回三条命后再扫（机器人三种子：7 关 0/3、8、11、12 关 1/3）→ 7 0.30→0.25（弹簧第一次出现，0.27 时仍 1/3）、8 0.31→0.28、11 0.32→0.29、12 0.35→0.32。
        // 11-27 降难度（用户：整体降低、别让玩家卡住）：第 4 关风减半；目标按机器人三种子扫描两轮下调（第 9 关 18 块用完都到不了 → 目标 0.33 → 0.26、给 20 块）；无尽起点 34 cm、每层 +5 cm。
        //   有风的关卡开局送一次冻结（Spells.freeFreeze）。机器人（会躲风、会用冻结）每关 3 个种子都要能过
        static void Build()
        {
            all = new List<LevelDef>();
            LevelDef L(string zh, string en, float h) { var l = new LevelDef { index = all.Count, zh = zh, en = en, targetHeight = h }; all.Add(l); return l; }

            var l1 = L("第一块石头", "First Stone", 0.22f); Basic(l1);
            var l2 = L("横梁", "The Lintel", 0.26f); Basic(l2); l2.bag.Add(new BagItem(Shape.Bar, Mat.Stone, 1));
            var l3 = L("冰", "Ice", 0.29f); Basic(l3); l3.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l3.bag.Add(new BagItem(Shape.ZBrick, Mat.Terra, 1)); l3.bag.Add(new BagItem(Shape.Cube, Mat.Ice, 2));
            var l4 = L("起风了", "Wind Rising", 0.32f); Basic(l4); l4.windScale = 0.5f; l4.bag.Add(new BagItem(Shape.Arch, Mat.Stone, 1)); l4.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l4.bag.Add(new BagItem(Shape.Pillar, Mat.Jade, 2)); l4.wind = true;
            var l5 = L("琥珀", "Amber", 0.33f); Basic(l5); l5.bag.Add(new BagItem(Shape.Corbel, Mat.Stone, 1)); l5.bag.Add(new BagItem(Shape.Column, Mat.Stone, 1)); l5.bag.Add(new BagItem(Shape.Cube, Mat.Glue, 2)); l5.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1));
            var l6 = L("轻与重", "Light and Heavy", 0.32f); Basic(l6); l6.bag.Add(new BagItem(Shape.Stair, Mat.Terra, 1)); l6.bag.Add(new BagItem(Shape.Slab, Mat.Balloon, 1)); l6.bag.Add(new BagItem(Shape.Bar, Mat.Iron, 1)); l6.bag.Add(new BagItem(Shape.Arch, Mat.Stone, 1));
            var l7 = L("弹簧", "Springs", 0.28f); Basic(l7); l7.bag.Add(new BagItem(Shape.Wedge, Mat.Stone, 2)); l7.bag.Add(new BagItem(Shape.Keystone, Mat.Jade, 1)); l7.bag.Add(new BagItem(Shape.Cube, Mat.Spring, 1)); l7.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1));
            var l8 = L("金", "Gold", 0.32f); Basic(l8); l8.bag.Add(new BagItem(Shape.Orb, Mat.Gold, 2)); l8.bag.Add(new BagItem(Shape.Dome, Mat.Terra, 1)); l8.bag.Add(new BagItem(Shape.Column, Mat.Stone, 1)); l8.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l8.goldSpells = true;
            var l9 = L("精打细算", "Every Stone Counts", 0.29f); Basic(l9); l9.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l9.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l9.pieceLimit = 24;
            var l10 = L("定数", "The Fixed Order", 0.26f);
            l10.fixedSequence = new List<(Shape, Mat)> {
                (Shape.Slab, Mat.Stone), (Shape.Cube, Mat.Stone), (Shape.Cube, Mat.Stone), (Shape.Arch, Mat.Stone), (Shape.Wedge, Mat.Terra),
                (Shape.Wedge, Mat.Terra), (Shape.Bar, Mat.Terra), (Shape.Cube, Mat.Stone), (Shape.Pillar, Mat.Jade), (Shape.Capital, Mat.Brass),
                (Shape.LCorner, Mat.Stone), (Shape.LCorner, Mat.Stone), (Shape.Slab, Mat.Stone), (Shape.Cube, Mat.Stone), (Shape.Orb, Mat.Gold) };
            var l11 = L("风雪", "Wind and Snow", 0.33f); Basic(l11); l11.bag.Add(new BagItem(Shape.Cube, Mat.Ice, 3)); l11.bag.Add(new BagItem(Shape.Bar, Mat.Ice, 1)); l11.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l11.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l11.wind = true;
            var l12 = L("筑天", "Skywright", 0.36f); Basic(l12, 2);
            foreach (var s in new[] { Shape.ZBrick, Shape.Pillar, Shape.Column, Shape.Capital, Shape.Corbel, Shape.Arch, Shape.Stair, Shape.Wedge, Shape.Keystone, Shape.Dome })
                l12.bag.Add(new BagItem(s, Looks[(int)s % Looks.Length], 1));
            l12.bag.Add(new BagItem(Shape.Cube, Mat.Ice, 1)); l12.bag.Add(new BagItem(Shape.Cube, Mat.Glue, 1)); l12.bag.Add(new BagItem(Shape.Orb, Mat.Gold, 2));
            l12.wind = true; l12.goldSpells = true;
        }
    }

    /// <summary>出块袋子：洗一副牌，抽完再洗</summary>
    public class Bag
    {
        readonly LevelDef level; readonly List<(Shape, Mat)> deck = new(); readonly System.Random rng; int seqIndex;
        public Bag(LevelDef l, int seed) { level = l; rng = new System.Random(seed); }
        public (Shape, Mat) Next()
        {
            if (level.fixedSequence != null) return level.fixedSequence[seqIndex++ % level.fixedSequence.Count];
            if (deck.Count == 0) Refill();
            var x = deck[0]; deck.RemoveAt(0); return x;
        }
        public (Shape, Mat) Peek()
        {
            if (level.fixedSequence != null) return level.fixedSequence[seqIndex % level.fixedSequence.Count];
            if (deck.Count == 0) Refill();
            return deck[0];
        }
        void Refill()
        {
            foreach (var b in level.bag) for (int i = 0; i < b.count; i++) deck.Add((b.shape, b.mat));
            for (int i = deck.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (deck[i], deck[j]) = (deck[j], deck[i]); }
        }
    }
}
