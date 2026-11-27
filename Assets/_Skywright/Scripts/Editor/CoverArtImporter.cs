// 导入封面美术：Art/Cover/<名>.bytes（Tools/art/cover_to_unity.py 产出，多子网格）→ 网格资源 + 材质 → Resources/CoverArt.asset。
// 命令行：cs.py 'result.Log(Skywright.EditorTools.CoverArtImporter.ImportAll());'
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Skywright;

namespace Skywright.EditorTools
{
    public static class CoverArtImporter
    {
        const string Dir = "Assets/_Skywright/Art/Cover";

        [MenuItem("Skywright/Import Cover Art")]
        public static string ImportAll()
        {
            Directory.CreateDirectory(Dir + "/Meshes"); Directory.CreateDirectory(Dir + "/Materials");
            AssetDatabase.Refresh();
            const string ap = "Assets/_Skywright/Resources/CoverArt.asset";
            var art = AssetDatabase.LoadAssetAtPath<CoverArt>(ap);
            if (!art) { art = ScriptableObject.CreateInstance<CoverArt>(); AssetDatabase.CreateAsset(art, ap); }
            var log = new StringBuilder();

            // 金箔：所有石件共用。磨旧的金（不太亮），自发光默认黑，悬停时逐个物体点亮
            art.gold = Mat("cover_gold", m =>
            {
                m.SetColor("_BaseColor", new Color(0.70f, 0.50f, 0.20f)); m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 0.52f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // 设 None 会被 URP 校验关掉 _EMISSION
            });
            CoverArt.Piece Stone(string n, int texMax = 1024)
            {
                var p = new CoverArt.Piece { name = n, mesh = MeshOf(n) }; p.sealX = lastSealX;
                Tex($"{Dir}/Tex/{n}_albedo.png", true, false, texMax); Tex($"{Dir}/Tex/{n}_normal.png", false, true, texMax); Tex($"{Dir}/Tex/{n}_ms.png", false, false, texMax);
                var marble = Mat(n, m =>
                {
                    m.SetTexture("_BaseMap", Load($"{Dir}/Tex/{n}_albedo.png")); m.SetColor("_BaseColor", Color.white);
                    m.SetTexture("_BumpMap", Load($"{Dir}/Tex/{n}_normal.png")); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
                    m.SetTexture("_MetallicGlossMap", Load($"{Dir}/Tex/{n}_ms.png")); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0); m.SetFloat("_Metallic", 1f);
                });
                p.mats = p.mesh.subMeshCount > 1 ? new[] { marble, art.gold } : new[] { marble };
                log.AppendLine($"{n}: 顶点 {p.mesh.vertexCount} 三角面 {p.mesh.triangles.Length / 3} 子网格 {p.mesh.subMeshCount}");
                return p;
            }
            art.steleZh = Stone("cover_stele_zh", 2048); art.steleEn = Stone("cover_stele_en", 2048);
            art.seal = Stone("cover_seal", 512);
            art.quitZh = Stone("cover_quit_zh"); art.quitEn = Stone("cover_quit_en");
            string[] keys = { "start", "endless", "settings" };
            for (int i = 0; i < 3; i++) { art.stepsZh[i] = Stone($"cover_step_{keys[i]}_zh"); art.stepsEn[i] = Stone($"cover_step_{keys[i]}_en"); }
            // 界面石件：Art/Cover 下所有 cover_ui_*.bytes
            var uis = new System.Collections.Generic.List<CoverArt.Piece>();
            foreach (var f in Directory.GetFiles(Dir, "cover_ui_*.bytes")) uis.Add(Stone(Path.GetFileNameWithoutExtension(f), Path.GetFileName(f).StartsWith("cover_ui_minus") || Path.GetFileName(f).StartsWith("cover_ui_plus") ? 256 : 1024));
            uis.Sort((a, b) => string.CompareOrdinal(a.name, b.name)); art.ui = uis.ToArray();
            // 巨神：只有 Tripo 烘焙的大理石本色（4K），半哑光
            {
                const string n = "cover_titan";
                var p = new CoverArt.Piece { name = n, mesh = MeshOf(n) };
                Tex($"{Dir}/Tex/{n}_albedo.png", true, false, 4096);
                p.mats = new[] { Mat(n, m => { m.SetTexture("_BaseMap", Load($"{Dir}/Tex/{n}_albedo.png")); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.28f); }) };
                art.titan = p;
                log.AppendLine($"{n}: 顶点 {p.mesh.vertexCount} 三角面 {p.mesh.triangles.Length / 3}");
            }
            // 11-26 大理石卷云（P2 白模 + 卡拉拉大理石烘焙）
            art.clouds = File.Exists($"{Dir}/cover_cloud.bytes") ? new[] { Stone("cover_cloud", 2048) } : new CoverArt.Piece[0];
            Tex("Assets/_Skywright/Art/Cover/cover_dome.png", true, false, 2048);   // 穹顶油画（banana_pro 2K；4K 接口报图太大）
            var rb = new System.Collections.Generic.List<CoverArt.Piece>();
            for (int i = 0; i < 16; i++) if (File.Exists($"{Dir}/cover_rubble_{i}.bytes")) rb.Add(Stone($"cover_rubble_{i}", 256));
            art.rubble = rb.ToArray();
            art.domePainting = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Skywright/Art/Cover/cover_dome.png");
            EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static Texture2D Load(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

        static Material Mat(string n, System.Action<Material> setup)
        {
            var mp = $"{Dir}/Materials/{n}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, mp); }
            setup(mat); mat.enableInstancing = true; EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Tex(string path, bool srgb, bool normal, int max)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);   // 新拷进来的贴图要同步导入，否则 Load 拿到空
            var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (!ti) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb; ti.mipmapEnabled = true; ti.anisoLevel = 8; ti.maxTextureSize = max;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            var a = ti.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = max; a.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(a); ti.SaveAndReimport();
        }

        [System.Serializable] class Head { public int vertices; public bool tangents; public int[] submeshes; public float sealX = -999f; }
        static float lastSealX;

        static Mesh MeshOf(string n)
        {
            var mp = $"{Dir}/Meshes/{n}.asset";
            // CopySerialized 覆盖网格不刷新显卡：已有就 Clear 后写回同一个 Mesh
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(mp); bool fresh = !m; if (fresh) m = new Mesh();
            var bytes = File.ReadAllBytes($"{Dir}/{n}.bytes");
            int hl = System.BitConverter.ToInt32(bytes, 0);
            var head = JsonUtility.FromJson<Head>(Encoding.UTF8.GetString(bytes, 4, hl));
            lastSealX = head.sealX;
            int o = 4 + hl, nv = head.vertices;
            float F() { float v = System.BitConverter.ToSingle(bytes, o); o += 4; return v; }
            var pos = new Vector3[nv]; var nrm = new Vector3[nv]; var uv = new Vector2[nv]; Vector4[] tan = null;
            // glTF 右手系 → Unity 左手系：x 取反 + 翻绕序（标准换算）。PieceArtImporter 是原样照搬 = 整体镜像，碎块对称看不出来，
            // 封面有字，镜像后字是反的，必须真换算。切线 x 取反；w：镜像翻一次、下面 v 翻转再翻一次 → 不变
            for (int k = 0; k < nv; k++) pos[k] = new Vector3(-F(), F(), F());
            for (int k = 0; k < nv; k++) nrm[k] = new Vector3(-F(), F(), F());
            if (head.tangents) { tan = new Vector4[nv]; for (int k = 0; k < nv; k++) tan[k] = new Vector4(-F(), F(), F(), F()); }
            for (int k = 0; k < nv; k++) { float u = F(), v = F(); uv[k] = new Vector2(u, 1f - v); }   // glTF 贴图原点在左上
            m.Clear(); m.name = "SW_Cover_" + n;
            m.indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.vertices = pos; m.normals = nrm; m.uv = uv;
            m.subMeshCount = head.submeshes.Length;
            for (int s = 0; s < head.submeshes.Length; s++)
            {
                var idx = new int[head.submeshes[s]];
                for (int k = 0; k < idx.Length; k++) { idx[k] = (int)System.BitConverter.ToUInt32(bytes, o); o += 4; }
                for (int k = 0; k < idx.Length; k += 3) (idx[k + 1], idx[k + 2]) = (idx[k + 2], idx[k + 1]);   // x 取反后翻绕序，正面朝外
                m.SetTriangles(idx, s);
            }
            if (tan != null) m.tangents = tan; else m.RecalculateTangents();
            m.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(m, mp); else EditorUtility.SetDirty(m);
            return m;
        }
    }
}
