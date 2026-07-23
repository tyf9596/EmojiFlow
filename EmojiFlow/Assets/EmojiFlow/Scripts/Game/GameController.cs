using System;
using UnityEngine;
using EmojiFlow.Core;

namespace EmojiFlow.Game
{
    /// <summary>游戏控制器（场景里的核心 MonoBehaviour）：拥有 LevelRepository + GameSession，
    /// 负责关卡加载、把语义输入转发给 Session、检测胜负切换、用 PlayerPrefs 持久化解锁进度。
    /// 视图/输入层（后续在 Unity 阶段搭）调用本类的 BeginAt/ExtendTo/EndDrag/ClearAt，并订阅事件刷新画面。
    /// 移植自原版 classicController.js 的进度/解锁逻辑（loadUnlocked/saveUnlocked/nextLevel 等）。</summary>
    public class GameController : MonoBehaviour
    {
        [Header("数据源（在 Inspector 拖入 Data/ 下的 JSON）")]
        [SerializeField] private TextAsset levelsJson;
        [SerializeField] private TextAsset conceptsJson;

        [Header("调试")]
        [Tooltip("-1 = 用存档的上次关卡；>=0 强制从该关开始")]
        [SerializeField] private int debugStartLevel = -1;

        const string UnlockKey = "emojiflow_unlocked";       // 最高已解锁关卡 index
        const string LastLevelKey = "emojiflow_last_level";   // 上次进入的关卡 index

        public LevelRepository Repo { get; } = new LevelRepository();
        public GameSession Session { get; } = new GameSession();
        public int CurrentLevel { get; private set; }
        public int HintsLeft { get; private set; }
        const int HintsPerLevel = 3;

        // 视图层订阅这些事件
        public event Action OnLevelLoaded;   // 关卡加载完成
        public event Action OnBoardChanged;  // 任意一步后棋盘有变化
        public event Action OnWin;
        public event Action OnLose;

        GameState _prevState = GameState.Playing;
        int _lastPair = -1;

        void Awake()
        {
            // 安卓默认锁 30fps → 连线/引导等 deltaTime 动画一顿一顿；锁到屏幕刷新率（至少 60）
            QualitySettings.vSyncCount = 0;
            var rr = Screen.currentResolution.refreshRateRatio;
            int hz = rr.denominator > 0 ? Mathf.RoundToInt((float)rr.numerator / rr.denominator) : 60;
            Application.targetFrameRate = Mathf.Max(60, hz);

            Repo.Load(levelsJson, conceptsJson);
            ApplySettings();
        }

        void Start()
        {
            int start = debugStartLevel >= 0 ? debugStartLevel : LoadLastLevel();
            LoadLevel(start);
        }

        // ── 关卡加载 / 进度 ──
        public void LoadLevel(int index)
        {
            if (Repo.Count == 0) return;
            index = Mathf.Clamp(index, 0, Repo.Count - 1);
            CurrentLevel = index;
            HintsLeft = HintsPerLevel;
            Session.LoadLevel(Repo.Get(index));
            if (IsTutorial) Session.AddMoves(900);   // 引导关无步数压力
            SaveLastLevel(index);
            _prevState = Session.State; // Playing
            OnLevelLoaded?.Invoke();
            OnBoardChanged?.Invoke();
        }

        public void RestartLevel() => LoadLevel(CurrentLevel);

        public void NextLevel()
        {
            int next = CurrentLevel + 1;
            if (next >= Repo.Count) { LoadLevel(CurrentLevel); return; } // 已是最后一关
            LoadLevel(next);
        }

        // ── 语义输入转发（视图层调用）──
        public bool BeginAt(int r, int c)
        {
            bool ok = Session.TryBeginAt(r, c);
            if (ok) _lastPair = Session.ActivePairIndex;
            OnBoardChanged?.Invoke();  // 总刷新：点已有线取消整条时 TryBeginAt 返回 false 但棋盘已变
            return ok;
        }

        /// <summary>+Move 道具：加步数。</summary>
        public void AddMoves(int n)
        {
            if (Session.State != GameState.Playing) return;
            Session.AddMoves(n);
            OnBoardChanged?.Invoke();
        }

        /// <summary>Hint：自动连通一对（限 HintsPerLevel 次）。</summary>
        public bool UseHint()
        {
            if (Session.State != GameState.Playing || HintsLeft <= 0) return false;
            if (!Session.SolveOnePair()) return false;
            HintsLeft--;
            OnBoardChanged?.Invoke();
            AfterStateMaybeChanged();
            return true;
        }

        /// <summary>撤销最近起手（有线）的那一对。</summary>
        public void UndoLast()
        {
            if (Session.State != GameState.Playing) return;
            int p = Session.IsDragging ? Session.ActivePairIndex : _lastPair;
            if (p < 0 || p >= Session.Grid.Paths.Count || Session.Grid.Paths[p].Nodes.Count == 0)
            {
                p = -1;
                for (int i = 0; i < Session.Grid.Paths.Count; i++)
                    if (Session.Grid.Paths[i].Nodes.Count > 0) p = i;
                if (p < 0) return;
            }
            Session.ClearPairLine(p);
            OnBoardChanged?.Invoke();
        }

        public MoveResult ExtendTo(int r, int c)
        {
            var res = Session.ExtendTo(r, c);
            if (res != MoveResult.None && res != MoveResult.Blocked) OnBoardChanged?.Invoke();
            if (res == MoveResult.CompletedPair) AfterStateMaybeChanged();
            return res;
        }

        public void EndDrag()
        {
            if (!Session.IsDragging) return;
            Session.EndDrag();
            OnBoardChanged?.Invoke();
            AfterStateMaybeChanged();
        }

        public bool ClearAt(int r, int c)
        {
            bool cleared = Session.ClearAt(r, c);
            if (cleared) { OnBoardChanged?.Invoke(); AfterStateMaybeChanged(); }
            return cleared;
        }

        void AfterStateMaybeChanged()
        {
            if (Session.State == _prevState) return;
            _prevState = Session.State;
            if (Session.State == GameState.Win)
            {
                UnlockNext();
                OnWin?.Invoke();
            }
            else if (Session.State == GameState.Lose)
            {
                OnLose?.Invoke();
            }
        }

        // ── PlayerPrefs 持久化（移植原版解锁制）──
        void UnlockNext()
        {
            int unlocked = LoadUnlocked();
            int next = Mathf.Min(CurrentLevel + 1, Repo.Count - 1);
            if (next > unlocked) PlayerPrefs.SetInt(UnlockKey, next);
            PlayerPrefs.Save();
        }

        public int LoadUnlocked() => PlayerPrefs.GetInt(UnlockKey, 0);

        int LoadLastLevel()
        {
            int n = PlayerPrefs.GetInt(LastLevelKey, 0);
            if (n < 0) return 0;
            if (n >= Repo.Count) return Repo.Count - 1;
            return n;
        }

        void SaveLastLevel(int index)
        {
            PlayerPrefs.SetInt(LastLevelKey, index);
            PlayerPrefs.Save();
        }

        // ── 引导 & 设置 ──
        const int TutorialLevels = 2;
        /// <summary>前 2 关是引导关（连接 / 填满）；第 3 关起进入正常游玩。</summary>
        public bool IsTutorial => CurrentLevel < TutorialLevels;

        public const string K_SFX = "ef_sfx", K_MUSIC = "ef_music", K_VIBE = "ef_vibe", K_CB = "ef_cb", K_LH = "ef_lh";

        public static bool GetSetting(string key, bool def) => PlayerPrefs.GetInt(key, def ? 1 : 0) != 0;
        public static void SetSetting(string key, bool on) { PlayerPrefs.SetInt(key, on ? 1 : 0); PlayerPrefs.Save(); }

        /// <summary>把设置开关推给运行时：音效静音 / 震动开关。</summary>
        public void ApplySettings()
        {
            Sfx.Muted = !GetSetting(K_SFX, true);
            Feedback.HapticsEnabled = GetSetting(K_VIBE, true);
            if (Sfx.I != null) Sfx.I.SetMusic(GetSetting(K_MUSIC, true));   // BGM 跟随「Music」开关
        }

        /// <summary>重置进度：解锁回到第 1 关并重载。</summary>
        public void ResetProgress()
        {
            PlayerPrefs.DeleteKey(UnlockKey);
            PlayerPrefs.DeleteKey(LastLevelKey);
            PlayerPrefs.Save();
            LoadLevel(0);
        }
    }
}
