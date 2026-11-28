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
        // 11-28 用户：天冠离天花板太近、又是平片，碰到天花板被一刀切 → 一看就是贴图。天冠降到天花板下 16 cm（太阳 + 光晕都碰不到天花板平面），
        //   光晕 / 拖尾在离天花板 10 cm 内渐隐；收尾先收拢到洞口里面再从洞中间升上去（不穿天花板平面）；太阳做成有棱的立体金星
        const float CrownBelowCeil = 0.16f, SpiralR = 0.30f, SunR = 0.045f;   // 盘旋半径避开巨柱（柱 0.167 m + 柱头涡卷）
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
            // 十二枚先在天花板下收拢到洞口里面（半径 0.81 → 0.22，前 45%），再从洞中间升进天光、越升越小（后 55%）：全程不碰天花板平面
            StartCoroutine(Ramp(k =>
            {
                float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k / 0.45f)), b = Mathf.SmoothStep(0, 1, Mathf.Clamp01((k - 0.45f) / 0.55f));
                crown.position = c0 + Vector3.up * (CrownBelowCeil + 0.45f) * b;
                crown.localScale = new Vector3(Mathf.Lerp(1f, 0.27f, a) * Mathf.Lerp(1f, 0.4f, b), 1f, Mathf.Lerp(1f, 0.27f, a) * Mathf.Lerp(1f, 0.4f, b));
                foreach (var s in suns) if (s) s.localScale = Vector3.one * Mathf.Max(0.001f, 1 - b * b * b);
            }, 5.0f));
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
                UIKit.Carved(plate.transform, "十二层都已登顶，天穹从此落在你的柱上", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.046f, 0.0006f), 0.0135f, 0.27f);
                var u = UIKit.Carved(plate.transform, "无尽之塔已经开启", StoneUI.OnFace(plate, 0.29f, 0.145f, 0.017f, 0.0006f), 0.0125f, 0.27f);
                u.color = UIKit.InkAccent; u.Apply();
                StartCoroutine(RiseFrom(plate.transform, 0.9f));
            }
            yield return new WaitForSeconds(1.6f);
            // 两级台阶：无尽 / 返回（和平常结算同一位置）
            var steps = new GameObject("EndingSteps").transform; steps.SetParent(pageRoot, false);
            (string key, System.Action act)[] acts = { ("ui_endless2", StartEndless), ("ui_back_step", () => { game.EnterMenu(); Show(Page.Title); }) };
            for (int i = 0; i < acts.Length; i++)
            {
                var p = StackStep(i);
                StoneUI.Button(steps, "Btn" + i, acts[i].key, p, FaceYaw(p, StackYaw[i]), acts[i].act);
            }
            StartCoroutine(Rise(steps));
            inEnding = false;
        }

        /// <summary>一枚金太阳：十六芒金片（自发光）+ 柔光晕 + 拖一串金色微粒</summary>
        Transform MakeSun(Transform parent, Material mat, PropArt A, int i)
        {
            var t = new GameObject("Sun" + (i + 1)).transform; t.SetParent(parent, false);
            t.position = W + Vector3.up * 0.03f; t.localScale = Vector3.one * 0.001f;
            Sun3D(t, mat);
            if (!A) return t;
            // 光晕 / 拖尾：离天花板 10 cm 内渐隐（SW_Glow 的 _CeilY / _CeilSoft），永远不会被天花板平面切出直边
            Material Soft(Material m) { m.SetFloat("_CeilY", game.ceiling - 0.01f); m.SetFloat("_CeilSoft", 0.10f); return m; }
            var halo = Scenery.MakeParticles("halo", t, Soft(A.Glow(A.mist, new Color(1.5f, 0.95f, 0.45f, 0.5f), 1f)), 1);
            var hm = halo.main; hm.startLifetime = 1e6f; hm.startSpeed = 0f; hm.startSize = 0.20f; hm.loop = false; hm.duration = 1f;
            var he = halo.emission; he.rateOverTime = 0; he.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var hs = halo.shape; hs.enabled = false;
            halo.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard; halo.Play();
            var trail = Scenery.MakeParticles("trail", t, Soft(A.Glow(A.spark ? A.spark : A.mist, new Color(1.6f, 1.05f, 0.5f, 0.85f), 1f)), 120);
            var tm = trail.main; tm.simulationSpace = ParticleSystemSimulationSpace.World; tm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            tm.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.007f); tm.startSpeed = 0.01f;
            var te = trail.emission; te.rateOverTime = 0; te.rateOverDistance = 70f;
            var ts = trail.shape; ts.shapeType = ParticleSystemShapeType.Sphere; ts.radius = 0.008f;
            Scenery.FadeInOut(trail, 0.2f);
            trail.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard; trail.Play();
            return t;
        }

        /// <summary>立体金星（11-28）：十六芒，每道光芒是有棱的金片——中心隆起 1.6 cm、芒尖和芒间凹处在边上，每个三角面独立法线（转动时棱面明暗交替），
        ///   正反两面都隆起，从侧面看是一枚扁的金星而不是一张纸</summary>
        void Sun3D(Transform parent, Material mat)
        {
            const int n = 16; float apex = 0.016f, rim = 0.004f;
            var v = new List<Vector3>(); var tri = new List<int>();
            Vector3 Rim(int i, float z) { float a = Mathf.PI * i / n + Mathf.PI / 2; float r = i % 2 == 0 ? SunR : SunR * 0.42f; return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z); }
            for (int side = 0; side < 2; side++)
            {
                float sz = side == 0 ? -1f : 1f; var c = new Vector3(0, 0, sz * apex);
                for (int i = 0; i < 2 * n; i++)
                {
                    var a = Rim(i, sz * rim); var b = Rim((i + 1) % (2 * n), sz * rim);
                    int k = v.Count; v.Add(c); v.Add(a); v.Add(b);
                    if (side == 0) tri.AddRange(new[] { k, k + 2, k + 1 }); else tri.AddRange(new[] { k, k + 1, k + 2 });
                }
            }
            for (int i = 0; i < 2 * n; i++)   // 侧边一圈
            {
                var a0 = Rim(i, -rim); var b0 = Rim((i + 1) % (2 * n), -rim); var a1 = Rim(i, rim); var b1 = Rim((i + 1) % (2 * n), rim);
                int k = v.Count; v.Add(a0); v.Add(b0); v.Add(b1); v.Add(a1);
                tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = "SW_Sun3D" }; mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var g = new GameObject("disc"); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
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
