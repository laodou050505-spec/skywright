// 一键搭工程：物理层 + 碰撞矩阵 + 物理参数（方案第 12 节）+ 可调参数资源 + 主场景。
// 菜单 Skywright/Setup Project；命令行 cs.py 'ProjectSetup.All(); result.Log("ok");'
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Skywright.EditorTools
{
    public static class ProjectSetup
    {
        const string Root = "Assets/_Skywright";
        public const string ScenePath = Root + "/Scenes/Main.unity";

        [MenuItem("Skywright/Setup Project")]
        public static void All()
        {
            Layers();
            PhysicsSettings();
            Tunings();
            BuildScene();
            AssetDatabase.SaveAssets();
        }

        static void Layers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            void Set(int i, string n) { layers.GetArrayElementAtIndex(i).stringValue = n; }
            Set(Skywright.Layers.Piece, "SW_Piece"); Set(Skywright.Layers.Free, "SW_Free");
            Set(Skywright.Layers.Loose, "SW_Loose"); Set(Skywright.Layers.Table, "SW_Table");
            tm.ApplyModifiedProperties();
            int P = Skywright.Layers.Piece, F = Skywright.Layers.Free, L = Skywright.Layers.Loose, T = Skywright.Layers.Table;
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(F, i, true);   // 云口 / 悬停 / 手里的块：谁也不碰
            Physics.IgnoreLayerCollision(P, P, false);
            Physics.IgnoreLayerCollision(P, L, false);
            Physics.IgnoreLayerCollision(P, T, true);    // 塔上的块穿过桌面沉进井里
            Physics.IgnoreLayerCollision(L, T, false);   // 掉下去的块砸桌面 / 地面
            Physics.IgnoreLayerCollision(L, L, false);
            Physics.IgnoreLayerCollision(T, T, true);
        }

        static void PhysicsSettings()
        {
            Physics.defaultSolverIterations = 12;
            Physics.defaultSolverVelocityIterations = 4;
            Physics.sleepThreshold = 0.0015f;
            Physics.defaultContactOffset = 0.002f;
            Physics.bounceThreshold = 0.5f;
            Physics.defaultMaxDepenetrationVelocity = 0.5f;
            Time.fixedDeltaTime = 0.01f;   // 100 Hz：小块叠高更稳
        }

        static void Tunings()
        {
            const string dir = Root + "/Resources";
            System.IO.Directory.CreateDirectory(dir);
            if (!AssetDatabase.LoadAssetAtPath<InputTuning>(dir + "/InputTuning.asset")) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<InputTuning>(), dir + "/InputTuning.asset");
            if (!AssetDatabase.LoadAssetAtPath<GameTuning>(dir + "/GameTuning.asset")) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GameTuning>(), dir + "/GameTuning.asset");
        }

        [MenuItem("Skywright/Build Main Scene")]
        public static void BuildScene()
        {
            System.IO.Directory.CreateDirectory(Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 灯光：暖色主光 + 环境光
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.95f, 0.86f); sun.intensity = 1.1f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52, -35, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.64f, 0.68f); RenderSettings.ambientEquatorColor = new Color(0.52f, 0.5f, 0.47f); RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.24f);
            // XR 装置（照 WarTable/GameSetup.BuildXR）
            var origin = new GameObject("XR Origin").transform;
            var camGO = new GameObject("XR Camera"); camGO.transform.SetParent(origin, false);
            camGO.transform.localPosition = new Vector3(0, 1.62f, -0.5f);
            var cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.nearClipPlane = 0.02f; cam.farClipPlane = 30f; cam.fieldOfView = 80f;
            camGO.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;   // 透视下后处理会破坏 alpha
            camGO.AddComponent<AudioListener>();
            camGO.tag = "MainCamera";
            var tpd = camGO.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("HeadPos", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("HeadRot", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, "<XRHMD>/trackingState", expectedControlType: "Integer"));   // 11-27 照《摘星》真机修复补上
            var pxr = origin.gameObject.AddComponent<ByteDance.PICO.XR.PXR_Manager>();
            pxr.eyeTracking = true;
            // 11-27：透视合成按“预乘透明度”。所有半透明 / 发光着色器在显卡里都是预乘累加的（Blend One OneMinusSrcAlpha），
            //   预乘合成 = 最终画面 = 颜色 + 真实房间 ×（1 − 透明度），和编辑器里画在背景上的公式完全一样 → 头显和编辑器看到的一致。
            //   默认的非预乘合成会再乘一次透明度：叠加型发光（火、微粒、光柱）在真实房间前看不见，半透明云发暗发脏
            //   （灯阵、天底在真机上都遇到过）。
            pxr.usePremultipliedAlpha = true;
            var pc = ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig();
            if (pc != null) { pc.handTracking = true; pc.eyeTracking = true; pc.videoSeeThrough = true; EditorUtility.SetDirty(pc); }
            origin.gameObject.AddComponent<MRRig>().cam = cam;
            // 玩法
            var game = new GameObject("Game");
            var input = game.AddComponent<HandInput>(); input.cam = cam; input.origin = origin;
            var sim = game.AddComponent<SimHands>(); sim.cam = cam;
            var tower = game.AddComponent<Tower>();
            var grab = game.AddComponent<Grabber>(); grab.input = input; grab.tower = tower;
            var sp = game.AddComponent<Spawner>(); sp.tower = tower; sp.grabber = grab;
            var sg = game.AddComponent<SkyGame>(); sg.input = input; sg.grabber = grab; sg.tower = tower; sg.spawner = sp; sg.head = cam;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[Skywright] 主场景已生成 " + ScenePath);
        }
    }
}
