// 破顶演出（预警 → 发生 → 收尾）：
//   关卡进行中：天花板下按进度聚起金边云团；
//   稳住（Holding）：云团加速旋转、变亮；井口正上方的天花板出现一圈金光，裂纹从中心往外长；
//   爆发（Burst）：塔下蹲时桌面荡开金色冲击波；塔顶碰到天花板 → 天花板裂开（洞口张开、灰泥碎块落下、烟尘、云团被吹散）→ 天光从洞里照下来；
//   通关（Won）：洞口一直开着，裂纹的金光慢慢冷却，金色微粒从洞里飘落；
//   下一关开始：云团重新聚拢，洞口合上。
// 洞里是全景天空（按视线方向查，透视正确）；章节天空：1～4 关晨光、5～8 关黄昏、9～12 关星夜。
using UnityEngine;

namespace Skywright
{
    [DefaultExecutionOrder(41)]
    public class SkyBreak : MonoBehaviour
    {
        public SkyGame game;
        public float holeRadius = 0.42f;
        PropArt A => PropArt.I;
        Transform root;
        Material skyMat, occMat, crackMat, shaftMat, shockMat;
        Transform plaster, shock;
        ParticleSystem clouds, debris, dust, fallMotes;
        float open, warn, heat, shaftK, shockT = -1, cloudSpin;
        bool broken;
        GameState last;
        Vector3 C;   // 洞中心（天花板平面上）

        public static float Edge(float a) => 1f + 0.09f * Mathf.Sin(5f * a + 1.3f) + 0.05f * Mathf.Sin(11f * a + 0.4f) + 0.02f * Mathf.Sin(23f * a + 2.1f) + 0.008f * Mathf.Sin(41f * a + 0.7f);

        public void Build(SkyGame g)
        {
            game = g;
            root = new GameObject("SkyBreak").transform; root.SetParent(transform, false);
            C = new Vector3(g.wellCenter.x, g.ceiling, g.wellCenter.z);
            root.position = C;
            float R = holeRadius, big = 3f;
            // 天花板平面（朝下）：带洞遮挡体、洞里的天空、裂纹贴花各一张
            skyMat = new Material(A.skyHole); occMat = new Material(A.ceilingOccluder); crackMat = new Material(A.crack);
            foreach (var m in new[] { skyMat, occMat, crackMat }) m.SetFloat("_Radius", R);
            Plane("CeilingOccluder", occMat, big, 0.0005f);
            Plane("SkyHole", skyMat, R * 1.5f, 0f);
            Plane("Cracks", crackMat, R * 2.2f, -0.001f);
            // 洞壁：断开的灰泥层（12 cm 厚），形状和着色器里的洞口边界一致，随洞口张开放大
            plaster = new GameObject("PlasterRim").transform; plaster.SetParent(root, false);
            plaster.gameObject.AddComponent<MeshFilter>().sharedMesh = RimMesh(R, 0.12f, 160);
            var pm = new Material(Shader.Find("Universal Render Pipeline/Lit")); pm.SetColor("_BaseColor", new Color(0.86f, 0.83f, 0.78f)); pm.SetFloat("_Smoothness", 0.1f);
            var pr = plaster.gameObject.AddComponent<MeshRenderer>(); pr.sharedMaterial = pm; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            plaster.gameObject.SetActive(false);
            // 天光：从洞口斜照到桌面的光柱
            shaftMat = A.Glow(A.beam, Color.clear, 1f); shaftMat.SetFloat("_Facing", 2f);
            var sh = new GameObject("LightShaft"); sh.transform.SetParent(root, false);
            float down = g.ceiling - g.tableTop;
            sh.AddComponent<MeshFilter>().sharedMesh = Cone(R * 0.72f, R * 0.86f, down, 96);   // 比洞口窄：玩家站在光柱外面看它
            var sr = sh.AddComponent<MeshRenderer>(); sr.sharedMaterial = shaftMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 桌面冲击波
            shockMat = A.Glow(A.ring ? A.ring : A.mist, Color.clear, 1f);
            var sq = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(sq.GetComponent<Collider>()); sq.name = "Shockwave";
            shock = sq.transform; shock.SetParent(transform, false); shock.position = new Vector3(g.wellCenter.x, g.tableTop + 0.004f, g.wellCenter.z); shock.rotation = Quaternion.Euler(90, 0, 0);
            sq.GetComponent<Renderer>().sharedMaterial = shockMat; sq.SetActive(false);
            // 天花板下的云团
            var cmat = A.Glow(A.cloudAtlas ? A.cloudAtlas : A.clouds[0], new Color(1f, 0.97f, 0.93f, 0.75f), 0.08f); cmat.SetFloat("_Fade", 0.45f);   // 离眼睛近的云淡出，不糊成光斑
            clouds = Scenery.MakeParticles("CeilingClouds", root, cmat, 45);
            clouds.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;   // 正对视线：一团团浮在天花板下（平铺会像墙纸贴纸）
            if (A.cloudAtlas) Scenery.CloudSheet(clouds);   // 平铺在天花板下：从下往上看是一层云海
            clouds.transform.localPosition = new Vector3(0, -0.24f, 0);
            var cm = clouds.main; cm.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f); cm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.004f, 0.012f); cm.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            cm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f), new Color(1f, 0.9f, 0.78f));
            var ce = clouds.emission; ce.rateOverTime = 0;
            var cs = clouds.shape; cs.shapeType = ParticleSystemShapeType.Circle; cs.radius = 0.9f; cs.radiusThickness = 0.45f; cs.rotation = new Vector3(-90, 0, 0);
            var cr = clouds.rotationOverLifetime; cr.enabled = true; cr.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var cv = clouds.velocityOverLifetime; cv.enabled = true; cv.space = ParticleSystemSimulationSpace.Local; cv.orbitalY = 0f; cv.radial = 0f;
            Scenery.FadeInOut(clouds, 0.25f);
            clouds.Play();
            // 碎块（灰泥）：小方块网格粒子，受重力落下、在桌面 / 地面上弹两下
            debris = Scenery.MakeParticles("Debris", root, pm, 70);
            var dr = debris.GetComponent<ParticleSystemRenderer>(); dr.renderMode = ParticleSystemRenderMode.Mesh; dr.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var dm = debris.main; dm.loop = false; dm.playOnAwake = false; dm.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f); dm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
            dm.startSize3D = true; dm.startSizeX = new ParticleSystem.MinMaxCurve(0.008f, 0.035f); dm.startSizeY = new ParticleSystem.MinMaxCurve(0.006f, 0.02f); dm.startSizeZ = new ParticleSystem.MinMaxCurve(0.008f, 0.03f);
            dm.startRotation3D = true; dm.startRotationX = new ParticleSystem.MinMaxCurve(0, 6.28f); dm.startRotationY = new ParticleSystem.MinMaxCurve(0, 6.28f); dm.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
            dm.gravityModifier = 1f; dm.simulationSpace = ParticleSystemSimulationSpace.World;
            var de = debris.emission; de.rateOverTime = 0; de.SetBursts(new[] { new ParticleSystem.Burst(0, 45), new ParticleSystem.Burst(0.15f, 20) });
            var ds = debris.shape; ds.shapeType = ParticleSystemShapeType.Cone; ds.angle = 35; ds.radius = R * 0.9f; ds.rotation = new Vector3(90, 0, 0);   // 朝下喷
            var drot = debris.rotationOverLifetime; drot.enabled = true; drot.separateAxes = true; drot.x = new ParticleSystem.MinMaxCurve(-6, 6); drot.y = new ParticleSystem.MinMaxCurve(-6, 6); drot.z = new ParticleSystem.MinMaxCurve(-6, 6);
            var dsz = debris.sizeOverLifetime; dsz.enabled = true; dsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.8f, 1), new Keyframe(1, 0)));
            var dc = debris.collision; dc.enabled = true; dc.type = ParticleSystemCollisionType.World; dc.mode = ParticleSystemCollisionMode.Collision3D; dc.dampen = 0.5f; dc.bounce = 0.25f; dc.quality = ParticleSystemCollisionQuality.Medium; dc.radiusScale = 0.5f;
            // 烟尘
            dust = Scenery.MakeParticles("Dust", root, A.Glow(A.cloudAtlas ? A.cloudAtlas : A.clouds[1], new Color(0.8f, 0.78f, 0.75f, 0.55f), 0f), 40);
            if (A.cloudAtlas) Scenery.CloudSheet(dust);
            var um = dust.main; um.loop = false; um.playOnAwake = false; um.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.2f); um.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f); um.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            um.simulationSpace = ParticleSystemSimulationSpace.World; um.gravityModifier = 0.02f;
            var ue = dust.emission; ue.rateOverTime = 0; ue.SetBursts(new[] { new ParticleSystem.Burst(0, 26) });
            var us = dust.shape; us.shapeType = ParticleSystemShapeType.Cone; us.angle = 60; us.radius = R; us.rotation = new Vector3(90, 0, 0);
            var usz = dust.sizeOverLifetime; usz.enabled = true; usz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.8f));
            Scenery.FadeInOut(dust, 0.1f);
            // 洞里飘下来的金色微粒
            fallMotes = Scenery.MakeParticles("SkyMotes", root, A.Glow(A.spark, new Color(2.4f, 1.7f, 0.8f, 1f), 1f), 60);
            var fm = fallMotes.main; fm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f); fm.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f); fm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            fm.simulationSpace = ParticleSystemSimulationSpace.World;
            var fe = fallMotes.emission; fe.rateOverTime = 0;
            var fsh = fallMotes.shape; fsh.shapeType = ParticleSystemShapeType.Cone; fsh.angle = 12; fsh.radius = R * 0.8f; fsh.rotation = new Vector3(90, 0, 0);
            var fn = fallMotes.noise; fn.enabled = true; fn.strength = 0.03f; fn.frequency = 1.2f;
            Scenery.FadeInOut(fallMotes, 0.15f);
            fallMotes.Play();
            ApplyChapterSky();
        }

        /// <summary>章节天空：1～4 关晨光、5～8 关黄昏、9～12 关星夜（洞里的天空、天光颜色、环境反射）</summary>
        public void ApplyChapterSky()
        {
            int ch = Mathf.Clamp(game.levelIndex / 4, 0, 2);
            var sky = ch == 0 ? A.skyDawn : ch == 1 ? A.skyDusk : A.skyNight;
            skyMat.SetTexture("_Sky", sky); skyMat.SetFloat("_Exposure", ch == 2 ? 1.25f : 1.0f);
            shaftTint = ch == 0 ? new Color(1.3f, 1.05f, 0.7f) : ch == 1 ? new Color(1.4f, 0.8f, 0.6f) : new Color(0.75f, 0.85f, 1.3f);
            if (sky) RenderSettings.customReflectionTexture = sky;
        }
        Color shaftTint = Color.white;

        void Plane(string n, Material m, float half, float dy)
        {
            var q = new GameObject(n); q.transform.SetParent(root, false); q.transform.localPosition = new Vector3(0, dy, 0);
            var v = new[] { new Vector3(-half, 0, -half), new Vector3(half, 0, -half), new Vector3(half, 0, half), new Vector3(-half, 0, half) };
            var mesh = new Mesh { name = "SW_" + n }; mesh.vertices = v; mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.normals = new[] { Vector3.down, Vector3.down, Vector3.down, Vector3.down };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(half * 2, 0.4f, half * 2));
            q.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        static Mesh RimMesh(float R, float h, int seg)
        {
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg, e = Edge(a); var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float jag = 0.006f * Mathf.Sin(a * 37f) + 0.004f * Mathf.Sin(a * 91f + 1f);   // 断口下沿参差
                v.Add(d * R * e + Vector3.up * (jag - 0.004f)); n.Add(-d);
                v.Add(d * R * e * 1.04f + Vector3.up * h); n.Add(-d);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = i * 2 + 2, c = i * 2 + 3, d = i * 2 + 1;
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a]) < 0) t.AddRange(new[] { a, c, b, a, d, c }); else t.AddRange(new[] { a, b, c, a, c, d });
            }
            var m = new Mesh { name = "SW_PlasterRim" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }

        static Mesh Cone(float r0, float r1, float h, int seg)
        {
            var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * r0); uv.Add(new Vector2(i / (float)seg * 4, 0));            // 顶：v = 0 最亮
                v.Add(d * r1 + Vector3.down * h); uv.Add(new Vector2(i / (float)seg * 4, 1));
            }
            for (int i = 0; i < seg; i++) { int a = i * 2; t.AddRange(new[] { a, a + 2, a + 3, a, a + 3, a + 1 }); }
            var m = new Mesh { name = "SW_Shaft" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        void Update()
        {
            if (!game || !root) return;
            float dt = Time.deltaTime;
            var st = game.state;
            if (st != last)
            {
                if (st == GameState.Burst) { shockT = 0; }
                if (st == GameState.Playing && (last == GameState.Won || last == GameState.Lost)) { broken = false; ApplyChapterSky(); }   // 新一关：洞口合上
                last = st;
            }
            // 云团：按进度聚拢；稳住时加速旋转、变亮；破顶时吹散
            float prog = Mathf.Clamp01(game.Progress);
            var ce = clouds.emission; ce.rateOverTime = broken ? 0 : (st == GameState.Holding ? 3.5f : 0.6f + 2.2f * prog);
            cloudSpin = Mathf.MoveTowards(cloudSpin, st == GameState.Holding ? 0.35f : (st == GameState.Burst ? 0.6f : 0.05f), dt * 0.3f);
            var cv = clouds.velocityOverLifetime; cv.orbitalY = cloudSpin; cv.radial = broken ? 0.5f : 0f;
            // 预警：稳住期间天花板金圈 + 裂纹生长
            float warnT = st == GameState.Holding ? Mathf.Clamp01(game.hold / GameTuning.I.holdSeconds) : (st == GameState.Burst ? 1f : (broken ? 1f : 0f));
            warn = Mathf.MoveTowards(warn, warnT, dt * 1.5f);
            // 破顶：塔顶碰到天花板（或爆发 1.6 秒后兜底）
            if (st == GameState.Burst && !broken && (game.tower.TopY >= game.ceiling - 0.03f || shockT > 1.6f)) Break();
            float openT = broken ? 1f : 0f;
            open = broken ? Mathf.MoveTowards(open, openT, dt * (open < 0.7f ? 2.6f : 0.5f)) : Mathf.MoveTowards(open, 0, dt * 0.8f);
            heat = broken ? Mathf.MoveTowards(heat, 0.15f, dt * 0.25f) : 1f;
            shaftK = Mathf.MoveTowards(shaftK, broken ? 1f : 0f, dt * (broken ? 0.8f : 0.6f));
            float eo = Mathf.SmoothStep(0, 1, open);
            foreach (var m in new[] { skyMat, occMat, crackMat }) m.SetFloat("_Open", eo);
            skyMat.SetFloat("_Spin", Time.time * 0.004f);
            crackMat.SetFloat("_Warn", warn); crackMat.SetFloat("_Heat", heat);
            bool show = eo > 0.02f;
            if (plaster.gameObject.activeSelf != show) plaster.gameObject.SetActive(show);
            if (show) plaster.localScale = new Vector3(eo, 1, eo);
            shaftMat.SetColor("_Color", new Color(shaftTint.r, shaftTint.g, shaftTint.b, 0.16f) * shaftK * (0.9f + 0.1f * Mathf.Sin(Time.time * 0.7f)));
            var fe = fallMotes.emission; fe.rateOverTime = broken ? 10f * shaftK : 0;
            // 桌面冲击波：0.8 秒扩到 0.9 m 并淡出
            if (shockT >= 0)
            {
                shockT += dt;
                float k = Mathf.Clamp01(shockT / 0.8f);
                shock.gameObject.SetActive(k < 1);
                shock.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.8f, 1 - (1 - k) * (1 - k));
                shockMat.SetColor("_Color", new Color(2.2f, 1.5f, 0.6f, 1f) * (1 - k));
                if (shockT > 3f) shockT = -1;
            }
        }

        void Break()
        {
            broken = true; heat = 1f;
            debris.Play(); dust.Play();
            Debug.Log("[SW] 破顶");
        }
    }
}
