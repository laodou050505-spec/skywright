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

        /// <summary>无尽模式第 stage 层（0 起）：全部形状和材质，有风有善咒；目标高度逐层 +6 cm</summary>
        public static LevelDef Endless(int stage)
        {
            if (all == null) Build();
            var src = all[all.Count - 1];
            var l = new LevelDef { index = -1, zh = "无尽", en = "Endless", targetHeight = 0.34f + 0.05f * stage, wind = true, goldSpells = true };
            l.bag.AddRange(src.bag);
            return l;
        }

        // 11-27 降难度（用户：整体降低、别让玩家卡住）：第 4 关风减半；目标按机器人三种子扫描两轮下调（第 9 关 18 块用完都到不了 → 目标 0.33 → 0.26、给 20 块）；无尽起点 34 cm、每层 +5 cm。
        //   有风的关卡开局送一次冻结（Spells.freeFreeze）。机器人（会躲风、会用冻结）每关 3 个种子都要能过
        static void Build()
        {
            all = new List<LevelDef>();
            LevelDef L(string zh, string en, float h) { var l = new LevelDef { index = all.Count, zh = zh, en = en, targetHeight = h }; all.Add(l); return l; }

            var l1 = L("第一块石头", "First Stone", 0.20f); Basic(l1);
            var l2 = L("横梁", "The Lintel", 0.24f); Basic(l2); l2.bag.Add(new BagItem(Shape.Bar, Mat.Stone, 1));
            var l3 = L("冰", "Ice", 0.25f); Basic(l3); l3.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l3.bag.Add(new BagItem(Shape.ZBrick, Mat.Terra, 1)); l3.bag.Add(new BagItem(Shape.Cube, Mat.Ice, 2));
            var l4 = L("起风了", "Wind Rising", 0.28f); Basic(l4); l4.windScale = 0.5f; l4.bag.Add(new BagItem(Shape.Arch, Mat.Stone, 1)); l4.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l4.bag.Add(new BagItem(Shape.Pillar, Mat.Jade, 2)); l4.wind = true;
            var l5 = L("琥珀", "Amber", 0.29f); Basic(l5); l5.bag.Add(new BagItem(Shape.Corbel, Mat.Stone, 1)); l5.bag.Add(new BagItem(Shape.Column, Mat.Stone, 1)); l5.bag.Add(new BagItem(Shape.Cube, Mat.Glue, 2)); l5.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1));
            var l6 = L("轻与重", "Light and Heavy", 0.29f); Basic(l6); l6.bag.Add(new BagItem(Shape.Stair, Mat.Terra, 1)); l6.bag.Add(new BagItem(Shape.Slab, Mat.Balloon, 1)); l6.bag.Add(new BagItem(Shape.Bar, Mat.Iron, 1)); l6.bag.Add(new BagItem(Shape.Arch, Mat.Stone, 1));
            var l7 = L("弹簧", "Springs", 0.30f); Basic(l7); l7.bag.Add(new BagItem(Shape.Wedge, Mat.Stone, 2)); l7.bag.Add(new BagItem(Shape.Keystone, Mat.Jade, 1)); l7.bag.Add(new BagItem(Shape.Cube, Mat.Spring, 1)); l7.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1));
            var l8 = L("金", "Gold", 0.31f); Basic(l8); l8.bag.Add(new BagItem(Shape.Orb, Mat.Gold, 2)); l8.bag.Add(new BagItem(Shape.Dome, Mat.Terra, 1)); l8.bag.Add(new BagItem(Shape.Column, Mat.Stone, 1)); l8.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l8.goldSpells = true;
            var l9 = L("精打细算", "Every Stone Counts", 0.26f); Basic(l9); l9.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l9.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l9.pieceLimit = 20;
            var l10 = L("定数", "The Fixed Order", 0.24f);
            l10.fixedSequence = new List<(Shape, Mat)> {
                (Shape.Slab, Mat.Stone), (Shape.Cube, Mat.Stone), (Shape.Cube, Mat.Stone), (Shape.Arch, Mat.Stone), (Shape.Wedge, Mat.Terra),
                (Shape.Wedge, Mat.Terra), (Shape.Pillar, Mat.Jade), (Shape.Capital, Mat.Brass), (Shape.LCorner, Mat.Stone), (Shape.LCorner, Mat.Stone), (Shape.Orb, Mat.Gold) };
            var l11 = L("风雪", "Wind and Snow", 0.32f); Basic(l11); l11.bag.Add(new BagItem(Shape.Cube, Mat.Ice, 3)); l11.bag.Add(new BagItem(Shape.Bar, Mat.Ice, 1)); l11.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l11.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l11.wind = true;
            var l12 = L("筑天", "Skywright", 0.35f); Basic(l12, 2);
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
