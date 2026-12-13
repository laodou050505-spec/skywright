// 一键打包到 PICO（照 MonsterCity/MonsterBuild）：PICO 设置（透视 + 手势 + 眼动）→ 运行时着色器加进“总是打包” → 图标 / 启动画面 → APK。
//   菜单 Skywright/Build APK；命令行：SkywrightBuild.BuildApkLater()（下一帧开始，结果追加到 /tmp/skywright_build.txt）
//   注意（规范第 3 条）：编辑器必须用 -buildTarget Android 启动，否则 PICO 处理清单的代码不编译，打出来是平面应用。
using System;
using System.IO;
using ByteDance.PICO.XR;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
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
        static readonly string[] RuntimeShaders = { "Skywright/Glow", "Skywright/Rune", "Skywright/Occluder", "Skywright/SkyHole", "Skywright/CeilingOccluder", "Skywright/Crack", "Skywright/Coals", "Skywright/Coffer", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "TextMeshPro/Distance Field" };

        public static string Prepare()
        {
            var c = AssetDatabase.LoadAssetAtPath<PXR_ProjectSetting>(PicoSettingPath);
            if (!c)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                c = ScriptableObject.CreateInstance<PXR_ProjectSetting>(); AssetDatabase.CreateAsset(c, PicoSettingPath);
            }
            c.portalInited = true; c.handTracking = true; c.videoSeeThrough = true; c.eyeTracking = true;
            c.sceneCapture = true;   // 11-28：读系统房间扫描（真桌子 / 天花板）要开它（霓虹巨兽真机验证；不开时读房间静默失败，永远是虚拟桌）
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
        /// <summary>无窗口打包（12-13）：-batchmode 启动时是空场景，环境光等场景设置读的是空场景 → 头显自查误报“环境光用天空盒”。先打开游戏场景再打包；结果也写进 ResultFile</summary>
        public static void BuildApkBatch()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ProjectSetup.ScenePath);
            string msg; try { msg = BuildApk(); } catch (Exception e) { msg = "Failed 异常 " + e.Message; }
            File.AppendAllText(ResultFile, DateTime.Now.ToString("HH:mm:ss ") + msg + "\n");
            Debug.Log("[筑天] " + msg);
        }

        public static void BuildApkLater() => EditorApplication.delayCall += () =>
        {
            string msg; try { msg = BuildApk(); } catch (Exception e) { msg = "Failed 异常 " + e.Message; }
            File.AppendAllText(ResultFile, DateTime.Now.ToString("HH:mm:ss ") + msg + "\n");
        };

        public static string BuildApk() => Build(null);

        /// <summary>导出 Vibe Lab 用的 Android Gradle 工程（11-28）：dir = AndroidExportFix/skywright-android；之后 finish5.sh → vibelab_apply.sh → push5.sh。
        ///   版本：versionName 0.1.月日、versionCode = 月日时（每次导出递增，和同批游戏一致）；不导出调试符号</summary>
        public static string ExportAndroid(string dir) => Build(dir);
        public static void ExportAndroidLater(string dir) => EditorApplication.delayCall += () =>
        {
            string msg; try { msg = ExportAndroid(dir); } catch (Exception e) { msg = "Failed 异常 " + e.Message; }
            File.AppendAllText(ResultFile, DateTime.Now.ToString("HH:mm:ss ") + msg + "\n");
        };

        static string Build(string exportDir)
        {
            ApplyIcon(); ApplySplash();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android)) return "Failed 切换 Android 平台失败";
                return "Switched 已切到 Android，等编译完成后再执行一次打包";
            }
            Prepare();
            // 11-28：没有头显能测 → 以前几款在头显上出过的问题逐项自查，有一项不过就不打包（HeadsetAudit）
            var audit = HeadsetAudit();
            File.WriteAllText("/tmp/skywright_headset_audit.txt", string.Join("\n", audit));
            var fails = audit.FindAll(l => l.StartsWith("✗"));
            if (fails.Count > 0) return "Failed 头显自查没过：" + string.Join("；", fails);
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
            PlayerSettings.Android.bundleVersionCode = int.Parse(DateTime.Now.ToString("MMddHH"));
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.None;
            bool export = !string.IsNullOrEmpty(exportDir);
            bool oldExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = export;
            string path;
            if (export) { path = Path.GetFullPath(exportDir); if (Directory.Exists(path)) return "Failed 导出目录已存在（先挪走旧的）：" + path; }
            else
            {
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "../Builds"));
                path = Path.GetFullPath(Path.Combine(Application.dataPath, $"../Builds/Skywright_{DateTime.Now:MMdd_HHmm}.apk"));
            }
            BuildReport rep;
            try { rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ProjectSetup.ScenePath }, locationPathName = path, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None }); }
            finally { EditorUserBuildSettings.exportAsGoogleAndroidProject = oldExport; }
            // 11-28：Burst 调试目录（<产品名>_BurstDebugInformation_DoNotShip）带本机路径、不能入库；产品名是中文时后面的脚本按名字找不到它 → 这里直接删
            if (export)
                foreach (var dir in new[] { path, Path.GetDirectoryName(path) })
                    if (Directory.Exists(dir))
                        foreach (var bd in Directory.GetDirectories(dir, "*_BurstDebugInformation_DoNotShip")) Directory.Delete(bd, true);
            var s = rep.summary;
            return export
                ? $"{s.result} 导出用时 {s.totalTime.TotalMinutes:0.0} 分钟 错误 {s.totalErrors} 版本 {PlayerSettings.bundleVersion} / {PlayerSettings.Android.bundleVersionCode} → {path}"
                : $"{s.result} 用时 {s.totalTime.TotalMinutes:0.0} 分钟 APK {(File.Exists(path) ? new FileInfo(path).Length / 1048576f : 0):0.0} MB 错误 {s.totalErrors} → {path}";
        }

        /// <summary>头显自查（11-28；以前几款在头显上出过的问题逐项查，照《鱼满堂》AAHeadset + 头显防护清单）。✓ 通过 / ⚠ 提醒 / ✗ 不打包</summary>
        public static List<string> HeadsetAudit()
        {
            var r = new List<string>();
            void Ok(bool c, string ok, string bad, bool warn = false) => r.Add(c ? "✓ " + ok : (warn ? "⚠ " : "✗ ") + bad);
            var c = AssetDatabase.LoadAssetAtPath<PXR_ProjectSetting>(PicoSettingPath);
            Ok(c && c.handTracking, "PICO 手势追踪开", "PICO 手势追踪没开（头显里手不出来）");
            Ok(c && c.videoSeeThrough, "PICO 视频透视开", "PICO 视频透视没开（头显里是黑的）");
            Ok(c && c.sceneCapture, "PICO 场景识别开（读真桌子 / 天花板）", "PICO 场景识别没开（读不到房间扫描，永远是虚拟桌 + 虚拟天顶）");
            var hi = File.ReadAllText("Assets/_Skywright/Scripts/Runtime/Input/HandInput.cs");
            Ok(hi.Contains("Sim => Application.isEditor && !XRSettings.isDeviceActive"), "“编辑器模拟”只在编辑器里（真机永远走真手 / 真头）", "Sim 判断在真机上可能成立（XR 还没起来那几帧会关头部追踪、搭假房间、真手失效）");
            var sg = File.ReadAllText("Assets/_Skywright/Scripts/Runtime/Game/SkyGame.cs");
            Ok(sg.Contains("if (Application.isEditor) BuildEditorRoom();"), "编辑器假房间只在编辑器里搭（不进头显）", "编辑器假房间可能被搭进头显");
            Ok(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP && PlayerSettings.Android.targetArchitectures == AndroidArchitecture.ARM64, "IL2CPP + ARM64", "脚本后端 / 架构不对");
            Ok(PlayerSettings.Android.applicationEntry == AndroidApplicationEntry.Activity, "入口 Activity（PICO 要求）", "入口不是 Activity");
            Ok(Path.GetFullPath(".").All(ch => ch < 128), "工程路径全英文", "工程路径含中文（安卓打包会卡死）");
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            Ok(ps.FindProperty("m_VirtualRealitySplashScreen")?.objectReferenceValue != null && !PlayerSettings.SplashScreen.showUnityLogo, "启动画面 MADE WITH TRIPO（含头显专用图）", "启动画面没设好（头显只认 VR Splash Image）");
            foreach (var bp in new[] { "Assets/_Skywright/Art/Brand/made_with_tripo.png", "Assets/_Skywright/Art/Brand/made_with_tripo_vr.png", "Assets/_Skywright/Art/Icon/icon_1024.png" })
            {
                var ti = AssetImporter.GetAtPath(bp) as TextureImporter;
                Ok(ti && ti.textureCompression == TextureImporterCompression.Uncompressed && !ti.mipmapEnabled && !ti.GetPlatformTextureSettings("Android").overridden, Path.GetFileName(bp) + " 不压缩、无 mipmap、无安卓覆盖", Path.GetFileName(bp) + " 会被压缩（头显里标志小字发糊）");
            }
            var rp = GraphicsSettings.defaultRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Ok(rp && !rp.supportsHDR, "管线 HDR 关", "管线 HDR 开着（一体机吃不消、透视透明度会变）");
            Ok(rp && !rp.supportsCameraDepthTexture && !rp.supportsCameraOpaqueTexture, "不要深度图 / 不透明图", "开了深度图或不透明图");
            Ok(rp && rp.msaaSampleCount == 4, "MSAA 4×", "MSAA 不是 4×", true);
            Ok(QualitySettings.names.Length == 1, "只有一个质量档", "有多个质量档，确认安卓用哪个", true);
            Ok(RenderSettings.ambientMode != AmbientMode.Skybox, "环境光不依赖天空盒（" + RenderSettings.ambientMode + "）", "环境光用天空盒（头显里没有天空盒，颜色会变）");
            Ok(AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(VariantKeeper.AssetPath), "着色器变体集合在（运行时材质的变体不被剔除）", "缺着色器变体集合：先跑 variant_sweep.sh");
            // 音频：不预加载 → 头显上第一次播放没声 / 只响半截
            int noPre = 0;
            foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Skywright" }))
            {
                var ai = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g));
                var st = ai.ContainsSampleSettingsOverride("Android") ? ai.GetOverrideSampleSettings("Android") : ai.defaultSampleSettings;
                if (!st.preloadAudioData && st.loadType != AudioClipLoadType.Streaming) noPre++;
            }
            Ok(noPre == 0, "音效都预加载", noPre + " 个音效没开预加载（头显上没声 / 只响半截，跑 Import Audio）");
            // 资源表脚本引用（11-26：AudioBank 的 m_Script 断了 → 全程无声）
            foreach (var ap in new[] { "Assets/_Skywright/Resources/AudioBank.asset", "Assets/_Skywright/Resources/PropArt.asset", "Assets/_Skywright/Resources/CoverArt.asset", "Assets/_Skywright/Resources/UIArt.asset", "Assets/_Skywright/Resources/GameTuning.asset" })
                Ok(AssetDatabase.LoadAssetAtPath<ScriptableObject>(ap) != null, Path.GetFileName(ap) + " 能读出来", Path.GetFileName(ap) + " 读不出来（脚本引用断了，头显里这一块全没有）");
            // 着色器：透明混合必须单独写透明度；必须支持双眼单通道
            foreach (var f in Directory.GetFiles("Assets/_Skywright/Shaders", "*.shader"))
            {
                var sh = File.ReadAllText(f); string n = Path.GetFileName(f);
                foreach (Match m in Regex.Matches(sh, @"Blend\s+(\w+)\s+(\w+)(\s*,\s*(\w+)\s+(\w+))?"))
                    if (!m.Groups[3].Success && m.Groups[1].Value == "SrcAlpha") r.Add("✗ " + n + "：" + m.Value + " 没单独写透明度混合（透视下把后面的实物擦透）");
                if (!sh.Contains("UNITY_VERTEX_OUTPUT_STEREO")) r.Add("✗ " + n + " 没做双眼单通道（头显里只有一只眼看得到）");
            }
            // 运行时代码：按名字找物体找不到关着的（头显专用物体默认关着）；引用 UnityEditor 打包编译不过
            foreach (var f in Directory.GetFiles("Assets/_Skywright/Scripts/Runtime", "*.cs", SearchOption.AllDirectories))
            {
                if (f.Replace('\\', '/').Contains("/Sim/")) continue;   // 编辑器模拟 / 自测
                var src = File.ReadAllText(f); string n = Path.GetFileName(f);
                if (src.Contains("GameObject.Find(")) r.Add("⚠ " + n + " 用了 GameObject.Find（找不到关着的物体）");
                if (src.Contains("using UnityEditor") && !src.Contains("#if UNITY_EDITOR")) r.Add("✗ " + n + " 运行时代码引用了 UnityEditor");
            }
            Ok(File.Exists("Assets/_Skywright/Scripts/Runtime/XR/HeadsetPerf.cs") && File.Exists("Assets/_Skywright/Scripts/Runtime/XR/Prewarm.cs"), "防卡顿套件在（72 Hz / 性能档 / 预热）", "缺防卡顿套件");
            Ok(UIImporter.EnsureGlyphs().Length == 0, "字体不缺字", "字体缺字（会显示方框）");
            var pc = PlayerCompileErrors();
            Ok(pc == "", "按真机条件编译通过（去掉编辑器专用代码后）", "按真机条件编译失败（编辑器里能编过、打包编不过）：" + pc);
            return r;
        }

        /// <summary>按安卓真机条件编译一遍运行时脚本（UNITY_EDITOR 不定义）。11-28：TestDriver 调了只在编辑器里有的 DebugEndless，编辑器里一切正常、打包才报错。
        ///   返回空串 = 通过；否则是第一条错误</summary>
        public static string PlayerCompileErrors()
        {
            string err = "";
            void OnMsg(string asm, UnityEditor.Compilation.CompilerMessage[] msgs)
            { foreach (var m in msgs) if (m.type == UnityEditor.Compilation.CompilerMessageType.Error && err == "") err = m.message; }
            UnityEditor.Compilation.CompilationPipeline.assemblyCompilationFinished += OnMsg;
            try
            {
                var o = new UnityEditor.Build.Player.ScriptCompilationSettings { target = BuildTarget.Android, group = BuildTargetGroup.Android, options = UnityEditor.Build.Player.ScriptCompilationOptions.None };
                var res = UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(o, "Temp/SW_PlayerCompile");
                if (err == "" && !res.assemblies.Contains("Assembly-CSharp.dll")) err = "没有生成 Assembly-CSharp.dll";
            }
            finally { UnityEditor.Compilation.CompilationPipeline.assemblyCompilationFinished -= OnMsg; }
            return err;
        }
    }
}
