// 虚拟天顶（11-28）：读不到天花板 / 斜顶 / 高度不合理时用。
// 用户看了整块藻井圆盘说太丑 → 只做“破洞那一圈”：洞口四周一圈参差的灰泥天花板碎片，宽约 22 cm、厚度和破洞断面一样，
//   外沿是不规则的断边（藏在云里），底面白灰泥、断面暗一些（楼板）。和真天花板上破出来的洞口长得一样，只是没有其余的天花板。
// 破顶那块：开局是完整的一片（裂纹画在它上面），破顶时中间按洞口形状挖开（SW_Coffer 着色器读 _SW_Hole0），最后剩一圈断口；
// 封面那块：挂在封面破洞下，跟洞口一起出现，中间按 _SW_Hole1 挖开。
using UnityEngine;

namespace Skywright
{
    public static class VirtualCeiling
    {
        /// <summary>在 parent 下建一圈碎片：center = 洞心（世界，y = 天花板高度），holeR = 洞口半径，band = 洞口外还留多宽，thick = 厚度</summary>
        public static Transform Build(Transform parent, Vector3 center, float holeR, float band, float thick, int seed, PropArt A)
        {
            var root = new GameObject("VirtualCeilingPiece").transform; root.SetParent(parent, true);
            root.position = new Vector3(center.x, center.y + 0.0003f, center.z); root.rotation = Quaternion.identity;
            var g = new VirtualAltar.Geo { uvScale = 2f }; var side = new VirtualAltar.Geo { uvScale = 2f };
            const int seg = 180;
            var rnd = new System.Random(seed);
            // 外沿：洞口形状（SkyBreak.Edge，和着色器同一个）往外再留 band，加两层折线噪声 → 参差的断边
            // 断边：低频起伏（14 个控制点平滑插值）为主 + 一点细碎抖动；原来每段独立随机 → 一排规则的锯齿
            float[] jag = new float[seg]; for (int i = 0; i < seg; i++) jag[i] = (float)rnd.NextDouble();
            const int K = 14; float[] ctl = new float[K]; for (int i = 0; i < K; i++) ctl[i] = (float)rnd.NextDouble();
            float Outer(int i)
            {
                float a = Mathf.PI * 2 * i / seg, u = (float)i / seg * K; int k = Mathf.FloorToInt(u) % K; float f = u - Mathf.Floor(u);
                float low = Mathf.Lerp(ctl[k], ctl[(k + 1) % K], f * f * (3f - 2f * f));
                float n = 0.82f * low + 0.18f * jag[i];
                return holeR * SkyBreak.Edge(a) + band * (0.55f + 0.9f * n);
            }
            Vector3 P(float r, float a, float y) => new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.PI * 2 * i / seg, a1 = Mathf.PI * 2 * (i + 1) / seg; float r0 = Outer(i), r1 = Outer((i + 1) % seg);
                // 底面（朝下）+ 顶面
                g.Tri(Vector3.zero, P(r0, a0, 0), P(r1, a1, 0), Vector3.down);
                g.Tri(new Vector3(0, thick, 0), P(r0, a0, thick), P(r1, a1, thick), Vector3.up);
                // 外沿断面：白灰泥层（下 1.2 cm）+ 楼板断面（上面，暗），上沿略参差
                float t0 = thick * (0.85f + 0.15f * jag[(i + 3) % seg]), t1 = thick * (0.85f + 0.15f * jag[(i + 4) % seg]);
                var o = P(1, (a0 + a1) / 2, 0);
                g.Quad(P(r0, a0, 0), P(r1, a1, 0), P(r1, a1, 0.012f), P(r0, a0, 0.012f), o);
                side.Quad(P(r0, a0, 0.012f), P(r1, a1, 0.012f), P(r1, a1, t1), P(r0, a0, t0), o);
                side.Quad(P(r0, a0, t0), P(r1, a1, t1), P(r1, a1, thick), P(r0, a0, thick), o);
            }
            Material plaster, slab;
            if (A && A.coffer)
            {
                plaster = new Material(A.coffer) { name = "SW_VCeilPlaster" }; plaster.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.87f)); plaster.SetFloat("_Lift", 0.45f);   // 天花板底面照不到主光：抬一点底亮度，灰泥是白的
                slab = new Material(A.coffer) { name = "SW_VCeilSlab" }; slab.SetColor("_BaseColor", new Color(0.50f, 0.46f, 0.41f)); slab.SetFloat("_Lift", 0.2f);
            }
            else
            {
                plaster = new Material(Shader.Find("Universal Render Pipeline/Lit")) { renderQueue = 1970 }; plaster.SetColor("_BaseColor", new Color(0.90f, 0.87f, 0.82f));
                slab = new Material(plaster) { renderQueue = 1970 }; slab.SetColor("_BaseColor", new Color(0.50f, 0.46f, 0.41f));
            }
            Part(root, "Plaster", g.ToMesh("SW_VCeilPlaster"), plaster);
            Part(root, "Section", side.ToMesh("SW_VCeilSection"), slab);
            return root;
        }

        static void Part(Transform root, string name, Mesh m, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
