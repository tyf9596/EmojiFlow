using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using EmojiFlow.Core;

namespace EmojiFlow.Game
{
    /// <summary>把指针（鼠标/触摸，新版 Input System 的 Pointer）转成格子操作驱动 GameController：
    /// 按下=起手或双击清线；拖动=逐格延伸（含跳格插值）；松开=收线。撞墙/撞错对触发 Feedback。</summary>
    [RequireComponent(typeof(GameController))]
    [RequireComponent(typeof(BoardView))]
    public class BoardInput : MonoBehaviour
    {
        [SerializeField] private Camera cam;
        [SerializeField] private float doubleTapSeconds = 0.3f;

        GameController _gc;
        BoardView _view;
        Feedback _feedback;

        bool _dragging;
        int _curR = -1, _curC = -1;       // 上次成功延伸到的格子
        int _lastDownR = -1, _lastDownC = -1;
        float _lastDownTime = -10f;

        void Awake()
        {
            _gc = GetComponent<GameController>();
            _view = GetComponent<BoardView>();
            _feedback = GetComponent<Feedback>();
            if (cam == null) cam = Camera.main;
        }

        void Update()
        {
            var p = Pointer.current;
            if (p == null) return;
            if (p.press.wasPressedThisFrame) OnDown(p.position.ReadValue());
            else if (_dragging && p.press.isPressed) OnDrag(p.position.ReadValue());
            else if (p.press.wasReleasedThisFrame) OnUp();
        }

        void OnDown(Vector2 screen)
        {
            if (IsOverUI()) return;
            if (!ScreenToCell(screen, out int r, out int c)) return;

            float now = Time.time;
            bool dbl = now - _lastDownTime < doubleTapSeconds && r == _lastDownR && c == _lastDownC;
            _lastDownTime = now; _lastDownR = r; _lastDownC = c;

            if (dbl && _gc.ClearAt(r, c)) { _dragging = false; return; }

            if (_gc.BeginAt(r, c)) { _dragging = true; _curR = r; _curC = c; if (Sfx.I != null) Sfx.I.Tap(); }
        }

        void OnDrag(Vector2 screen)
        {
            Vector3 world = ScreenToWorld(screen);

            // 从当前格逐格逼近指尖所在格，填补快速拖动跳过的格子（每步仍由 GameSession 校验合法性）
            if (_view.WorldToCell(world, out int r, out int c))
            {
                int guard = 0;
                while ((_curR != r || _curC != c) && guard++ < 64)
                {
                    int nr = _curR, nc = _curC;
                    if (Mathf.Abs(r - _curR) >= Mathf.Abs(c - _curC)) nr += r > _curR ? 1 : -1;
                    else nc += c > _curC ? 1 : -1;

                    var res = _gc.ExtendTo(nr, nc);
                    if (res == MoveResult.Extended || res == MoveResult.Backtracked) { _curR = nr; _curC = nc; }
                    else if (res == MoveResult.CompletedPair) { _curR = nr; _curC = nc; _dragging = false; break; }
                    else
                    {
                        if (res == MoveResult.Blocked && _feedback != null) _feedback.OnBlocked();
                        break; // 受阻或无效：本帧停止逼近，等回到合法相邻格
                    }
                }
            }

            // 线尖每帧朝指尖延伸（即使本帧没跨格），消除"线滞后于手指"的延迟感
            if (_dragging) _view.SetDragLead(world); else _view.ClearDragLead();
        }

        void OnUp()
        {
            if (_dragging) _gc.EndDrag();
            _dragging = false;
            _view.ClearDragLead();
        }

        Vector3 ScreenToWorld(Vector2 screen)
        {
            if (cam == null) cam = Camera.main;
            float z = -cam.transform.position.z;
            return cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, z));
        }

        bool ScreenToCell(Vector2 screen, out int r, out int c)
            => _view.WorldToCell(ScreenToWorld(screen), out r, out c);

        static bool IsOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
