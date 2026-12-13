// 金球与善咒（方案第 6 节）：有善咒的关卡里，每放稳一颗金球攒一份能量（最多 3 份）。
// 有能量时，标尺罗马柱前面悬着的三枚大理石符文徽章亮起；捏住其中一枚就施放那种咒，消耗一份能量：
//   冻结：最上面 3 块会动的块立刻并进塔身（不会再晃）；
//   扶正：会动的块在 1.2 秒内慢慢转回最近的直角朝向；
//   换块：云口当前这块换成下一块。
// 能量份数 = 柱础前面三颗金钉亮几颗。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public enum Spell { Freeze, Straighten, Swap }

    public class Spells : MonoBehaviour
    {
        public SkyGame game;
        public int charges;
        public const int MaxCharges = 3;
        readonly HashSet<int> counted = new();
        readonly Transform[] medals = new Transform[3];
        readonly Material[] glyphMats = new Material[3];
        readonly Material[] pipMats = new Material[3];
        float[] glow = new float[3];
        readonly float[] offer = new float[3];   // 12-12：0 = 挂在罗马柱上，1 = 飘到右手边“递给玩家”
        readonly Vector3[] home = new Vector3[3];
        GameTuning G => GameTuning.I;
        public bool Enabled => game && game.Level != null && (game.Level.goldSpells || game.Level.wind);
        bool GoldLevel => game && game.Level != null && game.Level.goldSpells;
        /// <summary>11-27 降难度：有风的关卡开局送一次“冻结”（不用金球攒）。第 4 关第一次起风时手里就有防风工具</summary>
        public int freeFreeze;
        public bool CanCast(Spell sp) => charges > 0 || (sp == Spell.Freeze && freeFreeze > 0);
        public bool AnyReady => charges > 0 || freeFreeze > 0;

        public void Build(SkyGame g, Transform rulerRoot)
        {
            game = g;
            var A = PropArt.I; if (!A || !rulerRoot) return;
            Texture2D[] tex = { A.glyphFreeze, A.glyphStraighten, A.glyphSwap };
            var marble = new Material(Shader.Find("Universal Render Pipeline/Lit")); marble.SetColor("_BaseColor", new Color(0.93f, 0.9f, 0.84f)); marble.SetFloat("_Smoothness", 0.5f);
            if (A.marbleTile) { marble.SetTexture("_BaseMap", A.marbleTile); marble.mainTextureScale = new Vector2(0.3f, 0.3f); }
            var gold = Scenery.I ? Scenery.I.gold : marble;
            for (int i = 0; i < 3; i++)
            {
                // 徽章：悬在罗马柱朝玩家那一侧，从下往上 12 / 19 / 26 cm（站着伸手正好够到）
                var m = new GameObject("Rune_" + (Spell)i).transform; m.SetParent(rulerRoot, false);
                m.localPosition = new Vector3(0, 0.12f + i * 0.07f, -0.075f); 
                var disc = new GameObject("disc"); disc.transform.SetParent(m, false);
                disc.AddComponent<MeshFilter>().sharedMesh = Medal(0.024f, 0.007f); disc.AddComponent<MeshRenderer>().sharedMaterial = marble;
                var rim = new GameObject("rim"); rim.transform.SetParent(m, false);
                rim.AddComponent<MeshFilter>().sharedMesh = SkyBreak.ColumnMesh(0.0255f, 0.0072f, -0.0002f, 0, 0, 0); rim.AddComponent<MeshRenderer>().sharedMaterial = gold;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "glyph";
                q.transform.SetParent(m, false); q.transform.localPosition = new Vector3(0, 0.0075f, 0); q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = Vector3.one * 0.038f;
                glyphMats[i] = new Material(A.rune) { mainTexture = tex[i] }; glyphMats[i].SetFloat("_Glow", 0.12f); glyphMats[i].SetFloat("_Flow", 0f);
                q.GetComponent<Renderer>().sharedMaterial = glyphMats[i];
                medals[i] = m; home[i] = m.localPosition;
                // 能量金钉（柱础前面一排）
                var pip = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(pip.GetComponent<Collider>()); pip.name = "Charge" + i;
                pip.transform.SetParent(rulerRoot, false); pip.transform.localPosition = new Vector3(-0.016f + i * 0.016f, 0.02f, -0.058f); pip.transform.localScale = Vector3.one * 0.008f;
                pipMats[i] = new Material(Shader.Find("Universal Render Pipeline/Lit")); pipMats[i].SetColor("_BaseColor", new Color(0.55f, 0.45f, 0.3f)); pipMats[i].SetFloat("_Metallic", 1f); pipMats[i].SetFloat("_Smoothness", 0.7f);
                pipMats[i].EnableKeyword("_EMISSION");
                pip.GetComponent<Renderer>().sharedMaterial = pipMats[i];
            }
            SetVisible(false);
        }

        void SetVisible(bool on)
        {
            // 没有金球的有风关卡：只露出冻结那一枚符文，不显示能量金钉
            for (int i = 0; i < 3; i++) { var m = medals[i]; bool v = on && (GoldLevel || i == 0); if (m && m.gameObject.activeSelf != v) m.gameObject.SetActive(v); }
            bool pips = on && GoldLevel;
            if (medals[0]) foreach (Transform c in medals[0].parent) if (c.name.StartsWith("Charge") && c.gameObject.activeSelf != pips) c.gameObject.SetActive(pips);
        }

        public void ResetLevel() { charges = 0; counted.Clear(); freeFreeze = game && game.Level != null && game.Level.wind && !game.Endless ? 1 : 0; }
        public bool ShowFreeze => freeFreeze > 0;

        void Update()
        {
            if (!game) return;
            bool en = Enabled; SetVisible(en);
            if (!en) return;
            // 攒能量：金球放稳（或已并进塔身）一次算一份
            foreach (var p in game.tower.pieces)
                if (p && p.mat == Mat.Gold && p.state is PieceState.Placed or PieceState.Frozen && counted.Add(p.serial) && charges < MaxCharges)
                { charges++; Sfx.Play("rune_ready", medals[0] ? medals[0].position : p.Center, 0.8f); Debug.Log($"[SW] 金球放稳：能量 {charges}"); }
            float dt = Time.deltaTime;
            for (int i = 0; i < 3; i++)
            {
                if (!medals[i]) continue;
                bool ready = charges > 0 || (i == 0 && freeFreeze > 0);
                float target = ready ? 1.1f + 0.15f * Mathf.Sin(Time.time * 1.4f + i) : 0.12f;
                glow[i] = Mathf.MoveTowards(glow[i], target, dt * 1.5f);
                glyphMats[i].SetFloat("_Glow", glow[i]);
                pipMats[i].SetColor("_EmissionColor", i < charges ? new Color(1.6f, 1.05f, 0.4f) : Color.black);
                // 12-12 能用的符文从柱身飘出来，停在右手边、视线下方（往玩家这边 12 cm、往塔那边 7 cm），上下轻轻浮动；
                // 用掉 / 没能量就慢慢飘回柱子上。看到“东西飘到手边”就知道可以伸手捏
                bool live = game.state is GameState.Playing or GameState.Holding && !game.Paused;
                offer[i] = Mathf.MoveTowards(offer[i], ready && live ? 1f : 0f, dt * (ready ? 0.9f : 1.6f));
                float e = offer[i] * offer[i] * (3f - 2f * offer[i]);
                var away = new Vector3(-0.07f, 0.03f - i * 0.005f, -0.12f) + Vector3.up * (0.006f * Mathf.Sin(Time.time * 1.7f + i * 2.1f));
                medals[i].localPosition = home[i] + away * e + new Vector3(0, 0.025f * Mathf.Sin(e * Mathf.PI), 0);
                // 徽章正对玩家（圆饼法线 = 本地 y 朝向玩家，符文的“上”= 本地 z 朝世界上方）
                var cam = Camera.main; if (cam) { var to = cam.transform.position - medals[i].position; to.y = 0; if (to.sqrMagnitude > 1e-4f) medals[i].rotation = Quaternion.LookRotation(Vector3.up, to.normalized); }
            }
            // 捏徽章施法（只在有能量、局内时）
            var input = game.input;
            if (!AnyReady || !input || game.state is not (GameState.Playing or GameState.Holding)) return;
            for (int s = 0; s < 2; s++)
            {
                if (!input.pinchDown[s] || !input.hands[s].tracked || game.grabber.Held(s)) continue;
                for (int i = 0; i < 3; i++)
                    if (medals[i] && medals[i].gameObject.activeInHierarchy && Vector3.Distance(input.hands[s].pinchPoint, medals[i].position) < 0.045f) { Cast((Spell)i); return; }
            }
        }

        public bool Cast(Spell sp)
        {
            if (!CanCast(sp)) return false;
            bool ok = sp switch
            {
                Spell.Freeze => game.tower.FreezeTop(3) > 0,
                Spell.Straighten => game.tower.Straighten(),
                Spell.Swap => game.spawner.SwapCurrent(),
                _ => false,
            };
            if (!ok) return false;
            if (sp == Spell.Freeze && freeFreeze > 0) freeFreeze--; else charges--;   // 先用送的那次冻结
            Sfx.Play("spell_cast", medals[(int)sp] ? medals[(int)sp].position : game.tower.Center, 0.9f);
            glow[(int)sp] = 3f;
            Debug.Log($"[SW] 善咒：{sp}，剩余能量 {charges}");
            return true;
        }

        static Mesh Medal(float r, float h)
        {
            // 圆饼（上下两个面 + 侧面），轴向 = y
            var top = Scenery.Lathe("SW_MedalTop", new[] { new Vector2(0.0001f, h), new Vector2(r, h) }, 40, Vector3.up, 1, false);
            var side = SkyBreak.ColumnMesh(r, h, 0, 0, 0, 0);
            var ci = new CombineInstance[] { new() { mesh = top, transform = Matrix4x4.identity }, new() { mesh = side, transform = Matrix4x4.identity } };
            var m = new Mesh { name = "SW_Medal" }; m.CombineMeshes(ci, true, true); return m;
        }
    }
}
