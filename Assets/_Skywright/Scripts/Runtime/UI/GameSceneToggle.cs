// 游戏场景整体进场 / 退场（11-26 用户：封面内容不要和游戏场景同时出现）。
// 场景 = Scenery（井口石台、火盆、罗马柱标尺、善咒徽章）+ SkyBreak（天花板云气、破顶）+ 出块云口（月桂花环和云）+ 塔底平台 + 地面裂纹。
// 退场：各部分围绕井口缩小、往下沉 6 cm（0.8 秒，慢起缓停），粒子停发并清空；进场反过来，粒子按退场前的状态恢复。
// 不改挂载关系（开局时云口用世界坐标定位，父节点若被缩到接近 0，算出的本地坐标会放大上千倍）：
// 两个根节点各自绕井口缩放，云口只缩放自身。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public class GameSceneToggle : MonoBehaviour
    {
        class Part { public Transform t; public Vector3 pos, scale; public bool aroundWell; }
        readonly List<Part> parts = new();
        readonly List<ParticleSystem> wasPlaying = new();
        Vector3 W; float k = 1f, target = 1f, delay;
        public float Amount => k;
        public bool Shown => target > 0.5f;
        public System.Action onShown;   // 完全进场后（例：再开始出块）

        public static GameSceneToggle Build(SkyGame g)
        {
            var s = g.gameObject.AddComponent<GameSceneToggle>();
            s.W = new Vector3(g.wellCenter.x, g.tableTop, g.wellCenter.z);
            foreach (var n in new[] { "Scenery", "SkyBreak" })
            {
                var t = g.transform.Find(n); if (!t) continue;
                s.parts.Add(new Part { t = t, pos = t.position, scale = t.localScale, aroundWell = true });
            }
            if (g.spawner && g.spawner.mouth) s.parts.Add(new Part { t = g.spawner.mouth, scale = g.spawner.mouth.localScale });
            // 塔底平台（太阳纹石台）和地面裂纹：塔底在局内会随塔下沉移动，只缩放、不动位置（不覆盖塔自己的移动）
            foreach (var n in new[] { "TowerBase", "GroundCracks" })
            {
                var t = g.transform.Find(n); if (t) s.parts.Add(new Part { t = t, scale = t.localScale });
            }
            return s;
        }

        public void SetShown(bool on, float delaySec = 0f)
        {
            float tg = on ? 1f : 0f;
            if (Mathf.Approximately(tg, target)) return;
            target = tg; delay = delaySec;
            if (!on)
            {
                // 退场一开始就停掉粒子（云气、火苗、微粒），记下哪些原来在放，进场后恢复
                wasPlaying.Clear();
                foreach (var p in parts)
                    foreach (var ps in p.t.GetComponentsInChildren<ParticleSystem>(true))
                        if (ps.isPlaying) { wasPlaying.Add(ps); ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); }
            }
        }

        void Update()
        {
            if (delay > 0) { delay -= Time.deltaTime; return; }
            if (Mathf.Approximately(k, target)) return;
            if (k <= 0.0001f && target > 0) foreach (var p in parts) p.t.gameObject.SetActive(true);
            k = Mathf.MoveTowards(k, target, Time.deltaTime / 0.8f);
            Apply();
            if (k >= 1f && target >= 1f)
            {
                foreach (var ps in wasPlaying) if (ps) ps.Play(false);
                wasPlaying.Clear();
                onShown?.Invoke(); onShown = null;
            }
            if (k <= 0f) foreach (var p in parts) p.t.gameObject.SetActive(false);
        }

        void Apply()
        {
            float s = k * k * k * (k * (k * 6 - 15) + 10);          // smootherstep
            float sc = Mathf.Max(0.0005f, s);
            foreach (var p in parts)
            {
                if (!p.t) continue;
                p.t.localScale = p.scale * sc;
                if (p.aroundWell) p.t.position = W + (p.pos - W) * sc + Vector3.down * 0.06f * (1 - s);
            }
            if (k >= 1f) foreach (var p in parts) if (p.t) { p.t.localScale = p.scale; if (p.aroundWell) p.t.position = p.pos; }   // 完全进场：精确还原
        }

        /// <summary>立刻设成某个状态（开场时用，不播过程）</summary>
        public void Snap(bool on)
        {
            SetShown(on); k = target; delay = 0;
            Apply();
            foreach (var p in parts) if (p.t) p.t.gameObject.SetActive(on);
        }
    }
}
