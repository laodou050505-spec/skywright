// 新东西第一次出现时的提示（11-27 用户：凡是新出现的东西都要有提示；之前除了第 1 关教学，后面的冰 / 风 / 琥珀 / 云石 / 铁 / 弹簧 / 金球 / 善咒 / 块数上限 / 固定顺序都没有说明）。
//   和第 1 关教学碑同一块碑、同一个位置（井口正后方空中）：左栏是图示（材质类 = 这种块的真实小模型慢慢转；善咒 = 三枚符文；其他 = 金箔线刻图示），右栏刻标题和说明。
//   每条只提示一次（存档 sw_intro_<键>）；显示 9 秒，玩家做到了相关动作（放下这种块 / 施咒 / 风停）提前 3 秒后收起；塔达标稳住时缩回；一次一条，其余排队。
//   第 9 关（块数上限）另在云口下方立一块小名牌，一直刻着“还剩 N 块”。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public class IntroHints : MonoBehaviour
    {
        SkyGame game; GameFlow flow;
        Vector3 pos; Quaternion rot;
        class Item { public bool hasMat; public Mat matKind; public bool repeat; public string key, title, body; public object[] args; public Texture2D icon; public Mesh mesh; public Material mat; public bool glyphs; public System.Func<bool> done; }
        readonly List<Item> queue = new();
        Item cur; CoverStone stone; LocText title, body; Transform leftRoot; Material iconMat;
        float shownT, showK, hideK; bool leaving;
        const float S = 1.15f;
        static readonly Color Ink = new Color(0.46f, 0.29f, 0.09f);
        // 计数名牌（块数上限的关）
        CoverStone countPlate; LocText countText; int lastCount = -2;

        public static IntroHints Build(SkyGame g, GameFlow f, Transform parent, Vector3 pos, Quaternion rot)
        {
            var h = new GameObject("IntroHints").AddComponent<IntroHints>(); h.transform.SetParent(parent, false);
            h.game = g; h.flow = f; h.pos = pos; h.rot = rot;
            g.onLevelStarted += h.OnLevelStarted;
            return h;
        }

        public static bool Seen(string key) => PlayerPrefs.GetInt("sw_intro_" + key, 0) == 1;
        static void MarkSeen(string key) { PlayerPrefs.SetInt("sw_intro_" + key, 1); PlayerPrefs.Save(); }
        bool Queued(string key) { if (cur != null && cur.key == key) return true; foreach (var q in queue) if (q.key == key) return true; return false; }
        void Enqueue(Item it, bool front = false) { if (Seen(it.key) || Queued(it.key)) return; if (front) queue.Insert(0, it); else queue.Add(it); }

        void OnLevelStarted()
        {
            // 换关：没显示完的提示收掉（存档里记的是“显示过”，没显示完的下次还会出）
            queue.Clear(); if (cur != null) leaving = true;
            var lv = game.Level; if (lv == null) return;
            // 连输两次后这一局放宽：每次都提示（不记“看过”），玩家知道不是自己变强了
            if (game.Eased) { var e = new Item { key = "eased", title = "再试一次", body = "这一层放宽了一些：\n目标矮了一成，\n还多给一枚\n雪花符文", glyphs = true, repeat = true }; queue.Insert(0, e); }
            if (lv.wind && !game.Endless) Enqueue(new Item { key = "freeze", title = "雪花符文", body = "罗马柱前亮着\n一枚雪花符文；\n捏一下，塔顶会动的\n块就被冻住。\n起风前用最好", glyphs = true, done = () => game.spells && !game.spells.AnyReady });
            if (lv.pieceLimit > 0) Enqueue(new Item { key = "limit", title = "精打细算", body = "这一层只有 {0} 块，\n云口下面刻着\n还剩几块；\n每一块都要放稳", args = new object[] { lv.pieceLimit }, icon = UIArt.I ? UIArt.I.tutLimit : null });
            if (lv.fixedSequence != null) Enqueue(new Item { key = "order", title = "定数", body = "这一层出块顺序固定；\n看云口旁的预告块，\n提前想好放哪", icon = UIArt.I ? UIArt.I.tutOrder : null });
            lastCount = -2;
        }

        Item MatItem(Piece p)
        {
            string k = "mat_" + p.mat, t, b;
            switch (p.mat)
            {
                case Mat.Ice: t = "冰块"; b = "冰块很滑，\n放在平的地方，\n别压在斜面上"; break;
                case Mat.Glue: t = "琥珀块"; b = "琥珀块落下一秒后，\n会粘住碰到的块；\n压在晃的地方，\n塔就稳了"; break;
                case Mat.Balloon: t = "云石"; b = "云石很轻，\n会慢慢往上浮；\n放在塔的上面，\n别垫在底下"; break;
                case Mat.Iron: t = "铁块"; b = "铁块很重，\n放在塔的下面，\n塔就更稳"; break;
                case Mat.Spring: t = "弹簧块"; b = "弹簧块会把\n落在它上面的块\n弹起来；\n别往它上面放"; break;
                case Mat.Gold: t = "金球"; b = "把金球放稳，\n就攒下一份能量；\n罗马柱前的符文\n会亮起来"; break;
                default: return null;
            }
            var mr = p.view ? p.view.GetComponent<MeshRenderer>() : null; var mf = p.view ? p.view.GetComponent<MeshFilter>() : null;
            var m = p.mat; int serial = p.serial;
            return new Item { key = k, title = t, body = b, mesh = mf ? mf.sharedMesh : null, mat = mr ? mr.sharedMaterial : null, hasMat = true, matKind = m,
                                done = () => { foreach (var x in game.tower.pieces) if (x && x.mat == m && x.state is PieceState.Placed or PieceState.Frozen) return true; return false; } };
        }

        void Update()
        {
            if (!game) return;
            bool playing = game.state is GameState.Playing or GameState.Holding;
            // ── 触发 ──
            if (playing)
            {
                var sp = game.spawner;
                if (sp && sp.current && sp.current.state == PieceState.Waiting && !Seen("mat_" + sp.current.mat)) { var it = MatItem(sp.current); if (it != null) Enqueue(it); }
                var w = game.wind;
                if (w && w.Warning && !Seen("wind")) { Enqueue(new Item { key = "wind", title = "起风了", body = "风纹从哪边来，\n风就往哪边吹；\n起风时先别放块，\n等风停了再放", icon = UIArt.I ? UIArt.I.tutWind : null, done = () => !w.Active }, true); if (cur != null && cur.key != "wind") leaving = true; }
                if (game.spells && game.spells.charges > 0 && !Seen("spells")) Enqueue(new Item { key = "spells", title = "善咒", body = "捏一下亮起的符文：\n雪花冻住晃的块，\n铅垂扶正歪的块，\n箭头换掉这一块", glyphs = true, done = () => game.spells.charges == 0 });
            }
            else if (cur != null && !leaving) leaving = true;
            // ── 显示 ──
            if (cur == null && queue.Count > 0 && playing && game.state == GameState.Playing && !(flow && flow.TutorialRunning)) Show(queue[0]);
            if (cur != null)
            {
                shownT += Time.deltaTime;
                if (!leaving && (shownT > (cur.key is "spells" or "freeze" ? 12f : 9f) || (shownT > 5f && cur.done != null && cur.done()))) leaving = true;
                showK = Mathf.MoveTowards(showK, leaving ? 0f : 1f, Time.unscaledDeltaTime / 0.6f);
                hideK = Mathf.MoveTowards(hideK, game.state == GameState.Holding ? 1f : 0f, Time.unscaledDeltaTime / 0.3f);
                float e = showK * showK * (3f - 2f * showK), he = hideK * hideK * (3f - 2f * hideK);
                if (stone)
                {
                    stone.transform.position = pos + Vector3.down * 0.14f * (1f - e);
                    stone.transform.localScale = Vector3.one * S * Mathf.Max(0.001f, (leaving ? 1f : Mathf.Min(1f, 0.2f + e)) * (1f - he));
                }
                if (leftRoot && cur.mesh) leftRoot.Rotate(Vector3.up, 30f * Time.deltaTime, Space.Self);   // 小模型慢慢转
                if (leaving && showK <= 0f) { if (stone) Destroy(stone.gameObject); stone = null; cur = null; }
            }
            UpdateCounter();
        }

        void Show(Item it)
        {
            queue.Remove(it); cur = it; shownT = 0; showK = 0; leaving = false; if (!it.repeat) MarkSeen(it.key);
            Sfx.Play("rune_ready", pos, 0.45f, 0.85f);   // 轻轻一声，提示有新东西
            stone = StoneUI.Stone(transform, "IntroStele", "ui_tablet", pos, rot, S);
            if (!stone) return;
            title = UIKit.Carved(stone.transform, it.title, StoneUI.OnFace(stone, 0.23f, 0.156f, 0.152f, 0.0006f), 0.021f, 0.132f, TMPro.TextAlignmentOptions.Left);
            body = UIKit.Carved(stone.transform, it.body, StoneUI.OnFace(stone, 0.23f, 0.156f, 0.080f, 0.0006f), 0.0118f, 0.132f, TMPro.TextAlignmentOptions.Left);
            body.tmp.lineSpacing = 22f;
            if (it.args != null) body.Set(it.body, it.args);
            foreach (var lt in new[] { title, body }) { lt.color = Ink; lt.Apply(); }
            var A = PropArt.I;
            var c = StoneUI.OnFace(stone, 0.23f, 0.042f, 0.100f, 0.0007f);
            if (it.mesh && it.mat)
            {
                // 真实小模型：放在左栏前面 4 cm，缩到 6 cm 见方，慢慢转
                leftRoot = new GameObject("Mini").transform; leftRoot.SetParent(stone.transform, false);
                leftRoot.localPosition = c + new Vector3(-0.008f, 0, 0.028f);   // 往右栏收一点（本地 −x = 玩家看来往右），不探出碑的左缘
                var b = it.mesh.bounds; float k = 0.042f / Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));   // 最长边 4.2 cm：在左栏里，不伸出碑外、不压字
                var g = new GameObject("mesh"); g.transform.SetParent(leftRoot, false); g.transform.localScale = Vector3.one * k; g.transform.localPosition = -b.center * k;
                g.AddComponent<MeshFilter>().sharedMesh = it.mesh; var gr = g.AddComponent<MeshRenderer>(); gr.sharedMaterial = it.mat; gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // 不在碑面上投大影子
                if (it.hasMat) PieceArt.ApplyTint(gr, it.matKind);   // 冰 / 琥珀 / 弹簧…的颜色是单独染的（和云口里那块一样）
                leftRoot.localRotation = Quaternion.Euler(-18f, 30f, 0);
            }
            else if (it.glyphs && A)
            {
                Texture2D[] tex = it.key is "freeze" or "eased" ? new[] { A.glyphFreeze } : new[] { A.glyphFreeze, A.glyphStraighten, A.glyphSwap };
                for (int i = 0; i < tex.Length; i++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "Glyph" + i;
                    q.transform.SetParent(stone.transform, false);
                    float dy = tex.Length == 1 ? 0f : (1 - i) * 0.048f;
                    q.transform.localPosition = c + new Vector3(0, dy, 0); q.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                    q.transform.localScale = Vector3.one * (tex.Length == 1 ? 0.07f : 0.044f);
                    // 符文贴图是“R = 笔画、G = 光晕”的数据图（透明度全是 1）→ 必须用符文着色器画（11-27：用发光着色器画成了黑绿方块）
                    var m = new Material(A.rune) { mainTexture = tex[i] };
                    m.SetColor("_Color", new Color(Ink.r, Ink.g, Ink.b, 1f) * 1.6f); m.SetColor("_Halo", new Color(0.55f, 0.38f, 0.16f, 1f));
                    m.SetFloat("_Glow", 1f); m.SetFloat("_Flow", 0f);
                    q.GetComponent<Renderer>().sharedMaterial = m;
                }
            }
            else if (it.icon && A)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "Icon";
                q.transform.SetParent(stone.transform, false); q.transform.localPosition = c; q.transform.localRotation = Quaternion.Euler(0, 180f, 0); q.transform.localScale = Vector3.one * 0.066f;
                q.GetComponent<Renderer>().sharedMaterial = A.Glow(it.icon, new Color(Ink.r, Ink.g, Ink.b, 1f), 0f);
            }
            Debug.Log("[SW] 新东西提示：" + it.key);
        }

        void UpdateCounter()
        {
            var lv = game.Level; var sp = game.spawner;
            bool want = lv != null && lv.pieceLimit > 0 && game.state is GameState.Playing or GameState.Holding && sp && sp.mouth;
            if (!want) { if (countPlate) { Destroy(countPlate.gameObject); countPlate = null; } return; }
            if (!countPlate)
            {
                // 云口朝玩家一侧、托块花环的正前下方 11 cm（11-27 巡检：放在正下方会插进花环和等着的块）
                var to = game.head.transform.position - sp.mouth.position; to.y = 0;
                var p = sp.mouth.position + to.normalized * 0.11f + Vector3.down * 0.10f;
                countPlate = StoneUI.Stone(transform, "CountPlate", "ui_plate", p, Quaternion.LookRotation(to.normalized, Vector3.up) * Quaternion.Euler(-10f, 0, 0), 0.55f);
                if (!countPlate) return;
                countText = UIKit.Carved(countPlate.transform, "", StoneUI.OnFace(countPlate, 0.29f, 0.145f, 0.034f, 0.0006f), 0.034f, 0.27f);
                countText.color = Ink; countText.Apply(); lastCount = -2;
            }
            int n = sp.Remaining + (sp.current && sp.current.state != PieceState.Held ? 1 : 0);
            if (n != lastCount && countText) { lastCount = n; countText.Set("还剩 {0} 块", n); if (n <= 3) { countText.color = UIKit.InkAccent; countText.Apply(); } }
        }
    }
}
