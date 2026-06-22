using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EmojiFlow.Core;

namespace EmojiFlow.Game
{
    /// <summary>Warm Cozy 棋盘渲染（Claude Design D 方向）：奶油底板 + 圆角格子 + 毛线连线 +
    /// 「碰到才显色」端点（待机中性奶油，激活/连通才显配对色 + ✓ 徽章）。
    /// 提供 世界↔格子(r,c) 换算给 BoardInput。</summary>
    [RequireComponent(typeof(GameController))]
    public class BoardView : MonoBehaviour
    {
        [SerializeField] private Camera cam;
        [SerializeField, Range(0.3f, 1f)] private float playWidthFrac = 0.90f;
        [SerializeField, Range(0.3f, 1f)] private float playHeightFrac = 0.50f;
        [SerializeField, Range(-1f, 1f)] private float playCenterYFrac = -0.06f;

        // ── Cozy 色板 ──
        static readonly Color SCREEN_BG = Hex("#F7F0E1");
        static readonly Color BOARD_CARD = Hex("#FCF6E8");
        static readonly Color BOARD_BORDER = Hex("#EADFC4");
        static readonly Color TILE = Hex("#F0E7D2");
        static readonly Color TILE_BORDER = Hex("#E4D8BD");
        static readonly Color WALL = Hex("#E0D2B6");
        static readonly Color WALL_BORDER = Hex("#C5B190");
        static readonly Color EP_BG = Hex("#F7EFDC");      // 中性垫
        static readonly Color EP_RING = Hex("#E0D3B6");     // 中性环
        static readonly Color CREAM = Hex("#FCF6E8");       // tint 基色

        // 比例（×cell）
        const float TileFrac = 0.914f, CushionFrac = 0.875f, EmojiFrac = 0.594f;
        const float LineFrac = 0.375f, RingFrac = 0.062f, BadgeFrac = 0.34f, PadFrac = 0.23f;

        GameController _gc;
        Transform _cardRoot, _cellsRoot, _linesRoot, _epRoot;
        LineRenderer[] _lines;
        Material _lineMat, _spriteMat;

        class EpView { public int pair; public int r, c; public Transform group; public SpriteRenderer ring, fill, halo; public GameObject badge; public SpriteRenderer badgeFill; }
        readonly List<EpView> _eps = new List<EpView>();
        class GateView { public int r, c; public SpriteRenderer border, fill, obstacle; public Vector3 obsScale; public bool open; public string tool; }
        readonly List<GateView> _gates = new List<GateView>();
        bool[] _wasConnected;
        Transform _hintRoot; Coroutine _hintCo; List<Vector3> _hintPts;   // 引导关：手指+虚线路径动画
        bool _dragLead; Vector3 _leadTip;   // 拖动线尖：轴向锁定 + 平滑，跟手但不抖（不再自由橡皮筋）
        const float LeadSmooth = 0.5f;

        float _cellSize, _boardLeftX, _boardTopY;
        int _cols, _rows;
        public float CellSize => _cellSize;

        void Awake()
        {
            _gc = GetComponent<GameController>();
            if (cam == null) cam = Camera.main;
            if (cam != null) { cam.backgroundColor = SCREEN_BG; cam.clearFlags = CameraClearFlags.SolidColor; }
            _lineMat = new Material(Shader.Find("Sprites/Default"));
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            _spriteMat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
            MakeRoot(ref _cardRoot, "Card");
            MakeRoot(ref _cellsRoot, "Cells");
            MakeRoot(ref _linesRoot, "Lines");
            MakeRoot(ref _epRoot, "Endpoints");
            MakeRoot(ref _hintRoot, "Hint");
        }

        void OnEnable()
        {
            if (_gc == null) _gc = GetComponent<GameController>();
            _gc.OnLevelLoaded += Build;
            _gc.OnBoardChanged += OnBoardChanged;
        }
        void OnDisable()
        {
            if (_gc == null) return;
            _gc.OnLevelLoaded -= Build;
            _gc.OnBoardChanged -= OnBoardChanged;
        }

        void MakeRoot(ref Transform t, string n) { var go = new GameObject(n); go.transform.SetParent(transform, false); t = go.transform; }
        void OnBoardChanged() { RefreshLines(); RefreshEndpoints(); RefreshGates(); DetectConnects(); UpdateHintVisibility(); }

        void Build()
        {
            var grid = _gc.Session.Grid;
            var level = _gc.Session.Level;
            if (grid == null || level == null) return;
            if (cam == null) cam = Camera.main;

            _cols = grid.Cols; _rows = grid.Rows;
            ComputeLayout();
            Clear(_cardRoot); Clear(_cellsRoot); Clear(_linesRoot); Clear(_epRoot);
            _eps.Clear();
            _gates.Clear();

            // 障碍门格查表（[col,row] → gate）
            var gateAt = new Dictionary<int, EmojiFlow.Core.LevelGate>();
            if (level.gates != null) foreach (var g in level.gates) if (g.pos != null) gateAt[g.pos.row * _cols + g.pos.col] = g;

            // 奶油底板（含内描边：先大底-border 色，再 fill）
            float pad = PadFrac * _cellSize;
            float cardW = _cols * _cellSize + 2 * pad;
            float cardH = _rows * _cellSize + 2 * pad;
            Vector3 cardCenter = new Vector3(_boardLeftX + _cols * _cellSize * 0.5f, _boardTopY - _rows * _cellSize * 0.5f, 0f);
            var cardBorder = NewSprite(_cardRoot, "cardBorder", RuntimeSprites.RoundedSoft, -6);
            cardBorder.transform.position = cardCenter; cardBorder.transform.localScale = new Vector3(cardW + 0.06f, cardH + 0.06f, 1f); cardBorder.color = BOARD_BORDER;
            var card = NewSprite(_cardRoot, "card", RuntimeSprites.RoundedSoft, -5);
            card.transform.position = cardCenter; card.transform.localScale = new Vector3(cardW, cardH, 1f); card.color = BOARD_CARD;

            // 格子
            float tile = TileFrac * _cellSize;
            for (int r = 0; r < _rows; r++)
                for (int c = 0; c < _cols; c++)
                {
                    var cell = grid.GetCell(r, c);
                    var border = NewSprite(_cellsRoot, $"cb_{r}_{c}", RuntimeSprites.RoundedCell, -1);
                    border.transform.position = CellCenter(r, c);
                    border.transform.localScale = Vector3.one * (tile + (cell.IsWall ? 0.05f : 0.025f));
                    border.color = cell.IsWall ? WALL_BORDER : TILE_BORDER;
                    var fill = NewSprite(_cellsRoot, $"cell_{r}_{c}", cell.IsWall ? RuntimeSprites.Stone : RuntimeSprites.RoundedCell, 0);
                    fill.transform.position = CellCenter(r, c);
                    fill.transform.localScale = Vector3.one * tile;
                    fill.color = cell.IsWall ? Color.white : TILE;   // 石头贴图自带颜色（noise 斑驳）

                    // 障碍门格：关着时画成"被堵住"的暖灰格 + 障碍 emoji；开门后变普通格
                    if (cell.GatePairIndex >= 0 && gateAt.TryGetValue(r * _cols + c, out var gd))
                    {
                        border.color = WALL_BORDER;
                        fill.color = WALL;
                        var obs = NewSprite(_cellsRoot, $"gate_{r}_{c}", EmojiSprites.Get(gd.obstacleEmoji), 3);
                        obs.transform.position = CellCenter(r, c);
                        var os = obs.sprite; float onative = os != null ? os.bounds.size.x : 1f;
                        float osc = onative > 0.0001f ? (EmojiFrac * 1.04f * _cellSize) / onative : 1f;
                        obs.transform.localScale = new Vector3(osc, osc, 1f);
                        _gates.Add(new GateView { r = r, c = c, border = border, fill = fill, obstacle = obs, obsScale = obs.transform.localScale, open = false, tool = gd.toolEmoji });
                    }
                }

            // 端点（每对两个）
            float cushion = CushionFrac * _cellSize;
            for (int i = 0; i < level.pairs.Count; i++)
            {
                var p = level.pairs[i];
                MakeEndpoint(i, p.pos1.row, p.pos1.col, p.emojiA, cushion);
                MakeEndpoint(i, p.pos2.row, p.pos2.col, p.emojiB, cushion);
            }

            // 连线
            _lines = new LineRenderer[grid.Paths.Count];
            float w = LineFrac * _cellSize;
            for (int i = 0; i < grid.Paths.Count; i++)
            {
                var go = new GameObject($"Line_{i}");
                go.transform.SetParent(_linesRoot, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true; lr.material = _lineMat;
                lr.numCapVertices = 10; lr.numCornerVertices = 10;
                lr.alignment = LineAlignment.View; lr.textureMode = LineTextureMode.Stretch;
                lr.startWidth = lr.endWidth = w; lr.sortingOrder = 5;
                Color col = Hex(level.pairs[i].colorHex);
                lr.startColor = lr.endColor = col; lr.positionCount = 0;
                _lines[i] = lr;
            }

            _wasConnected = new bool[grid.Paths.Count];
            RefreshLines();
            RefreshEndpoints();
            BuildHint();
        }

        void MakeEndpoint(int pair, int r, int c, string emoji, float cushion)
        {
            var pos = CellCenter(r, c);
            float ringPx = RingFrac * _cellSize;
            var groupGo = new GameObject("ep"); groupGo.transform.SetParent(_epRoot, false); groupGo.transform.position = pos;
            var group = groupGo.transform;

            var halo = NewSprite(group, "halo", RuntimeSprites.Circle, 8);
            halo.transform.localPosition = Vector3.zero; halo.transform.localScale = Vector3.one * (cushion * 1.5f);
            halo.gameObject.SetActive(false);

            var ring = NewSprite(group, "ring", RuntimeSprites.Circle, 10);
            ring.transform.localPosition = Vector3.zero; ring.transform.localScale = Vector3.one * (cushion + 2f * ringPx);

            var fill = NewSprite(group, "fill", RuntimeSprites.Circle, 11);
            fill.transform.localPosition = Vector3.zero; fill.transform.localScale = Vector3.one * cushion;

            var spr = EmojiSprites.Get(emoji);
            var em = NewSprite(group, "emoji", spr, 12);
            em.transform.localPosition = Vector3.zero;
            float native = spr != null ? spr.bounds.size.x : 1f;
            float s = native > 0.0001f ? (EmojiFrac * _cellSize) / native : 1f;
            em.transform.localScale = new Vector3(s, s, 1f);

            // ✓ 徽章（右上角）：cream 边 + 配对色圆 + 白勾
            float bd = BadgeFrac * _cellSize;
            var badge = new GameObject("badge"); badge.transform.SetParent(group, false);
            badge.transform.localPosition = new Vector3(cushion * 0.34f, cushion * 0.34f, 0f);
            var bBorder = NewSprite(badge.transform, "bb", RuntimeSprites.Circle, 13); bBorder.transform.localPosition = Vector3.zero; bBorder.transform.localScale = Vector3.one * (bd + ringPx); bBorder.color = CREAM;
            var bFill = NewSprite(badge.transform, "bf", RuntimeSprites.Circle, 14); bFill.transform.localPosition = Vector3.zero; bFill.transform.localScale = Vector3.one * bd;
            var bChk = NewSprite(badge.transform, "bc", RuntimeSprites.Check, 15); bChk.transform.localPosition = Vector3.zero; bChk.transform.localScale = Vector3.one * (bd * 0.8f); bChk.color = Color.white;
            badge.SetActive(false);

            _eps.Add(new EpView { pair = pair, r = r, c = c, group = group, ring = ring, fill = fill, halo = halo, badge = badge, badgeFill = bFill });
        }

        // 连通跳变 → 端点弹跳 + 涟漪 + 连接音
        void DetectConnects()
        {
            if (_wasConnected == null) return;
            var grid = _gc.Session.Grid;
            var level = _gc.Session.Level;
            for (int i = 0; i < _wasConnected.Length && i < grid.Paths.Count; i++)
            {
                bool now = grid.IsPairConnected(i);
                if (now && !_wasConnected[i])
                {
                    Color pc = Hex(level.pairs[i].colorHex);
                    foreach (var ep in _eps)
                        if (ep.pair == i && ep.group != null)
                        {
                            StartCoroutine(Pop(ep.group));
                            StartCoroutine(RippleCo(ep.group.position, pc));
                        }
                    if (Sfx.I != null) Sfx.I.Connect();
                }
                _wasConnected[i] = now;
            }
        }

        IEnumerator Pop(Transform g)
        {
            float dur = 0.28f, t = 0f;
            while (t < dur && g != null)
            {
                t += Time.deltaTime;
                float x = Mathf.Clamp01(t / dur);
                float s = 1f + 0.30f * Mathf.Sin(Mathf.PI * x); // 1→1.3→1
                g.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (g != null) g.localScale = Vector3.one;
        }

        IEnumerator RippleCo(Vector3 pos, Color col)
        {
            var sr = NewSprite(_epRoot, "ripple", RuntimeSprites.Circle, 9);
            sr.transform.position = pos;
            float dur = 0.45f, t = 0f, a0 = CushionFrac * _cellSize, a1 = CushionFrac * _cellSize * 2.3f;
            while (t < dur && sr != null)
            {
                t += Time.deltaTime;
                float x = Mathf.Clamp01(t / dur);
                sr.transform.localScale = Vector3.one * Mathf.Lerp(a0, a1, x);
                var c = col; c.a = 0.45f * (1f - x); sr.color = c;
                yield return null;
            }
            if (sr != null) Destroy(sr.gameObject);
        }

        // 障碍门：开锁对连通后门已 latch 打开 → 把障碍格变回普通格 + 播放破障动画（一次）
        void RefreshGates()
        {
            if (_gates.Count == 0) return;
            var grid = _gc.Session.Grid;
            foreach (var gv in _gates)
            {
                var cell = grid.GetCell(gv.r, gv.c);
                if (cell == null) continue;
                if (cell.GateOpen && !gv.open)
                {
                    gv.open = true;
                    if (gv.border != null) gv.border.color = TILE_BORDER;
                    if (gv.fill != null) gv.fill.color = TILE;
                    StartCoroutine(GateOpenFx(gv));
                    if (Sfx.I != null) Sfx.I.Connect();
                }
            }
        }

        IEnumerator GateOpenFx(GateView gv)
        {
            Vector3 pos = CellCenter(gv.r, gv.c);
            StartCoroutine(RippleCo(pos, new Color(0.78f, 0.55f, 0.32f)));   // 暖色破障涟漪
            // 工具 emoji 从障碍处弹起并淡出
            var tool = NewSprite(_epRoot, "tool", EmojiSprites.Get(gv.tool), 22);
            var ts = tool.sprite; float tnative = ts != null ? ts.bounds.size.x : 1f;
            float tbase = tnative > 0.0001f ? (EmojiFrac * _cellSize) / tnative : 1f;
            float dur = 0.42f, t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime; float x = Mathf.Clamp01(t / dur);
                if (gv.obstacle != null)
                {
                    gv.obstacle.transform.localScale = Vector3.Lerp(gv.obsScale, Vector3.one * 0.01f, x);
                    var oc = gv.obstacle.color; oc.a = 1f - x; gv.obstacle.color = oc;
                }
                if (tool != null)
                {
                    tool.transform.position = pos + new Vector3(0f, x * _cellSize * 0.45f, 0f);
                    tool.transform.localScale = Vector3.one * tbase * (1f + 0.35f * Mathf.Sin(Mathf.PI * x));
                    var tc = tool.color; tc.a = 1f - x * x; tool.color = tc;
                }
                yield return null;
            }
            if (gv.obstacle != null) gv.obstacle.gameObject.SetActive(false);
            if (tool != null) Destroy(tool.gameObject);
        }

        void RefreshEndpoints()
        {
            var grid = _gc.Session.Grid;
            var level = _gc.Session.Level;
            if (grid == null) return;
            foreach (var ep in _eps)
            {
                Color pc = Hex(level.pairs[ep.pair].colorHex);
                bool done = grid.IsPairConnected(ep.pair);
                // 只有「线已经经过本端点」才显色：起点会显色，伙伴端点在被连到之前保持中性（不剧透位置）
                bool inPath = false;
                var nodes = grid.Paths[ep.pair].Nodes;
                for (int k = 0; k < nodes.Count; k++) if (nodes[k].r == ep.r && nodes[k].c == ep.c) { inPath = true; break; }
                if (done)
                {
                    ep.fill.color = Tint(pc); ep.ring.color = pc;
                    ep.halo.gameObject.SetActive(false);
                    ep.badgeFill.color = pc; ep.badge.SetActive(true);
                }
                else if (inPath)
                {
                    ep.fill.color = Tint(pc); ep.ring.color = pc;
                    ep.halo.color = new Color(pc.r, pc.g, pc.b, 0.28f); ep.halo.gameObject.SetActive(true);
                    ep.badge.SetActive(false);
                }
                else
                {
                    ep.fill.color = EP_BG; ep.ring.color = EP_RING;
                    ep.halo.gameObject.SetActive(false); ep.badge.SetActive(false);
                }
            }
        }

        void RefreshLines()
        {
            if (_lines == null) return;
            var grid = _gc.Session.Grid;
            // 正在拖动的那一对：线尖额外画一个平滑后的线尖点，其余按节点画
            int active = (_dragLead && _gc.Session.IsDragging) ? _gc.Session.ActivePairIndex : -1;
            for (int i = 0; i < _lines.Length; i++)
            {
                var nodes = grid.Paths[i].Nodes;
                var lr = _lines[i];
                bool lead = false;
                if (i == active && nodes.Count > 0)
                {
                    Vector3 headC = CellCenter(nodes[nodes.Count - 1].r, nodes[nodes.Count - 1].c);
                    lead = (_leadTip - headC).sqrMagnitude > _cellSize * _cellSize * 0.0009f;  // 线尖明显超出线头才加点
                }
                lr.positionCount = nodes.Count + (lead ? 1 : 0);
                for (int n = 0; n < nodes.Count; n++) lr.SetPosition(n, CellCenter(nodes[n].r, nodes[n].c));
                if (lead) lr.SetPosition(nodes.Count, _leadTip);
            }
        }

        /// <summary>拖动中：每帧把活动线的线尖朝指尖（轴向锁定后）平滑推进。由 BoardInput 每帧调用。</summary>
        public void SetDragLead(Vector3 world)
        {
            var grid = _gc.Session.Grid;
            int pair = _gc.Session.IsDragging ? _gc.Session.ActivePairIndex : -1;
            if (pair < 0 || pair >= grid.Paths.Count || grid.Paths[pair].Nodes.Count == 0) { ClearDragLead(); return; }
            var head = grid.Paths[pair].Nodes[grid.Paths[pair].Nodes.Count - 1];
            Vector3 target = LeadTarget(head.r, head.c, pair, world);
            _leadTip = _dragLead ? Vector3.Lerp(_leadTip, target, LeadSmooth) : target;   // 平滑吸收触摸抖动
            _dragLead = true;
            RefreshLines();
        }
        public void ClearDragLead() { if (!_dragLead) return; _dragLead = false; RefreshLines(); }

        // 线尖目标：只沿「主轴」朝指尖伸出（消除垂直方向抖动），最多 1 格；
        // 回溯方向(自己的线)不伸，撞墙/别的线/别人端点只露一点（“顶住了”）。
        Vector3 LeadTarget(int hr, int hc, int pair, Vector3 finger)
        {
            Vector3 head = CellCenter(hr, hc);
            float dx = finger.x - head.x, dy = finger.y - head.y;
            int nr = hr, nc = hc; Vector3 dir;
            if (Mathf.Abs(dx) >= Mathf.Abs(dy)) { nc += dx >= 0f ? 1 : -1; dir = new Vector3(dx, 0f, 0f); }
            else { nr += dy >= 0f ? -1 : 1; dir = new Vector3(0f, dy, 0f); }   // 世界 +y = 上 = row-1
            float len = dir.magnitude;
            if (len < 0.0001f) return head;
            float cap = LeadCap(nr, nc, pair);
            if (cap <= 0f) return head;
            if (len > cap) dir *= cap / len;
            return head + dir;
        }

        float LeadCap(int r, int c, int pair)
        {
            var cell = _gc.Session.Grid.GetCell(r, c);
            float nudge = _cellSize * 0.22f;
            if (cell == null || cell.IsWall) return nudge;                                    // 墙
            if (cell.PathPairIndex == pair) return 0f;                                        // 自己的线（回溯方向）→ 不伸
            if (cell.PathPairIndex >= 0) return nudge;                                        // 别的线
            if (cell.HasEndpoint && cell.EndpointPairIndex != pair) return nudge;             // 别人的端点
            if (cell.RequiredPairIndex >= 0 && cell.RequiredPairIndex != pair) return nudge;  // 别人的必经格
            return _cellSize;                                                                 // 空格 / 自己的端点 → 伸满一格
        }

        // ── 引导提示：沿正确路线的虚线点 + 滑动的手指 emoji（玩家未画线时循环播放）──
        void BuildHint()
        {
            Clear(_hintRoot);
            _hintPts = null;
            if (_hintCo != null) { StopCoroutine(_hintCo); _hintCo = null; }
            var level = _gc.Session.Level;
            if (level == null || level.hint == null || level.hint.Count < 2) return;

            _hintPts = new List<Vector3>(level.hint.Count);
            foreach (var h in level.hint) _hintPts.Add(CellCenter(h.row, h.col));   // hint 是 [col,row]
            Color pc = level.pairs.Count > 0 ? Hex(level.pairs[0].colorHex) : new Color(0.3f, 0.25f, 0.18f);
            Color dotCol = pc; dotCol.a = 0.5f;

            float step = _cellSize * 0.26f, dotSize = _cellSize * 0.10f;
            for (int i = 0; i < _hintPts.Count - 1; i++)
            {
                Vector3 a = _hintPts[i], b = _hintPts[i + 1];
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / step));
                for (int k = 0; k <= n; k++)
                {
                    var dot = NewSprite(_hintRoot, "hdot", RuntimeSprites.Circle, 7);
                    dot.transform.position = Vector3.Lerp(a, b, (float)k / n);
                    dot.transform.localScale = Vector3.one * dotSize;
                    dot.color = dotCol;
                }
            }
            var fspr = EmojiSprites.GetByCode("1F446");
            var finger = NewSprite(_hintRoot, "finger", fspr, 21);
            float native = fspr != null ? fspr.bounds.size.x : 1f;
            float s = native > 0.0001f ? (EmojiFrac * _cellSize * 0.9f) / native : 1f;
            finger.transform.localScale = new Vector3(s, s, 1f);
            _hintCo = StartCoroutine(HintAnim(finger.transform));
        }

        IEnumerator HintAnim(Transform finger)
        {
            float total = 0f;
            for (int i = 0; i < _hintPts.Count - 1; i++) total += Vector3.Distance(_hintPts[i], _hintPts[i + 1]);
            var off = new Vector3(_cellSize * 0.18f, -_cellSize * 0.20f, 0f);   // 手指略偏右下，露出指尖
            while (true)
            {
                float dur = Mathf.Max(0.8f, total / (_cellSize * 1.6f));   // ~1.6 格/秒
                float t = 0f;
                while (t < dur) { t += Time.deltaTime; finger.position = PointAlong(Mathf.Clamp01(t / dur) * total) + off; yield return null; }
                finger.position = _hintPts[_hintPts.Count - 1] + off;
                yield return new WaitForSeconds(0.5f);
                finger.position = _hintPts[0] + off;
                yield return new WaitForSeconds(0.25f);
            }
        }

        Vector3 PointAlong(float d)
        {
            for (int i = 0; i < _hintPts.Count - 1; i++)
            {
                float seg = Vector3.Distance(_hintPts[i], _hintPts[i + 1]);
                if (d <= seg || i == _hintPts.Count - 2) return Vector3.Lerp(_hintPts[i], _hintPts[i + 1], seg > 0.0001f ? d / seg : 0f);
                d -= seg;
            }
            return _hintPts[_hintPts.Count - 1];
        }

        void UpdateHintVisibility()
        {
            if (_hintRoot == null || _hintPts == null) return;
            bool anyLine = false;
            var paths = _gc.Session.Grid.Paths;
            for (int i = 0; i < paths.Count; i++) if (paths[i].Nodes.Count > 0) { anyLine = true; break; }
            bool show = !anyLine && _gc.Session.State == GameState.Playing;
            if (_hintRoot.gameObject.activeSelf != show) _hintRoot.gameObject.SetActive(show);
        }

        void ComputeLayout()
        {
            float camH = cam.orthographicSize * 2f;
            float camW = camH * cam.aspect;
            // 引导关：棋盘更小、略偏下，给上方的教练气泡留位（贴近设计的紧凑小棋盘）
            bool tut = _gc != null && _gc.IsTutorial;
            float wFrac = tut ? 0.52f : playWidthFrac;
            float hFrac = tut ? 0.34f : playHeightFrac;
            float cyFrac = tut ? -0.12f : playCenterYFrac;   // 引导关棋盘放到中下部
            float playW = camW * wFrac;
            float playH = camH * hFrac;
            _cellSize = Mathf.Min(playW / _cols, playH / _rows);
            if (tut) _cellSize = Mathf.Min(_cellSize, camH * 0.11f);   // 限制格子最大尺寸，emoji 别太夸张
            float boardW = _cellSize * _cols, boardH = _cellSize * _rows;
            float cx = cam.transform.position.x;
            float cy = cam.transform.position.y + cyFrac * camH;
            _boardLeftX = cx - boardW * 0.5f;
            _boardTopY = cy + boardH * 0.5f;
        }

        public Vector3 CellCenter(int r, int c)
            => new Vector3(_boardLeftX + (c + 0.5f) * _cellSize, _boardTopY - (r + 0.5f) * _cellSize, 0f);

        public bool WorldToCell(Vector3 world, out int r, out int c)
        {
            c = Mathf.FloorToInt((world.x - _boardLeftX) / _cellSize);
            r = Mathf.FloorToInt((_boardTopY - world.y) / _cellSize);
            return r >= 0 && r < _rows && c >= 0 && c < _cols;
        }

        SpriteRenderer NewSprite(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sharedMaterial = _spriteMat; sr.sortingOrder = order;
            return sr;
        }

        static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) DestroyImmediate(t.GetChild(i).gameObject); }
        static Color Tint(Color pair) => Color.Lerp(CREAM, pair, 0.18f);
        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;
    }
}
