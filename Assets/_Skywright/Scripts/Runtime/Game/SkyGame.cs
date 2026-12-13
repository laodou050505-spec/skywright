// 总流程（白模阶段）：摆房间 → 建井口和塔 → 开一关 → 判输赢 → 爆发破顶。
// 编辑器里自动搭一个占位房间（地板 / 墙 / 天花板 / 桌子），只在编辑器里有；头显上是透视看到的真实房间。
using UnityEngine;
using UnityEngine.XR;

namespace Skywright
{
    public enum GameState { Menu, Playing, Holding, Burst, Won, Lost }

    [DefaultExecutionOrder(30)]
    public class SkyGame : MonoBehaviour
    {
        public HandInput input;
        public Grabber grabber;
        public Tower tower;
        public Spawner spawner;
        public Camera head;

        [Header("房间（读不到扫描时的默认值）")]
        public float tableTop = 0.75f;
        public Vector2 tableSize = new(1.2f, 0.8f);
        public float ceiling = 2.4f;
        public Vector3 wellCenter = new(0, 0, 0);
        public Vector3 standPoint = new(0, 0, -0.5f);
        public float simHeadHeight = 1.62f;
        /// <summary>11-28：这一局用的是系统扫描出的真桌子（否则是虚拟祭坛）</summary>
        public bool RealTable { get; private set; }
        /// <summary>11-28：天花板读不到 / 是斜的 / 高度不合理 → 用浮在云里的虚拟天顶（VirtualCeiling）</summary>
        public bool VirtualCeilingOn { get; private set; }
        /// <summary>封面破洞（井口前 1.05 m）正上方的天花板高度：平顶时和 ceiling 一样，斜顶时按那一点的真实高度</summary>
        public float CoverCeiling { get; private set; } = 2.4f;
        /// <summary>斜顶时井口 / 封面破洞处天花板的倾斜（洞口整体顺着坡度转；平顶为单位旋转）</summary>
        public Quaternion CeilingTilt { get; private set; } = Quaternion.identity;
        public Quaternion CoverCeilingTilt { get; private set; } = Quaternion.identity;
        /// <summary>开局时房间判断的结果（日志 / 自查用）</summary>
        public string RoomNote { get; private set; } = "";
        /// <summary>游戏的“前方”：站位 → 井口（水平）</summary>
        public Vector3 Forward { get { var f = wellCenter - standPoint; f.y = 0; return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward; } }

        public int levelIndex;
        public int seed = 1;
        public GameState state;
        public float hold;
        public LevelDef Level { get; private set; }
        /// <summary>进度：闯关 = 塔高 / 目标；无尽 = 这一层里走了多少（上一道刻度 → 下一道刻度），标尺和鼓灯每层从底下重新长</summary>
        public float Progress => Level == null ? 0 : Endless ? Mathf.Max(0f, (tower.Height - EndlessMark(EndlessStage - 1)) / (EndlessMark(EndlessStage) - EndlessMark(EndlessStage - 1))) : tower.Height / TargetHeight;
        /// <summary>无尽第 s 道刻度的塔高（s = −1 是桌面）：第一道 18 cm，之后每 7 cm 一道（塔会往井里沉，可以一直长）</summary>
        public static float EndlessMark(int s) => s < 0 ? 0f : 0.18f + 0.07f * s;
        public float EndlessTarget => EndlessMark(EndlessStage);
        /// <summary>无尽这一局塔最高长到多少（米）</summary>
        public float EndlessBest { get; private set; }
        /// <summary>无尽升层（参数 = 新的层号，1 起）</summary>
        public System.Action<int> onMilestone;
        /// <summary>上一次升层的时刻（井圈刻铭闪亮用）</summary>
        [System.NonSerialized] public float milestoneTime = -100f;
        /// <summary>本局实际目标高度：同一关连输三次以后，目标降 5%（11-27 用户：第二次重来不降，第三次失败后才降、只降一点点）</summary>
        public float TargetHeight => Level == null ? 1f : Endless ? EndlessTarget : Level.targetHeight * (Eased ? 0.95f : 1f);
        /// <summary>这一局是“连输三次后放宽”的一局（目标 −5%）</summary>
        public bool Eased { get; private set; }
        public static int LossStreak(int lv) => PlayerPrefs.GetInt("sw_loss_" + lv, 0);
        public int LivesLeft => Mathf.Max(0, (TestLives > 0 ? TestLives : G.lives) - tower.fallenCount - carriedFallen);
        /// <summary>测试用的临时命数（不写回 GameTuning 资源；进入运行时清零）</summary>
        public static int TestLives;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { TestLives = 0; }
        int carriedFallen;
        public bool Ready { get; private set; }
        public bool Endless { get; private set; }
        public int EndlessStage { get; private set; }
        /// <summary>章节天空：闯关 1～4 晨光、5～8 黄昏、9～12 星夜；无尽按层数往上换</summary>
        public int SkyChapter => Endless ? Mathf.Min(EndlessStage, 2) : Mathf.Clamp(levelIndex / 4, 0, 2);
        /// <summary>本关放稳过的金球数（无尽计分用）</summary>
        public int GoldPlaced { get { int n = 0; foreach (var p in tower.pieces) if (p && p.mat == Mat.Gold && p.state is PieceState.Placed or PieceState.Frozen) n++; return n; } }
        public System.Action onLevelStarted;
        public System.Action<GameState> onState;

        Transform ruler, slider, targetMark, roomRoot;
        Scenery scenery;
        public Wind wind; public Spells spells;
        readonly Transform[] lamps = new Transform[3];
        GameTuning G => GameTuning.I;

        void Start()
        {
            RoomScan.Ensure();
            if (HandInput.Sim)
            {
                var tpd = head.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
                if (tpd) tpd.enabled = false;
                // 开场在菜单：看封面（往下 14°：台阶、退出、残碑、巨神都在画面里）；Backspace 回到这里。
                // 上下视场 80° 接近头显（默认 60° 时平视看不到下面的按钮）
                head.fieldOfView = 80f;
                head.transform.SetPositionAndRotation(standPoint + Vector3.up * simHeadHeight, Quaternion.LookRotation(new Vector3(0, -0.25f, 1f)));
                simHead = head.transform;
                // 编辑器里模拟一份房间扫描（默认：面前一张真桌子 + 平的天花板），和真机走同一条判断 / 对齐的路（PlayerPrefs sw_sim_room 切换）
                RoomScan.I.Simulate((RoomScan.SimKind)PlayerPrefs.GetInt("sw_sim_room", (int)RoomScan.SimKind.Table));
                DecideRoom(true);
                if (Application.isEditor) BuildEditorRoom();   // 编辑器假房间：只在编辑器里（双保险，绝不进头显）
                SimHands.SetHome(head.transform.position, head.transform.rotation);
                Build();
            }
            else RoomScan.I.StartCoroutine(BootDevice());   // 挂在 RoomScan 上：EnterMenu / Begin 的 StopAllCoroutines 不会打断它
        }

        /// <summary>真机开局：等追踪给出位姿、地面原点设好、房间扫描读稳、头基本不动（最多 8 秒）→ 判断房间 → 搭场景。
        ///   这几秒里什么都不画（透视下就是真实房间），比搭好以后再整体挪位置舒服</summary>
        System.Collections.IEnumerator BootDevice()
        {
            // 12-01 真机：房间扫描第一次读完要约 6.5 秒，原来最多等 5 秒 → 扫描过的房间也来不及用真桌子。
            //   改为等到第一次读取完成（最多 10 秒）；等待期间面前浮一圈慢慢转、明暗呼吸的金色光环（说明在准备，不是卡住）
            float t0 = Time.unscaledTime, still = 0f; var last = head.transform.position; string why = "超时";
            var ring = BootRing();
            while (Time.unscaledTime - t0 < 11f)
            {
                float el = Time.unscaledTime - t0; var p = head.transform.position;
                still = (p - last).magnitude < 0.004f ? still + Time.unscaledDeltaTime : 0f; last = p;
                bool pose = head.transform.localPosition.sqrMagnitude > 1e-4f;
                bool floor = MRRig.FloorSet || el > 3f;
                bool room = RoomScan.I.Settled || (RoomScan.I.Done && el > 6f) || el > 10f;
                if (pose && floor && room && still > 0.3f) { why = "就绪"; break; }
                if (ring) UpdateBootRing(ring, el, 1f);
                yield return null;
            }
            Debug.Log($"[筑天][启动] {why} 用时 {Time.unscaledTime - t0:0.0}s 头={head.transform.position} 地面原点={MRRig.FloorSet} 房间={RoomScan.I.Status}");
            if (ring) RoomScan.I.StartCoroutine(HideBootRing(ring, Time.unscaledTime - t0));
            DecideRoom(false);
            Build();
        }

        // ── 开局等待时的金色光环：眼前 1.2 m、比视线略低，慢慢跟着头（不贴脸、不瞬移），转动 + 明暗呼吸；结束时缩小淡出 ──
        Transform BootRing()
        {
            var A = PropArt.I; if (!A || !A.ring || !head) return null;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "BootRing";
            q.GetComponent<Renderer>().sharedMaterial = A.Glow(A.ring, new Color(1.5f, 1.05f, 0.5f, 1f), 1f);
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.transform.localScale = Vector3.one * 0.001f;
            return q.transform;
        }
        Vector3 BootRingTarget()
        {
            var t = head.transform; var f = Vector3.ProjectOnPlane(t.forward, Vector3.up); if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            return t.position + f.normalized * 1.2f + Vector3.down * 0.12f;
        }
        void UpdateBootRing(Transform r, float el, float vis)
        {
            var want = BootRingTarget();
            r.position = el < 0.05f ? want : Vector3.Lerp(r.position, want, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.5f));
            r.rotation = Quaternion.LookRotation(r.position - head.transform.position, Vector3.up) * Quaternion.Euler(0, 0, el * 40f);
            float grow = Mathf.SmoothStep(0, 1, Mathf.Clamp01(el / 0.6f)), breathe = 1f + 0.06f * Mathf.Sin(el * 2.6f);
            r.localScale = Vector3.one * Mathf.Max(0.001f, 0.16f * grow * breathe * vis);
        }
        System.Collections.IEnumerator HideBootRing(Transform r, float el)
        {
            for (float t = 0; t < 0.45f && r; t += Time.unscaledDeltaTime) { UpdateBootRing(r, el + t, 1f - Mathf.SmoothStep(0, 1, t / 0.45f)); yield return null; }
            if (r) Destroy(r.gameObject);
        }

        /// <summary>
        /// 房间判断（11-28）：
        /// ① 桌子：玩家前方（±70°）、桌边离玩家 1.5 m 内、桌面高 0.5～1.15 m、井口两侧各放得下 0.42 m（火盆 / 标尺）、前后至少 0.45 m 的桌子里最近的一张
        ///    → 用真桌子：桌面高 = 真实高度，井口放在离近边 0.27 m、正对玩家的位置，XR 原点对齐过去（MRRig.AlignTable）；
        ///    没有 → 虚拟祭坛：高度按眼高（站着约 0.82 m），在玩家面前（照旧把玩家对齐到站位）。
        /// ② 天花板：井口和封面破洞正上方都有水平（坡度 &lt; 6°）的天花板、高度合理 → 在真天花板上破顶；
        ///    读不到 / 斜顶 / 太低太高 → 虚拟天顶：眼高 + 0.62 m（设置页手动填过就用手动值），斜顶时压到斜面最低处以下 12 cm
        /// </summary>
        void DecideRoom(bool sim)
        {
            var scan = RoomScan.I; var origin = MRRig.I ? MRRig.I.transform : (head.transform.parent ? head.transform.parent : null);
            var hp = head.transform.position; var fwd = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(head.transform.up, Vector3.up);
            fwd.Normalize();
            float eye = hp.y > 1.0f && hp.y < 2.2f ? hp.y : simHeadHeight;
            RealTable = false; Vector3 realWell = hp + fwd * (wellCenter - standPoint).magnitude, realFwd = fwd;
            float best = float.MaxValue;
            foreach (var t in scan.Tables(origin))
            {
                var toP = hp - t.center; toP.y = 0;
                // 哪根轴是“前后”（朝玩家）
                bool aDepth = Mathf.Abs(Vector3.Dot(toP, t.axisA)) * t.halfB > Mathf.Abs(Vector3.Dot(toP, t.axisB)) * t.halfA;
                var dAx = aDepth ? t.axisA : t.axisB; var wAx = aDepth ? t.axisB : t.axisA;
                float dHalf = aDepth ? t.halfA : t.halfB, wHalf = aDepth ? t.halfB : t.halfA;
                var toward = dAx * Mathf.Sign(Vector3.Dot(toP, dAx)); if (toP.sqrMagnitude < 1e-4f) toward = -fwd;
                float edgeDist = Mathf.Max(0f, Vector3.Dot(toP, toward) - dHalf);
                if (edgeDist > 1.5f || (toP.sqrMagnitude > 0.01f && Vector3.Angle(fwd, -toP) > 70f)) continue;
                if (t.center.y < 0.5f || t.center.y > 1.15f) continue;
                if (wHalf < 0.42f || dHalf * 2f < 0.45f) continue;
                if (edgeDist >= best) continue;
                best = edgeDist; RealTable = true;
                float inset = Mathf.Min(0.27f, dHalf);
                float lat = Mathf.Clamp(Vector3.Dot(hp - t.center, wAx), -(wHalf - 0.42f), wHalf - 0.42f);   // 左右：正对玩家（长桌子时不跑到桌子正中）
                realWell = t.center + toward * (dHalf - inset) + wAx * lat; realWell.y = t.center.y;
                realFwd = -toward;
                tableTop = t.center.y;
                tableSize = new Vector2(2f * Mathf.Min(wHalf - Mathf.Abs(lat), 0.8f), 2f * Mathf.Min(inset, 2f * dHalf - inset, 0.5f));
            }
            if (!RealTable)
            {
                tableTop = Mathf.Clamp(eye - 0.80f, 0.68f, 0.88f);
                tableSize = VirtualAltar.TopSize;
            }
            // 天花板（12-11 用户：破开的天花板要高一点，尽量就在玩家房间的真天花板上）：
            //   只要井口正上方读到了天花板就用真天花板（原来要井口 / 封面破洞 / 前方 1.7 m 三处都读到且都水平，一处没扫全就退成虚拟的）；
            //   井口正上方是斜顶也照样破在真天花板上：洞开在井口正上方那一点的高度（常见阁楼 30° 左右；> 35° 才退成虚拟）。
            //   只读不到 / 太低（离桌面不足 1.05 m）/ 太高（> 3.5 m）才用虚拟天顶；虚拟天顶也比原来高（眼高 + 0.62 → + 0.85，上限 2.6 → 2.9 m）
            var ceils = scan.Ceilings(origin);
            bool any = RoomScan.CeilingAt(ceils, realWell, out float low, out float tilt, out var nrm);
            VirtualCeilingOn = !(any && tilt <= 35f && low >= tableTop + 1.05f && low <= 3.5f);
            if (!VirtualCeilingOn) ceiling = low;
            else
            {
                float c = PlayerPrefs.HasKey("sw_ceiling") ? PlayerPrefs.GetFloat("sw_ceiling") : eye + 0.85f;
                if (any && low >= tableTop + 1.05f) c = Mathf.Min(c, low - 0.12f);
                ceiling = Mathf.Clamp(c, tableTop + 1.05f, 2.9f);
            }
            bool flat = tilt <= 6f;
            // 封面破洞在井口前 1.05 m：斜顶时那一点的真实高度不一样 → 单独取（读不到就和井口上方一样）
            CoverCeiling = ceiling; CeilingTilt = CoverCeilingTilt = Quaternion.identity;
            // 斜顶：洞口整体顺着那一点的坡度倾斜（存成“游戏坐标系”里的旋转：真桌子对齐会转 XR 原点，这里先换算到对齐后的朝向）
            var toGame = MRRig.I && RealTable ? Quaternion.Euler(0, Vector3.SignedAngle(Vector3.ProjectOnPlane(realFwd, Vector3.up), Forward, Vector3.up), 0) : Quaternion.identity;
            if (!VirtualCeilingOn && tilt > 1f) CeilingTilt = Quaternion.FromToRotation(Vector3.down, toGame * nrm);
            if (!VirtualCeilingOn && RoomScan.CeilingAt(ceils, realWell + realFwd * 1.05f, out float hc, out float tc, out var nc) && hc >= tableTop + 1.05f && hc <= 3.5f)
            { CoverCeiling = hc; if (tc > 1f && tc <= 35f) CoverCeilingTilt = Quaternion.FromToRotation(Vector3.down, toGame * nc); }
            RoomNote = $"{(RealTable ? $"真桌子（高 {tableTop:0.00} m，可用 {tableSize.x:0.00}×{tableSize.y:0.00}）" : $"虚拟祭坛（高 {tableTop:0.00} m）")}，{(VirtualCeilingOn ? $"虚拟天顶 {ceiling:0.00} m（{(any ? (flat ? "真天花板高度不合适" : "斜顶 / 只扫到一部分") : "没读到天花板")}）" : $"真天花板 {ceiling:0.00} m")}";
            Debug.Log("[筑天][房间] " + RoomNote + "；扫描：" + scan.Status);
            // 对齐：真桌子 → 把真桌子上的井口点挪到游戏井口；虚拟祭坛 → 照旧把玩家对齐到站位（GameFlow 开局时调 AlignPlayer）
            if (MRRig.I)
            {
                if (RealTable)
                {
                    MRRig.I.AlignTable(realWell, realFwd, wellCenter, Forward, true);
                    MRRig.I.onOriginShift = () => RoomScan.I.StartCoroutine(ReAlignTable());
                }
                else MRRig.I.ClearTableMode();
            }
        }

        /// <summary>系统回中（真桌子模式）：重读扫描 → 找回同一张桌子 → 重新对齐（桌面高度不变，不重搭场景）</summary>
        System.Collections.IEnumerator ReAlignTable()
        {
            RoomScan.I.Reload();
            float t0 = Time.unscaledTime;
            yield return new WaitForSecondsRealtime(0.3f);
            while (!RoomScan.I.Settled && Time.unscaledTime - t0 < 4f) yield return null;
            var origin = MRRig.I.transform; var hp = head.transform.position; Vector3 bestP = default, bestF = default; float bd = float.MaxValue;
            foreach (var t in RoomScan.I.Tables(origin))
            {
                if (Mathf.Abs(t.center.y - tableTop) > 0.05f) continue;   // 同一张桌子：高度一样
                var toP = hp - t.center; toP.y = 0;
                bool aDepth = Mathf.Abs(Vector3.Dot(toP, t.axisA)) * t.halfB > Mathf.Abs(Vector3.Dot(toP, t.axisB)) * t.halfA;
                var dAx = aDepth ? t.axisA : t.axisB; var wAx = aDepth ? t.axisB : t.axisA; float dHalf = aDepth ? t.halfA : t.halfB, wHalf = aDepth ? t.halfB : t.halfA;
                var toward = dAx * Mathf.Sign(Vector3.Dot(toP, dAx)); float d = toP.magnitude;
                if (d >= bd) continue; bd = d;
                float lat = Mathf.Clamp(Vector3.Dot(hp - t.center, wAx), -(wHalf - 0.42f), wHalf - 0.42f);
                bestP = t.center + toward * (dHalf - Mathf.Min(0.27f, dHalf)) + wAx * lat; bestF = -toward;
            }
            if (bd < float.MaxValue) MRRig.I.AlignTable(bestP, bestF, wellCenter, Forward, false);
            else Debug.LogWarning("[筑天][房间] 回中后找不回原来的桌子，保持当前位置");
        }

        /// <summary>把玩家对齐到站位（虚拟祭坛时；真桌子时内容钉在桌上，什么都不做）</summary>
        public void AlignPlayer(float delay = 0f) { if (MRRig.I && !RealTable) MRRig.I.Align(standPoint, wellCenter, delay); }

        void Build()
        {
            BuildRoomColliders();
            var facing = Quaternion.LookRotation(Forward, Vector3.up);   // 11-28：统一用“站位 → 井口”（真桌子时玩家不一定正好站在站位上）
            tower.Build(new Vector3(wellCenter.x, tableTop, wellCenter.z), facing, tableTop, TopTarget());
            PlaceMouth(facing);
            if (PropArt.I) { scenery = gameObject.AddComponent<Scenery>(); scenery.Build(this, facing); gameObject.AddComponent<SkyBreak>().Build(this); }
            wind = gameObject.AddComponent<Wind>(); wind.Build(this);
            spells = gameObject.AddComponent<Spells>(); spells.Build(this, scenery ? scenery.RulerRoot : null);
            if (!scenery || !scenery.slider) BuildRuler(facing);
            tower.noPenalty = p => p && p == Crown;
            tower.onFallen += p => { if (scenery && p && state is GameState.Playing or GameState.Holding) scenery.LoseLifeFrom(p.Center, LivesLeft); else UpdateLamps(); };   // 12-12：烟飞去熄火
            flow = gameObject.AddComponent<GameFlow>(); flow.Build(this, facing);
            TwistArc.Attach(grabber);   // 12-11：拧手腕时石块外围的金色弧线（走满 = 转 90°；12-12 改跟手后不再显示，代码保留）
            Feedback = PlayFeedback.Attach(this);   // 12-12：放得准有奖励、悬停的云托
            grabber.onGrabbed += p => Sfx.Play("pickup", p.Center, 0.7f);
            grabber.onSnapClick += p => Sfx.Play("snap_click", p.Center, 0.6f);
            grabber.onDropped += p => Sfx.Play("release", p.Center, 0.5f);
            spawner.onSpawn += p => Sfx.Play("spawn", p.Center, 0.6f);
            tower.onBurstRise += () => Sfx.Play("burst_rise", tower.Center, 1f);
            EnterMenu();   // BGM 由 GameFlow 按页面切（以前这里无条件放局内曲，把标题曲盖掉了）
            Ready = true;
            if (head) RoomScan.I.StartCoroutine(Prewarm.Run(head));   // 挂在 RoomScan 上：开局 / 回菜单的 StopAllCoroutines 不会打断预热   // 11-28：开局把所有材质 / 粒子 / 字体在相机前各画一帧，免得头显里第一次出现时卡顿（XR/Prewarm.cs）
        }

        public float TopTarget()
        {
            float h = head ? head.transform.position.y : simHeadHeight;
            return Mathf.Clamp(h * G.chestRatio, tableTop + 0.30f, tableTop + 0.60f);
        }

        void PlaceMouth(Quaternion facing)
        {
            if (!spawner.mouth) { spawner.mouth = new GameObject("CloudMouth").transform; spawner.mouth.SetParent(transform, false); }
            var left = facing * Vector3.left; var toPlayer = facing * Vector3.back;
            spawner.mouth.SetPositionAndRotation(new Vector3(wellCenter.x, 0, wellCenter.z) + left * 0.30f + toPlayer * 0.12f + Vector3.up * (TopTarget() + 0.08f), facing);
        }

        public GameFlow flow;

        // ───────── 暂停（11-26 用户：游戏途中要能暂停）：时间冻结（物理 / 风 / 计时 / 出块全停），手里的碎块悬停原地 ─────────
        public bool Paused { get; private set; }
#if UNITY_EDITOR
        public void DebugSetState(GameState s) => SetState(s);
        public void DebugNextTier() { if (Endless) NextTier(); }
        /// <summary>编辑器自检：用当前的塔直接走胜利流程（破顶 → 结算 / 结局），不必真的叠到目标</summary>
        public void DebugWin() { if (state is GameState.Playing or GameState.Holding) StartCoroutine(Win()); }
#endif
        public System.Action<bool> onPause;
        public bool CanPause => state is GameState.Playing or GameState.Holding;
        public void SetPaused(bool on)
        {
            if (on == Paused || (on && !CanPause)) return;
            Paused = on; Time.timeScale = on ? 0f : 1f;
            Sfx.Duck = on ? 0.45f : 1f;   // 暂停时 BGM 压低（听得出时间停了）
            if (on && grabber) grabber.ReleaseAll();
            onPause?.Invoke(on);
        }
        void ClearPause() { if (Paused) { Paused = false; Time.timeScale = 1f; Sfx.Duck = 1f; onPause?.Invoke(false); } }
        // 摘下头显 / 切到系统菜单：自动暂停（回来时停在暂停页，不会一回来塔已经倒了）
        void OnApplicationPause(bool p) { if (p && !Application.isEditor) SetPaused(true); }
        void OnApplicationFocus(bool f) { if (!f && !Application.isEditor) SetPaused(true); }

        /// <summary>回到菜单：停掉出块、清掉塔，塔井里空着（标题页的小螺旋塔由 GameFlow 摆）</summary>
        public void EnterMenu()
        {
            ClearPause();
            StopAllCoroutines();
            spawner.Clear();
            tower.EndBurst(); tower.ResetTower();
            Endless = false; carriedFallen = 0; hold = 0;
            SetState(GameState.Menu);
            UpdateLamps();
        }

        public void StartLevel(int i) { ClearPause(); Endless = false; carriedFallen = 0; Begin(Levels.Get(Mathf.Clamp(i, 0, Levels.All.Count - 1)), Mathf.Clamp(i, 0, Levels.All.Count - 1)); }

        /// <summary>无尽模式：一局到底不重开；塔每长过一道刻度升一层、换石料；掉 3 块结束</summary>
        public void StartEndless()
        {
            ClearPause();
            Endless = true; EndlessStage = 0; EndlessBest = 0; carriedFallen = 0;
            Begin(Levels.EndlessSeg(0), levelIndex);
        }

        void EndlessUpdate()
        {
            EndlessBest = Mathf.Max(EndlessBest, tower.Height);
            if (Progress >= 1f) NextTier();
        }

        void NextTier()
        {
            EndlessStage++;
            Level = Levels.EndlessSeg(EndlessStage);
            spawner.SwitchBag(Level, seed + EndlessStage * 31);
            if (wind) wind.Delay(9f);
            Debug.Log($"[SW] 无尽升层 → 第 {EndlessStage + 1} 层 {Level.zh}  塔高 {tower.Height * 100:0.0}cm  下一道 {EndlessTarget * 100:0}cm");
            onMilestone?.Invoke(EndlessStage);
        }

        /// <summary>设置页调天花板高度（读不到扫描时用）：存下来，下次启动也用</summary>
        public void SetCeiling(float y)
        {
            ceiling = Mathf.Clamp(y, tableTop + 0.9f, 3.5f);
            PlayerPrefs.SetFloat("sw_ceiling", ceiling); PlayerPrefs.Save();
            Debug.Log($"[SW] 天花板高度 {ceiling:F2} m（重开游戏后标尺 / 破顶按新高度）");
        }

        void Begin(LevelDef def, int idx)
        {
            StopAllCoroutines();
            levelIndex = idx;
            Level = def;
            Eased = idx >= 0 && !Endless && LossStreak(idx) >= 3;
            tower.EndBurst();
            tower.topTarget = TopTarget();
            tower.ResetTower();
            Crowning = false; if (Crown && Crown.state is PieceState.Waiting or PieceState.Hover) Destroy(Crown.gameObject); Crown = null;
            spawner.Begin(Level, seed + levelIndex * 101);
            if (spells) spells.ResetLevel();
            hold = 0; SetState(GameState.Playing);
            UpdateLamps();
            onLevelStarted?.Invoke();
        }

        // ── 封顶仪式（12-12 用户同意）：塔长到柱头时不再干等三秒 —— 云口送来一枚金色柱头，玩家亲手把它放到塔顶，
        //    放稳了才开始“稳住三息”倒计时。原来到顶后玩家手上空着、只能看着，像“莫名其妙就过了”；现在过关的最后一步是自己完成的。
        //    · 到顶那一刻：手里的石块（如果有）化成云散掉，云口的石块和预告收回去，金铃 + 云口发金光，送出金柱头（不算用块数）；
        //    · 只能拿金柱头；它掉了（掉块照常扣火）过 1.2 秒再送一枚；塔塌到柱头以下 0.4 秒 → 收回金柱头、恢复正常出块。
        public bool Crowning { get; private set; }
        public PlayFeedback Feedback { get; private set; }
        public Piece Crown { get; private set; }
        float crownBelow, crownLostT; bool crownGuided;
        static Material crownMat;
        public System.Action onCrownSpawned;

        void BeginCrown()
        {
            Crowning = true; crownBelow = 0f; crownLostT = 0f; crownGuided = false;
            if (grabber) grabber.ReleaseAll();
            spawner.ClearWithPuff();
            SpawnCrown();
            Debug.Log("[SW] 到顶：送出金柱头（封顶）");
        }

        void SpawnCrown()
        {
            crownGuided = false;
            Crown = Piece.Create(Shape.Capital, Mat.Brass, spawner.transform);
            Crown.name = "金柱头_封顶";
            if (!crownMat)
            {
                crownMat = new Material(UIKit.Gold) { name = "SW_CrownGold" };
                crownMat.EnableKeyword("_EMISSION"); crownMat.SetColor("_EmissionColor", new Color(0.55f, 0.32f, 0.08f));
                crownMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (Crown.view) Crown.view.sharedMaterial = crownMat;
            spawner.SetCurrent(Crown);
            Sfx.Play("rune_ready", spawner.mouth ? spawner.mouth.position : tower.Center, 0.9f);
            onCrownSpawned?.Invoke();
        }

        System.Collections.IEnumerator GuideCrown(Piece c)
        {
            // 12-13：原来 FreezeTop(3) 把正在下落的金柱头自己也算进“塔顶 3 块”→ 在松手处就地冻住、悬在半空，引导也断了（用户：柱头浮在建筑上面）
            tower.FreezeTop(3, c);
            // 塔上最高的那块（不含金柱头自己）的顶面中心
            Piece topP = null; float ty = -9f;
            foreach (var q in tower.pieces) if (q && q != c && q.state is PieceState.Placed or PieceState.Frozen && q.WorldBounds().max.y > ty) { ty = q.WorldBounds().max.y; topP = q; }
            if (!topP || !c || !c.rb) { crownGuided = false; yield break; }
            var tb = topP.WorldBounds();
            // 朝向：只保留绕竖轴最近的直角（柱头正立）
            var rot = Quaternion.Euler(0, c.transform.eulerAngles.y, 0); rot = tower.Frame * Quaternion.Euler(0, Mathf.Round((Quaternion.Inverse(tower.Frame) * rot).eulerAngles.y / 90f) * 90f, 0);
            var half = rot * (c.def.size * (Grid.U * 0.5f));
            var want = new Vector3(tb.center.x, ty + 0.12f, tb.center.z) - half;
            // 12-13 用户：“封顶的柱头没放在建筑上，浮在上面”——实测离下面那块 9.6 mm：往下探测时柱头自己的碰撞体就在路径上（在塔顶附近松手时），
            //   落点被算高，落定后又立刻冻住 → 悬空。改：探测时关掉柱头自己的碰撞体；飞到位后交给物理落稳、再贴合检查，最后才冻住。
            var own = c.GetComponentsInChildren<Collider>(); foreach (var oc in own) oc.enabled = false;
            Vector3 land;
            if (ShapeQuery.Cast(c, want, rot, Vector3.down, 0.3f, Layers.PieceMask, out float dd)) land = want + Vector3.down * (dd - 0.001f);
            else land = new Vector3(want.x, ty + 0.001f, want.z);
            foreach (var oc in own) if (oc) oc.enabled = true;
            c.rb.isKinematic = true; c.rb.linearVelocity = Vector3.zero; c.rb.angularVelocity = Vector3.zero;
            var p0 = c.transform.position; var r0 = c.transform.rotation;
            Sfx.Play("rune_ready", c.Center, 0.6f, 1.2f);
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.8f)
            {
                if (!c) yield break;
                float e = t * t * (3f - 2f * t);
                var pos = Vector3.Lerp(p0, land, e) + Vector3.up * (0.05f * Mathf.Sin(e * Mathf.PI));
                c.transform.SetPositionAndRotation(pos, Quaternion.Slerp(r0, rot, e)); c.rb.position = pos; c.rb.rotation = c.transform.rotation;
                yield return null;
            }
            if (!c) yield break;
            c.transform.SetPositionAndRotation(land, rot); c.rb.position = land; c.rb.rotation = rot;
            c.rb.isKinematic = false; c.rb.linearVelocity = Vector3.down * 0.05f; c.state = PieceState.Placed;
            // 交给物理真正落稳（最多 0.6 秒），再贴合检查：底下还有缝就直接贴下去，然后才冻住
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                yield return null;
                if (!c || c.state != PieceState.Placed) yield break;
                if (t > 0.15f && c.rb.linearVelocity.sqrMagnitude < 1e-5f) break;
            }
            if (!c || c.state != PieceState.Placed) yield break;
            foreach (var oc in own) if (oc) oc.enabled = false;
            // 从上方 3 cm 起扫（扫描不认起点就贴着的碰撞体：从当前位置扫会穿过正贴着的那块，找到更下面的面）
            if (ShapeQuery.Cast(c, c.transform.position + Vector3.up * 0.03f, c.transform.rotation, Vector3.down, 0.06f, Layers.PieceMask, out float gap) && (gap -= 0.03f) > 0.0015f)
            { var p2 = c.transform.position + Vector3.down * (gap - 0.0005f); c.transform.position = p2; c.rb.position = p2; Debug.Log($"[SW] 金柱头贴合：补落 {gap * 1000f:0.0} mm"); }
            foreach (var oc in own) if (oc) oc.enabled = true;
            tower.FreezeTop(1);
            Sfx.Play("hit_gold", c.Center, 0.7f, 0.9f);
            Debug.Log("[SW] 金柱头落到塔顶");
        }

        void CrownUpdate()
        {
            // 塔塌到柱头以下：收回金柱头，恢复正常
            crownBelow = Progress < 0.97f ? crownBelow + Time.deltaTime : 0f;
            if (crownBelow > 0.4f && (!Crown || Crown.state is PieceState.Waiting or PieceState.Hover or PieceState.Held or PieceState.Fallen or PieceState.Loose))
            {
                Crowning = false;
                if (Crown && Crown.state is PieceState.Waiting or PieceState.Hover) { spawner.PuffAt(Crown.Center); Destroy(Crown.gameObject); }
                if (spawner.current == Crown) spawner.current = null;
                Crown = null; Debug.Log("[SW] 塔塌到柱头以下：收回金柱头"); return;
            }
            // 金柱头掉了：过 1.2 秒再送一枚
            if (!Crown || Crown.state is PieceState.Loose or PieceState.Fallen)
            {
                crownLostT += Time.deltaTime;
                if (crownLostT > 1.2f) { crownLostT = 0f; SpawnCrown(); }
                return;
            }
            // 12-12 扫关发现：宽而重的金柱头放到晃着的塔尖上常常滑落、还把上面一截塔带倒，放在塔侧低处又不算 → 封顶成了整关最难的一步。
            //   改成仪式：在井口上方一松手，先把塔顶 3 块冻住，金柱头沿弧线飘到塔最高点正中、轻轻落下并冻住
            if (!crownGuided && Crown.state == PieceState.Falling && tower.OverWell(Crown.Center)) { crownGuided = true; StartCoroutine(GuideCrown(Crown)); }
            // 放稳在塔顶 → 开始稳住倒计时
            if (Crown.state is PieceState.Placed or PieceState.Frozen && Crown.WorldBounds().max.y >= tower.TopY - 0.01f && Progress >= 1f)
            { hold = 0; belowT = 0; SetState(GameState.Holding); }
        }

        AudioSource holdSnd; float belowT;
        /// <summary>稳住期间塔没在晃（倒计时在走）</summary>
        public bool HoldSteady { get; private set; }
        void SetState(GameState s)
        {
            if (state == s) return;
            var prev = state; state = s;
            // 声音：稳住蓄力（离开稳住就停）、胜负
            if (s == GameState.Holding)
            {
                HoldSteady = true;
                if (grabber) grabber.ReleaseAll();   // 手里的块悬停原地（塔达标了，不能再往上放）
                Sfx.Play2D("rune_ready", 0.7f);     // 达标：一声清亮的金铃
                holdSnd = Sfx.Play("hold_charge", tower.Center, 0.8f);
            }
            else if (prev == GameState.Holding && s != GameState.Burst && holdSnd) holdSnd.Stop();
            if (s == GameState.Won) Sfx.Play2D("level_win", 0.8f);
            if (s == GameState.Lost) Sfx.Play2D("level_lose", 0.8f);
            onState?.Invoke(s);
        }

        float creakCd;
        void Creak()
        {
            // 塔晃得厉害时木石吱呀（预警），4 秒内不重复
            if ((creakCd -= Time.deltaTime) > 0 || state is not (GameState.Playing or GameState.Holding)) return;
            foreach (var p in tower.pieces)
                if (p && p.rb && !p.rb.isKinematic && p.state == PieceState.Placed && p.rb.angularVelocity.magnitude > 0.7f)
                { Sfx.Play("tower_creak", p.Center, 0.55f); creakCd = 4f; return; }
        }

        Transform simHead; GameState guidedState = (GameState)(-1);
        void Update()
        {
            // 编辑器里：状态切换时引导模拟头转过去一次（开局低头看井口、破顶 / 结算抬头看塔、回菜单平视封面）。
            // 11-26 以前是每帧都往回拉，用户右键转头时一直被抢方向（“鼠标难操作”）；现在手动一转头引导就取消
            if (simHead && HandInput.Sim && state != guidedState)
            {
                guidedState = state;
                Vector3? look = state switch
                {
                    GameState.Burst or GameState.Won => new Vector3(0, 0.25f, 1f),
                    GameState.Playing => new Vector3(0, -0.9f, 1f),
                    GameState.Menu => new Vector3(0, -0.25f, 1f),
                    _ => (Vector3?)null
                };
                if (look.HasValue) SimHands.Guide(look.Value, 1.6f);
            }
            UpdateRuler();
            Creak();
            // 11-27 用户：达标后不让继续放；只有塔掉回目标以下才恢复正常；要有 3 秒倒计时。
            //   达标（进度 ≥ 1）→ 立刻进入“稳住”：不能再抓、云口停止出块（等着的那块计时也冻住）、手里的块悬停原地、风平息；
            //   倒计时只在塔不晃时走，晃的时候暂停（不清零）；进度跌回 0.97 以下持续 0.4 秒 → 回到正常（防测高小抖动来回切）。
            if (state == GameState.Playing)
            {
                if (LivesLeft <= 0) { Lose(); return; }
                if (Endless) EndlessUpdate();
                else if (Crowning) CrownUpdate();
                else if (Progress >= 1f) BeginCrown();
                else if (spawner.OutOfPieces && !spawner.current && tower.Settled) Lose();
            }
            else if (state == GameState.Holding)
            {
                if (LivesLeft <= 0) { Lose(); return; }
                belowT = Progress < 0.97f ? belowT + Time.deltaTime : 0f;
                if (belowT > 0.4f) { hold = 0; SetState(GameState.Playing); }
                else
                {
                    HoldSteady = TowerCalm();
                    if (HoldSteady) hold += Time.deltaTime;
                    if (holdSnd) { if (HoldSteady && !holdSnd.isPlaying) holdSnd.UnPause(); else if (!HoldSteady && holdSnd.isPlaying) holdSnd.Pause(); }
                    if (hold >= G.holdSeconds) StartCoroutine(Win());
                }
            }
            if (grabber) { grabber.locked = state != GameState.Playing; grabber.onlyPiece = Crowning && state == GameState.Playing ? Crown : null; }
            if (spawner) spawner.paused = state == GameState.Holding || Crowning;
        }

        bool TowerCalm()
        {
            foreach (var p in tower.pieces)
            {
                if (!p || p.state == PieceState.Frozen) continue;
                if (p.state is PieceState.Falling or PieceState.Loose) return false;
                if (p.rb && p.rb.linearVelocity.magnitude > G.holdMaxSpeed) return false;
            }
            return true;
        }

        /// <summary>12-11 三颗星（PICO 反馈“偏简单”：给会玩的人留东西追，但不挡人过关）：① 登顶 ② 一块没掉 ③ 用块不超过 Par</summary>
        public int LastStars { get; private set; }
        public int LastUsed { get; private set; }
        public static int BestStars(int lv) => PlayerPrefs.GetInt("sw_stars_" + lv, 0);

        System.Collections.IEnumerator Win()
        {
            SetState(GameState.Burst);
            LastUsed = spawner.spawned - (spawner.current && spawner.current.state is PieceState.Waiting ? 1 : 0);
            LastStars = 1 + (tower.fallenCount == 0 ? 1 : 0) + (Level != null && LastUsed <= Level.Par ? 1 : 0);
            if (!Endless && levelIndex >= 0 && LastStars > BestStars(levelIndex)) { PlayerPrefs.SetInt("sw_stars_" + levelIndex, LastStars); PlayerPrefs.Save(); }
            spawner.Clear();
            yield return tower.Burst(ceiling);
            if (!Endless && levelIndex >= 0) { PlayerPrefs.DeleteKey("sw_loss_" + levelIndex); PlayerPrefs.Save(); }
            SetState(GameState.Won);
        }

        void Lose()
        {
            spawner.Clear();
            if (!Endless && levelIndex >= 0) { PlayerPrefs.SetInt("sw_loss_" + levelIndex, LossStreak(levelIndex) + 1); PlayerPrefs.Save(); }
            SetState(GameState.Lost);
        }

        // ── 占位房间（只在编辑器里）和桌面 / 地面碰撞体（真机也要：掉下去的块要砸在上面）──
        void BuildRoomColliders()
        {
            var t = new GameObject("TableCollider"); t.layer = Layers.Table; t.transform.SetParent(transform, false);
            var bc = t.AddComponent<BoxCollider>();
            bc.center = new Vector3(wellCenter.x, tableTop - 0.02f, wellCenter.z); bc.size = new Vector3(tableSize.x, 0.04f, tableSize.y);
            // 11-28：虚拟祭坛的坛身也要挡住从侧面掉下去的石块（否则穿坛而过）。中间给井身留 40 cm 方孔（塔会往井里沉），四块拼
            if (!RealTable)
            {
                float hx = VirtualAltar.TopSize.x / 2 - 0.04f, hz = VirtualAltar.TopSize.y / 2 - 0.04f, h = 0.2f, y0 = 0.02f, y1 = tableTop - 0.04f;
                foreach (var (cx, cz, sx, sz) in new[] { (-(hx + h) / 2, 0f, hx - h, hz * 2), ((hx + h) / 2, 0f, hx - h, hz * 2), (0f, -(hz + h) / 2, h * 2, hz - h), (0f, (hz + h) / 2, h * 2, hz - h) })
                {
                    var bgo = new GameObject("AltarBody"); bgo.layer = Layers.Table; bgo.transform.SetParent(transform, false);
                    var bb = bgo.AddComponent<BoxCollider>(); bb.center = new Vector3(wellCenter.x + cx, (y0 + y1) / 2, wellCenter.z + cz); bb.size = new Vector3(sx, y1 - y0, sz);
                }
            }
            var f = new GameObject("FloorCollider"); f.layer = Layers.Table; f.transform.SetParent(transform, false);
            var fc = f.AddComponent<BoxCollider>(); fc.center = new Vector3(0, -0.05f, 0); fc.size = new Vector3(8, 0.1f, 8);
        }

        /// <summary>
        /// 编辑器假房间（只在编辑器里）：按模拟的房间扫描画出“真实房间”——地板、四面墙、扫描到的天花板（平的 / 斜的）、扫描到的桌子。
        /// 当透视背景先画、不写深度，虚拟物体全画在它上面（和头显里透视画面的叠法一样）。没扫到桌子就不画桌子（游戏会立虚拟祭坛），
        /// 没扫到天花板就不画天花板（游戏会挂虚拟天顶）。11-28 以前固定画一张木桌 + 平顶，和头显里的真实情况可能对不上。
        /// </summary>
        void BuildEditorRoom()
        {
            roomRoot = new GameObject("EditorRoom (only in editor)").transform;
            roomRoot.SetParent(transform, false);
            var wall = new Color(0.86f, 0.85f, 0.82f); var wood = new Color(0.62f, 0.47f, 0.33f);
            void Box(string n, Vector3 c, Vector3 s, Color col, Quaternion r = default)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(roomRoot, false); g.transform.SetPositionAndRotation(c, r == default ? Quaternion.identity : r); g.transform.localScale = s;
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", 0.1f);
                m.SetFloat("_ZWrite", 0); m.renderQueue = n.StartsWith("Table") ? 1001 : 1000;   // 透视背景：先画、不写深度；桌面最后画（盖住桌腿和地板）
                g.GetComponent<Renderer>().sharedMaterial = m;
                g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // 真实房间不会给虚拟物体投影
            }
            var c0 = new Vector3(wellCenter.x, 0, wellCenter.z) + Forward * 0.5f;
            Box("Floor", c0 + Vector3.down * 0.01f, new Vector3(5, 0.02f, 5), new Color(0.55f, 0.50f, 0.45f));
            float wh = 2.7f;
            Box("WallBack", c0 + Vector3.up * wh / 2 + Vector3.forward * 2.5f, new Vector3(5, wh, 0.02f), wall);
            Box("WallLeft", c0 + Vector3.up * wh / 2 + Vector3.left * 2.5f, new Vector3(0.02f, wh, 5), wall * 0.95f);
            Box("WallRight", c0 + Vector3.up * wh / 2 + Vector3.right * 2.5f, new Vector3(0.02f, wh, 5), wall * 0.95f);
            var origin = MRRig.I ? MRRig.I.transform : null;
            foreach (var pl in RoomScan.I.Ceilings(origin))
                Box("Ceiling", pl.center - pl.normal * 0.01f, new Vector3(Mathf.Min(pl.halfV * 2, 6f), Mathf.Min(pl.halfU * 2, 6f), 0.02f), wall, Quaternion.LookRotation(pl.normal, pl.u));   // 局部 y = u、局部 x = v
            foreach (var t in RoomScan.I.Tables(origin))
            {
                var r = Quaternion.LookRotation(t.axisB, Vector3.up);
                var top = t.center;
                Box("Table", top + Vector3.down * 0.015f, new Vector3(t.halfA * 2, 0.03f, t.halfB * 2), wood, r);   // 局部 z = axisB、局部 x = axisA
                foreach (var (lx, lz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                {
                    var lp = top + t.axisA * lx * (t.halfA - 0.05f) + t.axisB * lz * (t.halfB - 0.05f); lp.y = (top.y - 0.03f) / 2;
                    Box("Leg", lp, new Vector3(0.05f, top.y - 0.03f, 0.05f), wood * 0.8f, r);
                }
            }
        }

        void BuildRuler(Quaternion facing)
        {
            var root = new GameObject("Ruler").transform; root.SetParent(transform, false);
            var right = facing * Vector3.right; var toPlayer = facing * Vector3.back;
            root.position = new Vector3(wellCenter.x, tableTop, wellCenter.z) + right * 0.30f + toPlayer * 0.04f;
            var brass = new Material(Shader.Find("Universal Render Pipeline/Lit")); brass.SetColor("_BaseColor", PieceMats.Defs[Mat.Brass].color); brass.SetFloat("_Metallic", 0.8f); brass.SetFloat("_Smoothness", 0.5f);
            GameObject Prim(PrimitiveType t, string n, Vector3 lp, Vector3 s, Material m)
            {
                var g = GameObject.CreatePrimitive(t); g.name = n; Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, false); g.transform.localPosition = lp; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = m; return g;
            }
            float len = ceiling - tableTop;
            ruler = Prim(PrimitiveType.Cylinder, "Rod", new Vector3(0, len / 2, 0), new Vector3(0.008f, len / 2, 0.008f), brass).transform;
            slider = Prim(PrimitiveType.Cube, "Slider", Vector3.zero, new Vector3(0.03f, 0.012f, 0.03f), brass).transform;
            targetMark = Prim(PrimitiveType.Cube, "Target", new Vector3(0, len - 0.01f, 0), new Vector3(0.05f, 0.006f, 0.05f), brass).transform;
            var stone = PieceMats.Look(Mat.Stone);
            Prim(PrimitiveType.Cylinder, "Pillar", new Vector3(0.07f, 0.09f, 0), new Vector3(0.05f, 0.09f, 0.05f), stone);
            for (int i = 0; i < 3; i++)
            {
                var lm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                lamps[i] = Prim(PrimitiveType.Sphere, "Lamp" + i, new Vector3(0.07f, 0.20f + i * 0.0f, -0.03f + i * 0.03f), Vector3.one * 0.016f, lm).transform;
            }
        }

        void UpdateRuler()
        {
            if (scenery && scenery.slider)
            {
                float y0 = 4 * Grid.U, l = ceiling - tableTop - y0, kk = Mathf.Clamp01(Progress);
                var sp = scenery.slider.localPosition;
                scenery.slider.localPosition = new Vector3(0, Mathf.Lerp(sp.y, y0 + l * kk, 1f - Mathf.Exp(-Time.deltaTime / 0.15f)), 0);
                return;
            }
            if (!slider) return;
            float len = ceiling - tableTop;
            float k = Mathf.Clamp01(Progress);
            slider.localPosition = new Vector3(0, Mathf.Lerp(slider.localPosition.y, len * k, 1f - Mathf.Exp(-Time.deltaTime / 0.15f)), 0);
        }

        void UpdateLamps()
        {
            if (scenery) scenery.SetLives(LivesLeft);
            for (int i = 0; i < 3; i++)
            {
                if (!lamps[i]) continue;
                bool on = i < LivesLeft;
                var m = lamps[i].GetComponent<Renderer>().sharedMaterial;
                m.SetColor("_BaseColor", on ? new Color(1f, 0.78f, 0.35f) : new Color(0.2f, 0.18f, 0.16f));
                if (on) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.6f, 0.2f) * 1.5f); }
                else m.SetColor("_EmissionColor", Color.black);
            }
        }

        void OnGUI()
        {
            if (!Application.isEditor) return;
            var lv = Level;
            GUI.Label(new Rect(12, 10, 900, 22), $"第 {levelIndex + 1} 关 {lv?.zh}  状态 {state}  进度 {Progress * 100:0}%  稳住 {hold:0.0}s  命 {LivesLeft}  已出 {spawner.spawned} 块  塔高 {tower.Height * 100:0.0}cm / {TargetHeight * 100:0}cm{(Eased ? "（放宽）" : "")}  下沉 {tower.sunk * 100:0.0}cm");
            if (spawner.current) GUI.Label(new Rect(12, 30, 600, 22), $"当前块 {spawner.current.def.zh}·{PieceMats.Defs[spawner.current.mat].zh}  {spawner.current.state}  剩 {spawner.current.timer:0.0}s");
            GUI.Label(new Rect(12, 50, 900, 22), "鼠标=手  左键=捏  Q/E R/F Z/C=转手  滚轮=远近  Tab=换手  右键拖=转头  B=重开  N=下一关  J=看结局");
        }

        void LateUpdate()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            // 11-27：Mac 上 F5～F9 默认是系统键（F8 = 播放音乐），按了游戏收不到 → 换成字母：B 重开本关、N 下一关（J 直达结局在 SimHands）
            if (kb.bKey.wasPressedThisFrame) StartLevel(levelIndex);
            if (kb.nKey.wasPressedThisFrame) StartLevel(levelIndex + 1);
        }
    }
}
