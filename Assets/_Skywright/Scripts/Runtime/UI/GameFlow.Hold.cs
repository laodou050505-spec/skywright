// 达标后的“稳住”倒计时（11-27 用户：达标后不让继续放、要有视觉和声音反馈、玩家放完会觉得奇怪的地方加 3 秒倒计时，样式要贴合游戏）。
//   井口正后方升起三级刻罗马数字的小石阶 Ⅲ Ⅱ Ⅰ（和选关同一套石件），上面一块名牌刻“已到天顶   稳住三息，先别放块”；
//   达标那一刻 Ⅲ 亮，塔不晃时第 1 秒 Ⅱ 亮、第 2 秒 Ⅰ 亮，第 3 秒破顶（三级都亮着停一秒，读起来是“三、二、一”）；每级缓缓亮起（0.35 秒，不闪）+ 一声金铃（一声比一声高）；塔在晃时倒计时停住，名牌改成“塔在晃，等它停下”；
//   三级都亮 → 破顶，石阶带着亮着的金字沉下去；塔掉回目标以下 → 石阶沉下，恢复正常。
using UnityEngine;

namespace Skywright
{
    public partial class GameFlow
    {
        Transform holdRoot; CoverStone[] holdStones; LocText holdT1, holdT2; float holdShow; int holdTicks; bool holdLastSteady = true;
        Vector3 holdHome; float holdDelay;
        static readonly int[] HoldSemi = { 0, 4, 7 };

        void BuildHold()
        {
            holdRoot = new GameObject("HoldCountdown").transform; holdRoot.SetParent(root, false);
            holdHome = Vector3.zero; holdTicks = 0; holdLastSteady = true;
            holdStones = new CoverStone[3];
            string[] keys = { "ui_tier3", "ui_tier2", "ui_tier1" };   // Ⅲ Ⅱ Ⅰ（从左往右读就是倒数）
            for (int i = 0; i < 3; i++)
            {
                var p = P((i - 1) * 0.19f, 0.545f + 0.012f * i, 0.26f);
                var st = StoneUI.Stone(holdRoot, "Count" + (3 - i), keys[i], p, FaceYaw(p), 1.65f);   // 石阶 17 cm 宽、罗马数字 33 mm 高（离眼约 0.8 m）
                if (!st) continue;
                st.dimGold = true; st.baseGlow = 0f;
                holdStones[i] = st;
            }
            var pp = P(0f, 0.685f, 0.27f);
            var plate = StoneUI.Stone(holdRoot, "HoldPlate", "ui_plate", pp, FaceYaw(pp, 0f, -6f), 1.25f);
            if (plate)
            {
                holdT1 = UIKit.Carved(plate.transform, "已到天顶", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.046f, 0.0006f), 0.022f, 0.27f);
                holdT2 = UIKit.Carved(plate.transform, "稳住三息，先别放块", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.017f, 0.0006f), 0.0150f, 0.27f);
            }
        }

        // ── 封顶提示（12-12）：到顶、金柱头送出来的时候，井口后方升起名牌“封顶 / 把金色柱头放到塔顶”，放稳后收起（接着是 Ⅲ Ⅱ Ⅰ 倒计时）──
        Transform crownRoot; float crownShow;
        void CrownUpdate()
        {
            bool on = game.Crowning && game.state == GameState.Playing;
            if (on && !crownRoot)
            {
                crownRoot = new GameObject("CrownPlate").transform; crownRoot.SetParent(root, false); crownShow = 0f;
                var pp = P(0f, 0.685f, 0.27f);
                var plate = StoneUI.Stone(crownRoot, "Plate", "ui_plate", pp, FaceYaw(pp, 0f, -6f), 1.25f);
                if (plate)
                {
                    var t1 = UIKit.Carved(plate.transform, "封顶", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.046f, 0.0006f), 0.022f, 0.27f); t1.color = UIKit.InkAccent; t1.Apply();
                    UIKit.Carved(plate.transform, "把金色柱头放到塔顶", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.017f, 0.0006f), 0.0150f, 0.27f);
                }
            }
            if (!crownRoot) return;
            crownShow = Mathf.MoveTowards(crownShow, on ? 1f : 0f, Time.unscaledDeltaTime / 0.5f);
            float e = crownShow * crownShow * (3f - 2f * crownShow);
            crownRoot.localPosition = Vector3.down * 0.10f * (1f - e); crownRoot.localScale = Vector3.one * Mathf.Max(0.001f, e);
            if (!on && crownShow <= 0f) { Destroy(crownRoot.gameObject); crownRoot = null; }
        }
        public bool CrownShowing => crownRoot;

        void HoldUpdate()
        {
            CrownUpdate();
            bool on = game.state == GameState.Holding;
            if (on && !holdRoot) { BuildHold(); holdDelay = tutorial && tutorial.Running ? 0.3f : 0f; }   // 第 1 关：等教学碑缩完再升起（同一个位置，不重叠）
            if (!holdRoot) return;
            if (on && (holdDelay -= Time.unscaledDeltaTime) > 0f) { holdRoot.localScale = Vector3.one * 0.001f; return; }
            holdShow = Mathf.MoveTowards(holdShow, on ? 1f : 0f, Time.unscaledDeltaTime / 0.5f);
            float e = holdShow * holdShow * (3f - 2f * holdShow);
            holdRoot.localPosition = holdHome + Vector3.down * 0.10f * (1f - e);
            holdRoot.localScale = Vector3.one * Mathf.Max(0.001f, e);
            if (!on)
            {
                if (holdShow <= 0f) { Destroy(holdRoot.gameObject); holdRoot = null; }
                return;   // 收起时保持当时的亮度（破顶时三级亮着沉下去）
            }
            float per = Mathf.Max(0.1f, GameTuning.I.holdSeconds / 3f);
            for (int i = 0; i < 3; i++)
            {
                var st = holdStones[i]; if (!st) continue;
                float k = Mathf.Clamp01((game.hold - i * per) / 0.35f);   // 第 i 秒开始缓缓亮（0.35 秒亮满）
                st.baseGlow = 0.9f * k; st.dimGold = k < 0.5f;
            }
            int ticks = Mathf.Clamp(Mathf.FloorToInt(game.hold / per + 1e-3f) + 1, 0, 3);   // 达标那一刻就是第一声
            while (holdTicks < ticks) { Sfx.Play("hit_gold", holdStones[holdTicks] ? holdStones[holdTicks].transform.position : W, 0.55f, 0.75f * Mathf.Pow(2f, HoldSemi[holdTicks] / 12f)); holdTicks++; }
            if (game.HoldSteady != holdLastSteady && holdT2)
            {
                holdLastSteady = game.HoldSteady;
                holdT2.Set(game.HoldSteady ? "稳住三息，先别放块" : "塔在晃，等它停下");
            }
        }
    }
}
