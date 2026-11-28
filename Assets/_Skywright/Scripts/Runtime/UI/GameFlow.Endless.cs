// 无尽模式（11-27 用户：无尽就该一直放下去，放的东西不能和最后一关一样）。
//   一局到底：塔每长过一道刻度（18 cm，之后每 7 cm）就“升一层”——井口后方升起一块名牌“第 N 层 / 新石料：主题名”，
//   金铃三声（和稳住倒计时同一套五声音阶）+ 升层音，井圈刻铭闪亮一下；3.2 秒后名牌沉下。云口同时换一套新石料（Levels.EndlessSeg）。
//   计分 = 最高塔高（厘米）+ 每层 30 + 塔上放稳的金球每颗 20；掉 3 块结束，结算立英灵碑。
using UnityEngine;

namespace Skywright
{
    public partial class GameFlow
    {
        Transform mileRoot; float mileShow, mileAge; int mileTicks;
        /// <summary>升层名牌正在显示（新物件提示让一让，别叠在一起）</summary>
        public bool MilestoneShowing => mileRoot;

        void OnMilestone(int stage)
        {
            if (!InEndless) return;
            endlessStage = stage;
            if (mileRoot) Destroy(mileRoot.gameObject);
            mileRoot = new GameObject("Milestone").transform; mileRoot.SetParent(root, false);
            mileShow = 0; mileAge = 0; mileTicks = 0;
            var pp = P(0f, 0.685f, 0.27f);
            var plate = StoneUI.Stone(mileRoot, "MilePlate", "ui_plate", pp, FaceYaw(pp, 0f, -6f), 1.25f);
            if (plate)
            {
                var t1 = UIKit.Carved(plate.transform, "", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.046f, 0.0006f), 0.022f, 0.27f);
                t1.key = $"第 {stage + 1} 层"; t1.keyEn = $"Tier {stage + 1}"; t1.color = UIKit.InkAccent; t1.Apply();
                var t2 = UIKit.Carved(plate.transform, "", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.017f, 0.0006f), 0.0150f, 0.27f);
                t2.key = "新石料：" + Levels.EndlessTheme(stage, false); t2.keyEn = "New stones: " + Levels.EndlessTheme(stage, true); t2.Apply();
            }
            Sfx.Play2D("endless_layer", 0.8f);
            game.milestoneTime = Time.time;
        }

        void EndlessUpdate()
        {
            if (InEndless && game.state == GameState.Playing)
                endlessScore = Mathf.RoundToInt(game.EndlessBest * 100f) + 30 * game.EndlessStage + 20 * game.GoldPlaced;   // 塔倒了以后分数定格
            if (InEndless && scoreText) { scoreText.Set("本局得分 {0}", endlessScore); bestText.Set("最高 {0}", Mathf.Max(Best(), endlessScore)); }
            if (!mileRoot) return;
            mileAge += Time.deltaTime;
            bool on = mileAge < 3.2f && game.state == GameState.Playing;
            mileShow = Mathf.MoveTowards(mileShow, on ? 1f : 0f, Time.unscaledDeltaTime / 0.5f);
            float e = mileShow * mileShow * (3f - 2f * mileShow);
            mileRoot.localPosition = Vector3.down * 0.10f * (1f - e);
            mileRoot.localScale = Vector3.one * Mathf.Max(0.001f, e);
            // 名牌升起的同时三声金铃（一声比一声高，和稳住倒计时同一套音阶）
            while (mileTicks < 3 && mileAge > 0.15f + 0.22f * mileTicks)
            { Sfx.Play("hit_gold", P(0f, 0.685f, 0.27f), 0.55f, 0.75f * Mathf.Pow(2f, HoldSemi[mileTicks] / 12f)); mileTicks++; }
            if (!on && mileShow <= 0f) { Destroy(mileRoot.gameObject); mileRoot = null; }
        }
    }
}
