// 编辑器自查：从启动起按固定间隔截图（游戏内协程计时，不受命令往返耽搁），看封面 ↔ 游戏场景的进出过程。
// 机位 A：玩家眼睛平视下压 25°（90° 视场，接近头显，能同时看到巨神和井口）；机位 B：侧后方全景。
using UnityEngine;

namespace Skywright
{
    public class FlowRecorder : MonoBehaviour
    {
        public SkyGame game; public string dir; public float interval = 0.25f, duration = 6f;
        public bool done;
        public bool waitHolding; public float pitch = 25f; public bool onlyA;   // 11-27：等塔达标“稳住”开始才拍；俯角；只拍玩家视角
        bool started;
        float t, next; int frame; Camera cam;

        public static FlowRecorder Launch(string dir, float interval = 0.25f, float duration = 6f)
        {
            var g = FindAnyObjectByType<SkyGame>();
            var r = g.gameObject.AddComponent<FlowRecorder>(); r.game = g; r.dir = dir; r.interval = interval; r.duration = duration;
            return r;
        }
        public static FlowRecorder LaunchOnHold(string dir, float interval, float duration, float pitch)
        {
            var r = Launch(dir, interval, duration); r.waitHolding = true; r.pitch = pitch; r.onlyA = true; return r;
        }

        void LateUpdate()
        {
            if (done) return;
            if (waitHolding && !started) { if (game.state != GameState.Holding) return; started = true; }
            t += Time.deltaTime;
            if (t < next) return;
            next += interval;
            if (!cam)
            {
                cam = new GameObject("__FlowRecCam").AddComponent<Camera>(); cam.enabled = false; cam.nearClipPlane = 0.02f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.33f, 0.31f, 0.29f, 1);
                cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
            }
            var eye = game.head.transform.position;
            var w = new Vector3(game.wellCenter.x, game.tableTop, game.wellCenter.z);
            var fwd = Vector3.ProjectOnPlane(w - eye, Vector3.up).normalized;
            cam.fieldOfView = 90; cam.transform.position = eye;
            cam.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(pitch, Vector3.Cross(Vector3.up, fwd)) * fwd, Vector3.up);
            Shots.Save(cam, $"{dir}/A_{frame:00}.png", 800, 640);
            if (onlyA) { frame++; if (t > duration) { done = true; Destroy(cam.gameObject); } return; }
            var side = Vector3.Cross(Vector3.up, fwd);
            cam.fieldOfView = 70; cam.transform.position = eye - fwd * 1.3f + side * 0.9f + Vector3.up * 0.15f;
            cam.transform.LookAt(w + fwd * 0.6f + Vector3.up * 0.6f);
            Shots.Save(cam, $"{dir}/B_{frame:00}.png", 800, 640);
            frame++;
            if (t > duration) { done = true; Destroy(cam.gameObject); }
        }
    }
}
