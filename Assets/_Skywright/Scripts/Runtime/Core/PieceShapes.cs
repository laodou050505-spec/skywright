// 15 种碎块形状（格子制：1 格 = Grid.U = 5 cm），和方案文档 5.1 节、白模图 06 一一对应。
// 每种形状给出：白模网格（局部原点 = 包围盒最小角，y 向上）+ 碰撞体（每块 ≤ 3 个凸形状）。
// 美术精修只换网格、不改这里的外形尺寸和碰撞体，物理手感不会因为美术改动而变。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public static class Grid
    {
        /// <summary>1 格 = 5 cm</summary>
        public const float U = 0.05f;
        /// <summary>白模网格每面内缩（米），相邻两块之间留一道看得见的缝</summary>
        public const float VisualInset = 0.0008f;
        /// <summary>碰撞体每面内缩（米），让并排的块放得进去</summary>
        public const float ColliderInset = 0.0004f;
    }

    public enum Shape
    {
        Cube, Bar, Slab, LCorner, ZBrick,
        Pillar, Column, Capital, Corbel, Arch,
        Stair, Wedge, Keystone, Dome, Orb,
    }

    /// <summary>碰撞体描述（局部坐标，单位：格）</summary>
    public struct ColliderSpec
    {
        public enum Kind { Box, Sphere, Convex }
        public Kind kind;
        public Vector3 min, max;        // Box
        public Vector3 center; public float radius;   // Sphere
        public Mesh convex;             // Convex（已经是米）
    }

    public class ShapeDef
    {
        public Shape shape;
        public string zh, en;
        public Vector3 size;            // 包围盒（格）
        public Mesh mesh;               // 白模（米）
        public readonly List<ColliderSpec> colliders = new();
        public float volume;            // 立方米（算质量）
    }

    public static class PieceShapes
    {
        static Dictionary<Shape, ShapeDef> defs;
        public static ShapeDef Get(Shape s) { if (defs == null) Build(); return defs[s]; }
        public static IEnumerable<ShapeDef> All { get { if (defs == null) Build(); return defs.Values; } }

        public static readonly Dictionary<Shape, (string zh, string en)> Names = new()
        {
            [Shape.Cube] = ("方石", "Block"), [Shape.Bar] = ("条石", "Lintel"), [Shape.Slab] = ("板石", "Slab"),
            [Shape.LCorner] = ("L 角石", "Corner"), [Shape.ZBrick] = ("错缝砖", "Offset Brick"),
            [Shape.Pillar] = ("方柱", "Pier"), [Shape.Column] = ("圆柱", "Column"), [Shape.Capital] = ("柱头", "Capital"),
            [Shape.Corbel] = ("托石", "Corbel"), [Shape.Arch] = ("拱", "Arch"),
            [Shape.Stair] = ("楼梯", "Stair"), [Shape.Wedge] = ("斜坡", "Wedge"), [Shape.Keystone] = ("楔石", "Keystone"),
            [Shape.Dome] = ("穹顶", "Dome"), [Shape.Orb] = ("金球", "Orb"),
        };

        static void Build()
        {
            defs = new Dictionary<Shape, ShapeDef>();
            foreach (Shape s in System.Enum.GetValues(typeof(Shape))) defs[s] = Make(s);
        }

        static Vector2[] ArchProfile()
        {
            var p = new List<Vector2> { new(0, 0), new(0.9f, 0) };
            for (int k = 1; k < 20; k++) { float a = Mathf.PI - Mathf.PI * k / 20; p.Add(new Vector2(1.5f + 0.6f * Mathf.Cos(a), 0.6f * Mathf.Sin(a))); }
            p.Add(new Vector2(2.1f, 0)); p.Add(new Vector2(3, 0)); p.Add(new Vector2(3, 1)); p.Add(new Vector2(0, 1));
            return p.ToArray();
        }

        static ShapeDef Make(Shape s)
        {
            var d = new ShapeDef { shape = s, zh = Names[s].zh, en = Names[s].en };
            var mk = new MeshKit();
            void Box(float x0, float y0, float z0, float x1, float y1, float z1, bool mesh = true)
            {
                d.colliders.Add(new ColliderSpec { kind = ColliderSpec.Kind.Box, min = new Vector3(x0, y0, z0), max = new Vector3(x1, y1, z1) });
                if (mesh) mk.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            }
            Mesh Convex(System.Action<MeshKit> build) { var k = new MeshKit(); build(k); var m = k.ToMesh(s + "_hull"); Scale(m, Grid.U); return m; }
            switch (s)
            {
                case Shape.Cube: d.size = new Vector3(1, 1, 1); Box(0, 0, 0, 1, 1, 1); break;
                case Shape.Bar: d.size = new Vector3(3, 1, 1); Box(0, 0, 0, 3, 1, 1); break;
                case Shape.Slab: d.size = new Vector3(3, 0.5f, 2); Box(0, 0, 0, 3, 0.5f, 2); break;
                case Shape.LCorner:
                    d.size = new Vector3(2, 1, 2);
                    mk.ExtrudeXZ(new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 1), new Vector2(1, 1), new Vector2(1, 2), new Vector2(0, 2) }, 0, 1);
                    Box(0, 0, 0, 2, 1, 1, false); Box(0, 0, 1, 1, 1, 2, false);
                    break;
                case Shape.ZBrick:
                    d.size = new Vector3(3, 1, 1);
                    mk.ExtrudeXY(new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 0.5f), new Vector2(3, 0.5f), new Vector2(3, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(0, 0.5f) }, 0, 1);
                    Box(0, 0, 0, 2, 0.5f, 1, false); Box(1, 0.5f, 0, 3, 1, 1, false);
                    break;
                case Shape.Pillar: d.size = new Vector3(1, 2, 1); Box(0, 0, 0, 1, 2, 1); break;
                case Shape.Column:
                    d.size = new Vector3(1, 3, 1);
                    mk.Cylinder(new Vector3(0.5f, 0, 0.5f), 0.5f, 3);
                    d.colliders.Add(new ColliderSpec { kind = ColliderSpec.Kind.Convex, convex = Convex(k => k.Cylinder(new Vector3(0.5f, 0, 0.5f), 0.5f, 3, 16)) });
                    break;
                case Shape.Capital:
                    d.size = new Vector3(2, 1, 2);
                    mk.Cylinder(new Vector3(1, 0, 1), 0.4f, 0.5f);
                    d.colliders.Add(new ColliderSpec { kind = ColliderSpec.Kind.Convex, convex = Convex(k => k.Cylinder(new Vector3(1, 0, 1), 0.4f, 0.5f, 12)) });
                    Box(0, 0.5f, 0, 2, 1, 2);
                    break;
                case Shape.Corbel:
                    d.size = new Vector3(2, 1.5f, 1);
                    mk.ExtrudeXY(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(2, 1), new Vector2(2, 1.5f), new Vector2(0, 1.5f) }, 0, 1);
                    Box(0, 0, 0, 1, 1, 1, false); Box(0, 1, 0, 2, 1.5f, 1, false);
                    break;
                case Shape.Arch:
                    d.size = new Vector3(3, 1, 1);
                    mk.ExtrudeXY(ArchProfile(), 0, 1);
                    Box(0, 0, 0, 0.9f, 0.6f, 1, false); Box(2.1f, 0, 0, 3, 0.6f, 1, false); Box(0, 0.6f, 0, 3, 1, 1, false);
                    break;
                case Shape.Stair:
                    d.size = new Vector3(3, 1.5f, 1);
                    mk.ExtrudeXY(new[] { new Vector2(0, 0), new Vector2(3, 0), new Vector2(3, 1.5f), new Vector2(2, 1.5f), new Vector2(2, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(0, 0.5f) }, 0, 1);
                    Box(0, 0, 0, 1, 0.5f, 1, false); Box(1, 0, 0, 2, 1, 1, false); Box(2, 0, 0, 3, 1.5f, 1, false);
                    break;
                case Shape.Wedge:
                {
                    d.size = new Vector3(2, 1, 1);
                    var prof = new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(0, 1) };
                    mk.ExtrudeXY(prof, 0, 1);
                    d.colliders.Add(new ColliderSpec { kind = ColliderSpec.Kind.Convex, convex = Convex(k => k.ExtrudeXY(prof, 0, 1)) });
                    break;
                }
                case Shape.Keystone:
                {
                    d.size = new Vector3(1.4f, 1, 1);
                    var prof = new[] { new Vector2(0.3f, 0), new Vector2(1.1f, 0), new Vector2(1.4f, 1), new Vector2(0, 1) };
                    mk.ExtrudeXY(prof, 0, 1);
                    d.colliders.Add(new ColliderSpec { kind = ColliderSpec.Kind.Convex, convex = Convex(k => k.ExtrudeXY(prof, 0, 1)) });
                    break;
                }
                case Shape.Dome:
                    d.size = new Vector3(2, 1, 2);
                    mk.Sphere(new Vector3(1, 0, 1), 1, true);
                    d.colliders.Add(new ColliderSpec { kind = ColliderSpec.Kind.Convex, convex = Convex(k => k.Sphere(new Vector3(1, 0, 1), 1, true, 14, 8)) });
                    break;
                case Shape.Orb:
                    d.size = new Vector3(1, 1, 1);
                    mk.Sphere(new Vector3(0.5f, 0.5f, 0.5f), 0.5f);
                    d.colliders.Add(new ColliderSpec { kind = ColliderSpec.Kind.Sphere, center = new Vector3(0.5f, 0.5f, 0.5f), radius = 0.5f });
                    break;
            }
            d.mesh = mk.ToMesh("SW_" + s);
            Scale(d.mesh, Grid.U);
            Inset(d.mesh, d.size * Grid.U, Grid.VisualInset);
            d.volume = Volume(d);
            return d;
        }

        static void Scale(Mesh m, float k)
        {
            var vs = m.vertices; for (int i = 0; i < vs.Length; i++) vs[i] *= k;
            m.vertices = vs; m.RecalculateBounds();
        }

        /// <summary>按包围盒向中心缩一点点（每面 inset 米），让相邻块之间有一道缝</summary>
        static void Inset(Mesh m, Vector3 size, float inset)
        {
            var c = size * 0.5f;
            var s = new Vector3((size.x - 2 * inset) / size.x, (size.y - 2 * inset) / size.y, (size.z - 2 * inset) / size.z);
            var vs = m.vertices; for (int i = 0; i < vs.Length; i++) vs[i] = c + Vector3.Scale(vs[i] - c, s);
            m.vertices = vs; m.RecalculateBounds();
        }

        static float Volume(ShapeDef d)
        {
            // 网格体积（散度定理），算质量用
            var vs = d.mesh.vertices; var ts = d.mesh.triangles; float vol = 0;
            for (int i = 0; i < ts.Length; i += 3) vol += Vector3.Dot(vs[ts[i]], Vector3.Cross(vs[ts[i + 1]], vs[ts[i + 2]])) / 6f;
            return Mathf.Abs(vol);
        }

        /// <summary>给一个物体按形状装上碰撞体（单位换算成米，带内缩）</summary>
        public static void AddColliders(GameObject go, ShapeDef d, PhysicsMaterial pm)
        {
            float u = Grid.U, ins = Grid.ColliderInset;
            foreach (var c in d.colliders)
            {
                switch (c.kind)
                {
                    case ColliderSpec.Kind.Box:
                    {
                        var b = go.AddComponent<BoxCollider>();
                        b.center = (c.min + c.max) * 0.5f * u;
                        b.size = (c.max - c.min) * u - Vector3.one * (2 * ins);
                        b.sharedMaterial = pm; break;
                    }
                    case ColliderSpec.Kind.Sphere:
                    {
                        var sc = go.AddComponent<SphereCollider>();
                        sc.center = c.center * u; sc.radius = c.radius * u - ins; sc.sharedMaterial = pm; break;
                    }
                    case ColliderSpec.Kind.Convex:
                    {
                        var mc = go.AddComponent<MeshCollider>();
                        mc.sharedMesh = c.convex; mc.convex = true; mc.sharedMaterial = pm; break;
                    }
                }
            }
        }
    }
}
