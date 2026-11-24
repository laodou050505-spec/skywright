// 编辑器自查：从“稳住”开始按固定间隔从几个机位截图（逐帧检查预警 → 破顶 → 收尾的过程）。
using UnityEngine;

namespace Skywright
{
    public class BurstRecorder : MonoBehaviour
    {
        public SkyGame game; public string dir; public float interval = 0.3f, duration = 9f;
        public bool done;
        float t = -1, next; int frame; Camera cam;

        public static BurstRecorder Launch(string dir, float interval = 0.3f, float duration = 9f)
        {
            var g = FindAnyObjectByType<SkyGame>();
            var r = g.gameObject.AddComponent<BurstRecorder>(); r.game = g; r.dir = dir; r.interval = interval; r.duration = duration;
            return r;
        }

        void LateUpdate()
        {
            if (done) return;
            if (t < 0) { if (game.state is GameState.Holding or GameState.Burst) t = 0; else return; }
            t += Time.deltaTime;
            if (t < next) return;
            next += interval;
            if (!cam)
            {
                cam = new GameObject("__RecCam").AddComponent<Camera>(); cam.enabled = false; cam.nearClipPlane = 0.02f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
            }
            var w = new Vector3(game.wellCenter.x, game.tableTop, game.wellCenter.z);
            // 机位 A：玩家位置仰望洞口；机位 B：房间一角看全景
            cam.fieldOfView = 70; cam.transform.position = game.standPoint + Vector3.up * 1.55f; cam.transform.LookAt(new Vector3(w.x, game.ceiling, w.z) + Vector3.back * 0.1f);
            Shots.Save(cam, $"{dir}/A_{frame:00}.png", 900, 700);
            cam.fieldOfView = 62; cam.transform.position = w + new Vector3(-1.7f, 0.55f, -1.4f); cam.transform.LookAt(w + new Vector3(0, 0.75f, 0));
            Shots.Save(cam, $"{dir}/B_{frame:00}.png", 900, 700);
            frame++;
            if (t > duration) { done = true; Destroy(cam.gameObject); }
        }
    }
}
