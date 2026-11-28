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
            string all = Loc.AllText() + CodeChars();   // 11-27：代码里直接拼的字（“第 Ⅷ 层”等）也收进字体，不然静态字体缺字显示成方框
            art.fontZh = Font("SourceHanSerifCN-Bold.otf", "SW_FontZh", all, 2048, 60, 6);   // 11-28：72 pt / 留白 8 时 2048 图集只放得下约 530 字，已满（“厘”等补不进去显示方框）→ 60 pt / 留白 6 约 800 字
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
            art.tutWind = Tex($"{UI}/tut_wind.png", false, true); art.tutLimit = Tex($"{UI}/tut_limit.png", false, true); art.tutOrder = Tex($"{UI}/tut_order.png", false, true);
            EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
            return $"字体 中 {art.fontZh.characterTable.Count} 字 / 英 {art.fontEn.characterTable.Count} 字；字标 {(bool)art.wordmarkZh}/{(bool)art.wordmarkEn}；标志 {(bool)art.tripoLogo}";
        }

        /// <summary>运行时代码里所有字符串字面量中的非 ASCII 字符（中文、全角标点、罗马数字）</summary>
        public static string CodeChars()
        {
            var set = new System.Collections.Generic.HashSet<char>();
            var rx = new System.Text.RegularExpressions.Regex("\"(?:[^\"\\\\]|\\\\.)*\"");
            foreach (var f in Directory.GetFiles("Assets/_Skywright/Scripts/Runtime", "*.cs", SearchOption.AllDirectories))
                foreach (var line in File.ReadAllLines(f))
                {
                    foreach (System.Text.RegularExpressions.Match m in rx.Matches(line))   // 宁多勿少：注释里引号中的字也会收进来，不影响
                    {
                        if (m.Value.StartsWith("\"[SW") || m.Value.StartsWith("$\"[SW")) continue;   // 调试日志（只进日志，玩家看不到）
                        foreach (var ch in m.Value) if (ch > 0x7F) set.Add(ch);
                    }
                }
            var sb = new System.Text.StringBuilder(); foreach (var ch in set) sb.Append(ch); return sb.ToString();
        }

        /// <summary>打包前检查：所有该显示的字都在中文 / 英文字体里；缺了就重新生成字体。返回缺的字（重新生成后仍缺 = 字体文件本身没有这个字）</summary>
        public static string EnsureGlyphs()
        {
            var art = AssetDatabase.LoadAssetAtPath<UIArt>("Assets/_Skywright/Resources/UIArt.asset");
            string need = Loc.AllText() + CodeChars();
            string Missing()
            {
                var sb = new System.Text.StringBuilder();
                foreach (var ch in need) { if (char.IsWhiteSpace(ch) || char.IsSurrogate(ch)) continue; if (art && art.fontZh && (art.fontZh.HasCharacter(ch) || (art.fontEn && art.fontEn.HasCharacter(ch)))) continue; if (sb.ToString().IndexOf(ch) < 0) sb.Append(ch); }
                return sb.ToString();
            }
            var miss = Missing();
            if (miss.Length == 0) return "";
            Debug.Log("[SW] 字体缺字 " + miss + " → 重新生成字体");
            ImportAll();
            art = AssetDatabase.LoadAssetAtPath<UIArt>("Assets/_Skywright/Resources/UIArt.asset");
            return Missing();
        }

        static TMP_FontAsset Font(string file, string name, string chars, int atlas, int point = 72, int pad = 8)
        {
            string path = $"{Fonts}/{name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path); if (old) AssetDatabase.DeleteAsset(path);
            var src = AssetDatabase.LoadAssetAtPath<Font>($"{Fonts}/{file}");
            var fa = TMP_FontAsset.CreateFontAsset(src, point, pad, GlyphRenderMode.SDFAA, atlas, atlas, AtlasPopulationMode.Dynamic, false);
            fa.name = name;
            if (!fa.TryAddCharacters(chars, out var miss) && !string.IsNullOrEmpty(miss) && name == "SW_FontZh") Debug.LogWarning($"[SW] 中文字体缺字（图集放不下或源字体没有）：{miss}");   // 英文字体本来就没有中文字形，不报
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
