// 导入布景美术：Art/Props/<name>.bytes（tools/glb_to_unity.py ... Props 产出）、Art/Sky/sky_*.png（经纬度全景 → Cubemap）、Art/FX/*.png。
using UnityEditor;
using UnityEngine;
using Skywright;

namespace Skywright.EditorTools
{
    public static class PropArtImporter
    {
        const string Dir = "Assets/_Skywright/Art";

        [MenuItem("Skywright/Import Prop Art")]
        public static string ImportAll()
        {
            AssetDatabase.Refresh();
            const string ap = "Assets/_Skywright/Resources/PropArt.asset";
            var art = AssetDatabase.LoadAssetAtPath<PropArt>(ap);
            if (!art) { art = ScriptableObject.CreateInstance<PropArt>(); AssetDatabase.CreateAsset(art, ap); }
            var log = new System.Text.StringBuilder();
            (Mesh, Material) One(string n, float metal)
            {
                var r = PieceArtImporter.ImportOne($"{Dir}/Props", n, metal);
                log.AppendLine($"{n}: 顶点 {r.Item1.vertexCount} 三角面 {r.Item1.triangles.Length / 3}");
                return r;
            }
            (art.wellrim, art.wellrimMat) = One("wellrim", 1f);   // 金属度由贴图（金箔回纹）决定
            (art.laurel, art.laurelMat) = One("laurel", 1f);
            art.laurelMat.SetFloat("_Smoothness", 0.6f);   // 拉丝金：贴图光滑度约 0.77 × 0.6 ≈ 0.46；接近镜面时会把黄昏天空反射成红铜色
            (art.brazier, art.brazierMat) = One("brazier", 1f);
            art.skyDawn = Sky("sky_dawn"); art.skyDusk = Sky("sky_dusk"); art.skyNight = Sky("sky_night");
            art.runes = Fx("runes", false, TextureWrapMode.Repeat, 4096);
            art.flame = Fx("flame", true); art.flameSheet = Fx("flame_sheet", true, max: 512); art.mist = Fx("mist", true); art.spark = Fx("spark", true);
            for (int i = 0; i < 4; i++) art.clouds[i] = Fx("cloud" + i, true, max: 512);
            art.cloudAtlas = Fx("cloud_atlas", true, max: 2048); art.dustAtlas = Fx("dust_atlas", true, max: 1024); art.cloudWisps = Fx("cloud_wisps", true, max: 512);
            art.beam = Fx("beam", false, TextureWrapMode.Repeat, 512);
            art.glyphFreeze = Fx("glyph_freeze", true, max: 256, linear: true); art.glyphStraighten = Fx("glyph_straighten", true, max: 256, linear: true); art.glyphSwap = Fx("glyph_swap", true, max: 256, linear: true); art.ring = Fx("ring", true);
            art.platformAlbedo = Fx("platform_albedo", true, max: 1024); art.platformMs = Fx("platform_ms", true, max: 1024, linear: true);
            art.platformNormal = Fx("platform_normal", true, max: 1024, normal: true);
            art.marbleTile = Fx("marble_tile", false, TextureWrapMode.Mirror, 1024, mirror: true); art.marbleTileN = Fx("marble_tile_n", false, TextureWrapMode.Mirror, 1024, normal: true, mirror: true);
            art.glow = Shader.Find("Skywright/Glow"); art.rune = Shader.Find("Skywright/Rune"); art.occluder = Shader.Find("Skywright/Occluder");
            art.skyHole = Shader.Find("Skywright/SkyHole"); art.ceilingOccluder = Shader.Find("Skywright/CeilingOccluder"); art.crack = Shader.Find("Skywright/Crack"); art.coals = Shader.Find("Skywright/Coals"); art.coffer = Shader.Find("Skywright/Coffer");
            EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
            log.AppendLine($"天空 {(bool)art.skyDawn}/{(bool)art.skyDusk}/{(bool)art.skyNight}  着色器 {(bool)art.glow}/{(bool)art.rune}/{(bool)art.occluder}");
            return log.ToString();
        }

        static Cubemap Sky(string n)
        {
            var p = $"{Dir}/Sky/{n}.png";
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (!ti) return null;
            ti.textureShape = TextureImporterShape.TextureCube;
            ti.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;   // 经纬度全景
            ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            var a = ti.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = 1024; a.format = TextureImporterFormat.ASTC_6x6; ti.SetPlatformTextureSettings(a);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Cubemap>(p);
        }

        static Texture2D Fx(string n, bool clamp, TextureWrapMode wrap = TextureWrapMode.Clamp, int max = 256, bool linear = false, bool normal = false, bool mirror = false)
        {
            var p = $"{Dir}/FX/{n}.png";
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (!ti) return null;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = n != "runes" && !linear && !normal; ti.alphaIsTransparency = n != "runes" && !linear && !normal && !n.StartsWith("platform");
            ti.mipmapEnabled = true; ti.wrapMode = clamp ? TextureWrapMode.Clamp : wrap; if (!clamp && !mirror) ti.wrapModeV = TextureWrapMode.Clamp; ti.maxTextureSize = max; ti.anisoLevel = 4;   // 默认只横向重复；mirror = 大理石两向镜像平铺
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            var a = ti.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = max; a.format = TextureImporterFormat.ASTC_5x5; ti.SetPlatformTextureSettings(a);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
    }
}
