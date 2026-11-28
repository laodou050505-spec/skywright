// 布景美术资源表（Resources/PropArt.asset，由菜单 Skywright/Import Prop Art 生成）：
// 井口石圈、月桂花环、鎏金三足火盆（Blender 烘焙）、三张天空全景、特效贴图、着色器。
using UnityEngine;

namespace Skywright
{
    public class PropArt : ScriptableObject
    {
        public Mesh wellrim, laurel, brazier;
        public Material wellrimMat, laurelMat, brazierMat;
        public Cubemap skyDawn, skyDusk, skyNight;
        public Texture2D runes, flame, mist, spark, beam, ring;
        public Texture2D flameSheet;   // 火舌序列帧 4×4（Tools/art/flame_sheet.py）
        public Texture2D platformAlbedo, platformMs, platformNormal;
        public Texture2D marbleTile, marbleTileN;   // 可平铺大理石（镜像平铺）
        public Texture2D glyphFreeze, glyphStraighten, glyphSwap;   // 善咒符文
        public Texture2D[] clouds = new Texture2D[4];
        public Texture2D cloudAtlas;   // 4×4 云图集（Tripo 生成）：0～3 积云、4～7 卷云、8～11 塔状积云、12～15 小团云
        public Texture2D cloudWisps;   // 2×2 柔边云气（Tools/art/cloud_wisps.py）：天花板云海
        public Texture2D dustAtlas;    // 2×2 灰泥 / 石粉烟尘
        public Shader glow, rune, occluder, skyHole, ceilingOccluder, crack, coals, coffer;

        static PropArt cached; static bool tried;
        public static PropArt I { get { if (!cached && !tried) { tried = true; cached = Resources.Load<PropArt>("PropArt"); } return cached; } }

        public Material Glow(Texture tex, Color c, float add)
        {
            var m = new Material(glow) { mainTexture = tex };
            m.SetColor("_Color", c); m.SetFloat("_Add", add); m.enableInstancing = true;
            return m;
        }
        /// <summary>白色云气：借用烟尘图集，去饱和成冷白（米黄原色只留给灰泥烟尘）</summary>
        public Material Cloud(Texture tex, Color c, float add)
        {
            var m = Glow(tex, c, add); m.SetFloat("_Desat", 1f); return m;
        }
    }
}
