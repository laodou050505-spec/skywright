// 一键打包到 PICO（照 MonsterCity/MonsterBuild）：PICO 设置（透视 + 手势 + 眼动）→ 运行时着色器加进“总是打包” → 图标 / 启动画面 → APK。
//   菜单 Skywright/Build APK；命令行：SkywrightBuild.BuildApkLater()（下一帧开始，结果追加到 /tmp/skywright_build.txt）
//   注意（规范第 3 条）：编辑器必须用 -buildTarget Android 启动，否则 PICO 处理清单的代码不编译，打出来是平面应用。
using System;
using System.IO;
using ByteDance.PICO.XR;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skywright.EditorTools
{
    public static class SkywrightBuild
    {
        public const string ProductNameZh = "筑天", ProductNameEn = "SKYWRIGHT";
        const string PicoSettingPath = "Assets/Resources/PXR_ProjectSetting.asset";
        const string ResultFile = "/tmp/skywright_build.txt";
        // 运行时 Shader.Find / 资源表引用的着色器：保险起见全部加进“总是打包”
        static readonly string[] RuntimeShaders = { "Skywright/Glow", "Skywright/Rune", "Skywright/Occluder", "Skywright/SkyHole", "Skywright/CeilingOccluder", "Skywright/Crack", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "TextMeshPro/Distance Field" };

        public static string Prepare()
        {
            var c = AssetDatabase.LoadAssetAtPath<PXR_ProjectSetting>(PicoSettingPath);
            if (!c)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                c = ScriptableObject.CreateInstance<PXR_ProjectSetting>(); AssetDatabase.CreateAsset(c, PicoSettingPath);
            }
            c.portalInited = true; c.handTracking = true; c.videoSeeThrough = true; c.eyeTracking = true;
            c.handTrackingSupportType = HandTrackingSupport.ControllersAndHands;
            EditorUtility.SetDirty(c);
            var gs = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs); var arr = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in RuntimeShaders)
            {
                var sh = Shader.Find(name); if (!sh) { Debug.LogError("[筑天] 找不到着色器 " + name); continue; }
                bool has = false; for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
                if (!has) { arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh; }
            }
            so.FindProperty("m_InstancingStripping").intValue = 2;   // 运行时 new Material 开了实例化：变体全部保留（MonsterCity 11-09 的坑）
            so.ApplyModifiedProperties();
            PlayerSettings.enableFrameTimingStats = true;
            AssetDatabase.SaveAssets();
            return $"hand={c.handTracking} eye={c.eyeTracking} vst={c.videoSeeThrough} shaders={arr.arraySize}";
        }

        public static void ApplyIcon()
        {
            const string path = "Assets/_Skywright/Art/Icon/icon_1024.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) { Debug.LogWarning("[筑天] 没找到图标 " + path); return; }
            if (ti.textureCompression != TextureImporterCompression.Uncompressed || ti.mipmapEnabled) { ti.textureCompression = TextureImporterCompression.Uncompressed; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { tex });
            var nt = NamedBuildTarget.Android;
            foreach (var kind in new[] { UnityEditor.Android.AndroidPlatformIconKind.Legacy, UnityEditor.Android.AndroidPlatformIconKind.Round })
            { var icons = PlayerSettings.GetPlatformIcons(nt, kind); foreach (var ic in icons) ic.SetTextures(tex); PlayerSettings.SetPlatformIcons(nt, kind, icons); }
        }

        /// <summary>启动画面：MADE WITH + TRIPO 标志（规范第 8 条）。普通标志列表和 VR Splash Image 两处都要填（头显里只显示后者）</summary>
        public static void ApplySplash()
        {
            const string path = "Assets/_Skywright/Art/Brand/made_with_tripo.png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[筑天] 没找到启动画面图 " + path); return; }
            if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed)
            { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            PlayerSettings.SplashScreen.show = true; PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, sp) };
            const string vrPath = "Assets/_Skywright/Art/Brand/made_with_tripo_vr.png";
            var vi = AssetImporter.GetAtPath(vrPath) as TextureImporter;
            if (vi == null) { Debug.LogWarning("[筑天] 没找到头显启动图 " + vrPath); return; }
            if (vi.textureType != TextureImporterType.Default || vi.mipmapEnabled || vi.textureCompression != TextureImporterCompression.Uncompressed || vi.npotScale != TextureImporterNPOTScale.None)
            { vi.textureType = TextureImporterType.Default; vi.mipmapEnabled = false; vi.textureCompression = TextureImporterCompression.Uncompressed; vi.npotScale = TextureImporterNPOTScale.None; vi.wrapMode = TextureWrapMode.Clamp; vi.sRGBTexture = true; vi.SaveAndReimport(); }
            var vt = AssetDatabase.LoadAssetAtPath<Texture2D>(vrPath);
            var all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            var so = new SerializedObject(all[0]); var prop = so.FindProperty("m_VirtualRealitySplashScreen");
            if (prop != null && prop.objectReferenceValue != vt) { prop.objectReferenceValue = vt; so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); }
        }

        [MenuItem("Skywright/Build APK")]
        public static void BuildApkMenu() => Debug.Log(BuildApk());

        public static void BuildApkLater() => EditorApplication.delayCall += () =>
        {
            string msg; try { msg = BuildApk(); } catch (Exception e) { msg = "Failed 异常 " + e.Message; }
            File.AppendAllText(ResultFile, DateTime.Now.ToString("HH:mm:ss ") + msg + "\n");
        };

        public static string BuildApk()
        {
            ApplyIcon(); ApplySplash();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android)) return "Failed 切换 Android 平台失败";
                return "Switched 已切到 Android，等编译完成后再执行一次打包";
            }
            Prepare();
            // 11-27：运行时新建材质 + 开关键字用到的着色器变体（刻字凹槽、虚影、脚印…）必须在预加载集合里，否则打包被剔除、头显里样子不对。
            //   集合由 VariantProbe 在编辑器里走一遍各页面采集、Skywright/Save Shader Variants 生成（~/.unity/skywright-tools/variant_sweep.sh）
            var svc = AssetDatabase.LoadAssetAtPath<UnityEngine.ShaderVariantCollection>(VariantKeeper.AssetPath);
            if (!svc) return "Failed 缺着色器变体集合 " + VariantKeeper.AssetPath + "：先跑 ~/.unity/skywright-tools/variant_sweep.sh";
            VariantKeeper.Register(svc);
            var miss = UIImporter.EnsureGlyphs();   // 11-27：静态字体缺字会显示成方框，打包前补齐
            if (miss.Length > 0) Debug.LogWarning("[SW] 字体文件本身没有这些字（会显示方框）：" + miss);
            PlayerSettings.productName = ProductNameZh;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.skywright.game");
            PlayerSettings.bundleVersion = "0.1." + DateTime.Now.ToString("MMdd");
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../Builds"));
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, $"../Builds/Skywright_{DateTime.Now:MMdd_HHmm}.apk"));
            var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ProjectSetup.ScenePath }, locationPathName = path, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None });
            var s = rep.summary;
            return $"{s.result} 用时 {s.totalTime.TotalMinutes:0.0} 分钟 APK {(File.Exists(path) ? new FileInfo(path).Length / 1048576f : 0):0.0} MB 错误 {s.totalErrors} → {path}";
        }
    }
}
