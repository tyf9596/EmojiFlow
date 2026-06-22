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
        [SerializeField, Range(0.6f, 1f)] private float commitFrac = 0.95f;  // 指尖到达下一格中心(×格宽)才落子→无半格回弹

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

            // commit-at-center：指尖每越过「下一格中心」才落一格（沿主轴），中间用线尖桥接。
            // 半格回弹消失 → 不抖；快速拖动时循环多落几格补齐（每步仍由 GameSession 校验合法性）。
            float thresh = _view.CellSize * commitFrac;
            int guard = 0;
            while (_dragging && guard++ < 64)
            {
                Vector3 head = _view.CellCenter(_curR, _curC);
                float dx = world.x - head.x, dy = world.y - head.y;
                int nr = _curR, nc = _curC; float along;
                if (Mathf.Abs(dx) >= Mathf.Abs(dy)) { nc += dx >= 0f ? 1 : -1; along = Mathf.Abs(dx); }
                else { nr += dy >= 0f ? -1 : 1; along = Mathf.Abs(dy); }   // 世界 +y = 上 = row-1
                if (along < thresh) break;                                 // 还没到下一格中心 → 本帧不落子

                var res = _gc.ExtendTo(nr, nc);
                if (res == MoveResult.Extended || res == MoveResult.Backtracked) { _curR = nr; _curC = nc; }
                else if (res == MoveResult.CompletedPair) { _curR = nr; _curC = nc; _dragging = false; break; }
                else
                {
                    if (res == MoveResult.Blocked && _feedback != null) _feedback.OnBlocked();
                    break; // 受阻或无效：本帧停止逼近，等回到合法相邻格
                }
            }

            // 线尖每帧朝指尖（轴向锁定后）平滑推进，桥接到尚未落子的下一格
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
