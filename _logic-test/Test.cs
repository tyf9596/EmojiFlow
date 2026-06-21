using System;
using EmojiFlow.Core;

// 脱离 Unity 的逻辑层自测：用 Mono mcs 编译 + mono 运行。
class Test
{
    static int fails = 0;
    static void Check(string name, bool cond)
    {
        Console.WriteLine((cond ? "PASS  " : "FAIL  ") + name);
        if (!cond) fails++;
    }

    static LevelData L(int cols, int rows, int maxMoves)
        => new LevelData { cols = cols, rows = rows, maxMoves = maxMoves };
    static LevelPair P(int c1, int r1, int c2, int r2, int concept)
        => new LevelPair { conceptId = concept, pos1 = new Coord(c1, r1), pos2 = new Coord(c2, r2) };

    static void Main()
    {
        // 1) Level1 (1x4, 一对端点在 c0/c3) 直线连通 → Win，全覆盖，1 步
        {
            var lvl = L(4, 1, 10);
            lvl.pairs.Add(P(0, 0, 3, 0, 0));
            var s = new GameSession(); s.LoadLevel(lvl);
            Check("L1 起手成功", s.TryBeginAt(0, 0));
            s.ExtendTo(0, 1); s.ExtendTo(0, 2);
            var r = s.ExtendTo(0, 3);
            Check("L1 接到配对端点自动收线", r == MoveResult.CompletedPair);
            Check("L1 通关 Win", s.State == GameState.Win);
            Check("L1 计 1 步", s.MovesUsed == 1);
            Check("L1 全覆盖 0 空格", s.Grid.CountEmptyCells() == 0);
        }

        // 2) 撞墙：被挡，状态仍 Playing
        {
            var lvl = L(4, 1, 10);
            lvl.pairs.Add(P(0, 0, 3, 0, 0));
            lvl.walls.Add(new Coord(1, 0));
            var s = new GameSession(); s.LoadLevel(lvl);
            s.TryBeginAt(0, 0);
            var r = s.ExtendTo(0, 1);
            Check("撞墙被挡 Blocked", r == MoveResult.Blocked);
            Check("撞墙后仍 Playing", s.State == GameState.Playing);
        }

        // 3) 连通但留空格 → Lose/Unfilled（2x2 对角对，绕一边留一格）
        {
            var lvl = L(2, 2, 10);
            lvl.pairs.Add(P(0, 0, 1, 1, 0)); // (r0c0)-(r1c1)
            var s = new GameSession(); s.LoadLevel(lvl);
            s.TryBeginAt(0, 0);  // r0c0
            s.ExtendTo(0, 1);    // r0c1
            s.ExtendTo(1, 1);    // r1c1 配对端点 → 收线，留下 r1c0 空
            Check("连通留空判负 Lose", s.State == GameState.Lose);
            Check("判负原因 Unfilled", s.Lose == LoseReason.Unfilled);
            Check("确有 1 空格", s.Grid.CountEmptyCells() == 1);
        }

        // 4) 跨对碰撞：路由进入另一对的端点被挡
        {
            var lvl = L(4, 1, 10);
            lvl.pairs.Add(P(0, 0, 3, 0, 0)); // pair0 在 c0,c3
            lvl.pairs.Add(P(1, 0, 2, 0, 1)); // pair1 在 c1,c2
            var s = new GameSession(); s.LoadLevel(lvl);
            s.TryBeginAt(0, 0);          // 起 pair0
            var r = s.ExtendTo(0, 1);    // c1 是 pair1 端点 → 挡
            Check("跨对端点被挡 Blocked", r == MoveResult.Blocked);
        }

        // 5) 步数耗尽 → Lose/Moves（maxMoves=1，需两对才赢，连完一对就耗尽）
        {
            var lvl = L(4, 1, 1);
            lvl.pairs.Add(P(0, 0, 1, 0, 0)); // pair0 相邻 c0,c1
            lvl.pairs.Add(P(2, 0, 3, 0, 1)); // pair1 相邻 c2,c3
            var s = new GameSession(); s.LoadLevel(lvl);
            s.TryBeginAt(0, 0);
            s.ExtendTo(0, 1);            // 连完 pair0，计 1 步
            Check("步数耗尽判负 Lose", s.State == GameState.Lose);
            Check("判负原因 Moves", s.Lose == LoseReason.Moves);
        }

        // 6) 失败尝试（画了线没连通）松手 → 线消失 + 消耗 1 步
        {
            var lvl = L(4, 1, 10);
            lvl.pairs.Add(P(0, 0, 3, 0, 0));
            var s = new GameSession(); s.LoadLevel(lvl);
            s.TryBeginAt(0, 0); s.ExtendTo(0, 1); s.ExtendTo(0, 2); // 到 c2，未接 c3
            Check("拖动中线在画(3格)", s.Grid.Paths[0].Nodes.Count == 3);
            s.EndDrag();
            Check("失败松手 → 线消失", s.Grid.Paths[0].Nodes.Count == 0);
            Check("失败尝试消耗 1 步", s.MovesUsed == 1);
            Check("仍 Playing", s.State == GameState.Playing);
        }

        // 6b) 仅点一下没拖动 → 不计步、清掉
        {
            var lvl = L(4, 1, 10);
            lvl.pairs.Add(P(0, 0, 3, 0, 0));
            var s = new GameSession(); s.LoadLevel(lvl);
            s.TryBeginAt(0, 0); s.EndDrag();
            Check("仅点击不计步", s.MovesUsed == 0);
            Check("仅点击清掉线", s.Grid.Paths[0].Nodes.Count == 0);
        }

        // 7) 连通后松手保留并计 1 步
        {
            var lvl = L(4, 1, 10);
            lvl.pairs.Add(P(0, 0, 3, 0, 0));
            var s = new GameSession(); s.LoadLevel(lvl);
            s.TryBeginAt(0, 0); s.ExtendTo(0, 1); s.ExtendTo(0, 2); s.ExtendTo(0, 3); // 接到 c3
            Check("连通保留线(4格)", s.Grid.Paths[0].Nodes.Count == 4);
            Check("连通计 1 步", s.MovesUsed == 1);
            Check("连通 Win", s.State == GameState.Win);
        }

        // 8) +Move 加步数
        {
            var lvl = L(4, 1, 10); lvl.pairs.Add(P(0, 0, 3, 0, 0));
            var s = new GameSession(); s.LoadLevel(lvl);
            int m0 = s.MaxMoves; s.AddMoves(5);
            Check("AddMoves +5", s.MaxMoves == m0 + 5);
        }

        // 9) Hint 自动连通一对
        {
            var lvl = L(4, 1, 10); lvl.pairs.Add(P(0, 0, 3, 0, 0));
            var s = new GameSession(); s.LoadLevel(lvl);
            bool solved = s.SolveOnePair();
            Check("Hint 连通一对", solved && s.Grid.IsPairConnected(0));
        }

        // 10) 点已连线的中段 → 一次性整条取消（不进入拖动、不分段）。用 2 对关卡，连一对仍 Playing。
        {
            var lvl = L(4, 2, 20);
            lvl.pairs.Add(P(0, 0, 3, 0, 0)); // pair0 在 row0
            lvl.pairs.Add(P(0, 1, 3, 1, 1)); // pair1 在 row1
            var s = new GameSession(); s.LoadLevel(lvl);
            s.TryBeginAt(0, 0); s.ExtendTo(0, 1); s.ExtendTo(0, 2); s.ExtendTo(0, 3); // 连通 pair0
            Check("连通后线 4 格", s.Grid.Paths[0].Nodes.Count == 4);
            Check("未通关仍 Playing", s.State == GameState.Playing);
            bool started = s.TryBeginAt(0, 1); // 点 pair0 中段(非端点)
            Check("点中段不进入拖动", started == false);
            Check("点中段不在拖动态", s.IsDragging == false);
            Check("整条线一次清空", s.Grid.Paths[0].Nodes.Count == 0);
        }

        Console.WriteLine(fails == 0 ? "=== ALL PASS ===" : ("=== " + fails + " CHECK(S) FAILED ==="));
        Environment.Exit(fails == 0 ? 0 : 1);
    }
}
