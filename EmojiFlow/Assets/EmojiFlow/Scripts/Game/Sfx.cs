using UnityEngine;

namespace EmojiFlow.Game
{
    /// <summary>音效：优先加载 Resources/Audio/&lt;name&gt;（用户素材，wav/ogg/mp3 皆可），缺则回退程序化合成。
    /// SFX 走 _src（受「音效」开关 Muted）；BGM 走 _music（循环，受设置里的「Music」开关）。Sfx.I 全局访问。
    /// 现有素材：tap / blocked(=error) / win / bgm_play；connect 仍程序合成（未提供）。
    /// 预留：lose / ui_tap —— 放进 Resources/Audio 同名文件即自动生效。</summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        public static bool Muted;   // 「音效」开关：true=静音（不影响 BGM）
        const int SR = 44100;

        AudioSource _src, _music;
        AudioClip _connect, _win, _error, _tap, _lose, _uiTap, _bgm;

        void Awake()
        {
            I = this;
            // 场景没有 AudioListener 就什么都听不到（也不会真正 Play）——确保有一个
            if (FindFirstObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false; _src.spatialBlend = 0f;
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false; _music.spatialBlend = 0f; _music.loop = true; _music.volume = 0.35f;

            // 真实素材优先，缺则程序合成兜底
            _tap     = Load("tap",     () => Chord("tap", 0.05f, 0.16f, new[] { 1150f }, new[] { 1f }, 40f));
            _connect = Load("connect", () => Chord("connect", 0.30f, 0.35f, new[] { 880f, 1320f }, new[] { 1f, 0.55f }, 9f));
            _win     = Load("win",     () => Arp("win", new[] { 523f, 659f, 784f, 1047f }, 0.13f, 0.30f));
            _error   = Load("blocked", () => Chord("error", 0.18f, 0.30f, new[] { 150f, 98f }, new[] { 1f, 0.5f }, 13f));
            _lose    = Resources.Load<AudioClip>("Audio/lose");     // 无文件则静默
            _uiTap   = Resources.Load<AudioClip>("Audio/ui_tap");   // 无文件则静默
            _bgm     = Resources.Load<AudioClip>("Audio/bgm_play");

            // 从存档同步开关（不依赖组件 Awake 顺序）
            Muted = !GameController.GetSetting(GameController.K_SFX, true);
            SetMusic(GameController.GetSetting(GameController.K_MUSIC, true));
        }

        static AudioClip Load(string name, System.Func<AudioClip> fallback)
        {
            var c = Resources.Load<AudioClip>("Audio/" + name);
            return c != null ? c : fallback();
        }

        public void Connect() => Play(_connect);
        public void Win() => Play(_win);
        public void Error() => Play(_error);
        public void Tap() => Play(_tap);
        public void Lose() => Play(_lose);
        public void UiTap() => Play(_uiTap);
        void Play(AudioClip c) { if (_src && !Muted && c) _src.PlayOneShot(c); }

        /// <summary>BGM 开关（设置里的「Music」）。on 且有素材→循环播放；off→停。</summary>
        public void SetMusic(bool on)
        {
            if (_music == null) return;
            if (on && _bgm != null) { _music.clip = _bgm; if (!_music.isPlaying) _music.Play(); }
            else _music.Stop();
        }

        // ── 程序合成兜底（无素材时使用）──
        // 多正弦叠加 + 起音渐入 + 指数衰减
        static AudioClip Chord(string name, float dur, float vol, float[] freqs, float[] amps, float decay)
        {
            int n = Mathf.Max(1, (int)(SR * dur));
            var data = new float[n];
            const float atk = 0.004f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float env = t < atk ? t / atk : Mathf.Exp(-(t - atk) * decay);
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++) s += amps[k] * Mathf.Sin(2f * Mathf.PI * freqs[k] * t);
                data[i] = Mathf.Clamp(s / freqs.Length * env * vol, -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        // 依次播放的琶音
        static AudioClip Arp(string name, float[] freqs, float noteDur, float vol)
        {
            int per = Mathf.Max(1, (int)(SR * noteDur));
            int n = per * freqs.Length;
            var data = new float[n];
            const float atk = 0.005f;
            for (int k = 0; k < freqs.Length; k++)
                for (int i = 0; i < per; i++)
                {
                    float t = (float)i / SR;
                    float env = t < atk ? t / atk : Mathf.Exp(-(t - atk) * 6.5f);
                    data[k * per + i] = Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * env * vol;
                }
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
