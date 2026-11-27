// 玩法数值（规范：阈值都放 ScriptableObject）。资源在 Assets/_Skywright/Resources/GameTuning.asset。
using UnityEngine;

namespace Skywright
{
    [CreateAssetMenu(menuName = "Skywright/Game Tuning", fileName = "GameTuning")]
    public class GameTuning : ScriptableObject
    {
        [Header("节奏")]
        [Tooltip("碎块从云口出来后最多悬停多久，超时自己掉到塔上（秒）；被拿在手里时暂停")]
        public float hoverTime = 12f;
        [Tooltip("上一块落下后多久吐下一块（秒）")]
        public float spawnDelay = 0.8f;
        [Tooltip("累计倒塌几次就输（2 秒内接连掉下去的块算同一次倒塌）")]
        public int lives = 5;   // 11-27 降难度：3 → 5（火盆五座）

        [Header("胜利")]
        [Tooltip("到达目标后要稳住多久（秒）")]
        public float holdSeconds = 3f;
        [Tooltip("稳住期间，塔上任一块速度超过这个值（米/秒）就重新计时")]
        public float holdMaxSpeed = 0.035f;

        [Header("塔与下沉")]
        [Tooltip("参与真实物理的碎块数（更下面的冻结成一整块）")]
        public int dynamicCount = 6;
        [Tooltip("塔顶停在 头高 × 这个比例 的高度（胸口）")]
        public float chestRatio = 0.76f;
        [Tooltip("下沉速度（米/秒）")]
        public float sinkSpeed = 0.05f;
        [Tooltip("碎块速度低于这个值、持续 settleTime 秒算放稳了")]
        public float settleSpeed = 0.025f;
        public float settleTime = 0.35f;
        [Tooltip("碎块底部离桌面不到这个高度就冻结（米），保证会动的块永远在桌面以上")]
        public float freezeAboveTable = 0.06f;

        [Header("井口")]
        public float wellRadius = 0.17f;
        public float platformRadius = 0.16f;

        [Header("风")]
        [Tooltip("风对塔顶附近会动的块的水平加速度（米/秒²），越低处越小")]
        public float windAccel = 0.3f;

        [Header("特殊材质")]
        [Tooltip("气球块抵消多少比例的重力")]
        public float balloonLift = 0.8f;
        [Tooltip("胶块接触多久后粘住（秒）")]
        public float glueTime = 2f;
        [Tooltip("弹簧块把落上来的块往上弹的速度（米/秒）")]
        public float springKick = 0.9f;

        static GameTuning cached;
        public static GameTuning I
        {
            get
            {
                if (!cached) cached = Resources.Load<GameTuning>("GameTuning");
                if (!cached) cached = CreateInstance<GameTuning>();
                return cached;
            }
        }
    }

    /// <summary>物理层（ProjectSetup 写进 TagManager，碰撞矩阵也在那里设）</summary>
    public static class Layers
    {
        public const int Piece = 20;   // 塔上的块（动的 + 冻结的）、底座
        public const int Free = 21;    // 云口里 / 悬停 / 手里的块：不和任何东西碰
        public const int Loose = 22;   // 从塔上掉下去的块：会砸到桌面 / 地面
        public const int Table = 23;   // 桌面、地面（只和 Loose 碰）
        public const int PieceMask = 1 << Piece, FreeMask = 1 << Free;
    }
}
