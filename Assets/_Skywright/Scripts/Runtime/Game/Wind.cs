// 风（方案第 6 节）：有风的关卡里，每隔一阵来一次风。
//   预警 2 秒：风纹从上风处稀疏地飘过（方向看得见）+ 木头吱呀；
//   吹 4～6 秒：最上面会动的几块受水平推力（越高越受力，带阵风起伏），风纹变密；
//   收尾 2 秒：风纹散去。玩家正在“稳住”时不起新的风（不故意卡最后一步）。
using UnityEngine;

namespace Skywright
{
    public class Wind : MonoBehaviour
    {
        public SkyGame game;
        enum Phase { Idle, Warn, Blow, Calm }
        Phase ph = Phase.Idle; float t, nextIn = 12f; Vector3 dir = Vector3.right;
        ParticleSystem streaks; AudioSource loop;
        public bool Blowing => ph == Phase.Blow;
        public bool Warning => ph == Phase.Warn;
        public bool Active => ph is Phase.Warn or Phase.Blow;
        /// <summary>测试用：下一阵风马上来</summary>
        public void ForceSoon() { nextIn = 0.5f; }
        public Vector3 Direction => dir;
        GameTuning G => GameTuning.I;

        public void Build(SkyGame g)
        {
            game = g;
            var A = PropArt.I; if (!A) return;
            var go = new GameObject("WindStreaks"); go.transform.SetParent(transform, false);
            streaks = go.AddComponent<ParticleSystem>(); streaks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = streaks.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.012f); m.maxParticles = 120; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startColor = new Color(1f, 0.97f, 0.9f, 0.5f);
            var e = streaks.emission; e.rateOverTime = 0;
            var s = streaks.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(0.7f, 0.5f, 0.02f);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 14f; r.velocityScale = 0.04f;
            r.sharedMaterial = A.Glow(A.spark, new Color(1.4f, 1.3f, 1.15f, 0.55f), 0.6f); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var n = streaks.noise; n.enabled = true; n.strength = 0.06f; n.frequency = 1.5f;
            Scenery.FadeInOut(streaks, 0.2f);
            streaks.Play();
        }

        void Update()
        {
            var lv = game ? game.Level : null;
            bool active = lv != null && lv.wind && game.state is GameState.Playing or GameState.Holding;
            float dt = Time.deltaTime;
            if (!active) { if (ph != Phase.Idle) Enter(Phase.Calm); }
            else if (game.state == GameState.Holding && ph is Phase.Warn or Phase.Blow) Enter(Phase.Calm);   // 塔达标稳住：风平息（收尾 2 秒，不突然停）
            t -= dt;
            switch (ph)
            {
                case Phase.Idle:
                    if (!active) break;
                    nextIn -= dt;
                    if (nextIn <= 0 && game.state == GameState.Playing && game.tower.pieces.Count >= 3) Enter(Phase.Warn);
                    break;
                case Phase.Warn: if (t <= 0) Enter(Phase.Blow); break;
                case Phase.Blow: if (t <= 0) Enter(Phase.Calm); break;
                case Phase.Calm: if (t <= 0) Enter(Phase.Idle); break;
            }
            if (streaks)
            {
                var e = streaks.emission;
                e.rateOverTime = ph switch { Phase.Warn => 14f, Phase.Blow => 70f, _ => 0f };
                var c = game.tower.Center; float top = game.tower.TopY;
                streaks.transform.position = new Vector3(c.x, Mathf.Max(top - 0.15f, game.tableTop + 0.2f), c.z) - dir * 0.55f;
                streaks.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
            if (loop) loop.volume = Mathf.MoveTowards(loop.volume, ph == Phase.Blow && !game.Paused ? 0.8f * Sfx.SfxVolume : 0f, Time.unscaledDeltaTime * 0.8f);   // 暂停时 deltaTime = 0，原来音量卡住、风声一直响
        }

        /// <summary>无尽升层演出期间别马上起风（空闲时把下次起风推到 s 秒后）</summary>
        public void Delay(float s) { if (ph == Phase.Idle) nextIn = Mathf.Max(nextIn, s); }

        void Enter(Phase p)
        {
            ph = p;
            switch (p)
            {
                case Phase.Warn:
                    float a = Random.Range(0f, Mathf.PI * 2); dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    t = 2f; Sfx.Play("wind_warn", game.tower.Center, 0.9f); Debug.Log($"[SW] 风：预警 方向 {dir:F2}"); break;
                case Phase.Blow:
                    t = Random.Range(4f, 6f);
                    if (!loop) loop = Sfx.Loop("wind_loop", game.tower.Center, 0f);
                    Debug.Log("[SW] 风：吹"); break;
                case Phase.Calm: t = 2f; break;
                case Phase.Idle: nextIn = Random.Range(18f, 28f); break;
            }
        }

        void FixedUpdate()
        {
            if (ph != Phase.Blow || !game) return;
            float gust = 0.65f + 0.35f * Mathf.Sin(Time.time * 2.7f) * Mathf.Sin(Time.time * 1.3f + 1f);
            foreach (var p in game.tower.pieces)
            {
                if (!p || !p.rb || p.rb.isKinematic || p.state is not (PieceState.Placed or PieceState.Falling)) continue;
                float h = Mathf.Clamp01((p.Center.y - game.tableTop) / 0.4f);
                p.rb.AddForce(dir * (G.windAccel * (game.Level != null ? game.Level.windScale : 1f) * gust * (0.4f + 0.6f * h)), ForceMode.Acceleration);
                p.rb.WakeUp();
            }
        }
    }
}
