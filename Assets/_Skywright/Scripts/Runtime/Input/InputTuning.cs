// 所有手势判定阈值（规范第 4 条：放在一个 ScriptableObject 里，同事装机后直接调）。
// 资源在 Assets/_Skywright/Settings/InputTuning.asset；运行时没找到资源就用这里的默认值。
using UnityEngine;

namespace Skywright
{
    [CreateAssetMenu(menuName = "Skywright/Input Tuning", fileName = "InputTuning")]
    public class InputTuning : ScriptableObject
    {
        [Header("捏合（滞回）")]
        [Tooltip("拇指尖到食指尖小于这个距离算捏住（米）。WarTable 真机实测：真捏时读数 2.1～3.2 cm，所以默认 4.0 cm")]
        public float pinchOn = 0.028f;
        [Tooltip("大于这个距离才算松开（米）。真机松开的手读数 5.1～6.6 cm")]
        public float pinchOff = 0.042f;
        [Tooltip("捏着且手几乎不动超过这么久，按“手指自然蜷着、其实已经松手”处理（秒）。只当悬停，绝不当作落下")]
        public float staleAfter = 6f;

        [Header("跟丢")]
        [Tooltip("丢帧这么久以内保持上一帧（秒）")]
        public float lostGrace = 0.2f;
        [Tooltip("跟丢超过这么久提示“把手抬到眼前”（秒）")]
        public float lostPrompt = 2.5f;

        [Header("抓取")]
        [Tooltip("捏合点离碎块表面多近算捏到（米）")]
        public float grabRadius = 0.035f;
        [Tooltip("手部位置平滑时间常数（秒），压住追踪抖动")]
        public float handSmoothing = 0.03f;
        [Tooltip("旋转接近 90° 整数倍时开始吸附的角度")]
        public float snapAngle = 12f;
        [Tooltip("完全吸住的角度（小于它直接对正）")]
        public float snapFull = 4f;
        [Tooltip("两轴旋转：手转过这个角度才认定绕哪根轴转（竖轴 / 横轴二选一）")]
        public float axisLock = 15f;
        [Tooltip("棘轮旋转：手腕往一个方向转这么多度，碎块就自己转满 90°")] public float rotTrigger = 35f;   // 12-11 PICO 反馈“不清楚捏住后怎么自动调方向”：25° 时搬动中手腕自然一转就触发 → 35° 且要保持 0.1 秒
        [Tooltip("两轴旋转：90° 档位的吸附强度（1 = 完全跟手，越大越“粘”在档位上）")]
        public float detentPower = 3f;

        [Header("对缝吸附（松手落下时）")]
        [Tooltip("水平偏差在这个距离以内就推正到格子上（米）")]
        public float seamDistance = 0.010f;
        [Tooltip("角度偏差在这个角度以内就推正")]
        public float seamAngle = 5f;

        [Header("眼动")]
        [Tooltip("眼动选取吸附角度")]
        public float gazeSnap = 4f;
        [Tooltip("没有眼动时头部朝向的吸附角度")]
        public float headSnap = 7f;

        static InputTuning cached;
        public static InputTuning I
        {
            get
            {
                if (!cached) cached = Resources.Load<InputTuning>("InputTuning");
                if (!cached) cached = CreateInstance<InputTuning>();
                return cached;
            }
        }
    }
}
