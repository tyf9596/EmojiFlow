using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using EmojiFlow.Core;

namespace EmojiFlow.Game
{
    /// <summary>Warm Cozy 完整 UI（Claude Design「Cozy Complete」9 屏）：
    /// 屏幕导航（Home / Level select / Settings / Game）+ 游戏内 HUD + 引导（一关一规则）+ 过关/失败面板。
    /// 代码构建 UGUI，全部挂在一个 Overlay Canvas 上；菜单是不透明全屏面板（盖住后面的棋盘），
    /// 进菜单时禁用 BoardInput。OpenMoji 图标用 EmojiSprites.GetByCode 加载。</summary>
    [RequireComponent(typeof(GameController))]
    public class UIController : MonoBehaviour
    {
        [SerializeField] private GameController gc;

        // ── cozy 色 ──
        static readonly Color INK = Hex("#51422F"), INK_MUTED = Hex("#A6997E");
        static readonly Color CARD = Hex("#FCF6E8"), CARD_BORDER = Hex("#EADFC4");
        static readonly Color TERRA = Hex("#E07A52"), TERRA_TEXT = Hex("#FFF7EC");
        static readonly Color PILL_BG = Hex("#F0E7D2"), PILL_TEXT = Hex("#6B5B43");
        static readonly Color CIRCLE_BG = Hex("#FFF9EC"), CIRCLE_RING = Hex("#E5D9BE"), CIRCLE_GLYPH = Hex("#8A7A62");
        static readonly Color MOVES_OUT = Hex("#C96B6B");
        static readonly Color DOT_EMPTY = Hex("#E0D3B6");
        static readonly Color PROG_TRACK = Hex("#E8DCC2"), PROG_FILL = Hex("#C6B690"), PROG_GOOD = Hex("#8FAE6E");
        static readonly Color OVERLAY = new Color(81 / 255f, 66 / 255f, 47 / 255f, 0.45f);
        static readonly Color HOME_BAR = Hex("#D9CDB2");
        static readonly Color SUBTITLE = Hex("#8A7A62");
        static readonly Color EP_BG = Hex("#F7EFDC"), EP_RING = Hex("#E0D3B6"), CREAM = Hex("#FCF6E8");
        static readonly Color SCREEN_BG = Hex("#F7F0E1");
        // 新增（Cozy Complete）
        static readonly Color SAGE = Hex("#8FAE6E"), SAGE_BORDER = Hex("#7C9A5E");
        static readonly Color TOGGLE_OFF = Hex("#E5D9BE"), TOGGLE_OFF_BORDER = Hex("#D8C9A8"), KNOB = Hex("#FFFEFA");
        static readonly Color LESSON_BG = Hex("#FCF0D8"), LESSON_BORDER = Hex("#EAD6A8"), LESSON_TEXT = Hex("#8A6B2E");
        static readonly Color COACH_BG = Hex("#FFF9EC");
        static readonly Color RESET_CLAY = Hex("#C08A7A"), VERSION_GRY = Hex("#B3A789");
        static readonly Color TILE_DONE = Hex("#FCF6E8"), TILE_LOCK = Hex("#EFE6D4"), LOCK_FG = Hex("#C9BCA0");
        static readonly Color MUSTARD = Hex("#E3A93C");
        static readonly string[] CONFETTI = { "#E3A93C", "#E07A52", "#8FAE6E", "#7C9EC9", "#B07BA6", "#C96B7E", "#6FAE8F" };

        // emoji 码点
        const string IC_GEAR = "2699", IC_STAR = "2B50", IC_SOUND = "1F50A", IC_MAP = "1F5FA", IC_GIFT = "1F381";
        const string IC_BULB = "1F4A1", IC_FOOT = "1F463", IC_VIBE = "1F4F3", IC_HAND = "1F91A", IC_GLOBE = "1F310";
        const string IC_CLOUD = "2601", IC_SCROLL = "1F4DC", IC_PALETTE = "1F3A8", IC_MUSIC = "1F3B5", IC_LOCK = "1F512";
        const string IC_BEE = "1F41D", IC_HONEY = "1F36F", IC_DOG = "1F436", IC_BONE = "1F9B4";

        Font _fontUI, _fontBody, _fontIcon;
        Canvas _canvas;
        BoardInput _input;

        // ── 屏幕 ──
        // 发布开关：未开发的 Daily 挑战在发布分支锁定（release 分支把此值改为 true）
        const bool DailyLocked = false;

        enum Screen { Home, LevelSelect, Settings, Game }
        Screen _screen = Screen.Home;
        GameObject _hudRoot, _homePanel, _settingsPanel, _levelPanel;

        // HUD refs
        Text _movesNum, _movesMax, _levelTitle, _levelSize, _hintBadge;
        RectTransform _dotsRow, _progFill;
        GameObject _movesRoot, _boosterRoot, _tutorialRoot, _hintBadgeRoot;
        Text _lessonText, _coachText;
        float _progTrackW = 300f;
        readonly List<Image> _dotOuter = new List<Image>();
        readonly List<Image> _dotInner = new List<Image>();

        // panels
        GameObject _winPanel, _failPanel;
        RectTransform _winBadges, _failPair;
        Text _winSub, _failSub;

        // home / level select refs
        Text _homeContinueSub, _solvedText;
        Image _homeSoundIcon;
        RectTransform _solvedBar; float _solvedBarW = 560f;
        Transform _levelContent;

        // settings toggles
        class ToggleRow { public string key; public bool def; public Image track, knob; }
        readonly List<ToggleRow> _toggles = new List<ToggleRow>();

        static readonly Vector2 top = new Vector2(0.5f, 1f), mid = new Vector2(0.5f, 0.5f), bot = new Vector2(0.5f, 0f);
        static readonly Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f);

        void Awake()
        {
            if (gc == null) gc = GetComponent<GameController>();
            _input = GetComponent<BoardInput>();
            _fontIcon = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // 符号字形(‹ ↻ ▶ ›)兜底
            _fontUI = Resources.Load<Font>("Fonts/Baloo2-Bold") ?? _fontIcon;     // Baloo 圆体：标题/数字/按钮
            _fontBody = Resources.Load<Font>("Fonts/DMSans-Regular") ?? _fontIcon; // DM Sans：副标题/正文
            EnsureEventSystem();
            BuildCanvas();
            BuildHud();
            BuildWin();
            BuildFail();
            BuildHome();
            BuildSettings();
            BuildLevelSelect();
        }

        void Start() => ShowScreen(Screen.Home);

        void OnEnable()
        {
            if (gc == null) gc = GetComponent<GameController>();
            gc.OnLevelLoaded += HandleLevelLoaded;
            gc.OnBoardChanged += UpdateHud;
            gc.OnWin += HandleWin;
            gc.OnLose += HandleLose;
        }
        void OnDisable()
        {
            if (gc == null) return;
            gc.OnLevelLoaded -= HandleLevelLoaded;
            gc.OnBoardChanged -= UpdateHud;
            gc.OnWin -= HandleWin;
            gc.OnLose -= HandleLose;
        }

        // ───────────────────────── 导航 ─────────────────────────
        void ShowScreen(Screen s)
        {
            _screen = s;
            bool game = s == Screen.Game;
            if (_hudRoot) _hudRoot.SetActive(game);
            if (_homePanel) _homePanel.SetActive(s == Screen.Home);
            if (_settingsPanel) _settingsPanel.SetActive(s == Screen.Settings);
            if (_levelPanel) _levelPanel.SetActive(s == Screen.LevelSelect);
            if (!game) { if (_winPanel) _winPanel.SetActive(false); if (_failPanel) _failPanel.SetActive(false); }
            if (_input) _input.enabled = game;

            if (s == Screen.Home) RefreshHome();
            else if (s == Screen.LevelSelect) RefreshLevelSelect();
            else if (s == Screen.Settings) RefreshSettings();
        }

        void GoGame() => ShowScreen(Screen.Game);
        void SkipTutorial() { gc.LoadLevel(3); ShowScreen(Screen.Game); }

        // ───────────────────────── 事件 ─────────────────────────
        void HandleLevelLoaded()
        {
            if (_winPanel) _winPanel.SetActive(false);
            if (_failPanel) _failPanel.SetActive(false);
            RebuildDots();
            _levelTitle.text = "Level " + (gc.CurrentLevel + 1);
            _levelSize.text = gc.Session.Grid.Cols + "×" + gc.Session.Grid.Rows;

            bool tut = gc.IsTutorial;
            if (_movesRoot) _movesRoot.SetActive(!tut);
            if (_boosterRoot) _boosterRoot.SetActive(!tut);
            if (_tutorialRoot) _tutorialRoot.SetActive(tut);
            if (tut)
            {
                int n = Mathf.Clamp(gc.CurrentLevel, 0, 1);
                _lessonText.text = "Lesson " + (n + 1) + " of 2";
                _coachText.text = n == 0 ? "Drag from the bee to its honey"
                                         : "Cover every tile — the line must fill all four squares";
            }
            UpdateHud();
        }

        void UpdateHud()
        {
            var s = gc.Session;
            _movesNum.text = s.MovesUsed.ToString();
            _movesNum.color = s.MovesUsed >= s.MaxMoves ? MOVES_OUT : INK;
            _movesMax.text = " / " + s.MaxMoves;
            for (int i = 0; i < _dotOuter.Count; i++)
            {
                bool connected = s.Grid.IsPairConnected(i);
                Color pc = Hex(s.Level.pairs[i].colorHex);
                _dotOuter[i].color = connected ? pc : DOT_EMPTY;
                _dotInner[i].color = connected ? pc : SCREEN_BG;
            }
            int nonWall = Mathf.Max(1, s.Grid.TotalNonWallCells());
            float pct = 1f - (float)s.Grid.CountEmptyCells() / nonWall;
            _progFill.sizeDelta = new Vector2(_progTrackW * Mathf.Clamp01(pct), _progFill.sizeDelta.y);
            var fillImg = _progFill.GetComponent<Image>();
            if (fillImg) fillImg.color = pct >= 0.999f ? PROG_GOOD : PROG_FILL;
            if (_hintBadge != null)
            {
                _hintBadge.text = gc.HintsLeft.ToString();
                if (_hintBadgeRoot) _hintBadgeRoot.SetActive(gc.HintsLeft > 0);
            }
        }

        void HandleWin()
        {
            if (_screen != Screen.Game) return;
            ClearChildren(_winBadges);
            var lvl = gc.Session.Level;
            for (int i = 0; i < lvl.pairs.Count && i < 8; i++)
            {
                var b = MkCircle(_winBadges, 46, Hex(lvl.pairs[i].colorHex));
                var chk = MkImg(Rt("c", b.rectTransform, mid, mid, mid, Vector2.zero, new Vector2(28, 28)), Color.white, false);
                chk.sprite = RuntimeSprites.Check; chk.type = Image.Type.Simple;
            }
            _winSub.text = gc.Session.MovesUsed + " of " + gc.Session.MaxMoves + " moves — lovely threading.";
            _winPanel.SetActive(true);
        }

        void HandleLose()
        {
            if (_screen != Screen.Game) return;
            ClearChildren(_failPair);
            var s = gc.Session; var lvl = s.Level;
            int idx = -1;
            for (int i = 0; i < lvl.pairs.Count; i++) if (!s.Grid.IsPairConnected(i)) { idx = i; break; }
            if (idx >= 0)
            {
                MkEpPreview(_failPair, new Vector2(-90, 0), lvl.pairs[idx].emojiA);
                for (int d = 0; d < 4; d++) { var dot = MkCircle(_failPair, 9, Hex("#C9BCA0")); dot.rectTransform.anchoredPosition = new Vector2(-34 + d * 22, 0); }
                MkEpPreview(_failPair, new Vector2(90, 0), lvl.pairs[idx].emojiB);
            }
            int nonWall = Mathf.Max(1, s.Grid.TotalNonWallCells());
            int filled = Mathf.RoundToInt(100f * (1f - (float)s.Grid.CountEmptyCells() / nonWall));
            _failSub.text = s.Lose == LoseReason.Moves
                ? filled + "% filled — keep threading, you were close."
                : "All pairs linked, but some cells are still empty.";
            _failPanel.SetActive(true);
        }

        // ───────────────────────── HUD ─────────────────────────
        void BuildCanvas()
        {
            var go = new GameObject("UICanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1080, 1920);
            sc.matchWidthOrHeight = 0.5f;
        }

        void BuildHud()
        {
            _hudRoot = Panel("HUD", new Color(0, 0, 0, 0));   // 透明：游戏中露出相机渲染的棋盘
            _hudRoot.GetComponent<Image>().raycastTarget = false; // ⚠️ 否则全屏透明图会让 BoardInput.IsOverUI 恒真，棋盘点不动
            var root = _hudRoot.transform;

            // 头部
            CircleBtn(root, topLeft, new Vector2(80, -100), "‹", () => ShowScreen(Screen.Home));
            _levelTitle = Txt("title", root, top, new Vector2(0, -90), new Vector2(560, 80), 64, INK, TextAnchor.MiddleCenter);
            _levelTitle.fontStyle = FontStyle.Bold;
            _levelSize = Txt("size", root, top, new Vector2(0, -156), new Vector2(560, 40), 34, INK_MUTED, TextAnchor.MiddleCenter);
            CircleBtnSprite(root, topRight, new Vector2(-80, -100), RuntimeSprites.Restart, CIRCLE_GLYPH, () => gc.RestartLevel());

            // 构建水印：确认设备上跑的是哪个构建（每次出测试包前手动 bump 标签）
            var btag = Txt("btag", root, bot, new Vector2(440, 16), new Vector2(280, 28), 20, INK_MUTED, TextAnchor.MiddleRight);
            btag.font = _fontBody; btag.text = "v" + Application.version + " flow-r3"; btag.raycastTarget = false;

            // Moves 区（引导关隐藏）
            _movesRoot = Rt("movesRoot", root, top, top, top, new Vector2(0, 0), new Vector2(1080, 200)).gameObject;
            var mr = _movesRoot.transform;
            var movesRow = Rt("moves", mr, top, top, top, new Vector2(0, -235), new Vector2(700, 90));
            var ml = Txt("mlabel", movesRow, mid, new Vector2(-120, 0), new Vector2(160, 60), 34, INK_MUTED, TextAnchor.MiddleRight); ml.text = "Moves";
            _movesNum = Txt("mnum", movesRow, mid, new Vector2(30, 2), new Vector2(120, 90), 80, INK, TextAnchor.MiddleCenter); _movesNum.fontStyle = FontStyle.Bold; _movesNum.text = "0";
            _movesMax = Txt("mmax", movesRow, mid, new Vector2(140, -4), new Vector2(160, 60), 46, INK_MUTED, TextAnchor.MiddleLeft); _movesMax.text = " / 14";
            _dotsRow = Rt("dots", mr, top, top, top, new Vector2(-160, -330), new Vector2(360, 30));
            var track = MkImg(Rt("ptrack", mr, top, top, top, new Vector2(120, -332), new Vector2(_progTrackW, 16)), PROG_TRACK, true);
            _progFill = Rt("pfill", track.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(_progTrackW * 0.5f, 16));
            MkImg(_progFill, PROG_FILL, true);

            // 引导区（一关一规则）：lesson chip + coach bubble + Skip
            _tutorialRoot = Rt("tutorialRoot", root, Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero).gameObject;
            var trt = (RectTransform)_tutorialRoot.transform; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            // lesson chip
            var chip = BorderedRoundRect(trt, top, new Vector2(0, -250), new Vector2(360, 84), LESSON_BG, LESSON_BORDER);
            EmojiImg(chip.transform, mid, new Vector2(-118, 0), 44, IC_BULB);
            _lessonText = Txt("lt", chip.transform, mid, new Vector2(28, 0), new Vector2(260, 70), 34, LESSON_TEXT, TextAnchor.MiddleCenter); _lessonText.font = _fontBody; _lessonText.fontStyle = FontStyle.Bold; _lessonText.text = "Lesson 1 of 3";
            // coach bubble
            var bubble = BorderedRoundRect(trt, top, new Vector2(0, -700), new Vector2(600, 190), COACH_BG, CARD_BORDER);
            _coachText = Txt("ct", bubble.transform, mid, Vector2.zero, new Vector2(520, 160), 38, INK, TextAnchor.MiddleCenter);
            _coachText.fontStyle = FontStyle.Bold; _coachText.horizontalOverflow = HorizontalWrapMode.Wrap;   // 不超框：自动换行
            _coachText.text = "Drag from the bee to its honey";
            var ptr = MkImg(Rt("ptr", bubble.transform, mid, mid, mid, new Vector2(0, -103), new Vector2(40, 40)), COACH_BG, false); ptr.transform.localEulerAngles = new Vector3(0, 0, 45);
            // skip
            var skip = Txt("skip", trt, bot, new Vector2(0, 150), new Vector2(420, 50), 34, VERSION_GRY, TextAnchor.MiddleCenter); skip.font = _fontBody; skip.fontStyle = FontStyle.Bold; skip.text = "Skip tutorial";
            AddButton(skip.gameObject, SkipTutorial);

            // 底部 booster（普通关）：+5 Moves + Hint(角标)
            _boosterRoot = Rt("boosterRoot", root, Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero).gameObject;
            var brt = (RectTransform)_boosterRoot.transform; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            BoosterPill(brt, new Vector2(-220, 175), IC_FOOT, "+5 Moves", false, () => gc.AddMoves(5));
            BoosterPill(brt, new Vector2(220, 175), IC_BULB, "Hint", true, () => gc.UseHint());

            // home 指示条（始终）
            MkImg(Rt("home", root, bot, bot, bot, new Vector2(0, 70), new Vector2(360, 14)), HOME_BAR, true);
        }

        void RebuildDots()
        {
            ClearChildren(_dotsRow); _dotOuter.Clear(); _dotInner.Clear();
            int n = gc.Session.Level.pairs.Count;
            float gap = 26f, total = (n - 1) * gap;
            for (int i = 0; i < n; i++)
            {
                var outer = MkCircle(_dotsRow, 24, DOT_EMPTY);
                outer.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + i * gap, 0);
                var inner = MkCircle(outer.transform, 15, SCREEN_BG);
                _dotOuter.Add(outer); _dotInner.Add(inner);
            }
        }

        // ───────────────────────── HOME ─────────────────────────
        void BuildHome()
        {
            _homePanel = Panel("HomePanel", SCREEN_BG);
            var root = _homePanel.transform;

            // 顶栏
            _homeSoundIcon = EmojiImg(IconCircleBtn(root, topRight, new Vector2(-90, -120), 112, () => ToggleSoundFromHome()).transform, mid, Vector2.zero, 56, IC_SOUND);
            IconCircleBtnEmoji(root, topLeft, new Vector2(90, -120), 112, IC_GEAR, () => ShowScreen(Screen.Settings), 0.5f);
            var coins = BorderedRoundRect(root, top, new Vector2(0, -120), new Vector2(250, 86), CIRCLE_BG, CIRCLE_RING);
            EmojiImg(coins.transform, mid, new Vector2(-66, 0), 44, IC_STAR);
            var coinTxt = Txt("coin", coins.transform, mid, new Vector2(26, 0), new Vector2(150, 70), 36, INK, TextAnchor.MiddleCenter); coinTxt.fontStyle = FontStyle.Bold; coinTxt.text = "1,240";

            // 标题 + 副标题
            var title = Txt("htitle", root, top, new Vector2(0, -470), new Vector2(940, 170), 132, INK, TextAnchor.MiddleCenter); title.fontStyle = FontStyle.Bold; title.text = "Emoji Flow";
            var sub = Txt("hsub", root, top, new Vector2(0, -610), new Vector2(900, 60), 38, INK_MUTED, TextAnchor.MiddleCenter); sub.font = _fontBody; sub.fontStyle = FontStyle.Bold; sub.text = "Link what belongs together";

            // hero（编织插画）
            BuildHero(root, new Vector2(0, -700), new Vector2(780, 540));

            // Continue
            var cont = BorderedRoundRect(root, bot, new Vector2(0, 360), new Vector2(900, 188), TERRA, TERRA);
            var pg = Txt("p", cont.transform, mid, new Vector2(-300, 0), new Vector2(90, 120), 56, TERRA_TEXT, TextAnchor.MiddleCenter); pg.text = "▶"; pg.font = _fontIcon;
            var ct = Txt("ct", cont.transform, mid, new Vector2(40, 20), new Vector2(560, 80), 56, TERRA_TEXT, TextAnchor.MiddleLeft); ct.fontStyle = FontStyle.Bold; ct.text = "Continue";
            _homeContinueSub = Txt("cs", cont.transform, mid, new Vector2(40, -42), new Vector2(560, 50), 32, TERRA_TEXT, TextAnchor.MiddleLeft); _homeContinueSub.font = _fontBody; _homeContinueSub.text = "Level 42";
            AddButton(cont.gameObject, GoGame);

            // Levels / Daily
            var lv = BorderedRoundRect(root, bot, new Vector2(-235, 188), new Vector2(430, 150), CIRCLE_BG, CIRCLE_RING);
            EmojiImg(lv.transform, mid, new Vector2(-100, 0), 48, IC_MAP);
            var lvt = Txt("lvt", lv.transform, mid, new Vector2(34, 0), new Vector2(220, 70), 38, PILL_TEXT, TextAnchor.MiddleCenter); lvt.fontStyle = FontStyle.Bold; lvt.text = "Levels";
            AddButton(lv.gameObject, () => ShowScreen(Screen.LevelSelect));
            var dy = BorderedRoundRect(root, bot, new Vector2(235, 188), new Vector2(430, 150), CIRCLE_BG, CIRCLE_RING);
            var dgift = EmojiImg(dy.transform, mid, new Vector2(-100, 0), 48, IC_GIFT);
            var dyt = Txt("dyt", dy.transform, mid, new Vector2(34, 0), new Vector2(220, 70), 38, PILL_TEXT, TextAnchor.MiddleCenter); dyt.fontStyle = FontStyle.Bold; dyt.text = "Daily";
            if (DailyLocked)
            {
                dgift.color = new Color(1f, 1f, 1f, 0.4f); dyt.color = LOCK_FG;       // 未开放：变灰，不可点
                EmojiImg(dy.transform, mid, new Vector2(150, 50), 32, IC_LOCK);       // 🔒 角标
            }
            else
            {
                var dot = MkCircle(dy.transform, 24, TERRA); dot.rectTransform.anchoredPosition = new Vector2(150, 56);  // 红点=有新内容（dev 占位）
            }

            MkImg(Rt("home", root, bot, bot, bot, new Vector2(0, 70), new Vector2(360, 14)), HOME_BAR, true);
        }

        void BuildHero(Transform parent, Vector2 pos, Vector2 size)
        {
            var hero = Rt("hero", parent, top, top, top, pos, size);
            BorderedRoundRect(hero, mid, Vector2.zero, size, CARD, CARD_BORDER);
            // 两条毛线弧（归一化控制点取自设计 SVG，280×190 viewbox）
            var topArc = RuntimeSprites.Yarn(new Vector2(0.157f, 0.242f), new Vector2(0.429f, 0.011f), new Vector2(0.600f, 0.505f), new Vector2(0.843f, 0.211f), 420, 280, 16f);
            var botArc = RuntimeSprites.Yarn(new Vector2(0.214f, 0.789f), new Vector2(0.429f, 0.632f), new Vector2(0.600f, 0.958f), new Vector2(0.829f, 0.789f), 420, 280, 16f);
            var a1 = MkImg(Rt("arcTop", hero, mid, mid, mid, Vector2.zero, size), MUSTARD, false); a1.sprite = topArc; a1.type = Image.Type.Simple;
            var a2 = MkImg(Rt("arcBot", hero, mid, mid, mid, Vector2.zero, size), SAGE, false); a2.sprite = botArc; a2.type = Image.Type.Simple;
            // 四个端点小圆
            HeroNode(hero, new Vector2(-276, 146), MUSTARD, Hex("#F9EFD9"), IC_BEE);
            HeroNode(hero, new Vector2(224, 162), MUSTARD, Hex("#F9EFD9"), IC_HONEY);
            HeroNode(hero, new Vector2(-234, -135), SAGE, Hex("#EDF0E0"), IC_DOG);
            HeroNode(hero, new Vector2(213, -135), SAGE, Hex("#EDF0E0"), IC_BONE);
        }

        void HeroNode(Transform parent, Vector2 pos, Color ring, Color cushion, string code)
        {
            var r = MkCircle(parent, 152, ring); r.rectTransform.anchoredPosition = pos;
            var f = MkCircle(parent, 138, cushion); f.rectTransform.anchoredPosition = pos;
            EmojiImg(f.transform, mid, Vector2.zero, 92, code);
        }

        void ToggleSoundFromHome()
        {
            bool now = !GameController.GetSetting(GameController.K_SFX, true);
            GameController.SetSetting(GameController.K_SFX, now);
            gc.ApplySettings();
            if (_homeSoundIcon) _homeSoundIcon.color = now ? Color.white : new Color(1, 1, 1, 0.35f);
            RefreshSettings();
        }

        void RefreshHome()
        {
            if (_homeContinueSub) _homeContinueSub.text = "Level " + (gc.CurrentLevel + 1);
            if (_homeSoundIcon) _homeSoundIcon.color = GameController.GetSetting(GameController.K_SFX, true) ? Color.white : new Color(1, 1, 1, 0.35f);
        }

        // ───────────────────────── SETTINGS ─────────────────────────
        void BuildSettings()
        {
            _settingsPanel = Panel("SettingsPanel", SCREEN_BG);
            var root = _settingsPanel.transform;
            CircleBtn(root, topLeft, new Vector2(80, -110), "‹", () => ShowScreen(Screen.Home));
            var t = Txt("st", root, top, new Vector2(0, -110), new Vector2(560, 80), 56, INK, TextAnchor.MiddleCenter); t.fontStyle = FontStyle.Bold; t.text = "Settings";

            float y = -250;
            // AUDIO & FEEL
            SectionLabel(root, y, "AUDIO & FEEL"); y -= 60;
            var c1 = Card2(root, y, 1000, 430); float ry = -75;
            ToggleRowUI(c1, ry, IC_SOUND, "Sound effects", null, GameController.K_SFX, true); ry -= 143;
            Divider(c1, ry + 71);
            ToggleRowUI(c1, ry, IC_MUSIC, "Music", null, GameController.K_MUSIC, true); ry -= 143;
            Divider(c1, ry + 71);
            ToggleRowUI(c1, ry, IC_VIBE, "Vibration", null, GameController.K_VIBE, true);
            y -= 490;

            // GAMEPLAY
            SectionLabel(root, y, "GAMEPLAY"); y -= 60;
            var c2 = Card2(root, y, 1000, 430); ry = -75;
            ToggleRowUI(c2, ry, IC_PALETTE, "Color-blind mode", "adds shapes to line colors", GameController.K_CB, true); ry -= 143;
            Divider(c2, ry + 71);
            ToggleRowUI(c2, ry, IC_HAND, "Left-handed dock", null, GameController.K_LH, false); ry -= 143;
            Divider(c2, ry + 71);
            NavRowUI(c2, ry, IC_GLOBE, "Language", "English");
            y -= 490;

            // ACCOUNT
            SectionLabel(root, y, "ACCOUNT"); y -= 60;
            var c3 = Card2(root, y, 1000, 287); ry = -75;
            NavRowUI(c3, ry, IC_CLOUD, "Restore purchases", null); ry -= 143;
            Divider(c3, ry + 71);
            NavRowUI(c3, ry, IC_SCROLL, "Privacy & Terms", null);

            // footer
            var reset = Txt("reset", root, bot, new Vector2(0, 150), new Vector2(500, 60), 38, RESET_CLAY, TextAnchor.MiddleCenter); reset.font = _fontBody; reset.fontStyle = FontStyle.Bold; reset.text = "Reset progress";
            AddButton(reset.gameObject, () => { gc.ResetProgress(); ShowScreen(Screen.Home); });
            var ver = Txt("ver", root, bot, new Vector2(0, 100), new Vector2(500, 40), 30, VERSION_GRY, TextAnchor.MiddleCenter); ver.font = _fontBody; ver.text = "Emoji Flow · v1.0.2";
            MkImg(Rt("home", root, bot, bot, bot, new Vector2(0, 40), new Vector2(360, 14)), HOME_BAR, true);
        }

        void ToggleRowUI(Transform card, float y, string code, string label, string subtitle, string key, bool def)
        {
            EmojiImg(card, top, new Vector2(-410, y), 52, code);
            var l = Txt("l", card, top, new Vector2(-65, y + (subtitle == null ? 0 : 16)), new Vector2(540, 60), 38, INK, TextAnchor.MiddleLeft); l.fontStyle = FontStyle.Bold; l.text = label;
            if (subtitle != null) { var sb = Txt("sb", card, top, new Vector2(-65, y - 24), new Vector2(540, 40), 28, INK_MUTED, TextAnchor.MiddleLeft); sb.font = _fontBody; sb.text = subtitle; }
            bool on = GameController.GetSetting(key, def);
            var track = RoundRect(card, top, new Vector2(390, y), new Vector2(104, 60), on ? SAGE : TOGGLE_OFF);
            var knob = MkCircle(track.transform, 48, KNOB); knob.rectTransform.anchoredPosition = new Vector2(on ? 22 : -22, 0);
            var tr = new ToggleRow { key = key, def = def, track = track, knob = knob };
            _toggles.Add(tr);
            AddButton(track.gameObject, () => FlipToggle(tr));
        }

        void FlipToggle(ToggleRow tr)
        {
            bool now = !GameController.GetSetting(tr.key, tr.def);
            GameController.SetSetting(tr.key, now);
            SetToggleVisual(tr, now);
            gc.ApplySettings();
        }

        void SetToggleVisual(ToggleRow tr, bool on)
        {
            tr.track.color = on ? SAGE : TOGGLE_OFF;
            tr.knob.rectTransform.anchoredPosition = new Vector2(on ? 22 : -22, 0);
        }

        void NavRowUI(Transform card, float y, string code, string label, string rightText)
        {
            EmojiImg(card, top, new Vector2(-410, y), 52, code);
            var l = Txt("l", card, top, new Vector2(-65, y), new Vector2(540, 60), 38, INK, TextAnchor.MiddleLeft); l.fontStyle = FontStyle.Bold; l.text = label;
            if (rightText != null) { var rt = Txt("r", card, top, new Vector2(300, y), new Vector2(200, 60), 34, INK_MUTED, TextAnchor.MiddleRight); rt.font = _fontBody; rt.text = rightText; }
            var chev = Txt("ch", card, top, new Vector2(430, y), new Vector2(50, 60), 44, LOCK_FG, TextAnchor.MiddleCenter); chev.font = _fontIcon; chev.text = "›";
        }

        void RefreshSettings()
        {
            foreach (var tr in _toggles) SetToggleVisual(tr, GameController.GetSetting(tr.key, tr.def));
        }

        // ───────────────────────── LEVEL SELECT ─────────────────────────
        void BuildLevelSelect()
        {
            _levelPanel = Panel("LevelSelectPanel", SCREEN_BG);
            var root = _levelPanel.transform;
            CircleBtn(root, topLeft, new Vector2(80, -110), "‹", () => ShowScreen(Screen.Home));
            var t = Txt("lt", root, top, new Vector2(0, -110), new Vector2(560, 80), 56, INK, TextAnchor.MiddleCenter); t.fontStyle = FontStyle.Bold; t.text = "Levels";

            // 进度卡
            var card = BorderedRoundRect(root, top, new Vector2(0, -240), new Vector2(1000, 110), CARD, CARD_BORDER);
            _solvedText = Txt("solved", card.transform, mid, new Vector2(-300, 0), new Vector2(360, 70), 36, INK, TextAnchor.MiddleLeft); _solvedText.fontStyle = FontStyle.Bold; _solvedText.text = "0 / 135";
            var barBg = MkImg(Rt("bar", card.transform, mid, mid, mid, new Vector2(120, 0), new Vector2(_solvedBarW, 18)), PROG_TRACK, true);
            _solvedBar = Rt("barfill", barBg.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(_solvedBarW * 0.3f, 18));
            MkImg(_solvedBar, SAGE, true);

            // 滚动网格
            var viewport = Rt("viewport", root, Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero);
            viewport.offsetMin = new Vector2(40, 120); viewport.offsetMax = new Vector2(-40, -340);
            var vpImg = viewport.gameObject.AddComponent<Image>(); vpImg.color = new Color(0, 0, 0, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 30;

            var content = Rt("content", viewport, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 0));
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(160, 160); grid.spacing = new Vector2(40, 40);
            grid.padding = new RectOffset(20, 20, 20, 20);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 5; grid.childAlignment = TextAnchor.UpperCenter;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content;
            _levelContent = content;

            MkImg(Rt("home", root, bot, bot, bot, new Vector2(0, 40), new Vector2(360, 14)), HOME_BAR, true);
        }

        void RefreshLevelSelect()
        {
            int total = gc.Repo.Count;
            int unlocked = Mathf.Clamp(gc.LoadUnlocked(), 0, Mathf.Max(0, total - 1));
            _solvedText.text = unlocked + " / " + total;
            _solvedBar.sizeDelta = new Vector2(_solvedBarW * (total > 0 ? (float)unlocked / total : 0), 18);

            ClearChildren(_levelContent);
            for (int n = 0; n < total; n++)
            {
                bool done = n < unlocked, cur = n == unlocked;
                Color bg = done ? TILE_DONE : (cur ? TERRA : TILE_LOCK);
                var tile = MkImg(Rt("L" + n, _levelContent, mid, mid, mid, Vector2.zero, new Vector2(160, 160)), bg, true);
                if (cur || done)
                {
                    var num = Txt("n", tile.transform, mid, Vector2.zero, new Vector2(160, 160), 52, cur ? TERRA_TEXT : INK, TextAnchor.MiddleCenter); num.fontStyle = FontStyle.Bold; num.text = (n + 1).ToString();
                }
                else
                {
                    EmojiImg(tile.transform, mid, Vector2.zero, 52, IC_LOCK).color = new Color(1, 1, 1, 0.5f);
                }
                if (done)
                {
                    var badge = MkCircle(tile.transform, 44, SAGE); badge.rectTransform.anchoredPosition = new Vector2(62, 62);
                    var chk = MkImg(Rt("c", badge.transform, mid, mid, mid, Vector2.zero, new Vector2(26, 26)), Color.white, false); chk.sprite = RuntimeSprites.Check; chk.type = Image.Type.Simple;
                }
                if (n <= unlocked)
                {
                    int idx = n;
                    AddButton(tile.gameObject, () => { gc.LoadLevel(idx); ShowScreen(Screen.Game); });
                }
            }
        }

        // ───────────────────────── 面板（过关/失败）─────────────────────────
        void BuildWin()
        {
            _winPanel = Overlay("WinPanel");
            MakeConfetti(_winPanel.transform);
            var card = Card(_winPanel.transform, 760, 640);
            _winBadges = Rt("badges", card, top, top, top, new Vector2(0, -54), new Vector2(640, 56));
            AddHorizontal(_winBadges, 16);
            var t = Txt("t", card, top, new Vector2(0, -150), new Vector2(680, 80), 64, INK, TextAnchor.MiddleCenter); t.text = "Level complete!"; t.fontStyle = FontStyle.Bold;
            _winSub = Txt("sub", card, top, new Vector2(0, -230), new Vector2(640, 60), 34, SUBTITLE, TextAnchor.MiddleCenter); _winSub.font = _fontBody;
            Pill(card, bot, new Vector2(0, 150), "Next level ›", TERRA, TERRA_TEXT, () => gc.NextLevel());
            var rep = Txt("replay", card, bot, new Vector2(34, 80), new Vector2(240, 50), 34, INK_MUTED, TextAnchor.MiddleCenter); rep.text = "Replay"; rep.font = _fontUI;
            var repIcon = MkImg(Rt("repIc", card, bot, bot, bot, new Vector2(-66, 102), new Vector2(38, 38)), INK_MUTED, false);
            repIcon.sprite = RuntimeSprites.Restart; repIcon.type = Image.Type.Simple; repIcon.preserveAspect = true;
            AddButton(rep.gameObject, () => gc.RestartLevel());
            _winPanel.SetActive(false);
        }

        void BuildFail()
        {
            _failPanel = Overlay("FailPanel");
            var card = Card(_failPanel.transform, 760, 660);
            _failPair = Rt("pair", card, top, top, top, new Vector2(0, -80), new Vector2(640, 110));
            var t = Txt("t", card, top, new Vector2(0, -180), new Vector2(680, 80), 64, INK, TextAnchor.MiddleCenter); t.text = "Out of moves"; t.fontStyle = FontStyle.Bold;
            _failSub = Txt("sub", card, top, new Vector2(0, -265), new Vector2(660, 90), 32, SUBTITLE, TextAnchor.UpperCenter); _failSub.font = _fontBody;
            // 主行动：+5 Moves & keep going（整宽 terracotta，不换行）
            var wide = WidePill(card, bot, new Vector2(0, 170), 660, "+5 Moves & keep going", IC_FOOT, TERRA, TERRA_TEXT, () => { gc.AddMoves(5); _failPanel.SetActive(false); });
            var again = Txt("again", card, bot, new Vector2(34, 90), new Vector2(320, 50), 34, INK_MUTED, TextAnchor.MiddleCenter); again.text = "Try again"; again.font = _fontUI;
            var againIcon = MkImg(Rt("againIc", card, bot, bot, bot, new Vector2(-92, 112), new Vector2(38, 38)), INK_MUTED, false);
            againIcon.sprite = RuntimeSprites.Restart; againIcon.type = Image.Type.Simple; againIcon.preserveAspect = true;
            AddButton(again.gameObject, () => gc.RestartLevel());
            _failPanel.SetActive(false);
        }

        void MakeConfetti(Transform parent)
        {
            var rng = new System.Random(42);
            for (int i = 0; i < 18; i++)
            {
                float x = (float)(rng.NextDouble() * 900 - 450);
                float y = (rng.Next(2) == 0 ? 1 : -1) * (float)(420 + rng.NextDouble() * 430);
                var rt = Rt("conf", parent, mid, mid, mid, new Vector2(x, y), new Vector2(i % 3 == 0 ? 16 : 14, i % 4 == 0 ? 16 : 28));
                var img = rt.gameObject.AddComponent<Image>();
                ColorUtility.TryParseHtmlString(CONFETTI[i % CONFETTI.Length], out var col); img.color = col;
                rt.localEulerAngles = new Vector3(0, 0, (float)(rng.NextDouble() * 80 - 40));
            }
        }

        // ───────────────────────── UGUI 小工具 ─────────────────────────
        GameObject Panel(string name, Color color)
        {
            var rt = Rt(name, _canvas.transform, Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>(); img.color = color;   // 不透明面板会拦截 UGUI 射线
            return rt.gameObject;
        }

        GameObject Overlay(string name)
        {
            var rt = Rt(name, _canvas.transform, Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>(); img.color = OVERLAY;
            return rt.gameObject;
        }

        RectTransform Card(Transform parent, float w, float h)
        {
            MkImg(Rt("cardBorder", parent, mid, mid, mid, Vector2.zero, new Vector2(w + 6, h + 6)), CARD_BORDER, true);
            var card = MkImg(Rt("card", parent, mid, mid, mid, Vector2.zero, new Vector2(w, h)), CARD, true);
            return card.rectTransform;
        }

        Image BorderedRoundRect(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color fill, Color border)
        {
            MkImg(Rt("brB", parent, anchor, anchor, anchor, pos, size + new Vector2(6, 6)), border, true);
            return MkImg(Rt("brF", parent, anchor, anchor, anchor, pos, size), fill, true);
        }

        Image RoundRect(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            return MkImg(Rt("rr", parent, anchor, anchor, anchor, pos, size), color, true);
        }

        void SectionLabel(Transform parent, float y, string text)
        {
            var t = Txt("sec", parent, top, new Vector2(-250, y), new Vector2(500, 40), 28, INK_MUTED, TextAnchor.MiddleLeft); t.font = _fontBody; t.fontStyle = FontStyle.Bold; t.text = text;
        }

        RectTransform Card2(Transform parent, float y, float w, float h)
        {
            var c = BorderedRoundRect(parent, top, new Vector2(0, y), new Vector2(w, h), CARD, CARD_BORDER);
            return c.rectTransform;
        }

        void Divider(Transform card, float y)
        {
            MkImg(Rt("div", card, top, top, top, new Vector2(0, y), new Vector2(960, 3)), Hex("#EFE6D2"), false);
        }

        Image EmojiImg(Transform parent, Vector2 anchor, Vector2 pos, float size, string code)
        {
            var rt = Rt("em", parent, anchor, anchor, anchor, pos, new Vector2(size, size));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = EmojiSprites.GetByCode(code); img.type = Image.Type.Simple; img.preserveAspect = true; img.raycastTarget = false;
            return img;
        }

        // 圆形按钮（emoji 图标在外部叠加；返回 bg 供叠图）
        Image IconCircleBtn(Transform parent, Vector2 anchor, Vector2 pos, float d, UnityEngine.Events.UnityAction onClick)
        {
            var ring = MkCircle(parent, d + 8, CIRCLE_RING); SetAnchor(ring.rectTransform, anchor, pos);
            var bg = MkCircle(parent, d, CIRCLE_BG); SetAnchor(bg.rectTransform, anchor, pos);
            AddButton(bg.gameObject, onClick);
            return bg;
        }

        void IconCircleBtnEmoji(Transform parent, Vector2 anchor, Vector2 pos, float d, string code, UnityEngine.Events.UnityAction onClick, float glyphFrac)
        {
            var bg = IconCircleBtn(parent, anchor, pos, d, onClick);
            EmojiImg(bg.transform, mid, Vector2.zero, d * glyphFrac, code);
        }

        void SetAnchor(RectTransform rt, Vector2 anchor, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos;
        }

        void BoosterPill(Transform parent, Vector2 pos, string code, string label, bool hintBadge, UnityEngine.Events.UnityAction onClick)
        {
            var bg = BorderedRoundRect(parent, bot, pos, new Vector2(380, 120), CIRCLE_BG, CIRCLE_RING);
            EmojiImg(bg.transform, mid, new Vector2(-110, 0), 56, code);
            var t = Txt("bl", bg.transform, mid, new Vector2(36, 0), new Vector2(240, 80), 40, INK, TextAnchor.MiddleCenter); t.fontStyle = FontStyle.Bold; t.text = label;
            AddButton(bg.gameObject, onClick);
            if (hintBadge)
            {
                _hintBadgeRoot = MkCircle(bg.transform, 44, SAGE).gameObject;
                ((RectTransform)_hintBadgeRoot.transform).anchoredPosition = new Vector2(168, 56);
                _hintBadge = Txt("hb", _hintBadgeRoot.transform, mid, Vector2.zero, new Vector2(44, 44), 28, TERRA_TEXT, TextAnchor.MiddleCenter); _hintBadge.fontStyle = FontStyle.Bold; _hintBadge.text = "3";
            }
        }

        Text WidePill(Transform parent, Vector2 anchor, Vector2 pos, float width, string label, string iconCode, Color bg, Color fg, UnityEngine.Events.UnityAction onClick)
        {
            var rr = RoundRect(parent, anchor, pos, new Vector2(width, 108), bg);
            EmojiImg(rr.transform, mid, new Vector2(-width * 0.5f + 70, 0), 48, iconCode);
            var t = Txt("wl", rr.transform, mid, new Vector2(30, 0), new Vector2(width - 120, 80), 40, fg, TextAnchor.MiddleCenter); t.fontStyle = FontStyle.Bold; t.text = label;
            AddButton(rr.gameObject, onClick);
            return t;
        }

        void MkEpPreview(Transform parent, Vector2 pos, string emoji)
        {
            MkCircle(parent, 96, EP_RING).rectTransform.anchoredPosition = pos;
            MkCircle(parent, 88, EP_BG).rectTransform.anchoredPosition = pos;
            var em = MkImg(Rt("em", parent, mid, mid, mid, pos, new Vector2(58, 58)), Color.white, false);
            em.sprite = EmojiSprites.Get(emoji); em.type = Image.Type.Simple; em.preserveAspect = true;
        }

        RectTransform Rt(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 piv, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = piv;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        Image MkImg(RectTransform rt, Color color, bool rounded)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;   // 装饰图默认不挡射线；按钮由 AddButton 再开启
            if (rounded) { img.sprite = RuntimeSprites.RoundedUI; img.type = Image.Type.Sliced; }
            return img;
        }

        Image MkCircle(Transform parent, float d, Color color)
        {
            var rt = Rt("circle", parent, mid, mid, mid, Vector2.zero, new Vector2(d, d));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = RuntimeSprites.Circle; img.type = Image.Type.Simple; img.color = color;
            img.raycastTarget = false;   // 同上
            return img;
        }

        Text Txt(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor align)
        {
            var rt = Rt(name, parent, anchor, anchor, anchor, pos, size);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = _fontUI; t.fontSize = fontSize; t.color = color; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        Image CircleBtn(Transform parent, Vector2 anchor, Vector2 pos, string glyph, UnityEngine.Events.UnityAction onClick)
        {
            var ring = MkCircle(parent, 116, CIRCLE_RING); SetAnchor(ring.rectTransform, anchor, pos);
            var bg = MkCircle(parent, 108, CIRCLE_BG); SetAnchor(bg.rectTransform, anchor, pos);
            var t = Txt("g", bg.transform, mid, Vector2.zero, new Vector2(108, 108), 56, CIRCLE_GLYPH, TextAnchor.MiddleCenter); t.text = glyph; t.fontStyle = FontStyle.Bold; t.font = _fontIcon;
            AddButton(bg.gameObject, onClick);
            return bg;
        }

        // 圆形按钮（图标用程序生成的 sprite，而非字体字形）——避免设备缺字形时图标空白（如 ↻）
        Image CircleBtnSprite(Transform parent, Vector2 anchor, Vector2 pos, Sprite icon, Color tint, UnityEngine.Events.UnityAction onClick)
        {
            var ring = MkCircle(parent, 116, CIRCLE_RING); SetAnchor(ring.rectTransform, anchor, pos);
            var bg = MkCircle(parent, 108, CIRCLE_BG); SetAnchor(bg.rectTransform, anchor, pos);
            var irt = Rt("ic", bg.transform, mid, mid, mid, Vector2.zero, new Vector2(56, 56));
            var img = irt.gameObject.AddComponent<Image>();
            img.sprite = icon; img.color = tint; img.type = Image.Type.Simple; img.preserveAspect = true; img.raycastTarget = false;
            AddButton(bg.gameObject, onClick);
            return bg;
        }

        Text Pill(Transform parent, Vector2 anchor, Vector2 pos, string label, Color bg, Color fg, UnityEngine.Events.UnityAction onClick)
        {
            var rt = Rt("pill", parent, anchor, anchor, anchor, pos, new Vector2(0, 130));
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = RuntimeSprites.RoundedUI; img.type = Image.Type.Sliced; img.color = bg;
            rt.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var hl = rt.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.padding = new RectOffset(48, 48, 0, 0); hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = true; hl.childControlHeight = true;
            var t = Txt("l", rt, mid, Vector2.zero, new Vector2(10, 130), 44, fg, TextAnchor.MiddleCenter); t.text = label; t.fontStyle = FontStyle.Bold;
            t.gameObject.AddComponent<LayoutElement>().minHeight = 130;
            AddButton(rt.gameObject, onClick);
            return t;
        }

        HorizontalLayoutGroup AddHorizontal(RectTransform rt, float spacing)
        {
            var hl = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = spacing; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = false; hl.childControlHeight = false;
            return hl;
        }

        static void AddButton(GameObject go, UnityEngine.Events.UnityAction onClick)
        {
            var g = go.GetComponent<Graphic>(); if (g) g.raycastTarget = true; // Text 或 Image 都能当点击区
            var btn = go.GetComponent<Button>(); if (btn == null) btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
            btn.onClick.AddListener(() => { if (Sfx.I != null) Sfx.I.UiTap(); });  // 放 ui_tap.mp3 即生效
        }

        void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        static void ClearChildren(Transform t) { if (t == null) return; for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }
        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;
    }
}
