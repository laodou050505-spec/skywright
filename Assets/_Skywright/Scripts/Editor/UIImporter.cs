// 导入界面资源：TMP 基础资源（没有就导入）、按 Loc 文本表烘焙静态字体图集、字标与图标贴图 → Resources/UIArt.asset。
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Skywright;

namespace Skywright.EditorTools
{
    public static class UIImporter
    {
        const string Fonts = "Assets/_Skywright/Fonts", UI = "Assets/_Skywright/Art/UI";

        [MenuItem("Skywright/Import TMP Essentials")]
        public static string Essentials()
        {
            if (Shader.Find("TextMeshPro/Distance Field")) return "TMP 基础资源已在";
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            return "已导入 TMP 基础资源";
        }

        [MenuItem("Skywright/Import UI")]
        public static string ImportAll()
        {
            Directory.CreateDirectory(Fonts);
            foreach (var f in new[] { "SourceHanSerifCN-Bold.otf", "Cinzel.ttf", "Outfit[wght].ttf", "NotoSansSC-Bold.otf" })
                if (!File.Exists($"{Fonts}/{f}")) File.Copy($"ArtSource/Fonts/{f}", $"{Fonts}/{f}");
            AssetDatabase.Refresh();
            const string ap = "Assets/_Skywright/Resources/UIArt.asset";
            var art = AssetDatabase.LoadAssetAtPath<UIArt>(ap);
            if (!art) { art = ScriptableObject.CreateInstance<UIArt>(); AssetDatabase.CreateAsset(art, ap); }
            string all = Loc.AllText();
            art.fontZh = Font("SourceHanSerifCN-Bold.otf", "SW_FontZh", all, 2048);
            art.fontEn = Font("Cinzel.ttf", "SW_FontEn", all, 1024);
            art.fontBrandEn = Font("Outfit[wght].ttf", "SW_FontBrandEn", "Tripo XR Developers MADE WITH", 512);
            art.fontBrandZh = Font("NotoSansSC-Bold.otf", "SW_FontBrandZh", "Tripo XR 出品", 512);
            art.fontZh.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { art.fontEn };
            art.fontEn.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { art.fontZh };
            art.wordmarkZh = Tex($"{UI}/wordmark_zh_albedo.png", false, true); art.wordmarkZhN = Tex($"{UI}/wordmark_zh_normal.png", true, false);
            art.wordmarkEn = Tex($"{UI}/wordmark_en_albedo.png", false, true); art.wordmarkEnN = Tex($"{UI}/wordmark_en_normal.png", true, false);
            if (!File.Exists($"{UI}/tripo_logo_white.png")) { File.Copy("ArtSource/Brand/tripo_logo_h_800_white.png", $"{UI}/tripo_logo_white.png"); AssetDatabase.Refresh(); }
            art.tripoLogo = Tex($"{UI}/tripo_logo_white.png", false, true);
            art.footprint = Tex($"{UI}/footprint.png", false, true); art.globe = Tex($"{UI}/globe.png", false, true);
            art.tutPinch = Tex($"{UI}/tut_pinch2.png", false, true); art.tutTwist = Tex($"{UI}/tut_twist.png", false, true);
            art.tutDrop = Tex($"{UI}/tut_drop.png", false, true); art.tutTap = Tex($"{UI}/tut_tap.png", false, true); art.tutGoal = Tex($"{UI}/tut_goal.png", false, true);
            EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
            return $"字体 中 {art.fontZh.characterTable.Count} 字 / 英 {art.fontEn.characterTable.Count} 字；字标 {(bool)art.wordmarkZh}/{(bool)art.wordmarkEn}；标志 {(bool)art.tripoLogo}";
        }

        static TMP_FontAsset Font(string file, string name, string chars, int atlas)
        {
            string path = $"{Fonts}/{name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path); if (old) AssetDatabase.DeleteAsset(path);
            var src = AssetDatabase.LoadAssetAtPath<Font>($"{Fonts}/{file}");
            var fa = TMP_FontAsset.CreateFontAsset(src, 72, 8, GlyphRenderMode.SDFAA, atlas, atlas, AtlasPopulationMode.Dynamic, false);
            fa.name = name;
            fa.TryAddCharacters(chars, out _);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;   // 静态图集：真机上不需要源字体
            AssetDatabase.CreateAsset(fa, path);
            foreach (var t in fa.atlasTextures) { t.name = name + "_Atlas"; AssetDatabase.AddObjectToAsset(t, fa); }
            fa.material.name = name + "_Mat"; AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
            return fa;
        }

        static Texture2D Tex(string path, bool normal, bool alpha)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (!ti) return null;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.alphaIsTransparency = alpha; ti.mipmapEnabled = true; ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.wrapMode = TextureWrapMode.Clamp;
            var a = ti.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = 2048; a.format = TextureImporterFormat.ASTC_5x5; ti.SetPlatformTextureSettings(a);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
