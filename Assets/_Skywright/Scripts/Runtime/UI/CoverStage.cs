// 封面（擎天巨神方案，11-25 用户选定）：
//   背景（CoverStage，菜单页一直在）：大理石巨神从石雕云里升起、双手托柱头顶到真实天花板，头顶的天花板破开一个洞，洞里是油画天空；
//     开局时巨神慢慢沉进云里（落到地板以下就被地面遮挡体挡住）、破洞合上；回菜单时反过来。都有过程，不凭空出现 / 消失。
//   标题页（CoverStage.BuildTitle，跟着页面升起 / 沉下）：左边标题残碑（刻字 + 金箔），正前方三级残破台阶 = 启程 / 无尽 / 设置，
//     右下单独一块小碎石 = 退出（注视 + 捏住 1 秒才退出），“无尽”台阶上一枚铜月桂封印 XII（通关第十二层才开启）。
// 远近三层：台阶最近（伸手可及）、残碑居中、巨神最远（约 1.4 米）。所有石件正面朝向玩家。
using System.Collections;
using UnityEngine;

namespace Skywright
{
    public class CoverStage : MonoBehaviour
    {
        SkyGame game; Quaternion F; Vector3 fwd, right, W; float holeR = 0.78f;
        Transform titan, holeRoot; Material skyMat, occMat; ParticleSystem smoke;
        HeavenLayers heaven; float heavenCheck;
        /// <summary>天庭各层按玩家眼睛摆进洞口视线锥：第一次开洞时摆，之后玩家走开超过 0.7 m 再重摆</summary>
        void PlaceHeaven()
        {
            if (!heaven || !holeRoot || !holeRoot.gameObject.activeInHierarchy) return;
            var cam = Camera.main; if (!cam) return;
            var eye = cam.transform.position;
            if (!heaven.Placed || Vector3.Distance(eye, heaven.PlacedEye) > 0.7f) heaven.Place(eye);
        }
        float shown, target;            // 0 = 沉在云下 / 洞合上，1 = 立起 / 洞开着
        float delay, dur = 2.6f;
        float titanH, baseY;
        public bool Shown => target > 0.5f;

        public static CoverStage Build(Transform parent, SkyGame g, Quaternion facing)
        {
            var s = new GameObject("Cover").AddComponent<CoverStage>(); s.transform.SetParent(parent, false);
            s.game = g; s.F = facing; s.fwd = facing * Vector3.forward; s.right = facing * Vector3.right;
            s.W = new Vector3(g.wellCenter.x, g.tableTop, g.wellCenter.z);
            s.BuildBackdrop();
            return s;
        }

        // ───────── 巨神 + 天花板破洞 + 云座烟气 ─────────
        void BuildBackdrop()
        {
            var art = CoverArt.I; var A = PropArt.I; if (!art || art.titan == null || !art.titan.mesh) return;
            // 尺寸：云座底在桌面下 25 cm，柱头顶到天花板下 1 cm（模型高 1）
            baseY = game.tableTop - 0.25f;
            titanH = Mathf.Max(1.2f, game.CoverCeiling - 0.01f - baseY);
            var at = W + fwd * 1.05f + right * 0.02f;
            titan = new GameObject("Titan").transform; titan.SetParent(transform, false);
            titan.rotation = F * Quaternion.Euler(0, -90f, 0);     // 模型正面朝 −x（导入时 x 取反后）→ 转到朝玩家（−fwd）
            titan.localScale = Vector3.one * titanH;
            titan.position = new Vector3(at.x, baseY + 0.5f * titanH, at.z);
            titan.gameObject.AddComponent<MeshFilter>().sharedMesh = art.titan.mesh;
            var mr = titan.gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterials = art.titan.mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // 天花板破洞（静态，复用破顶的天空洞口着色器）：巨神柱头正上方
            if (A)
            {
                float R = holeR;   // 0.78：柱头顶板宽约 0.86 m：洞口要比它大，天空才从柱头四周露出来（0.42 时整个被挡住）
                holeRoot = new GameObject("CoverHole").transform; holeRoot.SetParent(transform, false);
                holeRoot.position = new Vector3(at.x, game.CoverCeiling - 0.002f, at.z); holeRoot.rotation = game.CoverCeilingTilt;
                skyMat = new Material(A.skyHole); skyMat.SetFloat("_Radius", R); skyMat.SetFloat("_Open", 0f);
                skyMat.SetTexture("_Sky", A.skyDawn); skyMat.SetFloat("_Exposure", 1.05f);
                skyMat.SetFloat("_Flatten", 0.25f);   // 没有穹顶油画时的退路：全景天空把视线压向地平线
                // 11-26 用户（图 8）：洞里糊成一片橙色 → 穹顶油画：视线穿过洞口打到 1.4 m 的虚拟半球上取圆形油画，左右眼透视不同，有真纵深
                // 12-12 用户：洞里的天庭不能像一张图（穹顶油画贴在 1.4 m 的半球上，太近）→ 不再用油画，换成全景天空 + 真有纵深的几层（HeavenLayers）
                skyMat.SetFloat("_Flatten", 0.45f); skyMat.SetColor("_EdgeColor", new Color(0.9f, 0.62f, 0.3f, 1f));
                heaven = HeavenLayers.Build(holeRoot, "CoverHeaven", holeRoot.position, R, 7);
                if (false && CoverArt.I && CoverArt.I.domePainting)
                {
                    skyMat.SetTexture("_Dome", CoverArt.I.domePainting); skyMat.SetFloat("_UseDome", 1f); skyMat.SetFloat("_DomeR", 1.4f);
                    skyMat.SetFloat("_Exposure", 1.12f); skyMat.SetColor("_EdgeColor", new Color(0.9f, 0.62f, 0.3f, 1f));
                }
                Plane(holeRoot, "Sky", skyMat, R * 1.5f, 0f);
                // 11-26 晚：通关（结局「天冠」之后）封面破洞边上一直留着这圈十二枚金太阳
                if (GameFlow.Cleared >= Levels.All.Count)
                {
                    var cm = new Material(UIKit.Gold) { name = "SW_CrownSun" }; cm.EnableKeyword("_EMISSION"); cm.SetColor("_EmissionColor", new Color(0.9f, 0.55f, 0.2f)); cm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30f * Mathf.Deg2Rad, ringR = R * SkyBreak.Edge(a) + 0.09f;
                        var sg = UIKit.Sun(holeRoot, "CrownSun" + (i + 1), new Vector3(Mathf.Cos(a) * ringR, -0.03f, Mathf.Sin(a) * ringR), 0.03f, 0.005f, cm);
                        if (sg) sg.transform.localRotation = Quaternion.Euler(90f, 0, 0);   // 平贴天花板、朝下
                    }
                }
                // 天花板遮挡圈（只写深度，和游戏破顶同一个）：洞外画什么都被挡住，头显里看到的是真实天花板。
                // 11-26 以前封面漏了它 → 洞口那圈灰泥墙从天花板后面透出来，像贴纸
                occMat = new Material(A.ceilingOccluder); occMat.SetFloat("_Radius", R); occMat.SetFloat("_Open", 1f);
                Plane(holeRoot, "CeilingOccluder", occMat, 3f, 0.0005f);
                // 11-28：虚拟天顶（读不到天花板 / 斜顶）：洞口四周只留一圈参差的天花板碎片（和洞口断面一样厚 7 cm），跟洞口一起出现
                if (game.VirtualCeilingOn) VirtualCeiling.Build(holeRoot, holeRoot.position, R, 0.26f, 0.07f, 11, A);
                // 洞口断面：严格沿洞口轮廓笔直往上 7 cm（天花板厚度），下沿 1.2 cm 白灰泥层参差断开，上面是暗一些的楼板断面
                var rim = new GameObject("PlasterRim"); rim.transform.SetParent(holeRoot, false);
                rim.AddComponent<MeshFilter>().sharedMesh = BreakWall(R, 0.07f, 0.012f, 220);
                var plaster = new Material(Shader.Find("Universal Render Pipeline/Lit")); plaster.SetColor("_BaseColor", new Color(0.88f, 0.85f, 0.80f)); plaster.SetFloat("_Smoothness", 0.08f);
                var slab = new Material(Shader.Find("Universal Render Pipeline/Lit")); slab.SetColor("_BaseColor", new Color(0.46f, 0.42f, 0.38f)); slab.SetFloat("_Smoothness", 0.05f);
                var rr = rim.AddComponent<MeshRenderer>(); rr.sharedMaterials = new[] { plaster, slab }; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // 12-12 斜顶：封面破洞也换成屋顶截面（灰泥 / 木椽 / 望板 / 陶瓦 + 断椽头），和游戏里破顶一致
                if (!game.VirtualCeilingOn && Quaternion.Angle(game.CoverCeilingTilt, Quaternion.identity) > 4f)
                {
                    var dl = holeRoot.InverseTransformDirection(Vector3.ProjectOnPlane(Vector3.down, holeRoot.up).normalized); dl.y = 0;
                    rim.GetComponent<MeshFilter>().sharedMesh = RoofSection.Mesh(R, dl, 220, 0.10f);
                    rr.sharedMaterials = RoofSection.Mats(plaster);
                }
                // 云座周围几缕写实暖色烟气（照片质感烟团，画出来的云在房间里像剪纸）
                smoke = Scenery.MakeParticles("CoverSmoke", transform, A.Cloud(A.dustAtlas ? A.dustAtlas : A.clouds[0], new Color(1.05f, 1.0f, 0.94f, 0.22f), 0.1f), 40);
                if (A.dustAtlas) Scenery.CloudSheet(smoke, 2, 2, 3);
                smoke.transform.position = new Vector3(at.x, baseY + 0.22f * titanH, at.z);
                var m = smoke.main; m.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f); m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.005f, 0.02f); m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); m.prewarm = true;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                var e = smoke.emission; e.rateOverTime = 2.6f;
                var sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.42f * titanH * 0.5f; sh.radiusThickness = 0.4f; sh.rotation = new Vector3(-90, 0, 0);
                var ro = smoke.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
                Scenery.FadeInOut(smoke, 0.3f);
                smoke.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
            }
            Apply(0f);
        }

        /// <summary>洞口断面：内壁顶点严格落在洞口轮廓（SkyBreak.Edge，和着色器同一条函数）上，只往上长，不外翻。
        /// 子网格 0 = 下沿白灰泥层（下沿参差），1 = 上面的楼板断面。法线朝洞心。</summary>
        static Mesh BreakWall(float R, float h, float plasterH, int seg)
        {
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>();
            var t0 = new System.Collections.Generic.List<int>(); var t1 = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.PI * 2 * i / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var p = d * R * SkyBreak.Edge(a);
                float jag = 0.004f * Mathf.Sin(a * 37f) + 0.003f * Mathf.Sin(a * 91f + 1f) + 0.002f * Mathf.Sin(a * 173f + 2f);   // 灰泥层断口参差（只往上缺，不往下垂）
                float y0 = Mathf.Max(0f, jag) + 0.0006f, y1 = plasterH + 0.5f * jag, y2 = h + 0.006f * Mathf.Sin(a * 23f + 0.7f);
                foreach (var y in new[] { y0, y1, y1, y2 }) { v.Add(p + Vector3.up * y); n.Add(-d); }
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 4, b = a + 4;
                void Quad(System.Collections.Generic.List<int> T, int lo, int hi)
                {
                    int p0 = a + lo, p1 = b + lo, p2 = b + hi, p3 = a + hi;
                    if (Vector3.Dot(Vector3.Cross(v[p1] - v[p0], v[p2] - v[p0]), n[p0]) < 0) T.AddRange(new[] { p0, p2, p1, p0, p3, p2 }); else T.AddRange(new[] { p0, p1, p2, p0, p2, p3 });
                }
                Quad(t0, 0, 1); Quad(t1, 2, 3);
            }
            var m = new Mesh { name = "SW_CoverBreakWall", subMeshCount = 2 }; m.SetVertices(v); m.SetNormals(n);
            m.SetTriangles(t0, 0); m.SetTriangles(t1, 1); m.RecalculateBounds(); return m;
        }

        static void Plane(Transform parent, string n, Material m, float half, float dy)
        {
            var q = new GameObject(n); q.transform.SetParent(parent, false); q.transform.localPosition = new Vector3(0, dy, 0);
            var v = new[] { new Vector3(-half, 0, -half), new Vector3(half, 0, -half), new Vector3(half, 0, half), new Vector3(-half, 0, half) };
            var mesh = new Mesh { name = "SW_Cover" + n }; mesh.vertices = v; mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.normals = new[] { Vector3.down, Vector3.down, Vector3.down, Vector3.down };
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(half * 2, 0.4f, half * 2));
            q.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// <summary>显示 / 收起背景（巨神升起 / 沉下、破洞开 / 合）。delaySec 后开始，durSec 走完</summary>
        public void SetShown(bool on, float delaySec = 0f, float durSec = 2.6f)
        {
            float tg = on ? 1f : 0f; if (Mathf.Approximately(tg, target)) return;
            target = tg; delay = delaySec; dur = durSec;
        }

        void Update()
        {
            if ((heavenCheck -= Time.deltaTime) < 0) { heavenCheck = 1f; PlaceHeaven(); }
            if (Mathf.Approximately(shown, target)) return;
            if (delay > 0) { delay -= Time.deltaTime; return; }
            shown = Mathf.MoveTowards(shown, target, Time.deltaTime / dur);
            Apply(shown);
        }

        void Apply(float k)
        {
            float s = k * k * k * (k * (k * 6 - 15) + 10);       // smootherstep：慢起、缓停（不吓人）
            if (titan)
            {
                titan.position = new Vector3(titan.position.x, baseY + 0.5f * titanH - (1 - s) * (titanH + 0.1f), titan.position.z);
                titan.gameObject.SetActive(k > 0.001f);
            }
            float ho = Mathf.Clamp01((s - 0.55f) / 0.45f);          // 柱头快顶到天花板时洞口才开
            if (skyMat) skyMat.SetFloat("_Open", ho);
            if (holeRoot && game && game.VirtualCeilingOn) { var hp = holeRoot.position; Shader.SetGlobalVector("_SW_Hole1", new Vector4(hp.x, hp.y, hp.z, holeR)); Shader.SetGlobalFloat("_SW_Hole1Open", ho); }   // 11-28：虚拟天顶在封面破洞处挖开
            if (holeRoot) { holeRoot.Find("PlasterRim").localScale = new Vector3(ho, ho > 0 ? 1 : 0, ho); holeRoot.gameObject.SetActive(ho > 0.001f); }
            if (smoke) { var e = smoke.emission; e.rateOverTime = 2.6f * s; }
        }

        // ───────── 标题页：残碑 / 台阶 / 退出 / 封印 ─────────
        public static void BuildTitle(Transform page, SkyGame g, Quaternion facing, bool endlessLocked,
                                      System.Action onStart, System.Action onEndless, System.Action onSettings, System.Action onQuit)
        {
            var art = CoverArt.I; if (!art) return;
            var fwd = facing * Vector3.forward; var right = facing * Vector3.right;
            var W = new Vector3(g.wellCenter.x, g.tableTop, g.wellCenter.z);
            Vector3 P(float r, float up, float f) => W + right * r + Vector3.up * up + fwd * f;
            Quaternion Face(Vector3 pos, float yaw = 0, float pitch = 0)
            {
                var to = g.head.transform.position - pos; to.y = 0;   // 正面（+z）朝玩家，只绕竖轴转
                return Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? to.normalized : -fwd, Vector3.up) * Quaternion.Euler(pitch, yaw, 0);
            }
            CoverStone Stone(string n, CoverArt.Piece zh, CoverArt.Piece en, Vector3 pos, float yaw, float pitch)
            {
                var t = new GameObject(n).transform; t.SetParent(page, false); t.position = pos; t.rotation = Face(pos, yaw, pitch);
                return CoverStone.Make(t, zh, en);
            }
            // 标题残碑（左边、略低于视线，微微后仰）
            var stele = Stone("Stele", art.steleZh, art.steleEn, P(-0.40f, 0.50f, 0.34f), 8f, -4f);   // 标志 + 署名刻在标题旁（不再另挂铜牌）
            // 台阶：从井口上方往巨神的云座一级级升上去（每级往后 8.5 cm、往上 8.5 cm），各级略有错位和偏转，像散落后又被托起的残阶
            System.Action[] acts = { onStart, onEndless, onSettings };
            float[] dx = { 0.02f, -0.015f, 0.01f }, yaw = { -2.5f, 1.8f, -1.2f };
            CoverStone endless = null;
            for (int i = 0; i < 3; i++)
            {
                var st = Stone("Step" + i, art.stepsZh[i], art.stepsEn[i], P(0.06f + dx[i], 0.34f + 0.088f * i, 0.04f + 0.086f * i), yaw[i], 0f);
                var tb = Tablet.Custom(HitPoint(st), new Vector2(st.mesh.bounds.size.x, st.mesh.bounds.size.y), acts[i]); st.tablet = tb;
                if (i == 1) { endless = st; tb.locked = endlessLocked; }
            }
            // 11-26 晚：通关后封印的位置嵌一枚金太阳（十二层的天冠印记）——字本来就给封印留了位置，空着会显得不居中；
            //   第一次通关回到封面：封印还在，升好后抖、脱落、露出金太阳（BreakSeal），只播一次
            bool breakNow = !endlessLocked && PlayerPrefs.GetInt("sw_seal_broken", 0) == 0;
            // 铜月桂封印：贴在“无尽”立面右侧（字往左偏了 18 mm 让出位置）
            if (endless && (endlessLocked || breakNow) && art.seal != null)
            {
                var b = endless.mesh.bounds;
                var seal = new GameObject("Seal").transform; seal.SetParent(endless.body, false);
                // 封印模型正面本来就朝 +z（和台阶立面同向）；立面在踏步边后 3.2 mm，封印背面贴在立面上
                // 石件正面朝玩家，它的 +x 在玩家看来是左边 → 封印放 −x（玩家的右边）。右端是完整的边（断口在左端），
                // 封印中心离右端 45 mm（Tools/art/cover_layout.json 的 seal_from_end；刻字已按它把字放在断口和封印之间居中）。b.min.x 含 3.2 mm 踏步边
                seal.localPosition = new Vector3(b.min.x + 0.0032f + 0.045f, b.center.y - 0.001f, b.max.z - 0.0032f + 0.003f);
                seal.gameObject.AddComponent<MeshFilter>().sharedMesh = art.seal.mesh;
                seal.gameObject.AddComponent<MeshRenderer>().sharedMaterials = art.seal.mats;
                endless.seal = seal;
                endless.SendMessage("ApplyLang");   // 按当前语言把封印放到字旁边
                endless.tablet.onLockedPress = () => endless.Wobble();
                if (endlessLocked)
                {
                    var hint = UIKit.Text(endless.transform, "通关第十二关后开启", new Vector3(0, -0.014f, b.max.z + 0.002f), 0.0125f, 0.26f); hint.color = UIKit.Ink; hint.Apply();
                    hint.transform.localRotation = Quaternion.Euler(0, 180f, 0);   // 石件正面朝 +z：字转过来，不然从正面看是镜像
                    endless.hint = hint;
                }
                else endless.tablet.locked = true;   // 碎封印的过程中先锁着
            }
            if (endless && !endlessLocked)
            {
                var b = endless.mesh.bounds;
                var mm = new Material(UIKit.Gold) { name = "SW_SealSun" }; mm.EnableKeyword("_EMISSION"); mm.SetColor("_EmissionColor", new Color(0.45f, 0.27f, 0.09f)); mm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                var sunGo = UIKit.Sun(endless.body, "SunMark", new Vector3(b.min.x + 0.0032f + 0.045f, b.center.y - 0.001f, b.max.z - 0.0032f + 0.0012f), 0.0165f, 0.0022f, mm);
                endless.mark = sunGo ? sunGo.transform : null;
                endless.SendMessage("ApplyLang");
                if (breakNow) endless.StartCoroutine(endless.BreakSeal());
            }
            // 退出：右下单独一块小碎石；注视 + 捏住 1 秒
            var q = Stone("Quit", art.quitZh, art.quitEn, P(0.40f, 0.26f, 0.02f), -10f, 6f);
            var qb = q.mesh.bounds;
            q.tablet = Tablet.Custom(HitPoint(q), new Vector2(qb.size.x, qb.size.y), onQuit); q.tablet.holdSeconds = 1.0f;
            // 11-26 用户：“开始游戏的封面之前不是还有什么模型云吗，咋看不见了” → 概念图 A4 里托着台阶 / 退出碎石的大理石卷云。
            // 一个模型（0.50 × 0.27 × 0.25 m，原点在底面中心、正面朝 +z）三种缩放 / 朝向；转 180° 看到的是背面（卷涡上下左右换位），像另一朵。
            // 不许穿模：云顶和上面石件底面留 4 mm；左云让开台阶的横向范围（台阶最左 −0.097 m）。
            if (art.clouds != null && art.clouds.Length > 0 && art.clouds[0].mesh)
            {
                const float CH = 0.252f;   // 卷云模型高（米）
                void Cloud(string n, float scale, float r, float topUp, float f, float yaw)
                {
                    var pos = P(r, topUp - CH * scale - 0.004f, f);
                    var t = new GameObject(n).transform; t.SetParent(page, false); t.position = pos; t.rotation = Face(pos, yaw, 0f); t.localScale = Vector3.one * scale;
                    t.gameObject.AddComponent<MeshFilter>().sharedMesh = art.clouds[0].mesh;
                    t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = art.clouds[0].mats;
                }
                Cloud("CloudUnderSteps", 0.85f, 0.07f, 0.34f, 0.07f, -6f);          // 托着最下一级台阶
                Cloud("CloudLeft", 0.55f, -0.33f, 0.30f, -0.02f, 180f + 14f);      // 台阶左前方、比最下一级低：离开巨神云座，像台阶脚下漫开的云
                Cloud("CloudUnderQuit", 0.50f, 0.42f, 0.26f, 0.00f, -12f);           // 垫着退出碎石（整朵露在碎石下面）
            }
        }

        public static Transform Hit(CoverStone st) => HitPoint(st);
        /// <summary>注视 / 触碰的判定点放在立面中心（模型原点在底边中点，离字 3 cm 多；三级台阶上下只隔 8.8 cm，判定点不准会看着这级选中那级）</summary>
        static Transform HitPoint(CoverStone st)
        {
            var b = st.mesh.bounds;
            var h = new GameObject("hit").transform; h.SetParent(st.transform, false); h.localPosition = new Vector3(b.center.x, b.center.y, b.max.z);
            return h;
        }
    }

    /// <summary>封面石件：中英两套网格切换；悬停往外滑出 + 金字慢慢亮起；按下顿一下；按住时（退出）金字越来越亮、石头微微发颤</summary>
    public class CoverStone : MonoBehaviour
    {
        public CoverArt.Piece zh, en;
        public Tablet tablet; public Transform body, seal, mark; public LocText hint;   // mark：通关后封印位置的金太阳
        public Mesh mesh => mf.sharedMesh;
        public float faceInset;                  // 台阶类：立面在踏步边后 3.2 mm
        public float FaceZ => mesh.bounds.max.z - faceInset;
        public float baseGlow;                   // 常亮（例：当前选中的语言）
        public bool dimGold;                     // 金箔褪成暗铜（例：没选中的语言）
        public bool ungilded;                    // 没镀金：刻槽只是石色、整块压暗（例：没开启的关）
        MeshFilter mf; MeshRenderer mr; MaterialPropertyBlock mpb; float wobble;

        public static CoverStone Make(Transform t, CoverArt.Piece zh, CoverArt.Piece en)
        {
            var s = t.gameObject.AddComponent<CoverStone>(); s.zh = zh; s.en = en;
            s.body = new GameObject("body").transform; s.body.SetParent(t, false);
            s.mf = s.body.gameObject.AddComponent<MeshFilter>(); s.mr = s.body.gameObject.AddComponent<MeshRenderer>();
            s.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;   // 单面投影时背面被剔除，影子里会从刻槽透出字形
            s.mpb = new MaterialPropertyBlock();
            s.ApplyLang();
            return s;
        }
        void OnEnable() { Loc.Changed += ApplyLang; }
        void OnDisable() { Loc.Changed -= ApplyLang; }
        void ApplyLang()
        {
            var p = Loc.En && en != null && en.mesh ? en : zh;
            if (mf && p != null) { mf.sharedMesh = p.mesh; mr.sharedMaterials = p.mats; }
            // 封印跟着字走（字 + 封印成组居中，中英字宽不同）。石件正面朝玩家：阅读方向向右 = 本地 −x
            if (seal && p != null && p.sealX > -900f) { var lp = seal.localPosition; lp.x = -p.sealX; seal.localPosition = lp; }
            if (mark && p != null && p.sealX > -900f) { var lp = mark.localPosition; lp.x = -p.sealX; mark.localPosition = lp; }
        }
        public void Wobble() { wobble = 1f; }

        /// <summary>碎封印（第一次通关后回到封面）：预告（越抖越厉害 1.4 秒）→ “当”一声脱落、往前翻落 → 露出金太阳、解锁 → 落地后缩小消失</summary>
        public System.Collections.IEnumerator BreakSeal()
        {
            Debug.Log("[SW] 碎封印：开始 seal=" + (seal != null));
            if (!seal) yield break;
            yield return new WaitForSeconds(2.8f);   // 等巨神和页面升好、玩家看清楚
            Debug.Log("[SW] 碎封印：开始抖 seal=" + (seal != null) + " active=" + gameObject.activeInHierarchy);
            for (float k = 0; k < 1 && seal; k += Time.deltaTime / 1.4f) { wobble = 0.2f + 0.9f * k * k; yield return null; }
            if (!seal) yield break;
            Debug.Log("[SW] 碎封印：脱落");
            Sfx.Play("hit_brass", seal.position, 0.75f, 0.72f);
            var w = seal; seal = null; wobble = 0f;
            // 先像从石面上剥下来：以封印底边为轴往前翻开 35°（0.5 秒），边翻边掉一撮铜绿碎屑；然后才交给物理掉下去
            var A = PropArt.I;
            if (A)
            {
                var ps = Scenery.MakeParticles("SealDust", transform, A.Glow(A.spark ? A.spark : A.mist, new Color(0.55f, 0.72f, 0.55f, 0.8f), 0.6f), 40);
                ps.transform.position = w.position;
                var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.loop = false; m.duration = 0.4f; m.gravityModifier = 0.25f;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f); m.startSize = new ParticleSystem.MinMaxCurve(0.0015f, 0.004f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
                var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.018f;
                Scenery.FadeInOut(ps, 0.2f);
                ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard; ps.Play();
                Destroy(ps.gameObject, 2f);
            }
            var hinge = w.position + w.rotation * Vector3.down * 0.019f;   // 底边（封印直径 40 mm）
            var axis = w.rotation * Vector3.right; var p0 = w.position; var r0 = w.rotation;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.5f)
            {
                float a = -35f * k * k;   // 越翻越快
                var q = Quaternion.AngleAxis(a, axis);
                w.SetPositionAndRotation(hinge + q * (p0 - hinge), q * r0);
                yield return null;
            }
            w.SetParent(transform.parent, true);
            w.gameObject.AddComponent<BoxCollider>();
            var rb = w.gameObject.AddComponent<Rigidbody>(); rb.mass = 0.15f;
            rb.linearVelocity = transform.forward * 0.12f + Vector3.up * 0.04f; rb.angularVelocity = axis * -3f + new Vector3(0, 0.6f, 0);
            if (tablet) tablet.locked = false;
            PlayerPrefs.SetInt("sw_seal_broken", 1); PlayerPrefs.Save();
            yield return new WaitForSeconds(0.15f);
            if (mark) Sfx.Play("spell_cast", mark.position, 0.45f, 1.1f);   // 金太阳露出来：轻轻一声
            baseGlow = 0.5f;
            for (float k = 0; k < 1; k += Time.deltaTime / 1.6f) { baseGlow = Mathf.Lerp(0.5f, 0f, k); yield return null; }
            baseGlow = 0f;
            yield return new WaitForSeconds(0.6f);
            if (!w) yield break;
            var s0 = w.localScale;
            for (float k = 0; k < 1 && w; k += Time.deltaTime / 0.6f) { w.localScale = s0 * (1 - k * k); yield return null; }
            if (w) Destroy(w.gameObject);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float hov = tablet ? tablet.HoverAmt : 0f, prs = tablet ? tablet.PressAmt : 0f, hold = tablet ? tablet.HoldAmt : 0f;
            bool locked = tablet && tablet.locked;
            // 滑出：悬停往外 6 mm；按下顿回去（半个正弦）；按住时（退出）细微发颤
            float shake = hold > 0 ? (Mathf.PerlinNoise(Time.unscaledTime * 18f, 0.3f) - 0.5f) * 0.0016f * hold : 0f;
            body.localPosition = new Vector3(shake, 0, 0.006f * hov - 0.005f * Mathf.Sin(prs * Mathf.PI));
            // 金字：平时只有金属本色；悬停 0.25 秒内暖光亮起，按住时越来越亮
            float glow = Mathf.Max(Mathf.Max(hov * 0.55f, hold * 1.4f), baseGlow) * (locked ? 0.35f : 1f);
            if (mr && mr.sharedMaterials.Length > 1)
            {
                mr.GetPropertyBlock(mpb, 1);
                mpb.SetColor("_EmissionColor", new Color(1.0f, 0.62f, 0.25f) * glow);
                mpb.SetColor("_BaseColor", ungilded ? new Color(0.58f, 0.56f, 0.52f) : dimGold && hov < 0.5f ? new Color(0.36f, 0.31f, 0.26f) : new Color(0.70f, 0.50f, 0.20f));
                if (ungilded) mpb.SetColor("_EmissionColor", Color.black);
                mr.SetPropertyBlock(mpb, 1);
            }
            if (mr && ungilded) { mr.GetPropertyBlock(mpb, 0); mpb.SetColor("_BaseColor", new Color(0.84f, 0.82f, 0.79f)); mr.SetPropertyBlock(mpb, 0); }
            if (!seal && wobble > 0f)   // 没封印的石件（没开的关）：按了整块轻轻左右晃一下
            {
                wobble = Mathf.MoveTowards(wobble, 0f, dt * 1.8f);
                body.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 24f) * 2.5f * wobble);
            }
            if (seal)
            {
                wobble = Mathf.MoveTowards(wobble, 0f, dt * 1.6f);
                seal.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 26f) * 7f * wobble);   // 绕自己的正面轴晃
            }
            if (hint && hint.tmp) hint.tmp.alpha = Mathf.MoveTowards(hint.tmp.alpha, (tablet && tablet.Hovered) ? 1f : 0f, dt * 4f);
        }
    }
}
