// 提示碑排版（11-27 用户：右边全空着、字和图示挤在一起 → 重排）。第 1 关教学碑和新东西提示碑共用。
//   碑：横向空白碑 ui_hint（320 × 180 mm，显示 0.95 倍），四周留 20 mm；
//   左栏 20～116 mm：图示 / 小模型 / 符文在栏里居中；116～132 mm 留白；132 mm 处一道细刻线分栏（像碑文的界栏）；
//   右栏 148～300 mm：标题 + 说明左对齐，整块在碑面上下居中（Fit：按实际行数算高度）。
//   11-27 再改（用户第二次看：右边还是空）：Fit 再量文字实际宽度，把“图示 + 界栏 + 文字”当一组在碑面上左右居中（两边留白相等）；
//   正文 12.2 → 13.4 mm（离眼约 0.75 m，约 1°）。
using TMPro;
using UnityEngine;

namespace Skywright
{
    public static class HintLayout
    {
        public const float S = 0.95f;
        const float W = 0.32f, IconCx = 0.068f, DivX = 0.132f, TextX0 = 0.148f, TextW = 0.152f, TitleSize = 0.022f, BodySize = 0.0134f, Gap = 0.011f, IconHalf = 0.046f;
        /// <summary>图示的墨色 = 刻字同色。11-27 查出：SW_Glow / SW_Rune 的颜色属性标了 [HDR]，脚本 SetColor 不做 gamma→线性换算，
        ///   原来传 Ink 进去被当成线性值，显示成浅金（染纯红对照确认）→ 这里先换成线性值，看到的就和刻字一模一样</summary>
        public static Color IconInk => new Color(UIKit.Ink.linear.r, UIKit.Ink.linear.g, UIKit.Ink.linear.b, 1f);
        class Shift : MonoBehaviour { public Vector3 applied; }
        static Material lineMat;

        public static CoverStone Build(Transform parent, string name, Vector3 pos, Quaternion rot, out LocText title, out LocText body, out Vector3 iconCenter)
        {
            title = body = null; iconCenter = default;
            var st = StoneUI.Stone(parent, name, "ui_hint", pos, rot, S);
            if (!st) return null;
            float H = FaceH(st);
            title = UIKit.Carved(st.transform, "", StoneUI.OnFace(st, W, TextX0 + TextW / 2, H * 0.7f, 0.0006f), TitleSize, TextW, TextAlignmentOptions.TopLeft);
            body = UIKit.Carved(st.transform, "", StoneUI.OnFace(st, W, TextX0 + TextW / 2, H * 0.4f, 0.0006f), BodySize, TextW, TextAlignmentOptions.TopLeft);
            body.tmp.lineSpacing = 16f;
            foreach (var lt in new[] { title, body }) { lt.color = UIKit.Ink; lt.Apply(); }
            iconCenter = StoneUI.OnFace(st, W, IconCx, H / 2f, 0.0007f);
            // 界栏：一道 1.2 mm 宽的深铜细线，上下各留 30 mm
            if (!lineMat)
            {
                lineMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SW_HintRule" };
                lineMat.SetColor("_BaseColor", new Color(0.40f, 0.27f, 0.12f)); lineMat.SetFloat("_Metallic", 0.6f); lineMat.SetFloat("_Smoothness", 0.45f);
            }
            UIKit.Box(st.transform, "Rule", StoneUI.OnFace(st, W, DivX, H / 2f, 0.0003f), new Vector3(0.0012f, H - 0.06f, 0.0006f), lineMat);
            return st;
        }

        static float FaceH(CoverStone st) => st.mesh.bounds.size.y;

        /// <summary>文字换了以后：按实际行数把“标题 + 说明”整块在碑面上下居中</summary>
        public static void Fit(CoverStone st, LocText title, LocText body)
        {
            if (!st || title == null || body == null) return;
            // 先撤掉上一次的左右平移（教学碑每步换字都会再 Fit 一次）
            var sh = st.GetComponent<Shift>() ?? st.gameObject.AddComponent<Shift>();
            foreach (Transform c in st.transform) if (c != st.body) c.localPosition -= sh.applied;
            sh.applied = Vector3.zero;
            // 正文行数多（例：雪花符文 5 行）放不下时缩小字号：碑面上下各留 18 mm，每次缩 8%，最多缩到约 0.66 倍
            float H = FaceH(st), th = 0, bh = 0;
            body.size = BodySize; body.Apply();
            for (int k = 0; k < 6; k++)
            {
                title.tmp.ForceMeshUpdate(); body.tmp.ForceMeshUpdate();
                th = Mathf.Max(TitleSize, title.tmp.preferredHeight); bh = Mathf.Max(body.size, body.tmp.preferredHeight);
                if (th + Gap + bh <= H - 0.036f) break;
                body.size *= 0.92f; body.Apply();
            }
            float total = th + Gap + bh, top = Mathf.Min(H - 0.018f, H / 2f + total / 2f);
            // TopLeft：文字从框的上沿开始排；框高 = 字号 × 3、以位置为中心 → 位置 = 上沿 − 框高 / 2
            SetTop(st, title, top, TitleSize);
            SetTop(st, body, top - th - Gap, BodySize);   // 框高是创建时按原字号定的（缩字号不改框）
            // 左右：量文字实际宽度 → 整组居中
            title.tmp.ForceMeshUpdate(); body.tmp.ForceMeshUpdate();
            float blockW = Mathf.Clamp(Mathf.Max(Width(st, title), Width(st, body)), 0.05f, TextW);
            float left = IconCx - IconHalf, right = TextX0 + blockW;
            float shift = Mathf.Max(0f, (W - (right - left)) / 2f - left);
            var d = StoneUI.OnFace(st, W, shift, 0, 0) - StoneUI.OnFace(st, W, 0, 0, 0);
            foreach (Transform c in st.transform) if (c != st.body) c.localPosition += d;
            sh.applied = d;
        }
        /// <summary>一段刻字实际排出来的宽度（碑的本地坐标，米）</summary>
        static float Width(CoverStone st, LocText t)
        {
            var b = t.tmp.textBounds; if (b.size.x <= 0) return 0;
            var a = st.transform.InverseTransformPoint(t.tmp.transform.TransformPoint(b.min));
            var z = st.transform.InverseTransformPoint(t.tmp.transform.TransformPoint(b.max));
            return Mathf.Abs(z.x - a.x);
        }
        static void SetTop(CoverStone st, LocText t, float topUp, float size)
        {
            var p = StoneUI.OnFace(st, W, TextX0 + TextW / 2, topUp - size * 1.5f, 0.0006f);
            t.transform.localPosition = p;
        }
    }
}
