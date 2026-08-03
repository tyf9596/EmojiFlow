using System.Collections.Generic;

namespace EmojiFlow.Core
{
    /// <summary>棋盘内坐标（行,列）。注意：与 LevelData 的 [col,row] 顺序相反，
    /// 加载时已转换。grid 内部统一用 (r, c)。</summary>
    public struct RC
    {
        public int r;
        public int c;
        public RC(int r, int c) { this.r = r; this.c = c; }
        public bool Equals(RC o) => r == o.r && c == o.c;
    }

    public class Cell
    {
        public bool HasEndpoint;          // 是否端点（原版 hasEye）
        public int EndpointPairIndex = -1; // 端点属于哪一对（原版 eyePairIndex）
        public int PathPairIndex = -1;     // 当前被哪一对的线覆盖（原版 pathColor/pathPairIndex 合一）
        public bool IsWall;
        public int RequiredPairIndex = -1; // 必经格限定的对（原版 requiredColor）

        public int GatePairIndex = -1;     // 障碍门格：由这一对连通后打开（-1=非门格）
        public bool GateOpen;              // 门是否已打开（latch：开过即常开）
        public bool ClosedGate => GatePairIndex >= 0 && !GateOpen;  // 关着的门 = 等价于墙

        public bool IsCovered => PathPairIndex >= 0 || HasEndpoint;
    }

    public class PathLine
    {
        public int PairIndex;
        public int ConceptId;             // 透传给表现层取 emoji/配色
        public List<RC> Nodes = new List<RC>();
    }

    /// <summary>核心棋盘逻辑。移植自原版 classicGrid.js，把「同色匹配」抽象为「同 pairIndex 匹配」。
    /// 纯逻辑、无 Unity 依赖。通关三铁律：所有对连通 + 全覆盖 + 必经格满足。</summary>
    public class EmojiFlowGrid
    {
        public int Cols { get; private set; }
        public int Rows { get; private set; }
        public Cell[,] Cells { get; private set; }
        public List<PathLine> Paths { get; private set; } = new List<PathLine>();
        public int EndpointsTotal { get; private set; }

        public EmojiFlowGrid() { }

        public EmojiFlowGrid(int cols, int rows) { Init(cols, rows); }

        void Init(int cols, int rows)
        {
            Cols = cols;
            Rows = rows;
            Cells = new Cell[rows, cols];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    Cells[r, c] = new Cell();
            EndpointsTotal = 0;
            Paths = new List<PathLine>();
        }

        public void LoadLevel(LevelData level)
        {
            Init(level.cols, level.rows);

            if (level.walls != null)
                foreach (var w in level.walls)
                    if (IsValid(w.row, w.col)) Cells[w.row, w.col].IsWall = true;

            if (level.required != null)
                foreach (var req in level.required)
                    if (req.pos != null && IsValid(req.pos.row, req.pos.col))
                        Cells[req.pos.row, req.pos.col].RequiredPairIndex = req.pairIndex;

            if (level.gates != null)
                foreach (var g in level.gates)
                    if (g.pos != null && IsValid(g.pos.row, g.pos.col))
                        Cells[g.pos.row, g.pos.col].GatePairIndex = g.unlockedBy;   // 关着，等价墙

            for (int i = 0; i < level.pairs.Count; i++)
            {
                var p = level.pairs[i];
                // 原版 addEye(pos1[1], pos1[0], ...)：[col,row] → (r=row, c=col)
                AddEndpoint(p.pos1.row, p.pos1.col, i);
                AddEndpoint(p.pos2.row, p.pos2.col, i);
                EndpointsTotal += 2;
                Paths.Add(new PathLine { PairIndex = i, ConceptId = p.conceptId });
            }
        }

        void AddEndpoint(int r, int c, int pairIndex)
        {
            if (!IsValid(r, c)) return;
            Cells[r, c].HasEndpoint = true;
            Cells[r, c].EndpointPairIndex = pairIndex;
        }

        public bool IsValid(int r, int c) => r >= 0 && r < Rows && c >= 0 && c < Cols;

        public bool IsWall(int r, int c) => IsValid(r, c) && Cells[r, c].IsWall;

        public Cell GetCell(int r, int c) => IsValid(r, c) ? Cells[r, c] : null;

        public void SetPath(int r, int c, int pairIndex)
        {
            if (!IsValid(r, c) || pairIndex < 0 || pairIndex >= Paths.Count) return;
            var cell = Cells[r, c];
            if (cell.IsWall || cell.ClosedGate) return;
            cell.PathPairIndex = pairIndex;
            var nodes = Paths[pairIndex].Nodes;
            if (!nodes.Exists(n => n.r == r && n.c == c))
                nodes.Add(new RC(r, c));
        }

        /// <summary>把某条线截断到 (targetR,targetC)，清掉其后的节点（回溯用）。</summary>
        public void TruncatePathTo(int pairIndex, int targetR, int targetC)
        {
            if (pairIndex < 0 || pairIndex >= Paths.Count) return;
            var nodes = Paths[pairIndex].Nodes;
            int targetIdx = nodes.FindIndex(n => n.r == targetR && n.c == targetC);
            if (targetIdx == -1) return;
            for (int i = nodes.Count - 1; i > targetIdx; i--)
            {
                var n = nodes[i];
                var cell = GetCell(n.r, n.c);
                if (cell != null) cell.PathPairIndex = -1;
            }
            nodes.RemoveRange(targetIdx + 1, nodes.Count - (targetIdx + 1));
        }

        /// <summary>把某条线截断到 (targetR,targetC) 之前——该格及其后的节点全部让出（Flow 式被新线切断）。
        /// 保留断口之前的残段；若断在第一节（端点）则整条清空。</summary>
        public void TruncatePathBefore(int pairIndex, int targetR, int targetC)
        {
            if (pairIndex < 0 || pairIndex >= Paths.Count) return;
            var nodes = Paths[pairIndex].Nodes;
            int idx = nodes.FindIndex(n => n.r == targetR && n.c == targetC);
            if (idx < 0) return;
            for (int i = nodes.Count - 1; i >= idx; i--)
            {
                var cell = GetCell(nodes[i].r, nodes[i].c);
                if (cell != null && cell.PathPairIndex == pairIndex) cell.PathPairIndex = -1;
            }
            nodes.RemoveRange(idx, nodes.Count - idx);
        }

        public void ClearPathByIndex(int pairIndex)
        {
            if (pairIndex < 0 || pairIndex >= Paths.Count) return;
            foreach (var n in Paths[pairIndex].Nodes)
            {
                var cell = GetCell(n.r, n.c);
                if (cell != null) cell.PathPairIndex = -1;
            }
            Paths[pairIndex].Nodes.Clear();
        }

        public int CountEmptyCells()
        {
            int count = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    var cell = Cells[r, c];
                    if (cell.IsWall || cell.ClosedGate) continue;   // 关着的门不计覆盖（开了才要填）
                    if (cell.PathPairIndex < 0 && !cell.HasEndpoint) count++;
                }
            return count;
        }

        /// <summary>刷新门状态：某门的开锁对一旦连通，门永久打开（latch）。每次棋盘变化后调用。</summary>
        public void RecomputeGates()
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    var cell = Cells[r, c];
                    if (cell.GatePairIndex >= 0 && !cell.GateOpen && IsPairConnected(cell.GatePairIndex))
                        cell.GateOpen = true;
                }
        }

        public bool AreAllPairsConnected()
        {
            int connected = 0;
            for (int i = 0; i < Paths.Count; i++)
            {
                var nodes = Paths[i].Nodes;
                if (nodes.Count < 2) continue;

                var start = nodes[0];
                var end = nodes[nodes.Count - 1];
                var sc = GetCell(start.r, start.c);
                var ec = GetCell(end.r, end.c);

                if (sc != null && ec != null &&
                    sc.HasEndpoint && ec.HasEndpoint &&
                    sc.EndpointPairIndex == i && ec.EndpointPairIndex == i &&
                    (start.r != end.r || start.c != end.c))
                {
                    connected++;
                }
            }
            return connected == Paths.Count;
        }

        /// <summary>某一对是否已连通（首尾都是该对端点且不重合）。</summary>
        public bool IsPairConnected(int i)
        {
            if (i < 0 || i >= Paths.Count) return false;
            var nodes = Paths[i].Nodes;
            if (nodes.Count < 2) return false;
            var s = nodes[0];
            var e = nodes[nodes.Count - 1];
            var sc = GetCell(s.r, s.c);
            var ec = GetCell(e.r, e.c);
            return sc != null && ec != null && sc.HasEndpoint && ec.HasEndpoint &&
                   sc.EndpointPairIndex == i && ec.EndpointPairIndex == i &&
                   (s.r != e.r || s.c != e.c);
        }

        public int ConnectedPairCount()
        {
            int n = 0;
            for (int i = 0; i < Paths.Count; i++) if (IsPairConnected(i)) n++;
            return n;
        }

        /// <summary>非墙格总数（覆盖率分母）。</summary>
        public int TotalNonWallCells()
        {
            int n = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    if (!Cells[r, c].IsWall && !Cells[r, c].ClosedGate) n++;
            return n;
        }

        public bool AreAllRequiredSatisfied()
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    var cell = Cells[r, c];
                    if (cell.RequiredPairIndex < 0) continue;
                    int covering = cell.PathPairIndex >= 0
                        ? cell.PathPairIndex
                        : (cell.HasEndpoint ? cell.EndpointPairIndex : -1);
                    if (covering != cell.RequiredPairIndex) return false;
                }
            return true;
        }

        /// <summary>通关三铁律：所有对连通 + 0 空格（严格全覆盖） + 必经格满足。</summary>
        public bool IsLevelComplete()
        {
            if (!AreAllPairsConnected()) return false;
            if (CountEmptyCells() != 0) return false;
            if (!AreAllRequiredSatisfied()) return false;
            return true;
        }
    }
}
