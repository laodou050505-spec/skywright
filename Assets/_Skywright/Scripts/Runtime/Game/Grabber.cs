// 直接抓取（方案第 4 节；11-26 两轴 → 11-27 用户改为三轴，且转完一根轴的一档可以接着转另一根）：
//   · 捏住碎块 → 位置 1:1 跟手；角度只认三根轴：竖轴（像拧桌上的旋钮）、视线横轴（玩家→井口方向，像拧门把手）、
//     左右横轴（手腕上下翻，像翻书页）；先转过 axisLock 的那根轴生效，其他两根暂时不理；
//   · 11-27 用户：人手不可能正好转 90° → 棘轮：手腕往一个方向转一点（rotTrigger，约 25°）碎块就自己平滑转满 90°、“咔”一声；
//     再拧 25° 再转 90°；手腕回正是空转（不会把碎块转回去）→ x 转 90°、回正、再拧 y 就是接着转 y 90°；
//     没到 25° 时碎块微微跟手偏一点（最多约 9°，看得出在响应），没触发就松手 → 回到原来的整档；松手一定落在整档上；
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
        public System.Action<Piece> onDropped, onGrabbed, onSnapClick, onHovered;
        public Material ghostMat;

        class Grip
        {
            public Piece piece; public Vector3 offPos; public Quaternion offRot; public bool snapped;
            // 两轴旋转
            public Quaternion baseRot, from, hand0, handPrev; public Vector3 off0, axisH;
            public float yaw, roll, pitch, blend; public int axis = -1, step;   // axis / step：正在转的那根轴（-1 没有）和方向（±1）
            public float animT; public float[] slack = new float[3];             // animT：自动转 90° 的进度；slack：手腕回正时要先“空转”掉的角度（棘轮）
            public Vector3 axisP;                                                // 左右横轴（塔格子的水平轴，和视线横轴垂直）
            public float overT;                                                  // 超过触发角度已经多久（要保持 0.1 秒才转，搬动中一闪而过的手腕角度不算）
            public float leadFrac; public int leadAxis = -1, leadSign;           // 拧的进度（0～1，金色弧线用）、哪根轴、方向
        }
        /// <summary>机器人打关用：角度完全跟手（它测的是关卡本身能不能过）</summary>
        public static bool freeRotate;
        /// <summary>12-12 用户选定：旋转改为“完全跟手、松手吸附到最近的直角”（拧手腕触发 90° 的棘轮是要学的特殊手势，不符合直觉）。
        ///   拿着时石块跟手转，靠近直角时有一点磁吸（snapAngle）；井口上方的金色虚影显示的是吸附后的朝向 = 松手落下的样子。
        ///   false = 跟手（默认）；true = 旧的三轴棘轮（代码保留）</summary>
        public const bool Ratchet = false;
        /// <summary>塔达标“稳住”、破顶、结算时：不能再抓块（SkyGame 每帧设置）</summary>
        public bool locked;
        /// <summary>封顶时只能拿这一块（金柱头）；null = 不限</summary>
        public Piece onlyPiece;
        float lockedHintCd;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => freeRotate = false;
        readonly Grip[] grips = { new(), new() };
        GameObject ghost; MeshFilter ghostMf; MeshRenderer ghostMr;
        Transform dropLine, landRing; Material lineMat, ringMat;   // 落点指示：块底 → 落点的竖直金线 + 落点光环
        public bool Aiming { get; private set; }
        /// <summary>金色弧线用：这只手正在拧哪根轴（世界方向）、往哪边、拧到了几成（0～1；没捏 / 正在自动转时为 0），以及碎块中心和大小</summary>
        public bool TwistInfo(int side, out Vector3 axis, out int sign, out float frac, out Vector3 center, out float radius)
        {
            var g = grips[side]; axis = Vector3.up; sign = 1; frac = 0; center = default; radius = 0.05f;
            if (!Ratchet || !g.piece || freeRotate || g.leadAxis < 0) return false;
            axis = g.leadAxis == 0 ? Vector3.up : g.leadAxis == 1 ? g.axisH : g.axisP; sign = g.leadSign; frac = g.axis >= 0 ? 0f : g.leadFrac;
            var b = g.piece.WorldBounds(); center = b.center; radius = b.extents.magnitude + 0.025f;
            return true;
        }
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
            ghostMr.sharedMaterial = ghostMat ? ghostMat : pa ? pa.Glow(Texture2D.whiteTexture, new Color(0.95f, 0.8f, 0.5f, 0.2f), 0.4f) : DefaultGhostMat();
            ghostMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ghost.SetActive(false);
            if (pa)
            {
                lineMat = pa.Glow(pa.beam, new Color(1.1f, 0.85f, 0.5f, 0.5f), 1f);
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

        /// <summary>暂停时：手里的碎块悬停原地</summary>
        public void ReleaseAll()
        {
            for (int s = 0; s < 2; s++) { var p = grips[s].piece; grips[s].piece = null; if (p) p.SetFree(PieceState.Hover); }
            if (ghost) ghost.SetActive(false); if (dropLine) dropLine.gameObject.SetActive(false); Aiming = false;
        }

        void Update()
        {
            if (!input || !tower) return;
            if (Time.timeScale == 0f) return;   // 暂停：不能抓
            Aiming = false;
            for (int s = 0; s < 2; s++)
            {
                var h = input.hands[s];
                var g = grips[s];
                if (!g.piece) g.piece = null;   // 手里的块被销毁（散落清理 / 换块）后清掉引用
                if (g.piece == null && input.pinchDown[s] && h.tracked)
                {
                    if (!locked) TryGrab(s, h);
                    else if (Time.unscaledTime > lockedHintCd) { Sfx.Play("ui_hover", h.pinchPoint, 0.5f, 0.7f); lockedHintCd = Time.unscaledTime + 1f; }   // 锁着：捏了只有一声闷响（名牌上写着为什么）
                }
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
                if (onlyPiece && p != onlyPiece) continue;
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
            g.baseRot = SnapRot(best.transform.rotation, tower.Frame, out _);
            g.from = best.transform.rotation; g.blend = 0;
            g.hand0 = g.handPrev = h.rot; g.off0 = best.transform.position - h.pinchPoint;
            g.yaw = g.roll = g.pitch = 0; g.axis = -1; g.step = 0; g.animT = 0; g.slack[0] = g.slack[1] = g.slack[2] = 0; g.overT = 0; g.leadFrac = 0; g.leadAxis = -1;
            // 捏住时自动摆正到格子方向：歪得明显（> 8°）时响一声轻“嗒”，让人知道是自己摆正的（12-11 PICO 反馈）
            if (Quaternion.Angle(best.transform.rotation, g.baseRot) > 8f) Sfx.Play("snap_click", best.Center, 0.35f, 1.25f);
            // 横轴 = 塔格子的水平轴里最接近玩家视线水平朝向的那根（碎块常在头正前下方，“头 → 碎块”的水平分量太小不可靠）
            var fwd = Camera.main ? Camera.main.transform.forward : Vector3.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Camera.main ? Camera.main.transform.up : Vector3.forward; fwd.y = 0;   // 正低头看时用头顶方向
            var fx = tower.Frame * Vector3.right; var fz = tower.Frame * Vector3.forward;
            g.axisH = Mathf.Abs(Vector3.Dot(fwd, fx)) > Mathf.Abs(Vector3.Dot(fwd, fz)) ? fx * Mathf.Sign(Vector3.Dot(fwd, fx)) : fz * Mathf.Sign(Vector3.Dot(fwd, fz));
            g.axisP = Vector3.Cross(Vector3.up, g.axisH).normalized;   // 玩家的左右方向（也是塔格子的水平轴）
            best.SetFree(PieceState.Held);
            onGrabbed?.Invoke(best);
        }

        /// <summary>四元数 q 绕单位轴 a 的扭转角（度，-180～180）</summary>
        static float Twist(Quaternion q, Vector3 a)
        {
            float d = q.x * a.x + q.y * a.y + q.z * a.z;
            float ang = 2f * Mathf.Atan2(d, q.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0, ang);
        }

        /// <summary>手转的连续角度 → 显示角度：90° 一档，档位附近粘住，过半吸到下一档（连续、无跳变）</summary>
        float Detent(float a, out int step)
        {
            step = Mathf.RoundToInt(a / 90f);
            float r = a - step * 90f;                        // -45～45
            float k = Mathf.Pow(Mathf.Clamp01(Mathf.Abs(r) / 45f), Mathf.Max(1f, T.detentPower));
            return step * 90f + Mathf.Sign(r) * 45f * k;
        }

        Quaternion AxisRot(Grip g, float ang) => AxisRotOn(g, g.axis, ang);
        static Quaternion AxisRotOn(Grip g, int axis, float ang) => axis switch
        {
            0 => Quaternion.AngleAxis(ang, Vector3.up),
            1 => Quaternion.AngleAxis(ang, g.axisH),
            2 => Quaternion.AngleAxis(ang, g.axisP),
            _ => Quaternion.identity,
        };

        void Follow(int side, Hand h)
        {
            var g = grips[side]; var p = g.piece;
            if (Ratchet && !freeRotate) { FollowTwoAxis(g, h, p); return; }
            var rot = h.rot * g.offRot;
            // 90° 吸附（塔的格子朝向为准）
            var snapped = SnapRot(rot, tower.Frame, out float ang);
            float w = Mathf.InverseLerp(T.snapAngle, T.snapFull, ang);
            bool nowSnapped = ang <= T.snapFull;
            // 转到了“另一个”直角朝向才算转过一次（咔一声、教学第 2 步过关）；刚捏住时本来就在直角上，不算
            if (nowSnapped && !g.snapped && Quaternion.Angle(snapped, g.baseRot) > 45f) { onSnapClick?.Invoke(p); g.baseRot = snapped; }
            g.snapped = nowSnapped;
            rot = Quaternion.Slerp(rot, snapped, w * w * (3 - 2 * w));
            // 以捏合点为支点：手的等效朝向 = rot * offRot⁻¹
            var pos = h.pinchPoint + rot * Quaternion.Inverse(g.offRot) * g.offPos;
            p.transform.SetPositionAndRotation(pos, rot);
        }

        static float Acc(Grip g, int axis) => axis == 0 ? g.yaw : axis == 1 ? g.roll : axis == 2 ? g.pitch : 0f;
        static void SetAcc(Grip g, int axis, float v) { if (axis == 0) g.yaw = v; else if (axis == 1) g.roll = v; else g.pitch = v; }
        const float AnimSec = 0.18f, LeadK = 0.35f;

        /// <summary>把正在转的 90° 并进碎块的基准朝向（以捏合点为支点）</summary>
        void Commit(Grip g)
        {
            if (g.axis < 0) return;
            var C = AxisRot(g, g.step * 90f);
            g.baseRot = C * g.baseRot; g.off0 = C * g.off0;
            g.axis = -1; g.step = 0; g.animT = 0;
        }

        void FollowTwoAxis(Grip g, Hand h, Piece p)   // （名字沿用，现在是三轴棘轮）
        {
            // 手这一帧相对上一帧转了多少，分解到三根轴；先抵掉棘轮的“空转”余量（手腕回正），剩下的才累加
            var dq = h.rot * Quaternion.Inverse(g.handPrev); g.handPrev = h.rot;
            var axes = new[] { Vector3.up, g.axisH, g.axisP };
            for (int k = 0; k < 3; k++)
            {
                float d = Twist(dq, axes[k]);
                float sl = g.slack[k];
                if (sl != 0f && Mathf.Sign(d) != Mathf.Sign(sl))
                {
                    float left = sl + d;                                    // 往回转：先吃掉余量
                    if (Mathf.Sign(left) == Mathf.Sign(sl)) { g.slack[k] = left; d = 0f; }
                    else { g.slack[k] = 0f; d = left; }
                }
                if (g.axis < 0) SetAcc(g, k, Acc(g, k) + d);
                else if (k != g.axis) SetAcc(g, k, 0f);                      // 自动转的时候别的轴不攒
            }
            if (g.axis >= 0)
            {
                // 正在自动转 90°（0.18 秒，缓起缓停）；转完并进基准朝向，可以接着转任意一根轴
                g.animT = Mathf.Min(1f, g.animT + Time.deltaTime / AnimSec);
                if (g.animT >= 1f) Commit(g);
            }
            else
            {
                // 哪根轴转得明显最多（≥ 25°，且是另外两根的 1.6 倍）就触发那根
                int best = 0; float bv = 0f, second = 0f;
                for (int k = 0; k < 3; k++) { float v = Mathf.Abs(Acc(g, k)); if (v > bv) { second = bv; bv = v; best = k; } else if (v > second) second = v; }
                g.overT = bv >= T.rotTrigger && bv >= second * 1.6f ? g.overT + Time.deltaTime : 0f;
                if (g.overT >= 0.1f)
                {
                    g.overT = 0f;
                    float dir = Mathf.Sign(Acc(g, best));
                    g.axis = best; g.step = (int)dir; g.animT = 0f;
                    g.slack[best] += Acc(g, best);                          // 拧过去的这一下，回正时空转
                    g.yaw = g.roll = g.pitch = 0f;
                    onSnapClick?.Invoke(p);
                }
            }
            Quaternion R;
            if (g.axis >= 0) { float e = g.animT * g.animT * (3 - 2 * g.animT); R = AxisRot(g, g.step * 90f * e); g.leadFrac = 0f; }
            else
            {
                // 还没触发：最明显的那根轴微微跟手（最多约 9°），看得出在响应
                int lead = 0; float lv = 0f; for (int k = 0; k < 3; k++) if (Mathf.Abs(Acc(g, k)) > Mathf.Abs(lv)) { lv = Acc(g, k); lead = k; }
                R = AxisRotOn(g, lead, Mathf.Clamp(lv, -T.rotTrigger, T.rotTrigger) * LeadK);
                g.leadAxis = lead; g.leadSign = lv >= 0 ? 1 : -1; g.leadFrac = Mathf.Clamp01(Mathf.Abs(lv) / T.rotTrigger);
            }
            var rot = R * g.baseRot;
            // 捏住时摆正放慢（0.12 → 0.25 秒），看得出是“自己摆正”
            if (g.blend < 1) { g.blend = Mathf.Min(1, g.blend + Time.deltaTime / 0.25f); rot = Quaternion.Slerp(g.from, rot, g.blend * g.blend * (3 - 2 * g.blend)); }
            // 以捏合点为支点
            var pos = h.pinchPoint + R * g.off0;
            p.transform.SetPositionAndRotation(pos, rot);
        }

        void Release(int side, ReleaseKind kind)
        {
            var g = grips[side]; var p = g.piece; g.piece = null;
            if (!p) return;
            if (Ratchet && !freeRotate)
            {
                // 三轴棘轮：松手一定落在整档上（正在自动转的就转完；只是微微跟手的就回到原来的整档；以捏合点为支点）
                var pinch = p.transform.position - (p.transform.rotation * Quaternion.Inverse(g.baseRot)) * g.off0;
                if (g.axis >= 0) Commit(g);
                p.transform.SetPositionAndRotation(pinch + g.off0, g.baseRot);
            }
            if (!Ratchet && !freeRotate)
            {
                // 跟手模式：松手一定落在最近的直角朝向（和虚影一致），以捏合点附近的块中心为支点转正
                var c0 = p.Center; var sr = SnapRot(p.transform.rotation, tower.Frame, out _);
                p.transform.rotation = sr; p.transform.position += c0 - p.Center;
                p.rb.position = p.transform.position; p.rb.rotation = p.transform.rotation;
            }
            bool canLand = Landing(p, out var landPos, out _, out bool overlapped);
            bool drop = kind == ReleaseKind.Open && canLand;
            if (!drop) { p.SetFree(PieceState.Hover); onHovered?.Invoke(p); return; }   // 别处松手 / 防粘连 / 跟丢：悬停原地（云托住）
            // 对缝吸附：已经接近格子就推正（角度 ≤ seamAngle，水平偏差 ≤ seamDistance）
            var rot = p.transform.rotation;
            var snapped = SnapRot(rot, tower.Frame, out float ang);
            if (ang <= T.seamAngle) rot = snapped;
            var pos = overlapped ? landPos + Vector3.up * 0.003f : p.transform.position;
            p.transform.SetPositionAndRotation(pos, rot);
            if (ang <= T.seamAngle) p.transform.position += SeamDelta(p);
            p.rb.position = p.transform.position; p.rb.rotation = p.transform.rotation;
            tower.Add(p);
            p.dropPos = p.transform.position; p.dropRot = p.transform.rotation; p.judged = false;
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
        public bool Landing(Piece p, out Vector3 pos, out Quaternion rot, out bool overlapped) => Landing(p, p.transform.rotation, p.transform.position, out pos, out rot, out overlapped);
        /// <summary>按指定朝向 / 位置算落点（跟手模式下虚影用吸附后的朝向）</summary>
        public bool Landing(Piece p, Quaternion r, Vector3 at, out Vector3 pos, out Quaternion rot, out bool overlapped)
        {
            pos = at; rot = r; overlapped = false;
            if (!tower.OverWell(p.Center)) return false;
            overlapped = ShapeQuery.Overlaps(p, pos, rot, Layers.PieceMask);
            var from = overlapped ? pos + Vector3.up * 0.3f : pos;
            if (!ShapeQuery.Cast(p, from, rot, Vector3.down, 2.5f, Layers.PieceMask, out float dist)) return false;
            pos = from + Vector3.down * dist;
            if (overlapped && pos.y < at.y - 0.001f) overlapped = false;   // 扫下来比现在还低：其实没插进去
            overlapped |= pos.y > at.y;
            return tower.FootprintInside(p, pos, rot);   // 底面伸出井口：不让落（松手只会悬停）
        }

        void UpdateGhost()
        {
            Piece shown = null; Vector3 lp = default; Quaternion lr = default;
            for (int s = 0; s < 2 && !shown; s++)
            {
                var p = grips[s].piece; if (!p) continue;
                if (!Ratchet && !freeRotate)
                {
                    // 虚影 = 松手后的样子：吸附到最近直角、绕块中心转正
                    var sr = SnapRot(p.transform.rotation, tower.Frame, out _);
                    var at = p.transform.position + (p.Center - (p.transform.position + sr * (p.def.size * (Grid.U * 0.5f))));
                    if (Landing(p, sr, at, out lp, out lr, out _)) shown = p;
                }
                else if (Landing(p, out lp, out lr, out _)) shown = p;
            }
            Aiming = shown;
            ghost.SetActive(shown);
            if (dropLine) { dropLine.gameObject.SetActive(shown); landRing.gameObject.SetActive(false); }   // 用户：落点光环让人不舒服 → 不显示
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
                dropLine.localScale = new Vector3(0.0025f, len, 1);   // 细、不闪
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
