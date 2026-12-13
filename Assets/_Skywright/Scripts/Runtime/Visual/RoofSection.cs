// 12-12 斜顶破口的截面（用户：斜顶的时候要像个斜屋顶，砖瓦能掉下来）：
//   从下往上：白灰泥 → 木椽层（往里缩一点，暗木色）→ 望板（薄木板，断口参差）→ 陶瓦（一垄一垄的瓦沿，往洞里探出一点，底面看得到）；
//   顺着坡向的几根椽子在洞口处被折断，断头带着劈裂的木刺伸进洞里。
//   截面轮廓都按 SkyBreak.Edge（和着色器同一条洞口函数），只往天花板里长，不外翻。平顶 / 虚拟天顶不用这个（还是灰泥断面）。
using UnityEngine;
using System.Collections.Generic;

namespace Skywright
{
    public static class RoofSection
    {
        static Material timber, board, tile, tileUnder;
        static Material Lit(string n, Color c, float sm)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = n };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", sm);
            return m;
        }
        public static Material Timber => timber ? timber : timber = Lit("SW_RoofTimber", new Color(0.36f, 0.24f, 0.15f), 0.12f);
        public static Material Board => board ? board : board = Lit("SW_RoofBoard", new Color(0.52f, 0.38f, 0.25f), 0.1f);
        public static Material Tile => tile ? tile : tile = Lit("SW_RoofTile", new Color(0.70f, 0.37f, 0.23f), 0.22f);
        public static Material TileUnder => tileUnder ? tileUnder : tileUnder = Lit("SW_RoofTileUnder", new Color(0.48f, 0.25f, 0.16f), 0.15f);

        /// <summary>材质顺序和 Mesh 的子网格一一对应：灰泥 / 木椽 / 望板 / 瓦（立面）/ 瓦底</summary>
        public static Material[] Mats(Material plaster) => new[] { plaster, Timber, Board, Tile, TileUnder };

        class B
        {
            public readonly List<Vector3> v = new(); public readonly List<Vector3> n = new();
            public readonly List<int>[] t = { new(), new(), new(), new(), new() };
        }

        /// <summary>R = 洞口半径，downL = 本地坐标里的下坡方向（xz 平面），h = 截面总厚度（游戏 0.125 m、封面 0.09 m）</summary>
        public static Mesh Mesh(float R, Vector3 downL, int seg, float h = 0.125f)
        {
            var b = new B(); float s = h / 0.125f;
            // 瓦垄数：沿洞口一圈每 7 cm 一垄
            float ridges = Mathf.Round(2f * Mathf.PI * R / 0.07f);
            System.Func<float, float> kPl = a => 1f;
            System.Func<float, float> kTi = a => 1.03f;
            System.Func<float, float> kBo = a => 1.012f + 0.008f * Mathf.Sin(a * 41f + 0.3f) * Mathf.Sin(a * 17f);
            System.Func<float, float> kTl = a => 0.992f - 0.014f * Mathf.Abs(Mathf.Sin(a * ridges * 0.5f));
            System.Func<float, float> jagPl = a => 0.006f * Mathf.Sin(a * 37f) + 0.004f * Mathf.Sin(a * 91f + 1f) - 0.004f;
            System.Func<float, float> zero = a => 0f;
            float y1 = 0.022f * s, y2 = 0.070f * s, y3 = 0.088f * s, y4 = h;
            Wall(b, 0, R, -0f, y1, kPl, jagPl, zero, seg);
            Wall(b, 1, R, y1, y2, kTi, zero, zero, seg);
            Wall(b, 2, R, y2, y3, kBo, zero, zero, seg);
            Wall(b, 3, R, y3, y4, kTl, zero, a => 0.004f * Mathf.Sin(a * 23f), seg);
            // 朝下露出来的台阶：望板底（比木椽层探进来）、瓦底（比望板再探进来）
            Ledge(b, 2, R, y2, kBo, kTi, seg);
            Ledge(b, 4, R, y3, kTl, kBo, seg);
            // 折断的椽子：沿坡向、横向每 0.36 m 一根，和洞口相交处各留一个断头
            downL.y = 0; if (downL.sqrMagnitude < 1e-6f) downL = Vector3.forward; downL.Normalize();
            var across = Vector3.Cross(Vector3.up, downL);
            var rnd = new System.Random(7);
            for (float off = -0.36f * R / 0.6f; off <= 0.37f * R / 0.6f; off += 0.36f * R / 0.6f)
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    // 解 |across*off + downL*t| = R*Edge(角度)：迭代几次
                    float t = sgn * Mathf.Sqrt(Mathf.Max(0.01f, R * R - off * off));
                    for (int it = 0; it < 4; it++)
                    {
                        var p = across * off + downL * t; float a = Mathf.Atan2(p.z, p.x);
                        float rr = R * SkyBreak.Edge(a) * 1.03f;
                        t = sgn * Mathf.Sqrt(Mathf.Max(0.01f, rr * rr - off * off));
                    }
                    var at = across * off + downL * t;
                    var inward = -downL * sgn;
                    float L = (0.035f + 0.04f * (float)rnd.NextDouble()) * Mathf.Max(0.6f, s);
                    Stub(b, at - inward * 0.02f, inward, across, 0.042f * Mathf.Max(0.7f, s), (y2 - y1) * 0.92f, y1 + (y2 - y1) * 0.04f, L + 0.02f, rnd);
                }
            var m = new Mesh { name = "SW_RoofSection" };
            m.SetVertices(b.v); m.SetNormals(b.n); m.subMeshCount = 5;
            for (int i = 0; i < 5; i++) m.SetTriangles(b.t[i], i);
            m.RecalculateBounds();
            return m;
        }

        static void Wall(B b, int sub, float R, float y0, float y1, System.Func<float, float> k, System.Func<float, float> jagBot, System.Func<float, float> jagTop, int seg)
        {
            int o = b.v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg, e = SkyBreak.Edge(a); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float r = R * e * k(a);
                b.v.Add(d * r + Vector3.up * (y0 + jagBot(a))); b.n.Add(-d);
                b.v.Add(d * r + Vector3.up * (y1 + jagTop(a))); b.n.Add(-d);
            }
            for (int i = 0; i < seg; i++)
            {
                int a0 = o + i * 2, b0 = a0 + 2, c0 = a0 + 3, d0 = a0 + 1;
                if (Vector3.Dot(Vector3.Cross(b.v[b0] - b.v[a0], b.v[c0] - b.v[a0]), b.n[a0]) < 0) b.t[sub].AddRange(new[] { a0, c0, b0, a0, d0, c0 });
                else b.t[sub].AddRange(new[] { a0, b0, c0, a0, c0, d0 });
            }
        }

        /// <summary>水平环带（双面）：本地 y 处、从 kIn 到 kOut 的一圈</summary>
        static void Ledge(B b, int sub, float R, float y, System.Func<float, float> kIn, System.Func<float, float> kOut, int seg)
        {
            for (int side = 0; side < 2; side++)
            {
                int o = b.v.Count; var nn = side == 0 ? Vector3.down : Vector3.up;
                for (int i = 0; i <= seg; i++)
                {
                    float a = Mathf.PI * 2 * i / seg, e = SkyBreak.Edge(a); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    b.v.Add(d * R * e * kIn(a) + Vector3.up * y); b.n.Add(nn);
                    b.v.Add(d * R * e * Mathf.Max(kOut(a), kIn(a) + 0.002f) + Vector3.up * y); b.n.Add(nn);
                }
                for (int i = 0; i < seg; i++)
                {
                    int a0 = o + i * 2, b0 = a0 + 2, c0 = a0 + 3, d0 = a0 + 1;
                    if (Vector3.Dot(Vector3.Cross(b.v[b0] - b.v[a0], b.v[c0] - b.v[a0]), nn) < 0) b.t[sub].AddRange(new[] { a0, c0, b0, a0, d0, c0 });
                    else b.t[sub].AddRange(new[] { a0, b0, c0, a0, c0, d0 });
                }
            }
        }

        /// <summary>断椽头：方木伸出 L，端面四角长短不一（折断），再带两三根细木刺</summary>
        static void Stub(B b, Vector3 at, Vector3 dir, Vector3 side, float w, float hgt, float y0, float L, System.Random rnd)
        {
            float R01() => (float)rnd.NextDouble();
            side = Vector3.Cross(Vector3.up, dir).normalized;
            var up = Vector3.up;
            var basePt = new Vector3(at.x, y0, at.z);
            // 8 个角：后端 4 个齐平，前端 4 个各自长短（断口）
            Vector3 C(float sx, float sy, float len) => basePt + side * (sx * w * 0.5f) + up * (sy * hgt) + dir * len;
            var back = new[] { C(-1, 0, 0), C(1, 0, 0), C(1, 1, 0), C(-1, 1, 0) };
            var front = new[] { C(-1, 0, L * (0.7f + 0.3f * R01())), C(1, 0, L * (0.55f + 0.45f * R01())), C(1, 1, L * (0.6f + 0.4f * R01())), C(-1, 1, L * (0.75f + 0.25f * R01())) };
            Box(b, 1, back, front);
            // 木刺：从断面伸出的细长楔子
            int nSp = 2 + rnd.Next(2);
            for (int i = 0; i < nSp; i++)
            {
                float sx = R01() * 1.6f - 0.8f, sy = 0.15f + R01() * 0.7f;
                var s0 = basePt + side * (sx * w * 0.5f) + up * (sy * hgt) + dir * (L * 0.5f);
                var tipDir = (dir + side * (R01() - 0.5f) * 0.5f + up * (R01() - 0.6f) * 0.5f).normalized;
                float len = L * (0.5f + 0.6f * R01()), ww = w * (0.12f + 0.12f * R01());
                var sd = Vector3.Cross(up, tipDir).normalized; var su = Vector3.Cross(tipDir, sd).normalized;
                var bk = new[] { s0 - sd * ww - su * ww * 0.6f, s0 + sd * ww - su * ww * 0.6f, s0 + sd * ww + su * ww * 0.6f, s0 - sd * ww + su * ww * 0.6f };
                var tip = s0 + tipDir * len;
                var fr = new[] { tip - sd * ww * 0.1f, tip + sd * ww * 0.1f, tip + sd * ww * 0.1f + su * ww * 0.1f, tip - sd * ww * 0.1f + su * ww * 0.1f };
                Box(b, 1, bk, fr);
            }
        }

        /// <summary>六面体（四个后角 + 四个前角，顺序：左下 / 右下 / 右上 / 左上），平直着色、法线朝外</summary>
        static void Box(B b, int sub, Vector3[] k, Vector3[] f)
        {
            var center = Vector3.zero; foreach (var p in k) center += p; foreach (var p in f) center += p; center /= 8f;
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                var nn = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                var mid = (p0 + p1 + p2 + p3) * 0.25f;
                bool flip = Vector3.Dot(nn, mid - center) < 0; if (flip) nn = -nn;
                int o = b.v.Count; b.v.Add(p0); b.v.Add(p1); b.v.Add(p2); b.v.Add(p3); for (int i = 0; i < 4; i++) b.n.Add(nn);
                if (!flip) b.t[sub].AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); else b.t[sub].AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            Quad(k[0], k[1], k[2], k[3]); Quad(f[0], f[3], f[2], f[1]);
            for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Quad(k[i], f[i], f[j], k[j]); }
        }

        static Mesh tileMesh;
        /// <summary>筒瓦（半圆弧、凸面朝本地 +y、沿本地 z 长 8.5 cm、一头略收），带厚度：外弧面 / 内弧面 / 两条长边 / 两个端面</summary>
        public static Mesh TileMesh()
        {
            if (tileMesh) return tileMesh;
            const int arc = 7, len = 3; const float L = 0.085f, r0 = 0.024f, r1 = 0.02f, th = 0.005f;
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 P(int i, int j, bool outer)
            {
                float u = j / (float)len, r = Mathf.Lerp(r0, r1, u) - (outer ? 0f : th), a = Mathf.PI * i / arc;
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r - r0 * 0.5f, (u - 0.5f) * L);
            }
            // 每个小面都做正反两份独立顶点（双面、法线各自朝外），不依赖绕序，也不会被 RecalculateNormals 抵消成 0
            void Q(Vector3 a, Vector3 b2, Vector3 c, Vector3 d)
            {
                int o = v.Count; v.Add(a); v.Add(b2); v.Add(c); v.Add(d); t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
                o = v.Count; v.Add(a); v.Add(b2); v.Add(c); v.Add(d); t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            for (int surf = 0; surf < 2; surf++)
                for (int j = 0; j < len; j++)
                    for (int i = 0; i < arc; i++)
                        Q(P(i, j, surf == 0), P(i + 1, j, surf == 0), P(i + 1, j + 1, surf == 0), P(i, j + 1, surf == 0));
            for (int j = 0; j < len; j++) { Q(P(0, j, true), P(0, j + 1, true), P(0, j + 1, false), P(0, j, false)); Q(P(arc, j, true), P(arc, j + 1, true), P(arc, j + 1, false), P(arc, j, false)); }
            for (int i = 0; i < arc; i++) { Q(P(i, 0, true), P(i + 1, 0, true), P(i + 1, 0, false), P(i, 0, false)); Q(P(i, len, true), P(i + 1, len, true), P(i + 1, len, false), P(i, len, false)); }
            tileMesh = new Mesh { name = "SW_RoofTileMesh" }; tileMesh.SetVertices(v); tileMesh.SetTriangles(t, 0); tileMesh.RecalculateNormals(); tileMesh.RecalculateBounds();
            return tileMesh;
        }
    }
}
