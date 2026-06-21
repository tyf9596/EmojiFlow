using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EmojiFlow.Game
{
    /// <summary>手感反馈：撞墙/撞错对 → 棋盘抖动 + 震动；通关 → 彩色烟花 + 震动。
    /// BoardInput 在 Blocked 时调 OnBlocked()；OnWin 由本类订阅 GameController。</summary>
    [RequireComponent(typeof(GameController))]
    public class Feedback : MonoBehaviour
    {
        [SerializeField] private Camera cam;

        /// <summary>设置里的「震动」开关：false=不震动。</summary>
        public static bool HapticsEnabled = true;

        GameController _gc;
        BoardView _view;
        Transform _board;
        Vector3 _basePos;
        Coroutine _shake;
        Material _mat;
        float _lastVibrate = -1f;

        static readonly Color[] FxColors = MakeFx();
        static Color[] MakeFx()
        {
            string[] hx = { "#E3A93C", "#E07A52", "#8FAE6E", "#7C9EC9", "#B07BA6", "#C96B7E", "#6FAE8F" };
            var a = new Color[hx.Length];
            for (int i = 0; i < hx.Length; i++) ColorUtility.TryParseHtmlString(hx[i], out a[i]);
            return a;
        }

        void Awake()
        {
            _gc = GetComponent<GameController>();
            _view = GetComponent<BoardView>();
            _board = transform;
            _basePos = _board.localPosition;
            if (cam == null) cam = Camera.main;
            var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            _mat = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
        }

        void OnEnable() { if (_gc == null) _gc = GetComponent<GameController>(); _gc.OnWin += Celebrate; _gc.OnLose += PlayLose; }
        void OnDisable() { if (_gc != null) { _gc.OnWin -= Celebrate; _gc.OnLose -= PlayLose; } }

        void PlayLose() { if (Sfx.I != null) Sfx.I.Lose(); }

        // ── 撞击 ──
        public void OnBlocked()
        {
            float mag = (_view != null ? _view.CellSize : 1f) * 0.22f;
            if (_shake != null) StopCoroutine(_shake);
            _shake = StartCoroutine(ShakeCo(0.14f, mag));
            Vibrate();
            if (Sfx.I != null) Sfx.I.Error();
        }

        IEnumerator ShakeCo(float dur, float mag)
        {
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float damp = 1f - t / dur;
                Vector2 o = Random.insideUnitCircle * mag * damp;
                _board.localPosition = _basePos + new Vector3(o.x, o.y, 0f);
                yield return null;
            }
            _board.localPosition = _basePos;
            _shake = null;
        }

        // ── 通关烟花 ──
        public void Celebrate()
        {
            Vibrate();
            if (Sfx.I != null) Sfx.I.Win();
            StartCoroutine(Fireworks());
        }

        IEnumerator Fireworks()
        {
            if (cam == null) cam = Camera.main;
            var center = new Vector3(cam.transform.position.x, cam.transform.position.y + 1.5f, 0f);
            int n = 64;
            var parts = new List<Transform>(n);
            var vels = new List<Vector2>(n);
            var srs = new List<SpriteRenderer>(n);

            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("fx");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = RuntimeSprites.Circle;
                sr.sharedMaterial = _mat;
                sr.sortingOrder = 100;
                sr.color = FxColors[Random.Range(0, FxColors.Length)];
                go.transform.position = center + (Vector3)(Random.insideUnitCircle * 0.4f);
                go.transform.localScale = Vector3.one * Random.Range(0.12f, 0.28f);
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float spd = Random.Range(2.5f, 7f);
                vels.Add(new Vector2(Mathf.Cos(ang) * spd, Mathf.Abs(Mathf.Sin(ang)) * spd + 2f));
                parts.Add(go.transform); srs.Add(sr);
            }

            float t = 0f, dur = 1.3f;
            while (t < dur)
            {
                float dt = Time.deltaTime; t += dt;
                float a = Mathf.Clamp01(1f - t / dur);
                for (int i = 0; i < parts.Count; i++)
                {
                    var v = vels[i]; v.y -= 9.8f * 0.45f * dt; vels[i] = v;
                    parts[i].position += (Vector3)(v * dt);
                    var c = srs[i].color; c.a = a; srs[i].color = c;
                }
                yield return null;
            }
            for (int i = 0; i < parts.Count; i++) if (parts[i]) Destroy(parts[i].gameObject);
        }

        void Vibrate()
        {
            if (!HapticsEnabled) return;
            if (Time.unscaledTime - _lastVibrate < 0.15f) return;
            _lastVibrate = Time.unscaledTime;
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }
    }
}
