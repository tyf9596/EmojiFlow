using System.Collections.Generic;
using UnityEngine;

namespace EmojiFlow.Game
{
    /// <summary>把 emoji 字形映射到 Resources/Emoji 下的 sprite。
    /// 码点算法与下载脚本一致：合并代理对、丢弃 FE0F/ZWJ、大写十六进制用 '-' 连接。
    /// 例：🐶 → "1F436"。结果缓存。</summary>
    public static class EmojiSprites
    {
        const string ResPrefix = "Emoji/";
        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string glyph)
        {
            if (string.IsNullOrEmpty(glyph)) return null;
            if (_cache.TryGetValue(glyph, out var cached)) return cached;

            string code = CodeOf(glyph);
            var sprite = Resources.Load<Sprite>(ResPrefix + code);
            if (sprite == null)
                Debug.LogWarning($"[EmojiFlow] 缺少 emoji sprite: {glyph} ({code})");
            _cache[glyph] = sprite;
            return sprite;
        }

        /// <summary>直接用 OpenMoji 码点（如 "2699"、"1F4A1"）加载 UI 图标 sprite，避免在源码里嵌 emoji 字面量。</summary>
        public static Sprite GetByCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            if (_cache.TryGetValue(code, out var cached)) return cached;
            var sprite = Resources.Load<Sprite>(ResPrefix + code);
            if (sprite == null) Debug.LogWarning($"[EmojiFlow] 缺少 UI emoji sprite: {code}");
            _cache[code] = sprite;
            return sprite;
        }

        public static string CodeOf(string glyph)
        {
            var parts = new List<string>();
            for (int i = 0; i < glyph.Length;)
            {
                int cp = char.ConvertToUtf32(glyph, i);
                i += char.IsSurrogatePair(glyph, i) ? 2 : 1;
                if (cp == 0xFE0F || cp == 0x200D) continue; // 变体选择符 / 零宽连接符
                parts.Add(cp.ToString("X"));
            }
            return string.Join("-", parts);
        }
    }
}
