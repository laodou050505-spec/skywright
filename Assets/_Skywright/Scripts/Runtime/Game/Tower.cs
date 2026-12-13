// 塔：井口 + 底座 + 塔上所有碎块。负责测高、放稳判定、冻结、下沉、掉块判定（方案第 2 节）。
// 关键做法：
//   · 底座和所有冻结块是同一个运动学刚体（frozenRoot）的子碰撞体 —— 一整块，不会自己晃；
//   · 只有最上面 dynamicCount 块是真刚体；
//   · 下沉时 frozenRoot 用 MovePosition 往下走，动态块在同一个物理步里平移同样的距离，彼此相对位置不变；
//   · 会动的块永远在桌面以上（底部接近桌面就冻结）→ 任何没冻结的块掉到桌面以下 = 掉块。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    [DefaultExecutionOrder(20)]
    public class Tower : MonoBehaviour
    {
        public Transform well;           // 井口（桌面中心；朝向 = 塔的格子朝向，正对玩家）
        public float tableTop = 0.75f;
        public float topTarget = 1.2f;   // 塔顶要停的高度（胸口）
        public Rigidbody frozenRoot;     // 底座 + 冻结块
        public Transform pieceParent;
        public float sunk;               // 已经沉下去多少（米）
        public float baseTop0;           // 开局时底座顶面高度

        public readonly List<Piece> pieces = new();   // 塔上的块（下落中 / 放稳 / 冻结）
        public int fallenCount;
        public System.Action<Piece> onFallen;
        /// <summary>石块第一次放稳（Falling → Placed）：判“放得准”用</summary>
        public System.Action<Piece> onSettled;
        /// <summary>这一帧往井里沉了多少（米 / 秒），布景据此做“井在吞塔”的提示</summary>
        public float SinkRate { get; private set; }
        public bool Settled { get; private set; }
        float settledFor;
        GameTuning G => GameTuning.I;

        public Quaternion Frame => well ? well.rotation : Quaternion.identity;
        public Vector3 Center => well ? well.position : Vector3.zero;
        public float BaseTopNow => baseTop0 - sunk;

        /// <summary>塔顶高度（世界 y）：放稳 / 冻结的块里最高点；没有块时 = 底座顶面</summary>
        public float TopY
        {
            get
            {
                float y = BaseTopNow;
                foreach (var p in pieces)
                    if (p && p.state is PieceState.Placed or PieceState.Frozen) y = Mathf.Max(y, p.WorldBounds().max.y);
                return y;
            }
        }
        /// <summary>塔的总高度（从底座顶面量起，含沉下去的部分）</summary>
        public float Height => TopY - BaseTopNow;

        public void Build(Vector3 wellCenter, Quaternion facing, float table, float top)
        {
            tableTop = table; topTarget = top;
            if (!well) { well = new GameObject("Well").transform; well.SetParent(transform, false); }
            well.SetPositionAndRotation(new Vector3(wellCenter.x, table, wellCenter.z), facing);
            if (!frozenRoot)
            {
                var r = new GameObject("TowerBase");
                r.transform.SetParent(transform, false);
                r.layer = Layers.Piece;
                frozenRoot = r.AddComponent<Rigidbody>();
                frozenRoot.isKinematic = true;
                frozenRoot.interpolation = RigidbodyInterpolation.Interpolate;
                // 底座：一块圆形石台（凸包碰撞体），贴住井壁；开局时顶面比井口石圈高 0.5 cm，第一层块不被石圈挡住
                var plat = new GameObject("Platform");
                plat.transform.SetParent(r.transform, false);
                plat.layer = Layers.Piece;
                var mk = new MeshKit(); mk.Cylinder(new Vector3(0, -0.04f, 0), G.wellRadius - 0.003f, 0.04f, 40);
                var mesh = mk.ToMesh("SW_Platform");
                plat.AddComponent<MeshFilter>().sharedMesh = mesh;
                plat.AddComponent<MeshRenderer>().sharedMaterial = PieceMats.Look(Mat.Stone);
                var mc = plat.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true; mc.sharedMaterial = PieceMats.Physics(Mat.Stone);
            }
            if (!pieceParent) { pieceParent = new GameObject("Pieces").transform; pieceParent.SetParent(transform, false); }
            BuildWellWall();
            ResetTower();
        }

        public void ResetTower()
        {
            foreach (var p in pieces) if (p) Destroy(p.gameObject);
            pieces.Clear();
            foreach (Transform c in frozenRoot.transform) if (c.name != "Platform") Destroy(c.gameObject);
            sunk = 0; fallenCount = 0; settledFor = 0; Settled = false; lastFall = -10f;
            frozenRoot.isKinematic = true;
            baseTop0 = tableTop + RimHeight + 0.005f;
            frozenRoot.transform.SetPositionAndRotation(new Vector3(well.position.x, baseTop0, well.position.z), well.rotation);
            frozenRoot.position = frozenRoot.transform.position; frozenRoot.rotation = frozenRoot.transform.rotation;
        }

        public void Add(Piece p)
        {
            if (!pieces.Contains(p)) pieces.Add(p);
            p.transform.SetParent(pieceParent, true);
            p.onFallen = OnPieceFallen;
        }

        float lastFall = -10f;
        public System.Func<Piece, bool> noPenalty;
        /// <summary>掉块扣命：4 秒内接连掉下去的算同一次倒塌，只扣一盏火（一次意外不至于直接结束）</summary>
        void OnPieceFallen(Piece p)
        {
            pieces.Remove(p);
            // 12-12：封顶的金柱头掉了不扣命（过一会儿重新送）
            if (noPenalty != null && noPenalty(p)) { Debug.Log("[SW] 金柱头掉了：不扣命"); return; }
            bool sameCollapse = Time.time - lastFall < 4f;   // 11-27：2 → 4 秒（一阵塌落里接连掉的块只扣一盏火）
            lastFall = Time.time;
            if (sameCollapse) { Debug.Log("[SW] 同一次倒塌，不重复扣命"); return; }
            fallenCount++;
            onFallen?.Invoke(p);
        }

        /// <summary>井口石圈高出桌面多少（米）</summary>
        public const float RimHeight = 0.025f;

        /// <summary>某水平位置是不是在井口上方（用于“松手会不会落下”）</summary>
        public bool OverWell(Vector3 p)
        {
            var d = p - Center; d.y = 0;
            return d.magnitude < G.wellRadius && p.y > tableTop;
        }

        /// <summary>这块在这个位姿下，整个底面是不是都在井口圈内（伸出井口的块沉下去会撞石圈，不让落）</summary>
        public bool FootprintInside(Piece p, Vector3 pos, Quaternion rot, float margin = 0.004f)
        {
            var s = p.def.size * Grid.U; float r = G.wellRadius - margin;
            for (int i = 0; i < 8; i++)
            {
                var w = pos + rot * new Vector3((i & 1) * s.x, ((i >> 1) & 1) * s.y, ((i >> 2) & 1) * s.z) - Center; w.y = 0;
                if (w.magnitude > r) return false;
            }
            return true;
        }

        /// <summary>井壁：一圈看不见的静态碰撞体，从石圈顶往下 3 m。塔在里面沉，任何块都穿不过石圈。</summary>
        /// <summary>井壁碰撞体（测试机器人复制进独立物理场景用）</summary>
        public IEnumerable<Collider> WallColliders { get { var w = transform.Find("WellWall"); return w ? w.GetComponentsInChildren<Collider>() : new Collider[0]; } }

        void BuildWellWall()
        {
            if (transform.Find("WellWall")) return;
            var w = new GameObject("WellWall").transform; w.SetParent(transform, false);
            w.gameObject.layer = Layers.Piece;
            const int n = 40; float r = G.wellRadius + 0.015f, h = 3f;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2 * (i + 0.5f) / n;
                var g = new GameObject("Wall" + i); g.layer = Layers.Piece; g.transform.SetParent(w, false);
                g.transform.position = Center + new Vector3(Mathf.Cos(a) * r, RimHeight - h / 2, Mathf.Sin(a) * r);
                g.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
                var bc = g.AddComponent<BoxCollider>();
                bc.size = new Vector3(2 * Mathf.PI * r / n * 1.08f, h, 0.03f);
                bc.sharedMaterial = PieceMats.Physics(Mat.Stone);
            }
        }

        /// <summary>伸出井口的块沉到石圈高度：被刮下来（变成散落块，掉到桌上算掉块）</summary>
        void Scrape(Piece p)
        {
            if (p.state == PieceState.Frozen)
            {
                p.transform.SetParent(pieceParent, true);
                p.rb = p.gameObject.AddComponent<Rigidbody>();
                p.rb.mass = Mathf.Max(0.02f, p.def.volume * PieceMats.Defs[p.mat].density);
                p.state = PieceState.Placed;
            }
            p.SetLoose();
            p.rb.isKinematic = false;
            p.rb.AddForce((p.Center - Center).normalized * 0.2f + Vector3.up * 0.1f, ForceMode.VelocityChange);
        }

        bool sinkingPaused;

        void FixedUpdate()
        {
            if (!well || burst) return;
            float dt = Time.fixedDeltaTime;
            bool allSettled = true;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                if (!p) { pieces.RemoveAt(i); continue; }
                if (p.state == PieceState.Frozen) continue;
                if (!p.rb) continue;
                var b = p.WorldBounds();
                // 掉块判定
                if (p.state is PieceState.Falling or PieceState.Placed)
                {
                    var flat = p.Center - Center; flat.y = 0;
                    if (b.max.y < tableTop - 0.01f) { p.MarkFallen("掉到桌面以下"); continue; }   // 掉进井里 / 桌面以下
                    if (flat.magnitude > G.wellRadius + 0.02f && p.rb.linearVelocity.y < -0.25f && b.min.y < TopY - 0.03f) { p.SetLoose(); Debug.Log($"[SW] 散落：{p.name} 中心 {p.Center:F3} 速度 {p.rb.linearVelocity:F2}"); }   // 从塔边甩出去：改成会砸桌面的层
                }
                if (p.state is PieceState.Loose)
                {
                    // 散落块：砸到桌面 / 地面（Piece.OnCollisionEnter）或停住 0.5 秒（比如卡在井口石圈上）都算落地
                    p.settledFor = p.rb.linearVelocity.magnitude < 0.03f ? p.settledFor + dt : 0f;
                    if (b.max.y < tableTop - 1.2f || p.settledFor > 0.5f) p.MarkFallen("散落后停住");
                    continue;
                }
                // 放稳判定
                bool slow = p.rb.linearVelocity.magnitude < G.settleSpeed && p.rb.angularVelocity.magnitude < 0.4f;
                p.settledFor = slow ? p.settledFor + dt : 0f;
                if (p.state == PieceState.Falling && p.settledFor > G.settleTime) { p.state = PieceState.Placed; if (!p.judged) { p.judged = true; onSettled?.Invoke(p); } }
                if (p.state == PieceState.Placed && p.settledFor < 0.05f && p.rb.linearVelocity.magnitude > 0.15f) p.state = PieceState.Falling;
                if (p.state != PieceState.Placed || p.settledFor < G.settleTime) allSettled = false;
            }
            settledFor = allSettled ? settledFor + dt : 0f;
            Settled = settledFor > 0.25f;
            if (Settled) FreezePass();
            Sink(dt);
        }

        void FreezePass()
        {
            var live = new List<Piece>();
            foreach (var p in pieces) if (p && p.state == PieceState.Placed && p.rb) live.Add(p);
            live.Sort((a, b) => b.WorldBounds().max.y.CompareTo(a.WorldBounds().max.y));
            for (int i = 0; i < live.Count; i++)
            {
                var p = live[i];
                if (i >= G.dynamicCount || p.WorldBounds().min.y < tableTop + G.freezeAboveTable) FreezePiece(p);
            }
        }

        /// <summary>善咒·冻结：最上面 n 块会动且已落定的块立刻并进塔身；返回冻结了几块</summary>
        public int FreezeTop(int n, Piece except = null)
        {
            var live = new List<Piece>();
            foreach (var p in pieces) if (p && p != except && p.rb && p.state is PieceState.Placed or PieceState.Falling) live.Add(p);
            live.Sort((a, b) => b.WorldBounds().max.y.CompareTo(a.WorldBounds().max.y));
            int k = 0;
            foreach (var p in live) { if (k >= n) break; p.state = PieceState.Placed; FreezePiece(p); k++; }
            return k;
        }

        /// <summary>善咒·扶正：会动的块在 1.2 秒内绕自身中心转回最近的直角朝向（期间改成运动学，结束再放开）</summary>
        public bool Straighten()
        {
            var list = new List<Piece>();
            foreach (var p in pieces) if (p && p.rb && !p.rb.isKinematic && p.state is PieceState.Placed or PieceState.Falling) list.Add(p);
            if (list.Count == 0) return false;
            StartCoroutine(StraightenCo(list));
            return true;
        }

        System.Collections.IEnumerator StraightenCo(List<Piece> list)
        {
            var from = new List<(Piece, Quaternion, Quaternion, Vector3)>();
            foreach (var p in list)
            {
                var target = Grabber.SnapRot(p.transform.rotation, Frame, out _);
                from.Add((p, p.transform.rotation, target, p.Center));
                p.rb.isKinematic = true;
            }
            float t = 0;
            while (t < 1.2f)
            {
                t += Time.deltaTime; float k = Mathf.SmoothStep(0, 1, t / 1.2f);
                foreach (var (p, r0, r1, c) in from)
                {
                    if (!p || !p.rb) continue;
                    var r = Quaternion.Slerp(r0, r1, k);
                    var off = r * (p.def.size * (Grid.U * 0.5f));
                    p.rb.MoveRotation(r); p.rb.MovePosition(c - off + Vector3.up * 0.002f * k);
                }
                yield return null;
            }
            foreach (var (p, _, _, _) in from) if (p && p.rb) { p.rb.isKinematic = false; p.rb.linearVelocity = Vector3.zero; p.rb.angularVelocity = Vector3.zero; p.settledFor = 0; }
        }

        void FreezePiece(Piece p)
        {
            // 粘在它身上的胶块：改粘到塔底（一整块）上
            foreach (var other in pieces)
                if (other && other != p)
                    foreach (var j in other.GetComponents<Joint>())
                        if (j.connectedBody == p.rb) j.connectedBody = frozenRoot;
            p.Freeze(frozenRoot.transform);
        }

        void Sink(float dt)
        {
            SinkRate = 0f;
            float over = TopY - topTarget;
            if (over <= 0.002f) return;
            // 有会动的块底部已经贴近桌面：先等它放稳冻结再沉（保证会动的块永远在桌面以上）
            foreach (var p in pieces)
                if (p && p.rb && p.state is PieceState.Falling or PieceState.Placed && p.WorldBounds().min.y < tableTop + 0.025f) return;
            float d = Mathf.Min(G.sinkSpeed * dt, over);
            // 伸出井口的部分沉到石圈：刮下来
            foreach (var p in pieces.ToArray())
            {
                if (!p || p.state is PieceState.Loose or PieceState.Fallen) continue;
                var b = p.WorldBounds();
                if (b.min.y - d < tableTop + RimHeight + 0.002f && !FootprintInside(p, p.transform.position, p.transform.rotation, -0.002f)) Scrape(p);
            }
            // 塔底（运动学）和会动的块在同一刻一起瞬移，相对位置完全不变。
            // （之前塔底用 MovePosition 在物理步里慢慢挪、动态块却先瞬移，每步互相挤进 0.5 mm 被弹开，抖久了会把塔抖塌）
            frozenRoot.position += Vector3.down * d;
            foreach (var p in pieces)
                if (p && p.rb && !p.rb.isKinematic && p.state is PieceState.Falling or PieceState.Placed)
                    p.rb.position += Vector3.down * d;
            sunk += d; SinkRate = d / Mathf.Max(1e-4f, dt);
        }

        // ── 胜利爆发（白模版：整座塔连同井里的部分冲上去；正式演出在 D4 做）──
        bool burst;
        public bool Bursting => burst;

        /// <summary>爆发进度：0 = 蓄力下蹲，0～1 = 往上顶的过程，1 = 停住（塔留在原地，塔尖伸出天花板）</summary>
        public float BurstRise { get; private set; }
        public float BurstPierce = 0.45f;   // 塔尖最后伸出天花板多少米
        public System.Action onBurstRise;   // 开始往上顶的那一刻（破土）

        public System.Collections.IEnumerator Burst(float ceilingY)
        {
            burst = true; BurstRise = 0;
            foreach (var p in pieces.ToArray())
                if (p && p.state is PieceState.Placed or PieceState.Falling) FreezePiece(p);
            // 蓄力：先往下沉 2.5 cm
            Vector3 start = frozenRoot.position;
            float t = 0;
            while (t < 0.9f) { t += Time.deltaTime; frozenRoot.MovePosition(start + Vector3.down * (0.025f * Mathf.SmoothStep(0, 1, t / 0.9f))); yield return null; }
            // 往上顶：整座塔（连同井里沉下去的部分）被下面的巨柱顶出来，塔尖顶破天花板后再伸出 BurstPierce 停住。
            // 起步猛、越往上越慢（像被一股力推上去），最后回弹 1.5 cm 落定。
            Vector3 low = frozenRoot.position;
            // 塔尖只顶破天花板一点（矮塔 6 cm、高塔最多 15 cm）：搭的建筑大部分留在屋里看得见
            BurstPierce = Mathf.Clamp(Height * 0.35f, 0.06f, 0.15f);
            float travel = Mathf.Max(0.2f, ceilingY + BurstPierce - TopY);
            onBurstRise?.Invoke();
            // 慢起 → 加速 → 缓停（不突然窜起，不吓人）；3.4 秒；末尾回弹 1.2 cm
            const float T = 3.4f; t = 0;
            while (t < T)
            {
                t += Time.deltaTime; float k = Mathf.Clamp01(t / T);
                float f = k * k * k * (k * (k * 6f - 15f) + 10f);   // smootherstep
                f += 0.012f / travel * Mathf.Sin(Mathf.Clamp01((k - 0.82f) / 0.18f) * Mathf.PI);
                BurstRise = k;
                frozenRoot.MovePosition(low + Vector3.up * (travel * f));
                yield return null;
            }
            BurstRise = 1;
        }

        public void EndBurst() { burst = false; }
    }
}
