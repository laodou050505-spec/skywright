// 局内手感反馈（12-12，用户：看哪里能更好玩、交互别反直觉）：
//   ① 放得准（严丝合缝）：石块落下后没滑没翻，而且和下面那块“对齐”（两个方向上都有一条边或中线对得上，差 ≤ 5 mm）
//      → 接缝处沿底边一圈金色火花 + 金铃；连续放准，金铃一声比一声高（五声音阶）；连续三块放准，送一次冻结（有善咒的关卡）。
//      放歪 / 滑了 → 连击断掉（不惩罚）。第一块放在井台上不算。
//   ② 悬停的云托：在井口外松手，石块会停在半空 —— 底下托起一小团云，看得出是“被云接住了”，再捏起来云就散了。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public class PlayFeedback : MonoBehaviour
    {
        SkyGame game;
        public int Streak { get; private set; }
        /// <summary>这一局放准了几块（结算 / 调试用）</summary>
        public int PerfectCount { get; private set; }
        ParticleSystem sparks;
        readonly Dictionary<Piece, ParticleSystem> clouds = new();
        static readonly int[] Penta = { 0, 2, 4, 7, 9, 12, 14, 16, 19 };

        public static PlayFeedback Attach(SkyGame g)
        {
            var f = g.gameObject.AddComponent<PlayFeedback>(); f.game = g;
            g.tower.onSettled += f.Judge;
            g.grabber.onHovered += f.OnHover;
            g.onLevelStarted += () => { f.Streak = 0; f.PerfectCount = 0; };
            return f;
        }

        void Start()
        {
            var A = PropArt.I; if (!A) return;
            var go = new GameObject("PerfectSparks"); go.transform.SetParent(transform, false);
            sparks = go.AddComponent<ParticleSystem>(); sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = sparks.main; m.loop = false; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 400; m.startLifetime = 0.5f; m.startSize = 0.008f;
            var e = sparks.emission; e.rateOverTime = 0; var sh = sparks.shape; sh.enabled = false;
            var col = sparks.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0), new GradientColorKey(new Color(1f, 0.6f, 0.2f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = A.Glow(A.spark ? A.spark : A.mist, new Color(2.2f, 1.5f, 0.6f, 1f), 1f); r.renderMode = ParticleSystemRenderMode.Billboard;
            sparks.Play();
        }

        // ── ① 放得准 ──
        void Judge(Piece p)
        {
            if (!p || game.state is not (GameState.Playing or GameState.Holding)) return;
            var t = game.tower; var inv = Quaternion.Inverse(t.Frame);
            // 落下后滑了 / 翻了：不算准，连击断
            bool clean = (p.transform.position - p.dropPos).sqrMagnitude < 0.006f * 0.006f && Quaternion.Angle(p.transform.rotation, p.dropRot) < 3f;
            var (mn, mx) = Foot(p, inv, t.Center);
            float bottom = p.WorldBounds().min.y;
            // 底下托着它的那块：顶面贴着它底面（6 mm 内）、水平有重叠，取重叠最大的
            Piece below = null; float bestArea = 0f; Vector2 bmn = default, bmx = default;
            foreach (var q in t.pieces)
            {
                if (!q || q == p || q.state is not (PieceState.Placed or PieceState.Frozen)) continue;
                if (Mathf.Abs(q.WorldBounds().max.y - bottom) > 0.006f) continue;
                var (qn, qx) = Foot(q, inv, t.Center);
                float ox = Mathf.Min(mx.x, qx.x) - Mathf.Max(mn.x, qn.x), oz = Mathf.Min(mx.y, qx.y) - Mathf.Max(mn.y, qn.y);
                if (ox <= 0 || oz <= 0 || ox * oz <= bestArea) continue;
                bestArea = ox * oz; below = q; bmn = qn; bmx = qx;
            }
            if (!below) return;   // 第一块放在井台上：不判
            bool Aligned(float a0, float a1, float b0, float b1) => Mathf.Abs(a0 - b0) <= 0.005f || Mathf.Abs(a1 - b1) <= 0.005f || Mathf.Abs((a0 + a1) - (b0 + b1)) * 0.5f <= 0.005f;
            bool perfect = clean && Aligned(mn.x, mx.x, bmn.x, bmx.x) && Aligned(mn.y, mx.y, bmn.y, bmx.y);
            if (!perfect) { Streak = 0; return; }
            Streak++; PerfectCount++;
            // 金色火花沿底边一圈
            if (sparks)
            {
                var b = p.WorldBounds(); float y = b.min.y + 0.002f;
                Vector3 W(float x, float z) => t.Center + t.Frame * new Vector3(x, 0, z) + Vector3.up * (y - t.Center.y);
                var corners = new[] { W(mn.x, mn.y), W(mx.x, mn.y), W(mx.x, mx.y), W(mn.x, mx.y) };
                for (int k = 0; k < 4; k++)
                    for (int i = 0; i < 12; i++)
                    {
                        var at = Vector3.Lerp(corners[k], corners[(k + 1) % 4], (i + Random.value) / 12f);
                        var ep = new ParticleSystem.EmitParams { position = at, velocity = (at - b.center).normalized * 0.05f + Vector3.up * 0.04f, startSize = Random.Range(0.004f, 0.009f), startLifetime = Random.Range(0.35f, 0.6f) };
                        sparks.Emit(ep, 1);
                    }
            }
            Sfx.Play("hit_gold", p.Center, 0.55f, 0.8f * Mathf.Pow(2f, Penta[Mathf.Min(Streak - 1, Penta.Length - 1)] / 12f));
            if (Streak % 3 == 0 && game.spells && game.spells.Enabled && !game.Endless)
            {
                game.spells.freeFreeze++;
                Sfx.Play("rune_ready", p.Center, 0.7f);
                Debug.Log($"[SW] 连续放准 {Streak} 块：送一次冻结");
            }
        }

        /// <summary>石块底面在塔格子坐标里的水平范围（x, z）</summary>
        static (Vector2, Vector2) Foot(Piece p, Quaternion inv, Vector3 c)
        {
            var s = p.def.size * Grid.U;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var w = p.transform.TransformPoint(new Vector3((i & 1) * s.x, ((i >> 1) & 1) * s.y, ((i >> 2) & 1) * s.z));
                var l = inv * (w - c);
                x0 = Mathf.Min(x0, l.x); x1 = Mathf.Max(x1, l.x); z0 = Mathf.Min(z0, l.z); z1 = Mathf.Max(z1, l.z);
            }
            return (new Vector2(x0, z0), new Vector2(x1, z1));
        }

        // ── ② 悬停的云托 ──
        void OnHover(Piece p)
        {
            if (!p || clouds.ContainsKey(p)) return;
            var A = PropArt.I; if (!A) return;
            var go = new GameObject("HoverCloud"); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 40; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.003f, 0.01f); m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f); m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var e = ps.emission; e.rateOverTime = 14f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.03f; sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0, 1) }); col.color = gr;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = A.Cloud(A.cloudWisps ? A.cloudWisps : A.dustAtlas ? A.dustAtlas : A.mist, new Color(1f, 1f, 1f, 0.55f), 0.1f);
            if (A.cloudWisps) Scenery.CloudSheet(ps, 2, 0, 3);
            ps.Play(); clouds[p] = ps;
            Sfx.Play("release", p.Center, 0.2f, 1.4f);
        }

        void LateUpdate()
        {
            if (clouds.Count == 0) return;
            List<Piece> gone = null;
            foreach (var kv in clouds)
            {
                var p = kv.Key; var ps = kv.Value;
                if (!ps) { (gone ??= new()).Add(p); continue; }
                if (!p || p.state != PieceState.Hover)
                {
                    // 捏起来 / 消失了：云停止冒、剩下的慢慢散掉
                    var e = ps.emission; e.rateOverTime = 0; var m = ps.main; m.loop = false; m.stopAction = ParticleSystemStopAction.Destroy;
                    (gone ??= new()).Add(p); continue;
                }
                var b = p.WorldBounds();
                ps.transform.position = new Vector3(b.center.x, b.min.y - 0.012f, b.center.z);
                var sh = ps.shape; sh.radius = Mathf.Max(b.extents.x, b.extents.z) * 0.8f;
            }
            if (gone != null) foreach (var p in gone) clouds.Remove(p);
        }
    }
}
