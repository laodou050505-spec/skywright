// 游戏流程与界面页面（全部是场景里的实物，古希腊神话风格）：
//   站立提醒（地上一对铜脚印 + 大理石牌“请站着玩”）→ 标题（井口上方大理石横楣嵌金箔字标 + 铜牌署名 + 一座小螺旋塔立在井口）
//   → 选关（井口上一根 12 层的小柱，一层一关，罗马数字刻在鼓石上）→ 局内（火盆旁一块“离开”石板）
//   → 结算（胜：铜牌 + 月桂花环；负：大理石牌“塔倒了”）→ 下一关 / 重来 / 返回。
//   设置：音乐、音效、天花板高度（读不到扫描时用）。无尽模式：第 12 关通关后开启，每顶破一次天换一层天，计分，前 5 名刻在英灵碑上。
// 出现 / 消失都有过程：石牌从下往上升起、淡入（0.5 秒），不凭空弹出。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    [DefaultExecutionOrder(50)]
    public partial class GameFlow : MonoBehaviour
    {
        public SkyGame game;
        enum Page { None, Stand, Title, Select, Settings, Result, Endless, Pause }
        Page page = Page.None;
        Transform root, pageRoot, hud, titleTower, footprints;
        Vector3 W; Quaternion F; Vector3 fwd, right;
        UIPointer pointer;
        CoverStage cover;      // 封面背景：擎天巨神 + 天花板破洞（菜单页一直在，开局沉下去）
        GameSceneToggle scene; // 游戏场景（井口、火盆、标尺、云口、天花板云气）：只在局内出现，和封面错开
        float resultTimer = -1, lostHands, sitWarn;
        LocText handHint; Transform handHintT, sitHintT; float handHintK, sitHintK;
        public static int Cleared { get => PlayerPrefs.GetInt("sw_cleared", 0); set { PlayerPrefs.SetInt("sw_cleared", Mathf.Max(Cleared, value)); PlayerPrefs.Save(); } }
        public bool InEndless { get; private set; }
        public int endlessStage, endlessScore, endlessFallen;
        LocText scoreText, bestText, usedText;
        readonly Transform[] hudSuns = new Transform[3]; readonly int[] hudSunState = { -1, -1, -1 }; readonly float[] hudSunPop = new float[3];
        int hudUsed = -1, hudPar = -1;
        /// <summary>12-12 局内三颗太阳：0 = 还能拿（白大理石）、1 = 已经拿到（金）、2 = 这局拿不到了（暗）。状态变了就弹一下 + 一声</summary>
        void StarSteleUpdate()
        {
            if (InEndless || !hudSuns[0] || !hud.gameObject.activeInHierarchy || game.Level == null) return;
            bool won = game.state is GameState.Holding or GameState.Burst or GameState.Won;   // 金柱头放稳才算登顶（封顶中途掉了会取消）
            int used = game.spawner.spawned - (game.spawner.current && game.spawner.current.state is PieceState.Waiting ? 1 : 0), par = game.Level.Par;
            int[] want = { won ? 1 : 0, game.tower.fallenCount > 0 ? 2 : won ? 1 : 0, used > par ? 2 : won ? 1 : 0 };
            int[] semi = { 0, 4, 7 };
            for (int k = 0; k < 3; k++)
            {
                if (hudSunState[k] != want[k])
                {
                    bool first = hudSunState[k] < 0; hudSunState[k] = want[k];
                    hudSuns[k].GetComponent<Renderer>().sharedMaterial = want[k] == 1 ? UIKit.Gold : want[k] == 2 ? UIKit.MarbleDim : UIKit.Marble;
                    if (!first) { hudSunPop[k] = 1f; if (want[k] == 1) Sfx.Play("hit_gold", hudSuns[k].position, 0.4f, 0.8f * Mathf.Pow(2f, semi[k] / 12f)); else if (want[k] == 2) Sfx.Play("release", hudSuns[k].position, 0.35f, 0.6f); }
                }
                hudSunPop[k] = Mathf.MoveTowards(hudSunPop[k], 0f, Time.deltaTime / 0.35f);
                float pk = hudSunPop[k] > 0 ? Mathf.Sin((1f - hudSunPop[k]) * Mathf.PI) : 0f;
                hudSuns[k].localScale = Vector3.one * (want[k] == 2 ? 0.85f - 0.2f * pk : 1f + 0.35f * pk);
            }
            if (usedText && (used != hudUsed || par != hudPar)) { hudUsed = used; hudPar = par; usedText.Set("用块 {0} / {1}", used, par); usedText.color = used > par ? UIKit.InkAccent : UIKit.Ink; usedText.Apply(); }
        }
        CoverStone pauseStone; Tutorial tutorial; IntroHints intro;
        public bool TutorialRunning => tutorial && tutorial.Running;
        Vector3 pauseHome; float pauseShow;

        public void Build(SkyGame g, Quaternion facing)
        {
            game = g; F = facing; fwd = facing * Vector3.forward; right = facing * Vector3.right;
            W = new Vector3(g.wellCenter.x, g.tableTop, g.wellCenter.z);
            root = new GameObject("UI").transform; root.SetParent(transform, false);
            pointer = gameObject.AddComponent<UIPointer>(); pointer.input = g.input; pointer.grabber = g.grabber;
            g.onState += OnState;
            g.onLevelStarted += OnLevelStarted;
            g.onMilestone += OnMilestone;
            g.onPause += OnPause;
            BuildHud();
            { var ip = P(-0.04f, 0.58f, 0.22f); intro = IntroHints.Build(g, this, root, ip, FaceYaw(ip, 0f, -12f)); }   // 新东西第一次出现的提示（和教学碑同一位置）
            cover = CoverStage.Build(root, g, facing);
            scene = GameSceneToggle.Build(g); scene.Snap(false);
            g.AlignPlayer(0.8f);   // 真机开局：等追踪原点稳定后把玩家对齐到站位、面朝井口（之后系统回中也会自动重新对齐）   // 开场在菜单：场景先收着
            if (!PlayerPrefs.HasKey("sw_stood_session")) Show(Page.Stand); else Show(Page.Title);
        }

        // ───────── 页面切换（旧页沉下去淡出，新页升起淡入）─────────
        void Show(Page p)
        {
            if (pageRoot) StartCoroutine(Sink(pageRoot));
            page = p; pageRoot = new GameObject("Page_" + p).transform; pageRoot.SetParent(root, false);
            switch (p)
            {
                case Page.Stand: BuildStand(); break;
                case Page.Title: BuildTitle(); break;
                case Page.Select: BuildSelect(); break;
                case Page.Settings: BuildSettings(); break;
            }
            if (titleTower) titleTower.gameObject.SetActive(p is Page.Stand or Page.Settings);   // 标题页有封面（台阶在井口上方），选关页两列石板在小塔的位置
            bool menu = p is Page.Stand or Page.Title or Page.Select or Page.Settings;
            if (menu && scene && scene.Shown) { scene.SetShown(false); if (cover) cover.SetShown(true, 0.75f); }   // 先收场景、再升巨神：不同时出现
            else if (cover) cover.SetShown(menu);
            StartCoroutine(Rise(pageRoot));
        }

        IEnumerator Rise(Transform t)
        {
            var end = t.localPosition; float k = 0;
            while (t && k < 1) { k = Mathf.MoveTowards(k, 1, Time.unscaledDeltaTime / 0.5f); t.localPosition = end + Vector3.down * 0.06f * (1 - Mathf.SmoothStep(0, 1, k)); t.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, k); yield return null; }
        }
        IEnumerator Sink(Transform t)
        {
            foreach (var tb in t.GetComponentsInChildren<Tablet>()) tb.enabled = false;
            Tablet.All.RemoveAll(x => x && x.transform.IsChildOf(t));
            var s = t.localPosition; float k = 0;
            while (t && k < 1) { k = Mathf.MoveTowards(k, 1, Time.unscaledDeltaTime / 0.4f); t.localPosition = s + Vector3.down * 0.08f * k; t.localScale = Vector3.one * (1 - 0.6f * k); yield return null; }
            if (t) Destroy(t.gameObject);
        }

        // 以井口为原点：右、上、前（远离玩家）。界面整体在桌面以上 0.3～0.9 m，正好在站着时的视线高度，不用低头
        Vector3 P(float r, float up, float f) => W + right * r + Vector3.up * up + fwd * f;
        Quaternion Face(Vector3 pos) { var to = pos - game.head.transform.position; to.y = 0; return Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? to.normalized : fwd, Vector3.up); }
        Transform Anchor(string n, Vector3 pos) { var t = new GameObject(n).transform; t.SetParent(pageRoot, false); t.position = pos; t.rotation = Face(pos); return t; }

        Transform Slab(Transform parent, Vector3 lp, Vector2 size, Material m = null)
        {
            var s = UIKit.Box(parent, "slab", lp + new Vector3(0, 0, 0.008f), new Vector3(size.x, size.y, 0.016f), m ? m : UIKit.Marble).transform;
            // 上下两道金线 + 回纹饰带感（细金条）
            UIKit.Box(parent, "gold_t", lp + new Vector3(0, size.y / 2 - 0.008f, -0.0005f), new Vector3(size.x - 0.016f, 0.003f, 0.002f), UIKit.Gold);
            UIKit.Box(parent, "gold_b", lp + new Vector3(0, -size.y / 2 + 0.008f, -0.0005f), new Vector3(size.x - 0.016f, 0.003f, 0.002f), UIKit.Gold);
            return s;
        }

        // ───────── 站立提醒 ─────────
        void BuildStand()
        {
            var ui = UIArt.I;
            // 地上一对铜脚印（玩家站的位置）
            if (!footprints && ui && ui.footprint)
            {
                footprints = new GameObject("Footprints").transform; footprints.SetParent(root, false);
                footprints.position = new Vector3(game.standPoint.x, 0.003f, game.standPoint.z); footprints.rotation = F;
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetTexture("_BaseMap", ui.footprint); m.SetColor("_BaseColor", new Color(0.72f, 0.5f, 0.28f));
                m.SetFloat("_Metallic", 0.9f); m.SetFloat("_Smoothness", 0.55f); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON");
                foreach (var s in new[] { -1, 1 })
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(footprints, false);
                    q.transform.localPosition = new Vector3(s * 0.11f, 0, 0); q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(s * 0.2f, 0.2f, 1);
                    q.GetComponent<Renderer>().sharedMaterial = m;
                }
            }
            if (footprints) footprints.gameObject.SetActive(true);
            // 11-26 晚：和封面同一套石件（原来是木板 + 平面字）：“请站着玩”刻字残碑 + 空白名牌刻提示 + “站好了”台阶
            var tp = P(-0.07f, 0.52f, 0.08f);
            StoneUI.Stone(pageRoot, "TitleStand", "ui_title_stand", tp, FaceYaw(tp, 5f, -5f));
            var npos = P(-0.03f, 0.405f, 0.05f);
            var plate = StoneUI.Stone(pageRoot, "StandPlate", "ui_plate", npos, FaceYaw(npos, 3f, -8f));
            if (plate) UIKit.Carved(plate.transform, "面前留出一臂宽的空地", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.035f, 0.0006f), 0.019f, 0.27f);
            var rp = P(0.11f, 0.295f, -0.01f);
            StoneUI.Button(pageRoot, "Ready", "ui_ready", rp, FaceYaw(rp, -4f, 0f), () =>
            {
                PlayerPrefs.SetInt("sw_stood_session", 1);
                game.AlignPlayer();   // 真机：玩家站好后把游戏对齐到他面前（编辑器里不做）
                if (footprints) StartCoroutine(FadeOut(footprints));
                Show(Page.Title);
            });
        }

        IEnumerator FadeOut(Transform t)
        {
            float k = 0; var s = t.localScale;
            while (t && k < 1) { k += Time.deltaTime / 0.6f; t.localScale = new Vector3(s.x, s.y, s.z) * (1 - k); yield return null; }
            if (t) t.gameObject.SetActive(false); if (t) t.localScale = s;
        }

        // ───────── 标题 ─────────
        void BuildTitle()
        {
            var ui = UIUI();
            // 新封面（11-25 擎天巨神）：标题残碑 + 三级台阶（启程 / 无尽 / 设置）+ 退出碎石；语言挪到设置页
            CoverStage.BuildTitle(pageRoot, game, F, Cleared < Levels.All.Count,
                () => Show(Page.Select), StartEndless, () => Show(Page.Settings), QuitGame);
            // 署名：TRIPO 标志 + “Tripo XR 出品 / Tripo XR Developers”刻在标题残碑上（11-26 用户：标题左边空着，把标志和标题排在一起）
            Sfx.Music("music_title", 0.75f);
        }

        static UIArt UIUI() => UIArt.I;

        void QuitGame()
        {
            Debug.Log("[SW] 退出游戏");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // 标题的小螺旋塔：碎块美术摆成一圈圈往上转的小塔，立在井口石台上（不参与物理）
        void BuildTitleTower()
        {
            if (titleTower) return;
            var art = PieceArt.I; if (!art) return;
            titleTower = new GameObject("TitleTower").transform; titleTower.SetParent(root, false);
            titleTower.position = new Vector3(W.x, game.tableTop + Tower.RimHeight + 0.005f, W.z); titleTower.rotation = F;
            Shape[] seq = { Shape.Slab, Shape.LCorner, Shape.Stair, Shape.Capital, Shape.Corbel, Shape.Dome, Shape.Orb };   // 7 件、约 20 cm 高：不挡住上方的牌子
            float y = 0;
            for (int i = 0; i < seq.Length; i++)
            {
                var s = seq[i]; var d = PieceShapes.Get(s); var sz = d.size * Grid.U;
                var g = new GameObject(s.ToString()); g.transform.SetParent(titleTower, false);
                var rot = Quaternion.Euler(0, i * 28f, 0);
                var off = rot * new Vector3(0.025f * Mathf.Sin(i * 0.9f), 0, 0.025f * Mathf.Cos(i * 0.9f));
                g.transform.localRotation = rot; g.transform.localPosition = off + new Vector3(0, y, 0) - rot * new Vector3(sz.x / 2, 0, sz.z / 2);
                g.AddComponent<MeshFilter>().sharedMesh = art.meshes[(int)s]; g.AddComponent<MeshRenderer>().sharedMaterial = art.materials[(int)s];
                y += sz.y;
            }
        }

        // ───────── 选关：12 层小柱 ─────────
        static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" };
        // ───────── 选关（11-26 晚重做：用户“这个面板太丑，要有设计感和高级感”）─────────
        //   和封面同一套语言：十二级大理石小台阶排成三排弧形看台（像古希腊剧场的石阶，朝玩家合抱），
        //   Ⅰ～Ⅳ 最低最近、Ⅸ～Ⅻ 最高最远，一路往上走 = “筑天”；最下一排托着一朵大理石卷云（同封面台阶）。罗马数字是真刻的 V 槽：
        //   通关 = 金字 + 踏面嵌一枚十六芒金太阳；下一层 = 金字常亮微光；没开 = 不镀金、石色压暗、往下沉 1.2 cm，按了只晃一下。
        //   看哪一层，左边“选一层”残碑下的名牌刻出“第 Ⅶ 层 · 弹簧”和状态（标题 + 名牌成一列）；右下“返回”碎石（同设置页）。
        void BuildSelect()
        {
            int n = Levels.All.Count;
            var tsp = P(-0.52f, 0.56f, 0.31f);
            StoneUI.Stone(pageRoot, "TitleSelect", "ui_title_select", tsp, FaceYaw(tsp, 9f, -4f));
            var platePos = P(-0.51f, 0.445f, 0.26f);
            var plate = StoneUI.Stone(pageRoot, "NamePlate", "ui_plate", platePos, FaceYaw(platePos, 7f, -8f));
            LocText nameT = null, stateT = null;
            if (plate)
            {
                nameT = UIKit.Carved(plate.transform, "", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.044f, 0.0006f), 0.024f, 0.27f);
                stateT = UIKit.Carved(plate.transform, "", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.017f, 0.0006f), 0.0155f, 0.27f);
            }
            void ShowTier(int li)
            {
                if (nameT == null) return;
                var lv = Levels.Get(li);
                nameT.keyEn = "Tier " + Roman[li] + "  ·  " + lv.en; nameT.Set("第 " + Roman[li] + " 层  ·  " + lv.zh);
                if (li < Cleared) { int sc = Mathf.Clamp(SkyGame.BestStars(li), 1, 3); stateT.key = $"已登顶 · {sc} / 3 颗金太阳"; stateT.keyEn = $"Cleared · {sc} / 3 suns"; stateT.Apply(); }
                else stateT.Set(li == Cleared ? "下一层" : "尚未开启");
            }
            int next = Mathf.Min(Cleared, n - 1);
            for (int i = 0; i < n; i++)
            {
                int li = i, row = i / 4, k = i % 4; bool open = i <= Cleared, done = i < Cleared;
                const float S = 1.25f;                                           // 石墩放大 1.25 倍（10.4 cm → 13 cm 宽，罗马数字 25 mm 高）
                float r = 0.04f + (k - 1.5f) * 0.148f;                           // 一排四级，间距 14.8 cm；整组右移 4 cm 给左边的标题 + 名牌让位
                float f = row * 0.115f - 0.6f * (r - 0.04f) * (r - 0.04f);                         // 一排比一排远；弧形：两端朝玩家合抱
                float up = 0.30f + row * 0.105f + 0.005f * k - (open ? 0f : 0.010f);   // 一排比一排高、每级再略高（往上走）；没开的沉下去
                var pos = P(r, up, f);
                var st = StoneUI.Button(pageRoot, "Tier" + (i + 1), "ui_tier" + (i + 1), pos, FaceYaw(pos), () => StartLevel(li), S);
                if (!st) continue;
                st.tablet.locked = !open;
                var stc = st; st.tablet.onLockedPress = () => stc.Wobble();
                st.ungilded = !open;
                if (li == next && !done) st.baseGlow = 0.22f;                    // 下一层：金字常亮微光（不闪）
                if (done)
                {
                    // 12-11：踏面嵌 1～3 枚金太阳 = 这一层拿到的星数（没拿到的位置是暗铜小太阳，看得出还能再拿）
                    var b = st.mesh.bounds; int stars = Mathf.Clamp(SkyGame.BestStars(li), 1, 3);
                    for (int k2 = 0; k2 < 3; k2++)
                    {
                        var sun = UIKit.Sun(st.body, "doneSun" + k2, new Vector3((1 - k2) * 0.021f, b.max.y + 0.0006f, b.center.z + 0.004f), 0.0075f, 0.0014f, k2 < stars ? UIKit.Gold : UIKit.MarbleDim);
                        if (sun) sun.transform.localRotation = Quaternion.Euler(90f, 0, 0);   // 平嵌在踏面上
                    }
                }
                st.tablet.gameObject.AddComponent<HoverHook>().onHover = () => ShowTier(li);
            }
            ShowTier(next);
            // 最下一排托着一朵大理石卷云（同封面台阶）；云顶离石墩底 4 mm，不穿模
            var art = CoverArt.I;
            if (art && art.clouds != null && art.clouds.Length > 0 && art.clouds[0].mesh)
            {
                const float CS = 0.9f, CH = 0.252f;
                var cp = P(0.04f, 0.30f - 0.004f - CH * CS, 0.03f);
                var ct = new GameObject("TierCloud").transform; ct.SetParent(pageRoot, false); ct.position = cp; ct.rotation = FaceYaw(cp, 180f + 6f); ct.localScale = Vector3.one * CS;
                ct.gameObject.AddComponent<MeshFilter>().sharedMesh = art.clouds[0].mesh; ct.gameObject.AddComponent<MeshRenderer>().sharedMaterials = art.clouds[0].mats;
            }
            var bp = P(0.47f, 0.25f, -0.02f);
            StoneUI.Button(pageRoot, "Back", "ui_back", bp, FaceYaw(bp, -10f, 6f), () => Show(Page.Title));
        }

        // ───────── 设置（11-26 重做：四级刻字台阶朝巨神升上去，和封面同一套）─────────
        //   从下往上：音乐 / 音效 / 天花板 / 语言。标签刻在台阶左段，右段是控件：
        //   音量 = “－”小石子 + 10 道金刻度 + “＋”小石子；天花板 = “－” + 刻字数值 + “＋”；语言 = “中文” “ENGLISH”两枚小石子（选中的金字常亮）。
        //   左边一块“设置”残碑（标题碑的位置），右下一块“返回”碎石（退出碎石的位置）。
        // 石件（CoverStone）的正面是 +z：转成朝玩家（和 CoverStage 一致；旧石板 Face() 是 +z 背向玩家、字朝 −z）
        Quaternion FaceYaw(Vector3 pos, float yaw = 0, float pitch = 0)
        {
            var to = game.head.transform.position - pos; to.y = 0;
            return Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? to.normalized : -fwd, Vector3.up) * Quaternion.Euler(pitch, yaw, 0);
        }

        void BuildSettings()
        {
            const float RowW = 0.40f;
            StoneUI.Stone(pageRoot, "TitleSettings", "ui_title_settings", P(-0.40f, 0.52f, 0.30f), FaceYaw(P(-0.40f, 0.52f, 0.30f), 8f, -4f));
            string[] rows = { "ui_row_music", "ui_row_sound", "ui_row_ceiling", "ui_row_lang" };
            float[] dx = { 0.015f, -0.01f, 0.012f, -0.006f }, yaw = { -2f, 1.5f, -1.2f, 1.8f };
            for (int i = 0; i < rows.Length; i++)
            {
                var pos = P(0.03f + dx[i], 0.30f + 0.088f * i, 0.02f + 0.086f * i);
                var row = StoneUI.Stone(pageRoot, "Row" + i, rows[i], pos, FaceYaw(pos, yaw[i]));
                if (!row) continue;
                float mid = 0.032f;                       // 立面中线（立面高 64 mm）
                // 控件区：阅读方向 182～372 mm（左段 172 mm 是标签，右端 ~15 mm 是断口）
                Vector3 At(float readingMm, float up = 0.032f) => StoneUI.OnFace(row, RowW, readingMm / 1000f, up);
                switch (i)
                {
                    case 0:
                    case 1:
                    {
                        bool music = i == 0;
                        float Get() => music ? Sfx.MusicVolume : Sfx.SfxVolume;
                        void SetV(float v) { if (music) Sfx.MusicVolume = Mathf.Clamp01(v); else Sfx.SfxVolume = Mathf.Clamp01(v); }
                        var meter = StoneUI.Meter(row, At(278, mid), 0.074f);
                        meter.Set(Mathf.RoundToInt(Get() * 10));
                        StoneUI.Inlay(row, "Minus", "ui_minus", At(208, mid), () => { SetV(Get() - 0.1f); meter.Set(Mathf.RoundToInt(Get() * 10)); }, 0.86f);
                        StoneUI.Inlay(row, "Plus", "ui_plus", At(348, mid), () => { SetV(Get() + 0.1f); meter.Set(Mathf.RoundToInt(Get() * 10)); if (!music) Sfx.Play("snap_click", row.transform.position, 0.8f); }, 0.86f);
                        break;
                    }
                    case 2:
                    {
                        LocText val = null;
                        void Show() => val.Set("{0} 米", game.ceiling.ToString("0.00"));
                        val = UIKit.Carved(row.transform, "", At(278, 0.040f) + Vector3.forward * 0.0006f, 0.019f, 0.09f); Show();
                        var hint = UIKit.Carved(row.transform, "读不到天花板时用这个高度", At(278, 0.014f) + Vector3.forward * 0.0006f, 0.0092f, 0.13f);
                        StoneUI.Inlay(row, "Minus", "ui_minus", At(208, mid), () => { game.SetCeiling(game.ceiling - 0.05f); Show(); }, 0.86f);
                        StoneUI.Inlay(row, "Plus", "ui_plus", At(348, mid), () => { game.SetCeiling(game.ceiling + 0.05f); Show(); }, 0.86f);
                        break;
                    }
                    case 3:
                    {
                        CoverStone zh = null, en = null;
                        void Mark() { if (zh) { zh.baseGlow = Loc.En ? 0 : 0.45f; zh.dimGold = Loc.En; } if (en) { en.baseGlow = Loc.En ? 0.45f : 0; en.dimGold = !Loc.En; } }
                        zh = StoneUI.Inlay(row, "LangZh", "ui_lang_zh", At(222, mid), () => { Loc.En = false; Mark(); }, 0.74f);
                        en = StoneUI.Inlay(row, "LangEn", "ui_lang_en", At(316, mid), () => { Loc.En = true; Mark(); }, 0.74f);
                        Mark();
                        break;
                    }
                }
            }
            var bp = P(0.42f, 0.25f, 0.02f);
            var back = StoneUI.Button(pageRoot, "Back", "ui_back", bp, FaceYaw(bp, -10f, 6f), () => Show(Page.Title));
        }

        // ───────── 暂停（11-26 用户：游戏途中要能暂停；“离开”要有设计感）─────────
        //   局内：火盆旁桌上斜靠一块刻“暂停”的碎石（伸手捏）→ 时间冻结；右前方升起“暂停”残碑 + 三级台阶 继续 / 重来 / 离开。
        void BuildPause()
        {
            InGameStack("ui_title_paused", new (string, System.Action)[]
            {
                ("ui_resume", () => game.SetPaused(false)),
                ("ui_retry", () => { int lv = game.levelIndex; if (InEndless) StartEndless(); else StartLevel(lv); }),
                ("ui_leave", () => { if (InEndless) SaveScore(); InEndless = false; game.EnterMenu(); Show(Page.Select); }),
            });
        }

        /// <summary>局内的暂停页 / 结算页摆在同一个位置：玩家右前方、火盆和标尺的前面（火盆在右 0.25～0.38 前 −0.14，标尺在右 0.30 前 −0.04）。
        /// 台阶从近处往塔的方向一级级升，最常用的在最下最近；残碑立在最上面</summary>
        // 11-27 用户（图 2）：结算残碑插进标尺罗马柱、最上一级台阶插进破顶巨柱 → 整组往右前方挪：
        //   台阶左缘离巨柱轴 ≥ 27 cm（巨柱半径 16.7 cm），残碑背面离标尺柱（右 0.30、前 −0.04、半径 3.5 cm）≥ 6 cm；结局页也用这一组
        // 11-27 用户：结算 / 暂停石阶离玩家太近、看不清（原来最低一级在眼睛右下 0.6 m、俯视约 65°，几乎在脚边）→
        //   挪到标尺柱外侧（标尺柱在井口右 0.30、前 −0.04，7 cm 粗，赢了会一直长到天花板；第一次挪到右 0.36 时正好被它穿过）：
        //   石阶中心右 0.56，左缘离柱子约 8 cm；最低一级离眼约 0.9 m、俯视约 32°，残碑俯视约 18°。手够不着时看着捏（石阶都支持）
        internal Vector3 StackStep(int i) { float[] dx = { 0f, 0.01f, -0.006f }; return P(0.61f + dx[Mathf.Clamp(i, 0, 2)], 0.40f + 0.075f * i, -0.04f + 0.05f * i); }   // 12-11：右移 5 cm，残碑左端不再被罗马柱挡住
        internal static readonly float[] StackYaw = { -2f, 1.5f, -1f };
        internal Vector3 StackTitle(int n) => P(0.62f, 0.44f + 0.075f * n, -0.06f + 0.05f * n);

        CoverStone InGameStack(string title, (string key, System.Action act)[] acts)
        {
            for (int i = 0; i < acts.Length; i++)
            {
                var p = StackStep(i);
                StoneUI.Button(pageRoot, "Btn" + i, acts[i].key, p, FaceYaw(p, StackYaw[i]), acts[i].act);
            }
            var tp = StackTitle(acts.Length);
            return StoneUI.Stone(pageRoot, "Title", title, tp, FaceYaw(tp, -3f, -8f));
        }

        void OnPause(bool on)
        {
            if (on)
            {
                if (pageRoot) StartCoroutine(Sink(pageRoot));
                page = Page.Pause; pageRoot = new GameObject("Page_Pause").transform; pageRoot.SetParent(root, false);
                BuildPause(); StartCoroutine(Rise(pageRoot));
                if (HandInput.Sim) SimHands.Guide((P(0.50f, 0.48f, 0.0f) - game.head.transform.position).normalized, 1.6f);
            }
            else
            {
                if (page == Page.Pause && pageRoot) { StartCoroutine(Sink(pageRoot)); pageRoot = null; page = Page.None; }
            }
        }

        /// <summary>暂停石：能暂停（搬块中）时升起，破顶 / 结算 / 已暂停时沉下 8 cm 收起（0.6 秒，真实时间：暂停时也要能动）；没完全升好不接受按</summary>
        void PauseStoneUpdate()
        {
            if (!pauseStone || !hud) return;
            bool want = hud.gameObject.activeInHierarchy && game.CanPause && !game.Paused;
            pauseShow = Mathf.MoveTowards(pauseShow, want ? 1f : 0f, Time.unscaledDeltaTime / 0.6f);
            float e = pauseShow * pauseShow * (3 - 2 * pauseShow);
            var t = pauseStone.transform;
            t.localPosition = pauseHome + Vector3.down * 0.08f * (1 - e);
            t.localScale = Vector3.one * 0.9f * Mathf.Max(0.001f, e);
            bool vis = pauseShow > 0.001f;
            if (pauseStone.gameObject.activeSelf != vis) pauseStone.gameObject.SetActive(vis);
            if (pauseStone.tablet) pauseStone.tablet.enabled = pauseShow >= 1f;
        }

        // ───────── 局内 HUD：离开石板、无尽计分碑、手跟丢 / 坐着的提示 ─────────
        void BuildHud()
        {
            hud = new GameObject("HUD").transform; hud.SetParent(root, false);
            // 暂停碎石（11-26 晚，用户：暂停可以直接点吗、位置合适吗）：原来平放在右侧桌面（右偏 64°、俯视 59°、离肩 0.72 m，要弯腰够）→
            //   挪到右前方腰胸之间的空中（眼睛右 0.34、前 0.30、下 0.45 m：方位约 48°、离眼 0.6 m，手一伸就到），后仰 25° 像讲台斜面；
            //   左边是云口、中间是井口，右边这块空着，搬块的手不会经过。食指直接戳就按下（也可以伸手捏）；看着它捏不算（免得和捏碎块冲突）。
            //   不能暂停的阶段（破顶、结算）缓缓沉下收起，回到搬块再升起（PauseStoneUpdate）。
            var pp = P(0.34f, 0.42f, -0.20f);
            pauseStone = StoneUI.Button(hud, "PauseStone", "ui_pause", pp, FaceYaw(pp, -6f, -25f), () => game.SetPaused(true), 0.9f);
            if (pauseStone) { pauseStone.tablet.directOnly = true; pauseStone.tablet.poke = true; pauseHome = pauseStone.transform.localPosition; }
            // 无尽计分碑：桌面左侧一块小空白碑，分数刻在上面（会变 → 刻字材质）
            var scp = P(-0.36f, 0.0f, -0.1f);
            var sc = StoneUI.Stone(hud, "ScoreStele", "ui_tablet", scp, FaceYaw(scp, 10f, -10f), 0.6f);
            if (sc)
            {
                scoreText = UIKit.Carved(sc.transform, "本局得分 {0}", StoneUI.OnFace(sc, 0.23f, 0.115f, 0.118f, 0.0006f), 0.020f, 0.2f);
                bestText = UIKit.Carved(sc.transform, "最高", StoneUI.OnFace(sc, 0.23f, 0.115f, 0.062f, 0.0006f), 0.017f, 0.2f);
                sc.gameObject.SetActive(false);
            }
            // 12-12 闯关的三颗金太阳碑（和无尽计分碑同一位置，二选一）：边搭边看得到这局还能拿几颗——
            //   ① 登顶（封顶时变金）② 不掉块（掉了就暗下去）③ 用块不超标准（超了暗下去），下面刻“用块 n / 标准”
            var stp = P(-0.36f, 0.0f, -0.1f);
            var ss = StoneUI.Stone(hud, "StarStele", "ui_tablet", stp, FaceYaw(stp, 10f, -10f), 0.78f);   // 离眼约 0.95 m：字要 ≥ 1.1°
            if (ss)
            {
                for (int k = 0; k < 3; k++)
                {
                    var s = UIKit.Sun(ss.transform, "Sun" + k, StoneUI.OnFace(ss, 0.23f, 0.06f + k * 0.055f, 0.118f, 0.003f), 0.022f, 0.005f, UIKit.Marble);
                    if (s) { s.transform.localRotation = Quaternion.Euler(0, 180f, 0); hudSuns[k] = s.transform; }
                }
                usedText = UIKit.Carved(ss.transform, "用块 {0} / {1}", StoneUI.OnFace(ss, 0.23f, 0.115f, 0.058f, 0.0006f), 0.028f, 0.21f);
                ss.gameObject.SetActive(false);
            }
            // 两句跟随提示（11-26 晚：原来是空中的平面字 → 刻在小名牌上，有实物载体；出现 / 消失缓缓缩放，不瞬间切换）
            handHintT = new GameObject("HandHint").transform; handHintT.SetParent(root, false);
            handHint = HintPlate(handHintT, "把手抬到眼前", 0.017f); handHintT.gameObject.SetActive(false);
            sitHintT = new GameObject("SitHint").transform; sitHintT.SetParent(root, false);
            HintPlate(sitHintT, "坐着也能玩，站起来手更容易够到", 0.0118f); sitHintT.gameObject.SetActive(false);
            hud.gameObject.SetActive(false);
        }

        // ───────── 流程 ─────────
        void StartLevel(int i) { InEndless = false; StartCoroutine(EnterGame(() => game.StartLevel(i))); }

        /// <summary>从菜单进局：页面沉下、巨神沉进云里（1.6 秒）→ 巨神沉完场景再升起 → 开局。已经在局内（重来 / 下一关）就直接开</summary>
        IEnumerator EnterGame(System.Action start)
        {
            if (cover && cover.Shown)
            {
                if (pageRoot) { StartCoroutine(Sink(pageRoot)); pageRoot = null; }
                page = Page.None;
                cover.SetShown(false, 0f, 1.6f);
                yield return new WaitForSeconds(1.55f);   // 等巨神完全沉下去再让场景进场（11-26：0.9 秒时柱头还在，和井口石台同时出现）
            }
            if (scene) scene.SetShown(true);
            start();
        }

        void StartEndless()
        {
            InEndless = true; endlessStage = 0; endlessScore = 0; endlessFallen = 0;
            StartCoroutine(EnterGame(() => game.StartEndless()));
        }

        void OnLevelStarted()
        {
            if (pageRoot && page != Page.None) { StartCoroutine(Sink(pageRoot)); pageRoot = null; }
            page = Page.None;
            if (titleTower) titleTower.gameObject.SetActive(false);
            if (cover && cover.Shown) cover.SetShown(false, 0f, 1.6f);   // 兜底：别的入口开局时巨神也要沉下去
            if (scene) scene.SetShown(true);
            if (footprints) footprints.gameObject.SetActive(false);
            hud.gameObject.SetActive(true);
            hud.Find("ScoreStele").gameObject.SetActive(InEndless);
            { var st = hud.Find("StarStele"); if (st) st.gameObject.SetActive(!InEndless); hudSunState[0] = hudSunState[1] = hudSunState[2] = -1; }
            resultTimer = -1;
            // 第 1 关 = 教学关：边玩边学（提示碑立在井口正后方、比桌面高 58 cm 的空中，玩家平视往下约 14°）
            bool hadTut = tutorial; if (tutorial) tutorial.Stop();
            if (!InEndless && game.levelIndex == 0) { var tp = P(-0.04f, 0.58f, 0.22f); tutorial = Tutorial.Begin(game, this, root, tp, FaceYaw(tp, 0f, -12f), hadTut ? 0.75f : 0f); }   // 11-27：原来平放在左前方桌面（俯视 65°、看不清）→ 井口正后方的空中
            Sfx.Music(InEndless ? "music_endless" : "music_play", 0.7f);
            RestoreMouth();
        }

        void OnState(GameState s)
        {
            if (s == GameState.Won)
            {
                // 无尽一局到底，不会“赢”（升层见 GameFlow.Endless.cs）
                if (!InEndless)
                {
                    if (game.levelIndex + 1 > Cleared) Cleared = game.levelIndex + 1;
                    if (game.levelIndex >= Levels.All.Count - 1) StartCoroutine(Ending());   // 第 12 关：小结局「天冠」（GameFlow.Ending.cs）
                    else { resultTimer = 4.5f; Sfx.Music("music_play", 0.55f); }   // 结算：同一首曲子压低，让位给胜利音（不换曲）
                }
            }
            if (s == GameState.Lost) { if (InEndless) { endlessFallen += game.tower.fallenCount; SaveScore(); } resultTimer = 1.8f; Sfx.Music(InEndless ? "music_endless" : "music_play", 0.35f); }   // 塔倒了：音乐压低、安静下来
        }


        void Update()
        {
            if (!game) return;
            float dt = Time.deltaTime;
            PauseStoneUpdate();
            HoldUpdate(); StarSteleUpdate();
            if (resultTimer > 0 && (resultTimer -= dt) <= 0) ShowResult();
            EndlessUpdate();
            // 手跟丢超过 2.5 秒：在视野下方浮出提示（规范第 4 条）
            bool playing = game.state is GameState.Playing or GameState.Holding;
            var inp = game.input;
            bool lost = (playing || page != Page.None) && inp && !inp.hands[0].tracked && !inp.hands[1].tracked && !HandInput.Sim;   // 11-28：封面 / 选关页上手跟丢也提示（最容易被当成“点不动”）
            lostHands = lost ? lostHands + dt : 0;
            Follow(handHintT, lostHands > 2.5f, 0.55f, -0.12f, ref handHintK);
            // 头太低（坐着）：温和提醒 5 秒，不拦着玩
            float head = game.head ? game.head.transform.position.y : 1.6f;
            if (playing && head < 1.35f && !HandInput.Sim) sitWarn += dt; else sitWarn = Mathf.Max(0, sitWarn - dt);
            Follow(sitHintT, sitWarn > 3f && sitWarn < 8f, 0.7f, -0.2f, ref sitHintK);
        }

        /// <summary>跟随提示的载体：一块缩小的空白名牌（中心在父物体原点），刻字</summary>
        LocText HintPlate(Transform parent, string zh, float size)
        {
            const float S = 0.75f;
            var plate = StoneUI.Stone(parent, "plate", "ui_plate", parent.position, parent.rotation, S);
            if (!plate) return UIKit.Text(parent, zh, Vector3.zero, size, 0.3f);
            plate.transform.localPosition = new Vector3(0, -0.036f * S, 0); plate.transform.localRotation = Quaternion.identity;
            return UIKit.Carved(plate.transform, zh, StoneUI.OnFace(plate, 0.29f, 0.145f, 0.036f, 0.0006f), size, 0.26f);
        }

        void Follow(Transform t, bool on, float dist, float down, ref float k)
        {
            if (!t) return;
            k = Mathf.MoveTowards(k, on ? 1f : 0f, Time.unscaledDeltaTime / 0.35f);
            bool vis = k > 0.001f;
            if (t.gameObject.activeSelf != vis) t.gameObject.SetActive(vis);
            if (!vis || !game.head) return;
            var cam = game.head.transform; var f = cam.forward; f.y = 0; f.Normalize();
            var want = cam.position + f * dist + Vector3.up * down;
            if (k < 0.05f && on) t.position = want;   // 刚出现：直接放到位，再缓缓长出来
            t.position = Vector3.Lerp(t.position, want, 1 - Mathf.Exp(-Time.deltaTime * 3f));
            t.rotation = Quaternion.LookRotation(cam.position - t.position, Vector3.up);   // 石件正面（+z）朝玩家
            float e = k * k * (3 - 2 * k); t.localScale = Vector3.one * Mathf.Max(0.001f, e);
        }

        // ───────── 结算（11-26 重做：刻字残碑 + 台阶，和封面同一套；不再用褐色圆盘和飘在空中的字）─────────
        //   破顶后巨柱立在井口正上方：结算放在巨柱右侧，三级台阶从近处往巨柱方向升上去，残碑立在最上面。
        void ShowResult()
        {
            if (pageRoot) StartCoroutine(Sink(pageRoot));
            page = Page.Result; pageRoot = new GameObject("Page_Result").transform; pageRoot.SetParent(root, false);
            bool won = game.state == GameState.Won;
            // 三级台阶：最近最低的是最常用的（下一关 / 重来）
            var acts = new List<(string key, System.Action act)>();
            string title;
            if (won && !InEndless)
            {
                bool last = game.levelIndex >= Levels.All.Count - 1;
                acts.Add(last ? ("ui_endless2", (System.Action)StartEndless) : ("ui_next", () => StartLevel(game.levelIndex + 1)));
                acts.Add(("ui_retry", () => StartLevel(game.levelIndex)));
                acts.Add(("ui_back_step", () => { game.EnterMenu(); Show(Page.Select); }));
                title = "ui_title_won";
            }
            else if (!won && !InEndless)
            {
                acts.Add(("ui_retry", () => StartLevel(game.levelIndex)));
                acts.Add(("ui_back_step", () => { game.EnterMenu(); Show(Page.Select); }));
                title = "ui_title_lost";
            }
            else
            {
                acts.Add(("ui_retry", StartEndless));
                acts.Add(("ui_back_step", () => { InEndless = false; game.EnterMenu(); Show(Page.Title); }));
                title = "ui_title_heroes";
            }
            var plaque = InGameStack(title, acts.ToArray());
            if (plaque)
            {
                float W = plaque.mesh.bounds.size.x;
                if (won && !InEndless)
                {
                    // 残碑下沿刻上“第 III 层 · 关名”
                    var lv = UIKit.Carved(plaque.transform, "", StoneUI.OnFace(plaque, 0, 0, 0.015f, 0.0006f) + new Vector3(plaque.mesh.bounds.center.x, 0, 0), 0.0125f, W * 0.86f);
                    lv.key = $"第 {Roman[game.levelIndex]} 层 · {game.Level.zh}"; lv.keyEn = $"Level {Roman[game.levelIndex]} · {game.Level.en}"; lv.Apply();
                    ResultStars(plaque, W);
                    if (game.levelIndex >= Levels.All.Count - 1)
                    {
                        var all = UIKit.Carved(plaque.transform, "十二层都已登顶", StoneUI.OnFace(plaque, 0, 0, plaque.mesh.bounds.size.y - 0.013f, 0.0006f) + new Vector3(plaque.mesh.bounds.center.x, 0, 0), 0.0115f, W * 0.86f); all.color = UIKit.InkAccent; all.Apply();
                    }
                }
                else if (!won && !InEndless)
                {
                    var lv = UIKit.Carved(plaque.transform, "", StoneUI.OnFace(plaque, 0, 0, 0.015f, 0.0006f) + new Vector3(plaque.mesh.bounds.center.x, 0, 0), 0.0125f, W * 0.86f);
                    lv.key = game.Level.zh; lv.keyEn = game.Level.en; lv.Apply();
                }
                else
                {
                    // 无尽：残碑下沿刻“到第 N 层 · 塔高 X cm”
                    var lv = UIKit.Carved(plaque.transform, "", StoneUI.OnFace(plaque, 0, 0, 0.015f, 0.0006f) + new Vector3(plaque.mesh.bounds.center.x, 0, 0), 0.0125f, W * 0.86f);
                    lv.key = $"到第 {game.EndlessStage + 1} 层 · 塔高 {Mathf.RoundToInt(game.EndlessBest * 100)} 厘米"; lv.keyEn = $"Tier {game.EndlessStage + 1} · {Mathf.RoundToInt(game.EndlessBest * 100)} cm tall"; lv.Apply();
                    // 英灵碑：前 5 名刻在上面（本局分数金字常亮）。11-27 用户：原来立在残碑石阶后面被挡住 →
                    //   井口正后方的空中（无尽结算没有破顶巨柱；左边是云口会挡，右边是石阶）
                    var top = Top5();
                    var sp = P(0f, 0.52f, 0.30f);
                    var tab = StoneUI.Stone(pageRoot, "Scores", "ui_tablet", sp, FaceYaw(sp, 0f, -8f), 0.9f);
                    if (tab)
                    {
                        UIKit.Carved(tab.transform, "本局得分 {0}", StoneUI.OnFace(tab, 0.23f, 0.115f, 0.160f, 0.0006f), 0.016f, 0.2f).Set("本局得分 {0}", endlessScore);
                        for (int i = 0; i < top.Count; i++)
                        {
                            var row = UIKit.Carved(tab.transform, $"{Roman[i]}      {top[i]}", StoneUI.OnFace(tab, 0.23f, 0.115f, 0.125f - i * 0.023f, 0.0006f), 0.0125f, 0.16f);
                            if (top[i] == endlessScore && endlessScore > 0) { row.color = UIKit.InkAccent; row.Apply(); }
                        }
                    }
                }
            }
            hud.gameObject.SetActive(false);
            StartCoroutine(Rise(pageRoot));
        }

        /// <summary>12-11 结算的三颗星：残碑顶上一排三枚金太阳（拿到的金色、一枚一枚亮起 + 一声比一声高的金铃，没拿到的暗铜），
        ///   下面一行小字说明每一颗：登顶 · 一块没掉 · 用块 ≤ N（这一局用了几块）</summary>
        void ResultStars(CoverStone plaque, float W)
        {
            int stars = game.LastStars, par = game.Level.Par, used = game.LastUsed;
            var b = plaque.mesh.bounds; float top = b.max.y;
            var row = new GameObject("Stars").transform; row.SetParent(plaque.transform, false);
            row.localPosition = new Vector3(b.center.x, top + 0.032f, b.center.z);
            var cap = UIKit.Carved(plaque.transform, "", StoneUI.OnFace(plaque, 0, 0, b.size.y - 0.016f, 0.0006f) + new Vector3(b.center.x, 0, 0), 0.0105f, W * 0.9f);
            bool noFall = game.tower.fallenCount == 0, under = used <= par;
            cap.key = $"登顶 · 不掉块 · {par} 块内（这局 {used} 块）";
            cap.keyEn = $"Summit · No drops · Par {par} ({used} used)"; cap.Apply();
            StartCoroutine(LightStars(row, stars));
        }
        IEnumerator LightStars(Transform row, int stars)
        {
            var suns = new Transform[3];
            for (int k = 0; k < 3; k++)
            {
                // 石件正面朝玩家：阅读方向向右 = 本地 −x（第一颗在左）；没拿到的是白大理石刻的太阳，拿到的变金
                var s = UIKit.Sun(row, "Star" + k, new Vector3((1 - k) * 0.05f, 0, 0), 0.018f, 0.004f, UIKit.Marble);
                if (s) { s.transform.localRotation = Quaternion.Euler(0, 180f, 0); suns[k] = s.transform; }
            }
            yield return new WaitForSeconds(0.9f);   // 等结算石阶升好
            int[] semi = { 0, 4, 7 };
            for (int k = 0; k < stars && k < 3; k++)
            {
                if (!suns[k]) yield break;
                var r = suns[k].GetComponent<Renderer>(); r.sharedMaterial = UIKit.Gold;
                Sfx.Play("hit_gold", suns[k].position, 0.5f, 0.8f * Mathf.Pow(2f, semi[k] / 12f));
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { if (suns[k]) suns[k].localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(t / 0.3f * Mathf.PI)); yield return null; }
                if (suns[k]) suns[k].localScale = Vector3.one;
                yield return new WaitForSeconds(0.25f);
            }
        }

#if UNITY_EDITOR
        // 编辑器截图 / 自检用（运行命令不能反射）
        public void DebugPage(string p) => Show((Page)System.Enum.Parse(typeof(Page), p));
        public void DebugStart(int lv) => StartLevel(lv);
        public void DebugEndless() => StartEndless();
        public void DebugResult(GameState s, bool endless = false) { InEndless = endless; game.DebugSetState(s); ShowResult(); }
#endif

        // 无尽分数榜（本机前 5 名）
        static List<int> Top5()
        {
            var l = new List<int>(); foreach (var s in PlayerPrefs.GetString("sw_top5", "").Split(',')) if (int.TryParse(s, out var v)) l.Add(v);
            l.Sort((a, b) => b.CompareTo(a)); return l;
        }
        void SaveScore()
        {
            var l = Top5(); l.Add(endlessScore); l.Sort((a, b) => b.CompareTo(a)); if (l.Count > 5) l.RemoveRange(5, l.Count - 5);
            PlayerPrefs.SetString("sw_top5", string.Join(",", l)); PlayerPrefs.Save();
        }
        static int Best() { var l = Top5(); return l.Count > 0 ? l[0] : 0; }
    }

    public class OnDestroyHook : MonoBehaviour { public System.Action action; void OnDestroy() => action?.Invoke(); }
    public class HoverHook : MonoBehaviour { public System.Action onHover; Tablet t; bool was; void Update() { t ??= GetComponent<Tablet>(); if (t && t.Hovered && !was) onHover?.Invoke(); was = t && t.Hovered; } }
}
