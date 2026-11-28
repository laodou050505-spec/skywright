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
            if (HandInput.Sim)
            {
                var tpd = head.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
                if (tpd) tpd.enabled = false;
                // 开场在菜单：看封面（往下 14°：台阶、退出、残碑、巨神都在画面里）；Backspace 回到这里。
                // 上下视场 80° 接近头显（默认 60° 时平视看不到下面的按钮）
                head.fieldOfView = 80f;
                head.transform.SetPositionAndRotation(standPoint + Vector3.up * simHeadHeight, Quaternion.LookRotation(new Vector3(0, -0.25f, 1f)));
                simHead = head.transform;
                SimHands.SetHome(head.transform.position, head.transform.rotation);
                BuildEditorRoom();
            }
            if (PlayerPrefs.HasKey("sw_ceiling")) ceiling = PlayerPrefs.GetFloat("sw_ceiling");
            BuildRoomColliders();
            var toWell = wellCenter - head.transform.position; toWell.y = 0;
            var facing = Quaternion.LookRotation(toWell.sqrMagnitude > 1e-4f ? toWell.normalized : Vector3.forward, Vector3.up);
            tower.Build(new Vector3(wellCenter.x, tableTop, wellCenter.z), facing, tableTop, TopTarget());
            PlaceMouth(facing);
            if (PropArt.I) { scenery = gameObject.AddComponent<Scenery>(); scenery.Build(this, facing); gameObject.AddComponent<SkyBreak>().Build(this); }
            wind = gameObject.AddComponent<Wind>(); wind.Build(this);
            spells = gameObject.AddComponent<Spells>(); spells.Build(this, scenery ? scenery.RulerRoot : null);
            if (!scenery || !scenery.slider) BuildRuler(facing);
            tower.onFallen += _ => UpdateLamps();
            flow = gameObject.AddComponent<GameFlow>(); flow.Build(this, facing);
            grabber.onGrabbed += p => Sfx.Play("pickup", p.Center, 0.7f);
            grabber.onSnapClick += p => Sfx.Play("snap_click", p.Center, 0.6f);
            grabber.onDropped += p => Sfx.Play("release", p.Center, 0.5f);
            spawner.onSpawn += p => Sfx.Play("spawn", p.Center, 0.6f);
            tower.onBurstRise += () => Sfx.Play("burst_rise", tower.Center, 1f);
            EnterMenu();   // BGM 由 GameFlow 按页面切（以前这里无条件放局内曲，把标题曲盖掉了）
            Ready = true;
            if (head) StartCoroutine(Prewarm.Run(head));   // 11-28：开局把所有材质 / 粒子 / 字体在相机前各画一帧，免得头显里第一次出现时卡顿（XR/Prewarm.cs）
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
            spawner.Begin(Level, seed + levelIndex * 101);
            if (spells) spells.ResetLevel();
            hold = 0; SetState(GameState.Playing);
            UpdateLamps();
            onLevelStarted?.Invoke();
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
                else if (Progress >= 1f) { hold = 0; belowT = 0; SetState(GameState.Holding); }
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
            if (grabber) grabber.locked = state != GameState.Playing;
            if (spawner) spawner.paused = state == GameState.Holding;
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

        System.Collections.IEnumerator Win()
        {
            SetState(GameState.Burst);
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
            var f = new GameObject("FloorCollider"); f.layer = Layers.Table; f.transform.SetParent(transform, false);
            var fc = f.AddComponent<BoxCollider>(); fc.center = new Vector3(0, -0.05f, 0); fc.size = new Vector3(8, 0.1f, 8);
        }

        void BuildEditorRoom()
        {
            roomRoot = new GameObject("EditorRoom (only in editor)").transform;
            roomRoot.SetParent(transform, false);
            var wall = new Color(0.86f, 0.85f, 0.82f); var wood = new Color(0.62f, 0.47f, 0.33f);
            void Box(string n, Vector3 c, Vector3 s, Color col)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(roomRoot, false); g.transform.localPosition = c; g.transform.localScale = s;
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", 0.1f);
                if (PropArt.I)
                {   // 模拟头显的透视画面：房间当背景先画、不写深度，虚拟物体（含只写深度的桌面遮挡体）全画在它上面
                    m.SetFloat("_ZWrite", 0); m.renderQueue = n.StartsWith("Table") ? 1001 : 1000;   // 桌面最后画（盖住桌腿和地板）
                }
                g.GetComponent<Renderer>().sharedMaterial = m;
                g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // 真实房间不会给虚拟物体投影
            }
            Box("Floor", new Vector3(0, -0.01f, 0.5f), new Vector3(5, 0.02f, 5), new Color(0.55f, 0.50f, 0.45f));
            Box("Ceiling", new Vector3(0, ceiling + 0.01f, 0.5f), new Vector3(5, 0.02f, 5), wall);
            Box("WallBack", new Vector3(0, ceiling / 2, 2.5f), new Vector3(5, ceiling, 0.02f), wall);
            Box("WallLeft", new Vector3(-2.5f, ceiling / 2, 0.5f), new Vector3(0.02f, ceiling, 5), wall * 0.95f);
            Box("WallRight", new Vector3(2.5f, ceiling / 2, 0.5f), new Vector3(0.02f, ceiling, 5), wall * 0.95f);
            // 桌面中间留出井口（四块拼）
            float r = G.wellRadius + 0.02f, hx = tableSize.x / 2, hz = tableSize.y / 2, y = tableTop - 0.015f;
            if (PropArt.I)
            {
                Box("Table", new Vector3(wellCenter.x, y, wellCenter.z), new Vector3(tableSize.x, 0.03f, tableSize.y), wood);
                foreach (var (lx, lz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                    Box("Leg", new Vector3(wellCenter.x + lx * (hx - 0.05f), (tableTop - 0.03f) / 2, wellCenter.z + lz * (hz - 0.05f)), new Vector3(0.05f, tableTop - 0.03f, 0.05f), wood * 0.8f);
                return;   // 井口由 Scenery 做
            }
            Box("TableL", new Vector3(wellCenter.x - (hx + r) / 2, y, wellCenter.z), new Vector3(hx - r, 0.03f, tableSize.y), wood);
            Box("TableR", new Vector3(wellCenter.x + (hx + r) / 2, y, wellCenter.z), new Vector3(hx - r, 0.03f, tableSize.y), wood);
            Box("TableF", new Vector3(wellCenter.x, y, wellCenter.z - (hz + r) / 2), new Vector3(2 * r, 0.03f, hz - r), wood);
            Box("TableB", new Vector3(wellCenter.x, y, wellCenter.z + (hz + r) / 2), new Vector3(2 * r, 0.03f, hz - r), wood);
            foreach (var (lx, lz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                Box("Leg", new Vector3(wellCenter.x + lx * (hx - 0.05f), (tableTop - 0.03f) / 2, wellCenter.z + lz * (hz - 0.05f)), new Vector3(0.05f, tableTop - 0.03f, 0.05f), wood * 0.8f);
            if (PropArt.I) return;   // 有美术资源时井口由 Scenery 做
            // 井口（白模）：石圈 + 井壁
            var ring = new MeshKit();
            for (int i = 0; i < 48; i++)
            {
                float a0 = Mathf.PI * 2 * i / 48, a1 = Mathf.PI * 2 * (i + 1) / 48;
                Vector3 D(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
                float ri = G.wellRadius, ro = G.wellRadius + 0.045f, h = Tower.RimHeight;
                ring.Quad(D(a0) * ri + Vector3.up * h, D(a1) * ri + Vector3.up * h, D(a1) * ro + Vector3.up * h, D(a0) * ro + Vector3.up * h, Vector3.up);
                ring.Quad(D(a0) * ro, D(a1) * ro, D(a1) * ro + Vector3.up * h, D(a0) * ro + Vector3.up * h, D((a0 + a1) / 2));
                ring.Quad(D(a0) * ri + Vector3.down * 2.5f, D(a1) * ri + Vector3.down * 2.5f, D(a1) * ri + Vector3.up * h, D(a0) * ri + Vector3.up * h, -D((a0 + a1) / 2));
            }
            var rg = new GameObject("WellRing"); rg.transform.SetParent(roomRoot, false); rg.transform.position = new Vector3(wellCenter.x, tableTop, wellCenter.z);
            rg.AddComponent<MeshFilter>().sharedMesh = ring.ToMesh("SW_WellRing");
            var rm = new Material(Shader.Find("Universal Render Pipeline/Lit")); rm.SetColor("_BaseColor", new Color(0.78f, 0.74f, 0.66f));
            rg.AddComponent<MeshRenderer>().sharedMaterial = rm;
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
