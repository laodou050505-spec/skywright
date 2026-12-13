// 12-12 洞里的天庭（用户：天花板上的天庭不要像一张图，之前可能是离玩家太近）：
//   原来洞里只有一张全景天空（远处画着神殿），封面和结局还是贴在 1.4 m 半球上的穹顶油画 → 一眼看出是贴图。
//   改成真有纵深的几层东西，都放在天花板上面、只从洞口看得到（洞外由天花板遮挡体挡住）：
//     最远：去掉神殿的全景天空（只剩天色和云海地平线）；
//     3～7 m：几朵积云（正对视线的公告板），10～15 m：塔状积云围在视野边上，20～26 m：平铺的卷云层（从下往上看是一整片云底）；
//     9 / 14 / 19 m：三座程序建模的浮空希腊神殿（倒锥形岩岛 + 三级台基 + 凹槽柱 + 额枋 + 山花），远的更淡（空气透视），缓缓上下浮动；
//     太阳（星夜是月亮）+ 几道斜射进洞口的光柱 + 半空飘的金色微粒。
//   头一动，近处的云和远处的神殿相对移动（真视差），双眼看到的也不一样（真立体）。
//   所有东西都按“眼睛 → 洞口”的视线锥摆放：离得越远摆得越开，保证从站位抬头时都在洞口里。
using UnityEngine;
using System.Collections.Generic;

namespace Skywright
{
    public class HeavenLayers : MonoBehaviour
    {
        PropArt A => PropArt.I;
        ParticleSystem near, deck, high, motes;
        Material nearMat, deckMat, highMat, sunMat, rayMat, moteMat, rockMat, marbleMat, goldMat;
        Transform sun; readonly List<Transform> rays = new();
        readonly List<(Transform t, Vector3 p0, float ph, float amp)> floaters = new();
        readonly List<(Renderer r, float dist)> hazed = new();
        Vector3 C; float holeR; int seed;
        public bool Placed { get; private set; }
        public Vector3 PlacedEye { get; private set; }
        int chapter = -1;
        MaterialPropertyBlock mpb;

        /// <summary>holeCenter = 洞心（天花板平面上），holeR = 洞口半径</summary>
        public static HeavenLayers Build(Transform parent, string name, Vector3 holeCenter, float holeR, int seed = 1)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var h = g.AddComponent<HeavenLayers>(); h.C = holeCenter; h.holeR = holeR; h.seed = seed;
            return h;
        }

        /// <summary>按眼睛位置把各层摆进“眼睛 → 洞口”的视线锥里（开洞时调用；换站位后可再调）</summary>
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
            float tanV = Mathf.Min(0.75f, holeR / Mathf.Max(0.4f, dist) * 1.25f);
            var right = Vector3.Cross(Vector3.up, a); if (right.sqrMagnitude < 1e-4f) right = Vector3.right; right.Normalize();
            var fwd2 = Vector3.Cross(a, right).normalized;
            Vector3 P(float t, float u, float v) => eye + a * t + (right * u + fwd2 * v) * (t * tanV);
            float ceilY = C.y;
            Vector3 Clamp(Vector3 p) { if (p.y < ceilY + 1.2f) p.y = ceilY + 1.2f; return p; }

            // ── 云：三套粒子（积云 / 塔状积云 / 卷云），手动发射、寿命无限、绕洞口轴极慢地转 ──
            nearMat = A.Glow(A.cloudAtlas, Color.white, 0.05f); nearMat.SetFloat("_Desat", 0.35f); nearMat.SetFloat("_Fade", 1.5f);
            deckMat = A.Glow(A.cloudAtlas, Color.white, 0.05f); deckMat.SetFloat("_Desat", 0.2f);
            highMat = A.Glow(A.cloudAtlas, Color.white, 0.1f); highMat.SetFloat("_Desat", 0.4f);
            near = Clouds("HeavenNear", nearMat, Scenery.CumulusA, Scenery.CumulusA + 3, ParticleSystemRenderMode.Billboard, eye + a * 5f, a);
            deck = Clouds("HeavenDeck", deckMat, Scenery.Towering, Scenery.Towering + 3, ParticleSystemRenderMode.Billboard, eye + a * 12f, a);
            high = Clouds("HeavenHigh", highMat, Scenery.Wispy, Scenery.Wispy + 3, ParticleSystemRenderMode.HorizontalBillboard, eye + a * 23f, a);
            int lowTier = HeadsetPerf.Tier > 0 ? 1 : 0;
            for (int i = 0; i < 7 - lowTier * 2; i++)
            {
                float t = Mathf.Lerp(3.2f, 7f, R01()), ang = R01() * Mathf.PI * 2, rr = Mathf.Sqrt(R01()) * 1.05f;
                Emit(near, Clamp(P(t, Mathf.Cos(ang) * rr, Mathf.Sin(ang) * rr)), t * tanV * Mathf.Lerp(0.8f, 1.25f, R01()), R01());
            }
            for (int i = 0; i < 8 - lowTier * 3; i++)
            {
                // 塔状积云围在视野四周（中间留给神殿和天光）
                float t = Mathf.Lerp(10f, 15f, R01()), ang = (i + R01() * 0.6f) / 8f * Mathf.PI * 2, rr = Mathf.Lerp(0.75f, 1.2f, R01());
                Emit(deck, Clamp(P(t, Mathf.Cos(ang) * rr, Mathf.Sin(ang) * rr)), t * tanV * Mathf.Lerp(1.0f, 1.5f, R01()), R01());
            }
            for (int i = 0; i < 6 - lowTier * 2; i++)
            {
                float t = Mathf.Lerp(20f, 26f, R01()), ang = R01() * Mathf.PI * 2, rr = Mathf.Sqrt(R01()) * 1.1f;
                Emit(high, P(t, Mathf.Cos(ang) * rr, Mathf.Sin(ang) * rr), t * tanV * Mathf.Lerp(1.3f, 1.9f, R01()), R01());
            }

            // ── 浮空神殿 ──
            marbleMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_HeavenMarble" };
            marbleMat.SetColor("_BaseColor", new Color(0.93f, 0.9f, 0.84f)); marbleMat.SetFloat("_Smoothness", 0.35f);
            if (A.marbleTile) { marbleMat.SetTexture("_BaseMap", A.marbleTile); marbleMat.mainTextureScale = new Vector2(0.5f, 0.5f); }
            marbleMat.EnableKeyword("_EMISSION"); marbleMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            rockMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_HeavenRock" };
            rockMat.SetColor("_BaseColor", new Color(0.6f, 0.55f, 0.5f)); rockMat.SetFloat("_Smoothness", 0.08f);
            rockMat.EnableKeyword("_EMISSION"); rockMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            goldMat = Scenery.I ? Scenery.I.gold : marbleMat;
            // 从洞口往上看是“仰视”（视线锥很陡），神殿永远只看得到岩岛底 → 改成巴洛克穹顶画“仰角透视”的做法：
            //   沿视线锥套两圈环形柱廊（4 m、12 m 高处），从下往上看柱子向天顶汇聚、框住天空；两圈之间有真视差
            float[] ringT = { 4.2f, 12f }; int[] ringN = { 16, 24 };
            for (int i = 0; i < 2; i++)
            {
                float t = ringT[i], rr = t * tanV * (i == 0 ? 0.92f : 0.85f);
                var tr = Tholos(i, rr, ringN[i], rnd);
                var q = P(t, 0, 0); tr.position = new Vector3(q.x, Mathf.Max(q.y, ceilY + 1.5f), q.z);
                tr.rotation = Quaternion.Euler(0, R01() * 360f, 0);
                floaters.Add((tr, tr.position, R01() * 10f, 0.03f + 0.02f * i));
                foreach (var r in tr.GetComponentsInChildren<Renderer>()) hazed.Add((r, t));
            }
            // 远处两座小神殿（视线锥边上、20 m 开外，淡成天色里的剪影）
            float[] ts = { 19f, 23f }; float[] angs = { 0.9f, 3.6f };
            for (int i = 0; i < 2; i++)
            {
                float t = ts[i], ang = angs[i] + (R01() - 0.5f) * 0.6f, rr = Mathf.Lerp(0.55f, 0.75f, R01());
                var pos = Clamp(P(t, Mathf.Cos(ang) * rr, Mathf.Sin(ang) * rr));
                float width = t * tanV * Mathf.Lerp(0.3f, 0.38f, R01());
                var tr = Temple(i, width, rnd);
                tr.position = pos;
                var toEye = eye - pos; toEye.y = 0;
                tr.rotation = Quaternion.LookRotation(toEye.sqrMagnitude > 1e-4f ? -toEye.normalized : Vector3.forward, Vector3.up) * Quaternion.Euler(0, Mathf.Lerp(-40f, 40f, R01()), 0);
                floaters.Add((tr, pos, R01() * 10f, width * 0.04f));
                foreach (var r in tr.GetComponentsInChildren<Renderer>()) hazed.Add((r, t + 6f));
            }

            // ── 太阳 / 月亮 + 斜射进洞口的光柱 ──
            var sunDir = (a + right * 0.32f + fwd2 * 0.18f).normalized;
            sunMat = A.Glow(A.spark ? A.spark : A.mist, Color.white, 1f);
            var sq = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(sq.GetComponent<Collider>()); sq.name = "HeavenSun";
            sun = sq.transform; sun.SetParent(transform, false); sun.position = eye + sunDir * 27f; sun.localScale = Vector3.one * 27f * tanV * 0.9f;
            var sr = sq.GetComponent<MeshRenderer>(); sr.sharedMaterial = sunMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sq.AddComponent<FaceCamera>();
            rayMat = A.Glow(A.beam, Color.white, 1f); rayMat.SetFloat("_Facing", 2f);
            for (int i = 0; i < 5; i++)
            {
                var from = eye + sunDir * 26f + (right * (R01() - 0.5f) + fwd2 * (R01() - 0.5f)) * 3f;
                float ang = R01() * Mathf.PI * 2, rr = Mathf.Sqrt(R01()) * 0.7f;
                var to = Clamp(P(Mathf.Lerp(2.5f, 4f, R01()), Mathf.Cos(ang) * rr, Mathf.Sin(ang) * rr));
                var rg = new GameObject("HeavenRay" + i); rg.transform.SetParent(transform, false);
                float L = Vector3.Distance(from, to);
                rg.AddComponent<MeshFilter>().sharedMesh = Cone(0.25f + R01() * 0.3f, 0.6f + R01() * 0.6f, L, 24);
                var rr2 = rg.AddComponent<MeshRenderer>(); rr2.sharedMaterial = rayMat; rr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rg.transform.position = from; rg.transform.rotation = Quaternion.FromToRotation(Vector3.down, (to - from).normalized);
                rays.Add(rg.transform);
            }

            // ── 金色微粒：洞口上方 2～8 m 的空中慢慢飘 ──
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

        void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            floaters.Clear(); hazed.Clear(); rays.Clear(); Placed = false;
        }

        ParticleSystem Clouds(string n, Material m, int from, int to, ParticleSystemRenderMode mode, Vector3 center, Vector3 axis)
        {
            var ps = Scenery.MakeParticles(n, transform, m, 16);
            Scenery.CloudSheet(ps, 4, from, to);
            ps.transform.position = center; ps.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startLifetime = 1e6f; main.startSpeed = 0f;
            var e = ps.emission; e.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = false;
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local; v.orbitalY = 0.006f;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = mode; r.sortMode = ParticleSystemSortMode.Distance;
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 pos, float size, float r01)
        {
            var ep = new ParticleSystem.EmitParams { position = pos, velocity = Vector3.zero, startSize = size, startLifetime = 1e6f, rotation = (r01 - 0.5f) * 20f, startColor = Color.white, applyShapeToPosition = false };
            ps.Emit(ep, 1);
        }

        /// <summary>0 晨光 / 1 黄昏 / 2 星夜 / 3 结局金色天光</summary>
        public void SetChapter(int ch)
        {
            if (ch == chapter && Placed) return;
            chapter = ch;
            if (!Placed) return;
            Color cl, haze, sunC, ray, mote; float sunK;
            switch (ch)
            {
                case 1: cl = new Color(1.0f, 0.82f, 0.74f); haze = new Color(0.92f, 0.55f, 0.48f); sunC = new Color(2.4f, 1.1f, 0.6f); ray = new Color(1.3f, 0.7f, 0.5f); mote = new Color(2.2f, 1.2f, 0.6f); sunK = 1f; break;
                case 2: cl = new Color(0.62f, 0.68f, 0.88f); haze = new Color(0.32f, 0.38f, 0.62f); sunC = new Color(1.3f, 1.4f, 1.7f); ray = new Color(0.6f, 0.7f, 1.1f); mote = new Color(1.3f, 1.5f, 2.2f); sunK = 0.55f; break;
                case 3: cl = new Color(1.08f, 0.95f, 0.76f); haze = new Color(1.0f, 0.78f, 0.48f); sunC = new Color(3.0f, 2.2f, 1.1f); ray = new Color(1.6f, 1.2f, 0.65f); mote = new Color(2.6f, 1.8f, 0.8f); sunK = 1.25f; break;
                default: cl = new Color(1.02f, 0.98f, 0.93f); haze = new Color(0.98f, 0.84f, 0.66f); sunC = new Color(2.6f, 1.9f, 1.05f); ray = new Color(1.4f, 1.1f, 0.7f); mote = new Color(2.4f, 1.7f, 0.8f); sunK = 1f; break;
            }
            nearMat.SetColor("_Color", new Color(cl.r, cl.g, cl.b, 0.92f));
            deckMat.SetColor("_Color", new Color(cl.r * 0.95f, cl.g * 0.94f, cl.b * 0.95f, 0.85f));
            highMat.SetColor("_Color", new Color(Mathf.Lerp(cl.r, haze.r, 0.4f), Mathf.Lerp(cl.g, haze.g, 0.4f), Mathf.Lerp(cl.b, haze.b, 0.4f), 0.6f));
            sunMat.SetColor("_Color", new Color(sunC.r, sunC.g, sunC.b, 1f) * 0.9f);
            if (sun) sun.localScale = Vector3.one * Mathf.Abs(sun.localScale.x) / Mathf.Max(0.01f, lastSunK) * sunK; lastSunK = sunK;
            rayMat.SetColor("_Color", new Color(ray.r, ray.g, ray.b, ch == 2 ? 0.05f : 0.08f));
            moteMat.SetColor("_Color", new Color(mote.r, mote.g, mote.b, 1f));
            // 空气透视：越远越淡、越偏天色（自发光抬亮，不靠场景灯）
            mpb ??= new MaterialPropertyBlock();
            foreach (var (r, d) in hazed)
            {
                if (!r) continue;
                float k = Mathf.Clamp01(0.12f + d / 26f * 0.75f);
                bool rock = r.sharedMaterial == rockMat;
                var bc = rock ? new Color(0.6f, 0.55f, 0.5f) : new Color(0.93f, 0.9f, 0.84f);
                if (r.sharedMaterial == goldMat) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", Color.Lerp(bc, haze, k * 0.55f));
                // 仰视看到的多是背光的底面：用天色自发光补亮（近处 0.35、远处 0.75），不然一块块发黑
                mpb.SetColor("_EmissionColor", Color.Lerp(bc, haze, 0.5f) * (0.35f + 0.45f * k) * (ch == 2 ? 0.55f : 1f));
                r.SetPropertyBlock(mpb);
            }
        }
        float lastSunK = 1f;

        void Update()
        {
            if (!Placed) return;
            float t = Time.time;
            foreach (var (tr, p0, ph, amp) in floaters)
                if (tr) { tr.position = p0 + Vector3.up * amp * Mathf.Sin(t * 0.6f + ph); tr.Rotate(0, 0.5f * Time.deltaTime, 0, Space.World); }
        }

        // ───────── 程序建模：神殿 ─────────
        Transform Temple(int idx, float W, System.Random rnd)
        {
            var root = new GameObject("HeavenTemple" + idx).transform; root.SetParent(transform, false);
            float s = W / 3.2f;
            // 岩岛（神殿底下的倒锥形岩块）
            var isl = new GameObject("island"); isl.transform.SetParent(root, false); isl.transform.localPosition = Vector3.down * 0.02f * s;
            isl.AddComponent<MeshFilter>().sharedMesh = Island(W * 0.82f, rnd);
            isl.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
            var b = new MB();
            float D = 2.2f * s, colH = 1.55f * s, colR = 0.1f * s, step = 0.11f * s;
            // 三级台基
            for (int k = 0; k < 3; k++) b.Box(new Vector3(0, step * (k + 0.5f), 0), new Vector3(W - 0.18f * s * k, step, D - 0.18f * s * k), 0);
            float baseY = step * 3, ww = W - 0.54f * s - 0.3f * s, dd = D - 0.54f * s - 0.3f * s;
            // 柱子：正面 6 根、侧面 4 根（四角共用）
            var cols = new List<Vector3>();
            for (int i = 0; i < 6; i++) { float x = Mathf.Lerp(-ww / 2, ww / 2, i / 5f); cols.Add(new Vector3(x, 0, -dd / 2)); cols.Add(new Vector3(x, 0, dd / 2)); }
            for (int i = 1; i < 3; i++) { float z = Mathf.Lerp(-dd / 2, dd / 2, i / 3f); cols.Add(new Vector3(-ww / 2, 0, z)); cols.Add(new Vector3(ww / 2, 0, z)); }
            var colMesh = SkyBreak.ColumnMesh(colR, colH, 0, 12, colR * 0.12f, 0f, false);
            foreach (var c in cols)
            {
                b.Add(colMesh, new Vector3(c.x, baseY, c.z), 0);
                b.Box(new Vector3(c.x, baseY + colH + 0.03f * s, c.z), new Vector3(colR * 2.8f, 0.06f * s, colR * 2.8f), 0);   // 柱头方板
                b.Box(new Vector3(c.x, baseY + 0.03f * s, c.z), new Vector3(colR * 2.5f, 0.06f * s, colR * 2.5f), 0);           // 柱础
            }
            // 内殿墙
            b.Box(new Vector3(0, baseY + colH * 0.5f, 0), new Vector3(ww * 0.62f, colH, dd * 0.5f), 0);
            // 额枋（下沿一道金线）+ 檐口
            float eY = baseY + colH + 0.06f * s;
            b.Box(new Vector3(0, eY + 0.012f * s, 0), new Vector3(ww + colR * 3.2f, 0.024f * s, dd + colR * 3.2f), 1);
            b.Box(new Vector3(0, eY + 0.15f * s, 0), new Vector3(ww + colR * 3f, 0.25f * s, dd + colR * 3f), 0);
            b.Box(new Vector3(0, eY + 0.30f * s, 0), new Vector3(ww + colR * 4f, 0.06f * s, dd + colR * 4f), 0);
            // 山花 + 屋面（两坡）
            float rw = (ww + colR * 4f) / 2, rd = (dd + colR * 4f) / 2, rY = eY + 0.33f * s, rh = rw * Mathf.Tan(14f * Mathf.Deg2Rad);
            b.Gable(rw, rd, rY, rh, 0);
            // 屋脊两端的金色角饰
            b.Box(new Vector3(0, rY + rh + 0.05f * s, -rd), new Vector3(0.12f * s, 0.12f * s, 0.04f * s), 1);
            b.Box(new Vector3(0, rY + rh + 0.05f * s, rd), new Vector3(0.12f * s, 0.12f * s, 0.04f * s), 1);
            var tg = new GameObject("temple"); tg.transform.SetParent(root, false);
            tg.AddComponent<MeshFilter>().sharedMesh = b.Build("SW_HeavenTemple");
            var mr = tg.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { marbleMat, goldMat }; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            isl.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        /// <summary>环形柱廊（圆亭）：台基环 + N 根凹槽柱 + 额枋环（下沿金线）+ 檐口环。从下往上看：柱子向天顶汇聚，环底是一圈藻井样的平顶</summary>
        Transform Tholos(int idx, float rr, int n, System.Random rnd)
        {
            var root = new GameObject("HeavenTholos" + idx).transform; root.SetParent(transform, false);
            var b = new MB();
            float s = rr / 2.2f, colR = 0.085f * s, colH = 2.6f * s, w = 0.36f * s;
            b.Ring(rr - w * 0.6f, rr + w * 0.5f, -0.16f * s, 0f, 72, 0);
            b.Ring(rr - w * 0.5f - 0.02f * s, rr + w * 0.4f, -0.2f * s, -0.16f * s, 72, 1);
            var colMesh = SkyBreak.ColumnMesh(colR, colH, 0, 12, colR * 0.12f, 0f, false);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2 * i / n; var c = new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
                b.Add(colMesh, c, 0);
                b.Box(c + Vector3.up * (colH + 0.035f * s), new Vector3(colR * 2.8f, 0.07f * s, colR * 2.8f), 0);
                b.Box(c + Vector3.up * 0.035f * s, new Vector3(colR * 2.5f, 0.07f * s, colR * 2.5f), 0);
            }
            float eY = colH + 0.07f * s;
            b.Ring(rr - w * 0.45f, rr + w * 0.45f, eY, eY + 0.03f * s, 72, 1);
            b.Ring(rr - w * 0.45f, rr + w * 0.45f, eY + 0.03f * s, eY + 0.32f * s, 72, 0);
            b.Ring(rr - w * 0.65f, rr + w * 0.6f, eY + 0.32f * s, eY + 0.4f * s, 72, 0);
            var g = new GameObject("tholos"); g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = b.Build("SW_HeavenTholos");
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { marbleMat, goldMat }; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        /// <summary>倒锥形岩岛：顶面平（铺石），往下收成尖，每圈半径按角度起伏，像崩下来的一块山</summary>
        static Mesh Island(float diam, System.Random rnd)
        {
            float R = diam / 2; int seg = 22;
            float[] prof = { 1f, 1.02f, 0.92f, 0.7f, 0.45f, 0.2f, 0.02f };
            float[] ys = { 0f, -0.06f, -0.22f, -0.5f, -0.8f, -1.1f, -1.4f };
            float ph1 = (float)rnd.NextDouble() * 6f, ph2 = (float)rnd.NextDouble() * 6f;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int j = 0; j < prof.Length; j++)
                for (int i = 0; i < seg; i++)
                {
                    float a = Mathf.PI * 2 * i / seg;
                    float n = 1f + 0.12f * Mathf.Sin(a * 3 + ph1 + j * 0.7f) + 0.07f * Mathf.Sin(a * 7 + ph2 - j) + (j > 1 ? 0.1f * ((float)rnd.NextDouble() - 0.5f) : 0f);
                    v.Add(new Vector3(Mathf.Cos(a) * R * prof[j] * n, ys[j] * R + (j > 0 ? 0.08f * R * ((float)rnd.NextDouble() - 0.5f) : 0f), Mathf.Sin(a) * R * prof[j] * n));
                }
            for (int j = 0; j < prof.Length - 1; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a0 = j * seg + i, b0 = j * seg + (i + 1) % seg, c0 = (j + 1) * seg + (i + 1) % seg, d0 = (j + 1) * seg + i;
                    t.AddRange(new[] { a0, b0, c0, a0, c0, d0 });
                }
            int ctr = v.Count; v.Add(Vector3.zero);
            for (int i = 0; i < seg; i++) t.AddRange(new[] { ctr, (i + 1) % seg, i });
            // 绕序统一朝外：按面法线和“离中轴方向”比较，反的翻过来
            for (int k = 0; k < t.Count; k += 3)
            {
                Vector3 p0 = v[t[k]], p1 = v[t[k + 1]], p2 = v[t[k + 2]];
                var nn = Vector3.Cross(p1 - p0, p2 - p0); var mid = (p0 + p1 + p2) / 3f;
                var outDir = k >= (prof.Length - 1) * seg * 6 ? Vector3.up : new Vector3(mid.x, mid.y * 0.2f, mid.z);
                if (Vector3.Dot(nn, outDir) < 0) { int tmp = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = tmp; }
            }
            // 平直着色：拆顶点
            var fv = new List<Vector3>(); var ft = new List<int>();
            for (int k = 0; k < t.Count; k++) { fv.Add(v[t[k]]); ft.Add(k); }
            var m = new Mesh { name = "SW_HeavenIsland" }; m.SetVertices(fv); m.SetTriangles(ft, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh Cone(float r0, float r1, float h, int seg)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * r0); uv.Add(new Vector2(i / (float)seg * 4, 0));
                v.Add(d * r1 + Vector3.down * h); uv.Add(new Vector2(i / (float)seg * 4, 1));
            }
            for (int i = 0; i < seg; i++) { int a = i * 2; t.AddRange(new[] { a, a + 2, a + 3, a, a + 3, a + 1 }); }
            var m = new Mesh { name = "SW_HeavenRay" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// <summary>简单的多子网格拼装器（平直着色，箱体带平铺 UV）</summary>
        class MB
        {
            readonly List<Vector3> v = new(); readonly List<Vector3> n = new(); readonly List<Vector2> uv = new();
            readonly List<int>[] t = { new(), new() };
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, int sub)
            {
                int o = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); for (int i = 0; i < 4; i++) n.Add(nn);
                var u = Mathf.Abs(nn.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, nn).normalized; var w = Mathf.Abs(nn.y) > 0.5f ? Vector3.forward : Vector3.up;
                foreach (var p in new[] { a, b, c, d }) uv.Add(new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)) * 2f);
                bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), nn) > 0;
                if (ok) t[sub].AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); else t[sub].AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            public void Box(Vector3 c, Vector3 s, int sub)
            {
                var h = s * 0.5f;
                Vector3 P(float x, float y, float z) => c + new Vector3(h.x * x, h.y * y, h.z * z);
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), Vector3.up, sub);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), Vector3.down, sub);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), Vector3.back, sub);
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Vector3.forward, sub);
                Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), Vector3.left, sub);
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.right, sub);
            }
            public void Gable(float rw, float rd, float y, float h, int sub)
            {
                // 两片坡屋面
                var nl = new Vector3(-h, rw, 0).normalized; var nr = new Vector3(h, rw, 0).normalized;
                Quad(new Vector3(-rw, y, -rd), new Vector3(0, y + h, -rd), new Vector3(0, y + h, rd), new Vector3(-rw, y, rd), nl, sub);
                Quad(new Vector3(rw, y, -rd), new Vector3(0, y + h, -rd), new Vector3(0, y + h, rd), new Vector3(rw, y, rd), nr, sub);
                // 前后山花三角（退进 2 cm 像有檐口框）
                foreach (var zz in new[] { -rd, rd })
                {
                    var nn = zz < 0 ? Vector3.back : Vector3.forward;
                    int o = v.Count; v.Add(new Vector3(-rw, y, zz)); v.Add(new Vector3(rw, y, zz)); v.Add(new Vector3(0, y + h, zz));
                    for (int i = 0; i < 3; i++) { n.Add(nn); uv.Add(new Vector2(v[o + i].x, v[o + i].y) * 2f); }
                    bool ok = Vector3.Dot(Vector3.Cross(v[o + 1] - v[o], v[o + 2] - v[o]), nn) > 0;
                    if (ok) t[sub].AddRange(new[] { o, o + 1, o + 2 }); else t[sub].AddRange(new[] { o, o + 2, o + 1 });
                }
            }
            /// <summary>圆环带（矩形截面）：顶 / 底 / 内壁 / 外壁四个面，法线各自朝外</summary>
            public void Ring(float rIn, float rOut, float y0, float y1, int seg, int sub)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * 2 * i / seg, a1 = Mathf.PI * 2 * (i + 1) / seg;
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)); var dm = (d0 + d1).normalized;
                    Quad(d0 * rIn + Vector3.up * y1, d1 * rIn + Vector3.up * y1, d1 * rOut + Vector3.up * y1, d0 * rOut + Vector3.up * y1, Vector3.up, sub);
                    Quad(d0 * rIn + Vector3.up * y0, d1 * rIn + Vector3.up * y0, d1 * rOut + Vector3.up * y0, d0 * rOut + Vector3.up * y0, Vector3.down, sub);
                    Quad(d0 * rIn + Vector3.up * y0, d1 * rIn + Vector3.up * y0, d1 * rIn + Vector3.up * y1, d0 * rIn + Vector3.up * y1, -dm, sub);
                    Quad(d0 * rOut + Vector3.up * y0, d1 * rOut + Vector3.up * y0, d1 * rOut + Vector3.up * y1, d0 * rOut + Vector3.up * y1, dm, sub);
                }
            }
            public void Add(Mesh m, Vector3 off, int sub)
            {
                int o = v.Count; var mv = m.vertices; var mn = m.normals; var mu = m.uv;
                for (int i = 0; i < mv.Length; i++) { v.Add(mv[i] + off); n.Add(mn.Length > i ? mn[i] : Vector3.up); uv.Add(mu.Length > i ? mu[i] : Vector2.zero); }
                foreach (var idx in m.triangles) t[sub].Add(o + idx);
            }
            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = 2; m.SetTriangles(t[0], 0); m.SetTriangles(t[1], 1); m.RecalculateBounds();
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
