// 编辑器模拟头和手（规范第 5 条：没有头显，这是验收的主要手段）。
// 手动试玩：
//   鼠标 = 当前手的位置（沿视线、离眼睛 handDist 米；滚轮调远近）；左键按住 = 捏；
//   Q/E 绕竖直轴转手、R/F 俯仰、Z/C 横滚（每秒 90°）；Tab 换左右手；
//   右键拖动 = 转头；W/S/A/D 走动、Space/Ctrl 升降。
// 自动测试：scripted = true 后由测试脚本直接写 HandInput.SimHand（Pose / Hide）。
using UnityEngine;
using UnityEngine.InputSystem;

namespace Skywright
{
    [DefaultExecutionOrder(-200)]
    public class SimHands : MonoBehaviour
    {
        public Camera cam;
        public static bool scripted;
        public int active = 1;
        public float handDist = 0.5f;
        public float turnSpeed = 90f, moveSpeed = 0.6f;
        readonly Quaternion[] rot = { Quaternion.identity, Quaternion.identity };
        Transform[] views;

        public static void Pose(int side, Vector3 pinchPoint, Quaternion r, bool pinch)
            => HandInput.SimHand[side] = new Hand { tracked = true, pinch = pinch, pinchPoint = pinchPoint, rot = r, palm = pinchPoint - r * Vector3.forward * 0.05f, tipGap = pinch ? 0.01f : 0.08f };
        public static void Hide(int side) => HandInput.SimHand[side] = default;

        void Start()
        {
            if (!HandInput.Sim) { enabled = false; return; }
            views = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                var v = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                v.name = s == 0 ? "SimHand_L" : "SimHand_R";
                Destroy(v.GetComponent<Collider>());
                v.transform.localScale = Vector3.one * 0.018f;
                var stick = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(stick.GetComponent<Collider>());
                stick.transform.SetParent(v.transform, false);
                stick.transform.localScale = new Vector3(0.25f, 0.25f, 3f);
                stick.transform.localPosition = new Vector3(0, 0, -1.8f);
                views[s] = v.transform;
            }
            for (int s = 0; s < 2; s++) rot[s] = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
        }

        void Update()
        {
            if (!cam) return;
            if (!scripted) Manual();
            else if (views == null) return;
            for (int s = 0; s < 2; s++)
            {
                var h = HandInput.SimHand[s];
                views[s].gameObject.SetActive(h.tracked);
                if (!h.tracked) continue;
                views[s].SetPositionAndRotation(h.pinchPoint, h.rot);
                views[s].GetComponent<Renderer>().material.color = h.pinch ? new Color(1f, 0.6f, 0.2f) : new Color(0.9f, 0.85f, 0.8f);
            }
        }

        void Manual()
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            if (kb == null || ms == null || !Application.isFocused) return;   // 编辑器没焦点时不读键盘（否则别的窗口打字会把头挪走）
            float dt = Time.deltaTime;
            var t = cam.transform;
            // 头：按住右键时 W/S/A/D/Space/Ctrl 走动、拖动转头（同 Scene 视图的飞行模式）
            if (ms.rightButton.isPressed)
            {
                var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized; var right = Vector3.Cross(Vector3.up, fwd);
                var mv = Vector3.zero;
                if (kb.wKey.isPressed) mv += fwd; if (kb.sKey.isPressed) mv -= fwd;
                if (kb.dKey.isPressed) mv += right; if (kb.aKey.isPressed) mv -= right;
                if (kb.spaceKey.isPressed) mv += Vector3.up; if (kb.leftCtrlKey.isPressed) mv -= Vector3.up;
                t.position += mv * (moveSpeed * dt);
                var d = ms.delta.ReadValue() * 0.15f;
                var e = t.eulerAngles;
                t.rotation = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0, e.x) - d.y, -80, 80), e.y + d.x, 0);
            }
            if (kb.tabKey.wasPressedThisFrame) active = 1 - active;
            handDist = Mathf.Clamp(handDist + ms.scroll.ReadValue().y * 0.0005f, 0.2f, 0.9f);
            // 当前手
            var ray = cam.ScreenPointToRay(ms.position.ReadValue());
            float yaw = (kb.eKey.isPressed ? 1 : 0) - (kb.qKey.isPressed ? 1 : 0);
            float pitch = (kb.fKey.isPressed ? 1 : 0) - (kb.rKey.isPressed ? 1 : 0);
            float roll = (kb.cKey.isPressed ? 1 : 0) - (kb.zKey.isPressed ? 1 : 0);
            var r = rot[active];
            r = Quaternion.AngleAxis(yaw * turnSpeed * dt, Vector3.up) * r;
            r = Quaternion.AngleAxis(pitch * turnSpeed * dt, t.right) * r;
            r = Quaternion.AngleAxis(roll * turnSpeed * dt, t.forward) * r;
            rot[active] = r;
            Pose(active, ray.GetPoint(handDist), r, ms.leftButton.isPressed);
            // 另一只手垂在身侧（视野外 = 跟丢）
            Hide(1 - active);
        }
    }
}
