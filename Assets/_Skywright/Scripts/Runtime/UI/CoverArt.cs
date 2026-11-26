// 封面美术资源表（Resources/CoverArt.asset，由菜单 Skywright/Import Cover Art 生成）：
// 擎天巨神（Tripo P2 → 修复 + 崩口 + 4K）、标题残碑、菜单台阶（中英各三级）、退出碎石（中英）、铜月桂封印。
// 石件都有两个子网格：0 = 大理石，1 = 刻槽金箔（共用一个金箔材质，悬停时用 MaterialPropertyBlock 点亮）。
using UnityEngine;

namespace Skywright
{
    public class CoverArt : ScriptableObject
    {
        [System.Serializable]
        public class Piece
        {
            public string name;
            public Mesh mesh;
            public Material[] mats;   // 按子网格
        }
        public Piece titan, stele, seal, quitZh, quitEn;
        public Piece[] stepsZh = new Piece[3], stepsEn = new Piece[3];   // 0 启程 / 1 无尽 / 2 设置
        public Material gold;

        static CoverArt cached; static bool tried;
        public static CoverArt I { get { if (!cached && !tried) { tried = true; cached = Resources.Load<CoverArt>("CoverArt"); } return cached; } }
    }
}
