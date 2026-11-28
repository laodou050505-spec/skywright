// 开机预热（11-28：没有头显能测 → 照《木垒》11-27 的做法提前防卡顿）。
// 头显（Vulkan / GLES）第一次画某种“着色器 + 关键字 + 渲染状态 + 顶点格式”组合时，驱动要现编译管线，会卡几十毫秒；
// 在头显里就是画面突然顿一下（第一次破顶、第一次出提示碑、第一次火盆熄灭冒烟……），很容易晕。
// 着色器变体集合（VariantKeeper）只保证变体被打进包；管线状态要真画一次才编译。做法：开局时把游戏里会出现的东西在相机正前方各画一帧：
//   ① 材质：场景里所有渲染器（包括关着的）+ 碎块美术表 + 封面 / 界面石件表里的全部材质，每种挂在 1 mm 小方块上，一半投阴影一半不投；
//   ② 粒子：场景里每个粒子渲染器的材质 + 渲染方式（公告板 / 拉伸）各发一颗（粒子的顶点格式和普通网格不同，要单独画）；
//   ③ 文字：刻字 / 浮金字各一段（TextMeshPro 的刻字变体）。
// 全部在相机前 1.2 米、1 毫米大小（画了但看不见），透视下玩家什么也看不到；每帧最多新加 8 种，避免某一帧本身卡太久。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public static class Prewarm
    {
        public static bool Done { get; private set; }
        public static float Seconds { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Done = false; Seconds = 0; }

        public static IEnumerator Run(Camera cam)
        {
            if (Done || !cam) yield break;
            float t0 = Time.realtimeSinceStartup;
            var root = new GameObject("Prewarm").transform;
            var ct = cam.transform;
            root.position = ct.position + ct.forward * 1.2f;
            root.rotation = ct.rotation;

            // ① 材质
            var mats = new HashSet<Material>();
            void Add(Material m) { if (m && m.shader) mats.Add(m); }
            var parts = new List<ParticleSystemRenderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (!r) continue;
                if (r is ParticleSystemRenderer pr) { parts.Add(pr); continue; }
                foreach (var m in r.sharedMaterials) Add(m);
            }
            // 不用 Resources.LoadAll：会把 Resources 下所有资源（大贴图、PICO 调试面板）都读进内存；需要的材质场景 / 两张美术表里都有
            var pa = PieceArt.I; if (pa && pa.materials != null) foreach (var m in pa.materials) Add(m);
            var ca = CoverArt.I;
            if (ca)
            {
                void P(CoverArt.Piece p) { if (p?.mats != null) foreach (var m in p.mats) Add(m); }
                foreach (var p in new[] { ca.titan, ca.seal, ca.quitZh, ca.quitEn, ca.steleZh, ca.steleEn }) P(p);
                foreach (var arr in new[] { ca.stepsZh, ca.stepsEn, ca.rubble, ca.clouds, ca.ui }) if (arr != null) foreach (var p in arr) P(p);
                Add(ca.gold);
            }
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(cube);
            int i = 0;
            foreach (var m in mats)
            {
                if (i > 0 && i % 8 == 0) yield return null;
                var g = new GameObject("pw_" + m.name);
                g.transform.SetParent(root, false);
                g.transform.localPosition = new Vector3((i % 10) * 0.0012f, (i / 10) * 0.0012f, 0);
                g.transform.localScale = Vector3.one * 0.001f;
                g.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = i % 2 == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                i++;
            }
            float tMats = Time.realtimeSinceStartup - t0;
            yield return null;

            // ② 粒子：同一种（材质 + 渲染方式）只发一颗
            var seen = new HashSet<(Material, ParticleSystemRenderMode)>();
            int np = 0;
            foreach (var src in parts)
            {
                if (!src || !src.sharedMaterial || !seen.Add((src.sharedMaterial, src.renderMode))) continue;
                if (np > 0 && np % 8 == 0) yield return null;
                var g = new GameObject("pwp_" + src.sharedMaterial.name);
                g.transform.SetParent(root, false);
                g.transform.localPosition = new Vector3((np % 10) * 0.0012f, -0.004f - (np / 10) * 0.0012f, 0);
                var ps = g.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var mm = ps.main; mm.playOnAwake = false; mm.loop = false; mm.startSize = 0.001f; mm.startSpeed = 0f; mm.startLifetime = 1f; mm.simulationSpace = ParticleSystemSimulationSpace.Local;
                var em = ps.emission; em.enabled = false;
                var sh = ps.shape; sh.enabled = false;
                var r = g.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = src.sharedMaterial; r.renderMode = src.renderMode; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (src.renderMode == ParticleSystemRenderMode.Stretch) { r.velocityScale = 0f; r.lengthScale = 2f; }
                ps.Play(); ps.Emit(1);
                np++;
            }

            // ③ 文字：刻字 + 浮金字（字体材质的两种变体）
            var carved = UIKit.Carved(root, "筑天 SKYWRIGHT", new Vector3(0, 0.004f, 0), 0.001f, 0.02f);
            var gilt = UIKit.Text(root, "筑天 SKYWRIGHT", new Vector3(0, 0.006f, 0), 0.001f, 0.02f);

            for (int f = 0; f < 4; f++) yield return null;
            Object.Destroy(root.gameObject);
            Done = true;
            Seconds = Time.realtimeSinceStartup - t0;
            Debug.Log($"[筑天][预热] 材质 {mats.Count} 种（{tMats:0.00}s）、粒子 {np} 种、文字 2 种，共 {Seconds:0.00}s，最长一帧 {HeadsetPerf.PrewarmWorst * 1000f:0}ms");
        }
    }
}
