// 云口：一块块吐碎块（方案第 3 节）。同一时间只有一块“当前块”（云口里 / 悬停 / 手里），
// 它落下后过 spawnDelay 秒吐下一块；下一块提前缩小悬在旁边当预告。
// 当前块在云口一直等着，直到玩家来拿（12-11 起不再超时自己掉到塔上）。
using UnityEngine;

namespace Skywright
{
    [DefaultExecutionOrder(10)]
    public class Spawner : MonoBehaviour
    {
        public Tower tower;
        public Grabber grabber;
        public Transform mouth;            // 云口位置（玩家左前方、肩高以下）
        public Piece current, preview;
        public int spawned;
        public bool running;
        public System.Action<Piece> onAutoDrop, onSpawn;
        Bag bag; LevelDef level; float delay; System.Random rng;
        GameTuning G => GameTuning.I;

        public void Begin(LevelDef l, int seed)
        {
            Clear();
            level = l; bag = new Bag(l, seed); rng = new System.Random(seed * 7 + 1);
            spawned = 0; delay = 0.5f; running = true;
        }

        public void Clear()
        {
            if (current && current.state is PieceState.Waiting or PieceState.Hover or PieceState.Held) Destroy(current.gameObject);
            if (preview) Destroy(preview.gameObject);
            current = null; preview = null; running = false;
        }

        public bool OutOfPieces => level != null && level.pieceLimit > 0 && spawned >= level.pieceLimit;
        /// <summary>塔达标“稳住”期间：不出新块，等着的那块也不计时（不会自己掉到塔上）</summary>
        public bool paused;
        public int Remaining => level != null && level.pieceLimit > 0 ? Mathf.Max(0, level.pieceLimit - spawned) : -1;

        void Update()
        {
            if (!running || !tower) return;
            // 当前块已经交给塔（落下 / 掉了 / 被删）：准备下一块
            if (current && current.state is not (PieceState.Waiting or PieceState.Hover or PieceState.Held)) current = null;
            if (!current && !paused)
            {
                if (OutOfPieces) { if (preview) { Destroy(preview.gameObject); preview = null; } return; }
                delay -= Time.deltaTime;
                if (delay <= 0) { Spawn(); delay = G.spawnDelay; }
            }
            else if (current && current.state != PieceState.Held)   // 11-28：稳住时（paused）云口刚好没有块 → 原来这里每帧空引用
            {
                if (!paused) current.timer -= Time.deltaTime;
                if (current.state == PieceState.Waiting) Bob(current, mouth.position, 1f);
                // 12-11 PICO 反馈“玩着玩着莫名其妙就过关了”：原来 12 秒没人拿，石块会自己掉到塔顶（塔自己长高、甚至自己过关）。
                //   改为一直在云口等着玩家来拿（AutoDrop 只留给测试用）
            }
            if (preview) Bob(preview, mouth.position + mouth.right * -0.11f + Vector3.up * 0.02f, 0.55f);
        }

        void Bob(Piece p, Vector3 center, float scale)
        {
            p.transform.localScale = Vector3.one * scale;
            var off = p.transform.rotation * (p.def.size * (Grid.U * 0.5f * scale));
            p.transform.position = center - off + Vector3.up * (Mathf.Sin(Time.time * 1.7f + p.serial) * 0.004f);
        }

        void Spawn()
        {
            if (preview) { current = preview; preview = null; }
            else { var (s, m) = bag.Next(); current = Piece.Create(s, m, transform); current.transform.rotation = tower.Frame; }
            current.transform.localScale = Vector3.one;
            current.timer = G.hoverTime;
            current.SetFree(PieceState.Waiting);
            spawned++;
            if (!(level.pieceLimit > 0 && spawned >= level.pieceLimit))
            {
                var (s2, m2) = bag.Next();
                preview = Piece.Create(s2, m2, transform);
                preview.transform.rotation = tower.Frame;
                foreach (var c in preview.GetComponentsInChildren<Collider>()) c.enabled = false;   // 预告块捏不到
            }
            if (preview == null) { }
            foreach (var c in current.GetComponentsInChildren<Collider>()) c.enabled = true;
            onSpawn?.Invoke(current);
        }

        /// <summary>无尽升层：换一套石料袋（云口里等着的那块不动；预告块马上换成新袋的，让玩家一眼看到换了）</summary>
        public void SwitchBag(LevelDef l, int seed)
        {
            level = l; bag = new Bag(l, seed);
            if (!running || !preview) return;
            Destroy(preview.gameObject);
            var (s, m) = bag.Next();
            preview = Piece.Create(s, m, transform); preview.transform.rotation = tower.Frame;
            foreach (var c in preview.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        /// <summary>善咒·换块：云口当前这块（没拿在手里的）化成云散掉，换成预告的下一块</summary>
        public bool SwapCurrent()
        {
            if (!current || current.state == PieceState.Held || !preview) return false;
            Destroy(current.gameObject); current = null; spawned--;
            Spawn();
            return true;
        }

        /// <summary>超时：落到塔顶范围内随机一点（朝向吸到格子）</summary>
        public void AutoDrop(Piece p)
        {
            if (grabber && grabber.IsHeld(p)) return;
            float a = (float)rng.NextDouble() * Mathf.PI * 2, r = (float)rng.NextDouble() * 0.05f;
            var top = tower.Center + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            p.transform.localScale = Vector3.one;
            p.transform.rotation = Grabber.SnapRot(p.transform.rotation, tower.Frame, out _);
            var c = p.Center - p.transform.position;
            p.transform.position = new Vector3(top.x, tower.TopY + 0.10f, top.z) - new Vector3(c.x, 0, c.z);
            p.rb.position = p.transform.position; p.rb.rotation = p.transform.rotation;
            tower.Add(p);
            p.Drop();
            onAutoDrop?.Invoke(p);
        }
    }
}
