// 布景与氛围（希腊神殿 × 西式奇幻）：灯光与环境反射、井口（大理石石圈 + 发光刻铭 + 凹槽井身 + 金色雾层 + 遮挡体）、
// 云口（云团 + 月桂花环 + 金色微粒）、标尺（爱奥尼克柱座 + 金杖 + 月桂滑环）、三座鎏金火盆（命）。
// 透视（MR）约束：不用后处理；半透明一律预乘混合（Skywright/Glow），alpha 才对。
using UnityEngine;
using System.Collections.Generic;

namespace Skywright
{
    [DefaultExecutionOrder(40)]
    public class Scenery : MonoBehaviour
    {
        const float U = 0.05f;
        public SkyGame game;
        public float shaftDepth = 0.70f;      // 井身深度（不超过桌面到地面，否则会从地板“漏”出来）

        PropArt A => PropArt.I;
        GameTuning G => GameTuning.I;
        Transform root;
        Material runeMat, bottomMist, beam;
        public Material gold, marble;
        MeshRenderer platR;
        Light sun, wellLight;
        Transform laurelT; Vector3 wellC;
        readonly Transform[] mistDiscs = new Transform[6];
        const float FlameMin = 0.036f, FlameMax = 0.052f, FlameRate = 26f, GlowSize = 0.11f;   // 火舌大小（米）/ 每秒几缕 / 火光晕直径。11-28 用户：先嫌小（俯视）→ 加到 5.0～7.4 cm 又超出盆口 → 宽度收回盆口（6 cm）以内，靠铺满炭堆 + 更密显得满
        const int NB = 3;   // 三座火盆 = 三条命（11-27 试过五座，用户：还是三座）
        readonly ParticleSystem[] flames = new ParticleSystem[NB], smokes = new ParticleSystem[NB], sparks = new ParticleSystem[NB];
        readonly Material[] coalMats = new Material[NB];
        readonly float[] flameK = { 1, 1, 1 };
        readonly Transform[] glows = new Transform[NB];
        readonly AudioSource[] fireSnd = new AudioSource[NB]; float fireScale0 = 1f;   // 火盆燃烧声（CC0 壁炉录音循环，3D）
        int lives = NB;
        float runeGlow = 0.5f, hideTimer;
        public Transform slider, targetMark;
        public Transform RulerRoot { get; private set; }
        Transform[] drums; float[] drumK; MeshRenderer[] drumR; Transform rulerCap; Material rulerMarble, rulerGlow, rulerSeam; float rulerTopY;
        // 12-11 PICO 反馈“不理解为什么放下后右侧会升起”：① 一开局整根柱子就有淡淡的虚影直通柱头（= 终点）；
        //   ② 塔每长高一截，塔顶飞出一缕金光沿弧线落到柱子上，那一节才长出来（因果看得见），落下时一声金铃（一节比一节高）
        float[] wispArrive; bool[] wispSent; ParticleSystem wispPs; readonly System.Collections.Generic.List<(Vector3 a, Vector3 b, float t0, int i)> wisps = new();

        public static Scenery I { get; private set; }

        public void Build(SkyGame g, Quaternion facing)
        {
            game = g; I = this;
            if (!A) { Debug.LogWarning("[SW] 没有 PropArt 资源：先跑菜单 Skywright/Import Prop Art"); return; }
            root = new GameObject("Scenery").transform; root.SetParent(transform, false);
            wellC = new Vector3(g.wellCenter.x, g.tableTop, g.wellCenter.z);
            gold = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_Gold" };
            gold.SetColor("_BaseColor", new Color(1f, 0.84f, 0.52f)); gold.SetFloat("_Metallic", 1f); gold.SetFloat("_Smoothness", 0.82f);
            Lighting(facing);
            Well();
            // 11-28：真桌子 → 只写深度的桌面遮挡体（井里的东西只能从井口看见）；没有真桌子 → 立一座大理石祭坛当桌子（实心，井身藏在里面）
            if (g.RealTable) Occluder(true);
            else { Altar = VirtualAltar.Build(root, wellC, facing, 3.6f * U + 0.001f, A); Occluder(false); }
            Mouth(g.spawner.mouth);
            Ruler(facing);
        }

        // ───────── 灯光：暖金主光（左上方斜射，显浮雕）+ 冷色轮廓光（塔后方）+ 天空全景当环境反射 ─────────
        void Lighting(Quaternion facing)
        {
            Vector3 fwd = facing * Vector3.forward, right = facing * Vector3.right;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
            if (!sun) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.9f, 0.76f); sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.8f; sun.shadowBias = 0.02f; sun.shadowNormalBias = 0.2f;
            sun.transform.rotation = Quaternion.LookRotation((right * 0.65f + Vector3.down * 0.8f + fwd * 0.25f).normalized);
            var rim = new GameObject("RimLight").AddComponent<Light>(); rim.transform.SetParent(root, false);
            rim.type = LightType.Directional; rim.color = new Color(0.62f, 0.74f, 1f); rim.intensity = 0.55f; rim.shadows = LightShadows.None;
            rim.transform.rotation = Quaternion.LookRotation((-fwd * 0.85f + Vector3.down * 0.45f - right * 0.3f).normalized);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.62f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.49f, 0.41f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.19f, 0.15f);
            if (A.skyDawn)
            {
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = A.skyDawn; RenderSettings.reflectionIntensity = 0.9f;
            }
        }

        // ───────── 井 ─────────
        void Well()
        {
            var w = new GameObject("Well").transform; w.SetParent(root, false); w.position = wellC;
            // 石圈（模型中心在 4.3 格、桌面在 1.2 格）
            var rim = new GameObject("WellRim"); rim.transform.SetParent(w, false); rim.transform.localPosition = new Vector3(-4.3f * U, -1.2f * U, -4.3f * U);
            rim.AddComponent<MeshFilter>().sharedMesh = A.wellrim; rim.AddComponent<MeshRenderer>().sharedMaterial = A.wellrimMat;
            rim.layer = Layers.Table; rim.AddComponent<MeshCollider>().sharedMesh = A.wellrim;   // 碎块能落在石圈上（只和掉落物碰）
            // 石圈顶面的发光刻铭（一圈两遍）
            runeMat = new Material(A.rune) { mainTexture = A.runes };
            var rr = new GameObject("Runes"); rr.transform.SetParent(w, false);
            rr.AddComponent<MeshFilter>().sharedMesh = Lathe("SW_RuneRing", new[] { new Vector2(3.58f * U, 0.5f * U + 0.0004f), new Vector2(4.02f * U, 0.5f * U + 0.0004f) }, 192, Vector3.up, 2f, true);
            rr.AddComponent<MeshRenderer>().sharedMaterial = runeMat;
            // 井身：带凹槽的大理石筒，从石圈下沿一直到 shaftDepth
            var sh = new GameObject("Shaft"); sh.transform.SetParent(w, false);
            sh.AddComponent<MeshFilter>().sharedMesh = FlutedShaft(G.wellRadius, -1.2f * U + 0.002f, -shaftDepth, 24);
            marble = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_ShaftMarble" };
            marble.SetColor("_BaseColor", new Color(0.66f, 0.61f, 0.54f)); marble.SetFloat("_Smoothness", 0.5f);
            sh.AddComponent<MeshRenderer>().sharedMaterial = marble;
            // 金箍（几道细金带）
            foreach (float d in new[] { 0.10f, 0.24f, 0.42f })
            {
                var b = new GameObject("GoldBand"); b.transform.SetParent(w, false);
                b.AddComponent<MeshFilter>().sharedMesh = Lathe("SW_Band", new[] { new Vector2(G.wellRadius - 0.0005f, -d - 0.004f), new Vector2(G.wellRadius - 0.0005f, -d + 0.004f) }, 96, Vector3.zero, 1, false);
                b.AddComponent<MeshRenderer>().sharedMaterial = gold;
            }
            // 底座石台：大理石 + 金箔十六芒太阳嵌饰（外形和碰撞体一样：顶面 y = 0，厚 4 cm）
            var plat = game.tower.transform.Find("TowerBase/Platform");
            if (plat)
            {
                plat.GetComponent<MeshFilter>().sharedMesh = PlatformMesh(G.wellRadius - 0.003f, 0.04f);
                var pm = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_Platform" };
                pm.SetTexture("_BaseMap", A.platformAlbedo); pm.SetTexture("_BumpMap", A.platformNormal); pm.EnableKeyword("_NORMALMAP");
                pm.SetTexture("_MetallicGlossMap", A.platformMs); pm.EnableKeyword("_METALLICSPECGLOSSMAP"); pm.SetFloat("_Smoothness", 1f); pm.SetFloat("_Metallic", 1f);
                plat.GetComponent<MeshRenderer>().sharedMaterial = pm; platR = plat.GetComponent<MeshRenderer>();
            }
            // 从石台和井壁之间的缝里升起的金光（一圈光带，跟着石台一起下沉，没入井里后由井口边缘接着发光）
            var beamMat = A.Glow(A.beam, new Color(1.5f, 1.0f, 0.45f, 0.55f), 0.8f);
            var bm = new GameObject("RisingLight"); bm.transform.SetParent(plat ? plat : w, false);   // 跟着石台一起下沉
            bm.AddComponent<MeshFilter>().sharedMesh = Lathe("SW_Beam", new[] { new Vector2(G.wellRadius - 0.001f, -0.02f), new Vector2(G.wellRadius - 0.008f, 0.07f) }, 96, Vector3.zero, 3f, false);
            bm.AddComponent<MeshRenderer>().sharedMaterial = beamMat; beam = beamMat;
            // 井底的金光：点光源从下往上照（井壁和塔底染金），加一层层金雾（越深越浓，下沉的塔慢慢没进金光里）
            wellLight = new GameObject("WellGlow").AddComponent<Light>(); wellLight.transform.SetParent(w, false);
            wellLight.transform.localPosition = new Vector3(0, -0.22f, 0);
            wellLight.type = LightType.Point; wellLight.color = new Color(1f, 0.68f, 0.32f); wellLight.intensity = 1.6f; wellLight.range = 0.5f; wellLight.shadows = LightShadows.None;
            float[] depths = { 0.09f, 0.17f, 0.27f, 0.39f, 0.53f, shaftDepth - 0.02f };
            for (int i = 0; i < depths.Length; i++)
            {
                bool last = i == depths.Length - 1;
                var m = A.Glow(A.mist, last ? new Color(1.6f, 1.05f, 0.45f, 1f) : new Color(1.2f, 0.78f, 0.36f, 0.16f + 0.07f * i), last ? 0.2f : 0.45f);
                m.renderQueue = 3000 - i;   // 深的先画
                if (last) { m.mainTexture = null; bottomMist = m; }
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "Mist" + i;
                q.transform.SetParent(w, false); q.transform.localPosition = new Vector3(0, -depths[i], 0);
                q.transform.localRotation = Quaternion.Euler(90, i * 47, 0); q.transform.localScale = Vector3.one * G.wellRadius * 2.6f;
                q.GetComponent<Renderer>().sharedMaterial = m; mistDiscs[i] = q.transform;
            }
            // 井口上方的金色微粒（缓缓上升）
            var motes = Particles("Motes", w, A.Glow(A.spark, new Color(2.2f, 1.5f, 0.6f, 1f), 1f), 26);
            var mm = motes.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f); mm.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.01f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.025f); mm.simulationSpace = ParticleSystemSimulationSpace.World;
            var me = motes.emission; me.rateOverTime = 5;
            var ms = motes.shape; ms.shapeType = ParticleSystemShapeType.Cone; ms.angle = 4f; ms.radius = G.wellRadius * 0.9f; ms.rotation = new Vector3(-90, 0, 0);
            motes.transform.localPosition = new Vector3(0, 0.01f, 0);
            var mn = motes.noise; mn.enabled = true; mn.strength = 0.01f; mn.frequency = 2f;
            FadeInOut(motes);
            motes.Play();
        }

        // 遮挡体：桌面（挖掉井口）+ 四个侧面，到地面为止。只写深度：井里的东西只能从井口看见。
        /// <summary>虚拟祭坛（没有真桌子时）</summary>
        public Transform Altar { get; private set; }

        void Occluder(bool table)
        {
            float hx = game.tableSize.x / 2 - 0.002f, hz = game.tableSize.y / 2 - 0.002f, rh = 3.6f * U + 0.001f, top = -0.0015f, bot = -game.tableTop;
            var angs = new System.Collections.Generic.List<float>();
            for (int i = 0; i < 96; i++) angs.Add(Mathf.PI * 2 * i / 96);
            foreach (var (x, z) in new[] { (hx, hz), (-hx, hz), (-hx, -hz), (hx, -hz) }) { float a = Mathf.Atan2(z, x); angs.Add(a < 0 ? a + Mathf.PI * 2 : a); }
            angs.Sort();
            var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            Vector3 Rect(float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); float k = Mathf.Min(Mathf.Abs(c) > 1e-5f ? hx / Mathf.Abs(c) : 1e9f, Mathf.Abs(s) > 1e-5f ? hz / Mathf.Abs(s) : 1e9f); return new Vector3(c * k, top, s * k); }
            for (int i = 0; i < angs.Count; i++)
            {
                float a0 = angs[i], a1 = angs[(i + 1) % angs.Count];
                AddQuad(v, t, new Vector3(Mathf.Cos(a0) * rh, top, Mathf.Sin(a0) * rh), new Vector3(Mathf.Cos(a1) * rh, top, Mathf.Sin(a1) * rh), Rect(a1), Rect(a0), Vector3.up);
            }
            var cs = new[] { new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz), new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz) };
            for (int i = 0; i < 4; i++)
            {
                var a = cs[i]; var b = cs[(i + 1) % 4]; var o = ((a + b) * 0.5f).normalized; o.y = 0;
                AddQuad(v, t, a + Vector3.up * top, b + Vector3.up * top, b + Vector3.up * bot, a + Vector3.up * bot, o);
            }
            var mesh = new Mesh { name = "SW_Occluder" }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            // 地面遮挡体：地板以下的虚拟物体（爆发时巨柱的下端等）一律看不见
            var fl = new GameObject("FloorOccluder"); fl.transform.SetParent(root, false); fl.transform.position = new Vector3(wellC.x, 0.0005f, wellC.z);
            var fm = new Mesh { name = "SW_FloorOccluder" }; float F = 4f;
            fm.vertices = new[] { new Vector3(-F, 0, -F), new Vector3(-F, 0, F), new Vector3(F, 0, F), new Vector3(F, 0, -F) }; fm.triangles = new[] { 0, 1, 2, 0, 2, 3 }; fm.RecalculateNormals(); fm.RecalculateBounds();
            fl.AddComponent<MeshFilter>().sharedMesh = fm;
            var flr = fl.AddComponent<MeshRenderer>(); flr.sharedMaterial = new Material(A.occluder); flr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; flr.receiveShadows = false;
            if (!table) return;   // 虚拟祭坛：坛身就是实心遮挡，不要只写深度的桌面（否则会把祭坛自己的侧面挡掉）
            var go = new GameObject("TableOccluder"); go.transform.SetParent(root, false); go.transform.position = wellC;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(A.occluder); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = false;
        }

        // ───────── 云口：云团托着一圈月桂花环，碎块浮在花环上方 ─────────
        void Mouth(Transform mouth)
        {
            if (!mouth) return;
            var m = new GameObject("MouthArt").transform; m.SetParent(mouth, false);
            laurelT = new GameObject("Laurel").transform; laurelT.SetParent(m, false); laurelT.localPosition = new Vector3(0, -0.088f, 0);
            var lp = new GameObject("mesh"); lp.transform.SetParent(laurelT, false); lp.transform.localPosition = new Vector3(-1.8f * U, -0.1f * U, -1.8f * U);
            lp.AddComponent<MeshFilter>().sharedMesh = A.laurel; lp.AddComponent<MeshRenderer>().sharedMaterial = A.laurelMat;
            // 云团：暖白，偏金的底；只在花环一圈和下方
            for (int k = 0; k < 2; k++)
            {
                // 写实云气（照片质感的烟雾团）：画出来的云在真实房间里像剪纸（用户两次反馈“云很假”）
                var c = Particles("Clouds" + k, laurelT, A.Cloud(A.dustAtlas ? A.dustAtlas : A.clouds[k], k == 0 ? new Color(1.05f, 1.04f, 1.02f, 0.42f) : new Color(1.06f, 1f, 0.9f, 0.3f), 0.2f), 30);
                if (A.dustAtlas) CloudSheet(c, 2, 2, 3);
                mouthClouds.Add(c);
                c.transform.localPosition = new Vector3(0, k == 0 ? -0.012f : -0.027f, 0);   // 挂在花环下，跟着花环升降
                var mm = c.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f); mm.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
                mm.startSpeed = new ParticleSystem.MinMaxCurve(0.002f, 0.006f); mm.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); mm.prewarm = true;
                var e = c.emission; e.rateOverTime = k == 0 ? 4f : 2.5f;   // 下层少一些：云垫子别盖住花环
                var s = c.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = 0.075f; s.radiusThickness = 0.6f; s.rotation = new Vector3(-90, 0, 0);
                var rot = c.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                FadeInOut(c, 0.25f);
                c.GetComponent<ParticleSystemRenderer>().sortingFudge = k;
                c.Play();
            }
            var sp = Particles("MouthMotes", m, A.Glow(A.spark, new Color(2.4f, 1.6f, 0.6f, 1f), 1f), 20);
            var sm = sp.main; sm.startLifetime = 2.5f; sm.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f); sm.startSpeed = 0.012f;
            var se = sp.emission; se.rateOverTime = 5;
            var ss = sp.shape; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 8f; ss.radius = 0.09f; ss.rotation = new Vector3(-90, 0, 0);
            sp.transform.localPosition = new Vector3(0, -0.09f, 0);
            FadeInOut(sp); sp.Play();
        }

        // ───────── 标尺：爱奥尼克柱 + 柱头当底座，金杖直通天花板；月桂滑环表示进度；三座鎏金火盆 = 三条命 ─────────
        void Ruler(Quaternion facing)
        {
            var art = PieceArt.I;
            var r = new GameObject("RulerArt").transform; r.SetParent(root, false); RulerRoot = r;
            r.SetPositionAndRotation(wellC + facing * new Vector3(0.30f, 0, -0.04f), facing);
            Transform Piece(Shape s, Vector3 lp)
            {
                var g = new GameObject(s.ToString()); g.transform.SetParent(r, false);
                var sz = PieceShapes.Get(s).size * Grid.U; g.transform.localPosition = lp - new Vector3(sz.x / 2, 0, sz.z / 2);
                g.AddComponent<MeshFilter>().sharedMesh = art.meshes[(int)s]; g.AddComponent<MeshRenderer>().sharedMaterial = art.materials[(int)s];
                return g.transform;
            }
            // 高度标尺 = 一根细长的罗马柱：进度每涨一截，就从下面长出一节凹槽鼓石；快到天花板时最上一节发金光；到顶盖上柱头。
            // 柱础（两道圆环 + 方形底座的简化），柱身半径 2.2 cm，总高 = 桌面到天花板。
            rulerMarble = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_RulerMarble" };
            rulerMarble.SetColor("_BaseColor", new Color(0.93f, 0.9f, 0.84f)); rulerMarble.SetFloat("_Smoothness", 0.5f);
            if (A.marbleTile) { rulerMarble.SetTexture("_BaseMap", A.marbleTile); rulerMarble.SetTexture("_BumpMap", A.marbleTileN); rulerMarble.EnableKeyword("_NORMALMAP"); rulerMarble.SetFloat("_BumpScale", 0.5f); }
            rulerSeam = new Material(rulerMarble) { name = "SW_RulerSeam" }; rulerSeam.SetColor("_BaseColor", new Color(0.5f, 0.47f, 0.42f));
            rulerGlow = new Material(rulerMarble) { name = "SW_RulerGlow" }; rulerGlow.EnableKeyword("_EMISSION"); rulerGlow.SetColor("_EmissionColor", Color.black);
            const float RR = 0.035f;   // 柱身半径（7 cm 粗：再细就像杆子）
            void Ring(string n, float rad, float y0, float y1, Material m)
            {
                var g = new GameObject(n); g.transform.SetParent(r, false);
                g.AddComponent<MeshFilter>().sharedMesh = SkyBreak.ColumnMesh(rad, y1, y0, 0, 0, 0);
                g.AddComponent<MeshRenderer>().sharedMaterial = m;
                var cap = new GameObject(n + "Top"); cap.transform.SetParent(g.transform, false);   // 顶面圆盖
                cap.AddComponent<MeshFilter>().sharedMesh = Lathe("SW_Disc", new[] { new Vector2(0.0001f, y1), new Vector2(rad, y1) }, 40, Vector3.up, 1, false);
                cap.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
            Ring("Plinth", 0.058f, 0f, 0.016f, rulerMarble);
            Ring("Torus1", 0.05f, 0.016f, 0.028f, rulerMarble);
            Ring("GoldBand", 0.044f, 0.028f, 0.032f, gold);
            Ring("Torus2", 0.042f, 0.032f, 0.042f, rulerMarble);
            float baseY = 0.042f, capH = 0.05f, len = game.ceiling - game.tableTop - baseY - capH;
            int N = Mathf.Clamp(Mathf.RoundToInt(len / 0.1f), 8, 22); float dh = len / N;
            drums = new Transform[N]; drumK = new float[N]; drumR = new MeshRenderer[N];
            for (int i = 0; i < N; i++)
            {
                var d = new GameObject("Drum" + i).transform; d.SetParent(r, false); d.localPosition = new Vector3(0, baseY + i * dh, 0);
                var mg = new GameObject("mesh"); mg.transform.SetParent(d, false);
                mg.AddComponent<MeshFilter>().sharedMesh = SkyBreak.ColumnMesh(RR, dh - 0.001f, 0.001f, 12, 0.0025f, i * 0.37f, true);   // 封顶截面（不封像空心管）
                drumR[i] = mg.AddComponent<MeshRenderer>(); drumR[i].sharedMaterial = rulerMarble;
                var seam = new GameObject("seam"); seam.transform.SetParent(d, false);   // 接缝：略内收的暗缝（真实石柱的鼓石接缝，不用金线——金线一节节像竹子）
                seam.AddComponent<MeshFilter>().sharedMesh = SkyBreak.ColumnMesh(RR - 0.004f, dh, dh - 0.0018f, 0, 0, 0);
                seam.AddComponent<MeshRenderer>().sharedMaterial = rulerSeam;
                d.localScale = new Vector3(1, 0.0001f, 1); d.gameObject.SetActive(false);
                drums[i] = d;
            }
            rulerTopY = baseY + len;
            wispArrive = new float[N]; wispSent = new bool[N];
            // 虚影：整根柱身 + 柱头，淡白半透明（比实心柱细 2 mm，长出来的鼓石正好盖住它）
            var ghostMat = A.Glow(Texture2D.whiteTexture, new Color(1f, 0.93f, 0.8f, 0.13f), 0.15f);
            var gh = new GameObject("RulerGhost"); gh.transform.SetParent(r, false);
            gh.AddComponent<MeshFilter>().sharedMesh = SkyBreak.ColumnMesh(RR - 0.002f, baseY + len, baseY, 12, 0.0025f, 0f, true);
            var ghr = gh.AddComponent<MeshRenderer>(); ghr.sharedMaterial = ghostMat; ghr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (art && art.Has(Shape.Capital))
            {
                var gc = new GameObject("RulerGhostCapital"); gc.transform.SetParent(r, false); gc.transform.localPosition = new Vector3(0, baseY + len, 0); gc.transform.localScale = Vector3.one * 0.8f;
                var gcm = new GameObject("mesh"); gcm.transform.SetParent(gc.transform, false);
                var gsz = PieceShapes.Get(Shape.Capital).size * Grid.U; gcm.transform.localPosition = new Vector3(-gsz.x / 2, 0, -gsz.z / 2);
                gcm.AddComponent<MeshFilter>().sharedMesh = art.meshes[(int)Shape.Capital];
                var gcr = gcm.AddComponent<MeshRenderer>(); gcr.sharedMaterial = A.Glow(Texture2D.whiteTexture, new Color(1.2f, 0.95f, 0.6f, 0.22f), 0.35f); gcr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // 金光：一个世界空间粒子系统，飞行中的每缕光每帧沿弧线发几颗粒子（光头 + 拖尾）
            wispPs = Particles("RulerWisps", r, A.Glow(A.spark ? A.spark : A.mist, new Color(2.2f, 1.5f, 0.65f, 1f), 1f), 600);
            { var wm = wispPs.main; wm.simulationSpace = ParticleSystemSimulationSpace.World; wm.playOnAwake = true; wm.loop = true; var we = wispPs.emission; we.rateOverTime = 0;
              var ws = wispPs.shape; ws.enabled = false; var wc = wispPs.colorOverLifetime; wc.enabled = true;
              var wg = new Gradient(); wg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.6f), 0), new GradientColorKey(new Color(1f, 0.55f, 0.2f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); wc.color = wg;
              wispPs.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard; wispPs.Play(); }
            // 到顶的柱头（碎块美术的 Capital 缩小到 5 cm 宽）
            if (art && art.Has(Shape.Capital))
            {
                rulerCap = new GameObject("RulerCapital").transform; rulerCap.SetParent(r, false); rulerCap.localPosition = new Vector3(0, rulerTopY, 0);
                var cg = new GameObject("mesh"); cg.transform.SetParent(rulerCap, false);
                var csz = PieceShapes.Get(Shape.Capital).size * Grid.U; cg.transform.localPosition = new Vector3(-csz.x / 2, 0, -csz.z / 2);
                cg.AddComponent<MeshFilter>().sharedMesh = art.meshes[(int)Shape.Capital]; cg.AddComponent<MeshRenderer>().sharedMaterial = art.materials[(int)Shape.Capital];
                rulerCap.localScale = Vector3.zero;   // 到顶时长到 0.8 倍（8 cm 宽，比柱身略宽）
            }
            // SkyGame 用 slider 判断“有美术标尺”；这里只当进度高度标记（不显示）
            slider = new GameObject("ProgressMark").transform; slider.SetParent(r, false); slider.localPosition = new Vector3(0, baseY, 0);
            targetMark = new GameObject("TargetMark").transform; targetMark.SetParent(r, false); targetMark.localPosition = new Vector3(0, rulerTopY, 0);
            // 火盆：玩家这一侧排成一行
            for (int i = 0; i < NB; i++)
            {
                var b = new GameObject("Brazier" + i).transform; b.SetParent(r, false); b.localPosition = new Vector3(-0.07f + i * 0.07f, 0, -0.10f);   // 火盆 6 cm 宽，一排三座，中心间距 7 cm（不互相插）
                var bm = new GameObject("mesh"); bm.transform.SetParent(b, false); bm.transform.localPosition = new Vector3(-0.6f * U, 0, -0.6f * U);
                bm.AddComponent<MeshFilter>().sharedMesh = A.brazier; bm.AddComponent<MeshRenderer>().sharedMaterial = A.brazierMat;
                // 11-27 重做火（用户：火的效果不好看 —— 原来是同一张尖锥贴图一颗颗往上冒，一排排小尖角、盆里空的）：
                //   ① 盆里一堆焦黑炭块，缝隙里透出呼吸流动的橙红余火（SW_Coals，不透明）；
                //   ② 火舌用 16 帧序列帧（冒出 → 拉长翻卷 → 顶端断开散掉），每颗随机左右翻转、轻微倾斜，根部白黄、身子橙、尾巴暗红；
                //   ③ 偶尔几粒火星打着旋往上飘。熄灭时三样一起慢慢弱下去，炭冷成灰黑。
                var coal = new GameObject("Coals"); coal.transform.SetParent(b, false);
                coal.AddComponent<MeshFilter>().sharedMesh = CoalBed(11 + i);
                var cm = A.coals ? new Material(A.coals) { enableInstancing = true } : A.brazierMat;
                coal.AddComponent<MeshRenderer>().sharedMaterial = cm; coalMats[i] = A.coals ? cm : null;
                var f = Particles("Flame", b, A.Glow(A.flameSheet ? A.flameSheet : A.flame, new Color(1.9f, 1.35f, 0.95f, 1f), 0.8f), 30);
                f.transform.localPosition = new Vector3(0, 0.044f, 0);
                var fm = f.main; fm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.0f); fm.startSize = new ParticleSystem.MinMaxCurve(FlameMin, FlameMax);
                fm.startSpeed = new ParticleSystem.MinMaxCurve(0.012f, 0.028f); fm.simulationSpace = ParticleSystemSimulationSpace.World;
                fm.startRotation = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
                var fe = f.emission; fe.rateOverTime = FlameRate;
                var fs = f.shape; fs.shapeType = ParticleSystemShapeType.Circle; fs.radius = 0.013f; fs.rotation = new Vector3(-90, 0, 0); fs.radiusThickness = 1f;   // 火舌铺满炭堆（俯视时是一整盆火，不是中间一小簇）
                if (A.flameSheet) { var ft = f.textureSheetAnimation; ft.enabled = true; ft.mode = ParticleSystemAnimationMode.Grid; ft.numTilesX = 4; ft.numTilesY = 4; ft.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, 1)); ft.cycleCount = 1; }
                var sol = f.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.75f), new Keyframe(0.35f, 1f), new Keyframe(1, 0.85f)));
                var fcl = f.colorOverLifetime; fcl.enabled = true;
                var fg = new Gradient(); fg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.85f), 0), new GradientColorKey(new Color(1f, 0.78f, 0.5f), 0.45f), new GradientColorKey(new Color(0.85f, 0.32f, 0.12f), 1) },
                    new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0, 1) });
                fcl.color = fg;
                var fn = f.noise; fn.enabled = true; fn.strength = 0.008f; fn.frequency = 3f; fn.scrollSpeed = 0.6f;
                var fr = f.GetComponent<ParticleSystemRenderer>(); fr.renderMode = ParticleSystemRenderMode.Billboard;
                fr.pivot = new Vector3(0, 0.38f, 0);   // 火舌根部落在炭上（序列帧里火的根在格子下方）
                fr.flip = new Vector3(0.5f, 0, 0);     // 一半左右翻转，不会每颗都往同一边歪
                fr.sortingFudge = 2f;
                f.Play(); flames[i] = f;
                var spk = Particles("Sparks", b, A.Glow(A.spark, new Color(2.6f, 1.5f, 0.6f, 1f), 1f), 16);
                spk.transform.localPosition = new Vector3(0, 0.046f, 0);
                var sm = spk.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f); sm.startSize = new ParticleSystem.MinMaxCurve(0.0022f, 0.0038f);
                sm.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.11f); sm.simulationSpace = ParticleSystemSimulationSpace.World; sm.gravityModifier = -0.015f;
                var se = spk.emission; se.rateOverTime = 2.5f;
                var ss = spk.shape; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 14f; ss.radius = 0.01f; ss.rotation = new Vector3(-90, 0, 0);
                var sn = spk.noise; sn.enabled = true; sn.strength = 0.05f; sn.frequency = 2.2f; sn.scrollSpeed = 0.8f;
                var scl = spk.colorOverLifetime; scl.enabled = true;
                var sg = new Gradient(); sg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.6f), 0), new GradientColorKey(new Color(1f, 0.45f, 0.12f), 0.5f), new GradientColorKey(new Color(0.6f, 0.12f, 0.03f), 1) },
                    new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0, 1) });
                scl.color = sg;
                var sr = spk.GetComponent<ParticleSystemRenderer>(); sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = 0.06f; sr.lengthScale = 1.2f;
                spk.Play(); sparks[i] = spk;
                // 火光：一团常驻的柔光（随火苗大小变化）
                var gl = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(gl.GetComponent<Collider>()); gl.name = "FireGlow";
                gl.transform.SetParent(b, false); gl.transform.localPosition = new Vector3(0, 1.4f * U, 0); gl.transform.localScale = Vector3.one * GlowSize;
                gl.GetComponent<Renderer>().sharedMaterial = A.Glow(A.mist, new Color(1.6f, 0.8f, 0.3f, 0.5f), 1f); glows[i] = gl.transform;
                // 熄灭的烟（11-26 用户：原来的烟太假 = 画风云贴片一下喷出来）：照片质感烟雾，一缕细烟持续升 3.5 秒，边升边打卷、变宽、变淡；开头飘几粒余烬
                var sk = Particles("Smoke", b, A.Cloud(A.dustAtlas ? A.dustAtlas : A.clouds[2], new Color(0.82f, 0.80f, 0.78f, 0.30f), 0f), 60);
                if (A.dustAtlas) CloudSheet(sk, 2, 2, 3);
                sk.transform.localPosition = new Vector3(0, 1.05f * U, 0);
                var km = sk.main; km.duration = 3.5f; km.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f); km.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.026f);
                km.startSpeed = new ParticleSystem.MinMaxCurve(0.035f, 0.06f); km.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                km.loop = false; km.playOnAwake = false; km.simulationSpace = ParticleSystemSimulationSpace.World;
                var ke = sk.emission; ke.rateOverTime = new ParticleSystem.MinMaxCurve(14f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.25f, 0.8f), new Keyframe(1, 0)));
                var ks = sk.shape; ks.shapeType = ParticleSystemShapeType.Cone; ks.angle = 4f; ks.radius = 0.006f; ks.rotation = new Vector3(-90, 0, 0);
                var ksz = sk.sizeOverLifetime; ksz.enabled = true; ksz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.4f, 1.6f), new Keyframe(1, 3.2f)));
                var kn = sk.noise; kn.enabled = true; kn.strength = 0.025f; kn.frequency = 1.4f; kn.scrollSpeed = 0.3f; kn.damping = true;
                var kr = sk.rotationOverLifetime; kr.enabled = true; kr.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
                var kv = sk.velocityOverLifetime; kv.enabled = true; kv.space = ParticleSystemSimulationSpace.World; kv.x = new ParticleSystem.MinMaxCurve(-0.004f, 0.006f); kv.y = new ParticleSystem.MinMaxCurve(0.0f, 0.0f); kv.z = new ParticleSystem.MinMaxCurve(-0.004f, 0.004f);
                var kc = sk.colorOverLifetime; kc.enabled = true;
                var kg = new Gradient(); kg.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.55f, 0.6f), new GradientAlphaKey(0, 1) });
                kc.color = kg;
                sk.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
                // 余烬：几粒橙色火星往上飘、1 秒内暗下去（作为烟的子物体，一起播放）
                var em = Particles("Embers", sk.transform, A.Glow(A.flame, new Color(2.4f, 1.1f, 0.35f, 1f), 1f), 10);
                em.transform.localPosition = Vector3.zero;
                var emm = em.main; emm.duration = 0.6f; emm.loop = false; emm.playOnAwake = false; emm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                emm.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.005f); emm.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.1f); emm.simulationSpace = ParticleSystemSimulationSpace.World;
                emm.gravityModifier = -0.02f;
                var eme = em.emission; eme.rateOverTime = 0; eme.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 4), new ParticleSystem.Burst(0.35f, 3) });
                var ems = em.shape; ems.shapeType = ParticleSystemShapeType.Cone; ems.angle = 18f; ems.radius = 0.012f; ems.rotation = new Vector3(-90, 0, 0);
                var emn = em.noise; emn.enabled = true; emn.strength = 0.03f; emn.frequency = 3f;
                var ecl = em.colorOverLifetime; ecl.enabled = true;
                var eg = new Gradient(); eg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.5f), 0), new GradientColorKey(new Color(0.8f, 0.25f, 0.05f), 1) },
                    new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0, 1) });
                ecl.color = eg;
                em.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
                smokes[i] = sk;
                // 燃烧声：每座火盆一个 3D 声源，三座错开起点（不会三个一模一样同步）
                var clip = AudioBank.I ? AudioBank.I.Get("brazier_loop") : null;
                if (clip)
                {
                    var a = b.gameObject.AddComponent<AudioSource>(); a.clip = clip; a.loop = true; a.playOnAwake = false;
                    a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 0.25f; a.maxDistance = 3.5f; a.dopplerLevel = 0;
                    a.volume = 0; a.time = clip.length * i / 3f; a.pitch = 0.97f + 0.03f * i; a.Play(); fireSnd[i] = a;
                }
            }
            fireScale0 = Mathf.Max(1e-4f, r.lossyScale.y);
        }

        // ── 12-12 塔下沉的提示（PICO 反馈“不理解为什么放下后右侧会升起”的根源：放一块，整座塔往井里沉）：
        //    沉的时候井口刻铭亮起、石圈内沿扬起一圈石粉、低沉的石磨声；不沉了就慢慢平息。和罗马柱长一节同时发生 ──
        float sinkK; ParticleSystem rimDust; AudioSource grind;
        void SinkCue(float dt)
        {
            bool sinking = game.tower.SinkRate > 0.001f && game.state is GameState.Playing or GameState.Holding;
            sinkK = Mathf.MoveTowards(sinkK, sinking ? 1f : 0f, dt * (sinking ? 5f : 1.5f));
            if (!rimDust && A)
            {
                rimDust = Particles("RimDust", root, A.Glow(A.dustAtlas ? A.dustAtlas : A.mist, new Color(1f, 0.96f, 0.88f, 0.45f), 0f), 80);
                if (A.dustAtlas) CloudSheet(rimDust, 2, 0, 3);
                rimDust.transform.position = wellC + Vector3.up * 0.026f;
                var m = rimDust.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.025f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.03f); m.gravityModifier = -0.01f;
                var sh = rimDust.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = G.wellRadius; sh.radiusThickness = 0.05f; sh.rotation = new Vector3(-90, 0, 0);
                FadeInOut(rimDust, 0.25f); rimDust.Play();
            }
            if (rimDust) { var e = rimDust.emission; e.rateOverTime = 30f * sinkK; }
            if (!grind && sinkK > 0.01f) { grind = Sfx.Loop("burst_rise", wellC, 0f); if (grind) { grind.pitch = 1.35f; grind.spatialBlend = 1f; grind.minDistance = 0.3f; grind.maxDistance = 3f; } }
            if (grind) grind.volume = 0.22f * sinkK * Sfx.SfxVolume * (game.Paused ? 0f : 1f);
        }

        // ── 12-12 掉块 → 一缕烟飞去把一盆火压灭（看得出“掉一块 = 灭一盆火”）──
        int pendingLives = -1; ParticleSystem smokeTrail;
        readonly List<(Vector3 a, int idx, float t0)> smokeWisps = new();
        public void LoseLifeFrom(Vector3 from, int target)
        {
            if (!flames[0]) return;
            if (pendingLives < 0 || pendingLives > lives) pendingLives = lives;
            if (target >= pendingLives) return;
            for (int i = pendingLives - 1; i >= target; i--) smokeWisps.Add((from, i, Time.time + (pendingLives - 1 - i) * 0.25f));
            pendingLives = target;
            Sfx.Play("release", from, 0.3f, 0.7f);
        }
        void UpdateSmokeWisps()
        {
            if (smokeWisps.Count == 0 || !A) return;
            if (!smokeTrail)
            {
                smokeTrail = Particles("LifeSmoke", root, A.Cloud(A.dustAtlas ? A.dustAtlas : A.mist, new Color(0.42f, 0.40f, 0.38f, 0.75f), 0f), 400);
                if (A.dustAtlas) CloudSheet(smokeTrail, 2, 2, 3);
                var m = smokeTrail.main; m.simulationSpace = ParticleSystemSimulationSpace.World; var e = smokeTrail.emission; e.rateOverTime = 0; var sh = smokeTrail.shape; sh.enabled = false;
                var col = smokeTrail.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
                smokeTrail.Play();
            }
            for (int k = smokeWisps.Count - 1; k >= 0; k--)
            {
                var (a, idx, t0) = smokeWisps[k];
                if (Time.time < t0) continue;
                var b = flames[idx].transform.position + Vector3.up * 0.03f;
                float u = Mathf.Clamp01((Time.time - t0) / 1.1f), e = u * u * (3f - 2f * u);
                var mid = (a + b) * 0.5f + Vector3.up * (0.12f + 0.3f * Vector3.Distance(a, b));
                var head = Vector3.Lerp(Vector3.Lerp(a, mid, e), Vector3.Lerp(mid, b, e), e);
                for (int j = 0; j < 3; j++)
                {
                    var ep = new ParticleSystem.EmitParams { position = head + Random.insideUnitSphere * 0.008f, velocity = Random.insideUnitSphere * 0.012f + Vector3.up * 0.012f, startSize = Random.Range(0.024f, 0.042f), startLifetime = Random.Range(0.6f, 1.0f), rotation = Random.Range(0f, 360f), startColor = Color.white };
                    smokeTrail.Emit(ep, 1);
                }
                if (u >= 1f) { smokeWisps.RemoveAt(k); if (idx < lives) SetLives(idx); }
            }
        }

        /// <summary>命数变化：多出来的火盆熄灭（火苗缩小 → 冒一股烟）；重开时重新点燃</summary>
        public void SetLives(int n)
        {
            if (!flames[0]) return;
            for (int i = 0; i < NB; i++)
            {
                bool on = i < n, was = i < lives;
                if (was && !on && smokes[i]) { smokes[i].Play(); Sfx.Play("life_lost", smokes[i].transform.position, 0.8f); }
                if (on && !flames[i].isPlaying) flames[i].Play();
                if (on && sparks[i] && !sparks[i].isPlaying) sparks[i].Play();
            }
            lives = n;
            if (pendingLives < 0 || n > pendingLives || smokeWisps.Count == 0) pendingLives = n;
            if (n == NB) smokeWisps.Clear();
        }

        void Update()
        {
            if (!root || !game) return;
            float dt = Time.deltaTime;
            // 火盆燃烧声：亮着的火盆 0.22（很轻的环境声），熄灭时 1.5 秒淡出，重燃时淡入；跟着场景进出的缩放一起出现 / 消失
            for (int i = 0; i < NB; i++)
            {
                var a = fireSnd[i]; if (!a) continue;
                float sc = Mathf.Clamp01(a.transform.lossyScale.y / fireScale0);
                float want = (i < lives ? 0.2f : 0f) * Sfx.SfxVolume * sc;
                a.volume = Mathf.MoveTowards(a.volume, want, Time.unscaledDeltaTime / 1.5f * 0.22f);
            }
            // 刻铭：平时微光；接近目标渐亮；稳住时越来越亮；爆发时全亮；失败时暗下去
            float target = game.state switch
            {
                GameState.Holding => 1.1f + game.hold / G.holdSeconds * 1.4f,
                GameState.Burst or GameState.Won => 3f,
                GameState.Lost => 0.12f,
                _ => 0.45f + 0.45f * Mathf.Clamp01(game.Progress),
            };
            target += 2.2f * Mathf.Exp(-(Time.time - game.milestoneTime) * 1.3f);   // 无尽升层：刻铭亮一下再慢慢回落
            SinkCue(dt); target += 0.9f * sinkK;   // 12-12：塔往井里沉的时候刻铭亮起（“井在把塔吞下去”）
            runeGlow = Mathf.Lerp(runeGlow, target, 1 - Mathf.Exp(-dt * 3f));
            UpdateSmokeWisps();
            if (runeMat) { runeMat.SetFloat("_Glow", runeGlow); runeMat.SetFloat("_Flow", game.state == GameState.Holding ? 1f : 0.3f); }
            if (wellLight) wellLight.intensity = 1.3f + 0.5f * runeGlow + 0.08f * Mathf.Sin(Time.time * 2.1f);
            if (beam) beam.SetColor("_Color", new Color(1.6f, 1.05f, 0.45f, 1f) * (0.25f + 0.2f * runeGlow + 0.05f * Mathf.Sin(Time.time * 1.3f)));
            if (bottomMist) bottomMist.SetColor("_Color", new Color(1.6f, 1.05f, 0.45f, 1f) * (0.8f + 0.3f * runeGlow));
            for (int i = 0; i < mistDiscs.Length; i++) if (mistDiscs[i]) mistDiscs[i].Rotate(0, 0, dt * (i % 2 == 0 ? 6f : -4f), Space.Self);
            if (drums != null)
            {
                int N = drums.Length; float prog = Mathf.Clamp01(game.Progress);
                int want = Mathf.Clamp(Mathf.FloorToInt(prog * N + 0.001f), 0, N);
                if (game.state is GameState.Holding or GameState.Burst or GameState.Won) want = N;
                for (int i = 0; i < N; i++)
                {
                    // 一节一节长：下面的长满了上面才开始长（0.35 秒一节，末尾略冲过头再落定）
                    bool on = i < want && (i == 0 || drumK[i - 1] > 0.95f);
                    // 金光先飞到再长（破顶 / 结算时整根一口气长满，不飞光）
                    bool flyable = game.state is GameState.Playing or GameState.Holding;
                    if (on && !wispSent[i] && drumK[i] < 0.01f && flyable) LaunchWisp(i);
                    if (!on && drumK[i] < 0.01f) wispSent[i] = false;
                    if (on && flyable && Time.time < wispArrive[i]) on = false;
                    drumK[i] = Mathf.MoveTowards(drumK[i], on ? 1f : 0f, dt / 0.35f);
                    float k = drumK[i];
                    bool vis = k > 0.001f; if (drums[i].gameObject.activeSelf != vis) drums[i].gameObject.SetActive(vis);
                    if (!vis) continue;
                    float e = k < 1f ? 1f + 0.08f * Mathf.Sin(k * Mathf.PI) - (1 - k) * (1 - k) * 1f : 1f;
                    drums[i].localScale = new Vector3(1, Mathf.Max(0.0001f, Mathf.Min(k * 1.08f, e)), 1);
                }
                // 最上面已长出的那节：离天花板还剩 ≤ 2 节时慢慢发金光（提醒“快顶到了”）
                int top = -1; for (int i = N - 1; i >= 0; i--) if (drumK[i] > 0.5f) { top = i; break; }
                float near = top < 0 ? 0f : Mathf.Clamp01((top - (N - 4)) / 3f);
                for (int i = 0; i < N; i++)
                {
                    var want2 = i == top && near > 0 ? rulerGlow : rulerMarble;
                    if (drumR[i].sharedMaterial != want2) drumR[i].sharedMaterial = want2;
                }
                rulerGlow.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.22f) * near * (0.35f + 0.25f * Mathf.Sin(Time.time * 2.4f)));
                UpdateWisps();
                if (rulerCap) { float ck = Mathf.MoveTowards(rulerCap.localScale.x, drumK[N - 1] > 0.95f ? 0.8f : 0f, dt * 1.2f); rulerCap.localScale = Vector3.one * ck; }
            }
            if (laurelT)
            {
                laurelT.Rotate(0, dt * 9f, 0, Space.Self);
                // 花环托住当前块：高度跟着块的底面（块换了形状也贴着）
                var cur = game.spawner.current;
                float want = cur && cur.view && cur.state == PieceState.Waiting ? cur.view.bounds.min.y - 0.006f : laurelT.parent.position.y - 0.088f;
                var lp = laurelT.position; lp.y = Mathf.Lerp(lp.y, want, 1 - Mathf.Exp(-dt * 6f)); laurelT.position = lp;
            }
            // 火苗：熄灭的一盆慢慢缩小停止发射
            for (int i = 0; i < NB; i++)
            {
                if (!flames[i]) continue;
                float k = Mathf.MoveTowards(flameK[i], i < lives ? 1f : 0f, dt * 1.6f); flameK[i] = k;
                var e = flames[i].emission; e.rateOverTime = FlameRate * k;
                float ks = Mathf.Max(0.2f, k); var m = flames[i].main; m.startSize = new ParticleSystem.MinMaxCurve(FlameMin * ks, FlameMax * ks);
                if (sparks[i]) { var se = sparks[i].emission; se.rateOverTime = 2.5f * k; }
                if (coalMats[i]) coalMats[i].SetFloat("_Heat", Mathf.MoveTowards(coalMats[i].GetFloat("_Heat"), i < lives ? 1f : 0.06f, dt * (i < lives ? 0.8f : 0.25f)));   // 熄灭：炭火 4 秒慢慢冷成灰黑
                if (glows[i]) { glows[i].localScale = Vector3.one * GlowSize * k * (1f + 0.08f * Mathf.Sin(Time.time * 9f + i)); if (Camera.main) glows[i].rotation = Quaternion.LookRotation(glows[i].position - Camera.main.transform.position); }
            }
            // 深处的块不画（井身只有 shaftDepth 深，再往下会从地板穿出来）
            if ((hideTimer -= dt) < 0)
            {
                hideTimer = 0.25f;
                float floorY = wellC.y - shaftDepth + 0.03f;
                bool all = game.tower.Bursting;   // 爆发后整座塔留在原地（塔尖伸出天花板），全画；遮挡体负责藏住天花板外 / 地板下的部分
                foreach (var p in game.tower.pieces)
                    if (p && p.view) p.view.enabled = all || p.view.bounds.max.y > floorY;
                if (platR) { bool on = all || platR.bounds.max.y > floorY; foreach (var r in platR.GetComponentsInChildren<Renderer>()) r.enabled = on; }
            }
        }

        // ───────── 工具 ─────────
        static void AddQuad(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0;   // Unity 正面 = Cross(b-a, c-a) 朝外
            if (flip) t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); else t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>绕 y 轴旋转一条截面线（点 = (半径, 高)）。faceUp ≠ 0 时法线朝它，否则朝轴心（井内）。u 沿圆周（repeat 遍），v 沿截面。</summary>
        public static Mesh Lathe(string name, Vector2[] prof, int seg, Vector3 faceUp, float repeat, bool flipV)
        {
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            int rows = prof.Length;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j < rows; j++)
                {
                    v.Add(dir * prof[j].x + Vector3.up * prof[j].y);
                    n.Add(faceUp != Vector3.zero ? faceUp : -dir);
                    float vv = rows > 1 ? (float)j / (rows - 1) : 0; uv.Add(new Vector2((float)i / seg * repeat, flipV ? 1 - vv : vv));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < rows - 1; j++)
                {
                    int a = i * rows + j, b = (i + 1) * rows + j, c = (i + 1) * rows + j + 1, d = i * rows + j + 1;
                    bool flip = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a]) < 0;
                    if (flip) t.AddRange(new[] { a, c, b, a, d, c }); else t.AddRange(new[] { a, b, c, a, c, d });
                }
            var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        /// <summary>井身：内壁朝里，flutes 道竖凹槽（向外凹，不占井内空间）</summary>
        public static Mesh FlutedShaft(float r, float yTop, float yBot, int flutes)
        {
            int per = 8, seg = flutes * per;
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            float depth = 0.006f;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg, ph = (i % per) / (float)per;   // 0～1：一道凹槽
                float g = Mathf.Sin(ph * Mathf.PI);                              // 槽中间最深
                float rr = r + depth * g, dr = depth * Mathf.Cos(ph * Mathf.PI) * Mathf.PI * flutes;   // d r / d a
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var tan = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
                var tang = (tan * rr + dir * dr).normalized; var outward = Vector3.Cross(Vector3.up, tang).normalized;
                if (Vector3.Dot(outward, dir) < 0) outward = -outward;
                v.Add(dir * rr + Vector3.up * yTop); n.Add(-outward);
                v.Add(dir * rr + Vector3.up * yBot); n.Add(-outward);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = (i + 1) * 2, c = (i + 1) * 2 + 1, d = i * 2 + 1;
                bool flip = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a]) < 0;
                if (flip) t.AddRange(new[] { a, c, b, a, d, c }); else t.AddRange(new[] { a, b, c, a, c, d });
            }
            var m = new Mesh { name = "SW_Shaft" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        /// <summary>石台网格：顶面圆盘（UV 平铺整张嵌饰贴图）+ 侧面，顶面 y = 0</summary>
        static Mesh PlatformMesh(float r, float h)
        {
            int seg = 96;
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            v.Add(Vector3.zero); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * r); n.Add(Vector3.up); uv.Add(new Vector2(0.5f + d.x * 0.5f, 0.5f + d.z * 0.5f));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = 0, b = i + 1, c = i + 2;
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), Vector3.up) < 0) t.AddRange(new[] { a, c, b }); else t.AddRange(new[] { a, b, c });
            }
            int s0 = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * r); n.Add(d); uv.Add(new Vector2(0.03f, 0.5f));
                v.Add(d * r + Vector3.down * h); n.Add(d); uv.Add(new Vector2(0.03f, 0.5f));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = s0 + i * 2, b = s0 + i * 2 + 2, c = s0 + i * 2 + 3, d = s0 + i * 2 + 1;
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a]) < 0) t.AddRange(new[] { a, c, b, a, d, c }); else t.AddRange(new[] { a, b, c, a, c, d });
            }
            var m = new Mesh { name = "SW_PlatformArt" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        public static ParticleSystem MakeParticles(string name, Transform parent, Material mat, int max) => Particles(name, parent, mat, max);

        /// <summary>一盆炭：十来块不规则多面体（八面体细分一次再随机推拉顶点，平直着色），中间高、四周低地堆在碗底；
        ///   顶点色 A = “里面”程度（每块炭的下半部、整堆的中心底部更接近 1），着色器用它让缝隙里的余火更亮</summary>
        static Mesh CoalBed(int seed)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var vs = new List<Vector3>(); var cs = new List<Color>(); var ts = new List<int>();
            Vector3[] oct = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[,] faces = { { 2, 4, 0 }, { 2, 0, 5 }, { 2, 5, 1 }, { 2, 1, 4 }, { 3, 0, 4 }, { 3, 5, 0 }, { 3, 1, 5 }, { 3, 4, 1 } };
            var lumps = new List<(Vector3 c, float s)>();
            for (int k = 0; k < 3; k++) { float a = k * 2.094f + R(-0.4f, 0.4f); lumps.Add((new Vector3(Mathf.Cos(a) * 0.0035f, 0.0445f, Mathf.Sin(a) * 0.0035f), R(0.0055f, 0.0068f))); }
            for (int k = 0; k < 7; k++) { float a = k * 0.8976f + R(-0.25f, 0.25f); lumps.Add((new Vector3(Mathf.Cos(a) * 0.0088f, 0.0428f, Mathf.Sin(a) * 0.0088f), R(0.0048f, 0.0060f))); }
            for (int k = 0; k < 10; k++) { float a = k * 0.6283f + 0.3f + R(-0.2f, 0.2f); lumps.Add((new Vector3(Mathf.Cos(a) * 0.0165f, 0.0468f, Mathf.Sin(a) * 0.0165f), R(0.0042f, 0.0054f))); }
            // 炭灰底：一片暗红发光的圆盘铺在炭块下面（11-27 量过碗内壁：39 mm 高处半径 15、47 mm 处 23；盘沿 16.5 mm 埋进内壁、不穿出外壁），炭块缝隙里看到的是火，不是盆底的金
            { int n0 = vs.Count; vs.Add(new Vector3(0, 0.0405f, 0)); cs.Add(new Color(1, 1, 1, 1f));
              for (int k = 0; k <= 24; k++) { float a = k * Mathf.PI * 2 / 24; vs.Add(new Vector3(Mathf.Cos(a) * 0.0165f, 0.042f, Mathf.Sin(a) * 0.0165f)); cs.Add(new Color(1, 1, 1, 0.85f)); }
              for (int k = 0; k < 24; k++) { ts.Add(n0); ts.Add(n0 + 2 + k); ts.Add(n0 + 1 + k); } }
            foreach (var (c, sz) in lumps)
            {
                // 细分一次：每个三角形拆成 4 个，新顶点归一化到球面，再整体随机推拉成不规则的炭块
                var jit = new Dictionary<Vector3, float>();
                float J(Vector3 d) { if (!jit.TryGetValue(d, out var v)) { v = R(0.72f, 1.18f); jit[d] = v; } return v; }
                var squash = new Vector3(R(0.9f, 1.35f), R(0.55f, 0.8f), R(0.9f, 1.35f));
                var rot = Quaternion.Euler(R(-20, 20), R(0, 360), R(-20, 20));
                Vector3 P(Vector3 d) { d = d.normalized; return c + rot * Vector3.Scale(d * J(new Vector3(Mathf.Round(d.x * 1000), Mathf.Round(d.y * 1000), Mathf.Round(d.z * 1000))), squash) * sz; }
                for (int f = 0; f < 8; f++)
                {
                    Vector3 a = oct[faces[f, 0]], b = oct[faces[f, 1]], d = oct[faces[f, 2]];
                    Vector3 ab = (a + b) * 0.5f, bd = (b + d) * 0.5f, da = (d + a) * 0.5f;
                    foreach (var tri in new[] { (a, ab, da), (ab, b, bd), (da, bd, d), (ab, bd, da) })
                    {
                        var p0 = P(tri.Item1); var p1 = P(tri.Item2); var p2 = P(tri.Item3);
                        int n = vs.Count; vs.Add(p0); vs.Add(p1); vs.Add(p2);
                        foreach (var p in new[] { p0, p1, p2 })
                        {
                            float under = Mathf.Clamp01((c.y - p.y) / sz * 0.9f + 0.35f);              // 每块炭的下半部
                            float mid = Mathf.Clamp01(1f - new Vector2(p.x, p.z).magnitude / 0.022f) * 0.4f;   // 整堆中心
                            cs.Add(new Color(1, 1, 1, Mathf.Clamp01(under + mid)));
                        }
                        ts.Add(n); ts.Add(n + 1); ts.Add(n + 2);
                    }
                }
            }
            var m = new Mesh { name = "SW_CoalBed" }; m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(ts, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        void LaunchWisp(int i)
        {
            wispSent[i] = true;
            var t = game.tower; var a = new Vector3(t.Center.x, t.TopY + 0.01f, t.Center.z);
            var b = drums[i].position + Vector3.up * 0.05f;
            float dur = 0.6f; wispArrive[i] = Time.time + dur;
            wisps.Add((a, b, Time.time, i));
        }

        void UpdateWisps()
        {
            if (!wispPs) return;
            for (int k = wisps.Count - 1; k >= 0; k--)
            {
                var (a, b, t0, i) = wisps[k];
                float u = Mathf.Clamp01((Time.time - t0) / 0.6f), e = u * u * (3f - 2f * u);
                var mid = (a + b) * 0.5f + Vector3.up * (0.06f + 0.25f * Vector3.Distance(a, b));   // 往上拱的弧线
                Vector3 P(float x) => Vector3.Lerp(Vector3.Lerp(a, mid, x), Vector3.Lerp(mid, b, x), x);
                var head = P(e);
                var ep = new ParticleSystem.EmitParams { position = head, velocity = Vector3.zero, startSize = 0.032f, startLifetime = 0.10f, startColor = Color.white };
                wispPs.Emit(ep, 1);
                for (int j = 0; j < 6; j++)
                {
                    var tp = P(Mathf.Max(0f, e - j * 0.02f)) + Random.insideUnitSphere * 0.004f;
                    var tr = new ParticleSystem.EmitParams { position = tp, velocity = Random.insideUnitSphere * 0.012f, startSize = Random.Range(0.008f, 0.016f), startLifetime = Random.Range(0.45f, 0.8f), startColor = Color.white };
                    wispPs.Emit(tr, 1);
                }
                if (u >= 1f)
                {
                    // 到了：一小圈火花 + 一声金铃（一节比一节高，五声音阶循环往上）
                    for (int j = 0; j < 10; j++) { var sp = new ParticleSystem.EmitParams { position = b, velocity = Random.onUnitSphere * 0.08f, startSize = 0.011f, startLifetime = 0.55f, startColor = Color.white }; wispPs.Emit(sp, 1); }
                    int[] penta = { 0, 2, 4, 7, 9 };
                    Sfx.Play("hit_gold", b, 0.32f, 0.7f * Mathf.Pow(2f, (penta[i % 5] + 12 * (i / 5)) / 12f));
                    wisps.RemoveAt(k);
                }
            }
        }

        static ParticleSystem Particles(string name, Transform parent, Material mat, int max)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.playOnAwake = true; m.loop = true; m.gravityModifier = 0;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        /// <summary>粒子用图集里的第 from～to 格（含），每颗随机一朵</summary>
        public static void CloudSheet(ParticleSystem ps, int tiles = 4, int from = 0, int to = 15)
        {
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid; ts.numTilesX = tiles; ts.numTilesY = tiles;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f); ts.startFrame = new ParticleSystem.MinMaxCurve(from, to + 0.999f); ts.cycleCount = 1;
        }
        public const int CumulusA = 0, Wispy = 4, Towering = 8, Puffs = 12;

        readonly System.Collections.Generic.List<ParticleSystem> mouthClouds = new();
        /// <summary>章节换色：云口的云跟着天空走（晨光暖白、黄昏玫瑰金、星夜银蓝）</summary>
        public void TintClouds(Color a, Color b)
        {
            foreach (var c in mouthClouds) { var m = c.main; m.startColor = new ParticleSystem.MinMaxGradient(a, b); }
        }

        public static void FadeInOut(ParticleSystem ps, float edge = 0.2f)
        {
            var c = ps.colorOverLifetime; c.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, edge), new GradientAlphaKey(1, 1 - edge), new GradientAlphaKey(0, 1) });
            c.color = gr;
        }
    }
}
