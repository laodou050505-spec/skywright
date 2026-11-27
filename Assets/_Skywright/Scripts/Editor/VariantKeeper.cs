// 把 VariantProbe 采集到的“着色器 + 关键字”组合写成 ShaderVariantCollection，并加进 Graphics 设置的预加载着色器列表（打包必定包含这些变体）。
//   菜单 Skywright/Save Shader Variants；打包前跑一次（SkywrightBuild 也会检查这个集合在不在预加载列表里）。
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skywright.EditorTools
{
    public static class VariantKeeper
    {
        public const string AssetPath = "Assets/_Skywright/Settings/SW_RuntimeVariants.shadervariants";
        static readonly PassType[] Passes = { PassType.ScriptableRenderPipeline, PassType.ScriptableRenderPipelineDefaultUnlit, PassType.ShadowCaster, PassType.Normal };

        [MenuItem("Skywright/Save Shader Variants")]
        public static string Save()
        {
            if (!File.Exists(Skywright.VariantProbe.FilePath)) return "没有采集文件（先进运行模式、VariantProbe.On = true 把各页面走一遍）";
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            var svc = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(AssetPath);
            if (!svc) { svc = new ShaderVariantCollection(); AssetDatabase.CreateAsset(svc, AssetPath); }
            int added = 0, lines = 0, missingShader = 0; var noPass = new List<string>();
            foreach (var line in new HashSet<string>(File.ReadAllLines(Skywright.VariantProbe.FilePath)))
            {
                var p = line.Split('|'); if (p.Length < 2) continue; lines++;
                var sh = Shader.Find(p[0]); if (!sh) { missingShader++; continue; }
                var kws = p[1].Length > 0 ? p[1].Split(' ') : new string[0];
                bool any = false;
                foreach (var pt in Passes)
                {
                    // 关键字不属于这个通道时构造会抛异常：先整组试，不行再只留这个通道认识的关键字
                    if (TryAdd(svc, sh, pt, kws)) { any = true; added++; continue; }
                    var ok = new List<string>(); foreach (var k in kws) if (TryProbe(sh, pt, k)) ok.Add(k);
                    if (ok.Count < kws.Length && TryAdd(svc, sh, pt, ok.ToArray())) { any = true; added++; }
                }
                if (!any) noPass.Add(line);
            }
            EditorUtility.SetDirty(svc); AssetDatabase.SaveAssets();
            Register(svc);
            var msg = $"采集 {lines} 组，写入变体 {added} 个，找不到着色器 {missingShader} 组，没有可用通道 {noPass.Count} 组；集合现有 {svc.variantCount} 个变体、{svc.shaderCount} 个着色器";
            if (noPass.Count > 0) msg += "\n没有可用通道：" + string.Join("；", noPass);
            Debug.Log("[SW] " + msg);
            return msg;
        }

        static bool TryAdd(ShaderVariantCollection svc, Shader sh, PassType pt, string[] kws)
        {
            try { var v = new ShaderVariantCollection.ShaderVariant(sh, pt, kws); if (!svc.Contains(v)) svc.Add(v); return true; }
            catch (System.ArgumentException) { return false; }
        }
        static bool TryProbe(Shader sh, PassType pt, string k)
        {
            try { new ShaderVariantCollection.ShaderVariant(sh, pt, k); return true; } catch (System.ArgumentException) { return false; }
        }

        /// <summary>加进 ProjectSettings/GraphicsSettings 的 m_PreloadedShaders（已在就不重复）</summary>
        public static bool Register(ShaderVariantCollection svc)
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs == null || gs.Length == 0) return false;
            var so = new SerializedObject(gs[0]); var arr = so.FindProperty("m_PreloadedShaders");
            for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == svc) return true;
            arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = svc;
            so.ApplyModifiedProperties(); AssetDatabase.SaveAssets();
            return true;
        }

        public static bool Registered()
        {
            var svc = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(AssetPath); if (!svc) return false;
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            var arr = new SerializedObject(gs[0]).FindProperty("m_PreloadedShaders");
            for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == svc) return true;
            return false;
        }
    }
}
