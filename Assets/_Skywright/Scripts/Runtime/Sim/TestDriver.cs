// 自动测试：用模拟手把整关打一遍（规范第 5 条）。
// 流程：手从身前伸到云口 → 捏住当前块 → （奇数块转 90°）→ 搬到塔顶上方 → 张开手指 → 等塔放稳 → 下一块。
// 落点：在塔顶附近若干候选位置里挑“落下后最低、离中心最近”的（白模阶段的简单机器人；D2 换成模拟评估最稳的）。
// 结果写进日志 [SW-TEST]，截图存 Docs/进度截图。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public class TestDriver : MonoBehaviour
    {
        public SkyGame game;
        public int side = 1;
        public int maxPieces = 40;
        public bool rotateOdd = true;
        public string shotDir;
        public bool done;
        public string report = "";
        public float handSpeed = 0.6f;   // 米/秒

        Hand Cur => HandInput.SimHand[side];
        public bool observe;
        public bool smart = true;   // 用试放规划
        BotPlanner planner;
        Camera obsCam;

        /// <summary>侧面观察相机（只用来截图看塔）</summary>
        Camera Observer()
        {
            var tower = game.tower;
            if (!obsCam) { obsCam = new GameObject("ObserverCam").AddComponent<Camera>(); obsCam.enabled = false; obsCam.fieldOfView = 40; obsCam.nearClipPlane = 0.02f; }
            var look = tower.Center; look.y = tower.TopY - 0.12f;
            obsCam.transform.position = look + tower.Frame * new Vector3(0.55f, 0.18f, -0.6f);
            obsCam.transform.LookAt(look);
            return obsCam;
        }

        public static TestDriver Launch(int level, int maxPieces = 40, string shotDir = null, bool observe = false)
        {
            var g = FindAnyObjectByType<SkyGame>();
            foreach (var old in g.GetComponents<TestDriver>()) Destroy(old);
            var d = g.gameObject.AddComponent<TestDriver>();
            d.game = g; d.maxPieces = maxPieces; d.shotDir = shotDir; d.observe = observe;
#if UNITY_EDITOR
            if (level < 0) g.flow.DebugEndless(); else   // −1 = 无尽（调试入口只在编辑器里有；11-28 漏了这层条件，打包编译失败）
#endif
            g.StartLevel(Mathf.Max(0, level));
            d.StartCoroutine(d.Run());
            return d;
        }

        IEnumerator Glide(Vector3 to, Quaternion rot, bool pinch, float minDur = 0.15f)
        {
            var h = Cur;
            Vector3 from = h.tracked ? h.pinchPoint : to;
            Quaternion r0 = h.tracked ? h.rot : rot;
            float dur = Mathf.Max(minDur, Vector3.Distance(from, to) / handSpeed), t = 0;
            while (t < dur)
            {
                t += Time.deltaTime; float k = Mathf.SmoothStep(0, 1, t / dur);
                SimHands.Pose(side, Vector3.Lerp(from, to, k), Quaternion.Slerp(r0, rot, k), pinch);
                yield return null;
            }
            SimHands.Pose(side, to, rot, pinch);
            yield return null;
        }

        void Log(string s) { Debug.Log("[SW-TEST] " + s); report += s + "\n"; }

        IEnumerator Run()
        {
            float w0 = 0; while (game.state != GameState.Playing && w0 < 8f) { w0 += Time.deltaTime; yield return null; }   // 无尽从菜单进局要等巨神沉下去
            if (game.Endless) game.onMilestone += st => Log($"  ★ 升到第 {st + 1} 层「{game.Level.zh}」 塔高 {game.tower.Height * 100:0.0}cm  掉 {game.tower.fallenCount}");
            Grabber.freeRotate = true;   // 机器人 = 理想玩家，角度完全跟手
            SimHands.scripted = true;
            var tower = game.tower; var sp = game.spawner; var cam = game.head.transform;
            var rest = cam.position + cam.forward * 0.3f + Vector3.down * 0.25f + cam.right * 0.12f;
            var baseRot = tower.Frame;
            SimHands.Pose(side, rest, baseRot, false);
            SimHands.Hide(1 - side);
            int placed = 0;
            float t0 = Time.time;
            while (placed < maxPieces && game.state is GameState.Playing or GameState.Holding)
            {
                // 达标就停手，等稳住 3 秒（真人也是这样）；如果塔晃到掉回目标以下再接着放
                if (game.Progress >= 1f && !game.Crowning)   // 封顶时接着放（当前块就是金柱头）
                {
                    float hw = 0;
                    while (hw < 6f && game.Progress >= 1f && game.state is GameState.Playing or GameState.Holding) { hw += Time.deltaTime; yield return null; }
                    if (game.state is not (GameState.Playing or GameState.Holding)) break;
                    if (game.Progress >= 1f) continue;
                }
                // 11-27：像会玩的真人一样用工具——起风预警时先冻结塔顶（有冻结可用的话），风来时先不放块，等风停
                var wind = game.GetComponent<Wind>(); var spells = game.spells;
                if (wind && wind.Active)
                {
                    if (spells && spells.CanCast(Spell.Freeze) && wind.Warning && spells.Cast(Spell.Freeze)) Log("  起风预警：冻结塔顶");
                    float ww = 0; while (wind.Active && ww < 10f && game.state is GameState.Playing or GameState.Holding) { ww += Time.deltaTime; yield return null; }
                }
                // 11-28：塔顶是没冻住的弹簧 → 先冻住（真人看了提示也会这样）
                if (spells && spells.CanCast(Spell.Freeze))
                {
                    Piece topP = null; float ty = -9;
                    foreach (var q in tower.pieces) if (q && q.state is PieceState.Placed or PieceState.Frozen && q.WorldBounds().max.y > ty) { ty = q.WorldBounds().max.y; topP = q; }
                    if (topP && topP.mat == Mat.Spring && topP.state != PieceState.Frozen && spells.Cast(Spell.Freeze)) Log("  塔顶是弹簧：冻结");
                }
                float wait = 0;
                while ((!sp.current || sp.current.state != PieceState.Waiting) && wait < 6f && game.state is GameState.Playing or GameState.Holding) { wait += Time.deltaTime; yield return null; }
                if (game.state is not (GameState.Playing or GameState.Holding)) break;
                var p = sp.current;
                if (!p) { Log("等不到新块"); break; }
                // 伸手去捏
                yield return Glide(p.Center, baseRot, false);
                SimHands.Pose(side, p.Center, baseRot, true);
                yield return null; yield return null;
                if (game.grabber.Held(side) != p) { Log($"第 {placed + 1} 块 {p.def.zh} 没捏到"); yield return Glide(rest, baseRot, false); continue; }
                // 选落点：独立物理场景里试放，挑最稳的（D2）；规划失败退回旧的静态评分
                var rot = baseRot * (rotateOdd && placed % 2 == 1 ? Quaternion.Euler(0, 90, 0) : Quaternion.identity);
                Vector3 target;
                planner ??= new BotPlanner();
                Vector3 pc = default; Quaternion pr = rot;
                bool planned = smart && planner.Plan(game, p, out pc, out pr);
                if (planned) { target = pc; rot = pr; } else target = ChooseTarget(p, rot);
                // 搬过去（先抬高再平移再下降，避免从塔侧面穿过）
                var lift = p.Center; lift.y = Mathf.Max(lift.y, target.y + 0.06f);
                yield return Glide(lift, baseRot, true);
                var above = target + Vector3.up * 0.06f;
                yield return Glide(above, rot, true, 0.4f);
                yield return Glide(target, rot, true, 0.2f);
                // 松手
                SimHands.Pose(side, target, rot, false);
                yield return null;
                // 理想玩家：松手后把块摆到规划的落点正上方 4 mm（排除模拟手的误差，测的是关卡本身能不能过）
                if (planned && p && p.rb && !p.rb.isKinematic && p.state == PieceState.Falling)
                {
                    // 塔在规划后的这两秒里可能又落定 / 挪了几毫米：松手时从上往下重新扫一次落点高度
                    var o = planner.landOrigin; var from = o + Vector3.up * 0.3f;
                    if (ShapeQuery.Cast(p, from, rot, Vector3.down, 0.6f, Layers.PieceMask, out float dd)) o = from + Vector3.down * dd;
                    o += Vector3.up * 0.003f;
                    p.transform.SetPositionAndRotation(o, rot); p.rb.position = o; p.rb.rotation = rot; p.rb.linearVelocity = Vector3.zero; p.rb.angularVelocity = Vector3.zero;
                }
                placed++;
                yield return Glide(rest, baseRot, false);
                // 等放稳
                float st = 0;
                while (st < 5f && !(tower.Settled && sp.current && sp.current.state == PieceState.Waiting) && game.state is GameState.Playing or GameState.Holding) { st += Time.deltaTime; yield return null; }
                // 金球攒下的能量：塔顶活动的块多了就冻结（留一份给起风前用）
                if (spells && spells.charges >= 2 && tower.pieces.FindAll(x => x && x.state == PieceState.Placed).Count >= 4 && spells.Cast(Spell.Freeze)) Log("  能量多了：冻结塔顶");
                Log($"第 {placed} 块 {p.def.zh}·{PieceMats.Defs[p.mat].zh}（{planner?.lastInfo}）→ {p.state}  塔高 {tower.Height * 100:0.0}cm  进度 {game.Progress * 100:0}%  下沉 {tower.sunk * 100:0.0}cm  冻结 {tower.frozenRoot.transform.childCount - 1}  掉 {tower.fallenCount}");
                if (shotDir != null && placed % 5 == 0) Shots.Save(game.head, $"{shotDir}/play_{placed:00}.png");
                if (shotDir != null && observe) Shots.Save(Observer(), $"{shotDir}/obs_{placed:00}.png", 900, 1100);
            }
            // 等稳住 / 爆发结束
            float wt = 0;
            while (wt < 12f && game.state is GameState.Playing or GameState.Holding or GameState.Burst) { wt += Time.deltaTime; yield return null; }
            planner?.Dispose(); planner = null;
            float tw = 0; while (game.state == GameState.Burst && tw < 12f) { tw += Time.deltaTime; yield return null; }   // 等判胜算完星
            Log($"结束：{game.state}  用块 {placed}  塔高 {tower.Height * 100:0.0}cm  掉 {tower.fallenCount}  星 {(game.state == GameState.Won ? game.LastStars : 0)}  用时 {Time.time - t0:0}s");
            done = true;
        }

        /// <summary>底面四个角（内缩 4 mm）和中心往下探：贴着下面东西（6 mm 以内）的点数</summary>
        int Support(Piece p, Vector3 pos, Quaternion rot, out bool centerOk)
        {
            var s = p.def.size * Grid.U; int n = 0; centerOk = false;
            float minY = float.MaxValue;
            for (int i = 0; i < 8; i++) minY = Mathf.Min(minY, (pos + rot * new Vector3((i & 1) * s.x, ((i >> 1) & 1) * s.y, ((i >> 2) & 1) * s.z)).y);
            var pts = new[] { new Vector2(0.5f, 0.5f), new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.08f), new Vector2(0.08f, 0.92f), new Vector2(0.92f, 0.92f) };
            for (int k = 0; k < pts.Length; k++)
            {
                // 在碎块局部的 x / z 平面取点（朝向是直角的，取包围盒底面）
                var local = new Vector3(pts[k].x * s.x, 0, pts[k].y * s.z);
                var w = pos + rot * local; w.y = minY + 0.003f;
                if (Physics.Raycast(w, Vector3.down, out var hit, 0.009f, Layers.PieceMask, QueryTriggerInteraction.Ignore)) { if (k == 0) centerOk = true; else n++; }
            }
            return n;
        }

        /// <summary>候选位置：塔中心附近 5×5 个点（间隔半格），选落下后最低、其次离中心最近</summary>
        Vector3 ChooseTarget(Piece p, Quaternion rot)
        {
            var tower = game.tower;
            var savedPos = p.transform.position; var savedRot = p.transform.rotation;
            // 用“包围盒中心”当捏合点：先算出这个朝向下包围盒中心相对物体原点的偏移
            var centerOff = rot * (p.def.size * (Grid.U * 0.5f));
            // 瞄准点：最上面 3 块的中心（塔顶在哪就往哪放），评分再加一项“离整座塔重心多远”
            var tops = new List<Piece>(); var mass = Vector3.zero; float mtot = 0;
            foreach (var q in tower.pieces) if (q && q.state is PieceState.Placed or PieceState.Frozen) { tops.Add(q); if (q.state == PieceState.Placed) { mass += q.Center * 1f; mtot += 1f; } }
            tops.Sort((a2, b2) => b2.WorldBounds().max.y.CompareTo(a2.WorldBounds().max.y));
            var aim = tower.Center;
            if (tops.Count > 0) { aim = Vector3.zero; int k = Mathf.Min(3, tops.Count); for (int i = 0; i < k; i++) aim += tops[i].Center; aim /= k; aim.y = tower.Center.y; aim = Vector3.Lerp(aim, tower.Center, 0.35f); }
            var com = mtot > 0 ? mass / mtot : tower.Center;
            float best = float.MaxValue; Vector3 bestC = aim + Vector3.up * (tower.TopY - tower.Center.y + 0.1f);
            for (int ix = -2; ix <= 2; ix++)
                for (int iz = -2; iz <= 2; iz++)
                {
                    var c = aim + tower.Frame * new Vector3(ix, 0, iz) * (Grid.U * 0.5f);
                    c.y = tower.TopY + 0.25f;
                    var origin = c - centerOff;
                    if (!ShapeQuery.Cast(p, origin, rot, Vector3.down, 2f, Layers.PieceMask, out float d)) continue;
                    if (!tower.FootprintInside(p, origin + Vector3.down * d, rot)) continue;
                    var landC = c + Vector3.down * d;
                    int support = Support(p, origin + Vector3.down * d, rot, out bool centerOk);
                    if (!centerOk && support < 3) continue;            // 底下悬空：会滑下去
                    var flat = landC - com; flat.y = 0; var toWell = landC - tower.Center; toWell.y = 0;
                    float score = landC.y * 10f + new Vector2(ix, iz).magnitude * 0.004f - support * 0.002f + flat.magnitude * 0.3f + toWell.magnitude * 0.3f;
                    if (score < best) { best = score; bestC = landC + Vector3.up * 0.012f; }
                }
            p.transform.SetPositionAndRotation(savedPos, savedRot);
            return bestC;
        }
    }

    /// <summary>
    /// 物理稳定性测试（不用手）：直接把条石交错叠成 n 层，放稳后强制下沉 sinkBy 米，
    /// 量每块相对塔底的位移；再静置 restSeconds 秒（加速 4 倍），量最大位移和是否有块掉。
    /// </summary>
    public class StackTest : MonoBehaviour
    {
        public SkyGame game; public bool done; public string report = "";
        public static StackTest Launch(int n, float sinkBy, float restSeconds)
        {
            var g = FindAnyObjectByType<SkyGame>();
            var t = g.gameObject.AddComponent<StackTest>(); t.game = g;
            t.StartCoroutine(t.Run(n, sinkBy, restSeconds));
            return t;
        }
        void Log(string s) { Debug.Log("[SW-STACK] " + s); report += s + "\n"; }
        float layerY;

        IEnumerator Run(int n, float sinkBy, float rest)
        {
            var tower = game.tower;
            game.StartLevel(0); game.spawner.Clear();
            yield return new WaitForSeconds(0.3f);
            // 叠叠乐叠法：每层 3 根条石并排，上下层转 90°
            for (int i = 0; i < n; i++)
            {
                int layer = i / 3, k = i % 3;
                var p = Piece.Create(Shape.Bar, k == 1 ? Mat.Terra : Mat.Stone, tower.transform);
                var rot = tower.Frame * Quaternion.Euler(0, layer % 2 == 0 ? 0 : 90, 0);
                var c = p.def.size * (Grid.U * 0.5f);
                var side = rot * new Vector3(0, 0, (k - 1) * Grid.U);
                float y = k == 0 ? tower.TopY : layerY;
                if (k == 0) layerY = y;
                p.transform.rotation = rot;
                p.transform.position = tower.Center + side + new Vector3(0, y - tower.Center.y + 0.003f, 0) - rot * new Vector3(c.x, 0, c.z);
                p.rb.position = p.transform.position; p.rb.rotation = rot;
                tower.Add(p); p.Drop();
                float w = 0; while (w < 3f && !(tower.Settled && p.state != PieceState.Falling)) { w += Time.deltaTime; yield return null; }
            }
            Log($"叠了 {n} 层：塔高 {tower.Height * 100:0.0}cm  塔顶 {tower.TopY:0.000}  目标 {tower.topTarget:0.000}  下沉 {tower.sunk * 100:0.0}cm");
            var rel0 = new Dictionary<Piece, Vector3>();
            foreach (var p in tower.pieces) if (p && p.rb) rel0[p] = p.rb.position - tower.frozenRoot.position;
            float s0 = tower.sunk;
            tower.topTarget -= sinkBy;
            float t = 0; while (t < 20f && tower.sunk - s0 < sinkBy - 0.003f) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.5f);
            float maxD = 0; int alive = 0;
            foreach (var kv in rel0) if (kv.Key && kv.Key.rb) { alive++; maxD = Mathf.Max(maxD, Vector3.Distance(kv.Key.rb.position - tower.frozenRoot.position, kv.Value)); }
            Log($"强制下沉 {(tower.sunk - s0) * 100:0.0}cm 用时 {t:0.0}s：还在动态的 {alive} 块，相对塔底最大位移 {maxD * 1000:0.0}mm  掉 {tower.fallenCount}");
            // 静置
            rel0.Clear(); foreach (var p in tower.pieces) if (p && p.rb) rel0[p] = p.rb.position - tower.frozenRoot.position;
            Time.timeScale = 4f; float r = 0; float maxV = 0;
            while (r < rest) { r += Time.deltaTime; foreach (var p in tower.pieces) if (p && p.rb) maxV = Mathf.Max(maxV, p.rb.linearVelocity.magnitude); yield return null; }
            Time.timeScale = 1f;
            maxD = 0; foreach (var kv in rel0) if (kv.Key && kv.Key.rb) maxD = Mathf.Max(maxD, Vector3.Distance(kv.Key.rb.position - tower.frozenRoot.position, kv.Value));
            Log($"静置 {rest:0}s：最大位移 {maxD * 1000:0.00}mm  最大速度 {maxV * 1000:0.0}mm/s  掉 {tower.fallenCount}");
            done = true;
        }
    }

    public static class Shots
    {
        public static void Save(Camera cam, string path, int w = 1600, int h = 1000)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevT = cam.targetTexture; var prevA = RenderTexture.active;
            var prevClear = cam.backgroundColor;
            cam.backgroundColor = new Color(0.12f, 0.12f, 0.13f, 1);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            cam.targetTexture = prevT; RenderTexture.active = prevA; cam.backgroundColor = prevClear;
            RenderTexture.ReleaseTemporary(rt);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
