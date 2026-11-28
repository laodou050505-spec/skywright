// 头显输入：PICO 手部追踪 + 眼动。读法照 WarTable/MRInput（真机验证过：坐标系翻转、捏合滞回、
// 系统捏合标记、握拳 / 自然蜷指不算捏、冻住的旧数据当丢失、长时间不动的捏当已松手）。
// 编辑器里没有头显：由 SimHands 往 Sim 里写两只假手（位置 + 朝向 + 捏合），玩法代码只认这里的 Hand 数据，真机和编辑器走同一条路。
using ByteDance.PICO.XR;
using UnityEngine;
using UnityEngine.XR;

namespace Skywright
{
    /// <summary>松手的原因：真张开手指 / 捏太久没动（防粘连）/ 手跟丢</summary>
    public enum ReleaseKind { None, Open, Stale, Lost }

    public struct Hand
    {
        public bool tracked;
        public bool pinch;
        public Vector3 pinchPoint;     // 拇指尖和食指尖的中点（平滑后）
        public Vector3 indexTip;       // 食指尖（平滑后）：戳按钮用（11-26 晚：暂停石要能直接点）
        public Quaternion rot;         // 手的朝向（掌心关节，平滑后）；直接抓取只用相对变化，轴向约定不重要
        public Vector3 palm;
        public float tipGap;           // 拇指尖到食指尖（米）
        public float lostFor;          // 跟丢了多久（秒），跟着时为 0
    }

    public class HandInput : MonoBehaviour
    {
        public static HandInput Instance { get; private set; }
        public Camera cam;
        /// <summary>XR 原点（追踪空间 → 世界）</summary>
        public Transform origin;

        public readonly Hand[] hands = new Hand[2];
        public readonly bool[] pinchDown = new bool[2];
        public readonly ReleaseKind[] released = new ReleaseKind[2];
        public bool EyeTracked { get; private set; }
        public Ray Gaze { get; private set; }
        public Vector3 Head => cam ? cam.transform.position : Vector3.up * 1.6f;
        public string Diag { get; private set; } = "";

        // ── 编辑器假手（SimHands 写入）。真机上 XRSettings.isDeviceActive 时不用。
        // 11-28：原来是 isEditor || !isDeviceActive —— 头显上开局那几帧 XR 还没起来时会被判成“模拟”：头部追踪被关（画面锁死）、
        //   编辑器假房间被搭进头显、输入走假手（真手怎么捏都没反应）。头显上永远不是模拟；只有编辑器里没连头显才是
        public static bool Sim => Application.isEditor && !XRSettings.isDeviceActive;
        public static readonly Hand[] SimHand = new Hand[2];

        InputTuning T => InputTuning.I;
        readonly bool[] rawPinch = new bool[2], stale = new bool[2];
        readonly float[] pinchT0 = new float[2], anchorT = new float[2], lostT = { -9f, -9f };
        readonly Vector3[] anchorP = new Vector3[2];
        readonly Hand[] last = new Hand[2];
        readonly Vector3[] freezeSig = new Vector3[2]; readonly float[] frozenFor = new float[2];
        const float FrozenAfter = 0.3f;
        HandJointLocations locs = new() { jointLocations = new HandJointLocation[(int)HandJoint.JointMax] };
        HandAimState aim;
        EyeTrackingData eye = new() { eyeDatas = new PerEyeData[(int)PerEyeUsage.EyeCount] };
        bool eyeStarted; float eyeRetry; float lastEyeOkT = -9f;
        Vector3 gazeDir;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }
        void OnDisable()
        {
            if (eyeStarted) { var stop = new EyeTrackingStopInfo(); PXR_MotionTracking.StopEyeTracking(ref stop); eyeStarted = false; }
        }

        Vector3 World(Vector3 p) => origin ? origin.TransformPoint(p) : p;
        Quaternion WorldRot(Quaternion q) => origin ? origin.rotation * q : q;

        void Update()
        {
            for (int s = 0; s < 2; s++) { pinchDown[s] = false; released[s] = ReleaseKind.None; }
            if (Sim) { SimUpdate(); return; }
            bool handsOn = PXR_HandTracking.GetActiveInputDevice() == ActiveInputDevice.HandTrackingActive;
            for (int s = 0; s < 2; s++)
            {
                bool was = hands[s].pinch;
                // 11-28：拿着手柄进游戏时系统不追踪手（工程设置是手柄和手都支持）→ 原来一个按钮都按不了。手柄当作一只手：扳机 / 握把 = 捏
                if ((handsOn && ReadHand(s == 0 ? HandType.HandLeft : HandType.HandRight, s, out var h)) || ReadController(s, out h))
                {
                    lostT[s] = Time.time;
                    h = Smooth(last[s], h);
                    hands[s] = last[s] = h;
                    if (was && !h.pinch) released[s] = stale[s] ? ReleaseKind.Stale : ReleaseKind.Open;
                }
                else
                {
                    float lost = Time.time - lostT[s];
                    var keep = last[s]; keep.lostFor = lost;
                    if (lost < T.lostGrace) hands[s] = keep;       // 丢一两帧：保持上一帧（不松开捏合）
                    else
                    {
                        keep.tracked = false; keep.pinch = false; hands[s] = keep; rawPinch[s] = false;
                        if (was) released[s] = ReleaseKind.Lost;
                    }
                }
                if (!was && hands[s].pinch) pinchDown[s] = true;
            }
            ReadGaze();
            Diag = $"L={(hands[0].tracked ? (hands[0].pinch ? "捏" : "开") : "丢")} {hands[0].tipGap * 100:0.0}cm  R={(hands[1].tracked ? (hands[1].pinch ? "捏" : "开") : "丢")} {hands[1].tipGap * 100:0.0}cm  eye={EyeTracked}";
        }

        /// <summary>手柄 s 当作一只手：位置 / 朝向来自手柄，扳机或握把按下 = 捏（滞回 0.55 / 0.35），捏合点在手柄前端 6 cm</summary>
        public bool UsingControllers { get; private set; }
        readonly bool[] ctlPinch = new bool[2];
        bool ReadController(int s, out Hand h)
        {
            h = default;
            var dev = InputDevices.GetDeviceAtXRNode(s == 0 ? XRNode.LeftHand : XRNode.RightHand);
            if (!dev.isValid || !dev.TryGetFeatureValue(CommonUsages.isTracked, out bool tr) || !tr) { if (s == 1) UsingControllers = false; return false; }
            if (!dev.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p) || !dev.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q)) return false;
            dev.TryGetFeatureValue(CommonUsages.trigger, out float trig); dev.TryGetFeatureValue(CommonUsages.grip, out float grip);
            float v = Mathf.Max(trig, grip);
            ctlPinch[s] = ctlPinch[s] ? v > 0.35f : v > 0.55f;
            var wp = origin ? origin.TransformPoint(p) : p; var wq = origin ? origin.rotation * q : q;
            var tip = wp + wq * new Vector3(0, -0.01f, 0.06f);
            h = new Hand { tracked = true, pinch = ctlPinch[s], pinchPoint = tip, indexTip = tip, rot = wq, palm = wp, tipGap = ctlPinch[s] ? 0.01f : 0.06f };
            UsingControllers = true;
            return true;
        }

        Hand Smooth(Hand prev, Hand h)
        {
            if (!prev.tracked) return h;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.001f, T.handSmoothing));
            h.pinchPoint = Vector3.Lerp(prev.pinchPoint, h.pinchPoint, k);
            h.indexTip = Vector3.Lerp(prev.indexTip, h.indexTip, k);
            h.rot = Quaternion.Slerp(prev.rot, h.rot, k);
            return h;
        }

        void SimUpdate()
        {
            for (int s = 0; s < 2; s++)
            {
                bool was = hands[s].pinch;
                var h = SimHand[s];
                if (!h.tracked) { h.lostFor = hands[s].tracked ? 0.001f : hands[s].lostFor + Time.unscaledDeltaTime; }
                if (h.rot == default) h.rot = Quaternion.identity;
                hands[s] = h;
                if (!was && h.pinch) pinchDown[s] = true;
                if (was && !h.pinch) released[s] = h.tracked ? ReleaseKind.Open : ReleaseKind.Lost;
            }
            EyeTracked = false;
            if (cam) Gaze = new Ray(cam.transform.position, cam.transform.forward);
        }

        bool ReadHand(HandType type, int side, out Hand h)
        {
            h = default;
            if (!PXR_HandTracking.GetJointLocations(type, ref locs) || locs.isActive == 0 || locs.jointLocations == null) return false;
            const ulong need = (ulong)HandLocationStatus.PositionValid;
            bool Ok(HandJoint j) => ((ulong)locs.jointLocations[(int)j].locationStatus & need) != 0;
            if (!(Ok(HandJoint.JointWrist) && Ok(HandJoint.JointThumbTip) && Ok(HandJoint.JointIndexTip))) return false;
            Vector3 P(HandJoint j) => World(locs.jointLocations[(int)j].pose.Position.ToVector3());
            var wrist = P(HandJoint.JointWrist); var thumb = P(HandJoint.JointThumbTip);
            var tips = new[] { P(HandJoint.JointIndexTip), P(HandJoint.JointMiddleTip), P(HandJoint.JointRingTip), P(HandJoint.JointLittleTip) };
            var prox = new[] { P(HandJoint.JointIndexProximal), P(HandJoint.JointMiddleProximal), P(HandJoint.JointRingProximal), P(HandJoint.JointLittleProximal) };
            // 冻住的旧数据（手离开视野后系统还在报最后一帧）：腕 + 拇指尖 + 食指尖连续 0.3 秒纹丝不动 → 当丢失
            var sig = wrist + thumb * 2f + tips[0] * 3f;
            if ((sig - freezeSig[side]).sqrMagnitude < 1e-10f) frozenFor[side] += Time.unscaledDeltaTime; else { frozenFor[side] = 0f; freezeSig[side] = sig; }
            if (frozenFor[side] > FrozenAfter) return false;
            var pj = locs.jointLocations[(int)HandJoint.JointPalm].pose;
            var q = WorldRot(new Quaternion(pj.Orientation.x, pj.Orientation.y, -pj.Orientation.z, -pj.Orientation.w));
            float d = Vector3.Distance(thumb, tips[0]);
            bool sys = PXR_HandTracking.GetAimState(type, ref aim) && ((ulong)aim.aimStatus & (ulong)HandAimStatus.AimIndexPinching) != 0;
            // 真正的捏是“OK 手势”：中指 / 无名指 / 小指至少一根没握死；握拳和自然蜷着的手不算捏（已捏住后不再要求）
            int others = 0; for (int i = 1; i < 4; i++) if (Vector3.Distance(tips[i], wrist) / Mathf.Max(1e-3f, Vector3.Distance(prox[i], wrist)) > 1.3f) others++;
            bool was = rawPinch[side];
            var pp = (thumb + tips[0]) * 0.5f;
            if (stale[side])
            {
                // 防粘连触发后：要等手指真张开一次才能再捏
                rawPinch[side] = false;
                if (d > T.pinchOff) stale[side] = false;
            }
            else
            {
                // 11-27 照《摘星》头显实测（fc12d07）：原阈值 4.0 / 5.5 cm 自然张手也会误判成捏、松手粘连 → 2.8 / 4.2 cm；
                //   指尖 ≤ 2.3 cm 或系统确认捏合（且 < 3.2 cm）直接算捏；捏住后只看松开阈值
                bool start = (sys && d < 0.032f) || d < 0.023f || (d < T.pinchOn && others >= 1);
                rawPinch[side] = was ? d < T.pinchOff : start;
                // 防粘连：捏着超过 staleAfter 秒、最近 1.5 秒手几乎没动 → 当已松手
                if (rawPinch[side] && !was) { pinchT0[side] = Time.time; anchorP[side] = pp; anchorT[side] = Time.time; }
                if (rawPinch[side])
                {
                    if ((pp - anchorP[side]).sqrMagnitude > 0.025f * 0.025f) { anchorP[side] = pp; anchorT[side] = Time.time; }
                    if (Time.time - pinchT0[side] > T.staleAfter && Time.time - anchorT[side] > 1.5f) { rawPinch[side] = false; stale[side] = true; }
                }
            }
            bool pinchNow = rawPinch[side];
            h = new Hand
            {
                tracked = true, pinch = pinchNow, pinchPoint = pp, indexTip = tips[0], rot = q,
                palm = (wrist + prox[0] + prox[1] + prox[3]) * 0.25f, tipGap = d,
            };
            return true;
        }

        void ReadGaze()
        {
            var t = cam ? cam.transform : transform;
            EyeTracked = false;
            // 第一次启动时系统会弹授权框，授权前取数失败 → 反复重试，不能失败一次就整局退回头部朝向（规范 3.3）
            if (!eyeStarted && (eyeRetry -= Time.unscaledDeltaTime) <= 0f)
            {
                eyeRetry = 2f;
                var start = new EyeTrackingStartInfo { needCalibration = 0, mode = EyeTrackingMode.PXR_ETM_BOTH };
                eyeStarted = PXR_MotionTracking.StartEyeTracking(ref start) == 0;
            }
            // 11-27 照《摘星》同事头显实测通过的写法（fc12d07）：取数前给每只眼的数据设 API 版本号；视线起点用渲染相机中心（同 PICO 官方
            //   PXR_EyeGazeCursorDriver，消除眼位偏移视差）；闭眼 < 0.22 不算；和头朝向夹角 > 50° 的异常帧丢掉；眨眼 0.22 秒内保持上一次的视线
            Ray target = new(t.position, t.forward);
            if (eyeStarted)
            {
                if (eye.eyeDatas != null) for (int i = 0; i < eye.eyeDatas.Length; i++) eye.eyeDatas[i].SetVersion(PXR_MotionTracking.PXR_EYE_TRACKING_API_VERSION);
                var info = new EyeTrackingDataGetInfo { displayTime = 0, flags = EyeTrackingDataGetFlags.PXR_EYE_POSITION | EyeTrackingDataGetFlags.PXR_EYE_ORIENTATION };
                if (PXR_MotionTracking.GetEyeTrackingData(ref info, ref eye) == 0 && eye.eyeDatas != null)
                {
                    var cmb = eye.eyeDatas[(int)PerEyeUsage.Combined];
                    if (cmb.isPoseValid != 0 && !(cmb.isOpennessValid != 0 && cmb.openness < 0.22f))
                    {
                        var q = new Quaternion(cmb.pose.orientation.x, cmb.pose.orientation.y, -cmb.pose.orientation.z, -cmb.pose.orientation.w);
                        var dir = (WorldRot(q) * Vector3.forward).normalized;
                        if (dir.sqrMagnitude > 0.5f && Vector3.Angle(dir, t.forward) <= 50f)
                        {
                            target = new Ray(t.position, dir);
                            EyeTracked = true; lastEyeOkT = Time.unscaledTime;
                        }
                    }
                }
                if (!EyeTracked && Time.unscaledTime - lastEyeOkT < 0.22f && gazeDir != Vector3.zero)
                {   // 眨眼：保持上一次的视线，不跳回头朝向
                    EyeTracked = true; Gaze = new Ray(t.position, gazeDir.normalized); return;
                }
            }
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.035f);
            gazeDir = gazeDir == Vector3.zero ? target.direction : Vector3.Slerp(gazeDir, target.direction, k);
            Gaze = new Ray(target.origin, gazeDir.normalized);
        }
    }
}
