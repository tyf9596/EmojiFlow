using System.Collections.Generic;

namespace EmojiFlow.Core
{
    /// <summary>全局求解器：从「当前局面」找一个满足 所有对连通 + 严格全覆盖 + 必经格 + 门 的完整解。
    /// 供 Hint 使用——保证提示的每条线都来自一个可通关的整体解，而不是只把一对连上。
    /// 回溯 DFS + 两个必要性剪枝（剩余对可达 / 空区死区），带节点预算防卡顿（超算力返回 null 由调用方兜底）。</summary>
    public static class LevelSolver
    {
        public class Result
        {
            public List<RC>[] paths;   // 每对完整路径（含被固定的已连通线）
            public int[] order;        // 布线顺序（先开门的工具对，再按曼哈顿距离降序）
        }

        const int FREE = -1, WALL = -2;

        class Ctx
        {
            public int rows, cols, n, pairCount;
            public int[] occ;            // FREE/WALL/pairIdx（端点与线都记 pairIdx）
            public int[] reqPair;        // -1 或 必经对
            public int[] gateBy;         // -1 或 开门对
            public bool[] gateOpenNow;   // 现实中已 latch 打开的门
            public int[] pa, pb;         // 每对端点 cell id
            public bool[] routed;
            public List<RC>[] paths;
            public int emptyCount;       // 未覆盖的可走格数
            public int budget;
            public bool abort;
            public int[] order;
            // 剪枝用 scratch
            public int[] mark; public int markGen;
        }

        public static Result Solve(EmojiFlowGrid grid, LevelData level, bool keepConnected, int nodeBudget = 300000)
        {
            var c = new Ctx();
            c.rows = grid.Rows; c.cols = grid.Cols; c.n = c.rows * c.cols;
            c.pairCount = level.pairs.Count;
            c.occ = new int[c.n]; c.reqPair = new int[c.n]; c.gateBy = new int[c.n]; c.gateOpenNow = new bool[c.n];
            c.mark = new int[c.n];
            for (int i = 0; i < c.n; i++) { c.occ[i] = FREE; c.reqPair[i] = -1; c.gateBy[i] = -1; }
            for (int r = 0; r < c.rows; r++)
                for (int col = 0; col < c.cols; col++)
                {
                    var cell = grid.GetCell(r, col); int id = r * c.cols + col;
                    if (cell.IsWall) c.occ[id] = WALL;
                    c.reqPair[id] = cell.RequiredPairIndex;
                    if (cell.GatePairIndex >= 0) { c.gateBy[id] = cell.GatePairIndex; c.gateOpenNow[id] = cell.GateOpen; }
                }
            c.pa = new int[c.pairCount]; c.pb = new int[c.pairCount];
            for (int i = 0; i < c.pairCount; i++)
            {
                var p = level.pairs[i];
                c.pa[i] = p.pos1.row * c.cols + p.pos1.col;
                c.pb[i] = p.pos2.row * c.cols + p.pos2.col;
                c.occ[c.pa[i]] = i; c.occ[c.pb[i]] = i;
            }
            c.routed = new bool[c.pairCount];
            c.paths = new List<RC>[c.pairCount];

            if (keepConnected)
                for (int i = 0; i < c.pairCount; i++)
                    if (grid.IsPairConnected(i))
                    {
                        c.routed[i] = true;
                        c.paths[i] = new List<RC>(grid.Paths[i].Nodes);
                        foreach (var nrc in grid.Paths[i].Nodes) c.occ[nrc.r * c.cols + nrc.c] = i;
                    }

            c.emptyCount = 0;
            for (int i = 0; i < c.n; i++) if (c.occ[i] == FREE) c.emptyCount++;

            // 布线顺序：已固定的在前；然后是「会开门的工具对」（保持链式次序）；其余按曼哈顿距离降序（长线先走更好剪）
            var isUnlocker = new bool[c.pairCount];
            for (int i = 0; i < c.n; i++) if (c.gateBy[i] >= 0 && c.gateBy[i] < c.pairCount) isUnlocker[c.gateBy[i]] = true;
            var ordered = new List<int>();
            for (int i = 0; i < c.pairCount; i++) if (c.routed[i]) ordered.Add(i);
            for (int i = 0; i < c.pairCount; i++) if (!c.routed[i] && isUnlocker[i]) ordered.Add(i);
            var rest = new List<int>();
            for (int i = 0; i < c.pairCount; i++) if (!c.routed[i] && !isUnlocker[i]) rest.Add(i);
            rest.Sort((x, y) => Dist(c, y).CompareTo(Dist(c, x)));
            ordered.AddRange(rest);
            c.order = ordered.ToArray();
            c.budget = nodeBudget;

            int start = 0; while (start < c.order.Length && c.routed[c.order[start]]) start++;
            if (!SolveFrom(c, start)) return null;
            return new Result { paths = c.paths, order = c.order };
        }

        static int Dist(Ctx c, int p)
        {
            int ar = c.pa[p] / c.cols, ac = c.pa[p] % c.cols, br = c.pb[p] / c.cols, bc = c.pb[p] % c.cols;
            return System.Math.Abs(ar - br) + System.Math.Abs(ac - bc);
        }

        static bool SolveFrom(Ctx c, int k)
        {
            if (c.abort) return false;
            if (k == c.order.Length) return c.emptyCount == 0;   // 全布完：必须全覆盖
            int p = c.order[k];
            var path = new List<RC> { new RC(c.pa[p] / c.cols, c.pa[p] % c.cols) };
            return Walk(c, k, p, c.pa[p], path);
        }

        static readonly int[] DR = { -1, 1, 0, 0 }, DC = { 0, 0, -1, 1 };

        static bool Walk(Ctx c, int k, int p, int cur, List<RC> path)
        {
            if (c.abort || --c.budget <= 0) { c.abort = true; return false; }
            int cr = cur / c.cols, cc = cur % c.cols;
            for (int d = 0; d < 4; d++)
            {
                int nr = cr + DR[d], nc = cc + DC[d];
                if (nr < 0 || nr >= c.rows || nc < 0 || nc >= c.cols) continue;
                int id = nr * c.cols + nc;

                if (id == c.pb[p])   // 到达终点 → 本对完成
                {
                    path.Add(new RC(nr, nc));
                    c.routed[p] = true; c.paths[p] = new List<RC>(path);
                    if (Feasible(c) && SolveFrom(c, k + 1)) return true;
                    c.routed[p] = false; c.paths[p] = null;
                    path.RemoveAt(path.Count - 1);
                    if (c.abort) return false;
                    continue;
                }
                if (c.occ[id] != FREE) continue;
                if (c.reqPair[id] >= 0 && c.reqPair[id] != p) continue;
                if (c.gateBy[id] >= 0 && !c.gateOpenNow[id] && !(c.gateBy[id] != p && c.routed[c.gateBy[id]])) continue; // 门未开（自己的门自己开不了）

                c.occ[id] = p; c.emptyCount--; path.Add(new RC(nr, nc));
                if (Walk(c, k, p, id, path)) return true;
                path.RemoveAt(path.Count - 1); c.emptyCount++; c.occ[id] = FREE;
                if (c.abort) return false;
            }
            return false;
        }

        /// <summary>必要性剪枝：(1) 每个未布对的两端点仍连通（门乐观放行）；(2) 每个空区必须挨着某个未布对的端点。</summary>
        static bool Feasible(Ctx c)
        {
            // (1) 可达性
            for (int p = 0; p < c.pairCount; p++)
            {
                if (c.routed[p]) continue;
                if (!Reachable(c, p)) return false;
            }
            // (2) 空区死区
            c.markGen++;
            for (int s = 0; s < c.n; s++)
            {
                if (c.occ[s] != FREE || c.mark[s] == c.markGen) continue;
                bool alive = false;
                var q = new Queue<int>(); q.Enqueue(s); c.mark[s] = c.markGen;
                while (q.Count > 0)
                {
                    int u = q.Dequeue(); int ur = u / c.cols, uc = u % c.cols;
                    for (int d = 0; d < 4; d++)
                    {
                        int nr = ur + DR[d], nc = uc + DC[d];
                        if (nr < 0 || nr >= c.rows || nc < 0 || nc >= c.cols) continue;
                        int id = nr * c.cols + nc;
                        if (c.occ[id] == FREE)
                        {
                            if (c.mark[id] != c.markGen) { c.mark[id] = c.markGen; q.Enqueue(id); }
                        }
                        else if (c.occ[id] >= 0 && !c.routed[c.occ[id]] && (id == c.pa[c.occ[id]] || id == c.pb[c.occ[id]]))
                            alive = true;   // 区域挨着未布对的端点 → 还有救
                    }
                }
                if (!alive) return false;
            }
            return true;
        }

        // 未布对 p 的 A→B 是否仍可能连通：走 FREE（必经格限对；门乐观：未布的开门对之后可能开）
        static bool Reachable(Ctx c, int p)
        {
            int a = c.pa[p], b = c.pb[p];
            int ar = a / c.cols, ac = a % c.cols;
            int br = b / c.cols, bc = b % c.cols;
            if (System.Math.Abs(ar - br) + System.Math.Abs(ac - bc) == 1) return true;  // 端点相邻
            c.markGen++;
            var q = new Queue<int>(); q.Enqueue(a); c.mark[a] = c.markGen;
            while (q.Count > 0)
            {
                int u = q.Dequeue(); int ur = u / c.cols, uc = u % c.cols;
                for (int d = 0; d < 4; d++)
                {
                    int nr = ur + DR[d], nc = uc + DC[d];
                    if (nr < 0 || nr >= c.rows || nc < 0 || nc >= c.cols) continue;
                    int id = nr * c.cols + nc;
                    if (id == b) return true;
                    if (c.mark[id] == c.markGen || c.occ[id] != FREE) continue;
                    if (c.reqPair[id] >= 0 && c.reqPair[id] != p) continue;
                    // 门：已开 / 开门对已布 / 开门对未布（乐观） → 都放行；不放行的只有「开门对=自己」且未开
                    if (c.gateBy[id] == p && !c.gateOpenNow[id]) continue;
                    c.mark[id] = c.markGen; q.Enqueue(id);
                }
            }
            return false;
        }
    }
}
