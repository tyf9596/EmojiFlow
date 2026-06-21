using UnityEngine;

namespace EmojiFlow.Game
{
    /// <summary>运行时程序化生成的白色 sprite（可 tint）：圆角方格、实心圆。
    /// 省掉额外美术资源；按 1 世界单位大小生成，BoardView 再按格子尺寸缩放。</summary>
    public static class RuntimeSprites
    {
        static Sprite _roundedCell;
        static Sprite _roundedSoft;
        static Sprite _circle;
        static Sprite _check;

        public static Sprite RoundedCell   // 格子（圆角 0.25）
        {
            get { if (_roundedCell == null) _roundedCell = MakeRoundedRect(128, 0.25f); return _roundedCell; }
        }

        public static Sprite RoundedSoft   // 软圆角卡片/底板（圆角 0.08）
        {
            get { if (_roundedSoft == null) _roundedSoft = MakeRoundedRect(128, 0.08f); return _roundedSoft; }
        }

        public static Sprite Circle
        {
            get { if (_circle == null) _circle = MakeCircle(128); return _circle; }
        }

        public static Sprite Check         // 白色对勾（用于 ✓ 徽章）
        {
            get { if (_check == null) _check = MakeCheck(128); return _check; }
        }

        static Sprite _stone;
        public static Sprite Stone         // 石头格：圆角 + 柏林噪声斑驳（自带颜色，用 color=white）
        {
            get { if (_stone == null) _stone = MakeStone(128); return _stone; }
        }

        static Sprite _roundedUI;
        public static Sprite RoundedUI     // 9-slice 圆角（UGUI Image type=Sliced：胶囊/卡片/进度条）
        {
            get { if (_roundedUI == null) _roundedUI = MakeRoundedSlice(64, 22); return _roundedUI; }
        }

        static Sprite MakeRoundedSlice(int size, int cornerPx)
        {
            var tex = NewTex(size);
            float half = size * 0.5f;
            float r = cornerPx;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - r), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - r), 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - dist));
                }
            tex.SetPixels(px); tex.Apply();
            var border = new Vector4(cornerPx, cornerPx, cornerPx, cornerPx);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static Sprite MakeRoundedRect(int size, float cornerFrac)
        {
            var tex = NewTex(size);
            float half = size * 0.5f;
            float r = size * cornerFrac;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - r), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - r), 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;   // <0 inside
                    float a = Mathf.Clamp01(0.5f - dist);             // 1px AA
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            return Finish(tex, px, size);
        }

        static Sprite MakeCircle(int size)
        {
            var tex = NewTex(size);
            float c = size * 0.5f;
            float radius = size * 0.5f - 1f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c)) - radius;
                    float a = Mathf.Clamp01(0.5f - dist);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            return Finish(tex, px, size);
        }

        static Sprite MakeCheck(int size)
        {
            // 两段线构成 ✓：A→B→C，描粗 + 抗锯齿
            var tex = NewTex(size);
            var px = new Color[size * size];
            // 接点 B 在下方（低 y），左臂 A 中、右臂 C 高 → 正立的 ✓
            Vector2 A = new Vector2(0.24f, 0.50f) * size;
            Vector2 B = new Vector2(0.42f, 0.32f) * size;
            Vector2 C = new Vector2(0.78f, 0.70f) * size;
            float th = size * 0.10f; // 半宽
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(SegDist(p, A, B), SegDist(p, B, C));
                    float a = Mathf.Clamp01(th - d + 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            return Finish(tex, px, size);
        }

        static Sprite MakeStone(int size)
        {
            var tex = NewTex(size);
            float half = size * 0.5f, r = size * 0.25f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - r), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - r), 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float a = Mathf.Clamp01(0.5f - dist);

                    float n = Mathf.PerlinNoise(x * 0.055f, y * 0.055f);            // 大块明暗
                    float n2 = Mathf.PerlinNoise(x * 0.17f + 7f, y * 0.17f + 7f);   // 细颗粒
                    float shade = 0.86f + 0.26f * n - 0.12f * n2;
                    if (n2 > 0.74f) shade *= 0.82f;   // 深色斑点
                    if (n2 < 0.16f) shade *= 1.07f;   // 浅色高光
                    // 暖灰石色基准 ~#ADA087
                    px[y * size + x] = new Color(0.68f * shade, 0.63f * shade, 0.53f * shade, a);
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Vector2.Dot(ab, ab));
            return Vector2.Distance(p, a + ab * t);
        }

        static Texture2D NewTex(int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        static Sprite Finish(Texture2D tex, Color[] px, int size)
        {
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        /// <summary>烘焙一条三次贝塞尔「毛线」描边为白色 alpha sprite（用 Image.color 染色）。
        /// 控制点归一化 [0,1]，y 轴向下（与 SVG 一致）；按 w×h 像素烘焙。用于 Home hero 编织插画。</summary>
        public static Sprite Yarn(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int w, int h, float thickPx)
        {
            var tex = NewTexWH(w, h);
            const int N = 160;
            var pts = new Vector2[N + 1];
            for (int i = 0; i <= N; i++)
            {
                var b = Bezier(p0, p1, p2, p3, (float)i / N);
                pts[i] = new Vector2(b.x * w, b.y * h);   // 归一化 → 像素（顶向下）
            }
            var px = new Color[w * h];
            float half = thickPx * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(x + 0.5f, h - (y + 0.5f)); // 纹理行(下起) → 顶向下坐标
                    float d = float.MaxValue;
                    for (int i = 0; i < N; i++) d = Mathf.Min(d, SegDist(p, pts[i], pts[i + 1]));
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(half - d + 0.5f));
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        static Texture2D NewTexWH(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }
    }
}
