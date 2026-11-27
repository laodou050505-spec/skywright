// 第 1 关边玩边学（11-26 用户：开始游戏时要有较完整的玩中学玩法介绍；11-27 用户：玩法和手势要讲清楚、字要好认、要放在好看到的地方）。
//   每一步都等玩家真的做到才往下走（教学不卡人：可选的步骤超时自动跳过）：
//   ① 捏住石块 → ② 拧手腕转石块（三根轴，拧一下转 90°；旁边金色虚影慢慢演示三种拧法）→ ③ 拿到井口正上方（出现落点）
//   → ④ 张开手指放下（井口外张手会悬停）→ ⑤ 目标：叠到罗马柱的高度、稳住 3 秒顶破天花板 → ⑥ 累了戳“暂停”石。
//   教学碑：井口正后方、比桌面高 58 cm 的空中（玩家平视往下约 14°、离眼约 0.75 m，低头看井口时余光里就在上方），
//   不挡左边云口和右边罗马柱；碑面左边一枚金箔线刻手势图示，右边刻标题和说明（字比原来大 1.6 倍）。
//   换步：图示和字先淡出再淡入；碑出现 / 收起都是缓缓升起 / 沉下（凡事有过程，不闪不跳）。
using System.Collections;
using UnityEngine;

namespace Skywright
{
    public class Tutorial : MonoBehaviour
    {
        SkyGame game; GameFlow flow;
        CoverStone stone; LocText title, body;
        Transform icon; Material iconMat;
        Transform ghost; Material ghostMat;
        int step = -1; float stepT, ghostT;
        float hideK;   // 塔达标稳住时教学碑缩回（倒计时在同一位置）
        bool grabbed, dropped, snapped;
        Piece held;
        public bool Running => step >= 0 && step < 99;
        const float S = 1.15f;   // 碑放大：230 × 190 mm → 265 × 218 mm
        static Color Ink => UIKit.Ink;   // 深古铜（全游戏刻字同色）

        public static Tutorial Begin(SkyGame g, GameFlow f, Transform parent, Vector3 pos, Quaternion rot, float delay = 0f)
        {
            var t = new GameObject("Tutorial").AddComponent<Tutorial>(); t.transform.SetParent(parent, false);
            t.game = g; t.flow = f;
            t.stone = StoneUI.Stone(t.transform, "HintStele", "ui_tablet", pos, rot, S);
            if (t.stone)
            {
                // 碑面（模型单位，230 × 190 mm）：左栏 0～80 mm 是手势图示，右栏 84～222 mm 是字
                // 字：深古铜色（11-27：浅金字在米白大理石上看不清），比石件金字深一档
                t.title = UIKit.Carved(t.stone.transform, "", StoneUI.OnFace(t.stone, 0.23f, 0.156f, 0.152f, 0.0006f), 0.021f, 0.132f, TMPro.TextAlignmentOptions.Left);
                t.body = UIKit.Carved(t.stone.transform, "", StoneUI.OnFace(t.stone, 0.23f, 0.156f, 0.080f, 0.0006f), 0.0118f, 0.132f, TMPro.TextAlignmentOptions.Left);
                t.body.tmp.lineSpacing = 22f;
                foreach (var lt in new[] { t.title, t.body }) { lt.color = Ink; lt.Apply(); }
                var A = PropArt.I;
                if (A)
                {
                    // 金箔线刻图示：手势图做成白色蒙版，用发光着色器染成旧金（同石件金字颜色），贴在碑面上
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>()); q.name = "GestureIcon";
                    t.icon = q.transform; t.icon.SetParent(t.stone.transform, false);
                    t.icon.localPosition = StoneUI.OnFace(t.stone, 0.23f, 0.042f, 0.100f, 0.0007f);
                    t.icon.localRotation = Quaternion.Euler(0, 180f, 0);   // Quad 正面朝 −z，石件正面朝 +z：转过来
                    t.icon.localScale = Vector3.one * 0.066f;
                    t.iconMat = A.Glow(Texture2D.whiteTexture, new Color(Ink.r, Ink.g, Ink.b, 1f), 0f);
                    q.GetComponent<Renderer>().sharedMaterial = t.iconMat; q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            g.grabber.onGrabbed += t.OnGrab; g.grabber.onDropped += t.OnDrop; g.grabber.onSnapClick += t.OnSnap;
            t.StartCoroutine(t.Rise(true, delay));
            t.Go(0);
            return t;
        }

        void OnDestroy()
        {
            if (!game || !game.grabber) return;
            game.grabber.onGrabbed -= OnGrab; game.grabber.onDropped -= OnDrop; game.grabber.onSnapClick -= OnSnap;
        }
        void OnGrab(Piece p) { grabbed = true; held = p; }
        void OnDrop(Piece p) { dropped = true; held = null; }
        void OnSnap(Piece p) { snapped = true; }

        enum Ico { Pinch, Twist, Drop, Goal, Tap }
        // 每行 ≤ 11 个汉字、英文 ≤ 22 个字母（碑面右栏宽 144 mm）：自己断行，不让排版把一句话拆碎
        static readonly (string t, string b, Ico i)[] Steps =
        {
            ("捏住石块", "手伸到左边云口，\n拇指和食指指尖\n捏在一起，\n就能拿起石块", Ico.Pinch),
            ("转动石块", "捏着石块拧一下手腕，\n它会自己转 90°。\n左右拧、前后翻、\n水平转都可以；\n手腕回正不会转回去", Ico.Twist),
            ("对准井口", "把石块拿到\n中间井口的正上方，\n塔顶会出现金色落点", Ico.Drop),
            ("放下", "张开手指，石块落下。\n在井口外张手，\n石块会停在半空，\n等你再来捏", Ico.Drop),
            ("目标", "一块块往上叠，\n叠到右边罗马柱的高度；\n塔稳住 3 秒，\n就会顶破天花板", Ico.Goal),
            ("累了就歇一歇", "伸出食指，\n戳一下右边的\n“暂停”石，\n时间会停下来，\n塔也不会倒", Ico.Tap),
        };

        Texture2D IconTex(Ico i)
        {
            var u = UIArt.I; if (!u) return null;
            return i switch { Ico.Pinch => u.tutPinch, Ico.Twist => u.tutTwist, Ico.Drop => u.tutDrop, Ico.Goal => u.tutGoal, _ => u.tutTap };
        }

        void Go(int s)
        {
            step = s; stepT = 0; snapped = false;
            if (flow) flow.HighlightPause(s == 5);   // 讲到暂停：暂停石金字常亮，玩家顺着找到它
            Debug.Log($"[SW] 教学第 {s + 1} 步");
            if (s >= Steps.Length) { StartCoroutine(Finish()); return; }
            StartCoroutine(Swap(Steps[s].t, Steps[s].b, IconTex(Steps[s].i)));
            ShowGhost(s == 1);
        }

        IEnumerator Swap(string t, string b, Texture2D tex)
        {
            if (!title) yield break;
            float a0 = title.tmp.alpha;
            for (float k = 1; k > 0; k -= Time.deltaTime / 0.25f) { float a = Mathf.Min(a0, k); title.tmp.alpha = body.tmp.alpha = a; IconAlpha(a); yield return null; }
            title.Set(t); body.Set(b);
            if (iconMat && tex) iconMat.mainTexture = tex;
            title.tmp.alpha = body.tmp.alpha = 0; IconAlpha(0);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.4f) { title.tmp.alpha = body.tmp.alpha = k; IconAlpha(k); yield return null; }
            title.tmp.alpha = body.tmp.alpha = 1; IconAlpha(1);
        }
        void IconAlpha(float a) { if (!iconMat) return; var c = iconMat.GetColor("_Color"); c.a = a; iconMat.SetColor("_Color", c); }

        IEnumerator Rise(bool up, float delay = 0f)
        {
            if (!stone) yield break;
            var t = stone.transform; var end = t.localPosition; float h = 0.14f;
            if (up) t.localPosition = end + Vector3.down * h;
            if (up && delay > 0) { stone.gameObject.SetActive(false); yield return new WaitForSeconds(delay); stone.gameObject.SetActive(true); }   // 重来时等旧碑沉完（不重叠）
            var from = t.localPosition; var to = up ? end : end + Vector3.down * h;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.7f) { float e = k * k * (3 - 2 * k); t.localPosition = Vector3.Lerp(from, to, e); yield return null; }
            t.localPosition = to;
        }

        IEnumerator Finish()
        {
            step = 99; ShowGhost(false); if (flow) flow.HighlightPause(false);
            yield return Rise(false);
            Destroy(gameObject);
        }

        public void Stop() { if (step != 99) StartCoroutine(Finish()); }
#if UNITY_EDITOR
        public void DebugGo(int s) => Go(s);
#endif

        void Update()
        {
            if (!game || step < 0 || step >= 99) return;
            if (game.state is not (GameState.Playing or GameState.Holding)) { Stop(); return; }
            if (stone)
            {
                hideK = Mathf.MoveTowards(hideK, game.state == GameState.Holding ? 1f : 0f, Time.unscaledDeltaTime / 0.3f);
                float he = hideK * hideK * (3f - 2f * hideK);
                stone.transform.localScale = Vector3.one * S * Mathf.Max(0.001f, 1f - he);
                if (ghost) ghost.gameObject.SetActive(hideK < 0.01f && ghost.gameObject.activeSelf);
            }
            if (game.state == GameState.Holding) return;   // 稳住期间：步骤计时暂停
            stepT += Time.deltaTime;
            switch (step)
            {
                case 0: if (grabbed) Go(1); break;
                case 1:
                    // 转过一次就算学会；15 秒没转（或已经松手）也往下走，不卡人
                    if (snapped || stepT > 15f || (!held && stepT > 1f)) Go(held ? 2 : 3);
                    break;
                case 2: if (game.grabber.Aiming && stepT > 0.6f) Go(3); else if (dropped) Go(4); break;
                case 3: if (dropped) Go(4); break;
                case 4: if (stepT > 10f) Go(5); break;
                case 5: if (stepT > 9f) Go(6); break;
            }
            UpdateGhost();
        }

        // ── 转动演示：手里石块旁边一个金色半透明虚影，按棘轮的样子转：拧一下 → 自己转满 90° → 停一下 → 换下一种拧法 ──
        void ShowGhost(bool on)
        {
            if (!on) { if (ghost) Destroy(ghost.gameObject); ghost = null; return; }
            ghostT = 0;
        }

        void UpdateGhost()
        {
            if (step != 1 || !held || !held.view) { if (ghost) ghost.gameObject.SetActive(false); return; }
            if (!ghost)
            {
                ghost = new GameObject("RotateDemo").transform; ghost.SetParent(transform, false);
                var mf = ghost.gameObject.AddComponent<MeshFilter>(); mf.sharedMesh = held.view.GetComponent<MeshFilter>().sharedMesh;
                var mr = ghost.gameObject.AddComponent<MeshRenderer>();
                var pa = PropArt.I;
                ghostMat = pa ? pa.Glow(Texture2D.whiteTexture, new Color(0.95f, 0.78f, 0.45f, 0.28f), 0.4f) : new Material(held.view.sharedMaterial);
                mr.sharedMaterial = ghostMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ghost.gameObject.SetActive(true);
            ghostT += Time.deltaTime;
            // 周期 9 秒，三段各 3 秒：0～0.25 停 → 0.25～0.55 转满 90°（和真实的自动转一样快）→ 停到 2.4 → 2.4～3.0 淡回原样
            float c = ghostT % 9f; int seg = (int)(c / 3f); float u = c - seg * 3f;
            var cam = game.head ? game.head.transform : null;
            var fwd = cam ? cam.forward : Vector3.forward; fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            var fr = game.tower.Frame; var fx = fr * Vector3.right; var fz = fr * Vector3.forward;
            var axisH = Mathf.Abs(Vector3.Dot(fwd, fx)) > Mathf.Abs(Vector3.Dot(fwd, fz)) ? fx * Mathf.Sign(Vector3.Dot(fwd, fx)) : fz * Mathf.Sign(Vector3.Dot(fwd, fz));
            var axisP = Vector3.Cross(Vector3.up, axisH).normalized;
            var ax = seg == 0 ? axisH : seg == 1 ? axisP : Vector3.up;   // 左右拧 → 前后翻 → 水平转
            float k = Mathf.Clamp01((u - 0.25f) / 0.3f); k = k * k * (3 - 2 * k);
            float back = Mathf.Clamp01((u - 2.4f) / 0.6f); back = back * back * (3 - 2 * back);
            var R = Quaternion.AngleAxis(90f * k * (1 - back), ax);
            // 放在手里石块的右侧 14 cm（玩家视角），绕自己的中心转
            var right = cam ? cam.right : Vector3.right; right.y = 0; right.Normalize();
            var vt = held.view.transform; var center = held.Center + right * 0.14f;
            var off = vt.position - held.Center;
            ghost.SetPositionAndRotation(center + R * off, R * vt.rotation);
            ghost.localScale = vt.lossyScale;
            float a = 0.28f * Mathf.Clamp01(ghostT / 0.6f) * (1f - 0.7f * back);
            if (ghostMat && ghostMat.HasProperty("_Color")) { var col = ghostMat.GetColor("_Color"); col.a = a; ghostMat.SetColor("_Color", col); }
        }
    }
}
