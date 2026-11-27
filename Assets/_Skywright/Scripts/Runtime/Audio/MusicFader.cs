// BGM 双声源交叉淡化（Sfx.Music 用）。MonoBehaviour 单独一个同名文件（AudioBank 曾因不同名导致资产脚本引用断掉、全程无声）
using UnityEngine;

namespace Skywright
{
    /// <summary>BGM 双声源交叉淡化。用不受暂停影响的真实时间（暂停时也要能淡）</summary>
    public class MusicFader : MonoBehaviour
    {
        AudioSource a, b; float gainA, gainB, k = 1f;   // k：0 → 1 从 b（旧）过渡到 a（新）
        float gainTarget;                                // 同一首改音量（例：结算时压低）→ 1 秒平滑过去
        const float FadeSec = 1.5f;
        AudioSource Make() { var s = gameObject.AddComponent<AudioSource>(); s.loop = true; s.spatialBlend = 0; s.playOnAwake = false; s.volume = 0; return s; }
        public void Switch(AudioClip c, float gain)
        {
            if (!a) { a = Make(); b = Make(); }
            if (a.clip == c && a.isPlaying) { gainTarget = gain; return; }
            (a, b) = (b, a); gainB = gainA * Mathf.Clamp01(k);   // 当前那首变成“旧”，从它此刻的音量开始淡出
            a.clip = c; a.time = 0; a.Play(); gainA = gainTarget = gain; k = 0f;
        }
        void Update()
        {
            if (!a) return;
            k = Mathf.Min(1f, k + Time.unscaledDeltaTime / FadeSec);
            gainA = Mathf.MoveTowards(gainA, gainTarget, Time.unscaledDeltaTime * 0.5f);
            float v = Sfx.MusicVolume, d = Mathf.MoveTowards(duck, Sfx.Duck, Time.unscaledDeltaTime / 0.6f);
            duck = d;
            float e = k * k * (3 - 2 * k);
            a.volume = v * gainA * e * d; b.volume = v * gainB * (1 - e) * d;
            if (k >= 1f && b.isPlaying) b.Stop();
        }
        float duck = 1f;
    }
}
