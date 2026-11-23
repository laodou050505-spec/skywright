// 碎块材质：外观（石 / 玉 / 铜 / 陶）和功能（冰 / 胶 / 气球 / 铁 / 弹簧 / 金）。
// 材质和形状独立（方案 5.2）：同一个形状换材质只改物理参数和外观，不重新建模。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public enum Mat { Stone, Jade, Brass, Terra, Ice, Glue, Balloon, Iron, Spring, Gold }

    public struct MatDef
    {
        public string zh, en;
        public float density;      // kg/m³
        public float friction;     // 动 / 静摩擦
        public float bounce;
        public Color color;        // 白模颜色（美术阶段换成真材质）
        public float metallic, smooth;
    }

    public static class PieceMats
    {
        public static readonly Dictionary<Mat, MatDef> Defs = new()
        {
            [Mat.Stone] = new MatDef { zh = "石", en = "Stone", density = 2300, friction = 0.75f, color = new Color(0.80f, 0.76f, 0.67f), smooth = 0.15f },
            [Mat.Jade] = new MatDef { zh = "玉", en = "Jade", density = 2900, friction = 0.6f, color = new Color(0.55f, 0.68f, 0.58f), smooth = 0.55f },
            [Mat.Brass] = new MatDef { zh = "铜", en = "Brass", density = 3200, friction = 0.55f, color = new Color(0.72f, 0.60f, 0.34f), metallic = 0.8f, smooth = 0.45f },
            [Mat.Terra] = new MatDef { zh = "陶", en = "Terracotta", density = 1900, friction = 0.8f, color = new Color(0.74f, 0.47f, 0.36f), smooth = 0.2f },
            [Mat.Ice] = new MatDef { zh = "冰", en = "Ice", density = 920, friction = 0.04f, color = new Color(0.72f, 0.86f, 0.95f), smooth = 0.85f },
            [Mat.Glue] = new MatDef { zh = "胶", en = "Amber", density = 1100, friction = 0.9f, color = new Color(0.88f, 0.58f, 0.18f), smooth = 0.75f },
            [Mat.Balloon] = new MatDef { zh = "气球", en = "Cloudstone", density = 120, friction = 0.6f, color = new Color(0.93f, 0.93f, 0.90f), smooth = 0.3f },
            [Mat.Iron] = new MatDef { zh = "铁", en = "Iron", density = 7800, friction = 0.7f, color = new Color(0.30f, 0.29f, 0.28f), metallic = 0.7f, smooth = 0.3f },
            [Mat.Spring] = new MatDef { zh = "弹簧", en = "Spring", density = 2600, friction = 0.6f, bounce = 0.0f, color = new Color(0.66f, 0.56f, 0.30f), metallic = 0.8f, smooth = 0.5f },
            [Mat.Gold] = new MatDef { zh = "金", en = "Gold", density = 4000, friction = 0.4f, color = new Color(0.86f, 0.68f, 0.24f), metallic = 1f, smooth = 0.7f },
        };

        static readonly Dictionary<Mat, PhysicsMaterial> phys = new();
        public static PhysicsMaterial Physics(Mat m)
        {
            if (phys.TryGetValue(m, out var p) && p) return p;
            var d = Defs[m];
            p = new PhysicsMaterial("SW_" + m)
            {
                dynamicFriction = d.friction, staticFriction = Mathf.Min(1f, d.friction * 1.1f), bounciness = d.bounce,
                frictionCombine = m == Mat.Ice ? PhysicsMaterialCombine.Minimum : PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            phys[m] = p;
            return p;
        }

        static readonly Dictionary<Mat, Material> look = new();
        static Shader lit;
        /// <summary>白模材质（URP Lit，按材质给颜色 / 金属度 / 光滑度）</summary>
        public static Material Look(Mat m)
        {
            if (look.TryGetValue(m, out var r) && r) return r;
            if (!lit) lit = Shader.Find("Universal Render Pipeline/Lit");
            var d = Defs[m];
            r = new Material(lit) { name = "SW_Look_" + m };
            r.SetColor("_BaseColor", d.color);
            r.SetFloat("_Metallic", d.metallic);
            r.SetFloat("_Smoothness", d.smooth);
            look[m] = r;
            return r;
        }
    }
}
