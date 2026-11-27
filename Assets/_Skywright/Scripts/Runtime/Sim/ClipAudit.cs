// 穿模巡检（只在编辑器）：subject 下每个网格的顶点（抽样），检查是否落在场景里别的网格内部。
//   做法：临时给附近的网格加 MeshCollider，从顶点往上、往斜上各打一条射线逐层数穿面次数，两条都是单数 = 在里面（擦过网格边会误报，所以要两条都算）。
//   ignore：名字里含这些字的物体不参与（编辑器占位房间、粒子等）。返回一行行报告：“石件名 在 谁 里 N 点”。
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Skywright
{
    public static class ClipAudit
    {
        public static string Run(Transform subject, float radius = 1.6f, int stride = 5)
        {
            if (!subject) return "没有要检查的物体";
            bool hb = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            var added = new List<MeshCollider>();
            var center = subject.position;
            string[] ignore = { "EditorRoom", "Glow", "halo", "trail", "Motes", "Particles", "__", "Occluder", "Sky", "Shaft", "Shock", "Cracks", "FireGlow", "Ghost", "Demo" };
            bool Skip(Transform t) { for (var x = t; x; x = x.parent) foreach (var k in ignore) if (x.name.Contains(k)) return true; return false; }
            string Owner(Transform t)
            {
                // 归属：subject 的直接子物体名；其他物体取到场景里有意义的一层（往上找第一个不是 body / mesh / disc 的名字）
                for (var x = t; x; x = x.parent) if (x.parent == subject) return x.name;
                for (var x = t; x; x = x.parent) if (x.name != "body" && x.name != "mesh" && x.name != "disc" && x.name != "view") return x.name;
                return t.name;
            }
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (!mf.sharedMesh || !mf.gameObject.activeInHierarchy || Skip(mf.transform)) continue;
                var r = mf.GetComponent<Renderer>(); if (!r || !r.enabled) continue;
                if ((r.bounds.center - center).magnitude > radius + r.bounds.extents.magnitude) continue;
                if (mf.GetComponent<Collider>()) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc);
            }
            Physics.SyncTransforms();
            var hits = new Dictionary<string, Dictionary<string, int>>(); var checkedN = new Dictionary<string, int>();
            var dirs = new[] { Vector3.up, new Vector3(0.37f, 0.8f, 0.47f).normalized };
            foreach (var mf in subject.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh || !mf.gameObject.activeInHierarchy || Skip(mf.transform)) continue;
                string me = Owner(mf.transform);
                var v = mf.sharedMesh.vertices; int n = 0;
                for (int i = 0; i < v.Length; i += stride)
                {
                    var p = mf.transform.TransformPoint(v[i]); n++;
                    List<string> inside = null;
                    foreach (var d in dirs)
                    {
                        var cnt = new Dictionary<string, int>(); var o = p + d * 0.0005f;
                        for (int k = 0; k < 64; k++)
                        {
                            if (!Physics.Raycast(o, d, out var h, 4f)) break;
                            var ht = h.collider.transform;
                            if (!ht.IsChildOf(subject) || Owner(ht) != me) { var nm = ht.IsChildOf(subject) ? Owner(ht) : Owner(ht); if (nm != me) cnt[nm] = (cnt.TryGetValue(nm, out var c0) ? c0 : 0) + 1; }
                            o = h.point + d * 0.0003f;
                        }
                        var odd = new List<string>(); foreach (var kv in cnt) if (kv.Value % 2 == 1) odd.Add(kv.Key);
                        if (inside == null) inside = odd; else inside.RemoveAll(x => !odd.Contains(x));
                    }
                    if (inside == null) continue;
                    foreach (var nm in inside)
                    {
                        if (!hits.TryGetValue(me, out var dct)) hits[me] = dct = new Dictionary<string, int>();
                        dct[nm] = (dct.TryGetValue(nm, out var c1) ? c1 : 0) + 1;
                    }
                }
                checkedN[me] = (checkedN.TryGetValue(me, out var c2) ? c2 : 0) + n;
            }
            foreach (var mc in added) if (mc) Object.DestroyImmediate(mc);
            Physics.queriesHitBackfaces = hb;
            var sb = new StringBuilder();
            foreach (var kv in checkedN)
            {
                sb.Append(kv.Key).Append("：抽查 ").Append(kv.Value).Append(" 点");
                if (hits.TryGetValue(kv.Key, out var d)) foreach (var x in d) sb.Append("  在 ").Append(x.Key).Append(" 里 ").Append(x.Value);
                else sb.Append("  无穿模");
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
#endif
