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
        public float holeRadius = 0.6f;   // 顶开的口子（用户：可以大一点）
        public float holeScale = 1f;      // 结局：洞口再慢慢扩大（着色器半径、灰泥断面、光柱一起缩放）
        Transform shaftT; float appliedScale = -1f;
        PropArt A => PropArt.I;
        Transform root;
        Material skyMat, occMat, crackMat, shaftMat, shockMat;
        Transform plaster, shock;
        ParticleSystem clouds, dust, fallMotes;
        /// <summary>虚拟天顶（没有用真天花板时）</summary>
        public Transform VirtualCeilingT { get; private set; }
        float open, warn, heat, shaftK, shockT = -1, cloudSpin, pre, burstT;
        bool broken;
        Material groundCrackMat, chunkPlaster, chunkMarble, columnMat;
        Transform column, capRoot; ParticleSystem groundDust;
        const float CapScale = 4.5f, CapFold = 2.3f;   // 柱头放大倍数；穿过井口时的收拢宽度倍数
        float groundHeat;
        readonly System.Collections.Generic.List<Rigidbody> chunks = new();
        GameState last; int lastLevel = -1;
        Vector3 C;   // 洞中心（天花板平面上）
        HeavenLayers heaven;

        public static float Edge(float a) => 1f + 0.09f * Mathf.Sin(5f * a + 1.3f) + 0.05f * Mathf.Sin(11f * a + 0.4f) + 0.02f * Mathf.Sin(23f * a + 2.1f) + 0.008f * Mathf.Sin(41f * a + 0.7f);

        public void Build(SkyGame g)
        {
            game = g;
            root = new GameObject("SkyBreak").transform; root.SetParent(transform, false);
            C = new Vector3(g.wellCenter.x, g.ceiling, g.wellCenter.z);
            root.position = C; root.rotation = g.CeilingTilt;   // 12-11：斜顶时洞口顺着真实天花板的坡度（平顶 / 虚拟天顶时不转）
            float R = holeRadius, big = 3f;
            // 天花板平面（朝下）：带洞遮挡体、洞里的天空、裂纹贴花各一张
            skyMat = new Material(A.skyHole); occMat = new Material(A.ceilingOccluder); crackMat = new Material(A.crack);
            foreach (var m in new[] { skyMat, occMat, crackMat }) m.SetFloat("_Radius", R);
            crackMat.SetTexture("_Runes", A.runes);
            Plane("CeilingOccluder", occMat, big, 0.0005f);
            Plane("SkyHole", skyMat, R * 1.5f, 0f);
            Plane("Cracks", crackMat, R * 2.2f, -0.001f);
            // 洞壁：断开的灰泥层（12 cm 厚），形状和着色器里的洞口边界一致，随洞口张开放大
            plaster = new GameObject("PlasterRim").transform; plaster.SetParent(root, false);
            plaster.gameObject.AddComponent<MeshFilter>().sharedMesh = RimMesh(R, 0.12f, 160);
            var pm = new Material(Shader.Find("Universal Render Pipeline/Lit")); pm.SetColor("_BaseColor", new Color(0.86f, 0.83f, 0.78f)); pm.SetFloat("_Smoothness", 0.1f);
            var pr = plaster.gameObject.AddComponent<MeshRenderer>(); pr.sharedMaterial = pm; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            plaster.gameObject.SetActive(false);
            // 12-12 斜顶（真实天花板有坡度）：断面换成屋顶的分层截面（灰泥 / 木椽 / 望板 / 陶瓦 + 折断的椽头），破顶时瓦片顺坡滑下来
            sloped = !g.VirtualCeilingOn && Quaternion.Angle(g.CeilingTilt, Quaternion.identity) > 4f;
            if (sloped)
            {
                var dw = Vector3.ProjectOnPlane(Vector3.down, root.up).normalized;
                slopeDownL = root.InverseTransformDirection(dw); slopeDownL.y = 0; slopeDownL.Normalize();
                plaster.GetComponent<MeshFilter>().sharedMesh = RoofSection.Mesh(R, slopeDownL, 200);
                pr.sharedMaterials = RoofSection.Mats(pm);
            }
            // 天光：从洞口斜照到桌面的光柱
            shaftMat = A.Glow(A.beam, Color.clear, 1f); shaftMat.SetFloat("_Facing", 2f);
            var sh = new GameObject("LightShaft"); sh.transform.SetParent(root, false); shaftT = sh.transform;
            float down = g.ceiling - g.tableTop;
            sh.AddComponent<MeshFilter>().sharedMesh = Cone(R * 0.72f, R * 0.86f, down, 96);   // 比洞口窄：玩家站在光柱外面看它
            var sr = sh.AddComponent<MeshRenderer>(); sr.sharedMaterial = shaftMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 桌面冲击波
            shockMat = A.Glow(A.ring ? A.ring : A.mist, Color.clear, 1f);
            var sq = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(sq.GetComponent<Collider>()); sq.name = "Shockwave";
            shock = sq.transform; shock.SetParent(transform, false); shock.position = new Vector3(g.wellCenter.x, g.tableTop + 0.004f, g.wellCenter.z); shock.rotation = Quaternion.Euler(90, 0, 0);
            sq.GetComponent<Renderer>().sharedMaterial = shockMat; sq.SetActive(false);
            // 天花板下的云团
            // 11-27 用户：天上的云一块一块的不好看 —— 原来是照片烟团（边缘一圈抠图灰边、轮廓清楚），开局每秒只发 0.6 片，散成一朵朵补丁。
            //   改成柔边云气图集（边缘高斯淡出、没有轮廓），一直保持 100 片左右低透明度互相重叠，连成一整圈云海；进度只让它更亮更密一点
            var cmat = A.Cloud(A.cloudWisps ? A.cloudWisps : A.dustAtlas ? A.dustAtlas : A.clouds[0], new Color(1.05f, 1.04f, 1.02f, A.cloudWisps ? 0.30f : 0.32f), 0.12f);   // 写实烟雾团（照片质感）比画出来的云更像真的云气；低透明度：很多片叠成一层云气，看不出单片轮廓
            cmat.SetFloat("_Fade", 0.5f);   // 离眼睛近的云淡出，不糊成光斑
            // 11-27 用户（图 1：头显里云不能有明显截面）：原来云片中心在天花板下 16 cm、云片 45～90 cm 大，上半截伸过天花板被遮挡面切出直边，
            //   逐像素按高度淡出又在云片中间画出一道横线。改为云片整片都在天花板下（中心下 32 cm、云片 30～55 cm → 最高离天花板 ≥ 4 cm），不再按高度淡出
            clouds = Scenery.MakeParticles("CeilingClouds", root, cmat, 160);
            clouds.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;   // 正对视线：一团团浮在天花板下（平铺会像墙纸贴纸）
            if (A.cloudWisps) Scenery.CloudSheet(clouds, 2, 0, 3); else if (A.dustAtlas) Scenery.CloudSheet(clouds, 2, 2, 3);
            clouds.transform.localPosition = new Vector3(0, -0.30f, 0);   // 云片最大 56 cm：上沿离天花板 ≥ 2 cm（而且贴图边缘本来就淡到 0，不会切出直边）
            var cm = clouds.main; cm.startLifetime = new ParticleSystem.MinMaxCurve(10f, 15f); cm.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.56f);
            cm.duration = 15f; cm.prewarm = true;   // 一开场就是满满一圈（不从零开始长）
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.004f, 0.012f); cm.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            cm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f), new Color(1f, 0.96f, 0.9f));
            var ce = clouds.emission; ce.rateOverTime = 8f;
            var cs = clouds.shape; cs.shapeType = ParticleSystemShapeType.Circle; cs.radius = 1.15f; cs.radiusThickness = 0.42f;   // 只在外圈聚一圈，中间留出天花板（看得见预告的铭文环）
            cs.rotation = new Vector3(-90, 0, 0);   // 圆环放平，贴着天花板
            var cr = clouds.rotationOverLifetime; cr.enabled = true; cr.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var cv = clouds.velocityOverLifetime; cv.enabled = true; cv.space = ParticleSystemSimulationSpace.Local; cv.orbitalY = 0f; cv.radial = 0f;
            Scenery.FadeInOut(clouds, 0.25f);
            // 11-28：读不到天花板 / 斜顶 → 虚拟天顶：只有破洞那一圈参差的天花板碎片（厚度和洞口断面一样 12 cm），断边藏在云里；
            //   用户看了整块藻井圆盘说太丑，只要“破洞的厚度”。云环收到碎片外沿一圈
            if (g.VirtualCeilingOn)
            {
                VirtualCeilingT = VirtualCeiling.Build(root, C, holeRadius, 0.24f, 0.12f, 3, A);
                clouds.transform.localPosition = new Vector3(0, -0.10f, 0);
                var cs2 = clouds.shape; cs2.radius = holeRadius * 1.1f + 0.36f; cs2.radiusThickness = 0.35f;
            }
            clouds.Play();
            // 碎块：真刚体（会落到桌面 / 石圈 / 地面 / 塔的台阶上停住），材质分天花板灰泥和地下大理石
            chunkPlaster = pm;
            chunkMarble = new Material(Shader.Find("Universal Render Pipeline/Lit")); chunkMarble.SetColor("_BaseColor", new Color(0.9f, 0.87f, 0.8f)); chunkMarble.SetFloat("_Smoothness", 0.45f);
            // 烟尘
            dust = Scenery.MakeParticles("Dust", root, A.Cloud(A.dustAtlas ? A.dustAtlas : A.clouds[1], new Color(1f, 0.98f, 0.95f, 0.42f), 0f), 40);   // 灰泥粉是白的；灰色烟团停在半空像脏云
            if (A.dustAtlas) Scenery.CloudSheet(dust, 2, 2, 3);   // 只用圆团 / 低铺的两朵（冲天那朵像蘑菇云）
            var um = dust.main; um.loop = false; um.playOnAwake = false; um.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.3f); um.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f); um.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);   // 落不到半空就散
            um.simulationSpace = ParticleSystemSimulationSpace.World; um.gravityModifier = 0.02f;
            var ue = dust.emission; ue.rateOverTime = 0; ue.SetBursts(new[] { new ParticleSystem.Burst(0, 26) });
            var us = dust.shape; us.shapeType = ParticleSystemShapeType.Cone; us.angle = 60; us.radius = R; us.rotation = new Vector3(90, 0, 0);
            us.position = new Vector3(0, -0.18f, 0);   // 发射面在天花板下 18 cm（偏移在粒子系统自身坐标里，不随锥形旋转）：刚出生的烟团不伸过天花板被切出直边
            var usz = dust.sizeOverLifetime; usz.enabled = true; usz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.5f));
            Scenery.FadeInOut(dust, 0.3f);   // 边落边淡，不在半空停住
            // 洞里飘下来的金色微粒
            fallMotes = Scenery.MakeParticles("SkyMotes", root, A.Glow(A.spark, new Color(2.4f, 1.7f, 0.8f, 1f), 1f), 60);
            var fm = fallMotes.main; fm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f); fm.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f); fm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            fm.simulationSpace = ParticleSystemSimulationSpace.World;
            var fe = fallMotes.emission; fe.rateOverTime = 0;
            var fsh = fallMotes.shape; fsh.shapeType = ParticleSystemShapeType.Cone; fsh.angle = 12; fsh.radius = R * 0.8f; fsh.rotation = new Vector3(90, 0, 0);
            var fn = fallMotes.noise; fn.enabled = true; fn.strength = 0.03f; fn.frequency = 1.2f;
            Scenery.FadeInOut(fallMotes, 0.15f);
            fallMotes.Play();
            // 破土：桌面上以井为中心的一大圈裂纹（同一个裂纹着色器，平放朝上）
            groundCrackMat = new Material(A.crack); groundCrackMat.SetFloat("_Radius", 0.3f); groundCrackMat.SetFloat("_Open", 0); groundCrackMat.SetFloat("_Warn", 0);
            groundCrackMat.SetColor("_Glow", new Color(3f, 1.9f, 0.7f, 1f));
            var gc = new GameObject("GroundCracks"); gc.transform.SetParent(transform, false); gc.transform.position = new Vector3(g.wellCenter.x, g.tableTop + 0.0008f, g.wellCenter.z);
            var gm = new Mesh { name = "SW_GroundCrack" }; float gh = 0.75f;
            gm.vertices = new[] { new Vector3(-gh, 0, -gh), new Vector3(-gh, 0, gh), new Vector3(gh, 0, gh), new Vector3(gh, 0, -gh) }; gm.triangles = new[] { 0, 1, 2, 0, 2, 3 }; gm.RecalculateNormals(); gm.RecalculateBounds();
            gc.AddComponent<MeshFilter>().sharedMesh = gm; var gcr = gc.AddComponent<MeshRenderer>(); gcr.sharedMaterial = groundCrackMat; gcr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            groundDust = Scenery.MakeParticles("GroundDust", gc.transform, A.Glow(A.dustAtlas ? A.dustAtlas : A.clouds[1], new Color(0.95f, 0.9f, 0.82f, 0.65f), 0f), 40);
            var gdm = groundDust.main; gdm.loop = false; gdm.playOnAwake = false; gdm.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f); gdm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            gdm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f); gdm.simulationSpace = ParticleSystemSimulationSpace.World; gdm.gravityModifier = 0.01f;
            var gde = groundDust.emission; gde.rateOverTime = 0; gde.SetBursts(new[] { new ParticleSystem.Burst(0, 28) });
            var gds = groundDust.shape; gds.shapeType = ParticleSystemShapeType.Circle; gds.radius = 0.22f; gds.radiusThickness = 0.2f; gds.rotation = new Vector3(-90, 0, 0);
            var gdz = groundDust.sizeOverLifetime; gdz.enabled = true; gdz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2f));
            if (A.dustAtlas) Scenery.CloudSheet(groundDust, 2, 2, 3);
            Scenery.FadeInOut(groundDust, 0.1f);
            columnMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_Column" }; columnMat.SetColor("_BaseColor", new Color(0.92f, 0.89f, 0.83f)); columnMat.SetFloat("_Smoothness", 0.5f);
            if (A.marbleTile) { columnMat.SetTexture("_BaseMap", A.marbleTile); columnMat.SetTexture("_BumpMap", A.marbleTileN); columnMat.EnableKeyword("_NORMALMAP"); columnMat.SetFloat("_BumpScale", 0.6f); }
            g.tower.onBurstRise += OnRise;
            // 12-12 洞里的天庭：真有纵深的几层（云 / 浮空神殿 / 太阳光柱 / 金色微粒），开洞时按玩家眼睛摆
            heaven = HeavenLayers.Build(transform, "Heaven", C, holeRadius, 3);
            heaven.gameObject.SetActive(false);
            ApplyChapterSky();
        }

        // ── 破土：塔下面长出一根巨大的凹槽大理石柱，把整座塔从井里顶出来；桌面裂开、大理石碎块崩出、扬尘 ──
        void OnRise()
        {
            var baseT = game.tower.transform.Find("TowerBase");
            if (baseT)
            {
                if (column) Destroy(column.gameObject);
                float L = game.ceiling - game.tableTop + 0.8f + game.tower.sunk;    // 够长：顶到最高时下端仍在井里（地板以下由地面遮挡体藏住）
                float R = GameTuning.I.wellRadius - 0.003f;
                column = new GameObject("RisingColumn").transform; column.SetParent(baseT, false);
                // 一节节凹槽大理石鼓石叠成的巨柱（古希腊柱子的真实做法）：接缝处收进 4 mm，每节石色略有差别；顶上一道金色柱颈环
                var sc = Scenery.I; var mpb = new MaterialPropertyBlock();
                // 柱头：放大的爱奥尼克柱头（碎块美术里的 Capital，放大 4.5 倍 ≈ 45 cm 见方）托住整座塔。
                // 展开后比井口宽，所以先收拢着（横向 2.3 倍，对角线 < 井口内径）穿过石圈，离开石圈后涡卷再舒展开（Update 里做）。
                var art = PieceArt.I; float capH = 0f;
                if (art && art.Has(Shape.Capital))
                {
                    capH = PieceShapes.Get(Shape.Capital).size.y * Grid.U * CapScale;
                    capRoot = new GameObject("Capital").transform; capRoot.SetParent(column, false);
                    capRoot.localPosition = new Vector3(0, -0.04f - capH, 0);
                    var cg = new GameObject("mesh"); cg.transform.SetParent(capRoot, false);
                    var csz = PieceShapes.Get(Shape.Capital).size * Grid.U;
                    cg.transform.localPosition = new Vector3(-csz.x / 2, 0, -csz.z / 2);
                    cg.AddComponent<MeshFilter>().sharedMesh = art.meshes[(int)Shape.Capital];
                    cg.AddComponent<MeshRenderer>().sharedMaterial = art.materials[(int)Shape.Capital];
                    capRoot.localScale = new Vector3(CapFold, CapScale, CapFold);
                }
                float top0 = -0.04f - capH;
                float y = 0; int idx = 0;
                while (y < L)
                {
                    float h = Mathf.Min(L - y, Random.Range(0.15f, 0.21f));
                    var d = new GameObject("drum" + idx); d.transform.SetParent(column, false);
                    d.AddComponent<MeshFilter>().sharedMesh = ColumnMesh(R, top0 - y - 0.0015f, top0 - y - h + 0.0015f, 24, 0.007f, Random.value * 10f, true);
                    var dr = d.AddComponent<MeshRenderer>(); dr.sharedMaterial = columnMat;
                    float tv = Random.Range(0.94f, 1.03f); mpb.SetColor("_BaseColor", new Color(0.92f * tv, 0.89f * tv, 0.83f * tv * Random.Range(0.97f, 1.02f))); dr.SetPropertyBlock(mpb);
                    var j = new GameObject("joint"); j.transform.SetParent(column, false);   // 接缝：比柱身细一圈、偏暗
                    j.AddComponent<MeshFilter>().sharedMesh = ColumnMesh(R - 0.010f, top0 - y - h + 0.0016f, top0 - y - h - 0.0016f, 0, 0, 0);   // 比凹槽底（7 mm）还深，只从倒角缝里露一线暗色
                    var jr = j.AddComponent<MeshRenderer>(); jr.sharedMaterial = columnMat; mpb.SetColor("_BaseColor", new Color(0.45f, 0.42f, 0.38f)); jr.SetPropertyBlock(mpb);
                    y += h; idx++;
                }
                var neck = new GameObject("neck"); neck.transform.SetParent(column, false);
                neck.AddComponent<MeshFilter>().sharedMesh = ColumnMesh(R + 0.002f, top0 - 0.001f, top0 - 0.012f, 0, 0, 0);
                neck.AddComponent<MeshRenderer>().sharedMaterial = sc ? sc.gold : columnMat;
            }
            groundHeat = 1f; groundCrackMat.SetFloat("_Open", 1f);
            groundDust.Play();
            var c = new Vector3(game.wellCenter.x, game.tableTop, game.wellCenter.z);
            for (int i = 0; i < 18; i++)
            {
                float a = Random.value * Mathf.PI * 2, r = Random.Range(0.2f, 0.27f);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                SpawnChunk(chunkMarble, c + dir * r + Vector3.up * 0.03f, dir * Random.Range(0.25f, 0.7f) + Vector3.up * Random.Range(0.9f, 1.7f),
                           new Vector3(Random.Range(0.012f, 0.03f), Random.Range(0.008f, 0.02f), Random.Range(0.012f, 0.028f)));
            }
        }

        Rigidbody SpawnChunk(Material m, Vector3 pos, Vector3 vel, Vector3 size)
        {
            // 11-27 用户：落下的碎块不能是简单几何体 → 程序生成的不规则碎石（CoverArt.rubble），没有时才退回立方体
            var art = CoverArt.I; GameObject g;
            if (art && art.rubble != null && art.rubble.Length > 0)
            {
                var pc = art.rubble[Random.Range(0, art.rubble.Length)];
                g = new GameObject("Chunk"); g.layer = Layers.Loose;
                g.AddComponent<MeshFilter>().sharedMesh = pc.mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = m == chunkMarble && pc.mats != null && pc.mats.Length > 0 ? pc.mats[0] : m;   // 大理石块用烘焙的大理石；灰泥块换灰泥
                var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = pc.mesh; mc.convex = true;
                var bs = pc.mesh.bounds.size;
                g.transform.SetParent(transform, true); g.transform.SetPositionAndRotation(pos, Random.rotation);
                g.transform.localScale = new Vector3(size.x / Mathf.Max(bs.x, 1e-4f), size.y / Mathf.Max(bs.y, 1e-4f), size.z / Mathf.Max(bs.z, 1e-4f));
            }
            else
            {
                g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "Chunk"; g.layer = Layers.Loose;
                g.transform.SetParent(transform, true); g.transform.SetPositionAndRotation(pos, Random.rotation); g.transform.localScale = size;
                g.GetComponent<Renderer>().sharedMaterial = m;
            }
            var rb = g.AddComponent<Rigidbody>(); rb.mass = 0.05f; rb.linearVelocity = vel; rb.angularVelocity = Random.insideUnitSphere * 12f;
            rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            g.GetComponent<Collider>().sharedMaterial = new PhysicsMaterial { bounciness = 0.15f, dynamicFriction = 0.7f, staticFriction = 0.8f };
            chunks.Add(rb);
            return rb;
        }

        // ── 12-12 斜顶塌落：瓦片 / 碎砖从高坡那侧的截面里顺坡滑出来、翻下洞口；低坡那侧的洞沿挂着两片瓦，晃一会儿才掉 ──
        bool sloped; Vector3 slopeDownL;
        void RoofCollapse(float a0)
        {
            float aDown = Mathf.Atan2(slopeDownL.z, slopeDownL.x);
            // 低坡挂瓦：取最靠下坡方向、又在远离玩家半边里的位置
            float ah = a0 + Mathf.Clamp(Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, aDown * Mathf.Rad2Deg) * Mathf.Deg2Rad, -0.95f, 0.95f);
            StartCoroutine(RoofPiece(ah - 0.16f, 0.5f, 0f, Random.Range(1.0f, 1.3f), 0));
            StartCoroutine(RoofPiece(ah + 0.18f, 0.6f, 0f, Random.Range(1.4f, 1.8f), 0));
            for (int i = 0; i < 10; i++)
            {
                float a = a0 + Random.Range(-1.1f, 1.1f);
                var outL = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                bool lowSide = Vector3.Dot(outL, slopeDownL) > 0.25f;
                int kind = i % 3 == 2 ? 1 : 0;
                StartCoroutine(RoofPiece(a, 0.32f + i * 0.09f + Random.value * 0.08f, lowSide ? 0f : Random.Range(0.07f, 0.17f), lowSide ? Random.Range(0.15f, 0.45f) : 0f, kind));
            }
            // 椽子的木刺 / 木屑：一开口就掉
            for (int i = 0; i < 5; i++)
            {
                float a = a0 + Random.Range(-1.1f, 1.1f), r = holeRadius * Edge(a) * Random.Range(0.85f, 1.0f);
                var p = root.TransformPoint(new Vector3(Mathf.Cos(a) * r, 0.04f, Mathf.Sin(a) * r));
                SpawnChunk(RoofSection.Timber, p, Vector3.down * Random.Range(0.1f, 0.3f), new Vector3(Random.Range(0.004f, 0.008f), Random.Range(0.004f, 0.007f), Random.Range(0.035f, 0.07f)));
            }
        }

        /// <summary>kind 0 = 筒瓦，1 = 碎砖。slide &gt; 0：从截面里顺坡滑出 slide 米再翻落；hang &gt; 0：卡在洞沿、往洞里探着晃 hang 秒再掉</summary>
        System.Collections.IEnumerator RoofPiece(float a, float delay, float slide, float hang, int kind)
        {
            yield return new WaitForSeconds(delay);
            if (!broken || !root) yield break;
            float sc = plaster ? Mathf.Max(0.3f, plaster.localScale.x) : 1f;
            var outL = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); float rr = holeRadius * Edge(a) * sc;
            var dW = root.TransformDirection(slopeDownL);
            var inW = root.TransformDirection(-outL);
            bool hangs = hang > 0f;
            var pL = hangs ? outL * (rr - 0.028f) + Vector3.up * 0.105f : outL * (rr + 0.05f) + Vector3.up * (kind == 1 ? 0.075f : 0.106f);
            var pos = root.TransformPoint(pL);
            var lookDir = hangs ? Vector3.ProjectOnPlane(inW, root.up).normalized : dW;
            var rot = Quaternion.LookRotation(lookDir, root.up);
            Rigidbody rb;
            if (kind == 0)
            {
                var g = new GameObject("RoofTile"); g.layer = Layers.Loose; g.transform.SetParent(transform, true); g.transform.SetPositionAndRotation(pos, rot);
                g.AddComponent<MeshFilter>().sharedMesh = RoofSection.TileMesh();
                g.AddComponent<MeshRenderer>().sharedMaterial = RoofSection.Tile;
                var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = RoofSection.TileMesh(); mc.convex = true;
                mc.sharedMaterial = new PhysicsMaterial { bounciness = 0.2f, dynamicFriction = 0.6f, staticFriction = 0.7f };
                rb = g.AddComponent<Rigidbody>(); rb.mass = 0.05f; rb.interpolation = RigidbodyInterpolation.Interpolate;
                chunks.Add(rb);
            }
            else
            {
                rb = SpawnChunk(RoofSection.Tile, pos, Vector3.zero, new Vector3(Random.Range(0.03f, 0.045f), Random.Range(0.016f, 0.022f), Random.Range(0.025f, 0.035f)));
                rb.transform.rotation = rot;
            }
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; rb.isKinematic = true;
            float tilt = Vector3.Angle(root.up, Vector3.up) * Mathf.Deg2Rad;
            float acc = Mathf.Max(1.2f, 9.8f * Mathf.Sin(tilt) * 0.55f), s = 0f, v = 0f;
            // 滑：沿坡面加速（从截面里钻出来，越过洞沿）
            while (s < slide)
            {
                if (!rb) yield break;
                float dt = Time.deltaTime; v += acc * dt; s = Mathf.Min(slide, s + v * dt);
                rb.transform.position = pos + dW * s + root.up * (0.0015f * Mathf.Sin(s * 90f));
                yield return null;
            }
            if (slide > 0f) Sfx.Play("release", rb.transform.position, 0.18f, 1.5f);
            // 挂：往洞里那头一点点往下栽、来回晃，越晃越大，然后掉
            var axis = Vector3.Cross(lookDir, -root.up).normalized;
            if (hangs)
            {
                var r0 = rb.transform.rotation; var p0 = rb.transform.position;
                Sfx.Play("tower_creak", p0, 0.25f, 1.5f);
                for (float h = 0; h < hang; h += Time.deltaTime)
                {
                    if (!rb) yield break;
                    float k = h / hang, ang = 22f * k * k + 5f * Mathf.Sin(h * 11f) * (0.4f + k);
                    rb.transform.rotation = Quaternion.AngleAxis(ang, axis) * r0;
                    rb.transform.position = p0 + lookDir * 0.012f * k - root.up * 0.006f * k;
                    yield return null;
                }
                v = 0.15f;
            }
            if (!rb) yield break;
            rb.isKinematic = false; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = lookDir * v + Vector3.down * 0.15f; rb.angularVelocity = axis * Random.Range(3f, 7f) + Random.insideUnitSphere * 2f;
        }

        System.Collections.IEnumerator SkyOpenSound() { yield return new WaitForSeconds(0.5f); Sfx.Play2D("sky_open", 0.85f); }

        /// <summary>下一关：落在桌上的碎块碎成粉尘再消失（不是瞬间没了），巨柱和裂纹一起收掉</summary>
        System.Collections.IEnumerator ClearAftermath()
        {
            var list = new System.Collections.Generic.List<Rigidbody>(chunks); chunks.Clear();
            float t = 0; var s0 = new System.Collections.Generic.Dictionary<Rigidbody, Vector3>();
            foreach (var rb in list) if (rb) s0[rb] = rb.transform.localScale;
            while (t < 0.8f)
            {
                t += Time.deltaTime; float k = 1 - Mathf.Clamp01(t / 0.8f);
                foreach (var kv in s0) if (kv.Key) kv.Key.transform.localScale = kv.Value * k;
                groundHeat = Mathf.Min(groundHeat, k);
                groundCrackMat.SetFloat("_Open", k);
                yield return null;
            }
            foreach (var rb in list) if (rb) Destroy(rb.gameObject);
            groundCrackMat.SetFloat("_Open", 0);
        }

        /// <summary>柱身（朝外、带 UV）：flutes 道向里凹的竖槽；u 绕一圈 3 遍、v 每 25 cm 一遍（大理石镜像平铺），uOff 让每节纹理错开</summary>
        public static Mesh ColumnMesh(float R, float yTop, float yBot, int flutes, float depth, float uOff, bool capTop = false)
        {
            // 11-27 用户：柱身上的“裂缝”要自然 —— 原来接缝环半径只比柱身小 6 mm，凹槽深 7 mm，环从每道凹槽里凸出来连成锯齿线。
            //   现在鼓石上下沿做 3 mm 倒角（两节相接处自然是一道顺着凹槽的细缝，真实石柱就是这样），倒角上偶尔磕掉一小块（年头感）
            int per = 8, seg = flutes > 0 ? flutes * per : 64;
            bool bevel = flutes > 0 && yTop - yBot > 0.02f; const float ch = 0.003f;
            float[] ys = bevel ? new[] { yTop, yTop - ch, yBot + ch, yBot } : new[] { yTop, yBot };
            int rows = ys.Length;
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float rr = R, dr = 0;
                if (flutes > 0) { float ph = (i % per) / (float)per; rr = R - depth * Mathf.Sin(ph * Mathf.PI); dr = -depth * Mathf.Cos(ph * Mathf.PI) * Mathf.PI * flutes; }
                var tan = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); var tg = (tan * rr + dir * dr).normalized;
                var nn = Vector3.Cross(tg, Vector3.up).normalized; if (Vector3.Dot(nn, dir) < 0) nn = -nn;
                float u = uOff + 3f * i / seg;
                int ii = i % seg;   // 首尾同一点：磕缺用同一个值，接缝处不裂开
                for (int k = 0; k < rows; k++)
                {
                    float r2 = rr; var nk = nn;
                    if (bevel && (k == 0 || k == rows - 1))
                    {
                        float chip = Mathf.Max(0f, Mathf.PerlinNoise(uOff * 7.1f + (k == 0 ? 0f : 50f), ii * 0.21f) - 0.62f) * 0.03f;   // 偶尔一块 1～5 mm 的磕缺
                        r2 = rr - ch * 0.8f - chip;
                        nk = (nn + Vector3.up * (k == 0 ? 0.9f : -0.9f)).normalized;
                    }
                    v.Add(dir * r2 + Vector3.up * ys[k]); n.Add(nk); uv.Add(new Vector2(u, ys[k] / 0.25f));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int k = 0; k < rows - 1; k++)
                {
                    int a = i * rows + k, b = (i + 1) * rows + k, c = (i + 1) * rows + k + 1, d = i * rows + k + 1;
                    var nf = n[a] + n[d];
                    if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), nf) < 0) t.AddRange(new[] { a, c, b, a, d, c }); else t.AddRange(new[] { a, b, c, a, c, d });
                }
            if (capTop)
            {
                // 顶面截面：沿凹槽轮廓的扇形封口，法线朝上，大理石按平面坐标贴（看得到石材截面）
                int c0 = v.Count; v.Add(Vector3.up * yTop); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    var p = v[i * rows]; v.Add(p); n.Add(Vector3.up); uv.Add(new Vector2(0.5f + p.x / 0.25f, 0.5f + p.z / 0.25f));
                }
                for (int i = 0; i < seg; i++)
                {
                    int a = c0, b = c0 + 1 + i, c = c0 + 2 + i;
                    if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), Vector3.up) < 0) t.AddRange(new[] { a, c, b }); else t.AddRange(new[] { a, b, c });
                }
            }
            var m = new Mesh { name = "SW_Column" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateTangents(); m.RecalculateBounds(); return m;
        }

        /// <summary>章节天空：1～4 关晨光、5～8 关黄昏、9～12 关星夜（洞里的天空、天光颜色、环境反射）</summary>
        /// <summary>结局（第 12 关登顶后）：洞里的星夜先暗下去 → 换成金色穹顶油画慢慢亮起 = 天亮了；天光换成暖金</summary>
        public System.Collections.IEnumerator EndingDawn()
        {
            // 12-12：不再换成贴在近处半球上的穹顶油画（像一张图）→ 天色暗下去再亮成晨光全景，天庭各层（云 / 神殿 / 光柱）一起转成金色天光
            float e0 = skyMat.GetFloat("_Exposure");
            for (float k = 0; k < 1; k += Time.deltaTime / 1.4f) { skyMat.SetFloat("_Exposure", e0 * (1 - k * k)); yield return null; }
            skyMat.SetTexture("_Sky", A.skyDawn); skyMat.SetFloat("_UseDome", 0f);
            if (heaven) heaven.SetChapter(3);
            shaftTint = new Color(1.45f, 1.12f, 0.70f);
            for (float k = 0; k < 1; k += Time.deltaTime / 2.6f) { skyMat.SetFloat("_Exposure", 1.15f * Mathf.SmoothStep(0, 1, k)); yield return null; }
            skyMat.SetFloat("_Exposure", 1.15f);
        }

        public void ApplyChapterSky()
        {
            skyMat.SetFloat("_UseDome", 0f); holeScale = 1f;   // 结局用过的穹顶油画 / 扩大的洞口：下一关复原
            int ch = Mathf.Clamp(game.levelIndex / 4, 0, 2);
            var sky = ch == 0 ? A.skyDawn : ch == 1 ? A.skyDusk : A.skyNight;
            skyMat.SetTexture("_Sky", sky); skyMat.SetFloat("_Exposure", ch == 2 ? 1.25f : 1.0f);
            shaftTint = ch == 0 ? new Color(1.3f, 1.05f, 0.7f) : ch == 1 ? new Color(1.4f, 0.8f, 0.6f) : new Color(0.75f, 0.85f, 1.3f);
            if (sky) RenderSettings.customReflectionTexture = sky;
            // 云跟着天空换色
            Color ca, cb;
            if (ch == 0) { ca = new Color(1f, 1f, 1f); cb = new Color(1f, 0.95f, 0.88f); }
            else if (ch == 1) { ca = new Color(1f, 0.93f, 0.9f); cb = new Color(1f, 0.85f, 0.76f); }
            else { ca = new Color(0.86f, 0.9f, 1f); cb = new Color(0.72f, 0.78f, 0.95f); }
            var cm = clouds.main; cm.startColor = new ParticleSystem.MinMaxGradient(ca, cb);
            if (Scenery.I) Scenery.I.TintClouds(ca, cb);
            if (heaven) heaven.SetChapter(ch);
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

        public static Mesh RimMesh(float R, float h, int seg)   // 封面的天花板破洞也用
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
            if (game.levelIndex != lastLevel) { lastLevel = game.levelIndex; ApplyChapterSky(); }   // 换关（含跳关）就换章节天空
            if (st != last)
            {
                if (st == GameState.Burst) { shockT = 0; }
                if (st == GameState.Playing && (last == GameState.Won || last == GameState.Lost))
                {   // 新一关：洞口合上、碎块碎成粉尘、巨柱收掉
                    broken = false; ApplyChapterSky(); StartCoroutine(ClearAftermath());
                    if (column) Destroy(column.gameObject);
                }
                last = st;
            }
            // 柱头舒展：底面离开石圈顶后的 12 cm 内，横向从收拢宽度展开到原样（涡卷向两侧张开）
            if (capRoot)
            {
                float clear = capRoot.position.y - (game.tableTop + 0.03f);
                float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(clear / 0.12f));
                float sx = Mathf.Lerp(CapFold, CapScale, k);
                capRoot.localScale = new Vector3(sx, CapScale, sx);
            }
            // 云团：按进度聚拢；稳住时加速旋转、变亮；破顶时吹散
            float prog = Mathf.Clamp01(game.Progress);
            var ce = clouds.emission; ce.rateOverTime = (broken ? 0 : (st == GameState.Holding ? 11f : 7.5f + 2.5f * prog)) * (HeadsetPerf.Tier > 0 ? 0.5f : 1f);   // 头显持续掉帧降档后减半
            cloudSpin = Mathf.MoveTowards(cloudSpin, st == GameState.Holding ? 0.35f : (st == GameState.Burst ? 0.6f : 0.05f), dt * 0.3f);
            var cv = clouds.velocityOverLifetime; cv.orbitalY = cloudSpin; cv.radial = broken ? 0.5f : 0f;
            // 预警：稳住期间天花板金圈 + 裂纹生长
            float warnT = st == GameState.Holding ? Mathf.Clamp01(game.hold / GameTuning.I.holdSeconds) : (st == GameState.Burst ? 1f : (broken ? 1f : 0f));
            warn = Mathf.MoveTowards(warn, warnT, dt * 1.5f);
            // 破顶：塔顶碰到天花板（或爆发 1.6 秒后兜底）
            burstT = st == GameState.Burst ? burstT + dt : 0f;
            // 11-28：兜底原来看 shockT > 3.6，可 shockT 到 3 秒就被重置成 −1，兜底永远不触发（塔够不着天花板时卡住不破）→ 单独计爆发时长
            if (st == GameState.Burst && !broken && (game.tower.TopY >= game.ceiling - 0.02f || burstT > 3.6f)) Break();
            float openT = broken ? 1f : 0f;
            open = broken ? Mathf.MoveTowards(open, openT, dt * (open < 0.7f ? 2.6f : 0.5f)) : Mathf.MoveTowards(open, 0, dt * 0.8f);
            heat = broken ? Mathf.MoveTowards(heat, 0.15f, dt * 0.25f) : 1f;
            groundHeat = Mathf.MoveTowards(groundHeat, 0.2f, dt * 0.3f); groundCrackMat.SetFloat("_Heat", groundHeat);
            shaftK = Mathf.MoveTowards(shaftK, broken ? 1f : 0f, dt * (broken ? 0.8f : 0.6f));
            float eo = Mathf.SmoothStep(0, 1, open);
            foreach (var m in new[] { skyMat, occMat, crackMat }) m.SetFloat("_Open", eo);
            if (VirtualCeilingT) { Shader.SetGlobalVector("_SW_Hole0", new Vector4(C.x, C.y, C.z, holeRadius * holeScale)); Shader.SetGlobalFloat("_SW_Hole0Open", eo); }   // 虚拟天顶跟着一起破开
            skyMat.SetFloat("_Spin", Time.time * 0.004f);
            crackMat.SetFloat("_Warn", warn); crackMat.SetFloat("_Heat", heat);
            // 预告：塔接近天花板（进度 ≥ 70%）时，天花板上先浮出淡淡的铭文环轮廓
            pre = Mathf.MoveTowards(pre, !broken && st is GameState.Playing or GameState.Holding ? Mathf.Clamp01((prog - 0.7f) / 0.3f) : 0f, dt);
            crackMat.SetFloat("_Pre", pre);
            bool show = eo > 0.02f;
            if (heaven && heaven.gameObject.activeSelf != (show || broken)) heaven.gameObject.SetActive(show || broken);
            if (plaster.gameObject.activeSelf != show) plaster.gameObject.SetActive(show);
            if (show) plaster.localScale = new Vector3(eo * holeScale, 1, eo * holeScale);
            if (!Mathf.Approximately(appliedScale, holeScale))
            {
                appliedScale = holeScale;
                foreach (var m in new[] { skyMat, occMat, crackMat }) m.SetFloat("_Radius", holeRadius * holeScale);
                if (shaftT) shaftT.localScale = new Vector3(holeScale, 1, holeScale);
            }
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

#if UNITY_EDITOR
        // 编辑器自检：不打关直接破顶（看斜顶截面 / 瓦片滑落）
        public void DebugBreak() { if (!broken) Break(); }
#endif
        void Break()
        {
            broken = true; heat = 1f;
            dust.Play();
            if (heaven) { heaven.gameObject.SetActive(true); var cam = Camera.main; heaven.Place(cam ? cam.transform.position : game.head.transform.position); }
            Sfx.Play("ceiling_crack", C, 0.9f);
            StartCoroutine(SkyOpenSound());
            // 碎块只从洞口远离玩家的那半边落下、往外飘（不砸到玩家头顶，不吓人）
            // 12-12：角度在洞口本地坐标（斜顶时 root 是斜的）里取，落点也换回世界坐标，免得斜顶时碎块出生在屋面上下几十厘米
            var away = C - new Vector3(game.standPoint.x, C.y, game.standPoint.z); away.y = 0; away = root.InverseTransformDirection(away); float a0 = Mathf.Atan2(away.z, away.x);
            if (sloped) RoofCollapse(a0);
            // 平顶：灰泥碎块，另有三块大一点的板块（看得出是“天花板裂下来一片”）
            for (int i = 0; i < (sloped ? 6 : 16); i++)
            {
                float a = a0 + Random.Range(-1.1f, 1.1f), r = holeRadius * Edge(a) * Random.Range(0.6f, 1.0f);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                SpawnChunk(chunkPlaster, root.TransformPoint(dir * r) + Vector3.down * 0.03f, root.TransformDirection(dir) * Random.Range(0.05f, 0.25f) + Vector3.down * Random.Range(0.1f, 0.4f),
                           new Vector3(Random.Range(0.015f, 0.05f), Random.Range(0.006f, 0.014f), Random.Range(0.015f, 0.045f)));
            }
            if (!sloped)
                for (int i = 0; i < 3; i++)
                {
                    float a = a0 + Random.Range(-0.8f, 0.8f), r = holeRadius * Edge(a) * Random.Range(0.75f, 0.95f);
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    SpawnChunk(chunkPlaster, root.TransformPoint(dir * r) + Vector3.down * 0.04f, root.TransformDirection(dir) * Random.Range(0.03f, 0.12f) + Vector3.down * Random.Range(0.05f, 0.2f),
                               new Vector3(Random.Range(0.06f, 0.09f), Random.Range(0.012f, 0.018f), Random.Range(0.05f, 0.08f)));
                }
            Debug.Log(sloped ? "[SW] 破顶（斜屋顶：瓦片顺坡滑落）" : "[SW] 破顶");
        }
    }
}
