// 关卡数据（方案第 8 节）。目标高度按“塔的总高度”定（米），和房间高度无关；标尺按比例显示。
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

        static void Build()
        {
            all = new List<LevelDef>();
            LevelDef L(string zh, string en, float h) { var l = new LevelDef { index = all.Count, zh = zh, en = en, targetHeight = h }; all.Add(l); return l; }

            var l1 = L("第一块石头", "First Stone", 0.22f); Basic(l1);
            var l2 = L("横梁", "The Lintel", 0.30f); Basic(l2); l2.bag.Add(new BagItem(Shape.Bar, Mat.Stone, 1));
            var l3 = L("冰", "Ice", 0.36f); Basic(l3); l3.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l3.bag.Add(new BagItem(Shape.ZBrick, Mat.Terra, 1)); l3.bag.Add(new BagItem(Shape.Cube, Mat.Ice, 2));
            var l4 = L("起风了", "Wind Rising", 0.42f); Basic(l4); l4.bag.Add(new BagItem(Shape.Arch, Mat.Stone, 1)); l4.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l4.bag.Add(new BagItem(Shape.Pillar, Mat.Jade, 2)); l4.wind = true;
            var l5 = L("琥珀", "Amber", 0.48f); Basic(l5); l5.bag.Add(new BagItem(Shape.Corbel, Mat.Stone, 1)); l5.bag.Add(new BagItem(Shape.Column, Mat.Stone, 1)); l5.bag.Add(new BagItem(Shape.Cube, Mat.Glue, 2)); l5.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1));
            var l6 = L("轻与重", "Light and Heavy", 0.54f); Basic(l6); l6.bag.Add(new BagItem(Shape.Stair, Mat.Terra, 1)); l6.bag.Add(new BagItem(Shape.Slab, Mat.Balloon, 1)); l6.bag.Add(new BagItem(Shape.Bar, Mat.Iron, 1)); l6.bag.Add(new BagItem(Shape.Arch, Mat.Stone, 1));
            var l7 = L("弹簧", "Springs", 0.58f); Basic(l7); l7.bag.Add(new BagItem(Shape.Wedge, Mat.Stone, 2)); l7.bag.Add(new BagItem(Shape.Keystone, Mat.Jade, 1)); l7.bag.Add(new BagItem(Shape.Cube, Mat.Spring, 1)); l7.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1));
            var l8 = L("金", "Gold", 0.62f); Basic(l8); l8.bag.Add(new BagItem(Shape.Orb, Mat.Gold, 2)); l8.bag.Add(new BagItem(Shape.Dome, Mat.Terra, 1)); l8.bag.Add(new BagItem(Shape.Column, Mat.Stone, 1)); l8.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l8.goldSpells = true;
            var l9 = L("精打细算", "Every Stone Counts", 0.55f); Basic(l9); l9.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l9.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l9.pieceLimit = 16;
            var l10 = L("定数", "The Fixed Order", 0.40f);
            l10.fixedSequence = new List<(Shape, Mat)> {
                (Shape.Slab, Mat.Stone), (Shape.Cube, Mat.Stone), (Shape.Cube, Mat.Stone), (Shape.Arch, Mat.Stone), (Shape.Wedge, Mat.Terra),
                (Shape.Wedge, Mat.Terra), (Shape.Pillar, Mat.Jade), (Shape.Capital, Mat.Brass), (Shape.LCorner, Mat.Stone), (Shape.LCorner, Mat.Stone), (Shape.Orb, Mat.Gold) };
            var l11 = L("风雪", "Wind and Snow", 0.66f); Basic(l11); l11.bag.Add(new BagItem(Shape.Cube, Mat.Ice, 3)); l11.bag.Add(new BagItem(Shape.Bar, Mat.Ice, 1)); l11.bag.Add(new BagItem(Shape.Capital, Mat.Brass, 1)); l11.bag.Add(new BagItem(Shape.Pillar, Mat.Stone, 2)); l11.wind = true;
            var l12 = L("筑天", "Skywright", 0.80f); Basic(l12, 2);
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
