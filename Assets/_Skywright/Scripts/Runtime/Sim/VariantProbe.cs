// 着色器变体采集（只在编辑器）：运行时每 0.5 秒记下场景里所有渲染器实际用到的“着色器 + 关键字”组合，追加到 Library/SW_Variants.txt。
//   11-27：运行时 new Material + EnableKeyword 的变体（_ALPHATEST_ON、_SURFACE_TYPE_TRANSPARENT、TMP 刻字的 UNDERLAY_INNER / BEVEL_ON、
//   _EMISSION 与 _NORMALMAP 的组合…）没有材质资源用过，打包时会被剔除 → 头显里字变平、虚影不透明、脚印变方块，编辑器里看不出。
//   采集完在编辑模式下跑 Skywright/Save Shader Variants（VariantKeeper）写成 ShaderVariantCollection，加进 Graphics 设置的预加载列表 → 打包必定包含。
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Skywright
{
    public class VariantProbe : MonoBehaviour
    {
        public static bool On;
        public const string FilePath = "Library/SW_Variants.txt";
        static readonly HashSet<string> seen = new();
        float t;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { var g = new GameObject("__VariantProbe"); DontDestroyOnLoad(g); g.hideFlags = HideFlags.HideAndDontSave; g.AddComponent<VariantProbe>(); }

        void Update()
        {
            if (!On) return;
            t -= Time.unscaledDeltaTime; if (t > 0) return; t = 0.5f;
            Sample();
        }

        public static int Sample()
        {
            var add = new List<string>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !m.shader) continue;
                    var kws = new List<string>(); foreach (var k in m.enabledKeywords) kws.Add(k.name); kws.Sort();
                    var line = m.shader.name + "|" + string.Join(" ", kws);
                    if (seen.Add(line)) add.Add(line);
                }
            if (add.Count > 0) File.AppendAllLines(FilePath, add);
            return add.Count;
        }
    }
}
#endif
