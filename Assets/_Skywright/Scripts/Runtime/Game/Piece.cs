// 一块碎块：形状 + 材质 + 状态机。
// 状态：云口等待 → （被捏起）手里 → （井口外松手）悬停 / （井口上方松手）下落 → 放稳 → 冻结；
//       从塔上掉出去 → 散落 → 落地（扣一条命，摔碎化尘）。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public enum PieceState { Waiting, Held, Hover, Falling, Placed, Frozen, Loose, Fallen, Burst }

    public class Piece : MonoBehaviour
    {
        public ShapeDef def;
        public Mat mat;
        public PieceState state;
        public Rigidbody rb;
        public MeshRenderer view;
        /// <summary>松手落下那一刻的位置 / 朝向（判“放得准”：落下后有没有滑、有没有翻）；judged = 已经判过</summary>
        [System.NonSerialized] public Vector3 dropPos; [System.NonSerialized] public Quaternion dropRot; [System.NonSerialized] public bool judged;
        /// <summary>剩余悬停时间（秒）；手里拿着时不走</summary>
        public float timer;
        public float settledFor;
        public int serial;
        /// <summary>落地事件（Tower 订阅：扣命）</summary>
        public System.Action<Piece> onFallen;

        static int nextSerial;
        GameTuning G => GameTuning.I;

        public static Piece Create(Shape s, Mat m, Transform parent)
        {
            var d = PieceShapes.Get(s);
            var go = new GameObject($"{d.zh}_{PieceMats.Defs[m].zh}");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Piece>();
            p.def = d; p.mat = m; p.serial = ++nextSerial;
            var art = PieceArt.I;
            bool hasArt = art && art.Has(s);
            go.AddComponent<MeshFilter>().sharedMesh = hasArt ? art.meshes[(int)s] : d.mesh;
            p.view = go.AddComponent<MeshRenderer>();
            p.view.sharedMaterial = hasArt ? art.materials[(int)s] : PieceMats.Look(m);
            if (hasArt) PieceArt.ApplyTint(p.view, m);
            PieceShapes.AddColliders(go, d, PieceMats.Physics(m));
            p.rb = go.AddComponent<Rigidbody>();
            p.rb.mass = Mathf.Max(0.02f, d.volume * PieceMats.Defs[m].density);
            p.rb.interpolation = RigidbodyInterpolation.Interpolate;
            p.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            p.rb.solverIterations = 16; p.rb.solverVelocityIterations = 4;
            p.rb.sleepThreshold = 0.0015f;
            p.rb.maxDepenetrationVelocity = 0.3f;
            if (s == Shape.Orb) { p.rb.angularDamping = 3f; p.rb.maxAngularVelocity = 6f; }   // 金球：滚动阻力（物理引擎里完美球体在平面上会一直滚），放在平面 / 角落里能停住
            p.SetFree(PieceState.Waiting);
            return p;
        }

        /// <summary>包围盒中心（世界）</summary>
        public Vector3 Center => transform.TransformPoint(def.size * (Grid.U * 0.5f));

        public Bounds WorldBounds()
        {
            var b = new Bounds(Center, Vector3.zero);
            var s = def.size * Grid.U;
            for (int i = 0; i < 8; i++)
                b.Encapsulate(transform.TransformPoint(new Vector3((i & 1) * s.x, ((i >> 1) & 1) * s.y, ((i >> 2) & 1) * s.z)));
            return b;
        }

        static void SetLayer(GameObject g, int layer) { g.layer = layer; foreach (Transform c in g.transform) SetLayer(c.gameObject, layer); }

        /// <summary>云口等待 / 悬停 / 手里：运动学，不和任何东西碰</summary>
        public void SetFree(PieceState st)
        {
            state = st;
            if (!rb) return;
            rb.isKinematic = true;
            SetLayer(gameObject, Layers.Free);
        }

        /// <summary>松手落下：变成动态刚体，进 Piece 层</summary>
        public void Drop()
        {
            state = PieceState.Falling;
            settledFor = 0f;
            SetLayer(gameObject, Layers.Piece);
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            rb.WakeUp();
        }

        public void SetLoose()
        {
            if (state == PieceState.Loose || state == PieceState.Fallen) return;
            state = PieceState.Loose;
            SetLayer(gameObject, Layers.Loose);
        }

        public void MarkFallen(string why = "")
        {
            if (state == PieceState.Fallen) return;
            Debug.Log($"[SW] 掉块：{name}（{why}，之前 {state}）中心 {Center:F3}");
            state = PieceState.Fallen;
            Sfx.Play("shatter", Center, 0.8f);
            onFallen?.Invoke(this);
            StartCoroutine(Shatter());
        }

        System.Collections.IEnumerator Shatter()
        {
            // 白模阶段：缩小、沉下去、消失（美术阶段换成摔碎 → 碎片化尘）
            yield return new WaitForSeconds(0.6f);
            var s0 = transform.localScale; float t = 0;
            if (rb) rb.isKinematic = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            while (t < 0.6f) { t += Time.deltaTime; transform.localScale = s0 * (1f - t / 0.6f); yield return null; }
            Destroy(gameObject);
        }

        /// <summary>冻结：去掉自己的刚体，碰撞体并进塔底的运动学刚体</summary>
        public void Freeze(Transform frozenRoot)
        {
            foreach (var j in GetComponents<Joint>()) Destroy(j);
            if (rb) { Destroy(rb); rb = null; }
            transform.SetParent(frozenRoot, true);
            state = PieceState.Frozen;
        }

        // ── 特殊材质 ──
        readonly Dictionary<Rigidbody, float> glueContact = new();

        void FixedUpdate()
        {
            if (!rb || rb.isKinematic) return;
            if (mat == Mat.Balloon && state is PieceState.Falling or PieceState.Placed)
                rb.AddForce(-Physics.gravity * (rb.mass * G.balloonLift), ForceMode.Force);
        }

        float lastHit;
        void OnCollisionEnter(Collision c)
        {
            // 碰撞音：按材质，速度越大越响；同一块 80 ms 内不重复
            float v = c.relativeVelocity.magnitude;
            if (v > 0.12f && Time.time - lastHit > 0.08f && c.contactCount > 0)
            { lastHit = Time.time; Sfx.Play(Sfx.HitFor(mat), c.GetContact(0).point, Mathf.Clamp01(0.25f + v * 0.9f), Random.Range(0.94f, 1.06f)); }
            if (mat == Mat.Glue && v > 0.1f) Sfx.Play("glue_stick", Center, 0.5f);
            if (state == PieceState.Loose && c.gameObject.layer == Layers.Table) { MarkFallen("砸到桌面 / 地面"); return; }
            // 11-28：冻住的弹簧不再弹（原来弹簧落在塔顶后，往上放的块全被弹开、只能一直掉命——卡死）。雪花符文 / 塔长高后下层自动冻结都能让它停
            if (mat == Mat.Spring && state != PieceState.Frozen && rb && c.rigidbody && !c.rigidbody.isKinematic)
            {
                // 从上面落下来的块被弹起
                var other = c.rigidbody;
                if (other.worldCenterOfMass.y > rb.worldCenterOfMass.y + 0.01f && c.relativeVelocity.magnitude > 0.15f)
                    other.linearVelocity = new Vector3(other.linearVelocity.x, G.springKick, other.linearVelocity.z);
            }
        }

        void OnCollisionStay(Collision c)
        {
            if (mat != Mat.Glue || !rb || state is not (PieceState.Falling or PieceState.Placed)) return;
            var other = c.rigidbody; var otherPiece = c.collider.GetComponentInParent<Piece>();
            if (!otherPiece || otherPiece.state is not (PieceState.Placed or PieceState.Falling or PieceState.Frozen)) return;
            var key = other ? other : otherPiece.transform.root.GetComponent<Rigidbody>();
            if (!key || glueContact.TryGetValue(key, out var t) && t < 0) return;   // 已粘住
            glueContact.TryGetValue(key, out t);
            t += Time.fixedDeltaTime;
            if (t >= G.glueTime)
            {
                var j = gameObject.AddComponent<FixedJoint>();
                j.connectedBody = key; j.enableCollision = false;
                glueContact[key] = -1f;
                return;
            }
            glueContact[key] = t;
        }
    }
}
