// 音效 / 音乐播放（规范第 9 条：设置页有音乐、音效两个音量）。
// 音频表 Resources/AudioBank.asset 由菜单 Skywright/Import Audio 生成（按文件名对应）；缺哪个就静默跳过，不报错。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public static class Sfx
    {
        public static float SfxVolume { get => PlayerPrefs.GetFloat("sw_sfx", 1f); set => PlayerPrefs.SetFloat("sw_sfx", value); }
        public static float MusicVolume { get => PlayerPrefs.GetFloat("sw_music", 0.7f); set => PlayerPrefs.SetFloat("sw_music", value); }   // 音量由 MusicFader 每帧跟随
        /// <summary>暂停时压低 BGM（1 = 正常）</summary>
        public static float Duck { get; set; } = 1f;
        static MusicFader fader;
        static readonly List<AudioSource> pool = new();
        static readonly Dictionary<string, float> lastPlay = new();
#if UNITY_EDITOR
        /// <summary>编辑器自检用：每个音效实际播放了几次</summary>
        public static readonly Dictionary<string, int> Played = new();
#endif

        /// <summary>在某处播放一次（3D，近处更响）；同名音效 50 ms 内不重复触发（一堆块同时落地时不炸耳）</summary>
        public static AudioSource Play(string name, Vector3 pos, float vol = 1f, float pitch = 1f)
        {
            var bank = AudioBank.I; if (!bank) return null;
            var c = bank.Get(name); if (!c) return null;
            if (lastPlay.TryGetValue(name, out var t) && Time.unscaledTime - t < 0.05f) return null;
            lastPlay[name] = Time.unscaledTime;
#if UNITY_EDITOR
            Played[name] = Played.TryGetValue(name, out var pc) ? pc + 1 : 1;
#endif
            var s = Source(); s.transform.position = pos; s.clip = c; s.volume = vol * SfxVolume; s.pitch = pitch; s.loop = false;
            s.spatialBlend = 0.75f; s.Play();
            return s;
        }
        public static AudioSource Play2D(string name, float vol = 1f)
        {
            var s = Play(name, Camera.main ? Camera.main.transform.position : Vector3.zero, vol); if (s) s.spatialBlend = 0f; return s;
        }
        /// <summary>循环音（风声等）：返回的 AudioSource 由调用方负责 Stop</summary>
        public static AudioSource Loop(string name, Vector3 pos, float vol = 1f)
        {
            var bank = AudioBank.I; if (!bank) return null;
            var c = bank.Get(name); if (!c) return null;
            var g = new GameObject("SW_Loop_" + name); Object.DontDestroyOnLoad(g);
            var s = g.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.volume = vol * SfxVolume; s.spatialBlend = 0.5f; s.transform.position = pos; s.Play();
            return s;
        }
        /// <summary>切 BGM：新曲从头淡入、旧曲淡出（1.5 秒交叉淡化，不硬切）；同一首正在放就只改增益</summary>
        public static void Music(string name, float gain = 0.8f)
        {
            var bank = AudioBank.I; if (!bank) return;
            var c = bank.Get(name); if (!c) return;
            if (!fader) { var g = new GameObject("SW_Music"); Object.DontDestroyOnLoad(g); fader = g.AddComponent<MusicFader>(); }
            fader.Switch(c, gain);
        }
        static AudioSource Source()
        {
            foreach (var s in pool) if (s && !s.isPlaying) return s;
            var g = new GameObject("SW_Sfx"); Object.DontDestroyOnLoad(g);
            var a = g.AddComponent<AudioSource>(); a.playOnAwake = false; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 0.5f; a.maxDistance = 8f;
            pool.Add(a); return a;
        }

        public static string HitFor(Mat m) => m switch
        {
            Mat.Jade => "hit_jade", Mat.Brass => "hit_brass", Mat.Terra => "hit_terra", Mat.Ice => "hit_ice", Mat.Iron => "hit_iron",
            Mat.Gold => "hit_gold", Mat.Balloon => "balloon_soft", Mat.Spring => "spring_boing", Mat.Glue => "hit_terra",
            _ => "hit_stone_" + Random.Range(1, 4),
        };
    }
}
