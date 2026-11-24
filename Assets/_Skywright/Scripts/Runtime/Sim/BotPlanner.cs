// 测试机器人的“试放”规划（方案 12：机器人在候选位置 × 角度里选落下后最稳的放）。
// 做法：把当前的塔复制进一个看不见的独立物理场景（LocalPhysicsMode.Physics3D），
//   候选 = 6 个朝上方向 × 2 个水平朝向 × 5×5 个落点；先用扫掠查询（ShapeQuery.Cast）+ 底面支撑探测快速筛掉悬空的，
//   留评分最好的 16 个，每个在独立场景里真跑 0.8 秒物理：看候选块和原有的块动了多少、有没有掉、塔顶变多高、顶面平不平。
// 只在编辑器测试里用（真机不需要）。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Skywright
{
    public class BotPlanner
    {
        Scene scene; PhysicsScene ps;
        readonly List<(Transform t, Rigidbody rb, Vector3 p, Quaternion r)> snap = new();
        public string lastInfo = "";
        public Vector3 landOrigin;   // 规划的落点（物体原点）

        public BotPlanner()
        {
            scene = SceneManager.CreateScene("SW_BotSim_" + Random.Range(0, 99999), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            ps = scene.GetPhysicsScene();
        }
        public void Dispose() { if (scene.IsValid()) SceneManager.UnloadSceneAsync(scene); }

        static void Strip(GameObject g)
        {
            foreach (var mb in g.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var j in g.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var ps2 in g.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(ps2);
        }

        /// <summary>把真实的塔（塔底 + 冻结块 + 会动的块 + 井壁）复制进独立场景</summary>
        void Snapshot(Tower tower)
        {
            foreach (var g in scene.GetRootGameObjects()) Object.DestroyImmediate(g);
            snap.Clear();
            var root = Object.Instantiate(tower.frozenRoot.gameObject); Strip(root);
            var rrb = root.GetComponent<Rigidbody>(); if (rrb) { rrb.isKinematic = true; rrb.interpolation = RigidbodyInterpolation.None; }
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.SetPositionAndRotation(tower.frozenRoot.position, tower.frozenRoot.rotation);
            foreach (var w in tower.WallColliders) { if (!w) continue; var c = Object.Instantiate(w.gameObject); Strip(c); SceneManager.MoveGameObjectToScene(c, scene); c.transform.SetPositionAndRotation(w.transform.position, w.transform.rotation); }
            var map = new Dictionary<Rigidbody, Rigidbody> { [tower.frozenRoot] = rrb };
            var joints = new List<(Rigidbody from, Rigidbody to)>();
            foreach (var p in tower.pieces)
            {
                if (!p || !p.rb || p.state is not (PieceState.Placed or PieceState.Falling)) continue;
                foreach (var j in p.GetComponents<FixedJoint>()) if (j.connectedBody) joints.Add((p.rb, j.connectedBody));
                var c = Object.Instantiate(p.gameObject); Strip(c);
                SceneManager.MoveGameObjectToScene(c, scene);
                c.transform.SetPositionAndRotation(p.transform.position, p.transform.rotation);
                var rb = c.GetComponent<Rigidbody>(); rb.isKinematic = false; rb.interpolation = RigidbodyInterpolation.None; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                snap.Add((c.transform, rb, c.transform.position, c.transform.rotation));
                map[p.rb] = rb;
            }
            // 胶块的粘连也复制过来（粘在一起的块要一起动，不然试放时会散架、判错）
            foreach (var (from, to) in joints)
                if (map.TryGetValue(from, out var a) && map.TryGetValue(to, out var b)) { var fj = a.gameObject.AddComponent<FixedJoint>(); fj.connectedBody = b; fj.enableCollision = false; }
        }

        void Restore()
        {
            foreach (var s in snap) { s.t.SetPositionAndRotation(s.p, s.r); s.rb.position = s.p; s.rb.rotation = s.r; s.rb.linearVelocity = Vector3.zero; s.rb.angularVelocity = Vector3.zero; }
        }

        static readonly Quaternion[] Ups = {
            Quaternion.identity, Quaternion.Euler(180, 0, 0), Quaternion.Euler(90, 0, 0), Quaternion.Euler(-90, 0, 0), Quaternion.Euler(0, 0, 90), Quaternion.Euler(0, 0, -90) };

        /// <summary>选落点：返回包围盒中心目标（世界）和朝向；找不到返回 false</summary>
        public bool Plan(SkyGame game, Piece p, out Vector3 center, out Quaternion rot)
        {
            var tower = game.tower; center = default; rot = tower.Frame;
            var cands = new List<(float s, Vector3 origin, Quaternion r, int sup)>();
            // 瞄准塔顶最上面几块的中心（和塔心之间偏向塔心）
            var tops = new List<Piece>();
            foreach (var q in tower.pieces) if (q && q.state is PieceState.Placed or PieceState.Frozen) tops.Add(q);
            tops.Sort((a, b) => b.WorldBounds().max.y.CompareTo(a.WorldBounds().max.y));
            var aim = tower.Center;
            if (tops.Count > 0) { aim = Vector3.zero; int k = Mathf.Min(3, tops.Count); for (int i = 0; i < k; i++) aim += tops[i].Center; aim /= k; aim = Vector3.Lerp(aim, tower.Center, 0.4f); }
            var tried = new HashSet<string>();
            foreach (var up in Ups)
                for (int yaw = 0; yaw < 2; yaw++)
                {
                    var r = tower.Frame * Quaternion.Euler(0, yaw * 90, 0) * up;
                    var co = r * (p.def.size * (Grid.U * 0.5f));
                    // 同一形状在不同朝向下外形一样（比如方石）就只试一次
                    var b = BoxOf(p, r); string key = $"{Mathf.Round(b.x * 1000)}_{Mathf.Round(b.y * 1000)}_{Mathf.Round(b.z * 1000)}_{(p.def.shape is Shape.Cube or Shape.Orb ? 0 : (int)(Quaternion.Angle(r, tower.Frame)))}";
                    if (!tried.Add(key)) continue;
                    for (int ix = -2; ix <= 2; ix++)
                        for (int iz = -2; iz <= 2; iz++)
                        {
                            // 落点对齐半格（和松手时的“对缝吸附”一致：包围盒最小角落在半格网格上），否则真放下去会被推开最多 1 cm
                            var inv = Quaternion.Inverse(tower.Frame);
                            var a0 = inv * (new Vector3(aim.x, 0, aim.z) - tower.Center);
                            float hx = b.x * 0.5f, hz = b.z * 0.5f, step = Grid.U * 0.5f;
                            float mx = Mathf.Round((a0.x - hx) / step) * step + ix * step, mz = Mathf.Round((a0.z - hz) / step) * step + iz * step;
                            var c = tower.Center + tower.Frame * new Vector3(mx + hx, 0, mz + hz);
                            c.y = tower.TopY + 0.3f;
                            var origin = c - co;
                            if (!ShapeQuery.Cast(p, origin, r, Vector3.down, 2.5f, Layers.PieceMask, out float d)) continue;
                            var land = origin + Vector3.down * d;
                            if (!tower.FootprintInside(p, land, r)) continue;
                            int sup = Support(p, land, r, out bool mid);
                            if (!mid && sup < 2) continue;
                            var lc = land + co; var flat = lc - tower.Center; flat.y = 0;
                            float top = lc.y + b.y * 0.5f;
                            float s = top * 2f - sup * 0.01f - (mid ? 0.02f : 0) + flat.magnitude * 0.4f + Mathf.Max(0, b.y / Mathf.Max(0.001f, Mathf.Min(b.x, b.z)) - 0.9f) * 0.05f;
                            cands.Add((s, land, r, sup + (mid ? 1 : 0)));
                        }
                }
            if (cands.Count == 0) { lastInfo = "无候选"; return false; }
            cands.Sort((a, b2) => a.s.CompareTo(b2.s));
            // 物理试放
            Snapshot(tower);
            var probe = Object.Instantiate(p.gameObject); Strip(probe); SceneManager.MoveGameObjectToScene(probe, scene);
            probe.transform.localScale = Vector3.one;
            foreach (var col in probe.GetComponentsInChildren<Collider>(true)) { col.enabled = true; col.gameObject.layer = Layers.Piece; }
            probe.layer = Layers.Piece;
            var prb = probe.GetComponent<Rigidbody>();
            // 基线：不放候选块先跑一遍，记下原有块自己会怎么动（胶块的连接在复制时去掉了，有的块本来就会松一点）
            probe.SetActive(false); Restore(); Physics.SyncTransforms();
            for (int k = 0; k < 150; k++) ps.Simulate(0.01f);
            var baseline = new Vector3[snap.Count]; for (int k = 0; k < snap.Count; k++) baseline[k] = snap[k].t.position;
            probe.SetActive(true);
            float best = float.MaxValue; int bi = -1; float bestTop = 0, bestMove = 0; float topNow = tower.TopY;
            int n = Mathf.Min(16, cands.Count);
            for (int i = 0; i < n; i++)
            {
                Restore();
                var (_, land, r, csup) = cands[i];
                var start = land + Vector3.up * 0.004f;
                probe.transform.SetPositionAndRotation(start, r); prb.isKinematic = false; prb.position = start; prb.rotation = r; prb.angularVelocity = Vector3.zero;
                // 轻轻推一下（3 cm/s 横向，模拟手放得不准）：推完还稳才算稳
                float pa = i * 2.39f; prb.linearVelocity = new Vector3(Mathf.Cos(pa), 0, Mathf.Sin(pa)) * 0.03f;
                Physics.SyncTransforms();
                for (int k = 0; k < 150; k++) ps.Simulate(0.01f);
                // 评价
                float move = (probe.transform.position - start).magnitude + Quaternion.Angle(probe.transform.rotation, r) * 0.0008f;
                float others = 0; bool fell = false;
                for (int k = 0; k < snap.Count; k++) { var dv = snap[k].t.position - baseline[k]; others += dv.magnitude; if (dv.y < -0.01f || new Vector2(dv.x, dv.z).magnitude > 0.01f) fell = true; }
                float tol = p.def.shape == Shape.Orb ? 0.025f : 0.012f;   // 金球本来就难放：允许滚 2.5 cm 内停住
                if ((probe.transform.position - start).y < -0.015f || (probe.transform.position - start).magnitude > tol || (p.def.shape != Shape.Orb && Quaternion.Angle(probe.transform.rotation, r) > 3f)) fell = true;
                if (fell) continue;
                var pb = Bounds(probe);
                float top = pb.max.y;
                float flatPen = TopRoughness(probe, pb);
                var flat = pb.center - tower.Center; flat.y = 0;
                // 细高的立法（竖着的条石 / 圆柱）容易倒，真人也很少这么放：按“高 / 最短边”扣分
                var bx = BoxOf(p, r); float slender = bx.y / Mathf.Max(0.001f, Mathf.Min(bx.x, bx.z));
                // 像真人一样一层层往上盖：先填低处（塔顶越低越好）、平放（细高扣分）、顶面平、靠近塔心；再加物理试放的晃动
                // 底面支撑：底面 5 个探测点（中心 + 四角）被托住的越多越好；只有中间托着（头重脚轻，比如正放的柱头）扣分重
                float supPen = (5 - csup) * 0.012f + (csup <= 1 ? 0.06f : 0f);
                // 往塔顶上盖（真人的做法），不往四周铺：落点底面比当前塔顶低 3 cm 以上 = 在塔边上铺开，扣分；离塔心远扣分更重
                float spread = Mathf.Max(0, (topNow - 0.03f) - pb.min.y) * 3f;
                float score = top * 0.6f + spread + move * 15f + others * 8f + flatPen * 3f + flat.magnitude * 2.5f + Mathf.Max(0, slender - 0.9f) * 0.12f + supPen;
                if (score < best) { best = score; bi = i; bestTop = top; bestMove = move + others; }
            }
            Object.DestroyImmediate(probe);
            if (bi < 0) { // 都不稳：退回静态评分最好的
                bi = 0; lastInfo = $"试放 {n} 个都不稳，用静态最优";
            }
            else lastInfo = $"试放 {n}/{cands.Count} 个，选 #{bi}，塔顶 {bestTop:F3}，晃动 {bestMove * 1000:0} mm";
            rot = cands[bi].r; landOrigin = cands[bi].origin;
            center = cands[bi].origin + rot * (p.def.size * (Grid.U * 0.5f)) + Vector3.up * 0.01f;
            return true;
        }

        static Vector3 BoxOf(Piece p, Quaternion r)
        {
            var s = p.def.size * Grid.U; var mn = Vector3.one * 1e9f; var mx = -mn;
            for (int i = 0; i < 8; i++) { var v = r * new Vector3((i & 1) * s.x, ((i >> 1) & 1) * s.y, ((i >> 2) & 1) * s.z); mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); }
            return mx - mn;
        }

        static Bounds Bounds(GameObject g)
        {
            var cs = g.GetComponentsInChildren<Collider>(); var b = cs[0].bounds; foreach (var c in cs) b.Encapsulate(c.bounds); return b;
        }

        /// <summary>顶面平不平：在包围盒顶面 3×3 个点往下打射线（只打候选块自己），高度差越大越不平（圆顶 / 斜面朝上会被扣分）</summary>
        float TopRoughness(GameObject g, Bounds b)
        {
            var cols = g.GetComponentsInChildren<Collider>(); float mn = 1e9f, mx = -1e9f; int hits = 0;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    var o = new Vector3(Mathf.Lerp(b.min.x, b.max.x, 0.2f + 0.3f * i), b.max.y + 0.02f, Mathf.Lerp(b.min.z, b.max.z, 0.2f + 0.3f * j));
                    float best = -1;
                    foreach (var c in cols) if (c.Raycast(new Ray(o, Vector3.down), out var h, 0.2f)) best = Mathf.Max(best, o.y - h.distance);
                    if (best < 0) { mn = Mathf.Min(mn, b.min.y); continue; }
                    hits++; mn = Mathf.Min(mn, best); mx = Mathf.Max(mx, best);
                }
            if (hits == 0) return 0.05f;
            return Mathf.Max(0, Mathf.Max(mx, b.max.y - 0.001f) - mn);
        }

        static int Support(Piece p, Vector3 pos, Quaternion rot, out bool centerOk)
        {
            var s = p.def.size * Grid.U; int n = 0; centerOk = false; float minY = float.MaxValue;
            for (int i = 0; i < 8; i++) minY = Mathf.Min(minY, (pos + rot * new Vector3((i & 1) * s.x, ((i >> 1) & 1) * s.y, ((i >> 2) & 1) * s.z)).y);
            var b = BoxOf(p, rot); var mnv = Vector3.one * 1e9f;
            for (int i = 0; i < 8; i++) mnv = Vector3.Min(mnv, pos + rot * new Vector3((i & 1) * s.x, ((i >> 1) & 1) * s.y, ((i >> 2) & 1) * s.z));
            var pts = new[] { new Vector2(0.5f, 0.5f), new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.1f), new Vector2(0.1f, 0.9f), new Vector2(0.9f, 0.9f) };
            for (int k = 0; k < pts.Length; k++)
            {
                var w = new Vector3(mnv.x + pts[k].x * b.x, minY + 0.003f, mnv.z + pts[k].y * b.z);
                if (Physics.Raycast(w, Vector3.down, out _, 0.01f, Layers.PieceMask, QueryTriggerInteraction.Ignore)) { if (k == 0) centerOk = true; else n++; }
            }
            return n;
        }
    }
}
