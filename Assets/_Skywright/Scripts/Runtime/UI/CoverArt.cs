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
            public float sealX = -999f; // 无尽台阶：封印中心离石面中心（米，阅读方向向右为正；字 + 封印成组居中，中英不同）
        }
        public Piece titan, seal, quitZh, quitEn;
        public Piece steleZh, steleEn;   // 标题残碑：署名文字分中英（标志 + Tripo XR 出品 / Tripo XR Developers 刻在标题旁）
        public Piece[] stepsZh = new Piece[3], stepsEn = new Piece[3];   // 0 启程 / 1 无尽 / 2 设置
        public Material gold;
        public Texture2D domePainting;      // 11-26 封面破洞里的穹顶油画（圆形构图，中心 = 天顶；Art/Cover/cover_dome.png）
        public Piece[] rubble = new Piece[0]; // 11-27 破顶落下的不规则碎石（程序生成 8 种，大理石烘焙）
        public Piece[] clouds = new Piece[0]; // 11-26 台阶两侧 / 退出碎石下的大理石卷云（P2 白模 + 卡拉拉大理石烘焙）
        public Piece[] ui = new Piece[0];   // 11-26 界面石件（cover_ui_*：设置 / 暂停 / 结算的台阶、残碑、碎石、小石子）

        /// <summary>界面石件：按键名取中英两版（单语小石子只有 _zh，英文也用它）</summary>
        public (Piece zh, Piece en) Ui(string key)
        {
            Piece z = null, e = null;
            foreach (var p in ui) { if (p == null) continue; if (p.name == $"cover_{key}_zh") z = p; else if (p.name == $"cover_{key}_en") e = p; }
            return (z, e ?? z);
        }

        static CoverArt cached; static bool tried;
        public static CoverArt I { get { if (!cached && !tried) { tried = true; cached = Resources.Load<CoverArt>("CoverArt"); } return cached; } }
    }
}
