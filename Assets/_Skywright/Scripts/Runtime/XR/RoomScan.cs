// 真实房间（11-28 用户：有真桌子用真桌子、没有就虚拟桌；读不到天花板 / 斜顶要有合理的表现）。
// 读 PICO 系统“空间扫描”（场景识别）的结果：桌子（三维框）和天花板（平面）。读法照《灯阵》RoomScan / 《翠宝出框》TBRoom（真机验证过）：
//   扫描刚结束 / 应用刚启动时一部分锚点还没定位好 → 读不全就隔一会儿重读，连着两次一样才算稳。需要工程开 sceneCapture（SkywrightBuild.Prepare）。
// 这里只存追踪空间里的原始数据；用的时候按“当时的 XR 原点”换成世界坐标（SkyGame 开局时决定桌子 / 天花板，再挪 XR 原点对齐）。
// 编辑器里读不到扫描：Simulate(...) 塞一份假数据，把“读扫描 → 选桌子 / 判断天花板 → 对齐”整条链路在编辑器里跑一遍。
using System.Collections.Generic;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using ByteDance.PICO.XR;
#endif

namespace Skywright
{
    public class RoomScan : MonoBehaviour
    {
        public static RoomScan I { get; private set; }
        public static RoomScan Ensure() { if (I) return I; var g = new GameObject("RoomScan"); DontDestroyOnLoad(g); return I = g.AddComponent<RoomScan>(); }

        /// <summary>追踪空间里的一张桌子：顶面中心（y = 顶面高）+ 两根水平轴和半长</summary>
        public struct Box { public Vector3 center, axisA, axisB; public float halfA, halfB; }
        /// <summary>追踪空间里的一块天花板平面：中心、法线（朝下）、平面内两根轴和半长</summary>
        public struct Plane { public Vector3 center, normal, u, v; public float halfU, halfV; }

        struct Raw3 { public Vector3 anchorPos, offset, extent; public Quaternion anchorRot; }
        struct Raw2 { public Vector3 anchorPos; public Vector2 offset, extent; public Quaternion anchorRot; }

        readonly List<Raw3> tables = new(); readonly List<Raw2> ceilings = new();
        public bool Done { get; private set; }
        /// <summary>读稳了（或重试够了）：开局可以用它做决定</summary>
        public bool Settled => Done && retryAt < 0f;
        public string Status { get; private set; } = "未开始";
        public int TableCount => tables.Count; public int CeilingCount => ceilings.Count;
        bool providerOn, loading, again; int stable, retries, lastSig = -1; float retryAt = -1f;

        void Awake() { I = this; }
        void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const string perm = "com.picovr.permission.SPATIAL_DATA";
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(perm)) UnityEngine.Android.Permission.RequestUserPermission(perm);
            Load();
#else
            if (!simulated) { Done = true; Status = "编辑器里不读扫描"; }
#endif
        }
        void OnApplicationFocus(bool focus)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (focus && Done) Load();   // 从系统里重新扫描房间 / 给了权限再回来：重读
#endif
        }
        void Update()
        {
            if (retryAt > 0f && Time.realtimeSinceStartup >= retryAt && !loading) { retryAt = -1f; Reload(); }
        }
        public void Reload()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Load();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        async void Load()
        {
            if (loading) { again = true; return; }
            loading = true; int miss = 0;
            try
            {
                if (!providerOn)
                {
                    var r0 = await PXR_MixedReality.StartSenseDataProvider(PxrSenseDataProviderType.SceneCapture);
                    if (r0 != PxrResult.SUCCESS) { Status = "场景识别启动失败 " + r0; return; }
                    providerOn = true;
                }
                var tl = new List<Raw3>(); var cl = new List<Raw2>();
                var rt = await PXR_MixedReality.QuerySceneAnchorAsync(new[] { PxrSemanticLabel.Table });
                if (rt.result == PxrResult.SUCCESS && rt.anchorHandleList != null)
                    foreach (var h in rt.anchorHandleList)
                    {
                        if (PXR_MixedReality.GetSceneBox3DData(h, out var pos, out _, out var ext) != PxrResult.SUCCESS || PXR_MixedReality.LocateAnchor(h, out var ap, out var ar) != PxrResult.SUCCESS) { miss++; continue; }
                        tl.Add(new Raw3 { anchorPos = ap, anchorRot = ar, offset = pos, extent = ext });
                    }
                var rc = await PXR_MixedReality.QuerySceneAnchorAsync(new[] { PxrSemanticLabel.Ceiling });
                if (rc.result == PxrResult.SUCCESS && rc.anchorHandleList != null)
                    foreach (var h in rc.anchorHandleList)
                    {
                        if (PXR_MixedReality.GetSceneBox2DData(h, out var off, out var ext) != PxrResult.SUCCESS || PXR_MixedReality.LocateAnchor(h, out var ap, out var ar) != PxrResult.SUCCESS) { miss++; continue; }
                        cl.Add(new Raw2 { anchorPos = ap, anchorRot = ar, offset = off, extent = ext });
                    }
                int sig = tl.Count * 100 + cl.Count;
                stable = miss == 0 && sig == lastSig ? stable + 1 : 0; lastSig = sig;
                tables.Clear(); tables.AddRange(tl); ceilings.Clear(); ceilings.AddRange(cl);
                if (stable >= 1 || retries >= 12) { retryAt = -1f; retries = 0; }
                else { retries++; retryAt = Time.realtimeSinceStartup + 0.6f; }
                Status = $"桌子 {tl.Count} 张、天花板 {cl.Count} 块" + (miss > 0 ? $"（{miss} 个还没定位到）" : "");
            }
            catch (System.Exception e) { Status = "场景识别异常 " + e.Message; retryAt = -1f; }
            finally
            {
                loading = false; Done = true;
                Debug.Log("[筑天][房间] " + Status + (retryAt > 0f ? "，还没稳，稍后重读" : ""));
                if (again) { again = false; Load(); }
            }
        }
#endif

        // ── 编辑器自测：塞一份假扫描（追踪空间 = 编辑器世界，XR 原点在原点不动）──
        bool simulated;
        public enum SimKind { None, Table, TableSlopedCeiling, NoTableFlatCeiling, SmallTable }
        public void Simulate(SimKind k, float tableH = 0.74f, float ceilH = 2.45f)
        {
            simulated = true; tables.Clear(); ceilings.Clear();
            var yaw = Quaternion.Euler(0, 12, 0);   // 桌子和房间都斜 12°：验证“按桌子转正”
            if (k is SimKind.Table or SimKind.TableSlopedCeiling)
                tables.Add(new Raw3 { anchorPos = yaw * new Vector3(0.08f, tableH / 2, 0.05f), anchorRot = yaw, offset = Vector3.zero, extent = new Vector3(1.3f, tableH, 0.75f) });
            if (k == SimKind.SmallTable)
                tables.Add(new Raw3 { anchorPos = new Vector3(0, tableH / 2, 0), anchorRot = Quaternion.identity, offset = Vector3.zero, extent = new Vector3(0.5f, tableH, 0.4f) });
            // 平面锚点：局部 XY 是平面、局部 +z 是法线（天花板法线朝下）
            if (k is SimKind.Table or SimKind.NoTableFlatCeiling)
                ceilings.Add(new Raw2 { anchorPos = new Vector3(0, ceilH, 0), anchorRot = Quaternion.LookRotation(Vector3.down, Vector3.forward), offset = Vector2.zero, extent = new Vector2(4.5f, 4.5f) });
            if (k == SimKind.TableSlopedCeiling)   // 阁楼斜顶：从玩家身后 2.5 m 往前降到 1.95 m，倾斜约 25°
                ceilings.Add(new Raw2 { anchorPos = new Vector3(0, 2.25f, 0), anchorRot = Quaternion.LookRotation(Quaternion.Euler(-25f, 0, 0) * Vector3.down, Vector3.forward), offset = Vector2.zero, extent = new Vector2(4.5f, 4.5f) });
            Done = true; retryAt = -1f; Status = "编辑器模拟：" + k;
        }
        public void ClearSim() { simulated = false; tables.Clear(); ceilings.Clear(); Done = true; Status = "编辑器里不读扫描"; }

        // ── 换算（tracking → 世界：传入当时的 XR 原点）──
        static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.right; }

        public List<Box> Tables(Transform origin)
        {
            var list = new List<Box>();
            foreach (var r in tables)
            {
                var c = r.anchorPos + r.anchorRot * r.offset;
                var ax = new[] { r.anchorRot * Vector3.right, r.anchorRot * Vector3.up, r.anchorRot * Vector3.forward };
                var half = new[] { r.extent.x * 0.5f, r.extent.y * 0.5f, r.extent.z * 0.5f };
                int up = 0; float bu = -1;
                for (int i = 0; i < 3; i++) { float d = Mathf.Abs(Vector3.Dot(ax[i], Vector3.up)); if (d > bu) { bu = d; up = i; } }
                int a = (up + 1) % 3, b = (up + 2) % 3;
                float top = float.MinValue;
                for (int k = 0; k < 8; k++) top = Mathf.Max(top, (c + ax[0] * half[0] * ((k & 1) == 0 ? -1 : 1) + ax[1] * half[1] * ((k & 2) == 0 ? -1 : 1) + ax[2] * half[2] * ((k & 4) == 0 ? -1 : 1)).y);
                var wc = W(origin, new Vector3(c.x, top, c.z));
                list.Add(new Box { center = wc, axisA = Flat(D(origin, ax[a])), axisB = Flat(D(origin, ax[b])), halfA = half[a], halfB = half[b] });
            }
            return list;
        }

        public List<Plane> Ceilings(Transform origin)
        {
            var list = new List<Plane>();
            foreach (var r in ceilings)
            {
                var u = r.anchorRot * Vector3.right; var v = r.anchorRot * Vector3.up; var n = r.anchorRot * Vector3.forward;
                var c = r.anchorPos + u * r.offset.x + v * r.offset.y;
                n = D(origin, n); if (n.y > 0) n = -n;   // 法线统一朝下（朝房间里）
                list.Add(new Plane { center = W(origin, c), normal = n.normalized, u = D(origin, u), v = D(origin, v), halfU = r.extent.x * 0.5f, halfV = r.extent.y * 0.5f });
            }
            return list;
        }

        /// <summary>某点 (x,z) 正上方的天花板：高度、坡度（度）。没有覆盖这一点的天花板时返回 false</summary>
        public static bool CeilingAt(List<Plane> planes, Vector3 p, out float height, out float tilt) => CeilingAt(planes, p, out height, out tilt, out _);
        /// <summary>同上，另给出那块天花板的法线（世界，朝下）</summary>
        public static bool CeilingAt(List<Plane> planes, Vector3 p, out float height, out float tilt, out Vector3 normal)
        {
            height = 0; tilt = 0; normal = Vector3.down; bool ok = false;
            foreach (var pl in planes)
            {
                if (Mathf.Abs(pl.normal.y) < 0.2f) continue;   // 几乎竖直的不算天花板
                float y = pl.center.y - (pl.normal.x * (p.x - pl.center.x) + pl.normal.z * (p.z - pl.center.z)) / pl.normal.y;
                var q = new Vector3(p.x, y, p.z) - pl.center;
                if (Mathf.Abs(Vector3.Dot(q, pl.u)) > pl.halfU + 0.05f || Mathf.Abs(Vector3.Dot(q, pl.v)) > pl.halfV + 0.05f) continue;
                if (!ok || y < height) { height = y; tilt = Vector3.Angle(pl.normal, Vector3.down); normal = pl.normal; ok = true; }
            }
            return ok;
        }

        static Vector3 W(Transform o, Vector3 p) => o ? o.TransformPoint(p) : p;
        static Vector3 D(Transform o, Vector3 d) => o ? o.TransformDirection(d) : d;
    }
}
