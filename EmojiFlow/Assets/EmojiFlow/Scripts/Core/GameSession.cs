using System.Collections.Generic;

namespace EmojiFlow.Core
{
    public enum GameState { Playing, Win, Lose }
    public enum LoseReason { None, Moves, Unfilled }

    /// <summary>一次拖动/扩展的结果，供表现层决定音效、抖动、震动等反馈。</summary>
    public enum MoveResult
    {
        None,         // 没发生有效变化（非相邻、原地等）
        Started,      // 在端点/已有线上起手
        Extended,     // 线延伸了一格
        Backtracked,  // 沿自己的线回溯
        Blocked,      // 撞墙 / 撞到别的对 / 必经格不符（原版触发抖动+震动）
        CompletedPair // 接到了配对的另一端点，自动收线
    }

    /// <summary>控制器的纯决策层：持有 grid + 拖动状态 + 步数 + 胜负状态机。
    /// 移植自 classicController.js 的 handleTouchStart/Move/End / checkGameState。
    /// 不碰像素坐标、音频、渲染——那些由 Unity MonoBehaviour 包在外面。</summary>
    public class GameSession
    {
        public EmojiFlowGrid Grid { get; } = new EmojiFlowGrid();
        public LevelData Level { get; private set; }

        public int MaxMoves { get; private set; }
        public int MovesUsed { get; private set; }
        public GameState State { get; private set; } = GameState.Playing;
        public LoseReason Lose { get; private set; } = LoseReason.None;

        // 拖动状态
        public bool IsDragging { get; private set; }
        public int ActivePairIndex { get; private set; } = -1;
        RC _lastCell;

        public void LoadLevel(LevelData level)
        {
            Level = level;
            Grid.LoadLevel(level);
            MaxMoves = level.maxMoves;
            MovesUsed = 0;
            State = GameState.Playing;
            Lose = LoseReason.None;
            IsDragging = false;
            ActivePairIndex = -1;
        }

        /// <summary>双击清线：清掉点中格子所属那一对的整条线。返回是否清了。</summary>
        public bool ClearAt(int r, int c)
        {
            if (State != GameState.Playing) return false;
            var cell = Grid.GetCell(r, c);
            if (cell == null || cell.IsWall) return false;

            int pIndex = cell.PathPairIndex;
            if (pIndex == -1 && cell.HasEndpoint) pIndex = cell.EndpointPairIndex;
            if (pIndex == -1 || Grid.Paths[pIndex].Nodes.Count == 0) return false;

            Grid.ClearPathByIndex(pIndex);
            MovesUsed++;
            CheckGameState();
            return true;
        }

        /// <summary>触摸起手。点在端点 → 起新线（清掉该对旧线）；点在已有线上 → 抓住并截断到此格继续编辑。</summary>
        public bool TryBeginAt(int r, int c)
        {
            if (State != GameState.Playing) return false;
            var cell = Grid.GetCell(r, c);
            if (cell == null || cell.IsWall) return false;

            if (cell.HasEndpoint)
            {
                IsDragging = true;
                ActivePairIndex = cell.EndpointPairIndex;
                _lastCell = new RC(r, c);
                if (Grid.Paths[ActivePairIndex].Nodes.Count > 0)
                    Grid.ClearPathByIndex(ActivePairIndex);
                Grid.SetPath(r, c, ActivePairIndex);
                return true;
            }
            if (cell.PathPairIndex >= 0)
            {
                int p = cell.PathPairIndex;
                var nodes = Grid.Paths[p].Nodes;
                bool isTail = nodes.Count > 0 && nodes[nodes.Count - 1].r == r && nodes[nodes.Count - 1].c == c;
                if (isTail && !Grid.IsPairConnected(p))
                {
                    // 点在半截线的断口上 → 抓住它继续画（Flow 式续线）
                    IsDragging = true;
                    ActivePairIndex = p;
                    _lastCell = new RC(r, c);
                    return true;
                }
                // 点在线身上（非断口）→ 一次性清掉整条线，不进入拖动
                Grid.ClearPathByIndex(p);
                return false;
            }
            return false;
        }

        /// <summary>拖动到相邻格 (r,c)。内部处理相邻校验、碰撞、回溯、自动收线。</summary>
        public MoveResult ExtendTo(int r, int c)
        {
            if (!IsDragging || State != GameState.Playing) return MoveResult.None;
            if (!Grid.IsValid(r, c)) return MoveResult.None;
            if (r == _lastCell.r && c == _lastCell.c) return MoveResult.None;

            // 必须四邻接，单步
            int dr = System.Math.Abs(r - _lastCell.r);
            int dc = System.Math.Abs(c - _lastCell.c);
            if (dr + dc != 1) return MoveResult.None;

            var hovered = Grid.GetCell(r, c);

            // 撞墙 / 撞关着的障碍门（等价墙，得先连通对应工具对才能打开）
            if (hovered.IsWall || hovered.ClosedGate) return MoveResult.Blocked;
            // 撞到别的对的端点
            if (hovered.HasEndpoint && hovered.EndpointPairIndex != ActivePairIndex) return MoveResult.Blocked;
            // 必经格只许对应的对进入
            if (hovered.RequiredPairIndex >= 0 && hovered.RequiredPairIndex != ActivePairIndex) return MoveResult.Blocked;
            // Flow 式让位：碰到别的对的线不算撞——旧线从触点起截断（保留断口之前的残段），格子让给新线
            if (hovered.PathPairIndex >= 0 && hovered.PathPairIndex != ActivePairIndex)
                Grid.TruncatePathBefore(hovered.PathPairIndex, r, c);

            var nodes = Grid.Paths[ActivePairIndex].Nodes;
            int idx = nodes.FindIndex(n => n.r == r && n.c == c);
            if (idx != -1)
            {
                // 沿自己的线回溯
                Grid.TruncatePathTo(ActivePairIndex, r, c);
                _lastCell = new RC(r, c);
                return MoveResult.Backtracked;
            }

            // 加入节点
            Grid.SetPath(r, c, ActivePairIndex);
            _lastCell = new RC(r, c);

            // 接到配对的另一端点 → 自动收线
            if (hovered.HasEndpoint && hovered.EndpointPairIndex == ActivePairIndex)
            {
                EndDrag();
                return MoveResult.CompletedPair;
            }
            return MoveResult.Extended;
        }

        /// <summary>松手收线（Flow 式）：连通 → 计 1 步；半截线（长&gt;1）原地保留、不计步（之后可从断口继续，
        /// 也可能被别的线切断）；仅点一下没拖动 → 清掉不计步。然后判定胜负。</summary>
        public void EndDrag()
        {
            if (!IsDragging) return;

            int pair = ActivePairIndex;
            var path = pair >= 0 ? Grid.Paths[pair] : null;
            bool connected = pair >= 0 && Grid.IsPairConnected(pair);
            if (connected)
                MovesUsed++;                              // 连通 → 计 1 步
            else if (path != null && path.Nodes.Count <= 1 && pair >= 0)
                Grid.ClearPathByIndex(pair);              // 仅点一下没拖动 → 不计步、清掉
            // 半截线保留在原地：不计步、不清除

            IsDragging = false;
            ActivePairIndex = -1;
            CheckGameState();
        }

        /// <summary>加步数（+Move 道具）。</summary>
        public void AddMoves(int n) { if (n > 0) MaxMoves += n; }

        /// <summary>Hint：从「当前局面」求一个完整可通关解（全覆盖+门+必经格），揭示其中一条未连通的线。
        /// 保证提示不会把局面走死：已连通的线优先保留；若它们已使局面无解则清盘救援后重解。
        /// 求解超预算（几乎不会发生）才退回旧的单对 BFS。返回是否成功提示了一对。</summary>
        public bool SolveOnePair()
        {
            var res = LevelSolver.Solve(Grid, Level, true);
            if (res == null)
            {
                res = LevelSolver.Solve(Grid, Level, false);
                if (res != null)
                    for (int i = 0; i < Grid.Paths.Count; i++) Grid.ClearPathByIndex(i);   // 现局面已无解：清盘救援
            }
            if (res == null) return LegacyHintOnePair();

            // 按布线顺序挑第一条未连通、且路径上没有仍关着的门的线揭示
            int reveal = -1;
            foreach (var p in res.order)
            {
                if (Grid.IsPairConnected(p)) continue;
                bool ok = true;
                foreach (var rc in res.paths[p])
                { var cell = Grid.GetCell(rc.r, rc.c); if (cell == null || cell.ClosedGate) { ok = false; break; } }
                if (ok) { reveal = p; break; }
            }
            if (reveal < 0) return false;

            var path2 = res.paths[reveal];
            Grid.ClearPathByIndex(reveal);
            foreach (var rc in path2)   // 只可能撞到未连通的半截线（连通线求解器已绕开）→ 清掉
            {
                var cell = Grid.GetCell(rc.r, rc.c);
                if (cell != null && cell.PathPairIndex >= 0 && cell.PathPairIndex != reveal)
                    Grid.ClearPathByIndex(cell.PathPairIndex);
            }
            foreach (var rc in path2) Grid.SetPath(rc.r, rc.c, reveal);
            CheckGameState();   // hint 连通一对也可能开门 / 直接过关
            return true;
        }

        /// <summary>旧版兜底：只连第一个未连通的对（BFS 最短路，不管全局）。仅当求解器超预算时使用。</summary>
        bool LegacyHintOnePair()
        {
            for (int i = 0; i < Grid.Paths.Count; i++)
            {
                if (Grid.IsPairConnected(i)) continue;
                if (Level == null || i >= Level.pairs.Count) continue;
                var lp = Level.pairs[i];
                var path = BfsPath(i, lp.pos1.row, lp.pos1.col, lp.pos2.row, lp.pos2.col);
                if (path == null) continue;
                Grid.ClearPathByIndex(i);
                foreach (var rc in path) Grid.SetPath(rc.r, rc.c, i);
                CheckGameState();
                return true;
            }
            return false;
        }

        List<RC> BfsPath(int pair, int sr, int sc, int gr, int gc)
        {
            int rows = Grid.Rows, cols = Grid.Cols;
            var prev = new Dictionary<int, int>();
            var q = new Queue<int>();
            int sId = sr * cols + sc, gId = gr * cols + gc;
            q.Enqueue(sId); prev[sId] = -1;
            int[] dr = { 1, -1, 0, 0 }, dc = { 0, 0, 1, -1 };
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                if (cur == gId) break;
                int cr = cur / cols, cc = cur % cols;
                for (int k = 0; k < 4; k++)
                {
                    int nr = cr + dr[k], nc = cc + dc[k];
                    if (nr < 0 || nr >= rows || nc < 0 || nc >= cols) continue;
                    int nid = nr * cols + nc;
                    if (prev.ContainsKey(nid)) continue;
                    if (!Traversable(nr, nc, pair)) continue;
                    prev[nid] = cur; q.Enqueue(nid);
                }
            }
            if (!prev.ContainsKey(gId)) return null;
            var list = new List<RC>();
            int p = gId;
            while (p != -1) { list.Add(new RC(p / cols, p % cols)); p = prev[p]; }
            list.Reverse();
            return list;
        }

        bool Traversable(int r, int c, int pair)
        {
            var cell = Grid.GetCell(r, c);
            if (cell == null || cell.IsWall || cell.ClosedGate) return false;
            if (cell.HasEndpoint) return cell.EndpointPairIndex == pair;
            return cell.PathPairIndex < 0; // 空格（未被其它线占用）
        }

        /// <summary>撤销：清掉某一对的整条线（不计步、不改胜负，仅 Playing 时用）。</summary>
        public void ClearPairLine(int pair)
        {
            if (pair < 0 || pair >= Grid.Paths.Count) return;
            Grid.ClearPathByIndex(pair);
        }

        void CheckGameState()
        {
            Grid.RecomputeGates();   // 连通可能刚打开了某些门 → 影响覆盖判定
            bool pairsDone = Grid.AreAllPairsConnected() && Grid.AreAllRequiredSatisfied();
            bool covered = Grid.CountEmptyCells() == 0;
            bool needCoverage = Level == null || Level.requireCoverage;   // 引导第1关 false：连通即过
            if (pairsDone && (!needCoverage || covered))
            {
                if (State != GameState.Win) State = GameState.Win;
            }
            else if (needCoverage && pairsDone && !covered)
            {
                if (State != GameState.Lose) { State = GameState.Lose; Lose = LoseReason.Unfilled; }
            }
            else if (MovesUsed >= MaxMoves)
            {
                State = GameState.Lose; Lose = LoseReason.Moves;
            }
        }
    }
}
