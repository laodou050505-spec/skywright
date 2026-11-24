// 音频表（Resources/AudioBank.asset，菜单 Skywright/Import Audio 生成）。ScriptableObject 必须单独一个同名文件，打包后才能加载。
using System.Collections.Generic;
using UnityEngine;

namespace Skywright
{
    public class AudioBank : ScriptableObject
    {
        public AudioClip[] clips = new AudioClip[0];
        static AudioBank cached; static bool tried;
        public static AudioBank I { get { if (!cached && !tried) { tried = true; cached = Resources.Load<AudioBank>("AudioBank"); } return cached; } }
        Dictionary<string, AudioClip> map;
        public AudioClip Get(string n)
        {
            if (map == null) { map = new(); foreach (var c in clips) if (c) map[c.name] = c; }
            return map.TryGetValue(n, out var x) ? x : null;
        }
    }

}
