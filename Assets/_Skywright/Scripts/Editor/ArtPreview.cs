// 编辑器里不进运行模式，直接摆一排碎块渲染预览图（核对美术导入：朝向、法线凹凸、材质）。
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Skywright.EditorTools
{
    public static class ArtPreview
    {
        /// <summary>mode: 0 = 正式材质，1 = 纯白（不带贴图），2 = 只去掉法线贴图</summary>
        public static int Mode;
        public static string Render(string path, Vector3 camPos, Vector3 look, float fov = 40, int w = 1600, int h = 1000)
        {
            var white = new Material(Shader.Find("Universal Render Pipeline/Lit")); white.SetFloat("_Smoothness", 0.3f);
            var root = new GameObject("__ArtPreview");
            try
            {
                var art = PieceArt.I;
                var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube); plinth.transform.SetParent(root.transform);
                plinth.transform.localScale = new Vector3(1.1f, 0.04f, 0.7f); plinth.transform.position = new Vector3(0, -0.02f, 0);
                var pm = new Material(Shader.Find("Universal Render Pipeline/Lit")); pm.SetColor("_BaseColor", new Color(0.23f, 0.21f, 0.2f)); pm.SetFloat("_Smoothness", 0.15f);
                plinth.GetComponent<Renderer>().sharedMaterial = pm;
                Shape[][] rows = {
                    new[] { Shape.Column, Shape.Capital, Shape.Pillar, Shape.Arch, Shape.Corbel },
                    new[] { Shape.Bar, Shape.Slab, Shape.LCorner, Shape.ZBrick, Shape.Stair },
                    new[] { Shape.Cube, Shape.Wedge, Shape.Keystone, Shape.Dome, Shape.Orb } };
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 5; c++)
                    {
                        var s = rows[r][c]; var d = PieceShapes.Get(s);
                        var g = new GameObject(s.ToString()); g.transform.SetParent(root.transform);
                        g.AddComponent<MeshFilter>().sharedMesh = art.meshes[(int)s];
                        Material mm = art.materials[(int)s];
                        if (Mode == 1) mm = white;
                        else if (Mode == 2) { mm = new Material(mm); mm.SetTexture("_BumpMap", null); mm.DisableKeyword("_NORMALMAP"); }
                        g.AddComponent<MeshRenderer>().sharedMaterial = mm;
                        var sz = d.size * Grid.U;
                        g.transform.position = new Vector3(-0.36f + c * 0.18f - sz.x / 2, 0, 0.2f - r * 0.2f - sz.z / 2);
                    }
                var lg = new GameObject("L"); lg.transform.SetParent(root.transform);
                var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f; l.color = new Color(1f, 0.96f, 0.9f); l.shadows = LightShadows.Soft;
                lg.transform.rotation = Quaternion.Euler(45, -40, 0);
                var cg = new GameObject("C"); cg.transform.SetParent(root.transform);
                var cam = cg.AddComponent<Camera>(); cam.fieldOfView = fov; cam.nearClipPlane = 0.01f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.86f, 0.85f, 0.82f);
                cg.AddComponent<UniversalAdditionalCameraData>();
                cg.transform.position = camPos; cg.transform.LookAt(look);
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                RenderTexture.active = null; cam.targetTexture = null;
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release();
                return "ok " + path;
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
