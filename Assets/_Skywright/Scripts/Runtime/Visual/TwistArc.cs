// 拧手腕的金色弧线（12-11 PICO 测试反馈：“不太清楚捏住建筑后它是如何自动调整方向的”）。
//   捏着石块拧手腕时，石块外围出现一段绕“正在拧的那根轴”的金色弧线：从起点按拧的方向一点点填满（拧到 35° = 填满），
//   填满的那一刻石块“咔”地转 90°，弧线亮一下后淡出。不拧就不显示，搬动时手腕小幅晃动只会露出一小截淡淡的弧线。
//   弧线带箭头，箭头指着石块将要转过去的方向；拧回去弧线跟着缩回。
using UnityEngine;

namespace Skywright
{
    public class TwistArc : MonoBehaviour
    {
        public Grabber grabber;
        readonly LineRenderer[] arcs = new LineRenderer[2], heads = new LineRenderer[2];
        readonly float[] shown = new float[2], flash = new float[2], lastFrac = new float[2];
        const int Seg = 40; const float Sweep = 90f;   // 弧线总长 = 90°（和石块要转的角度一致：弧线走满 = 转满 90°）
        Material mat;

        public static TwistArc Attach(Grabber g)
        {
            var t = g.gameObject.AddComponent<TwistArc>(); t.grabber = g; return t;
        }

        void Start()
        {
            var A = PropArt.I;
            // 纯色发光（圆形光点贴图铺在整条线上只剩中间一小段亮 —— 12-11 截图自查时发现弧线看不见）
            mat = A ? A.Glow(Texture2D.whiteTexture, new Color(1.5f, 1.05f, 0.45f, 1f), 0.7f) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            for (int s = 0; s < 2; s++)
            {
                arcs[s] = Make("TwistArc" + s, Seg + 1, 0.0045f);
                heads[s] = Make("TwistArcHead" + s, 3, 0.0045f);
            }
        }

        LineRenderer Make(string n, int count, float w)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.positionCount = count; lr.widthMultiplier = w;
            lr.numCapVertices = 4; lr.numCornerVertices = 2; lr.sharedMaterial = mat; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false; lr.alignment = LineAlignment.View; lr.enabled = false;
            return lr;
        }

        void LateUpdate()
        {
            if (!grabber) return;
            float dt = Time.unscaledDeltaTime;
            for (int s = 0; s < 2; s++)
            {
                bool on = grabber.TwistInfo(s, out var axis, out int sign, out float frac, out var c, out float r);
                // 刚才还拧着、这一帧变成 0（触发了 90°）→ 亮一下
                if (on && lastFrac[s] > 0.6f && frac == 0f) flash[s] = 1f;
                lastFrac[s] = frac;
                flash[s] = Mathf.MoveTowards(flash[s], 0f, dt / 0.35f);
                float want = on ? Mathf.Max(frac, flash[s]) : 0f;
                shown[s] = Mathf.MoveTowards(shown[s], want, dt * (want > shown[s] ? 12f : 4f));
                float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.12f, 0.5f, shown[s]));   // 小于 12% 的晃动不显示
                if (!on || a <= 0.001f) { arcs[s].enabled = heads[s].enabled = false; continue; }
                // 弧线所在的平面：垂直于轴；起点 = 轴的垂直方向里最朝向玩家的那一个（玩家看得到弧线的起点）
                var cam = Camera.main ? Camera.main.transform.position : c + Vector3.back;
                var toCam = Vector3.ProjectOnPlane(cam - c, axis); if (toCam.sqrMagnitude < 1e-6f) toCam = Vector3.ProjectOnPlane(Vector3.up, axis);
                var u = toCam.normalized; var v = Vector3.Cross(axis, u) * sign;
                float start = -Sweep * 0.5f, len = Sweep * shown[s];
                for (int i = 0; i <= Seg; i++)
                {
                    float ang = (start + len * i / Seg) * Mathf.Deg2Rad;
                    arcs[s].SetPosition(i, c + (u * Mathf.Cos(ang) + v * Mathf.Sin(ang)) * r);
                }
                // 箭头：在弧线末端，沿切线方向的两短划
                float endA = (start + len) * Mathf.Deg2Rad;
                var tip = c + (u * Mathf.Cos(endA) + v * Mathf.Sin(endA)) * r;
                var tan = (-u * Mathf.Sin(endA) + v * Mathf.Cos(endA)).normalized; var radial = (tip - c).normalized;
                float hl = 0.014f;
                heads[s].SetPosition(0, tip - tan * hl + radial * hl * 0.6f); heads[s].SetPosition(1, tip); heads[s].SetPosition(2, tip - tan * hl - radial * hl * 0.6f);
                var col = new Color(1f, 1f, 1f, a * (0.55f + 0.45f * shown[s]) + flash[s] * 0.4f);
                foreach (var lr in new[] { arcs[s], heads[s] })
                {
                    lr.enabled = true; lr.startColor = lr.endColor = col;
                    lr.widthMultiplier = 0.0035f + 0.0025f * shown[s] + 0.003f * flash[s];
                }
            }
        }
    }
}
