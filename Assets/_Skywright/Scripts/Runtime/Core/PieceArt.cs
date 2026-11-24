// 碎块美术（Blender 精模烘焙出的低模 + 2048 贴图）。资源在 Resources/PieceArt.asset，由编辑器菜单 Skywright/Import Piece Art 生成。
// 网格外形 = 格子尺寸（和 PieceShapes 的碰撞体完全一致），只换外观、不改物理。
// 功能材质（冰 / 胶 / 气球 / 铁 / 弹簧 / 金）先用颜色 + 光泽度区分，正式版再做专门的材质。
using UnityEngine;

namespace Skywright
{
    [CreateAssetMenu(menuName = "Skywright/Piece Art", fileName = "PieceArt")]
    public class PieceArt : ScriptableObject
    {
        public Mesh[] meshes = new Mesh[15];
        public Material[] materials = new Material[15];

        static PieceArt cached; static bool tried;
        public static PieceArt I
        {
            get
            {
                if (!cached && !tried) { tried = true; cached = Resources.Load<PieceArt>("PieceArt"); }
                return cached;
            }
        }

        public bool Has(Shape s) => meshes != null && (int)s < meshes.Length && meshes[(int)s] && materials[(int)s];

        static MaterialPropertyBlock mpb;
        /// <summary>功能材质的外观区分（颜色倍乘、光泽度）</summary>
        public static void ApplyTint(Renderer r, Mat m)
        {
            Color tint; float smooth = -1f;
            switch (m)
            {
                case Mat.Ice: tint = new Color(0.72f, 0.88f, 1.0f); smooth = 0.92f; break;
                case Mat.Glue: tint = new Color(1.0f, 0.72f, 0.38f); smooth = 0.75f; break;
                case Mat.Balloon: tint = new Color(1.06f, 1.06f, 1.1f); break;
                case Mat.Iron: tint = new Color(0.36f, 0.34f, 0.33f); smooth = 0.35f; break;
                case Mat.Spring: tint = new Color(0.92f, 0.76f, 0.46f); break;
                default: return;
            }
            mpb ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", tint);
            if (smooth >= 0) mpb.SetFloat("_Smoothness", smooth);
            r.SetPropertyBlock(mpb);
        }
    }
}
