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
    public class GameFlow : MonoBehaviour
    {
        public SkyGame game;
        enum Page { None, Stand, Title, Select, Settings, Result, Endless }
        Page page = Page.None;
        Transform root, pageRoot, hud, titleTower, footprints;
        Vector3 W; Quaternion F; Vector3 fwd, right;
        UIPointer pointer;
        float resultTimer = -1, lostHands, sitWarn;
        LocText handHint; Transform handHintT, sitHintT;
        public static int Cleared { get => PlayerPrefs.GetInt("sw_cleared", 0); set { PlayerPrefs.SetInt("sw_cleared", Mathf.Max(Cleared, value)); PlayerPrefs.Save(); } }
        public bool InEndless { get; private set; }
        public int endlessStage, endlessScore, endlessFallen;
        LocText scoreText, bestText;

        public void Build(SkyGame g, Quaternion facing)
        {
            game = g; F = facing; fwd = facing * Vector3.forward; right = facing * Vector3.right;
            W = new Vector3(g.wellCenter.x, g.tableTop, g.wellCenter.z);
            root = new GameObject("UI").transform; root.SetParent(transform, false);
            pointer = gameObject.AddComponent<UIPointer>(); pointer.input = g.input; pointer.grabber = g.grabber;
            g.onState += OnState;
            g.onLevelStarted += OnLevelStarted;
            BuildHud();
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
            if (titleTower) titleTower.gameObject.SetActive(p is Page.Title or Page.Stand or Page.Settings);   // 选关页藏起来：两列石板正好在小塔的位置
            StartCoroutine(Rise(pageRoot));
        }

        IEnumerator Rise(Transform t)
        {
            var end = t.localPosition; float k = 0;
            while (t && k < 1) { k = Mathf.MoveTowards(k, 1, Time.deltaTime / 0.5f); t.localPosition = end + Vector3.down * 0.06f * (1 - Mathf.SmoothStep(0, 1, k)); t.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, k); yield return null; }
        }
        IEnumerator Sink(Transform t)
        {
            foreach (var tb in t.GetComponentsInChildren<Tablet>()) tb.enabled = false;
            Tablet.All.RemoveAll(x => x && x.transform.IsChildOf(t));
            var s = t.localPosition; float k = 0;
            while (t && k < 1) { k = Mathf.MoveTowards(k, 1, Time.deltaTime / 0.4f); t.localPosition = s + Vector3.down * 0.08f * k; t.localScale = Vector3.one * (1 - 0.6f * k); yield return null; }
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
            var a = Anchor("Stand", P(0, 0.6f, -0.18f));
            Slab(a, Vector3.zero, new Vector2(0.42f, 0.2f));
            UIKit.Text(a, "请站着玩", new Vector3(0, 0.04f, -0.001f), 0.045f, 0.38f);
            UIKit.Text(a, "面前留出一臂宽的空地", new Vector3(0, -0.015f, -0.001f), 0.018f, 0.38f);
            Tablet.Make(a, "我站好了", new Vector3(0, -0.13f, -0.01f), new Vector2(0.16f, 0.05f), () =>
            {
                PlayerPrefs.SetInt("sw_stood_session", 1);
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
            var ui = UIArt.I;
            BuildTitleTower();
            // 横楣：大理石长条 + 嵌金箔字标（随语言换）
            var a = Anchor("Title", P(0, 0.68f, 0f));
            Slab(a, Vector3.zero, new Vector2(0.62f, 0.24f));
            var wm = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(wm.GetComponent<Collider>()); wm.name = "Wordmark";
            wm.transform.SetParent(a, false); wm.transform.localPosition = new Vector3(0, 0.012f, -0.0012f);   // Quad 的正面本来就朝 −z（朝玩家），不要再转 180°
            var wmMat = new Material(Shader.Find("Universal Render Pipeline/Lit")); wmMat.SetFloat("_Metallic", 1f); wmMat.SetFloat("_Smoothness", 0.75f);
            wmMat.SetFloat("_AlphaClip", 1); wmMat.SetFloat("_Cutoff", 0.35f); wmMat.EnableKeyword("_ALPHATEST_ON"); wmMat.EnableKeyword("_NORMALMAP");
            wm.GetComponent<Renderer>().sharedMaterial = wmMat;
            void ApplyWm()
            {
                if (!ui || !wm) return; bool en = Loc.En;
                var t = en ? ui.wordmarkEn : ui.wordmarkZh; var n = en ? ui.wordmarkEnN : ui.wordmarkZhN;
                wmMat.SetTexture("_BaseMap", t); wmMat.SetTexture("_BumpMap", n);
                float h = en ? 0.075f : 0.15f; float w = h * t.width / t.height; if (w > 0.56f) { h *= 0.56f / w; w = 0.56f; }
                wm.transform.localScale = new Vector3(w, h, 1);
            }
            ApplyWm(); Loc.Changed += ApplyWm; pageRoot.gameObject.AddComponent<OnDestroyHook>().action = () => Loc.Changed -= ApplyWm;
            UIKit.Text(a, "叠起古老的石块，顶开你家的天花板", new Vector3(0, -0.088f, -0.001f), 0.018f, 0.56f);
            // 署名铜牌：标志在前、文字另起一行（规范第 8 条）
            var cp = Anchor("Credit", P(0.215f, 0.515f, 0f));   // 上沿离标题石板下沿 1 cm，不叠
            var bronze = new Material(Shader.Find("Universal Render Pipeline/Lit")); bronze.SetColor("_BaseColor", new Color(0.45f, 0.3f, 0.17f)); bronze.SetFloat("_Metallic", 0.85f); bronze.SetFloat("_Smoothness", 0.5f);
            UIKit.Box(cp, "plate", new Vector3(0, 0, 0.004f), new Vector3(0.16f, 0.06f, 0.006f), bronze);
            if (ui && ui.tripoLogo)
            {
                var lg = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(lg.GetComponent<Collider>()); lg.name = "TripoLogo";
                lg.transform.SetParent(cp, false); lg.transform.localPosition = new Vector3(0, 0.012f, -0.0006f);
                lg.transform.localScale = new Vector3(0.088f, 0.022f, 1);
                var lm = new Material(Shader.Find("Universal Render Pipeline/Unlit")); lm.SetTexture("_BaseMap", ui.tripoLogo); lm.SetColor("_BaseColor", new Color(0.95f, 0.88f, 0.75f));
                lm.SetFloat("_AlphaClip", 1); lm.SetFloat("_Cutoff", 0.4f); lm.EnableKeyword("_ALPHATEST_ON");
                lg.GetComponent<Renderer>().sharedMaterial = lm;
            }
            var ct = UIKit.Text(cp, "Tripo XR 出品", new Vector3(0, -0.015f, -0.0008f), 0.011f, 0.15f, TMPro.TextAlignmentOptions.Center, brand: true); ct.color = new Color(0.95f, 0.88f, 0.75f); ct.Apply();
            // 按钮：左右两列大理石小石板，中间留出 10 cm 空当让标题小塔立在当中（并排时小塔顶会从按钮缝里冒出来、挤成一团）
            var b = Anchor("Buttons", P(0, 0.5f, -0.26f));
            Tablet.Make(b, "启程", new Vector3(-0.13f, 0.03f, 0), new Vector2(0.155f, 0.052f), () => Show(Page.Select), null, 0.024f);
            var en2 = Tablet.Make(b, "无尽", new Vector3(0.13f, 0.03f, 0), new Vector2(0.155f, 0.052f), StartEndless, null, 0.024f); en2.locked = Cleared < Levels.All.Count;
            if (en2.locked) UIKit.Text(b, "通关第十二关后开启", new Vector3(0.13f, -0.0045f, -0.001f), 0.012f, 0.16f);
            Tablet.Make(b, "设置", new Vector3(-0.13f, -0.04f, 0), new Vector2(0.155f, 0.052f), () => Show(Page.Settings), null, 0.024f);
            Tablet.Make(b, "语言", new Vector3(0.13f, -0.04f, 0), new Vector2(0.155f, 0.052f), Loc.Toggle, UIArt.I ? UIArt.I.globe : null, 0.022f);
            Sfx.Music("music_title", 0.75f);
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
        void BuildSelect()
        {
            var a = Anchor("Select", P(0, 0.36f, -0.22f));
            int n = Levels.All.Count; float h = 0.038f;
            LocText nameText = null;
            for (int i = 0; i < n; i++)
            {
                int li = i; bool open = i <= Cleared; bool done = i < Cleared;
                // 两列六层：左列 1～6、右列 7～12（12 层一柱太高，抬头看不全）
                var t = Tablet.Make(a, null, new Vector3(i < 6 ? -0.11f : 0.11f, (i % 6) * (h + 0.005f), 0), new Vector2(0.13f, h), () => { StartLevel(li); });
                t.locked = !open;
                UIKit.Text(t.transform.Find("face"), Roman[i], new Vector3(-0.034f, 0, -0.0012f), 0.019f, 0.06f);
                if (done) UIKit.Sun(t.transform.Find("face"), "doneSun", new Vector3(0.044f, 0, -0.0012f), 0.0095f, 0.0016f, UIKit.Gold);   // 通关：金色十六芒小太阳
                var nm = Levels.Get(i);
                t.gameObject.AddComponent<HoverHook>().onHover = () => { if (nameText) { nameText.keyEn = nm.en; nameText.Set(nm.zh); } };
            }
            var side = Anchor("SelectSide", P(0, 0.69f, -0.22f));
            Slab(side, Vector3.zero, new Vector2(0.3f, 0.12f));
            UIKit.Text(side, "选一层", new Vector3(0, 0.028f, -0.001f), 0.024f, 0.28f);
            var cur = Levels.Get(Mathf.Min(Cleared, n - 1));
            nameText = UIKit.Text(side, cur.zh, new Vector3(0, -0.018f, -0.001f), 0.019f, 0.28f); nameText.keyEn = cur.en; nameText.Apply();
            // 返回：标题牌右侧、下沿对齐，字比页标题小（原来字比标题还大；放到两列下方又会被石板挡住）
            Tablet.Make(side, "返回", new Vector3(0.208f, -0.04f, -0.01f), new Vector2(0.09f, 0.038f), () => Show(Page.Title), null, 0.017f);
        }

        // ───────── 设置 ─────────
        void BuildSettings()
        {
            var a = Anchor("Settings", P(0, 0.56f, -0.24f));
            Slab(a, new Vector3(0, 0.03f, 0), new Vector2(0.46f, 0.28f));   // 石板 y -0.11～0.17
            UIKit.Text(a, "设置", new Vector3(0, 0.127f, -0.001f), 0.024f, 0.3f);
            float y = 0.07f;
            LocText Row(string zh, string val, System.Action minus, System.Action plus)
            {
                // 列：标签（右对齐）| − | 数值 | +，整组在石板上居中，左右各留约 4 cm
                UIKit.Text(a, zh, new Vector3(-0.105f, y, -0.001f), 0.019f, 0.17f, TMPro.TextAlignmentOptions.Right);
                var v = UIKit.Text(a, val, new Vector3(0.095f, y, -0.001f), 0.019f, 0.09f);
                Tablet.Make(a, "−", new Vector3(0.025f, y, -0.008f), new Vector2(0.042f, 0.042f), minus, null, 0.026f);
                Tablet.Make(a, "+", new Vector3(0.165f, y, -0.008f), new Vector2(0.042f, 0.042f), plus, null, 0.026f);
                y -= 0.058f; return v;
            }
            string Pct(float v) => Mathf.RoundToInt(v * 10).ToString();
            LocText mus = null, sfx = null, ceil = null;
            mus = Row("音乐", Pct(Sfx.MusicVolume), () => { Sfx.MusicVolume = Mathf.Clamp01(Sfx.MusicVolume - 0.1f); mus.Set(Pct(Sfx.MusicVolume)); }, () => { Sfx.MusicVolume = Mathf.Clamp01(Sfx.MusicVolume + 0.1f); mus.Set(Pct(Sfx.MusicVolume)); });
            sfx = Row("音效", Pct(Sfx.SfxVolume), () => { Sfx.SfxVolume = Mathf.Clamp01(Sfx.SfxVolume - 0.1f); sfx.Set(Pct(Sfx.SfxVolume)); }, () => { Sfx.SfxVolume = Mathf.Clamp01(Sfx.SfxVolume + 0.1f); sfx.Set(Pct(Sfx.SfxVolume)); });
            ceil = Row("天花板高度", "", () => { game.SetCeiling(game.ceiling - 0.05f); ceil.Set("{0} 米", game.ceiling.ToString("0.00")); }, () => { game.SetCeiling(game.ceiling + 0.05f); ceil.Set("{0} 米", game.ceiling.ToString("0.00")); });
            ceil.Set("{0} 米", game.ceiling.ToString("0.00"));
            UIKit.Text(a, "读不到天花板时用这个高度", new Vector3(0.025f, y + 0.026f, -0.001f), 0.0135f, 0.36f);   // 原来 0.95 cm，一臂外看不清
            Tablet.Make(a, "返回", new Vector3(0, -0.145f, -0.008f), new Vector2(0.11f, 0.044f), () => Show(Page.Title), null, 0.02f);   // 石板下方 1 cm，不压边
        }

        // ───────── 局内 HUD：离开石板、无尽计分碑、手跟丢 / 坐着的提示 ─────────
        void BuildHud()
        {
            hud = new GameObject("HUD").transform; hud.SetParent(root, false);
            var lv = new GameObject("LeaveAnchor").transform; lv.SetParent(hud, false); lv.position = P(0.42f, 0.06f, -0.2f); lv.rotation = Face(lv.position);
            var leave = Tablet.Make(lv, "离开", Vector3.zero, new Vector2(0.09f, 0.04f), () => { game.EnterMenu(); InEndless = false; Show(Page.Select); }, null, 0.016f);
            leave.directOnly = true;
            var sc = new GameObject("ScoreStele").transform; sc.SetParent(hud, false); sc.position = P(-0.36f, 0.16f, -0.1f); sc.rotation = Face(sc.position);
            var slab = new GameObject("s").transform; slab.SetParent(sc, false);
            UIKit.Box(slab, "stele", new Vector3(0, 0, 0.008f), new Vector3(0.13f, 0.1f, 0.016f), UIKit.Marble);
            scoreText = UIKit.Text(sc, "本局得分 {0}", new Vector3(0, 0.018f, -0.001f), 0.014f, 0.12f);
            bestText = UIKit.Text(sc, "最高", new Vector3(0, -0.02f, -0.001f), 0.011f, 0.12f);
            sc.gameObject.SetActive(false);
            handHintT = new GameObject("HandHint").transform; handHintT.SetParent(root, false);
            handHint = UIKit.Text(handHintT, "把手抬到眼前", Vector3.zero, 0.02f, 0.3f); handHintT.gameObject.SetActive(false);
            sitHintT = new GameObject("SitHint").transform; sitHintT.SetParent(root, false);
            UIKit.Text(sitHintT, "坐着也能玩，站起来手更容易够到", Vector3.zero, 0.014f, 0.34f); sitHintT.gameObject.SetActive(false);
            hud.gameObject.SetActive(false);
        }

        // ───────── 流程 ─────────
        void StartLevel(int i) { InEndless = false; game.StartLevel(i); }

        void StartEndless()
        {
            InEndless = true; endlessStage = 0; endlessScore = 0; endlessFallen = 0;
            game.StartEndless(0, 0);
        }

        void OnLevelStarted()
        {
            if (pageRoot && page != Page.None) { StartCoroutine(Sink(pageRoot)); pageRoot = null; }
            page = Page.None;
            if (titleTower) titleTower.gameObject.SetActive(false);
            if (footprints) footprints.gameObject.SetActive(false);
            hud.gameObject.SetActive(true);
            hud.Find("ScoreStele").gameObject.SetActive(InEndless);
            resultTimer = -1;
            Sfx.Music(InEndless ? "music_endless" : "music_play", 0.7f);
        }

        void OnState(GameState s)
        {
            if (s == GameState.Won)
            {
                if (InEndless)
                {
                    int gain = Mathf.RoundToInt(game.Level.targetHeight * 100) + 20 * game.GoldPlaced;
                    endlessScore += gain; endlessFallen += game.tower.fallenCount; endlessStage++;
                    Sfx.Play2D("endless_layer", 0.8f);
                    StartCoroutine(NextEndless());
                }
                else { if (game.levelIndex + 1 > Cleared) Cleared = game.levelIndex + 1; resultTimer = 4.5f; }
            }
            if (s == GameState.Lost) { if (InEndless) { endlessFallen += game.tower.fallenCount; SaveScore(); } resultTimer = 1.8f; }
        }

        IEnumerator NextEndless() { yield return new WaitForSeconds(5f); if (InEndless && game.state == GameState.Won) game.StartEndless(endlessStage, endlessFallen); }

        void Update()
        {
            if (!game) return;
            float dt = Time.deltaTime;
            if (resultTimer > 0 && (resultTimer -= dt) <= 0) ShowResult();
            if (InEndless && scoreText) { scoreText.Set("本局得分 {0}", endlessScore); bestText.Set(Loc.T("最高") + " " + Best()); }
            // 手跟丢超过 2.5 秒：在视野下方浮出提示（规范第 4 条）
            bool playing = game.state is GameState.Playing or GameState.Holding;
            var inp = game.input;
            bool lost = playing && inp && !inp.hands[0].tracked && !inp.hands[1].tracked && !HandInput.Sim;
            lostHands = lost ? lostHands + dt : 0;
            Follow(handHintT, lostHands > 2.5f, 0.55f, -0.12f);
            // 头太低（坐着）：温和提醒 5 秒，不拦着玩
            float head = game.head ? game.head.transform.position.y : 1.6f;
            if (playing && head < 1.35f && !HandInput.Sim) sitWarn += dt; else sitWarn = Mathf.Max(0, sitWarn - dt);
            Follow(sitHintT, sitWarn > 3f && sitWarn < 8f, 0.7f, -0.2f);
        }

        void Follow(Transform t, bool on, float dist, float down)
        {
            if (!t) return;
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            if (!on || !game.head) return;
            var cam = game.head.transform; var f = cam.forward; f.y = 0; f.Normalize();
            var want = cam.position + f * dist + Vector3.up * down;
            t.position = Vector3.Lerp(t.position, want, 1 - Mathf.Exp(-Time.deltaTime * 3f));
            t.rotation = Quaternion.LookRotation(t.position - cam.position, Vector3.up);
        }

        // ───────── 结算 ─────────
        void ShowResult()
        {
            if (pageRoot) StartCoroutine(Sink(pageRoot));
            page = Page.Result; pageRoot = new GameObject("Page_Result").transform; pageRoot.SetParent(root, false);
            bool won = game.state == GameState.Won;
            // 破顶后巨柱立在井口正上方，挡住正前方：结算牌放到巨柱右侧、略高于桌面（玩家一转头就看到，不挡着看塔）
            var a = Anchor("Result", P(0.46f, 0.52f, -0.16f));
            if (won && !InEndless)
            {
                // 铜牌 + 月桂花环
                var bronze = new Material(Shader.Find("Universal Render Pipeline/Lit")); bronze.SetColor("_BaseColor", new Color(0.62f, 0.42f, 0.22f)); bronze.SetFloat("_Metallic", 0.95f); bronze.SetFloat("_Smoothness", 0.62f);
                var disc = new GameObject("Medal"); disc.transform.SetParent(a, false); disc.transform.localPosition = new Vector3(0, 0.085f, 0.004f); disc.transform.localRotation = Quaternion.Euler(-90, 0, 0);
                disc.AddComponent<MeshFilter>().sharedMesh = SkyBreak.ColumnMesh(0.05f, 0.008f, 0, 0, 0, 0, true); disc.AddComponent<MeshRenderer>().sharedMaterial = bronze;
                var A = PropArt.I;
                if (A && A.laurel)
                {
                    var lr = new GameObject("Laurel"); lr.transform.SetParent(a, false); lr.transform.localPosition = new Vector3(0, 0.085f, -0.002f); lr.transform.localRotation = Quaternion.Euler(-90, 0, 0); lr.transform.localScale = Vector3.one * 0.62f;
                    var lm = new GameObject("m"); lm.transform.SetParent(lr.transform, false); lm.transform.localPosition = new Vector3(-1.8f * 0.05f, -0.1f * 0.05f, -1.8f * 0.05f);
                    lm.AddComponent<MeshFilter>().sharedMesh = A.laurel; lm.AddComponent<MeshRenderer>().sharedMaterial = A.laurelMat;
                }
                var num = UIKit.Text(a, Roman[game.levelIndex], new Vector3(0, 0.088f, -0.012f), 0.032f, 0.1f); num.color = new Color(1f, 0.9f, 0.7f); num.Apply();
                UIKit.Text(a, "天穹已开", new Vector3(0, -0.035f, -0.001f), 0.03f, 0.34f);
                var lvt = UIKit.Text(a, game.Level.zh, new Vector3(0, 0.018f, -0.012f), 0.016f, 0.14f); lvt.keyEn = game.Level.en; lvt.Apply();
                bool last = game.levelIndex >= Levels.All.Count - 1;
                if (last) UIKit.Text(a, "十二层都已登顶", new Vector3(0, -0.07f, -0.001f), 0.017f, 0.34f);
                float y = last ? -0.15f : -0.125f;
                if (!last) Tablet.Make(a, "下一关", new Vector3(-0.13f, y, -0.01f), new Vector2(0.11f, 0.045f), () => StartLevel(game.levelIndex + 1));
                else Tablet.Make(a, "无尽", new Vector3(-0.13f, y, -0.01f), new Vector2(0.11f, 0.045f), StartEndless);
                Tablet.Make(a, "重来", new Vector3(0, y, -0.01f), new Vector2(0.11f, 0.045f), () => StartLevel(game.levelIndex));
                Tablet.Make(a, "返回", new Vector3(0.13f, y, -0.01f), new Vector2(0.11f, 0.045f), () => { game.EnterMenu(); Show(Page.Select); });
            }
            else if (!won && !InEndless)
            {
                Slab(a, Vector3.zero, new Vector2(0.36f, 0.14f));
                UIKit.Text(a, "塔倒了", new Vector3(0, 0.02f, -0.001f), 0.034f, 0.3f);
                var lvt2 = UIKit.Text(a, game.Level.zh, new Vector3(0, -0.03f, -0.001f), 0.014f, 0.3f); lvt2.keyEn = game.Level.en; lvt2.Apply();
                Tablet.Make(a, "重来", new Vector3(-0.07f, -0.11f, -0.01f), new Vector2(0.11f, 0.045f), () => StartLevel(game.levelIndex));
                Tablet.Make(a, "返回", new Vector3(0.07f, -0.11f, -0.01f), new Vector2(0.11f, 0.045f), () => { game.EnterMenu(); Show(Page.Select); });
            }
            else
            {
                // 无尽结束：英灵碑（前 5 名）
                var top = Top5();
                Slab(a, new Vector3(0, -0.02f, 0), new Vector2(0.3f, 0.3f));
                UIKit.Text(a, "英灵碑", new Vector3(0, 0.1f, -0.001f), 0.026f, 0.26f);
                UIKit.Text(a, "本局得分 {0}", new Vector3(0, 0.06f, -0.001f), 0.016f, 0.26f).Set("本局得分 {0}", endlessScore);
                for (int i = 0; i < top.Count; i++)
                {
                    var row = UIKit.Text(a, $"{Roman[i]}   {top[i]}", new Vector3(0, 0.02f - i * 0.03f, -0.001f), 0.015f, 0.2f);
                    if (top[i] == endlessScore && endlessScore > 0) { row.color = new Color(1f, 0.95f, 0.7f); row.Apply(); }
                }
                Tablet.Make(a, "重来", new Vector3(-0.07f, -0.2f, -0.01f), new Vector2(0.11f, 0.045f), StartEndless);
                Tablet.Make(a, "返回", new Vector3(0.07f, -0.2f, -0.01f), new Vector2(0.11f, 0.045f), () => { InEndless = false; game.EnterMenu(); Show(Page.Title); });
            }
            hud.gameObject.SetActive(false);
            StartCoroutine(Rise(pageRoot));
        }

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
