// 导入碎块美术：Art/Pieces/<name>.bytes（tools/glb_to_unity.py 产出）→ 网格资产 + URP 材质 + Resources/PieceArt.asset。
// 坐标：数据里是“游戏坐标”，数字和 PieceShapes 一致（碰撞体用的也是这些数字，所以外观和碰撞永远对得上）。
// 切线：数据里没有时用 Unity 的 MikkTSpace 重算（和 Blender 烘焙用的是同一种算法）。
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Skywright.EditorTools
{
    public static class PieceArtImporter
    {
        const string Dir = "Assets/_Skywright/Art/Pieces";
        static readonly string[] Names = { "cube", "bar", "slab", "lcorner", "zbrick", "pillar", "column", "capital", "corbel", "arch", "stair", "wedge", "keystone", "dome", "orb" };
        static readonly float[] Metal = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0.35f, 1f };

        [MenuItem("Skywright/Import Piece Art")]
        public static string ImportAll()
        {
            Directory.CreateDirectory(Dir + "/Meshes"); Directory.CreateDirectory(Dir + "/Materials");
            AssetDatabase.Refresh();
            var art = AssetDatabase.LoadAssetAtPath<PieceArt>("Assets/_Skywright/Resources/PieceArt.asset");
            if (!art) { art = ScriptableObject.CreateInstance<PieceArt>(); AssetDatabase.CreateAsset(art, "Assets/_Skywright/Resources/PieceArt.asset"); }
            var log = new StringBuilder();
            for (int i = 0; i < Names.Length; i++)
            {
                string n = Names[i];
                var path = $"{Dir}/{n}.bytes";
                if (!File.Exists(path)) { log.AppendLine($"{n}: 缺数据"); continue; }
                var mp = $"{Dir}/Meshes/{n}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
                bool fresh = !mesh;
                if (fresh) mesh = new Mesh();
                ReadMesh(path, n, mesh);      // 直接写进已有的网格对象（复制序列化数据不会刷新已上传到显卡的网格）
                if (fresh) AssetDatabase.CreateAsset(mesh, mp); else EditorUtility.SetDirty(mesh);
                SetupTex($"{Dir}/Tex/{n}_albedo.png", true, false);
                SetupTex($"{Dir}/Tex/{n}_normal.png", false, true);
                SetupTex($"{Dir}/Tex/{n}_ms.png", false, false);
                var mat = MakeMat(n, Metal[i]);
                art.meshes[i] = mesh; art.materials[i] = mat;
                log.AppendLine($"{n}: 顶点 {mesh.vertexCount} 三角面 {mesh.triangles.Length / 3} 包围盒 {mesh.bounds.min / Grid.U} ~ {mesh.bounds.max / Grid.U}");
            }
            EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
            return log.ToString();
        }

        /// <summary>导入一件（布景件也用）：dir 下的 name.bytes + Tex/name_*.png → 网格资产 + URP 材质</summary>
        public static (Mesh, Material) ImportOne(string dir, string n, float metal)
        {
            System.IO.Directory.CreateDirectory(dir + "/Meshes"); System.IO.Directory.CreateDirectory(dir + "/Materials");
            var mp = $"{dir}/Meshes/{n}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp); bool fresh = !mesh; if (fresh) mesh = new Mesh();
            ReadMesh($"{dir}/{n}.bytes", n, mesh);
            if (fresh) AssetDatabase.CreateAsset(mesh, mp); else EditorUtility.SetDirty(mesh);
            SetupTex($"{dir}/Tex/{n}_albedo.png", true, false);
            SetupTex($"{dir}/Tex/{n}_normal.png", false, true);
            SetupTex($"{dir}/Tex/{n}_ms.png", false, false);
            return (mesh, MakeMat(n, metal, dir));
        }

        static Mesh ReadMesh(string path, string name, Mesh m)
        {
            var bytes = File.ReadAllBytes(path);
            int hl = System.BitConverter.ToInt32(bytes, 0);
            var head = JsonUtility.FromJson<Head>(Encoding.UTF8.GetString(bytes, 4, hl));
            int o = 4 + hl, n = head.vertices;
            float F() { float v = System.BitConverter.ToSingle(bytes, o); o += 4; return v; }
            var pos = new Vector3[n]; var nrm = new Vector3[n]; var uv = new Vector2[n]; Vector4[] tan = null;
            for (int k = 0; k < n; k++) pos[k] = new Vector3(F(), F(), F());
            for (int k = 0; k < n; k++) nrm[k] = new Vector3(F(), F(), F());
            if (head.tangents) { tan = new Vector4[n]; for (int k = 0; k < n; k++) tan[k] = new Vector4(F(), F(), F(), -F()); }
            for (int k = 0; k < n; k++) { float u = F(), v = F(); uv[k] = new Vector2(u, 1f - v); }   // glTF 贴图坐标原点在左上角，Unity 在左下角：v 翻回来
            var idx = new int[head.indices];
            for (int k = 0; k < idx.Length; k++) { idx[k] = (int)System.BitConverter.ToUInt32(bytes, o); o += 4; }
            // 不翻绕序：右手系的数字原样进左手系，几何整体镜像，镜像本身就把“从外面看的绕序”反过来了，正好符合 Unity 的正面朝向
            m.Clear(); m.name = "SW_Art_" + name;
            m.indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.vertices = pos; m.normals = nrm; m.uv = uv; m.triangles = idx;
            if (tan != null) m.tangents = tan; else m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        [System.Serializable] class Head { public int vertices; public int indices; public bool tangents; }

        static void SetupTex(string path, bool srgb, bool normal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) { AssetDatabase.ImportAsset(path); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
            if (!ti) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb; ti.mipmapEnabled = true; ti.anisoLevel = 8; ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true; android.maxTextureSize = 2048; android.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(android);
            ti.SaveAndReimport();
        }

        static Material MakeMat(string n, float metal, string dir = Dir)
        {
            var mp = $"{dir}/Materials/{n}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Tex/{n}_albedo.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Tex/{n}_normal.png"));
            mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Tex/{n}_ms.png"));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f);            // 有贴图时 = 贴图 A 通道 × 这个值
            mat.SetFloat("_SmoothnessTextureChannel", 0);
            mat.SetFloat("_Metallic", metal);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
