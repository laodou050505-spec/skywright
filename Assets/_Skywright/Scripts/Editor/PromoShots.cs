// Vibe Lab 详情截图助手（11-28，照《木垒》PromoShots）：
//   游戏画面一律引擎实拍：同一机位黑底、白底各拍一张（Python 里差分取透明度，叠加发光的金太阳 / 光柱也保得住）；
//   再拍一张“白模房间”（编辑器替身墙地 + 模拟扫描出的桌子 / 天花板，游戏内容全藏），交给生图模型转成写实房间照片当透视背景。
//   合成：Tools/promo/compose.py。生成模型只画房间，不碰游戏内容。
//   用法：cs.py 'PromoShots.All();'，进度写在 /tmp/sw_promo/log.txt。房间用模拟类型 1（真桌子 + 平天花板）。
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Skywright;
using UnityEditor;
using UnityEngine;

namespace Skywright.EditorTools
{
    public static class PromoShots
    {
        public const int W = 2560, H = 1440;
        public static string Dir = "/tmp/sw_promo";
        static SkyGame G => Object.FindAnyObjectByType<SkyGame>();
        static void Log(string s) { Directory.CreateDirectory(Dir); File.AppendAllText(Dir + "/log.txt", System.DateTime.Now.ToString("HH:mm:ss ") + s + "\n"); Debug.Log("[宣传] " + s); }

        static bool IsRoom(Transform t) { for (var p = t; p; p = p.parent) if (p.name.StartsWith("EditorRoom")) return true; return false; }
        static bool IsSimHand(Transform t) { for (var p = t; p; p = p.parent) if (p.name.StartsWith("SimHand")) return true; return false; }

        static void Render(string path, Vector3 pos, Vector3 look, float fov, Color bg)
        {
            var go = new GameObject("__PromoCam"); var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.01f; cam.farClipPlane = 60f; cam.fieldOfView = fov; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(go);
        }

        /// <summary>游戏层：藏掉替身房间和模拟手，黑底 / 白底各一张</summary>
        public static void Pair(string name, Vector3 pos, Vector3 look, float fov)
        {
            var hide = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                if (r.enabled && (IsRoom(r.transform) || IsSimHand(r.transform))) { r.enabled = false; hide.Add(r); }
            try { Render($"{Dir}/{name}_k.png", pos, look, fov, Color.black); Render($"{Dir}/{name}_w.png", pos, look, fov, Color.white); }
            finally { foreach (var r in hide) if (r) r.enabled = true; }
        }

        /// <summary>白模房间：只留替身墙 / 地 / 天花板 / 桌子（换成正常写深度的浅灰 / 木色材质），其余全藏</summary>
        public static void Room(string name, Vector3 pos, Vector3 look, float fov)
        {
            var off = new List<Renderer>(); var swapped = new Dictionary<Renderer, Material[]>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.8f)); mat.SetFloat("_Smoothness", 0.1f);
            var wood = new Material(mat); wood.SetColor("_BaseColor", new Color(0.62f, 0.5f, 0.38f));
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled) continue;
                if (IsRoom(r.transform)) { swapped[r] = r.sharedMaterials; r.sharedMaterial = r.name.StartsWith("Table") || r.name.StartsWith("Leg") ? wood : mat; }
                else { r.enabled = false; off.Add(r); }
            }
            try { Render($"{Dir}/{name}_room.png", pos, look, fov, new Color(0.9f, 0.9f, 0.92f)); }
            finally { foreach (var r in off) if (r) r.enabled = true; foreach (var kv in swapped) if (kv.Key) kv.Key.sharedMaterials = kv.Value; }
        }

        /// <summary>只拍哪几个机位（"12345" 的子集）；空 = 全拍</summary>
        public static string Only = "";
        static bool Do(char c) => string.IsNullOrEmpty(Only) || Only.IndexOf(c) >= 0;
        public static string All(string only = "")
        {
            Only = only;
            if (string.IsNullOrEmpty(only) && Directory.Exists(Dir)) foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            RoomScan.I.StartCoroutine(Run()); return "promo started " + only;
        }

        static Vector3 F => G.Forward;
        static Vector3 R => Vector3.Cross(Vector3.up, G.Forward);
        static Vector3 Well => new(G.wellCenter.x, G.tableTop, G.wellCenter.z);
        static IEnumerator Wait(float s) { float t = 0; while (t < s) { t += Time.unscaledDeltaTime; yield return null; } }
        static IEnumerator WaitDriver(float max) { float t = 0; while (t < max) { var d = Object.FindAnyObjectByType<TestDriver>(); if (!d || d.done) yield break; t += Time.unscaledDeltaTime; yield return null; } }

        static IEnumerator Run()
        {
            var g = G; var flow = Object.FindAnyObjectByType<GameFlow>();
            var head = g.head.transform.position;
            foreach (var k in new[] { "freeze", "limit", "order", "wind", "spells", "mat_Ice", "mat_Glue", "mat_Balloon", "mat_Iron", "mat_Spring", "mat_Gold" }) PlayerPrefs.SetInt("sw_intro_" + k, 1);
            Log("开始，房间：" + g.RoomNote);
            // ① 封面：巨神托着柱头顶破天花板，标题残碑和台阶在前面
            if (Do('1'))
            {
                flow.DebugPage("Title"); yield return Wait(5f);
                // 退后 0.4 m、视线抬高约 9°：破洞（天花板）、巨神、残碑、台阶都在画面里
                // 巨神在井口前 1.05 m、从桌面下 25 cm 一直顶到天花板：站位前挪 0.15 m、对准巨神胸口（桌面上 0.75 m），竖直视野 76° 正好罩住破洞到台阶
                var cp = head - F * 0.22f + Vector3.down * 0.10f; var cl = Well + F * 1.05f + Vector3.up * 0.80f;
                Pair("s1_cover", cp, cl, 84f); Room("s1_cover", cp, cl, 84f); Log("① 封面");
            }
            // ② 叠塔中：第 5 关（琥珀），机器人先叠 5 块，再捏起下一块悬在井口上方（金色落点）
            if (Do('2') || Do('3')) {
            flow.DebugStart(4); yield return Wait(4.5f);
            g.seed = 3; TestDriver.Launch(4, 5, null, false); yield return WaitDriver(90f); yield return Wait(1.5f);
            SimHands.scripted = true;
            var sp = g.spawner; float w0 = 0; while ((!sp.current || sp.current.state != PieceState.Waiting) && w0 < 8f) { w0 += Time.unscaledDeltaTime; yield return null; }
            if (sp.current)
            {
                var p = sp.current; var rot = g.tower.Frame;
                SimHands.Pose(1, p.Center, rot, false); yield return null; yield return null;
                SimHands.Pose(1, p.Center, rot, true); yield return null; yield return null;
                var to = new Vector3(Well.x, g.tower.TopY + 0.11f, Well.z) + F * 0.01f;
                for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.9f) { SimHands.Pose(1, Vector3.Lerp(p.Center, to, Mathf.SmoothStep(0, 1, t)), rot, true); yield return null; }
                SimHands.Pose(1, to, rot, true); yield return Wait(0.6f);
                Log($"② 手里{(g.grabber.Held(1) == p ? "捏着" : "没捏着")} {p.def.zh}，塔高 {g.tower.Height * 100:0}cm");
            }
            // 靠近井口、视野收窄：塔、悬着的石块、金色落点、火盆、云口都在
            var pp = head + R * 0.14f + Vector3.down * 0.12f; var pl = Well + Vector3.up * 0.13f - R * 0.10f;
            if (Do('2')) { Pair("s2_play", pp, pl, 48f); Room("s2_play", pp, pl, 48f); Log("② 叠塔中"); }
            SimHands.Pose(1, head + F * 0.3f, g.tower.Frame, false); yield return null; SimHands.Hide(1);
            // ③ 破顶瞬间：抬头看天花板（爆发后每 0.4 秒一对，事后挑）
            g.DebugWin();
            // 视线低一点：柱头顶破天花板、碎石落下、巨柱从桌上升起都在画面里；判胜后 3～8 秒每 0.6 秒一对
            var up = head + (F * 0.8f + Vector3.up * 0.9f).normalized * 3f;
            if (Do('3'))
            {
                Room("s3_burst", head, up, 84f);
                yield return Wait(3.0f);
                for (int i = 0; i < 9; i++) { Pair($"s3_burst_{i}", head, up, 84f); yield return Wait(0.6f); }
                Log("③ 破顶");
            }
            yield return Wait(4f);
            }
            // ④ 结局天冠：第 12 关，机器人叠 4 块后判胜 → 结局，金太阳到齐时抬头拍
            if (Do('4')) {
            int cleared = PlayerPrefs.GetInt("sw_cleared", 0), seal = PlayerPrefs.GetInt("sw_seal_broken", 0);
            flow.DebugStart(11); yield return Wait(4.5f);
            g.seed = 2; TestDriver.Launch(11, 4, null, false); yield return WaitDriver(90f); yield return Wait(1f);
            if (g.state is GameState.Playing or GameState.Holding) g.DebugWin();
            var crownUp = head + (F * 0.45f + Vector3.up).normalized * 3f;
            Room("s4_crown", head, crownUp, 84f);
            yield return Wait(20.5f);
            for (int i = 0; i < 6; i++) { Pair($"s4_crown_{i}", head, crownUp, 84f); yield return Wait(0.5f); }
            Log("④ 天冠");
            yield return Wait(14f);
            PlayerPrefs.SetInt("sw_cleared", cleared); PlayerPrefs.SetInt("sw_seal_broken", seal); PlayerPrefs.Save();
            }
            // ⑤ 无尽：叠几块后升层，名牌升起时拍（看得到塔、名牌、新石料）
            if (Do('5')) {
            flow.DebugEndless(); yield return Wait(7f);   // 等封面巨神完全沉下去、页面收起
            g.seed = 7; TestDriver.Launch(-1, 3, null, false); yield return WaitDriver(90f); yield return Wait(1f);
            if (g.state != GameState.Playing) { Log("⑤ 无尽：机器人把塔弄倒了（" + g.state + "），不用机器人重开"); flow.DebugEndless(); yield return Wait(5f); }
            g.DebugNextTier(); yield return Wait(1.0f);
            // 靠近一点：名牌（第 N 层 / 新石料）在上、塔和云口里的新石料在下
            // 名牌在井口后方桌面上 0.685 m（P(0, 0.685, 0.27)）：从站位往前看、对准名牌和塔之间，视野罩住名牌、塔、云口
            var ep = head - F * 0.12f; var el = Well + Vector3.up * 0.40f + F * 0.22f - R * 0.08f;
            Pair("s5_endless", ep, el, 62f); Room("s5_endless", ep, el, 62f);
            yield return Wait(0.6f); Pair("s5_endless_b", ep, el, 62f);
            Log("⑤ 无尽，状态 " + g.state);
            }
            SimHands.scripted = false;
            Log("全部完成");
        }
    }
}
