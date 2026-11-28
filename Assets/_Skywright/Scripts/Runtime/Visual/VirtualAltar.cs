// 虚拟桌（11-28 用户：没有真桌子时是虚拟桌，要设计、和游戏风格一致）：一座古希腊大理石祭坛（bomos）。
// 按真实祭坛的构造从下往上建：两级台阶底座 + 圆线脚 → 坛身（四面凹进去的嵌板、四角略凸的壁柱、前后嵌板中间各一枚金太阳）
//   → 金色回纹饰带 → 出挑的檐口（几道线脚）→ 顶面（挖出井口，井圈模型盖住洞口边）。
// 坛身是实心的：井身和往下沉的塔都藏在里面，不需要真桌子那套“只写深度”的遮挡体。
// 卡拉拉大理石用游戏里同一张可平铺大理石贴图（标尺柱同款），金用 UIKit.Gold。所有面都带贴图坐标（按朝向平面投影）。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public static class VirtualAltar
    {
        /// <summary>顶面尺寸（米）：宽 1.0（左右）× 深 0.64（前后）。火盆、标尺、井口都摆得下</summary>
        public static readonly Vector2 TopSize = new(1.0f, 0.64f);

        /// <summary>几何体积累器：平面投影贴图坐标、每个四边形独立顶点（石雕的硬边）</summary>
        public class Geo
        {
            public readonly List<Vector3> v = new(); public readonly List<Vector2> uv = new(); public readonly List<int> t = new();
            public float uvScale = 1.4f;
            Vector2 UV(Vector3 p, Vector3 n)
            {
                var a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                if (a.y >= a.x && a.y >= a.z) return new Vector2(p.x, p.z) * uvScale;
                if (a.x >= a.z) return new Vector2(p.z, p.y) * uvScale;
                return new Vector2(p.x, p.y) * uvScale;
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                int i = v.Count; var n = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, outward) < 0) { (b, d) = (d, b); n = -n; }
                foreach (var p in new[] { a, b, c, d }) { v.Add(p); uv.Add(UV(p, n)); }
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                int i = v.Count; var n = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, outward) < 0) { (b, c) = (c, b); n = -n; }
                foreach (var p in new[] { a, b, c }) { v.Add(p); uv.Add(UV(p, n)); }
                t.AddRange(new[] { i, i + 1, i + 2 });
            }
            /// <summary>轴对齐长方体（六个面，可选不要底面）</summary>
            public void Box(Vector3 c, Vector3 s, bool bottom = false)
            {
                var h = s * 0.5f;
                Vector3 P(int x, int y, int z) => c + new Vector3(h.x * x, h.y * y, h.z * z);
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), Vector3.up);
                if (bottom) Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), Vector3.down);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), Vector3.back);
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Vector3.forward);
                Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), Vector3.left);
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.right);
            }
            /// <summary>沿矩形一圈扫一条截面线（点 = (向外偏移, 高)）：线脚 / 台阶 / 檐口。四个角斜接</summary>
            public void Sweep(float hx, float hz, Vector2[] prof)
            {
                for (int k = 0; k + 1 < prof.Length; k++)
                {
                    Vector2 p0 = prof[k], p1 = prof[k + 1];
                    var c0 = Corners(hx + p0.x, hz + p0.x, p0.y); var c1 = Corners(hx + p1.x, hz + p1.x, p1.y);
                    for (int s = 0; s < 4; s++)
                    {
                        var a = c0[s]; var b = c0[(s + 1) % 4]; var c = c1[(s + 1) % 4]; var d = c1[s];
                        var mid = (a + b) * 0.5f; var o = new Vector3(mid.x, 0, mid.z).normalized;
                        // 截面线的法线 = (dy, −dx)：往上走 → 朝外，往里收的水平段 → 朝上，往外挑的段 → 朝下（檐口底面）
                        var nP = new Vector2(p1.y - p0.y, -(p1.x - p0.x));
                        var outward = o * nP.x + Vector3.up * nP.y;
                        Quad(a, b, c, d, outward);
                    }
                }
            }
            static Vector3[] Corners(float hx, float hz, float y) => new[] { new Vector3(-hx, y, -hz), new Vector3(hx, y, -hz), new Vector3(hx, y, hz), new Vector3(-hx, y, hz) };
            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }

        static Material marble, marbleDark;
        public static Material Marble(PropArt A)
        {
            if (marble) return marble;
            marble = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_AltarMarble" };
            marble.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.86f)); marble.SetFloat("_Smoothness", 0.45f);
            if (A && A.marbleTile) { marble.SetTexture("_BaseMap", A.marbleTile); marble.SetTexture("_BumpMap", A.marbleTileN); marble.EnableKeyword("_NORMALMAP"); marble.SetFloat("_BumpScale", 0.6f); }
            return marble;
        }
        static Material MarbleDark(PropArt A)
        {
            if (marbleDark) return marbleDark;
            marbleDark = new Material(Marble(A)) { name = "SW_AltarMarblePanel" };
            marbleDark.SetColor("_BaseColor", new Color(0.86f, 0.82f, 0.76f));   // 嵌板底略暗：凹进去的感觉（没有环境光遮蔽时补一点）
            return marbleDark;
        }

        /// <summary>在 parent 下建一座祭坛：顶面中心在 top（世界坐标），正面朝 −forward（朝玩家）。holeR = 井口半径</summary>
        public static Transform Build(Transform parent, Vector3 top, Quaternion facing, float holeR, PropArt A)
        {
            float H = top.y, hx = TopSize.x / 2, hz = TopSize.y / 2;
            var root = new GameObject("VirtualAltar").transform; root.SetParent(parent, false);
            root.SetPositionAndRotation(new Vector3(top.x, 0, top.z), facing);

            var g = new Geo();      // 大理石
            var gp = new Geo();     // 嵌板底（略暗的大理石）
            var gold = new Geo();   // 金饰
            // ① 底座：两级台阶 + 圆线脚（坛身比顶面每边收 4 cm）
            float bx = hx - 0.04f, bz = hz - 0.04f;
            g.Sweep(bx, bz, new[] { new Vector2(0.050f, 0f), new Vector2(0.050f, 0.045f), new Vector2(0.032f, 0.045f), new Vector2(0.032f, 0.080f), new Vector2(0.018f, 0.080f),
                                    new Vector2(0.024f, 0.088f), new Vector2(0.026f, 0.097f), new Vector2(0.022f, 0.106f), new Vector2(0.012f, 0.112f), new Vector2(0f, 0.114f) });
            float y0 = 0.114f, y1 = H - 0.135f;   // 坛身上下
            // ② 坛身：四个面各一块凹进去 1.5 cm 的嵌板，四角壁柱（宽 7 cm，凸出 0.8 cm）
            const float pil = 0.07f, inset = 0.015f, frame = 0.035f;
            void Face(Vector3 o, Vector3 right, float halfW)   // o = 这一面的中心（面上），right = 面上水平向右，外法线 = o 的水平方向
            {
                var n = new Vector3(o.x, 0, o.z).normalized; float ym = (y0 + y1) / 2, hh = (y1 - y0) / 2;
                Vector3 P(float x, float y, float d = 0) => new Vector3(o.x, 0, o.z) + right * x + Vector3.up * y - n * d;
                float px = halfW - pil, ix = px - frame, iy0 = y0 + frame, iy1 = y1 - frame;
                // 外框（嵌板四周的平面）
                g.Quad(P(-px, y0), P(px, y0), P(px, iy0), P(-px, iy0), n);
                g.Quad(P(-px, iy1), P(px, iy1), P(px, y1), P(-px, y1), n);
                g.Quad(P(-px, iy0), P(-ix, iy0), P(-ix, iy1), P(-px, iy1), n);
                g.Quad(P(ix, iy0), P(px, iy0), P(px, iy1), P(ix, iy1), n);
                // 嵌板四壁（斜进去）+ 底
                g.Quad(P(-ix, iy0), P(ix, iy0), P(ix - 0.008f, iy0 + 0.008f, inset), P(-ix + 0.008f, iy0 + 0.008f, inset), Vector3.up);
                g.Quad(P(-ix, iy1), P(ix, iy1), P(ix - 0.008f, iy1 - 0.008f, inset), P(-ix + 0.008f, iy1 - 0.008f, inset), Vector3.down);
                g.Quad(P(-ix, iy0), P(-ix + 0.008f, iy0 + 0.008f, inset), P(-ix + 0.008f, iy1 - 0.008f, inset), P(-ix, iy1), right);
                g.Quad(P(ix, iy0), P(ix - 0.008f, iy0 + 0.008f, inset), P(ix - 0.008f, iy1 - 0.008f, inset), P(ix, iy1), -right);
                gp.Quad(P(-ix + 0.008f, iy0 + 0.008f, inset), P(ix - 0.008f, iy0 + 0.008f, inset), P(ix - 0.008f, iy1 - 0.008f, inset), P(-ix + 0.008f, iy1 - 0.008f, inset), n);
                // 嵌板里一道细金线框（离嵌板边 2.5 cm）
                float gx = ix - 0.033f, gy0 = iy0 + 0.033f, gy1 = iy1 - 0.033f, w = 0.004f, dd = inset - 0.0015f;
                gold.Quad(P(-gx, gy0, dd), P(gx, gy0, dd), P(gx, gy0 + w, dd), P(-gx, gy0 + w, dd), n);
                gold.Quad(P(-gx, gy1 - w, dd), P(gx, gy1 - w, dd), P(gx, gy1, dd), P(-gx, gy1, dd), n);
                gold.Quad(P(-gx, gy0, dd), P(-gx + w, gy0, dd), P(-gx + w, gy1, dd), P(-gx, gy1, dd), n);
                gold.Quad(P(gx - w, gy0, dd), P(gx, gy0, dd), P(gx, gy1, dd), P(gx - w, gy1, dd), n);
                _ = ym; _ = hh;
            }
            Face(new Vector3(0, 0, -bz), Vector3.right, bx);    // 正面（朝玩家）
            Face(new Vector3(0, 0, bz), Vector3.left, bx);      // 背面
            Face(new Vector3(-bx, 0, 0), Vector3.back, bz);     // 左
            Face(new Vector3(bx, 0, 0), Vector3.forward, bz);   // 右
            // 四角壁柱：比坛身凸出 0.8 cm，上下各一道柱头 / 柱础小线脚
            foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                var c = new Vector3(sx * (bx - pil / 2 + 0.008f), (y0 + y1) / 2, sz * (bz - pil / 2 + 0.008f));
                g.Box(c, new Vector3(pil, y1 - y0, pil));
                g.Box(new Vector3(c.x, y1 - 0.012f, c.z), new Vector3(pil + 0.014f, 0.024f, pil + 0.014f));
                g.Box(new Vector3(c.x, y0 + 0.012f, c.z), new Vector3(pil + 0.014f, 0.024f, pil + 0.014f));
            }
            // ③ 回纹饰带：坛身顶上 5 cm 高、底色大理石，金色回纹凸出 2 mm
            float fy0 = y1, fy1 = y1 + 0.05f;
            g.Sweep(bx + 0.004f, bz + 0.004f, new[] { new Vector2(0f, fy0), new Vector2(0f, fy1) });
            Meander(gold, bx + 0.004f, bz + 0.004f, fy0 + 0.006f, fy1 - 0.006f);
            // ④ 檐口：几道线脚往外出挑到顶面尺寸，顶面在 H
            float ex = hx - bx;   // 出挑总量（4 cm）
            g.Sweep(bx, bz, new[] { new Vector2(0.004f, fy1), new Vector2(0.012f, fy1 + 0.006f), new Vector2(0.016f, fy1 + 0.014f), new Vector2(0.016f, fy1 + 0.020f),
                                    new Vector2(0.026f, fy1 + 0.028f), new Vector2(ex - 0.004f, fy1 + 0.040f), new Vector2(ex, fy1 + 0.046f), new Vector2(ex, H - 0.012f),
                                    new Vector2(ex - 0.003f, H - 0.006f), new Vector2(ex - 0.008f, H) });
            gold.Sweep(bx + ex - 0.001f, bz + ex - 0.001f, new[] { new Vector2(0f, H - 0.030f), new Vector2(0.0015f, H - 0.030f), new Vector2(0.0015f, H - 0.024f), new Vector2(0f, H - 0.024f) });
            // ⑤ 顶面：矩形挖掉井口
            TopWithHole(g, hx - 0.008f, hz - 0.008f, H, holeR);

            Part(root, "Marble", g.ToMesh("SW_AltarMarble"), Marble(A), true);
            Part(root, "Panels", gp.ToMesh("SW_AltarPanels"), MarbleDark(A), false);
            Part(root, "Gold", gold.ToMesh("SW_AltarGold"), UIKit.Gold, false);
            // 前后嵌板中间各一枚金太阳（和选关通关的金太阳同款）
            var sunM = UIKit.Gold;
            foreach (var (z, yaw) in new[] { (-bz + 0.010f, 0f), (bz - 0.010f, 180f) })
            {
                var s = UIKit.Sun(root, "Sun", new Vector3(0, (y0 + y1) / 2, z), 0.045f, 0.008f, sunM);
                if (s) s.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            }
            return root;
        }

        static void Part(Transform root, string name, Mesh m, Material mat, bool shadow)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>回纹（希腊钥匙纹）：上下两道金边 + 每 5 cm 一个钩形，沿矩形四边连续走一圈。线宽 4 mm、凸出 2 mm</summary>
        static void Meander(Geo gold, float hx, float hz, float ya, float yb)
        {
            const float unit = 0.05f, w = 0.004f, proud = 0.002f;
            float h = yb - ya;
            var corners = new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
            for (int s = 0; s < 4; s++)
            {
                var a = corners[s]; var b = corners[(s + 1) % 4]; var dir = (b - a).normalized; float len = (b - a).magnitude;
                var n = Vector3.Cross(Vector3.up, dir).normalized;   // 顺时针走 → 朝外
                if (Vector3.Dot(n, (a + b) * 0.5f) < 0) n = -n;
                Vector3 P(float x, float y) => a + dir * x + Vector3.up * y + n * proud;
                void Bar(float x0, float y0, float x1, float y1)   // 一段线（水平或竖直），厚 w
                {
                    float lx = Mathf.Min(x0, x1) - (y0 == y1 ? 0 : w / 2), rx = Mathf.Max(x0, x1) + (y0 == y1 ? 0 : w / 2);
                    float ly = Mathf.Min(y0, y1) - (x0 == x1 ? 0 : w / 2), ry = Mathf.Max(y0, y1) + (x0 == x1 ? 0 : w / 2);
                    gold.Quad(P(lx, ly), P(rx, ly), P(rx, ry), P(lx, ry), n);
                    // 侧面（凸出的厚度）
                    var back = -n * proud;
                    gold.Quad(P(lx, ry), P(rx, ry), P(rx, ry) + back, P(lx, ry) + back, Vector3.up);
                    gold.Quad(P(lx, ly), P(rx, ly), P(rx, ly) + back, P(lx, ly) + back, Vector3.down);
                }
                Bar(0, ya + w / 2, len, ya + w / 2);   // 下边
                Bar(0, yb - w / 2, len, yb - w / 2);   // 上边
                int count = Mathf.Max(1, Mathf.FloorToInt(len / unit)); float u = len / count;
                for (int i = 0; i < count; i++)
                {
                    float x = i * u;
                    float yl = ya + w, yt = yb - w, k0 = x + u * 0.15f, k1 = x + u * 0.75f, k2 = x + u * 0.45f;
                    float ytop = yl + (yt - yl) * 0.78f, ymid = yl + (yt - yl) * 0.38f;
                    Bar(k0, yl, k0, ytop);       // 从下边立起
                    Bar(k0, ytop, k1, ytop);     // 横过去
                    Bar(k1, ytop, k1, ymid);     // 往下
                    Bar(k1, ymid, k2, ymid);     // 往回勾
                }
            }
        }

        /// <summary>顶面：矩形（半宽 hx、半深 hz）中间挖一个半径 r 的圆洞（扇形三角剖分，和桌面遮挡体同一种）</summary>
        static void TopWithHole(Geo g, float hx, float hz, float y, float r)
        {
            var angs = new List<float>();
            for (int i = 0; i < 96; i++) angs.Add(Mathf.PI * 2 * i / 96);
            foreach (var (x, z) in new[] { (hx, hz), (-hx, hz), (-hx, -hz), (hx, -hz) }) { float a = Mathf.Atan2(z, x); angs.Add(a < 0 ? a + Mathf.PI * 2 : a); }
            angs.Sort();
            Vector3 Rect(float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); float k = Mathf.Min(Mathf.Abs(c) > 1e-5f ? hx / Mathf.Abs(c) : 1e9f, Mathf.Abs(s) > 1e-5f ? hz / Mathf.Abs(s) : 1e9f); return new Vector3(c * k, y, s * k); }
            for (int i = 0; i < angs.Count; i++)
            {
                float a0 = angs[i], a1 = angs[(i + 1) % angs.Count];
                g.Quad(new Vector3(Mathf.Cos(a0) * r, y, Mathf.Sin(a0) * r), new Vector3(Mathf.Cos(a1) * r, y, Mathf.Sin(a1) * r), Rect(a1), Rect(a0), Vector3.up);
            }
        }
    }
}
