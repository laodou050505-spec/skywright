// 直接抓取（方案第 4 节）：
//   · 捏住碎块 → 位置和角度都 1:1 跟手（以捏合点为支点）；
//   · 接近 90° 整数倍时吸过去（塔的格子朝向为准），轻“咔”一声；
//   · 在井口正上方张开手指 → 对缝吸附后物理落下；别处松手 / 防粘连松手 / 手跟丢 → 悬停原地（棘轮式转大角度）；
//   · 拿在井口上方时：井口铜环亮 + 塔顶显示落点投影。
using UnityEngine;

namespace Skywright
{
    [DefaultExecutionOrder(0)]
    public class Grabber : MonoBehaviour
    {
        public HandInput input;
        public Tower tower;
        public System.Action<Piece> onDropped, onGrabbed, onSnapClick;
        public Material ghostMat;

        class Grip { public Piece piece; public Vector3 offPos; public Quaternion offRot; public bool snapped; }
        readonly Grip[] grips = { new(), new() };
        GameObject ghost; MeshFilter ghostMf; MeshRenderer ghostMr;
        Transform dropLine, landRing; Material lineMat, ringMat;   // 落点指示：块底 → 落点的竖直金线 + 落点光环
        public bool Aiming { get; private set; }
        InputTuning T => InputTuning.I;

        public Piece Held(int side) => grips[side].piece;
        public bool IsHeld(Piece p) => grips[0].piece == p || grips[1].piece == p;

        void Start()
        {
            ghost = new GameObject("LandingGhost");
            ghost.transform.SetParent(transform, false);
            ghostMf = ghost.AddComponent<MeshFilter>();
            ghostMr = ghost.AddComponent<MeshRenderer>();
            var pa = PropArt.I;
            ghostMr.sharedMaterial = ghostMat ? ghostMat : pa ? pa.Glow(Texture2D.whiteTexture, new Color(1.0f, 0.78f, 0.4f, 0.26f), 0.5f) : DefaultGhostMat();
            ghostMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ghost.SetActive(false);
            if (pa)
            {
                lineMat = pa.Glow(pa.beam, new Color(1.6f, 1.1f, 0.5f, 0.8f), 1f);
                var l = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(l.GetComponent<Collider>()); l.name = "DropLine";
                dropLine = l.transform; dropLine.SetParent(transform, false); l.GetComponent<Renderer>().sharedMaterial = lineMat; l.SetActive(false);
                ringMat = pa.Glow(pa.ring, new Color(1.8f, 1.25f, 0.55f, 0.9f), 1f);
                var r = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(r.GetComponent<Collider>()); r.name = "LandRing";
                landRing = r.transform; landRing.SetParent(transform, false); r.GetComponent<Renderer>().sharedMaterial = ringMat; r.SetActive(false);
            }
        }

        static Material DefaultGhostMat()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "SW_Ghost" };
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0); m.renderQueue = 3000;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetColor("_BaseColor", new Color(1f, 0.82f, 0.45f, 0.35f));
            return m;
        }

        void Update()
        {
            if (!input || !tower) return;
            Aiming = false;
            for (int s = 0; s < 2; s++)
            {
                var h = input.hands[s];
                var g = grips[s];
                if (g.piece && !g.piece) g.piece = null;
                if (g.piece == null && input.pinchDown[s] && h.tracked) TryGrab(s, h);
                if (g.piece != null)
                {
                    if (input.released[s] != ReleaseKind.None || !h.pinch) { Release(s, input.released[s]); continue; }
                    Follow(s, h);
                }
            }
            UpdateGhost();
        }

        void TryGrab(int side, Hand h)
        {
            Piece best = null; float bestD = float.MaxValue;
            foreach (var c in Physics.OverlapSphere(h.pinchPoint, T.grabRadius, Layers.FreeMask, QueryTriggerInteraction.Collide))
            {
                var p = c.GetComponentInParent<Piece>();
                if (!p || IsHeld(p) || p.state is not (PieceState.Waiting or PieceState.Hover)) continue;
                float d = Vector3.Distance(c.ClosestPoint(h.pinchPoint), h.pinchPoint);
                if (d < bestD) { bestD = d; best = p; }
            }
            if (!best) return;
            var g = grips[side];
            g.piece = best;
            var inv = Quaternion.Inverse(h.rot);
            g.offPos = inv * (best.transform.position - h.pinchPoint);
            g.offRot = inv * best.transform.rotation;
            g.snapped = false;
            best.SetFree(PieceState.Held);
            onGrabbed?.Invoke(best);
        }

        void Follow(int side, Hand h)
        {
            var g = grips[side]; var p = g.piece;
            var rot = h.rot * g.offRot;
            // 90° 吸附（塔的格子朝向为准）
            var snapped = SnapRot(rot, tower.Frame, out float ang);
            float w = Mathf.InverseLerp(T.snapAngle, T.snapFull, ang);
            bool nowSnapped = ang <= T.snapFull;
            if (nowSnapped && !g.snapped) onSnapClick?.Invoke(p);
            g.snapped = nowSnapped;
            rot = Quaternion.Slerp(rot, snapped, w * w * (3 - 2 * w));
            // 以捏合点为支点：手的等效朝向 = rot * offRot⁻¹
            var pos = h.pinchPoint + rot * Quaternion.Inverse(g.offRot) * g.offPos;
            p.transform.SetPositionAndRotation(pos, rot);
        }

        void Release(int side, ReleaseKind kind)
        {
            var g = grips[side]; var p = g.piece; g.piece = null;
            if (!p) return;
            bool canLand = Landing(p, out var landPos, out _, out bool overlapped);
            bool drop = kind == ReleaseKind.Open && canLand;
            if (!drop) { p.SetFree(PieceState.Hover); return; }   // 别处松手 / 防粘连 / 跟丢：悬停原地
            // 对缝吸附：已经接近格子就推正（角度 ≤ seamAngle，水平偏差 ≤ seamDistance）
            var rot = p.transform.rotation;
            var snapped = SnapRot(rot, tower.Frame, out float ang);
            if (ang <= T.seamAngle) rot = snapped;
            var pos = overlapped ? landPos + Vector3.up * 0.003f : p.transform.position;
            p.transform.SetPositionAndRotation(pos, rot);
            if (ang <= T.seamAngle) p.transform.position += SeamDelta(p);
            p.rb.position = p.transform.position; p.rb.rotation = p.transform.rotation;
            tower.Add(p);
            p.Drop();
            onDropped?.Invoke(p);
        }

        /// <summary>水平方向推到半格网格上（偏差在 seamDistance 以内才推）</summary>
        Vector3 SeamDelta(Piece p)
        {
            var inv = Quaternion.Inverse(tower.Frame);
            var s = p.def.size * Grid.U;
            float minX = float.MaxValue, minZ = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                var w = p.transform.TransformPoint(new Vector3((i & 1) * s.x, ((i >> 1) & 1) * s.y, ((i >> 2) & 1) * s.z));
                var l = inv * (w - tower.Center);
                minX = Mathf.Min(minX, l.x); minZ = Mathf.Min(minZ, l.z);
            }
            float step = Grid.U * 0.5f;
            float dx = Mathf.Round(minX / step) * step - minX, dz = Mathf.Round(minZ / step) * step - minZ;
            if (Mathf.Abs(dx) > T.seamDistance) dx = 0;
            if (Mathf.Abs(dz) > T.seamDistance) dz = 0;
            return tower.Frame * new Vector3(dx, 0, dz);
        }

        /// <summary>落点：从当前位置往下扫；如果现在就插在塔里，从上方 30 cm 往下扫</summary>
        public bool Landing(Piece p, out Vector3 pos, out Quaternion rot, out bool overlapped)
        {
            pos = p.transform.position; rot = p.transform.rotation; overlapped = false;
            if (!tower.OverWell(p.Center)) return false;
            overlapped = ShapeQuery.Overlaps(p, pos, rot, Layers.PieceMask);
            var from = overlapped ? pos + Vector3.up * 0.3f : pos;
            if (!ShapeQuery.Cast(p, from, rot, Vector3.down, 2.5f, Layers.PieceMask, out float dist)) return false;
            pos = from + Vector3.down * dist;
            if (overlapped && pos.y < p.transform.position.y - 0.001f) overlapped = false;   // 扫下来比现在还低：其实没插进去
            overlapped |= pos.y > p.transform.position.y;
            return tower.FootprintInside(p, pos, rot);   // 底面伸出井口：不让落（松手只会悬停）
        }

        void UpdateGhost()
        {
            Piece shown = null; Vector3 lp = default; Quaternion lr = default;
            for (int s = 0; s < 2 && !shown; s++)
            {
                var p = grips[s].piece;
                if (p && Landing(p, out lp, out lr, out _)) shown = p;
            }
            Aiming = shown;
            ghost.SetActive(shown);
            if (dropLine) { dropLine.gameObject.SetActive(shown); landRing.gameObject.SetActive(shown); }
            if (!shown) return;
            var art = PieceArt.I;
            ghostMf.sharedMesh = art && art.Has(shown.def.shape) ? art.meshes[(int)shown.def.shape] : shown.def.mesh;
            ghost.transform.SetPositionAndRotation(lp + Vector3.up * 0.001f, lr);
            if (dropLine)
            {
                // 竖直金线：从手里块的底面中心连到落点的顶面中心（正对眼睛的竖条）
                var b = shown.view ? shown.view.bounds : new Bounds(shown.Center, Vector3.one * 0.05f);
                var gb = ghostMr.bounds;
                Vector3 top = new(b.center.x, b.min.y, b.center.z), bot = new(gb.center.x, gb.max.y, gb.center.z);
                float len = Mathf.Max(0.001f, top.y - bot.y);
                var cam = Camera.main ? Camera.main.transform.position : top + Vector3.back;
                var mid = (top + bot) * 0.5f; var toCam = cam - mid; toCam.y = 0;
                dropLine.SetPositionAndRotation(mid, Quaternion.LookRotation(toCam.sqrMagnitude > 1e-6f ? -toCam.normalized : Vector3.forward, Vector3.up));
                dropLine.localScale = new Vector3(0.004f, len, 1);
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
                landRing.SetPositionAndRotation(new Vector3(gb.center.x, gb.min.y + 0.002f, gb.center.z), Quaternion.Euler(90, 0, 0));
                landRing.localScale = Vector3.one * (Mathf.Max(gb.size.x, gb.size.z) * 1.35f) * pulse;
            }
        }

        /// <summary>把朝向吸到塔格子朝向的 24 种直角朝向里最近的一种</summary>
        public static Quaternion SnapRot(Quaternion q, Quaternion frame, out float angle)
        {
            var inv = Quaternion.Inverse(frame);
            var l = inv * q;
            Vector3 up = Axis(l * Vector3.up);
            Vector3 fw = l * Vector3.forward; fw -= Vector3.Dot(fw, up) * up; fw = Axis(fw);
            if (Mathf.Abs(Vector3.Dot(fw, up)) > 0.5f) fw = Axis(Vector3.Cross(up, Axis(l * Vector3.right)));
            var s = frame * Quaternion.LookRotation(fw, up);
            angle = Quaternion.Angle(q, s);
            return s;
        }

        static Vector3 Axis(Vector3 v)
        {
            float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
            if (ax >= ay && ax >= az) return new Vector3(Mathf.Sign(v.x), 0, 0);
            if (ay >= az) return new Vector3(0, Mathf.Sign(v.y), 0);
            return new Vector3(0, 0, Mathf.Sign(v.z));
        }
    }

    /// <summary>按碎块的碰撞体形状做扫掠 / 重叠查询（不依赖碎块自己的刚体和层）</summary>
    public static class ShapeQuery
    {
        static readonly RaycastHit[] hits = new RaycastHit[16];

        public static bool Cast(Piece p, Vector3 pos, Quaternion rot, Vector3 dir, float max, int mask, out float dist)
        {
            dist = max; bool any = false; float u = Grid.U;
            foreach (var c in p.def.colliders)
            {
                float d;
                switch (c.kind)
                {
                    case ColliderSpec.Kind.Sphere:
                        if (Physics.SphereCast(pos + rot * (c.center * u), c.radius * u, dir, out var hs, max, mask, QueryTriggerInteraction.Ignore)) { d = hs.distance; break; }
                        continue;
                    default:
                    {
                        Vector3 mn = c.kind == ColliderSpec.Kind.Box ? c.min * u : c.convex.bounds.min, mx = c.kind == ColliderSpec.Kind.Box ? c.max * u : c.convex.bounds.max;
                        if (Physics.BoxCast(pos + rot * ((mn + mx) * 0.5f), (mx - mn) * 0.5f, dir, out var hb, rot, max, mask, QueryTriggerInteraction.Ignore)) { d = hb.distance; break; }
                        continue;
                    }
                }
                if (d < dist) { dist = d; any = true; }
            }
            return any;
        }

        public static bool Overlaps(Piece p, Vector3 pos, Quaternion rot, int mask)
        {
            float u = Grid.U;
            foreach (var c in p.def.colliders)
            {
                if (c.kind == ColliderSpec.Kind.Sphere) { if (Physics.CheckSphere(pos + rot * (c.center * u), c.radius * u - 0.001f, mask, QueryTriggerInteraction.Ignore)) return true; continue; }
                Vector3 mn = c.kind == ColliderSpec.Kind.Box ? c.min * u : c.convex.bounds.min, mx = c.kind == ColliderSpec.Kind.Box ? c.max * u : c.convex.bounds.max;
                if (Physics.CheckBox(pos + rot * ((mn + mx) * 0.5f), (mx - mn) * 0.5f - Vector3.one * 0.001f, rot, mask, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }
    }
}
