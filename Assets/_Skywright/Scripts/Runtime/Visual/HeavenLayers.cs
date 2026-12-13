// 12-12 洞里的天庭（用户：天花板上的天庭不要像一张图）：天花板上面摆真有纵深的东西，只从洞口看得到（洞外由天花板遮挡体挡住）。
// 12-13 用户：贴图云很怪，要么去掉、要么羽化到一眼看不出贴图；柱子和建筑再大一点、固定不动（别跟着视角动）；建筑质感和细节要好，不能廉价。
//   → 去掉三层公告板云、斜插进房间的光柱、岩岛上的两座小神殿（岩岛是平直着色的低模，仰视像黑石块）。
//   → 改成一座完整的天上建筑，沿“眼睛 → 洞口”的视线摆一次、之后世界坐标固定（不转、不浮、不重摆）：
//       下层：一圈 12 根爱奥尼克大柱廊（离洞口约 5 m，柱子正好框住洞口边缘）；
//       上层：一圈 16 根更高的柱廊，额枋上起鼓座，扣一座藻井穹顶，正中圆形天窗，太阳在天窗外。
//   细节：柱础按阿提卡式车削（方板 + 下圆环 + 凹线 + 上圆环）；柱身 12 道凹槽；柱头用游戏里的精模爱奥尼克柱头；
//         额枋三层退台 + 金珠线，檐壁，内侧一圈齿饰，檐口；额枋底面每个柱间一朵金花；
//         穹顶 5 圈 × 28 格真凹进去的藻井（两级退台），格心略深的大理石、嵌金色玫瑰花饰，天窗一圈金边（12-13 用户：蓝底金星不搭风格，改掉）。
//   材质：大理石带法线贴图；仰视看到的多是背光面，用“带纹理的自发光”补亮（自发光贴图 = 大理石本身），不是一片平涂色。
using UnityEngine;
using System.Collections.Generic;

namespace Skywright
{
    public class HeavenLayers : MonoBehaviour
    {
        PropArt A => PropArt.I;
        ParticleSystem motes;
        Material sunMat, moteMat, marbleMat, goldMat, capMat, panelMat;
        Transform sun;
        readonly List<(Renderer r, float dist)> hazed = new();
        Vector3 C; float holeR; int seed;
        public bool Placed { get; private set; }
        public Vector3 PlacedEye { get; private set; }
        int chapter = -1;
        MaterialPropertyBlock mpb;
        static readonly Color MarbleC = new(0.94f, 0.91f, 0.86f), PanelC = new(0.80f, 0.75f, 0.67f);

        /// <summary>holeCenter = 洞心（天花板平面上），holeR = 洞口半径</summary>
        public static HeavenLayers Build(Transform parent, string name, Vector3 holeCenter, float holeR, int seed = 1)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var h = g.AddComponent<HeavenLayers>(); h.C = holeCenter; h.holeR = holeR; h.seed = seed;
            return h;
        }

        /// <summary>按眼睛位置沿“眼睛 → 洞口”的视线摆一次；之后固定在世界里不动（只在开洞时调用）</summary>
        public void Place(Vector3 eye)
        {
            if (!A) return;
            Clear();
            var rnd = new System.Random(seed);
            float R01() => (float)rnd.NextDouble();
            var a = C - eye; if (a.y < 0.3f) a.y = 0.3f; a.Normalize();
            if (a.y < 0.75f) a = Vector3.Slerp(a, Vector3.up, 0.35f).normalized;
            float dist = Vector3.Distance(eye, C);
            // 视线锥半角：洞口张角再放宽 25%（头会动）
            float tanV = Mathf.Clamp(holeR / Mathf.Max(0.4f, dist) * 1.25f, 0.3f, 0.75f);
            var right = Vector3.Cross(Vector3.up, a); if (right.sqrMagnitude < 1e-4f) right = Vector3.right; right.Normalize();
            var fwd2 = Vector3.Cross(a, right).normalized;
            Vector3 P(float t) => eye + a * t;
            float ceilY = C.y;

            Materials();

            // ── 下层柱廊：12 根，柱子落在视线锥边上（从洞口看是一圈框住天空的大柱子）──
            {
                float t = 5.2f, rr = Mathf.Max(1.6f, t * tanV), cr = rr * 0.072f;
                var tr = Colonnade("HeavenColonnadeLow", rr, 12, cr, 15.5f, false, out _);
                var q = P(t); tr.position = new Vector3(q.x, Mathf.Max(q.y, ceilY + 1.4f + cr * 0.9f), q.z);
                tr.rotation = Quaternion.Euler(0, R01() * 30f, 0);
                foreach (var r in tr.GetComponentsInChildren<Renderer>()) hazed.Add((r, t));
            }
            // ── 上层：16 根更高的柱廊 + 鼓座 + 藻井穹顶 + 天窗 ──
            float domeTop;
            {
                float t = 10.8f, rr = Mathf.Max(3f, t * tanV * 0.95f), cr = rr * 0.06f;
                var tr = Colonnade("HeavenRotunda", rr, 16, cr, 16.5f, true, out float h);
                var q = P(t); tr.position = new Vector3(q.x, Mathf.Max(q.y, ceilY + 4.5f), q.z);
                tr.rotation = Quaternion.Euler(0, R01() * 30f, 0);
                foreach (var r in tr.GetComponentsInChildren<Renderer>()) hazed.Add((r, t + 2f));
                domeTop = Vector3.Distance(eye, tr.position) + h;
            }

            // ── 太阳 / 月亮：在穹顶天窗外，沿视线方向 ──
            var sunDir = (a + right * 0.04f + fwd2 * 0.03f).normalized;
            sunMat = A.Glow(A.spark ? A.spark : A.mist, Color.white, 1f);
            var sq = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(sq.GetComponent<Collider>()); sq.name = "HeavenSun";
            sun = sq.transform; sun.SetParent(transform, false); float sd = Mathf.Max(30f, domeTop + 12f);
            sun.position = eye + sunDir * sd; sun.localScale = Vector3.one * sd * tanV * 0.42f; lastSunK = 1f;
            var sr = sq.GetComponent<MeshRenderer>(); sr.sharedMaterial = sunMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sq.AddComponent<FaceCamera>();

            // ── 金色微粒：洞口上方 2～8 m 的空中慢慢飘（柱廊里的光尘）──
            int lowTier = HeadsetPerf.Tier > 0 ? 1 : 0;
            moteMat = A.Glow(A.spark, Color.white, 1f);
            motes = Scenery.MakeParticles("HeavenMotes", transform, moteMat, 120);
            motes.transform.position = eye + a * 5.5f; motes.transform.rotation = Quaternion.LookRotation(a);
            var mm = motes.main; mm.simulationSpace = ParticleSystemSimulationSpace.World; mm.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f); mm.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f); mm.prewarm = true;
            var me = motes.emission; me.rateOverTime = lowTier > 0 ? 6f : 12f;
            var ms = motes.shape; ms.shapeType = ParticleSystemShapeType.Box; ms.scale = new Vector3(5.5f * tanV * 2f, 5.5f * tanV * 2f, 6f);
            var mn = motes.noise; mn.enabled = true; mn.strength = 0.05f; mn.frequency = 0.4f;
            Scenery.FadeInOut(motes, 0.2f); motes.Play();

            Placed = true; PlacedEye = eye;
            int ch = chapter; chapter = -1; SetChapter(Mathf.Max(0, ch));
        }

        void Materials()
        {
            if (marbleMat) return;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            marbleMat = new Material(lit) { name = "SW_HeavenMarble" };
            marbleMat.SetColor("_BaseColor", MarbleC); marbleMat.SetFloat("_Smoothness", 0.42f);
            if (A.marbleTile)
            {
                marbleMat.SetTexture("_BaseMap", A.marbleTile); marbleMat.mainTextureScale = new Vector2(0.35f, 0.35f);
                marbleMat.SetTexture("_EmissionMap", A.marbleTile);
                if (A.marbleTileN) { marbleMat.SetTexture("_BumpMap", A.marbleTileN); marbleMat.SetFloat("_BumpScale", 0.6f); marbleMat.EnableKeyword("_NORMALMAP"); }
            }
            marbleMat.EnableKeyword("_EMISSION"); marbleMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            panelMat = new Material(marbleMat) { name = "SW_HeavenCoffer" };
            panelMat.SetColor("_BaseColor", PanelC); panelMat.SetFloat("_Smoothness", 0.25f);
            goldMat = Scenery.I && Scenery.I.gold ? Scenery.I.gold : UIKit.Gold;
            var art = PieceArt.I;
            if (art && art.Has(Shape.Capital))
            {
                capMat = new Material(art.materials[(int)Shape.Capital]) { name = "SW_HeavenCapital" };
                var bt = capMat.GetTexture("_BaseMap"); if (bt) capMat.SetTexture("_EmissionMap", bt);
                capMat.EnableKeyword("_EMISSION"); capMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else capMat = marbleMat;
        }

        void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            hazed.Clear(); Placed = false;
        }

        /// <summary>0 晨光 / 1 黄昏 / 2 星夜 / 3 结局金色天光</summary>
        public void SetChapter(int ch)
        {
            if (ch == chapter && Placed) return;
            chapter = ch;
            if (!Placed) return;
            Color haze, sunC, mote; float sunK, emK;
            switch (ch)
            {
                case 1: haze = new Color(0.92f, 0.55f, 0.48f); sunC = new Color(2.4f, 1.1f, 0.6f); mote = new Color(2.2f, 1.2f, 0.6f); sunK = 1f; emK = 0.9f; break;
                case 2: haze = new Color(0.32f, 0.38f, 0.62f); sunC = new Color(1.3f, 1.4f, 1.7f); mote = new Color(1.3f, 1.5f, 2.2f); sunK = 0.6f; emK = 0.5f; break;
                case 3: haze = new Color(1.0f, 0.78f, 0.48f); sunC = new Color(3.0f, 2.2f, 1.1f); mote = new Color(2.6f, 1.8f, 0.8f); sunK = 1.25f; emK = 1.05f; break;
                default: haze = new Color(0.98f, 0.84f, 0.66f); sunC = new Color(2.6f, 1.9f, 1.05f); mote = new Color(2.4f, 1.7f, 0.8f); sunK = 1f; emK = 1f; break;
            }
            sunMat.SetColor("_Color", new Color(sunC.r, sunC.g, sunC.b, 1f) * 0.9f);
            if (sun) sun.localScale = sun.localScale / Mathf.Max(0.01f, lastSunK) * sunK;
            lastSunK = sunK;
            moteMat.SetColor("_Color", new Color(mote.r, mote.g, mote.b, 1f));
            // 空气透视：越远越偏天色；仰视看到的多是背光面 → 带大理石纹理的自发光补亮（不是平涂）。金色件不动（保持金属感）
            mpb ??= new MaterialPropertyBlock();
            foreach (var (r, d) in hazed)
            {
                if (!r) continue;
                float k = Mathf.Clamp01(0.1f + d / 16f * 0.5f);
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == goldMat || !m) continue;
                    mpb.Clear();
                    if (m == marbleMat)
                    {
                        mpb.SetColor("_BaseColor", Color.Lerp(MarbleC, haze, k * 0.4f));
                        mpb.SetColor("_EmissionColor", Color.Lerp(MarbleC, haze, 0.35f + k * 0.3f) * (0.22f + 0.28f * k) * emK);
                    }
                    else if (m == panelMat)
                    {
                        // 藻井格心：12-13 用户嫌蓝底金星不搭 → 和边框同一种大理石、略深一点（凹进去本来就暗），补光比边框弱，靠阴影出层次
                        mpb.SetColor("_BaseColor", Color.Lerp(PanelC, haze, k * 0.4f));
                        mpb.SetColor("_EmissionColor", Color.Lerp(PanelC, haze, 0.35f + k * 0.3f) * (0.14f + 0.2f * k) * emK);
                    }
                    else mpb.SetColor("_EmissionColor", Color.Lerp(Color.white, haze, 0.4f) * (0.2f + 0.25f * k) * emK);
                    r.SetPropertyBlock(mpb, i);
                }
            }
        }
        float lastSunK = 1f;

        // ───────── 程序建模：环形柱廊（可带鼓座 + 藻井穹顶）─────────
        /// <summary>rr = 柱中心圆半径，n = 柱数，cr = 柱身半径，shaftK = 柱身高 / cr；dome = 额枋上加鼓座和穹顶。height = 底到最高点</summary>
        Transform Colonnade(string name, float rr, int n, float cr, float shaftK, bool dome, out float height)
        {
            var root = new GameObject(name).transform; root.SetParent(transform, false);
            var b = new MB();
            float c = cr;
            // 台基：三级退台（仰视看到的是最下一级的底面，下沿一道金线）
            b.Ring(rr - 1.75f * c, rr + 1.75f * c, -0.3f * c, 0f, 64, 0);
            b.Ring(rr - 2.0f * c, rr + 2.0f * c, -0.6f * c, -0.3f * c, 64, 0);
            b.Ring(rr - 2.25f * c, rr + 2.25f * c, -0.9f * c, -0.6f * c, 64, 0);
            b.Ring(rr - 2.3f * c, rr - 2.15f * c, -0.96f * c, -0.88f * c, 64, 1);
            // 柱础（阿提卡式）：方板 + 下圆环 + 凹线 + 上圆环，单位 = 柱身半径
            var baseProf = new List<Vector2> { new(1.22f, 0.28f) };
            for (int i = 1; i <= 6; i++) { float an = -90f + 180f * i / 6f; baseProf.Add(new Vector2(1.22f + 0.18f * Mathf.Cos(an * Mathf.Deg2Rad), 0.46f + 0.18f * Mathf.Sin(an * Mathf.Deg2Rad))); }
            baseProf.AddRange(new Vector2[] { new(1.12f, 0.64f), new(1.04f, 0.68f), new(1.0f, 0.75f), new(1.04f, 0.82f), new(1.1f, 0.86f), new(1.06f, 0.86f) });
            for (int i = 1; i <= 5; i++) { float an = -90f + 180f * i / 5f; baseProf.Add(new Vector2(1.06f + 0.11f * Mathf.Cos(an * Mathf.Deg2Rad), 0.97f + 0.11f * Mathf.Sin(an * Mathf.Deg2Rad))); }
            baseProf.Add(new Vector2(1.0f, 1.08f)); baseProf.Add(new Vector2(1.0f, 1.1f));
            for (int i = 0; i < baseProf.Count; i++) baseProf[i] *= c;
            float shaftY0 = 1.1f * c, shaftY1 = shaftY0 + shaftK * c;
            var shaft = SkyBreak.ColumnMesh(c, shaftY1, shaftY0, 12, c * 0.08f, 0f, false);
            var neck = new List<Vector2> { new(1.0f * c, shaftY1 - 0.16f * c), new(1.08f * c, shaftY1 - 0.1f * c), new(1.08f * c, shaftY1 - 0.06f * c), new(1.0f * c, shaftY1) };
            var art = PieceArt.I; bool hasCap = art && art.Has(Shape.Capital);
            Mesh capMesh = hasCap ? art.meshes[(int)Shape.Capital] : null;
            float capW = 3.0f * c, capS = capW / 0.1f, capH = 0.05f * capS;
            for (int i = 0; i < n; i++)
            {
                float an = Mathf.PI * 2 * (i + 0.5f) / n; var dir = new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)); var p = dir * rr;
                b.Box(p + Vector3.up * 0.14f * c, new Vector3(2.7f * c, 0.28f * c, 2.7f * c), 0, Quaternion.LookRotation(dir));
                b.Lathe(baseProf, p, 16, 0);
                b.Add(shaft, Matrix4x4.Translate(p), 0);
                b.Lathe(neck, p, 16, 0);
                if (hasCap)
                {
                    var rot = Quaternion.LookRotation(dir);   // 柱头的涡卷朝里 / 朝外（正面对着圆心，仰视看得到）
                    b.Add(capMesh, Matrix4x4.TRS(p + Vector3.up * shaftY1 - rot * new Vector3(0.05f, 0, 0.05f) * capS, rot, Vector3.one * capS), 2);
                }
                else b.Box(p + Vector3.up * (shaftY1 + 0.75f * c), new Vector3(capW, 1.5f * c, capW), 0, Quaternion.LookRotation(dir));
            }
            // 额枋：三层退台（越往上越宽）+ 金珠线；檐壁；内侧齿饰；檐口
            float y = shaftY1 + capH;
            float[] fw = { 1.25f, 1.31f, 1.37f };
            for (int k = 0; k < 3; k++) { b.Ring(rr - fw[k] * c, rr + fw[k] * c, y, y + 0.34f * c, 64, 0); y += 0.34f * c; }
            b.Ring(rr - 1.42f * c, rr + 1.42f * c, y, y + 0.09f * c, 64, 1); y += 0.09f * c;
            // 额枋底面：每个柱间一朵金花（仰视正对着）
            for (int i = 0; i < n; i++)
            {
                float an = Mathf.PI * 2 * i / n; var p = new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)) * rr + Vector3.up * (shaftY1 + capH);
                b.Rosette(p, Vector3.down, 0.55f * c, 0.12f * c, 1, true);
            }
            b.Ring(rr - 1.3f * c, rr + 1.3f * c, y, y + 1.0f * c, 64, 0); y += 1.0f * c;
            // 齿饰：檐口下内侧一圈小方块
            {
                float rIn = rr - 1.3f * c, dw = 0.17f * c; int nd = Mathf.FloorToInt(Mathf.PI * 2 * rIn / (dw * 2f));
                for (int i = 0; i < nd; i++)
                {
                    float an = Mathf.PI * 2 * i / nd; var dir = new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an));
                    b.Box(dir * (rIn - 0.12f * c) + Vector3.up * (y - 0.16f * c), new Vector3(dw, 0.3f * c, 0.24f * c), 0, Quaternion.LookRotation(dir));
                }
            }
            b.Ring(rr - 1.78f * c, rr + 1.78f * c, y, y + 0.36f * c, 64, 0); y += 0.36f * c;
            b.Ring(rr - 1.84f * c, rr - 1.66f * c, y - 0.06f * c, y + 0.04f * c, 64, 1);
            height = y;
            if (dome)
            {
                // 鼓座：一圈矮墙 + 金带
                float r0 = rr - 1.2f * c;
                b.Ring(r0, rr + 1.3f * c, y, y + 2.2f * c, 64, 0);
                b.Ring(r0 - 0.06f * c, r0 + 0.02f * c, y + 2.2f * c, y + 2.4f * c, 64, 1);
                y += 2.4f * c;
                height = Dome(b, r0, y, r0 * 0.62f, r0 * 0.27f);
            }
            var g = new GameObject("mesh"); g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = b.Build(name);
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { marbleMat, goldMat, capMat, panelMat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return root;
        }

        /// <summary>藻井穹顶（从里往上看）：椭球面 5 圈 × 28 格，每格一圈边框 + 往外凹进去的格心（两级退台、略深的大理石）+ 金色玫瑰花饰；顶上天窗一圈金边。返回穹顶最高点高度</summary>
        static float Dome(MB b, float R, float y0, float H, float Ro)
        {
            float thO = Mathf.Acos(Mathf.Clamp(Ro / R, 0f, 0.99f));
            Vector3 S(float th, float ph) => new(R * Mathf.Cos(th) * Mathf.Cos(ph), y0 + H * Mathf.Sin(th), R * Mathf.Cos(th) * Mathf.Sin(ph));
            Vector3 Nout(float th, float ph) => new Vector3(Mathf.Cos(th) * Mathf.Cos(ph) / R, Mathf.Sin(th) / H, Mathf.Cos(th) * Mathf.Sin(ph) / R).normalized;
            int nLon = 28, nLat = 5; float th0 = 0.03f, th1 = thO - 0.09f;
            // 最底一圈、最顶一圈平带
            for (int i = 0; i < nLon; i++)
            {
                float p0 = Mathf.PI * 2 * i / nLon, p1 = Mathf.PI * 2 * (i + 1) / nLon;
                b.Quad(S(0, p0), S(0, p1), S(th0, p1), S(th0, p0), -Nout(th0 * 0.5f, (p0 + p1) * 0.5f), 0);
                b.Quad(S(th1, p0), S(th1, p1), S(thO, p1), S(thO, p0), -Nout((th1 + thO) * 0.5f, (p0 + p1) * 0.5f), 0);
            }
            for (int j = 0; j < nLat; j++)
            {
                // 越往上格子越小（真实藻井的收分）
                float ta = Mathf.Lerp(th0, th1, Mathf.Pow(j / (float)nLat, 0.85f)), tb = Mathf.Lerp(th0, th1, Mathf.Pow((j + 1) / (float)nLat, 0.85f));
                for (int i = 0; i < nLon; i++)
                {
                    float pa = Mathf.PI * 2 * i / nLon, pb = Mathf.PI * 2 * (i + 1) / nLon;
                    const float f = 0.17f;
                    float tA = Mathf.Lerp(ta, tb, f), tB = Mathf.Lerp(ta, tb, 1 - f), pA = Mathf.Lerp(pa, pb, f), pB = Mathf.Lerp(pa, pb, 1 - f);
                    Vector3 c00 = S(ta, pa), c10 = S(ta, pb), c11 = S(tb, pb), c01 = S(tb, pa);
                    Vector3 i00 = S(tA, pA), i10 = S(tA, pB), i11 = S(tB, pB), i01 = S(tB, pA);
                    var nIn = -Nout((ta + tb) * 0.5f, (pa + pb) * 0.5f);
                    // 边框（四条梯形）
                    b.Quad(c00, c10, i10, i00, nIn, 0); b.Quad(c10, c11, i11, i10, nIn, 0);
                    b.Quad(c11, c01, i01, i11, nIn, 0); b.Quad(c01, c00, i00, i01, nIn, 0);
                    // 格心往外凹（两级退台：先退一圈，再退到底）
                    float cell = Mathf.Min(Vector3.Distance(c00, c10), Vector3.Distance(c00, c01));
                    float d1 = cell * 0.09f, d2 = cell * 0.17f;
                    var no = -nIn;
                    Vector3 mid = (i00 + i10 + i11 + i01) * 0.25f;
                    Vector3 Sh(Vector3 p, float d) => p + no * d;
                    Vector3 L(Vector3 p, float k) => Vector3.Lerp(p, mid, k);
                    Vector3 j00 = Sh(i00, d1), j10 = Sh(i10, d1), j11 = Sh(i11, d1), j01 = Sh(i01, d1);
                    Vector3 k00 = Sh(L(i00, 0.16f), d1), k10 = Sh(L(i10, 0.16f), d1), k11 = Sh(L(i11, 0.16f), d1), k01 = Sh(L(i01, 0.16f), d1);
                    Vector3 m00 = Sh(L(i00, 0.16f), d2), m10 = Sh(L(i10, 0.16f), d2), m11 = Sh(L(i11, 0.16f), d2), m01 = Sh(L(i01, 0.16f), d2);
                    Vector3 W(Vector3 p, Vector3 q) => (mid - (p + q) * 0.5f).normalized;
                    // 第一级侧壁 + 台面
                    b.Quad(i00, i10, j10, j00, W(i00, i10), 0); b.Quad(i10, i11, j11, j10, W(i10, i11), 0);
                    b.Quad(i11, i01, j01, j11, W(i11, i01), 0); b.Quad(i01, i00, j00, j01, W(i01, i00), 0);
                    b.Quad(j00, j10, k10, k00, nIn, 0); b.Quad(j10, j11, k11, k10, nIn, 0);
                    b.Quad(j11, j01, k01, k11, nIn, 0); b.Quad(j01, j00, k00, k01, nIn, 0);
                    // 第二级侧壁（金细线）+ 格心
                    b.Quad(k00, k10, m10, m00, W(k00, k10), 1); b.Quad(k10, k11, m11, m10, W(k10, k11), 1);
                    b.Quad(k11, k01, m01, m11, W(k11, k01), 1); b.Quad(k01, k00, m00, m01, W(k01, k00), 1);
                    b.Quad(m00, m10, m11, m01, nIn, 3);
                    b.Rosette(Sh(mid, d2), nIn, cell * 0.18f, cell * 0.06f, 1);
                }
            }
            // 天窗：一圈金边
            float yT = y0 + H * Mathf.Sin(thO);
            b.Ring(Ro - 0.02f * R, Ro + 0.05f * R, yT - 0.03f * R, yT, 64, 1);
            return yT;
        }

        /// <summary>简单的多子网格拼装器（0 大理石 / 1 金 / 2 柱头精模材质 / 3 藻井格心）</summary>
        class MB
        {
            readonly List<Vector3> v = new(); readonly List<Vector3> n = new(); readonly List<Vector2> uv = new();
            readonly List<int>[] t = { new(), new(), new(), new() };
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, int sub)
            {
                int o = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); for (int i = 0; i < 4; i++) n.Add(nn);
                var u = Mathf.Abs(nn.y) > 0.7f ? Vector3.right : Vector3.Cross(Vector3.up, nn).normalized; var w = Mathf.Abs(nn.y) > 0.7f ? Vector3.forward : Vector3.up;
                foreach (var p in new[] { a, b, c, d }) uv.Add(new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)));
                bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), nn) > 0;
                if (ok) t[sub].AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); else t[sub].AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            void QuadN(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int sub)
            {
                int o = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); n.Add(na); n.Add(nb); n.Add(nc); n.Add(nd); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc + nd) > 0;
                if (ok) t[sub].AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); else t[sub].AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            public void Box(Vector3 c, Vector3 s, int sub, Quaternion r)
            {
                var h = s * 0.5f;
                Vector3 P(float x, float y, float z) => c + r * new Vector3(h.x * x, h.y * y, h.z * z);
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), r * Vector3.up, sub);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), r * Vector3.down, sub);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), r * Vector3.back, sub);
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), r * Vector3.forward, sub);
                Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), r * Vector3.left, sub);
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), r * Vector3.right, sub);
            }
            /// <summary>圆环带（矩形截面）：顶 / 底 / 内壁 / 外壁四个面；内外壁每个顶点用自己的径向法线（圆滑，不是一条条竖棱）</summary>
            public void Ring(float rIn, float rOut, float y0, float y1, int seg, int sub)
            {
                Vector3 U = Vector3.up;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * 2 * i / seg, a1 = Mathf.PI * 2 * (i + 1) / seg;
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    Quad(d0 * rIn + U * y1, d1 * rIn + U * y1, d1 * rOut + U * y1, d0 * rOut + U * y1, U, sub);
                    Quad(d0 * rIn + U * y0, d1 * rIn + U * y0, d1 * rOut + U * y0, d0 * rOut + U * y0, Vector3.down, sub);
                    float s0 = a0 * rIn, s1 = a1 * rIn, o0 = a0 * rOut, o1 = a1 * rOut;
                    QuadN(d0 * rIn + U * y0, d1 * rIn + U * y0, d1 * rIn + U * y1, d0 * rIn + U * y1, -d0, -d1, -d1, -d0,
                        new Vector2(s0, y0), new Vector2(s1, y0), new Vector2(s1, y1), new Vector2(s0, y1), sub);
                    QuadN(d0 * rOut + U * y0, d1 * rOut + U * y0, d1 * rOut + U * y1, d0 * rOut + U * y1, d0, d1, d1, d0,
                        new Vector2(o0, y0), new Vector2(o1, y0), new Vector2(o1, y1), new Vector2(o0, y1), sub);
                }
            }
            /// <summary>车削：profile = (半径, 高) 从下往上走（外法线 = 切线顺时针转 90°），绕 at 的竖轴</summary>
            public void Lathe(List<Vector2> prof, Vector3 at, int seg, int sub)
            {
                Vector2 SegN(int k) { var a = (prof[k + 1] - prof[k]).normalized; return new Vector2(a.y, -a.x); }
                Vector2 N2(int idx)
                {
                    Vector2 acc = Vector2.zero;
                    if (idx > 0) acc += SegN(idx - 1);
                    if (idx < prof.Count - 1) acc += SegN(idx);
                    return acc.normalized;
                }
                for (int k = 0; k < prof.Count - 1; k++)
                {
                    Vector2 p0 = prof[k], p1 = prof[k + 1];
                    if ((p1 - p0).sqrMagnitude < 1e-12f) continue;
                    var sn = SegN(k);
                    // 顶点法线取前后两段平均（圆环面圆滑）；拐角太尖（> 50°）就用本段自己的法线，棱角不发糊
                    Vector2 n0 = N2(k), n1 = N2(k + 1);
                    if (Vector2.Dot(n0, sn) < 0.64f) n0 = sn;
                    if (Vector2.Dot(n1, sn) < 0.64f) n1 = sn;
                    for (int i = 0; i < seg; i++)
                    {
                        float a0 = Mathf.PI * 2 * i / seg, a1 = Mathf.PI * 2 * (i + 1) / seg;
                        var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                        Vector3 V(Vector3 d, Vector2 p) => at + d * p.x + Vector3.up * p.y;
                        Vector3 Nn(Vector3 d, Vector2 nn) => (d * nn.x + Vector3.up * nn.y).normalized;
                        QuadN(V(d0, p0), V(d1, p0), V(d1, p1), V(d0, p1), Nn(d0, n0), Nn(d1, n0), Nn(d1, n1), Nn(d0, n1),
                            new Vector2(a0 * 0.3f, p0.y * 3f), new Vector2(a1 * 0.3f, p0.y * 3f), new Vector2(a1 * 0.3f, p1.y * 3f), new Vector2(a0 * 0.3f, p1.y * 3f), sub);
                    }
                }
            }
            /// <summary>古典玫瑰花饰（12-13 用户：蓝底金星和风格不搭 → 尖角星改成圆润花瓣）：外圈 8 片圆瓣（半径按 cos 起伏成扇贝边）
            ///   → 内圈一层小瓣 → 中心圆凸，朝 nrm 方向浅浮雕凸出</summary>
            static readonly Vector3[] RoseFine = { new(1.0f, 0.05f, 0.2f), new(0.78f, 0.45f, 0.16f), new(0.56f, 0.35f, 0.1f), new(0.42f, 0.7f, 0.08f), new(0.24f, 0.95f, 0f), new(0.0f, 1.0f, 0f) };
            static readonly Vector3[] RoseLite = { new(1.0f, 0.05f, 0.22f), new(0.52f, 0.55f, 0.1f), new(0.0f, 1.0f, 0f) };
            /// <param name="fine">近处（额枋底面）用完整 5 层 × 24 段；远处穹顶格心用 2 层 × 24 段（面数省 80%，远看一样）</param>
            public void Rosette(Vector3 c, Vector3 nrm, float r, float h, int sub, bool fine = false)
            {
                nrm.Normalize();
                var t1 = Vector3.Cross(nrm, Mathf.Abs(nrm.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var t2 = Vector3.Cross(nrm, t1);
                int seg = fine ? 32 : 24; const int petals = 8;
                // 剖面：(半径系数, 高度系数, 花瓣起伏幅度)，从外到里
                var prof = fine ? RoseFine : RoseLite;
                Vector3 Pt(int k, int i)
                {
                    float an = Mathf.PI * 2 * i / seg; var pr = prof[k];
                    float wob = 1f - pr.z + pr.z * Mathf.Sqrt(Mathf.Abs(Mathf.Cos(an * petals * 0.5f)));   // 圆瓣：√|cos| 瓣身饱满、瓣间缺口窄（|cos| 太尖像星）
                    return c + (t1 * Mathf.Cos(an) + t2 * Mathf.Sin(an)) * (r * pr.x * wob) + nrm * (h * pr.y);
                }
                for (int k = 0; k < prof.Length - 1; k++)
                    for (int i = 0; i < seg; i++)
                    {
                        int j = (i + 1) % seg;
                        Vector3 a = Pt(k, i), b = Pt(k, j), cc = Pt(k + 1, j), d = Pt(k + 1, i);
                        var fn = Vector3.Cross(b - a, d - a); if (fn.sqrMagnitude < 1e-14f) fn = Vector3.Cross(cc - b, a - b);
                        fn.Normalize(); if (Vector3.Dot(fn, nrm) < 0) fn = -fn;
                        Quad(a, b, cc, d, (fn * 0.7f + nrm * 0.3f).normalized, sub);
                    }
            }
            public void Add(Mesh m, Matrix4x4 M, int sub)
            {
                int o = v.Count; var mv = m.vertices; var mn = m.normals; var mu = m.uv;
                var Mn = M.inverse.transpose;
                for (int i = 0; i < mv.Length; i++) { v.Add(M.MultiplyPoint3x4(mv[i])); n.Add(mn.Length > i ? Mn.MultiplyVector(mn[i]).normalized : Vector3.up); uv.Add(mu.Length > i ? mu[i] : Vector2.zero); }
                foreach (var idx in m.triangles) t[sub].Add(o + idx);
            }
            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = 4;
                for (int i = 0; i < 4; i++) m.SetTriangles(t[i], i);
                m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }
    }

    /// <summary>公告板：始终正对相机（太阳 / 月亮光晕）</summary>
    public class FaceCamera : MonoBehaviour
    {
        void LateUpdate() { var c = Camera.main; if (c) transform.rotation = Quaternion.LookRotation(transform.position - c.transform.position, c.transform.up); }
    }
}
