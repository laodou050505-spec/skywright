// 程序化网格工具：拼盒子、挤出截面（凹多边形耳切三角化）、圆柱、球、半球。
// 碎块白模和碰撞用的凸包都从这里出，尺寸和 Blender 白模图（概念图 06～08）一致。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public class MeshKit
    {
        readonly List<Vector3> v = new();
        readonly List<Vector3> n = new();
        readonly List<int> t = new();

        /// <summary>加一个三角形（平面着色）。outward 用来校正绕序：Unity 正面 = Cross(b-a, c-a) 指向观察者。</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            var nn = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(nn, outward) < 0) { (b, c) = (c, b); nn = -nn; }
            nn.Normalize();
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(nn); n.Add(nn); n.Add(nn);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// <summary>加一个带逐顶点法线的三角形（光滑面用）。</summary>
        public void TriSmooth(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
        {
            var nn = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(nn, na + nb + nc) < 0) { (b, c) = (c, b); (nb, nc) = (nc, nb); }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(na); n.Add(nb); n.Add(nc);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward) { Tri(a, b, c, outward); Tri(a, c, d, outward); }

        /// <summary>任意简单多边形（可凹），点在同一平面，按耳切法三角化。</summary>
        public void Polygon(IList<Vector3> pts, Vector3 outward)
        {
            // 投影到垂直于 outward 的平面上做二维耳切
            var ax = Vector3.Cross(outward, Mathf.Abs(outward.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var ay = Vector3.Cross(outward, ax).normalized;
            var p2 = new List<Vector2>(pts.Count);
            foreach (var p in pts) p2.Add(new Vector2(Vector3.Dot(p, ax), Vector3.Dot(p, ay)));
            foreach (var tri in EarClip(p2)) Tri(pts[tri.x], pts[tri.y], pts[tri.z], outward);
        }

        static float Area(List<Vector2> p)
        {
            float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q.x * r.y - r.x * q.y; }
            return a * 0.5f;
        }

        static IEnumerable<Vector3Int> EarClip(List<Vector2> p)
        {
            var idx = new List<int>(); for (int i = 0; i < p.Count; i++) idx.Add(i);
            if (Area(p) < 0) idx.Reverse();   // 统一成逆时针
            int guard = 0;
            while (idx.Count > 3 && guard++ < 1000)
            {
                bool cut = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int i0 = idx[(k + idx.Count - 1) % idx.Count], i1 = idx[k], i2 = idx[(k + 1) % idx.Count];
                    Vector2 a = p[i0], b = p[i1], c = p[i2];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 1e-9f) continue;   // 凹角
                    bool inside = false;
                    foreach (int j in idx)
                    {
                        if (j == i0 || j == i1 || j == i2) continue;
                        if (InTri(p[j], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    yield return new Vector3Int(i0, i1, i2);
                    idx.RemoveAt(k); cut = true; break;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) yield return new Vector3Int(idx[0], idx[1], idx[2]);
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        public void Box(Vector3 min, Vector3 max)
        {
            Vector3 P(int i) => new((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            Quad(P(0), P(1), P(3), P(2), Vector3.back);
            Quad(P(4), P(5), P(7), P(6), Vector3.forward);
            Quad(P(0), P(4), P(6), P(2), Vector3.left);
            Quad(P(1), P(5), P(7), P(3), Vector3.right);
            Quad(P(0), P(1), P(5), P(4), Vector3.down);
            Quad(P(2), P(3), P(7), P(6), Vector3.up);
        }

        /// <summary>把 (x, y) 截面沿 z 从 z0 挤到 z1（截面在 xy 平面，正面朝 -z）。</summary>
        public void ExtrudeXY(IList<Vector2> prof, float z0, float z1)
        {
            int c = prof.Count;
            var f = new Vector3[c]; var b = new Vector3[c];
            for (int i = 0; i < c; i++) { f[i] = new Vector3(prof[i].x, prof[i].y, z0); b[i] = new Vector3(prof[i].x, prof[i].y, z1); }
            Polygon(f, Vector3.back); Polygon(b, Vector3.forward);
            Vector2 centroid = Vector2.zero; foreach (var q in prof) centroid += q; centroid /= c;
            float sign = Area(new List<Vector2>(prof)) >= 0 ? 1f : -1f;
            for (int i = 0; i < c; i++)
            {
                int j = (i + 1) % c;
                var e = prof[j] - prof[i];
                var outN = new Vector3(e.y, -e.x, 0) * sign;   // 逆时针截面的外法线
                Quad(f[i], f[j], b[j], b[i], outN);
            }
        }

        /// <summary>把 (x, z) 截面沿 y 从 y0 挤到 y1（平面图形，例如 L 角石）。</summary>
        public void ExtrudeXZ(IList<Vector2> prof, float y0, float y1)
        {
            int c = prof.Count;
            var lo = new Vector3[c]; var hi = new Vector3[c];
            for (int i = 0; i < c; i++) { lo[i] = new Vector3(prof[i].x, y0, prof[i].y); hi[i] = new Vector3(prof[i].x, y1, prof[i].y); }
            Polygon(lo, Vector3.down); Polygon(hi, Vector3.up);
            float sign = Area(new List<Vector2>(prof)) >= 0 ? 1f : -1f;
            for (int i = 0; i < c; i++)
            {
                int j = (i + 1) % c;
                var e = prof[j] - prof[i];
                var outN = new Vector3(e.y, 0, -e.x) * sign;
                Quad(lo[i], lo[j], hi[j], hi[i], outN);
            }
        }

        public void Cylinder(Vector3 baseCenter, float r, float h, int seg = 28)
        {
            var top = baseCenter + Vector3.up * h;
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.PI * 2 * i / seg, a1 = Mathf.PI * 2 * (i + 1) / seg;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 b0 = baseCenter + d0 * r, b1 = baseCenter + d1 * r, t0 = top + d0 * r, t1 = top + d1 * r;
                TriSmooth(b0, b1, t1, d0, d1, d1); TriSmooth(b0, t1, t0, d0, d1, d0);
                Tri(top, t0, t1, Vector3.up); Tri(baseCenter, b0, b1, Vector3.down);
            }
        }

        /// <summary>球（hemi = true 时只要上半球，底面封口）。</summary>
        public void Sphere(Vector3 c, float r, bool hemi = false, int seg = 28, int rings = 14)
        {
            int r0 = hemi ? rings / 2 : 0;
            for (int i = r0; i < rings; i++)
            {
                float p0 = Mathf.PI * i / rings - Mathf.PI / 2, p1 = Mathf.PI * (i + 1) / rings - Mathf.PI / 2;
                for (int j = 0; j < seg; j++)
                {
                    float a0 = Mathf.PI * 2 * j / seg, a1 = Mathf.PI * 2 * (j + 1) / seg;
                    Vector3 D(float p, float a) => new(Mathf.Cos(p) * Mathf.Cos(a), Mathf.Sin(p), Mathf.Cos(p) * Mathf.Sin(a));
                    Vector3 n00 = D(p0, a0), n01 = D(p0, a1), n10 = D(p1, a0), n11 = D(p1, a1);
                    if (i > 0 || hemi) TriSmooth(c + n00 * r, c + n01 * r, c + n11 * r, n00, n01, n11);
                    if (i < rings - 1) TriSmooth(c + n00 * r, c + n11 * r, c + n10 * r, n00, n11, n10);
                }
            }
            if (hemi)
                for (int j = 0; j < seg; j++)
                {
                    float a0 = Mathf.PI * 2 * j / seg, a1 = Mathf.PI * 2 * (j + 1) / seg;
                    Tri(c, c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r, Vector3.down);
                }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
