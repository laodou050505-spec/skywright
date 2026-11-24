// 导入音频（规范第 9 条）：音乐 = 流式 + Vorbis；音效 = ADPCM + 单声道。生成 Resources/AudioBank.asset（按文件名查）。
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Skywright;

namespace Skywright.EditorTools
{
    public static class AudioImport
    {
        [MenuItem("Skywright/Import Audio")]
        public static string ImportAll()
        {
            AssetDatabase.Refresh();
            var clips = new List<AudioClip>();
            foreach (var (dir, music) in new[] { ("Assets/_Skywright/Audio/SFX", false), ("Assets/_Skywright/Audio/Music", true) })
                foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { dir }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var ai = (UnityEditor.AudioImporter)AssetImporter.GetAtPath(path);
                    var s = ai.defaultSampleSettings;
                    if (music) { s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.6f; ai.forceToMono = false; }
                    else { s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.ADPCM; ai.forceToMono = true; }
                    ai.defaultSampleSettings = s; ai.loadInBackground = music;
                    ai.SaveAndReimport();
                    clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
                }
            const string ap = "Assets/_Skywright/Resources/AudioBank.asset";
            var bank = AssetDatabase.LoadAssetAtPath<AudioBank>(ap);
            if (!bank) { bank = ScriptableObject.CreateInstance<AudioBank>(); AssetDatabase.CreateAsset(bank, ap); }
            bank.clips = clips.ToArray(); EditorUtility.SetDirty(bank); AssetDatabase.SaveAssets();
            return $"音频 {clips.Count} 个";
        }
    }
}
