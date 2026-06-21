using System.Collections.Generic;
using UnityEngine;
using EmojiFlow.Core;

namespace EmojiFlow.Game
{
    /// <summary>从 JSON（TextAsset）加载关卡集与 emoji 概念目录到 Core 数据。
    /// levels.json 是自包含的（每对带 emojiA/emojiB/colorHex），运行时只需它；
    /// concepts.json 可选，仅用于调试/统计。</summary>
    public class LevelRepository
    {
        public List<LevelData> Levels { get; private set; } = new List<LevelData>();
        public List<EmojiConcept> Concepts { get; private set; } = new List<EmojiConcept>();

        public int Count => Levels.Count;

        public LevelData Get(int index)
        {
            if (Levels.Count == 0) return null;
            return Levels[Mathf.Clamp(index, 0, Levels.Count - 1)];
        }

        public void Load(TextAsset levelsJson, TextAsset conceptsJson = null)
        {
            if (levelsJson == null)
            {
                Debug.LogError("[EmojiFlow] levelsJson 未赋值");
                return;
            }
            var set = JsonUtility.FromJson<LevelSet>(levelsJson.text);
            Levels = set != null && set.levels != null ? set.levels : new List<LevelData>();

            if (conceptsJson != null)
            {
                var cs = JsonUtility.FromJson<ConceptSet>(conceptsJson.text);
                Concepts = cs != null && cs.concepts != null ? cs.concepts : new List<EmojiConcept>();
            }
            Debug.Log($"[EmojiFlow] 已加载 {Levels.Count} 关，{Concepts.Count} 个概念");
        }
    }
}
