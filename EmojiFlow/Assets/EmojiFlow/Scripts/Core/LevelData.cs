using System;
using System.Collections.Generic;

namespace EmojiFlow.Core
{
    // ── 纯数据模型（POCO）。无 UnityEngine 依赖，方便单测；
    //    用 [Serializable] + 简单字段，让 Unity 的 JsonUtility 也能直接反序列化。
    //    坐标约定沿用原版：所有 LevelData 里的坐标是 [col, row]（列在前）。

    /// <summary>棋盘坐标，col=列(x)，row=行(y)。</summary>
    [Serializable]
    public class Coord
    {
        public int col;
        public int row;

        public Coord() { }
        public Coord(int col, int row) { this.col = col; this.row = row; }
    }

    /// <summary>一对端点的几何摆放 + 自包含的表现数据。
    /// 引擎逻辑只用到 pos1/pos2 和它在 LevelData.pairs 里的下标(=pairIndex)；
    /// emojiA/emojiB/colorHex 是表现层字段（渲染端点字形与连线色），Core 不读。
    /// 关内每对的 emoji 与连线色都唯一（转换时保证）。</summary>
    [Serializable]
    public class LevelPair
    {
        public int conceptId;   // 来源概念 id（可追溯）
        public string emojiA;    // 显示在 pos1
        public string emojiB;    // 显示在 pos2
        public string colorHex;  // 连线配色 "#RRGGBB"（关内唯一）
        public Coord pos1;       // [col,row]
        public Coord pos2;       // [col,row]
    }

    /// <summary>必经格：限定某个 pair（按 LevelData.pairs 下标）的路径经过。</summary>
    [Serializable]
    public class LevelRequired
    {
        public Coord pos;
        public int pairIndex;
    }

    /// <summary>障碍门格（反应机制）：关着时是墙；当 unlockedBy 这一对连通后永久打开，变普通可走格。
    /// 表现层用 obstacleEmoji 画关着的障碍、toolEmoji 在开门瞬间飞出。坐标 [col,row]。</summary>
    [Serializable]
    public class LevelGate
    {
        public Coord pos;
        public int unlockedBy;        // 由这一对（pairs 下标）连通后打开
        public string obstacleEmoji;  // 关着时显示的障碍字形（🪨/🔒/🔥/🧊/🌲…）
        public string toolEmoji;      // 打开时飞出的工具字形（🔨/🔑/💧…）
    }

    [Serializable]
    public class LevelData
    {
        public int level;
        public int cols;
        public int rows;
        public int maxMoves;
        public List<LevelPair> pairs = new List<LevelPair>();
        public List<Coord> walls = new List<Coord>();
        public List<LevelRequired> required = new List<LevelRequired>();
        public List<LevelGate> gates = new List<LevelGate>();   // 反应机制门格（普通关留空）
        public bool requireCoverage = true;   // false=只需连通即可过关（用于引导第 1 关「只教连接」）；JSON 省略=true
        public List<Coord> hint = new List<Coord>();   // 引导关：正确路线（手指+虚线动画提示），普通关留空
    }

    /// <summary>JsonUtility 不能直接反序列化顶层数组，用 wrapper 包一层。</summary>
    [Serializable]
    public class LevelSet
    {
        public List<LevelData> levels = new List<LevelData>();
    }

    /// <summary>一个 emoji 关联对「概念」（设计期目录的来源）：两个最有关系的不同 emoji。
    /// theme 把易混的概念归到同一主题（后期关卡放一起做干扰项）；tier 是难度档。
    /// 连线色不在这里——它是关内分配的，避免同关撞色。</summary>
    [Serializable]
    public class EmojiConcept
    {
        public int id;
        public string emojiA;
        public string emojiB;
        public string theme;    // 主题分组，如 "pets"
        public int tier;        // 难度档：1=最明确，越大越需推理/越易混
    }

    [Serializable]
    public class ConceptSet
    {
        public List<EmojiConcept> concepts = new List<EmojiConcept>();
    }
}
