// 实物化界面零件（古希腊神话风格，规范第 6 条：忌玻璃卡片 / 发光描边 / 居中堆标签）：
//   LocText —— 刻在石头上的金字（按语言换字体：中文思源宋体、英文 Cinzel），语言切换时自动重画；
//   Tablet —— 大理石小石板按钮：金色细边框 + 金字（+ 可选图标）。看着它或手靠近 = 高亮（边框变亮、石板往外挪 4 mm）；
//             捏 = 按下（石板往里压 6 mm 再弹回 + 铜钟声）。同一时刻只有一个按钮高亮（规范第 4 条）。
//   Slab   —— 不能按的大理石牌（标题、结算、提示）。
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Skywright
{
    public static class UIKit
    {
        static Material marble, marbleDim, goldEdge, goldGlow;
        public static Material Marble
        {
            get
            {
                if (marble) return marble;
                marble = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_UIMarble" };
                marble.SetColor("_BaseColor", new Color(0.93f, 0.9f, 0.84f)); marble.SetFloat("_Smoothness", 0.45f);
                var A = PropArt.I;
                if (A && A.marbleTile) { marble.SetTexture("_BaseMap", A.marbleTile); marble.SetTexture("_BumpMap", A.marbleTileN); marble.EnableKeyword("_NORMALMAP"); marble.SetFloat("_BumpScale", 0.4f); marble.mainTextureScale = new Vector2(0.6f, 0.6f); }
                return marble;
            }
        }
        public static Material MarbleDim { get { if (!marbleDim) { marbleDim = new Material(Marble) { name = "SW_UIMarbleDim" }; marbleDim.SetColor("_BaseColor", new Color(0.55f, 0.53f, 0.5f)); } return marbleDim; } }
        public static Material Gold
        {
            get
            {
                if (goldEdge) return goldEdge;
                goldEdge = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_UIGold" };
                goldEdge.SetColor("_BaseColor", new Color(1f, 0.82f, 0.48f)); goldEdge.SetFloat("_Metallic", 1f); goldEdge.SetFloat("_Smoothness", 0.78f);
                goldEdge.EnableKeyword("_EMISSION"); goldEdge.SetColor("_EmissionColor", Color.black);
                return goldEdge;
            }
        }
        public static Material GoldGlow
        {
            get
            {
                if (goldGlow) return goldGlow;
                goldGlow = new Material(Gold) { name = "SW_UIGoldGlow" }; goldGlow.SetColor("_EmissionColor", new Color(0.9f, 0.6f, 0.22f));
                return goldGlow;
            }
        }

        public static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

    /// <summary>十六芒金太阳（维吉纳太阳，和井口石台的太阳纹同一母题）：选关通关标记。正面朝 -z，厚 thick</summary>
    public static GameObject Sun(Transform parent, string name, Vector3 pos, float radius, float thick, Material m)
    {
        int n = 16; var v = new System.Collections.Generic.List<Vector3>(); var tri = new System.Collections.Generic.List<int>();
        // 前后两面各一圈：0 = 中心，1..2n = 尖 / 凹交替
        for (int side = 0; side < 2; side++)
        {
            float z = side == 0 ? -thick / 2 : thick / 2;
            v.Add(new Vector3(0, 0, z));
            for (int i = 0; i < 2 * n; i++) { float a = Mathf.PI * i / n + Mathf.PI / 2; float r = i % 2 == 0 ? radius : radius * 0.42f; v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); }
        }
        int c0 = 0, c1 = 2 * n + 1;
        for (int i = 0; i < 2 * n; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % (2 * n);
            tri.AddRange(new[] { c0, b, a });                       // 正面（朝 -z）
            tri.AddRange(new[] { c1, c1 + a, c1 + b });             // 背面
            tri.AddRange(new[] { a, b, c1 + b, a, c1 + b, c1 + a });   // 侧边
        }
        var mesh = new Mesh { name = "Sun16" }; mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
        g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    /// <summary>石板上的金字（文字在石板前表面 1 mm 处，朝 -z，也就是朝玩家）</summary>
        public static LocText Text(Transform parent, string zh, Vector3 pos, float size, float width = 0.3f, TextAlignmentOptions align = TextAlignmentOptions.Center, bool brand = false)
        {
            var g = new GameObject("Text"); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
            var t = g.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(width, size * 3f);
            t.alignment = align; t.enableWordWrapping = true; t.overflowMode = TextOverflowModes.Overflow;
            var lt = g.AddComponent<LocText>(); lt.tmp = t; lt.key = zh; lt.size = size; lt.brand = brand; lt.Apply();
            return lt;
        }

        /// <summary>刻在石面上的会变的字（数值、关卡名、分数）：和石件的金箔槽同色的旧金，字内侧一圈暗影 → 看着是凹进去的槽</summary>
        public static LocText Carved(Transform parent, string zh, Vector3 pos, float size, float width = 0.3f, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var lt = Text(parent, zh, pos, size, width, align); lt.carved = true;
            lt.transform.localRotation = Quaternion.Euler(0, 180f, 0);   // 石件正面朝 +z，TMP 的字朝 −z → 转过来，否则从正面看是镜像
            lt.color = Ink; lt.Apply();
            return lt;
        }
        /// <summary>11-27 用户：字色在面板上要好认 → 刻在米白大理石上的字一律深古铜（原来浅金 0.86/0.64/0.30 和石面亮度只差一点）；强调用深朱铜</summary>
        public static readonly Color Ink = new Color(0.46f, 0.29f, 0.09f), InkAccent = new Color(0.60f, 0.19f, 0.06f);

        public static void Carve(TMP_Text t)
        {
            var m = t.fontMaterial;
            m.SetColor("_FaceColor", Color.white);
            bool thin = UIArt.I && t.font == UIArt.I.fontEn;   // 英文罗马碑刻体笔画细，刻在米白石面上发虚 → 加粗
            m.SetFloat("_OutlineWidth", 0.0f); m.SetFloat("_FaceDilate", thin ? 0.24f : 0.05f);
            m.DisableKeyword("BEVEL_ON");
            // 内阴影：槽口上沿挡住光 → 字的上半边内侧暗（光从上方来）
            m.DisableKeyword("UNDERLAY_ON"); m.EnableKeyword("UNDERLAY_INNER");
            m.SetColor("_UnderlayColor", new Color(0.16f, 0.09f, 0.03f, 0.9f));
            m.SetFloat("_UnderlayOffsetX", 0f); m.SetFloat("_UnderlayOffsetY", -0.55f); m.SetFloat("_UnderlayDilate", -0.1f); m.SetFloat("_UnderlaySoftness", 0.35f);
        }

        /// <summary>金字材质：金色字面 + 深铜描边 + 轻微浮雕（TMP 的 Bevel）</summary>
        public static void Engrave(TMP_Text t)
        {
            var m = t.fontMaterial;
            m.SetColor("_FaceColor", new Color(1f, 0.84f, 0.5f));
            m.SetFloat("_OutlineWidth", 0.12f); m.SetColor("_OutlineColor", new Color(0.32f, 0.2f, 0.08f));
            m.EnableKeyword("BEVEL_ON"); m.SetFloat("_Bevel", 0.4f); m.SetFloat("_BevelWidth", 0.2f); m.SetFloat("_BevelOffset", 0f);
            m.SetFloat("_LightAngle", 2.5f); m.SetColor("_SpecularColor", new Color(1f, 0.95f, 0.8f)); m.SetFloat("_SpecularPower", 2.5f); m.SetFloat("_Reflectivity", 10f);
        }
    }

    /// <summary>按语言自动换字和字体</summary>
    public class LocText : MonoBehaviour
    {
        public TextMeshPro tmp; public string key; public float size; public bool brand; public object[] args;
        public string keyEn;   // 直接给好的英文（关卡名这种不在文本表里的）
        public bool carved;    // 刻字（UIKit.Carve）而不是浮金字
        public Color color = new(1f, 0.84f, 0.5f);
        void OnEnable() { Loc.Changed += Apply; if (tmp) Apply(); }
        void OnDisable() { Loc.Changed -= Apply; }
        public void Set(string zh, params object[] a) { key = zh; args = a; Apply(); }
        public void Apply()
        {
            if (!tmp) return;
            var ui = UIArt.I;
            string s = Loc.En && !string.IsNullOrEmpty(keyEn) ? keyEn : (args != null && args.Length > 0 ? Loc.F(key, args) : Loc.T(key));
            bool en = Loc.En;
            if (ui) tmp.font = brand ? (en ? ui.fontBrandEn : ui.fontBrandZh) : (en ? ui.fontEn : ui.fontZh);
            tmp.text = en && !brand ? s.ToUpperInvariant() : s;    // 英文用 Cinzel 全大写（罗马碑刻）
            tmp.fontSize = size * (en && !brand ? 0.82f : 1f) * 10f;   // TMP 3D 文字：fontSize 10 ≈ 1 米字高的 1/10
            tmp.characterSpacing = en && !brand ? (carved ? 3f : 8f) : 2f;   // 11-27：刻在石面上的英文全大写字距收紧（原来 8，一行放不下、单词被挤到下一行）
            tmp.color = color;
            if (carved) UIKit.Carve(tmp); else if (!brand) UIKit.Engrave(tmp);
        }
    }

    /// <summary>大理石小石板按钮</summary>
    public class Tablet : MonoBehaviour
    {
        public static readonly List<Tablet> All = new();
        public System.Action onPress;
        public bool locked, directOnly;
        public bool poke;                            // 可以用食指直接戳（指尖从正面穿过立面 = 按下）
        public Vector2 size;
        public LocText label;
        Transform face; Renderer frameR; Vector3 rest; float hover, press;
        public bool Hovered { get; set; }

        public static Tablet Make(Transform parent, string zh, Vector3 pos, Vector2 size, System.Action onPress, Texture icon = null, float textSize = 0.028f)
        {
            var g = new GameObject("Tablet_" + zh); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
            var t = g.AddComponent<Tablet>(); t.onPress = onPress; t.size = size;
            t.face = new GameObject("face").transform; t.face.SetParent(g.transform, false);
            UIKit.Box(t.face, "stone", new Vector3(0, 0, 0.006f), new Vector3(size.x, size.y, 0.012f), UIKit.Marble);
            // 金色细边框（四条）
            float e = 0.0025f, z = -0.0005f;
            var fr = new GameObject("frame").transform; fr.SetParent(t.face, false);
            UIKit.Box(fr, "t", new Vector3(0, size.y / 2 - 0.006f, z), new Vector3(size.x - 0.012f, e, 0.002f), UIKit.Gold);
            UIKit.Box(fr, "b", new Vector3(0, -size.y / 2 + 0.006f, z), new Vector3(size.x - 0.012f, e, 0.002f), UIKit.Gold);
            UIKit.Box(fr, "l", new Vector3(-size.x / 2 + 0.006f, 0, z), new Vector3(e, size.y - 0.012f, 0.002f), UIKit.Gold);
            UIKit.Box(fr, "r", new Vector3(size.x / 2 - 0.006f, 0, z), new Vector3(e, size.y - 0.012f, 0.002f), UIKit.Gold);
            t.frameR = fr.GetChild(0).GetComponent<Renderer>();
            float tx = 0;
            if (icon)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>()); q.name = "icon";
                q.transform.SetParent(t.face, false); q.transform.localPosition = new Vector3(-size.x / 2 + size.y * 0.55f, 0, -0.001f); q.transform.localScale = Vector3.one * size.y * 0.62f;
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetTexture("_BaseMap", icon); m.SetColor("_BaseColor", new Color(1f, 0.82f, 0.48f));
                m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 0.75f); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON");
                q.GetComponent<Renderer>().sharedMaterial = m;
                tx = size.y * 0.4f;
            }
            if (!string.IsNullOrEmpty(zh)) t.label = UIKit.Text(t.face, zh, new Vector3(tx, 0, -0.0012f), textSize, size.x - 0.02f - tx * 2);
            t.rest = t.face.localPosition;
            All.Add(t);
            return t;
        }

        void OnDestroy() { All.Remove(this); }

        // ── 封面台阶这类自带外观的按钮：只用石板的指点 / 按下逻辑，外观由别的组件读 HoverAmt / PressAmt / HoldAmt 自己画 ──
        public bool customVisual;
        public float HoverAmt => hover; public float PressAmt => Mathf.Max(press, pending * 0.55f);
        /// <summary>12-11 PICO 反馈“按钮太灵敏、容易误触” → 捏住时只是按下去一半（Pending），松开才真正按下；捏住时移开就取消</summary>
        public bool Pending { get; set; }
        float pending;
        public System.Action onLockedPress;          // 锁着时被按（例：无尽的铜封印晃一下）
        // ── 按住才生效（例：退出游戏）：捏住并一直看着 / 靠近，holdSeconds 后才触发；中途松手或移开就慢慢退回 ──
        public float holdSeconds;
        public float HoldAmt { get; private set; }
        bool holding;
        public static Tablet Custom(Transform t, Vector2 size, System.Action onPress)
        {
            var tb = t.gameObject.AddComponent<Tablet>(); tb.customVisual = true; tb.size = size; tb.onPress = onPress;
            All.Add(tb); return tb;
        }

        public void Press()
        {
            if (locked) { Sfx.Play("ui_hover", transform.position, 0.6f, 0.7f); onLockedPress?.Invoke(); return; }
            if (holdSeconds > 0) { holding = true; return; }
            press = 1f; Sfx.Play("ui_confirm", transform.position, 0.8f);
            onPress?.Invoke();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;   // 暂停（timeScale = 0）时按钮照样要有反馈
            hover = Mathf.MoveTowards(hover, Hovered && !locked ? 1f : 0f, dt * 6f);
            press = Mathf.MoveTowards(press, 0f, dt * 4f);
            pending = Mathf.MoveTowards(pending, Pending && !locked ? 1f : 0f, dt * 10f);
            if (holdSeconds > 0)
            {
                var hi = HandInput.Instance;
                bool pinching = UIPointer.MouseHeld || (hi && ((hi.hands[0].tracked && hi.hands[0].pinch) || (hi.hands[1].tracked && hi.hands[1].pinch)));   // 编辑器：按住左键也算捏住
                if (holding && Hovered && pinching)
                {
                    HoldAmt = Mathf.MoveTowards(HoldAmt, 1f, dt / holdSeconds);
                    if (HoldAmt >= 1f) { holding = false; HoldAmt = 0f; press = 1f; Sfx.Play("ui_confirm", transform.position, 0.8f); onPress?.Invoke(); }
                }
                else { holding = false; HoldAmt = Mathf.MoveTowards(HoldAmt, 0f, dt * 2.5f); }
            }
            if (customVisual) return;
            face.localPosition = rest + new Vector3(0, 0, -0.004f * hover + 0.006f * Mathf.Sin(press * Mathf.PI) + 0.004f * pending);
            foreach (Transform c in face.Find("frame")) c.GetComponent<Renderer>().sharedMaterial = hover > 0.5f ? UIKit.GoldGlow : UIKit.Gold;
            var stone = face.Find("stone").GetComponent<Renderer>(); var want = locked ? UIKit.MarbleDim : UIKit.Marble; if (stone.sharedMaterial != want) stone.sharedMaterial = want;
            if (label) label.tmp.alpha = locked ? 0.45f : 1f;
        }
    }

    /// <summary>
    /// 界面指点：每帧选出唯一一个高亮的石板（手靠近优先，其次眼睛 / 头朝向），捏合就按下。
    /// 手在 6 cm 内捏 = 直接按；眼睛看着（≤ 5°，没有眼动时头朝向 ≤ 7°）+ 任一手捏 = 隔空按（局内按钮 directOnly 只能直接按，避免和捏碎块冲突）。
    /// </summary>
    public class UIPointer : MonoBehaviour
    {
        public HandInput input; public Grabber grabber;
        public Tablet Hovered { get; private set; }
        // ── 编辑器鼠标（11-26：用户说鼠标难操作）：鼠标指着哪个按钮就高亮哪个，左键单击按下，按住左键 = 按住类按钮的“捏住” ──
        public static bool MouseOnUI { get; private set; }   // 鼠标指着按钮或正按着按钮（SimHands 据此不让手去捏）
        public static bool MouseHeld { get; private set; }   // 左键在某个按钮上按下后一直按着
        Tablet mouseDownOn;

        /// <summary>鼠标下的按钮：把按钮四个角投到屏幕上，鼠标在这个四边形的包围框里就算指着；重叠时取离镜头最近的</summary>
        public Tablet MouseTablet(Camera cam, Vector2 mp)
        {
            Tablet best = null; float bestD = float.MaxValue;
            foreach (var t in Tablet.All)
            {
                if (!t || !t.isActiveAndEnabled) continue;
                var tr = t.transform; var c = tr.position;
                var ex = tr.right * t.size.x * 0.5f; var ey = tr.up * t.size.y * 0.5f;
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue; bool behind = false;
                foreach (var k in new[] { c + ex + ey, c + ex - ey, c - ex + ey, c - ex - ey })
                {
                    var sp = cam.WorldToScreenPoint(k); if (sp.z <= 0) { behind = true; break; }
                    x0 = Mathf.Min(x0, sp.x); x1 = Mathf.Max(x1, sp.x); y0 = Mathf.Min(y0, sp.y); y1 = Mathf.Max(y1, sp.y);
                }
                if (behind || mp.x < x0 || mp.x > x1 || mp.y < y0 || mp.y > y1) continue;
                float d = Vector3.Distance(cam.transform.position, c);
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        bool MouseUpdate()
        {
            var ms = UnityEngine.InputSystem.Mouse.current;
            if (!HandInput.Sim || SimHands.scripted || ms == null || !input.cam || !Application.isFocused) { MouseOnUI = MouseHeld = false; mouseDownOn = null; return false; }
            var mp = ms.position.ReadValue();
            var hit = ms.rightButton.isPressed ? null : MouseTablet(input.cam, mp);   // 右键转头时不选按钮
            if (ms.leftButton.wasPressedThisFrame && hit) { mouseDownOn = hit; hit.Press(); }
            if (!ms.leftButton.isPressed) mouseDownOn = null;
            MouseHeld = mouseDownOn && mouseDownOn == hit;
            MouseOnUI = hit || mouseDownOn;
            foreach (var t in Tablet.All) if (t) t.Hovered = t == hit;
            if (hit != Hovered && hit) Sfx.Play("ui_hover", hit.transform.position, 0.35f);
            Hovered = hit;
            return true;   // 编辑器手动模式：只用鼠标指点（不再用镜头正中当注视，否则屏幕中间的按钮会莫名其妙亮起来）
        }

        // ── 食指戳（11-26 晚，用户：暂停可以直接点吗）：指尖先到过按钮正前方 6 mm 外（就绪）→ 再碰到立面 = 按下；
        //    按完要先缩回 2 cm 才能再按；从侧面横扫进来（没在正前方就绪过）不算 ──
        readonly Tablet[] pokeOn = new Tablet[2]; readonly bool[] pokeReady = new bool[2];
        Tablet PokeUpdate()
        {
            Tablet near = null; float nearD = float.MaxValue;
            for (int s = 0; s < 2; s++)
            {
                var h = input.hands[s];
                if (!h.tracked || (grabber && grabber.Held(s))) { pokeOn[s] = null; continue; }   // 拿着碎块的手不算
                Tablet hit = null; float hd = 0f;
                foreach (var t in Tablet.All)
                {
                    if (!t || !t.poke || !t.isActiveAndEnabled) continue;
                    var tr = t.transform; var v = h.indexTip - tr.position;
                    float d = Vector3.Dot(v, tr.forward), x = Vector3.Dot(v, tr.right), y = Vector3.Dot(v, tr.up);   // forward = 立面朝外（朝玩家）
                    if (Mathf.Abs(x) > t.size.x * 0.5f + 0.015f || Mathf.Abs(y) > t.size.y * 0.5f + 0.015f || d < -0.04f || d > 0.06f) continue;
                    hit = t; hd = d; break;
                }
                if (hit && hd < nearD) { nearD = hd; near = hit; }
                if (hit != pokeOn[s]) pokeReady[s] = false;                      // 换了按钮 / 离开：重新就绪
                if (hit && hd > 0.006f && (hd > 0.02f || pokeReady[s] || pokeOn[s] != hit)) pokeReady[s] = true;
                if (hit && pokeReady[s] && hd <= 0f) { hit.Press(); pokeReady[s] = false; }
                pokeOn[s] = hit;
            }
            return near;
        }

        // ── 12-11 PICO 测试反馈“按钮点击有时过于灵敏、容易误触” ──
        //   ① 视线扫过不算：眼睛 / 头朝向要在同一个按钮上停留 DwellSec 才算选中（手伸到按钮 6 cm 内是“直接指”，不用等）；
        //   ② 捏住 ≠ 按下：捏住时按钮只下沉一半、亮一圈（Pending），松开时还对着它才真正按下；捏着移开 / 换了按钮 = 取消；
        //   ③ 刚放下石块的 0.6 秒里，这只手的隔空捏不算（放块时手指还没张开 / 再捏一下，最容易误按到结算按钮）。
        //   按住类按钮（退出游戏）照旧：捏住开始计时，满了才触发。
        const float DwellSec = 0.25f, DropCooldown = 0.6f;
        Tablet gazeOn; float gazeT;
        readonly Tablet[] armed = new Tablet[2]; readonly bool[] armedDirect = new bool[2];
        readonly bool[] wasHeld = new bool[2]; readonly float[] coolUntil = new float[2];

        void Update()
        {
            if (!input) return;
            for (int s = 0; s < 2; s++) { bool held = grabber && grabber.Held(s); if (wasHeld[s] && !held) coolUntil[s] = Time.unscaledTime + DropCooldown; wasHeld[s] = held; }
            if (MouseUpdate()) { ClearArmed(); return; }
            var poked = PokeUpdate();
            Tablet best = null; float bestS = float.MaxValue; bool bestDirect = false;
            if (poked) { best = poked; bestS = -1f; bestDirect = true; }   // 指尖在可戳按钮前面：它优先高亮
            Tablet gazeBest = null; float gazeS = float.MaxValue;
            foreach (var t in Tablet.All)
            {
                if (!t || !t.isActiveAndEnabled) continue;
                var c = t.transform.position;
                for (int s = 0; s < 2; s++)
                {
                    var h = input.hands[s]; if (!h.tracked) continue;
                    float d = Vector3.Distance(h.pinchPoint, c) - Mathf.Max(t.size.x, t.size.y) * 0.4f;
                    if (d < 0.06f && d < bestS) { bestS = d; best = t; bestDirect = true; }
                }
                if (!t.directOnly)
                {
                    // 眼睛和头的朝向都算、取更对得准的那个（眼动校准偏了、或读不到眼动时，转头对准也能选中）；容差 6° / 8°
                    var g = input.Gaze; float half = Mathf.Rad2Deg * Mathf.Atan2(Mathf.Max(t.size.x, t.size.y) * 0.5f, Vector3.Distance(g.origin, c));
                    float ang = Vector3.Angle(g.direction, c - g.origin) - half, lim = input.EyeTracked ? 6f : 8f;
                    if (input.cam)
                    {
                        var hr = input.cam.transform; float ah = Vector3.Angle(hr.forward, c - hr.position) - half;
                        if (ah - 8f < ang - lim) { ang = ah; lim = 8f; }
                    }
                    if (ang < lim && ang < gazeS) { gazeS = ang; gazeBest = t; }
                }
            }
            // 视线选中要停留：换了按钮就重新计时；捏着的那个按钮不受停留限制（捏住后视线小抖动不取消）
            if (gazeBest != gazeOn) { gazeOn = gazeBest; gazeT = 0f; } else gazeT += Time.unscaledDeltaTime;
            bool gazeReady = gazeOn && (gazeT >= DwellSec || gazeOn == armed[0] || gazeOn == armed[1]);
            if (!bestDirect && gazeReady) best = gazeOn;
            foreach (var t in Tablet.All) if (t) t.Hovered = t == best;
            if (best != Hovered && best) Sfx.Play("ui_hover", best.transform.position, 0.35f);
            Hovered = best;
            for (int s = 0; s < 2; s++)
            {
                var h = input.hands[s];
                // 已经捏住某个按钮：松开 → 还对着它就按下；捏着移开 / 手跟丢 → 取消
                if (armed[s])
                {
                    var a = armed[s];
                    bool still = a && a.isActiveAndEnabled && (best == a || (armedDirect[s] && h.tracked && Vector3.Distance(h.pinchPoint, a.transform.position) - Mathf.Max(a.size.x, a.size.y) * 0.4f < 0.09f));
                    if (!still || !h.tracked) { Disarm(s); continue; }
                    if (!h.pinch) { Disarm(s); a.Press(); return; }
                    continue;
                }
                if (!best || !input.pinchDown[s] || !h.tracked || (grabber && grabber.Held(s))) continue;
                bool near = Vector3.Distance(h.pinchPoint, best.transform.position) - Mathf.Max(best.size.x, best.size.y) * 0.4f < 0.06f;
                if (!near && (best.directOnly || Time.unscaledTime < coolUntil[s])) continue;
                if (best.holdSeconds > 0) { best.Press(); return; }   // 按住类：捏住就开始计时
                armed[s] = best; armedDirect[s] = near; best.Pending = true;
                Sfx.Play("ui_hover", best.transform.position, 0.45f, 0.8f);   // 捏住：低一点的一声“嗒”（松开才是确认音）
            }
        }
        void Disarm(int s) { if (armed[s] && armed[s] != armed[1 - s]) armed[s].Pending = false; armed[s] = null; }
        void ClearArmed() { Disarm(0); Disarm(1); }
    }
}
