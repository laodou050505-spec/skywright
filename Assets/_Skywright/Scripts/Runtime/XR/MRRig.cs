using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace Skywright
{
    /// <summary>
    /// MR 启动 + 头部追踪自愈 + 把玩家对齐到游戏站位（11-27 移植自《摘星》同事 Moonmel 头显实测通过的 fc12d07）：
    /// 1. 头显上开启 PICO 视频透视（相机清屏全透明，真实房间就是背景），追踪原点设为地面；
    /// 2. 强检并自愈主相机的 TrackedPoseDriver（位置 / 旋转 / 追踪状态三个绑定），TPD 没在更新相机时改用 XRNode.CenterEye 在渲染前直接同步（防视角锁死）；
    /// 3. 应用切回前台时直接通知底层重开透视（PXR_Manager.EnableVideoSeeThrough 只在值变化时才调底层）；
    /// 4. 对齐玩家（《筑天》新增）：游戏内容按世界坐标摆（井口在原点、站位在原点前 0.5 m），真机上地面原点在哪取决于边界中心 / 上次回中，
    ///    所以开局、玩家按“站好了”、系统回中时，把 XR 原点平滑挪一下，让玩家的头落在站位上、面朝井口（只转水平朝向，高度不动 = 真实地板）。
    /// 编辑器里（没有头显）全部不做：头由 SimHands 控制。
    /// </summary>
    public class MRRig : MonoBehaviour
    {
        public Camera cam;
        public static MRRig I { get; private set; }
        float retry;
        bool floorSet, fallbackDirectPose, lastFloorSet;
        float poseCheckTimer;
        UnityEngine.XR.InputDevice centerEyeDev;
        TrackedPoseDriver tpd;

        /// <summary>追踪原点已经设成地面（y = 0 是真实地板）</summary>
        public static bool FloorSet { get; private set; }
        public bool Passthrough { get; private set; } = true;
        public void SetPassthrough(bool on) { if (Passthrough == on) return; Passthrough = on; Apply(); }
        static bool XRMode => !Application.isEditor || XRSettings.isDeviceActive;

        void Awake() { I = this; if (!cam) cam = Camera.main; EnsureHeadTracking(); }
        void OnEnable()
        {
            EnsureHeadTracking();
            Application.onBeforeRender += OnBeforeRenderFallback;
            var subs = new List<XRInputSubsystem>(); SubsystemManager.GetSubsystems(subs);
            foreach (var s in subs) s.trackingOriginUpdated += OnOriginUpdated;
        }
        void OnDisable()
        {
            Application.onBeforeRender -= OnBeforeRenderFallback;
            var subs = new List<XRInputSubsystem>(); SubsystemManager.GetSubsystems(subs);
            foreach (var s in subs) s.trackingOriginUpdated -= OnOriginUpdated;
        }
        void Start() { EnsureHeadTracking(); Apply(); TrySetFloorOrigin(); }
        void OnApplicationPause(bool paused) { if (!paused) { EnsureHeadTracking(); Apply(); } }
        void OnApplicationFocus(bool hasFocus) { if (hasFocus) Apply(); }

        void EnsureHeadTracking()
        {
            if (!cam) cam = Camera.main;
            if (!cam) return;
            tpd = cam.GetComponent<TrackedPoseDriver>();
            if (!tpd) tpd = cam.gameObject.AddComponent<TrackedPoseDriver>();
            if (tpd.positionInput.action == null || tpd.positionInput.action.bindings.Count == 0)
                tpd.positionInput = new InputActionProperty(new InputAction("HeadPos", InputActionType.Value, "<XRHMD>/centerEyePosition"));
            if (tpd.rotationInput.action == null || tpd.rotationInput.action.bindings.Count == 0)
                tpd.rotationInput = new InputActionProperty(new InputAction("HeadRot", InputActionType.Value, "<XRHMD>/centerEyeRotation"));
            if (tpd.trackingStateInput.action == null || tpd.trackingStateInput.action.bindings.Count == 0)
                tpd.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, "<XRHMD>/trackingState"));
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            tpd.ignoreTrackingState = false;
            if (!XRMode) return;   // 编辑器：SkyGame 已按模拟头停掉 TPD，这里不动它
            tpd.enabled = !fallbackDirectPose;
            tpd.positionInput.action?.Enable(); tpd.rotationInput.action?.Enable(); tpd.trackingStateInput.action?.Enable();
        }

        void OnBeforeRenderFallback()
        {
            if (!fallbackDirectPose || !cam || !XRSettings.isDeviceActive) return;
            if (!centerEyeDev.isValid) centerEyeDev = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!centerEyeDev.isValid) return;
            if (centerEyeDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out Vector3 p)) cam.transform.localPosition = p;
            if (centerEyeDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out Quaternion q)) cam.transform.localRotation = q;
        }

        void Apply()
        {
            if (!XRSettings.isDeviceActive) return;
            ByteDance.PICO.XR.PXR_Manager.EnableVideoSeeThrough = Passthrough;
            ByteDance.PICO.XR.PXR_Plugin.Boundary.UPxr_SetSeeThroughBackground(Passthrough);   // 切回前台时值没变，上面那句不会调底层
            if (!cam) return;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Passthrough ? new Color(0, 0, 0, 0) : Color.black;
            Debug.Log($"[SW-MR] passthrough={Passthrough} tpd={(tpd && tpd.enabled)} fallback={fallbackDirectPose}");
        }

        void TrySetFloorOrigin()
        {
            if (floorSet || !XRSettings.isDeviceActive) return;
            var subs = new List<XRInputSubsystem>(); SubsystemManager.GetSubsystems(subs);
            foreach (var s in subs)
                if ((s.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0)
                    floorSet |= s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            FloorSet = floorSet;
            if (floorSet) Debug.Log("[SW-MR] 追踪原点 = 地面");
        }

        // ── 对齐玩家：XR 原点平滑挪 0.5 秒（不瞬移，瞬移会晕）──
        Vector3 alignStand, alignWell; bool hasAlign; float alignIn = -1f, alignT = -1f;
        Vector3 fromP, toP; Quaternion fromQ, toQ;
        /// <summary>请求对齐：玩家的头 → 站位 stand 的正上方，水平朝向 → 井口。delay 秒后开始（等追踪原点稳定）</summary>
        public void Align(Vector3 stand, Vector3 well, float delay = 0f)
        {
            if (tableMode) return;   // 真桌子模式：内容钉在真桌子上，不跟玩家走
            alignStand = stand; alignWell = well; hasAlign = true;
            if (XRSettings.isDeviceActive) alignIn = Mathf.Max(0.01f, delay);
        }
        void OnOriginUpdated(XRInputSubsystem s) { if (tableMode) onOriginShift?.Invoke(); else if (hasAlign) alignIn = 0.15f; }   // 系统回中 / 原点切换：重新对齐（真桌子模式交给游戏重读扫描）

        // ── 真桌子模式（11-28）：真桌子上的井口点 → 游戏里的井口，桌子“朝里”的方向 → 游戏的前方（+z）；高度不动（地板还是地板）──
        bool tableMode;
        /// <summary>系统回中时（真桌子模式）：游戏要重读房间扫描、再调一次 AlignTable</summary>
        public System.Action onOriginShift;
        /// <summary>按真桌子对齐。realPoint / realForward 是“当前世界坐标”（当前 XR 原点下）；instant = 立刻到位（开局还没画东西时）</summary>
        public void AlignTable(Vector3 realPoint, Vector3 realForward, Vector3 gamePoint, Vector3 gameForward, bool instant)
        {
            tableMode = true; hasAlign = false; alignIn = -1f;
            var f = Vector3.ProjectOnPlane(realForward, Vector3.up); var g = Vector3.ProjectOnPlane(gameForward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f || g.sqrMagnitude < 1e-4f) return;
            var R = Quaternion.Euler(0, Vector3.SignedAngle(f, g, Vector3.up), 0);
            var o = transform;
            fromP = o.position; fromQ = o.rotation;
            toQ = R * o.rotation;
            var p = realPoint + R * (o.position - realPoint);                       // 绕桌上的井口点转
            p += new Vector3(gamePoint.x - realPoint.x, 0, gamePoint.z - realPoint.z); // 井口点挪到游戏井口
            toP = p;
            if (instant) { o.SetPositionAndRotation(toP, toQ); alignT = -1f; } else alignT = 0f;
            Debug.Log($"[SW-MR] 对齐真桌子：转 {R.eulerAngles.y:0}°，平移 {new Vector2(gamePoint.x - realPoint.x, gamePoint.z - realPoint.z).magnitude:0.00} m{(instant ? "（立即）" : "")}");
        }
        /// <summary>回到“对齐玩家”模式（虚拟祭坛）</summary>
        public void ClearTableMode() => tableMode = false;
        void BeginAlign()
        {
            if (!cam) return;
            var o = transform; var head = cam.transform.position;
            var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up); if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            var want = Vector3.ProjectOnPlane(alignWell - alignStand, Vector3.up); if (want.sqrMagnitude < 1e-4f) want = Vector3.forward;
            var R = Quaternion.FromToRotation(f.normalized, want.normalized); R = Quaternion.Euler(0, R.eulerAngles.y, 0);   // 只转水平
            fromP = o.position; fromQ = o.rotation;
            toQ = R * o.rotation;
            var p = head + R * (o.position - head);                       // 绕头转
            p += new Vector3(alignStand.x - head.x, 0, alignStand.z - head.z); // 头的水平位置挪到站位
            toP = p; alignT = 0f;
            Debug.Log($"[SW-MR] 对齐玩家：转 {R.eulerAngles.y:0}°，平移 {new Vector2(alignStand.x - head.x, alignStand.z - head.z).magnitude:0.00} m");
        }

        void Update()
        {
            if (!XRSettings.isDeviceActive) return;
            // 头部追踪自愈：TPD 没在更新相机（相机还在原点）、而 CenterEye 已有有效位姿 → 改为渲染前直接同步
            if (!fallbackDirectPose && cam && (poseCheckTimer += Time.unscaledDeltaTime) >= 0.5f)
            {
                poseCheckTimer = 0f;
                bool camAtZero = cam.transform.localPosition.sqrMagnitude < 1e-6f && Quaternion.Angle(cam.transform.localRotation, Quaternion.identity) < 0.05f;
                if (camAtZero)
                {
                    if (!centerEyeDev.isValid) centerEyeDev = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
                    if (centerEyeDev.isValid
                        && centerEyeDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out Vector3 dp)
                        && centerEyeDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out Quaternion dq)
                        && (dp.sqrMagnitude > 1e-6f || Quaternion.Angle(dq, Quaternion.identity) > 0.05f))
                    {
                        fallbackDirectPose = true; if (tpd) tpd.enabled = false;
                        cam.transform.SetLocalPositionAndRotation(dp, dq);
                        Debug.LogWarning("[SW-MR] TrackedPoseDriver 没在更新相机，改用 XRNode.CenterEye 直接同步");
                    }
                }
            }
            if (fallbackDirectPose) OnBeforeRenderFallback();
            // 追踪原点刚切到地面：重新对齐一次（首帧还在设备原点，高度 / 位置都不对）
            if (FloorSet && !lastFloorSet) { lastFloorSet = true; if (hasAlign) alignIn = 0.2f; }
            if (alignIn > 0f && (alignIn -= Time.unscaledDeltaTime) <= 0f) { alignIn = -1f; BeginAlign(); }
            if (alignT >= 0f)
            {
                alignT = Mathf.Min(1f, alignT + Time.unscaledDeltaTime / 0.5f);
                float e = alignT * alignT * (3f - 2f * alignT);
                transform.SetPositionAndRotation(Vector3.Lerp(fromP, toP, e), Quaternion.Slerp(fromQ, toQ, e));
                if (alignT >= 1f) alignT = -1f;
            }
            if (floorSet) return;
            if ((retry -= Time.unscaledDeltaTime) > 0) return;
            retry = 1f; TrySetFloorOrigin();
        }
    }
}
