// 编辑器模拟头和手（规范第 5 条：没有头显，这是验收的主要手段）。
// 手动试玩（11-26 重做：用户说鼠标难操作）：
//   镜头：按住右键拖动 = 转头；W/S/A/D 随时走动（Shift 加速）、Space / Ctrl 升降；Backspace 回到起始位置。
//         进菜单 / 开局 / 破顶时镜头会自动缓缓转过去（引导），一动鼠标转头就取消，之后完全由你控制。
//   界面：鼠标指着按钮 = 高亮，左键单击 = 按下；“按住”类按钮（退出）按住左键（由 UIPointer 处理，点按钮时手不会捏）。
//   玩法：鼠标 = 当前手的位置（沿鼠标方向、离眼睛 handDist 米；滚轮调远近）；左键按住 = 捏；
//         Q/E 绕竖直轴转手（碎块绕竖轴转）、Z/C 横滚（碎块绕横轴侧翻）、R/F 俯仰（碎块不响应）；每秒 90°；Tab 换左右手。
//   H：显示 / 隐藏左下角的操作说明。
// 自动测试：scripted = true 后由测试脚本直接写 HandInput.SimHand（Pose / Hide），不读键鼠、不引导镜头。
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
        public float turnSpeed = 90f, moveSpeed = 0.8f;
        readonly Quaternion[] rot = { Quaternion.identity, Quaternion.identity };
        Transform[] views;
        Vector3 homePos; Quaternion homeRot; bool homeSet;
        static SimHands inst;
        Quaternion? guide; float guideSpeed;
        bool help = true;

        public static void Pose(int side, Vector3 pinchPoint, Quaternion r, bool pinch)
            => HandInput.SimHand[side] = new Hand { tracked = true, pinch = pinch, pinchPoint = pinchPoint, indexTip = pinchPoint, rot = r, palm = pinchPoint - r * Vector3.forward * 0.05f, tipGap = pinch ? 0.01f : 0.08f };
        public static void Hide(int side) => HandInput.SimHand[side] = default;

        /// <summary>引导镜头缓缓转向 dir（世界方向）。手动转头会立刻取消；测试脚本运行时不引导</summary>
        public static void Guide(Vector3 dir, float speed = 2.2f)
        {
            if (!inst || scripted || dir.sqrMagnitude < 1e-6f) return;
            inst.guide = Quaternion.LookRotation(dir.normalized, Vector3.up); inst.guideSpeed = speed;
        }
        /// <summary>设起始位置（Backspace 回到这里）</summary>
        public static void SetHome(Vector3 pos, Quaternion r) { if (inst) { inst.homePos = pos; inst.homeRot = r; inst.homeSet = true; } }

        void Awake() { inst = this; }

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
            if (!homeSet) { homePos = cam.transform.position; homeRot = cam.transform.rotation; homeSet = true; }
        }

        void Update()
        {
            if (!cam) return;
            if (!scripted) Manual();
            else if (views == null) return;
            for (int s = 0; s < 2; s++)
            {
                var h = HandInput.SimHand[s];
                // 鼠标在按钮上时不显示手（指的是按钮，不是去捏东西）
                bool show = h.tracked && !(UIPointer.MouseOnUI && !scripted);
                views[s].gameObject.SetActive(show);
                if (!show) continue;
                views[s].SetPositionAndRotation(h.pinchPoint, h.rot);
                views[s].GetComponent<Renderer>().material.color = h.pinch ? new Color(1f, 0.6f, 0.2f) : new Color(0.9f, 0.85f, 0.8f);
            }
        }

        void Manual()
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            if (kb == null || ms == null || !Application.isFocused) return;   // 编辑器没焦点时不读键盘（否则别的窗口打字会把头挪走）
            float dt = Time.unscaledDeltaTime;
            var t = cam.transform;
            // 走动：W/S/A/D 随时可用（Shift 加速），Space / Ctrl 升降
            var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized; var right = Vector3.Cross(Vector3.up, fwd);
            var mv = Vector3.zero;
            if (kb.wKey.isPressed) mv += fwd; if (kb.sKey.isPressed) mv -= fwd;
            if (kb.dKey.isPressed) mv += right; if (kb.aKey.isPressed) mv -= right;
            if (kb.spaceKey.isPressed) mv += Vector3.up; if (kb.leftCtrlKey.isPressed) mv -= Vector3.up;
            t.position += mv * (moveSpeed * (kb.leftShiftKey.isPressed ? 3f : 1f) * dt);
            // 转头：按住右键拖动
            if (ms.rightButton.isPressed)
            {
                var d = ms.delta.ReadValue() * 0.15f;
                if (d.sqrMagnitude > 0.0001f) guide = null;                    // 手动转头：取消引导
                var e = t.eulerAngles;
                t.rotation = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0, e.x) - d.y, -85, 85), e.y + d.x, 0);
            }
            else if (guide.HasValue)
            {
                t.rotation = Quaternion.Slerp(t.rotation, guide.Value, 1 - Mathf.Exp(-dt * guideSpeed));
                if (Quaternion.Angle(t.rotation, guide.Value) < 0.3f) guide = null;
            }
            if (kb.backspaceKey.wasPressedThisFrame) { t.SetPositionAndRotation(homePos, homeRot); guide = null; }
            if (kb.hKey.wasPressedThisFrame) help = !help;
            if (kb.tabKey.wasPressedThisFrame) active = 1 - active;
#if UNITY_EDITOR
            if (kb.jKey.wasPressedThisFrame && !jumping) StartCoroutine(JumpToEnding());   // 11-27 用户：想看结局但不好通关 → J 直接看结局（只在编辑器；原来用 F8，Mac 上是播放键、会打开音乐软件）
#endif
            if (!UIPointer.MouseOnUI) handDist = Mathf.Clamp(handDist + ms.scroll.ReadValue().y * 0.0005f, 0.2f, 1.2f);
            // 当前手：沿鼠标方向
            var ray = cam.ScreenPointToRay(ms.position.ReadValue());
            float yaw = (kb.eKey.isPressed ? 1 : 0) - (kb.qKey.isPressed ? 1 : 0);
            float pitch = (kb.fKey.isPressed ? 1 : 0) - (kb.rKey.isPressed ? 1 : 0);
            float roll = (kb.cKey.isPressed ? 1 : 0) - (kb.zKey.isPressed ? 1 : 0);
            var r = rot[active];
            r = Quaternion.AngleAxis(yaw * turnSpeed * dt, Vector3.up) * r;
            r = Quaternion.AngleAxis(pitch * turnSpeed * dt, t.right) * r;
            r = Quaternion.AngleAxis(roll * turnSpeed * dt, t.forward) * r;
            rot[active] = r;
            // 鼠标在按钮上（或按着按钮）时左键只给界面，手不捏
            Pose(active, ray.GetPoint(handDist), r, ms.leftButton.isPressed && !UIPointer.MouseOnUI);
            Hide(1 - active);   // 另一只手垂在身侧（视野外 = 跟丢）
        }

#if UNITY_EDITOR
        bool jumping;
        /// <summary>J：进第 12 关 → 机器人叠 6 块 → 直接判胜 → 破顶 → 小结局「天冠」（真实流程，只是跳过了“叠到目标”）</summary>
        System.Collections.IEnumerator JumpToEnding()
        {
            jumping = true;
            var flow = Object.FindAnyObjectByType<GameFlow>(); var game = Object.FindAnyObjectByType<SkyGame>();
            if (!flow || !game) { jumping = false; yield break; }
            flow.DebugStart(11);
            yield return new WaitForSeconds(4f);
            TestDriver.Launch(11, 6, null, false);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 120f)
            {
                var d = Object.FindAnyObjectByType<TestDriver>();
                if (d == null || d.done) break;
                yield return null;
            }
            game.DebugWin();
            jumping = false;
        }
#endif

        void OnGUI()
        {
            if (scripted || !help) return;
            var st = new GUIStyle(GUI.skin.label) { fontSize = 13 }; st.normal.textColor = new Color(1f, 0.95f, 0.85f);
            var bg = new Rect(8, Screen.height - 74, 900, 66);
            GUI.color = new Color(0, 0, 0, 0.45f); GUI.DrawTexture(bg, Texture2D.whiteTexture); GUI.color = Color.white;
            GUI.Label(new Rect(16, Screen.height - 70, 750, 20), "镜头：右键拖动 = 转头　W/A/S/D 走动（Shift 加速）　Space / Ctrl 升降　Backspace 回起点　H 隐藏说明", st);
            GUI.Label(new Rect(16, Screen.height - 50, 750, 20), "界面：鼠标指着按钮 = 高亮，左键单击 = 按下；退出要按住左键 1 秒", st);
            GUI.Label(new Rect(16, Screen.height - 30, 890, 20), "玩法：鼠标 = 手，左键按住 = 捏；滚轮调手的远近；拧手腕 = Q/E（竖轴）、Z/C（前后）、R/F（左右），轻按一下转 90°；Tab 换手；J 直接看结局、B 重开本关、N 下一关", st);
        }
    }
}
