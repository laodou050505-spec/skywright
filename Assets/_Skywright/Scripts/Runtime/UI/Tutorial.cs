// 第 1 关边玩边学（11-26 用户：开始游戏时要有较完整的玩中学玩法介绍）。
//   每一步都等玩家真的做到才往下走（教学不卡人：可选的步骤超时自动跳过），提示刻在井口左前方桌上的一块小碑上：
//   ① 捏住石块 → ② 转动（旁边金色虚影慢慢演示：拧门把手 = 侧翻、拧旋钮 = 转向，90° 一档）→ ③ 拿到井口正上方（出现落点）
//   → ④ 张开手指放下（井口外松手会悬停）→ ⑤ 目标：叠到标尺高度、稳住 3 秒顶破天花板 → ⑥ 累了捏“暂停”石。
//   换步：碑上的字先淡出再淡入；碑出现 / 收起都是从桌面升起 / 沉下（凡事有过程，不闪不跳）。
using System.Collections;
using UnityEngine;

namespace Skywright
{
    public class Tutorial : MonoBehaviour
    {
        SkyGame game; GameFlow flow;
        CoverStone stone; LocText title, body;
        Transform ghost; Material ghostMat;
        int step = -1; float stepT, ghostT;
        bool grabbed, dropped, snapped;
        Piece held;
        public bool Running => step >= 0 && step < 99;

        public static Tutorial Begin(SkyGame g, GameFlow f, Transform parent, Vector3 pos, Quaternion rot, float delay = 0f)
        {
            var t = new GameObject("Tutorial").AddComponent<Tutorial>(); t.transform.SetParent(parent, false);
            t.game = g; t.flow = f;
            t.stone = StoneUI.Stone(t.transform, "HintStele", "ui_tablet", pos, rot, 0.66f);
            if (t.stone)
            {
                t.title = UIKit.Carved(t.stone.transform, "", StoneUI.OnFace(t.stone, 0.23f, 0.115f, 0.150f, 0.0006f), 0.019f, 0.19f);
                t.body = UIKit.Carved(t.stone.transform, "", StoneUI.OnFace(t.stone, 0.23f, 0.115f, 0.080f, 0.0006f), 0.0125f, 0.19f);
                t.body.tmp.lineSpacing = 18f;
            }
            g.grabber.onGrabbed += t.OnGrab; g.grabber.onDropped += t.OnDrop; g.grabber.onSnapClick += t.OnSnap;
            t.StartCoroutine(t.Rise(true, delay));
            t.Go(0);
            return t;
        }

        void OnDestroy()
        {
            if (!game || !game.grabber) return;
            game.grabber.onGrabbed -= OnGrab; game.grabber.onDropped -= OnDrop; game.grabber.onSnapClick -= OnSnap;
        }
        void OnGrab(Piece p) { grabbed = true; held = p; }
        void OnDrop(Piece p) { dropped = true; held = null; }
        void OnSnap(Piece p) { snapped = true; }

        static readonly (string t, string b)[] Steps =
        {
            ("捏住石块", "伸手到云口，用拇指和食指\n捏住刚落下的石块"),
            ("转动石块", "像拧门把手那样转手腕：侧翻\n像拧旋钮那样水平转：转向\n每次 90°，转过一半就会吸过去"),
            ("对准井口", "把石块拿到井口正上方\n塔顶会出现金色的落点"),
            ("放下", "张开手指，石块落到落点上\n在井口外松手，石块会停在半空，\n可以换个手势再捏"),
            ("目标", "一块块叠高，直到罗马柱标尺长到顶\n塔稳住 3 秒，就会顶破天花板"),
            ("累了就歇一歇", "伸出食指，戳一下右前方的“暂停”石，\n时间会停下来，塔也不会倒"),
        };

        void Go(int s)
        {
            step = s; stepT = 0; snapped = false;
            if (flow) flow.HighlightPause(s == 5);   // 讲到暂停：暂停石金字常亮，玩家顺着找到它
            Debug.Log($"[SW] 教学第 {s + 1} 步");
            if (s >= Steps.Length) { StartCoroutine(Finish()); return; }
            StartCoroutine(Swap(Steps[s].t, Steps[s].b));
            ShowGhost(s == 1);
        }

        IEnumerator Swap(string t, string b)
        {
            if (!title) yield break;
            for (float k = 1; k > 0; k -= Time.deltaTime / 0.25f) { title.tmp.alpha = body.tmp.alpha = Mathf.Min(title.tmp.alpha, k); yield return null; }
            title.Set(t); body.Set(b);
            title.tmp.alpha = body.tmp.alpha = 0;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.4f) { title.tmp.alpha = body.tmp.alpha = k; yield return null; }
            title.tmp.alpha = body.tmp.alpha = 1;
        }

        IEnumerator Rise(bool up, float delay = 0f)
        {
            if (!stone) yield break;
            var t = stone.transform; var end = t.localPosition; float h = 0.14f;
            if (up) t.localPosition = end + Vector3.down * h;
            if (up && delay > 0) { stone.gameObject.SetActive(false); yield return new WaitForSeconds(delay); stone.gameObject.SetActive(true); }   // 重来时等旧碑沉完（不重叠）
            var from = t.localPosition; var to = up ? end : end + Vector3.down * h;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.7f) { float e = k * k * (3 - 2 * k); t.localPosition = Vector3.Lerp(from, to, e); yield return null; }
            t.localPosition = to;
        }

        IEnumerator Finish()
        {
            step = 99; ShowGhost(false); if (flow) flow.HighlightPause(false);
            yield return Rise(false);
            Destroy(gameObject);
        }

        public void Stop() { if (step != 99) StartCoroutine(Finish()); }

        void Update()
        {
            if (!game || step < 0 || step >= 99) return;
            if (game.state is not (GameState.Playing or GameState.Holding)) { Stop(); return; }
            stepT += Time.deltaTime;
            switch (step)
            {
                case 0: if (grabbed) Go(1); break;
                case 1:
                    // 转过一档就算学会；12 秒没转（或已经松手）也往下走，不卡人
                    if (snapped || stepT > 12f || (!held && stepT > 1f)) Go(held ? 2 : 3);
                    break;
                case 2: if (game.grabber.Aiming && stepT > 0.6f) Go(3); else if (dropped) Go(4); break;
                case 3: if (dropped) Go(4); break;
                case 4: if (stepT > 9f) Go(5); break;
                case 5: if (stepT > 7f) Go(6); break;
            }
            UpdateGhost();
        }

        // ── 转动演示：手里石块旁边一个金色半透明虚影，慢慢侧翻 90°、停一下、复位，再水平转 90°（不闪不跳）──
        void ShowGhost(bool on)
        {
            if (!on) { if (ghost) Destroy(ghost.gameObject); ghost = null; return; }
            ghostT = 0;
        }

        void UpdateGhost()
        {
            if (step != 1 || !held || !held.view) { if (ghost) ghost.gameObject.SetActive(false); return; }
            if (!ghost)
            {
                ghost = new GameObject("RotateDemo").transform; ghost.SetParent(transform, false);
                var mf = ghost.gameObject.AddComponent<MeshFilter>(); mf.sharedMesh = held.view.GetComponent<MeshFilter>().sharedMesh;
                var mr = ghost.gameObject.AddComponent<MeshRenderer>();
                var pa = PropArt.I;
                ghostMat = pa ? pa.Glow(Texture2D.whiteTexture, new Color(0.95f, 0.78f, 0.45f, 0.28f), 0.4f) : new Material(held.view.sharedMaterial);
                mr.sharedMaterial = ghostMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ghost.gameObject.SetActive(true);
            ghostT += Time.deltaTime;
            // 周期 7 秒：0～1.6 侧翻到 90°，1.6～2.6 停，2.6～3.3 淡回原样；3.5～5.1 水平转 90°，5.1～6.1 停，6.1～6.8 淡回
            float c = ghostT % 7f;
            var cam = game.head ? game.head.transform : null;
            var fwd = cam ? cam.forward : Vector3.forward; fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            var fr = game.tower.Frame; var fx = fr * Vector3.right; var fz = fr * Vector3.forward;
            var axisH = Mathf.Abs(Vector3.Dot(fwd, fx)) > Mathf.Abs(Vector3.Dot(fwd, fz)) ? fx * Mathf.Sign(Vector3.Dot(fwd, fx)) : fz * Mathf.Sign(Vector3.Dot(fwd, fz));
            float S(float a, float b) { float k = Mathf.Clamp01((c - a) / (b - a)); return k * k * (3 - 2 * k); }
            float roll = 90f * (S(0f, 1.6f) - S(2.6f, 3.3f)), yaw = 90f * (S(3.5f, 5.1f) - S(6.1f, 6.8f));
            var R = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(roll, axisH);
            // 放在手里石块的右侧 14 cm（玩家视角），绕自己的中心转
            var right = cam ? cam.right : Vector3.right; right.y = 0; right.Normalize();
            var vt = held.view.transform; var center = held.Center + right * 0.14f;
            var off = vt.position - held.Center;
            ghost.SetPositionAndRotation(center + R * off, R * vt.rotation);
            ghost.localScale = vt.lossyScale;
            float a = 0.28f * Mathf.Clamp01(ghostT / 0.6f);
            if (ghostMat && ghostMat.HasProperty("_Color")) { var col = ghostMat.GetColor("_Color"); col.a = a; ghostMat.SetColor("_Color", col); }
        }
    }
}
