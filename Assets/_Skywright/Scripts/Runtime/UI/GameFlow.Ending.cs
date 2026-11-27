// 小结局「天冠」（11-26 晚，用户：游戏的小结局做好了吗）：第 12 关登顶 → 不弹普通结算，播一段约 30 秒的收尾（预告 → 发生 → 收尾）：
//   预告（0～4 秒）：局内曲淡到标题曲（首尾呼应）；井口升起金色光尘；云口收起；洞里的星夜暗下去 → 换成金色穹顶油画亮起（天亮了）
//   发生（4～20 秒）：十二枚金色十六芒太阳（十二层）一枚接一枚从井口绕巨柱盘旋升起，贴着天花板绕破洞排成一圈“天冠”
//                    （11-27 逐帧自查：原来绕塔排在天花板下 40 cm、半径 22 cm，被破顶巨柱挡掉大半、太阳也太小 → 改成绕洞口一圈，和通关后封面那圈同一造型），
//                    每到位一枚响一声金铃、音高沿五声音阶一级级升高；洞口跟着慢慢扩大；到齐后天冠转动、变亮，天穹合唱
//   收尾（20～32 秒）：天冠升进洞口、融进天光；“天穹已筑成”残碑从洞边顺着天光降到左前方，名牌刻尾声；右前方升起“无尽 / 返回”
//   回到封面：无尽台阶上的铜封印裂开掉落、露出底下的金太阳（CoverStone.BreakSeal）；之后封面破洞边上一直留着这圈十二枚金太阳
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public partial class GameFlow
    {
        bool inEnding; Vector3 mouthScale0; bool mouthHidden;
        public bool InEnding => inEnding;
        const float CrownBelowCeil = 0.04f, SpiralR = 0.30f, SunR = 0.045f;   // 天冠贴天花板下 4 cm；盘旋半径避开巨柱（柱 0.167 m + 柱头涡卷）
        float crownR;                                                           // 天冠半径 = 扩大后的洞口 + 8 cm

        IEnumerator Ending()
        {
            inEnding = true;
            var A = PropArt.I; var sb = game.GetComponent<SkyBreak>();
            if (pageRoot) StartCoroutine(Sink(pageRoot));
            page = Page.Result; pageRoot = new GameObject("Page_Ending").transform; pageRoot.SetParent(root, false);
            var fx = new GameObject("EndingFx").transform; fx.SetParent(pageRoot, false);
            float ceilY = game.ceiling;
            // ── 预告 ──
            Sfx.Music("music_title", 0.75f);
            if (game.spawner && game.spawner.mouth)
            {
                mouthScale0 = game.spawner.mouth.localScale; mouthHidden = true; StartCoroutine(ScaleTo(game.spawner.mouth, Vector3.zero, 1.6f));
                // 云口的云气粒子在世界坐标里飘，缩放管不到：停止发射、让已有的自然散掉（11-27 逐帧自查：残留的云团叠在结局碑上）
                foreach (var ps in game.spawner.mouth.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            ParticleSystem motes = null;
            if (A)
            {
                motes = Scenery.MakeParticles("RisingMotes", fx, A.Glow(A.spark ? A.spark : A.mist, new Color(1.6f, 1.1f, 0.55f, 0.9f), 1f), 160);
                motes.transform.position = W + Vector3.up * 0.03f;
                var m = motes.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
                var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.17f; sh.radiusThickness = 0.3f; sh.rotation = new Vector3(-90, 0, 0);
                var em = motes.emission; em.rateOverTime = 0f;
                var no = motes.noise; no.enabled = true; no.strength = 0.03f; no.frequency = 0.8f;
                Scenery.FadeInOut(motes, 0.3f);
                motes.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
                motes.Play();
                StartCoroutine(Ramp(k => { var e = motes.emission; e.rateOverTime = 26f * k; }, 2.5f));
            }
            if (sb) StartCoroutine(sb.EndingDawn());
            if (HandInput.Sim) SimHands.Guide((new Vector3(W.x, ceilY - CrownBelowCeil, W.z) - game.head.transform.position).normalized, 0.9f);
            yield return new WaitForSeconds(4f);
            // ── 发生：十二枚金太阳 ──
            var sunMat = new Material(UIKit.Gold) { name = "SW_EndingSun" };
            sunMat.EnableKeyword("_EMISSION"); sunMat.SetColor("_EmissionColor", new Color(1.1f, 0.68f, 0.26f)); sunMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            var crown = new GameObject("Crown").transform; crown.SetParent(fx, false); crown.position = new Vector3(W.x, ceilY - CrownBelowCeil, W.z);
            crownR = (sb ? sb.holeRadius * 1.22f : 0.7f) + 0.08f;
            int[] semis = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24, 26 };   // 五声音阶一级级往上
            var suns = new List<Transform>();
            if (sb) StartCoroutine(Ramp(k => sb.holeScale = 1f + 0.22f * Mathf.SmoothStep(0, 1, k), 14f));
            for (int i = 0; i < 12; i++)
            {
                var s = MakeSun(crown, sunMat, A, i); suns.Add(s);
                StartCoroutine(SunRise(s, crown, i, semis[i]));
                yield return new WaitForSeconds(1.05f);
            }
            yield return new WaitForSeconds(3.8f);   // 最后一枚升 3.6 秒
            // 十二枚到齐：天冠缓缓转一点、亮起来，天穹合唱
            Sfx.Play2D("sky_open", 0.5f);
            StartCoroutine(Ramp(k => { crown.localRotation = Quaternion.Euler(0, 40f * Mathf.SmoothStep(0, 1, k), 0); sunMat.SetColor("_EmissionColor", new Color(1.1f, 0.68f, 0.26f) * (1f + 0.8f * k)); }, 3f));
            yield return new WaitForSeconds(3.2f);
            // ── 收尾：天冠升进洞口、融进天光 ──
            Vector3 c0 = crown.position;
            // 十二枚一起往洞中心收拢、升进洞里，汇进油画中央那团光
            StartCoroutine(Ramp(k => { float e = k * k * (3 - 2 * k); crown.position = c0 + Vector3.up * 0.55f * e; crown.localScale = Vector3.one * Mathf.Lerp(1f, 0.12f, e); foreach (var s in suns) if (s) s.localScale = Vector3.one * Mathf.Max(0.001f, 1 - e * e * e); }, 4.5f));
            if (motes) StartCoroutine(Ramp(k => { var e = motes.emission; e.rateOverTime = 26f * (1 - k); }, 3f));
            yield return new WaitForSeconds(2.4f);
            // 结局碑：从洞边顺着天光降到左前方（云口原来的位置，已收起）
            var sp = P(-0.37f, 0.50f, -0.20f);   // 左前方，离巨柱远一点（下降时不从柱子后面经过）
            var st = StoneUI.Stone(pageRoot, "EndingStele", "ui_title_ending", sp, FaceYaw(sp, 7f, -6f));
            if (st)
            {
                var from = new Vector3(sp.x, ceilY - 0.12f, sp.z); var rot = st.transform.rotation;   // 从正上方直接降下（在玩家和巨柱之间）
                st.transform.position = from;
                StartCoroutine(Ramp(k => { float e = Mathf.SmoothStep(0, 1, k); if (!st) return; st.transform.position = Vector3.Lerp(from, sp, e); st.transform.rotation = rot * Quaternion.Euler(0, 24f * (1 - e), 0); st.baseGlow = Mathf.Lerp(0.6f, 0.22f, e); }, 5f));
                if (HandInput.Sim) SimHands.Guide((sp - game.head.transform.position).normalized, 0.6f);
            }
            yield return new WaitForSeconds(5.1f);
            Sfx.Play("hit_stone_1", sp, 0.45f, 0.8f);   // 落定：轻轻一声
            // 名牌：尾声
            var pp = P(-0.345f, 0.385f, -0.25f);
            var plate = StoneUI.Stone(pageRoot, "EndingPlate", "ui_plate", pp, FaceYaw(pp, 6f, -9f));
            if (plate)
            {
                UIKit.Carved(plate.transform, "十二层都已登顶，天穹从此落在你的柱上", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.045f, 0.0006f), 0.0125f, 0.27f);
                var u = UIKit.Carved(plate.transform, "无尽之塔已经开启", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.016f, 0.0006f), 0.0105f, 0.27f);
                u.color = new Color(0.95f, 0.74f, 0.36f); u.Apply();
                StartCoroutine(RiseFrom(plate.transform, 0.9f));
            }
            yield return new WaitForSeconds(1.6f);
            // 两级台阶：无尽 / 返回（和平常结算同一位置）
            var steps = new GameObject("EndingSteps").transform; steps.SetParent(pageRoot, false);
            (string key, System.Action act)[] acts = { ("ui_endless2", StartEndless), ("ui_back_step", () => { game.EnterMenu(); Show(Page.Title); }) };
            float[] dx = { 0f, 0.01f }, yaw = { -2f, 1.5f };
            for (int i = 0; i < acts.Length; i++)
            {
                var p = P(0.17f + dx[i], 0.26f + 0.08f * i, -0.33f + 0.07f * i);
                StoneUI.Button(steps, "Btn" + i, acts[i].key, p, FaceYaw(p, yaw[i]), acts[i].act);
            }
            StartCoroutine(Rise(steps));
            inEnding = false;
        }

        /// <summary>一枚金太阳：十六芒金片（自发光）+ 柔光晕 + 拖一串金色微粒</summary>
        Transform MakeSun(Transform parent, Material mat, PropArt A, int i)
        {
            var t = new GameObject("Sun" + (i + 1)).transform; t.SetParent(parent, false);
            t.position = W + Vector3.up * 0.03f; t.localScale = Vector3.one * 0.001f;
            UIKit.Sun(t, "disc", Vector3.zero, SunR, 0.006f, mat);
            if (!A) return t;
            var halo = Scenery.MakeParticles("halo", t, A.Glow(A.mist, new Color(1.5f, 0.95f, 0.45f, 0.5f), 1f), 1);
            var hm = halo.main; hm.startLifetime = 1e6f; hm.startSpeed = 0f; hm.startSize = 0.20f; hm.loop = false; hm.duration = 1f;
            var he = halo.emission; he.rateOverTime = 0; he.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var hs = halo.shape; hs.enabled = false;
            halo.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard; halo.Play();
            var trail = Scenery.MakeParticles("trail", t, A.Glow(A.spark ? A.spark : A.mist, new Color(1.6f, 1.05f, 0.5f, 0.85f), 1f), 120);
            var tm = trail.main; tm.simulationSpace = ParticleSystemSimulationSpace.World; tm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            tm.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.007f); tm.startSpeed = 0.01f;
            var te = trail.emission; te.rateOverTime = 0; te.rateOverDistance = 70f;
            var ts = trail.shape; ts.shapeType = ParticleSystemShapeType.Sphere; ts.radius = 0.008f;
            Scenery.FadeInOut(trail, 0.2f);
            trail.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard; trail.Play();
            return t;
        }

        /// <summary>从井口盘旋 1.1 圈升到天冠上的位置（3 秒，缓起缓停），到位响一声金铃；之后一直正对玩家、慢慢自转</summary>
        IEnumerator SunRise(Transform s, Transform crown, int i, int semi)
        {
            float a1 = i * 30f * Mathf.Deg2Rad;
            Vector3 start = W + Vector3.up * 0.03f;
            const float T = 3.6f; float t = 0;
            while (t < T && s)
            {
                t += Time.deltaTime; float k = Mathf.Clamp01(t / T), e = k * k * (3 - 2 * k);
                // 盘旋 1.1 圈；半径到最后才外扩（升过头顶以后才往外走，不从玩家脸边擦过）
                float ang = a1 - (1 - e) * 2.2f * Mathf.PI, r = Mathf.Lerp(SpiralR, crownR, e * e * e);
                var c = Vector3.Lerp(start, crown.position, e);
                s.position = c + new Vector3(Mathf.Cos(ang) * r, 0, Mathf.Sin(ang) * r);
                s.localScale = Vector3.one * Mathf.Lerp(0.35f, 1f, Mathf.Min(1f, k * 2.5f));
                FaceSun(s, i); yield return null;
            }
            if (!s) yield break;
            s.localPosition = new Vector3(Mathf.Cos(a1) * crownR, 0, Mathf.Sin(a1) * crownR);
            Sfx.Play("hit_gold", s.position, 0.5f, 0.6f * Mathf.Pow(2f, semi / 12f));
            while (s) { FaceSun(s, i); yield return null; }
        }
        void FaceSun(Transform s, int i)
        {
            var cam = game.head.transform.position;
            s.rotation = Quaternion.LookRotation(s.position - cam, Vector3.up) * Quaternion.Euler(0, 0, Time.time * 18f + i * 15f);
        }

        IEnumerator Ramp(System.Action<float> f, float dur)
        {
            for (float t = 0; t < dur; t += Time.deltaTime) { f(Mathf.Clamp01(t / dur)); yield return null; }
            f(1f);
        }
        IEnumerator ScaleTo(Transform t, Vector3 to, float dur)
        {
            if (!t) yield break;
            var from = t.localScale;
            for (float k = 0; k < 1 && t; k += Time.deltaTime / dur) { t.localScale = Vector3.Lerp(from, to, k * k * (3 - 2 * k)); yield return null; }
            if (t) t.localScale = to;
        }
        IEnumerator RiseFrom(Transform t, float dur)
        {
            var end = t.localPosition; var from = end + Vector3.down * 0.08f;
            for (float k = 0; k < 1 && t; k += Time.deltaTime / dur) { t.localPosition = Vector3.Lerp(from, end, Mathf.SmoothStep(0, 1, k)); yield return null; }
            if (t) t.localPosition = end;
        }
        /// <summary>结局收起的云口：下一局开始时还原（直接从结局进无尽也要还原）</summary>
        void RestoreMouth()
        {
            if (!mouthHidden || !game.spawner || !game.spawner.mouth) return;
            mouthHidden = false; StartCoroutine(ScaleTo(game.spawner.mouth, mouthScale0, 0.8f));
            foreach (var ps in game.spawner.mouth.GetComponentsInChildren<ParticleSystem>()) ps.Play(true);
        }
        public void DebugEnding() => StartCoroutine(Ending());
        /// <summary>教学讲到暂停时：暂停石金字常亮（不闪）</summary>
        public void HighlightPause(bool on) { if (pauseStone) pauseStone.baseGlow = on ? 0.4f : 0f; }
    }
}
