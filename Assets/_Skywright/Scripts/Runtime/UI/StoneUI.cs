// 界面石件拼装（11-26 用户：设置 / 结算 / 离开太丑、没有设计 → 全部换成封面同一套语言）：
//   刻字残碑 / 台阶 / 碎石 / 小石子都是 Blender 里刻出真 V 形槽的卡拉拉大理石（CoverArt.ui，cover_ui_*），
//   金箔槽悬停时暖光亮起；会变的字（数值、关卡名、分数）用 TMP + 刻字材质（UIKit.Carve）。
//   石件模型：原点在立面底边中点，立面朝 +z（摆放时转成朝玩家）；石件的 +x 在玩家看来是左边（阅读方向向右 = 本地 −x）。
using UnityEngine;

namespace Skywright
{
    public static class StoneUI
    {
        /// <summary>摆一块石件（正面朝玩家，可再偏转 yaw / 后仰 pitch）</summary>
        public static CoverStone Stone(Transform parent, string name, string key, Vector3 pos, Quaternion faceRot, float scale = 1f)
        {
            var art = CoverArt.I; if (!art) return null;
            var (zh, en) = art.Ui(key); if (zh == null) { Debug.LogWarning("[SW] 缺界面石件 " + key); return null; }
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.SetPositionAndRotation(pos, faceRot); t.localScale = Vector3.one * scale;
            var st = CoverStone.Make(t, zh, en); st.faceInset = IsStep(key) ? 0.0032f : 0f;
            return st;
        }

        /// <summary>台阶类石件（顶上有一圈踏步边，立面比包围盒前沿缩进 3.2 mm）</summary>
        public static bool IsStep(string key) => key.StartsWith("ui_row_") || key.StartsWith("ui_tier") || key is "ui_ready" or "ui_resume" or "ui_retry" or "ui_leave" or "ui_next" or "ui_endless2" or "ui_back_step";

        /// <summary>能按的石件（台阶 / 碎石 / 小石子）：判定区 = 立面</summary>
        public static CoverStone Button(Transform parent, string name, string key, Vector3 pos, Quaternion faceRot, System.Action onPress, float scale = 1f)
        {
            var st = Stone(parent, name, key, pos, faceRot, scale); if (!st) return null;
            var b = st.mesh.bounds;
            st.tablet = Tablet.Custom(CoverStage.Hit(st), new Vector2(b.size.x * scale, b.size.y * scale), onPress);
            return st;
        }

        /// <summary>立面上的点（本地坐标）：reading = 从阅读方向左端量起的距离（米），up = 离底边的高度，out = 离立面往外</summary>
        public static Vector3 OnFace(CoverStone st, float width, float reading, float up, float outward = 0f)
        {
            var b = st.mesh.bounds;
            float faceZ = st.FaceZ;
            return new Vector3(width / 2f - reading, b.min.y + up, faceZ + outward);
        }

        /// <summary>把一个小石子贴到大石件立面上（小石子背面贴着立面）</summary>
        public static CoverStone Inlay(CoverStone host, string name, string key, Vector3 localCenter, System.Action onPress, float scale = 1f)
        {
            var art = CoverArt.I; if (!art || !host) return null;
            var (zh, en) = art.Ui(key); if (zh == null) return null;
            var t = new GameObject(name).transform; t.SetParent(host.transform, false); t.localScale = Vector3.one * scale;
            var st = CoverStone.Make(t, zh, en);
            var b = st.mesh.bounds;
            t.localPosition = localCenter - new Vector3(b.center.x, b.center.y, b.min.z) * scale;
            if (onPress != null) st.tablet = Tablet.Custom(CoverStage.Hit(st), new Vector2(b.size.x * scale * host.transform.lossyScale.x, b.size.y * scale * host.transform.lossyScale.x), onPress);
            return st;
        }

        static Material slotMat, barMat;
        /// <summary>立面上一排金刻度（音量 0～10）：凹槽是深色石缝，点亮的嵌一条金箔</summary>
        public static NotchMeter Meter(CoverStone host, Vector3 localCenter, float length, int count = 10)
        {
            if (!slotMat) { slotMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_NotchSlot" }; slotMat.SetColor("_BaseColor", new Color(0.30f, 0.27f, 0.23f)); slotMat.SetFloat("_Smoothness", 0.15f); }
            if (!barMat)
            {
                var g = CoverArt.I ? CoverArt.I.gold : null;
                barMat = g ? new Material(g) { name = "SW_NotchGold" } : new Material(UIKit.Gold);
                barMat.EnableKeyword("_EMISSION"); barMat.SetColor("_EmissionColor", new Color(0.55f, 0.34f, 0.12f));
                barMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            var root = new GameObject("Meter").transform; root.SetParent(host.transform, false); root.localPosition = localCenter;
            var m = root.gameObject.AddComponent<NotchMeter>(); m.bars = new GameObject[count];
            float step = length / (count - 1);
            for (int i = 0; i < count; i++)
            {
                // 阅读方向从左到右 = 本地 −x；越往右刻度越高（像竖琴弦由短到长）
                float x = length / 2f - i * step, h = Mathf.Lerp(0.014f, 0.026f, i / (count - 1f));
                UIKit.Box(root, "slot" + i, new Vector3(x, 0, 0.0004f), new Vector3(0.0052f, h + 0.003f, 0.0008f), slotMat);
                m.bars[i] = UIKit.Box(root, "bar" + i, new Vector3(x, 0, 0.0011f), new Vector3(0.0034f, h, 0.0012f), barMat);
            }
            return m;
        }
    }

    public class NotchMeter : MonoBehaviour
    {
        public GameObject[] bars;
        public void Set(int n) { for (int i = 0; i < bars.Length; i++) if (bars[i]) bars[i].SetActive(i < n); }
    }
}
