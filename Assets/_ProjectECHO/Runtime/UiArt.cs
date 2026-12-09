using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Sprite UI vẽ bằng code (khung vát góc, vòng, sao, icon) theo bản mockup UI. Dự án chưa có art UI nên mọi hình đều
    /// trắng và được tô màu qua Image.color; thay bằng sprite thật chỉ cần đổi các thuộc tính ở đây.
    /// </summary>
    internal static class UiArt
    {
        private const int IconSize = 128;
        private static readonly Dictionary<string, Sprite> Cache = new();

        /// <summary>Khối đặc vát 4 góc (9-slice, góc vát 14 px ở pixelsPerUnitMultiplier = 1).</summary>
        public static Sprite Panel => Get("panel", () => Chamfer(64, 14, 0), new Vector4(22, 22, 22, 22));
        /// <summary>Viền 2 px của <see cref="Panel"/>.</summary>
        public static Sprite Frame => Get("frame", () => Chamfer(64, 14, 2.2f), new Vector4(22, 22, 22, 22));
        /// <summary>Quầng sáng mờ quanh khung vát, rộng hơn khung 24 px mỗi cạnh.</summary>
        public static Sprite Glow => Get("glow", ChamferGlow, new Vector4(46, 46, 46, 46));
        /// <summary>Viền màn hình đỏ phát sáng vào trong (Hunter Lv.4 / Lockdown).</summary>
        public static Sprite EdgeGlow => Get("edge", EdgeTexture, new Vector4(31, 31, 31, 31));
        public static Sprite Grid => Get("grid", GridTexture, Vector4.zero);
        public static Sprite Gradient => Get("gradient", GradientTexture, Vector4.zero);
        /// <summary>Trắng, alpha giảm dần từ trái (1) sang phải (0): làm mờ mép ảnh minh họa vào nền thẻ.</summary>
        public static Sprite Fade => Get("fade", FadeTexture, Vector4.zero);
        public static Sprite Disc => Icon("disc");
        public static Sprite Ring => Icon("ring");
        public static Sprite ThickRing => Icon("thick-ring");
        public static Sprite Cone => Icon("cone");

        public static Sprite Icon(string name) => Get("icon:" + name, () => Paint(name), Vector4.zero);

        private static Sprite Get(string key, Func<Texture2D> create, Vector4 border)
        {
            if (Cache.TryGetValue(key, out var sprite) && sprite != null) return sprite;
            var texture = create();
            texture.name = "UI " + key;
            texture.wrapMode = key == "grid" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f, 100, 0,
                SpriteMeshType.FullRect, border);
            sprite.name = texture.name;
            Cache[key] = sprite;
            return sprite;
        }

        private static Texture2D Texture(int width, int height, Func<float, float, float> alpha)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255));
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>SDF hình chữ nhật vát góc, đơn vị pixel, âm ở trong.</summary>
        private static float ChamferDistance(float x, float y, float size, float inset, float cut)
        {
            float h = size * 0.5f - inset;
            float px = Mathf.Abs(x - size * 0.5f), py = Mathf.Abs(y - size * 0.5f);
            return Mathf.Max(Mathf.Max(px - h, py - h), (px + py - (2 * h - cut)) * 0.70710678f);
        }

        private static Texture2D Chamfer(int size, float cut, float stroke) => Texture(size, size, (x, y) =>
        {
            float d = ChamferDistance(x, y, size, 1, cut);
            return stroke <= 0 ? 0.5f - d : 0.5f - (Mathf.Abs(d + stroke * 0.5f) - stroke * 0.5f);
        });

        private static Texture2D ChamferGlow() => Texture(112, 112, (x, y) =>
        {
            float d = ChamferDistance(x, y, 112, 25, 14);
            return d <= 0 ? 0 : Mathf.Pow(Mathf.Clamp01(1 - d / 24), 2.2f) * 0.85f;
        });

        private static Texture2D EdgeTexture() => Texture(64, 64, (x, y) =>
        {
            float edge = Mathf.Min(Mathf.Min(x, 64 - x), Mathf.Min(y, 64 - y));
            return edge < 3 ? 1 : Mathf.Exp(-(edge - 3) / 7f) * 0.55f;
        });

        private static Texture2D GridTexture() => Texture(64, 64, (x, y) => x < 1 || y < 1 ? 1 : 0);

        private static Texture2D GradientTexture()
        {
            var texture = new Texture2D(64, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var from = new Color(1, 0.86f, 0.28f);
            var to = new Color(1, 0.48f, 0.08f);
            for (int x = 0; x < 64; x++)
            for (int y = 0; y < 4; y++)
                texture.SetPixel(x, y, Color.Lerp(from, to, x / 63f));
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D FadeTexture()
        {
            var texture = new Texture2D(64, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++)
            for (int y = 0; y < 4; y++)
                texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(1, 0, x / 63f)));
            texture.Apply(false, true);
            return texture;
        }

        // ---------------------------------------------------------------- Icon: hợp các SDF trong toạ độ 0..1 (y lên trên).

        private sealed class Painter
        {
            public readonly float[] alpha = new float[IconSize * IconSize];

            private void Apply(Func<Vector2, float> sdf, bool cut)
            {
                for (int y = 0; y < IconSize; y++)
                for (int x = 0; x < IconSize; x++)
                {
                    var p = new Vector2((x + 0.5f) / IconSize, (y + 0.5f) / IconSize);
                    float coverage = Mathf.Clamp01(0.5f - sdf(p) * IconSize);
                    int i = y * IconSize + x;
                    alpha[i] = cut ? Mathf.Min(alpha[i], 1 - coverage) : Mathf.Max(alpha[i], coverage);
                }
            }

            public Painter Add(Func<Vector2, float> sdf) { Apply(sdf, false); return this; }
            public Painter Cut(Func<Vector2, float> sdf) { Apply(sdf, true); return this; }
            public Painter Disc(float x, float y, float r) => Add(p => (p - new Vector2(x, y)).magnitude - r);
            public Painter Ring(float x, float y, float r, float w) => Add(p => Mathf.Abs((p - new Vector2(x, y)).magnitude - r) - w * 0.5f);
            public Painter Line(float ax, float ay, float bx, float by, float w) => Add(p => Segment(p, new Vector2(ax, ay), new Vector2(bx, by)) - w * 0.5f);
            public Painter Fill(params float[] xy) { var v = Points(xy); return Add(p => Polygon(p, v)); }
            public Painter Outline(float w, params float[] xy) { var v = Points(xy); return Add(p => Mathf.Abs(Polygon(p, v)) - w * 0.5f); }
            public Painter CutFill(params float[] xy) { var v = Points(xy); return Cut(p => Polygon(p, v)); }
            public Painter Box(float x, float y, float hw, float hh) => Fill(x - hw, y - hh, x + hw, y - hh, x + hw, y + hh, x - hw, y + hh);
            public Painter BoxOutline(float x, float y, float hw, float hh, float w) => Outline(w, x - hw, y - hh, x + hw, y - hh, x + hw, y + hh, x - hw, y + hh);

            /// <summary>Cung tròn từ <paramref name="from"/> đến <paramref name="to"/> độ (0 = phải, ngược chiều kim đồng hồ).</summary>
            public Painter Arc(float x, float y, float r, float from, float to, float w)
            {
                var c = new Vector2(x, y);
                float a0 = from * Mathf.Deg2Rad, a1 = to * Mathf.Deg2Rad;
                return Add(p =>
                {
                    Vector2 d = p - c;
                    float angle = Mathf.Atan2(d.y, d.x);
                    float span = a1 - a0;
                    float t = Mathf.Repeat(angle - a0, Mathf.PI * 2);
                    if (t <= span) return Mathf.Abs(d.magnitude - r) - w * 0.5f;
                    var e0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r;
                    var e1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                    return Mathf.Min((p - e0).magnitude, (p - e1).magnitude) - w * 0.5f;
                });
            }

            /// <summary>Ellipse gần đúng (đủ cho icon).</summary>
            public Painter Ellipse(float x, float y, float rx, float ry, float w = 0)
            {
                return Add(p =>
                {
                    Vector2 q = new((p.x - x) / rx, (p.y - y) / ry);
                    float d = (q.magnitude - 1) * Mathf.Min(rx, ry);
                    return w > 0 ? Mathf.Abs(d) - w * 0.5f : d;
                });
            }

            public Painter CutEllipse(float x, float y, float rx, float ry) => Cut(p =>
            {
                Vector2 q = new((p.x - x) / rx, (p.y - y) / ry);
                return (q.magnitude - 1) * Mathf.Min(rx, ry);
            });
        }

        private static Vector2[] Points(float[] xy)
        {
            var points = new Vector2[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return points;
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        /// <summary>SDF đa giác bất kỳ (Inigo Quilez), âm ở trong.</summary>
        private static float Polygon(Vector2 p, Vector2[] v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i], w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        private static float[] Star(int points, float outer, float inner, float rotation = 90)
        {
            var xy = new float[points * 4];
            for (int i = 0; i < points * 2; i++)
            {
                float angle = (rotation + i * 180f / points) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? outer : inner;
                xy[i * 2] = 0.5f + Mathf.Cos(angle) * r;
                xy[i * 2 + 1] = 0.5f + Mathf.Sin(angle) * r;
            }
            return xy;
        }

        private static float[] Hexagon(float x, float y, float r)
        {
            var xy = new float[12];
            for (int i = 0; i < 6; i++)
            {
                float angle = (30 + i * 60) * Mathf.Deg2Rad;
                xy[i * 2] = x + Mathf.Cos(angle) * r;
                xy[i * 2 + 1] = y + Mathf.Sin(angle) * r;
            }
            return xy;
        }

        private static Texture2D Paint(string name)
        {
            var c = new Painter();
            const float w = 0.075f;
            switch (name)
            {
                case "disc": c.Disc(0.5f, 0.5f, 0.49f); break;
                case "ring": c.Ring(0.5f, 0.5f, 0.485f, 0.022f); break;
                case "thick-ring": c.Ring(0.5f, 0.5f, 0.46f, 0.07f); break;
                case "cone":
                    c.Add(p =>
                    {
                        Vector2 d = p - Vector2.one * 0.5f;
                        float angle = Mathf.Abs(Mathf.Atan2(d.x, d.y)) * Mathf.Rad2Deg;
                        return Mathf.Max(d.magnitude - 0.49f, (angle - 42) * 0.004f);
                    });
                    break;
                case "star": c.Fill(Star(5, 0.47f, 0.2f)); break;
                case "star-outline": c.Outline(0.022f, Star(5, 0.46f, 0.195f)); break;
                case "diamond": c.Fill(0.5f, 0.1f, 0.9f, 0.5f, 0.5f, 0.9f, 0.1f, 0.5f); break;
                case "chevron": c.Fill(0.2f, 0.12f, 0.48f, 0.12f, 0.82f, 0.5f, 0.48f, 0.88f, 0.2f, 0.88f, 0.54f, 0.5f); break;
                case "chevron-down": c.Line(0.25f, 0.62f, 0.5f, 0.38f, 0.07f).Line(0.5f, 0.38f, 0.75f, 0.62f, 0.07f); break;
                case "corner": c.Fill(0, 0, 0, 1, 1, 1); break;
                case "play": c.Fill(0.24f, 0.12f, 0.86f, 0.5f, 0.24f, 0.88f); break;
                case "retry":
                    c.Arc(0.5f, 0.5f, 0.3f, 100, 400, w);
                    c.Fill(0.42f, 0.93f, 0.42f, 0.67f, 0.62f, 0.8f);
                    break;
                case "home":
                    c.Outline(w, 0.18f, 0.12f, 0.82f, 0.12f, 0.82f, 0.56f, 0.5f, 0.86f, 0.18f, 0.56f);
                    c.BoxOutline(0.5f, 0.27f, 0.09f, 0.15f, w * 0.8f);
                    break;
                case "monitor":
                    c.BoxOutline(0.5f, 0.58f, 0.38f, 0.25f, w);
                    c.Line(0.5f, 0.33f, 0.5f, 0.17f, w).Line(0.3f, 0.15f, 0.7f, 0.15f, w);
                    break;
                case "keyboard":
                    c.BoxOutline(0.5f, 0.5f, 0.42f, 0.24f, w);
                    for (int row = 0; row < 2; row++)
                    for (int col = 0; col < 6; col++)
                        c.Box(0.2f + col * 0.12f, 0.58f - row * 0.13f, 0.03f, 0.03f);
                    c.Box(0.5f, 0.35f, 0.2f, 0.025f);
                    break;
                case "exit":
                    c.Line(0.45f, 0.15f, 0.2f, 0.15f, w).Line(0.2f, 0.15f, 0.2f, 0.85f, w).Line(0.2f, 0.85f, 0.45f, 0.85f, w);
                    c.Line(0.38f, 0.5f, 0.86f, 0.5f, w).Line(0.86f, 0.5f, 0.7f, 0.66f, w).Line(0.86f, 0.5f, 0.7f, 0.34f, w);
                    break;
                case "check": c.Line(0.18f, 0.5f, 0.4f, 0.28f, 0.09f).Line(0.4f, 0.28f, 0.82f, 0.72f, 0.09f); break;
                case "close": c.Line(0.22f, 0.22f, 0.78f, 0.78f, 0.08f).Line(0.22f, 0.78f, 0.78f, 0.22f, 0.08f); break;
                case "hex":
                    c.Outline(0.05f, Hexagon(0.5f, 0.69f, 0.17f));
                    c.Outline(0.05f, Hexagon(0.33f, 0.4f, 0.17f));
                    c.Outline(0.05f, Hexagon(0.67f, 0.4f, 0.17f));
                    break;
                case "timer":
                    c.Ring(0.5f, 0.44f, 0.33f, 0.08f);
                    c.Box(0.5f, 0.87f, 0.1f, 0.04f).Line(0.5f, 0.8f, 0.5f, 0.77f, 0.08f);
                    c.Line(0.5f, 0.44f, 0.5f, 0.64f, 0.07f).Line(0.5f, 0.44f, 0.64f, 0.36f, 0.07f);
                    c.Line(0.8f, 0.76f, 0.88f, 0.84f, 0.07f);
                    break;
                case "layers":
                    for (int i = 2; i >= 0; i--)
                    {
                        float y = 0.3f + i * 0.17f;
                        c.Cut(p => Polygon(p, Points(new[] { 0.5f, y - 0.2f, 0.92f, y, 0.5f, y + 0.2f, 0.08f, y })) - 0.035f);
                        c.Outline(0.06f, 0.5f, y - 0.17f, 0.88f, y, 0.5f, y + 0.17f, 0.12f, y);
                    }
                    break;
                case "skull":
                    c.Disc(0.5f, 0.58f, 0.33f).Box(0.5f, 0.24f, 0.21f, 0.12f);
                    c.CutEllipse(0.37f, 0.55f, 0.085f, 0.1f).CutEllipse(0.63f, 0.55f, 0.085f, 0.1f);
                    c.CutFill(0.5f, 0.42f, 0.56f, 0.32f, 0.44f, 0.32f);
                    c.Cut(p => Segment(p, new Vector2(0.42f, 0.13f), new Vector2(0.42f, 0.27f)) - 0.018f);
                    c.Cut(p => Segment(p, new Vector2(0.58f, 0.13f), new Vector2(0.58f, 0.27f)) - 0.018f);
                    c.Cut(p => Segment(p, new Vector2(0.5f, 0.13f), new Vector2(0.5f, 0.24f)) - 0.018f);
                    break;
                case "signal":
                    c.Disc(0.5f, 0.62f, 0.06f).Line(0.5f, 0.6f, 0.34f, 0.1f, 0.06f).Line(0.5f, 0.6f, 0.66f, 0.1f, 0.06f).Line(0.4f, 0.3f, 0.6f, 0.3f, 0.05f);
                    c.Arc(0.5f, 0.62f, 0.17f, 135, 225, 0.06f).Arc(0.5f, 0.62f, 0.17f, -45, 45, 0.06f);
                    c.Arc(0.5f, 0.62f, 0.3f, 140, 220, 0.06f).Arc(0.5f, 0.62f, 0.3f, -40, 40, 0.06f);
                    break;
                case "warning":
                    c.Outline(0.075f, 0.5f, 0.9f, 0.93f, 0.12f, 0.07f, 0.12f);
                    c.Line(0.5f, 0.66f, 0.5f, 0.4f, 0.085f).Disc(0.5f, 0.26f, 0.05f);
                    break;
                case "coins":
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.22f + i * 0.13f;
                        c.Cut(p => (new Vector2((p.x - 0.38f) / 0.29f, (p.y - y) / 0.12f).magnitude - 1) * 0.12f - 0.03f);
                        c.Ellipse(0.38f, y, 0.27f, 0.1f).CutEllipse(0.38f, y, 0.2f, 0.06f);
                    }
                    c.Cut(p => (p - new Vector2(0.67f, 0.58f)).magnitude - 0.27f);
                    c.Disc(0.67f, 0.58f, 0.24f).Cut(p => Mathf.Abs((p - new Vector2(0.67f, 0.58f)).magnitude - 0.16f) - 0.02f);
                    break;
                case "file":
                    c.Outline(0.06f, 0.24f, 0.08f, 0.76f, 0.08f, 0.76f, 0.78f, 0.62f, 0.92f, 0.24f, 0.92f);
                    c.Fill(0.42f, 0.78f, 0.58f, 0.78f, 0.5f, 0.62f);
                    c.Line(0.34f, 0.46f, 0.66f, 0.46f, 0.05f).Line(0.34f, 0.34f, 0.6f, 0.34f, 0.05f).Line(0.34f, 0.22f, 0.52f, 0.22f, 0.05f);
                    break;
                case "lock":
                    c.Box(0.5f, 0.33f, 0.27f, 0.21f).Arc(0.5f, 0.56f, 0.17f, 0, 180, 0.08f).Line(0.33f, 0.56f, 0.33f, 0.5f, 0.08f).Line(0.67f, 0.56f, 0.67f, 0.5f, 0.08f);
                    c.Cut(p => (p - new Vector2(0.5f, 0.36f)).magnitude - 0.05f);
                    break;
                case "emp":
                    c.Fill(0.58f, 0.95f, 0.22f, 0.45f, 0.47f, 0.45f, 0.38f, 0.05f, 0.78f, 0.57f, 0.52f, 0.57f);
                    break;
                case "stun":
                    c.Fill(Star(8, 0.46f, 0.24f, 0));
                    c.Cut(p => (p - Vector2.one * 0.5f).magnitude - 0.14f).Disc(0.5f, 0.5f, 0.08f);
                    break;
                case "decoy":
                    c.Disc(0.5f, 0.72f, 0.15f).Ellipse(0.5f, 0.22f, 0.27f, 0.25f).Cut(p => p.y < 0.1f ? -1 : 1);
                    c.Arc(0.5f, 0.5f, 0.44f, 20, 60, 0.05f).Arc(0.5f, 0.5f, 0.44f, 120, 160, 0.05f);
                    break;
                case "smoke":
                    c.Disc(0.32f, 0.42f, 0.18f).Disc(0.55f, 0.55f, 0.22f).Disc(0.72f, 0.4f, 0.16f).Box(0.52f, 0.31f, 0.32f, 0.07f);
                    break;
                case "armor":
                    c.Outline(0.08f, 0.5f, 0.9f, 0.84f, 0.76f, 0.78f, 0.38f, 0.5f, 0.1f, 0.22f, 0.38f, 0.16f, 0.76f);
                    c.Line(0.5f, 0.7f, 0.5f, 0.3f, 0.06f);
                    break;
                case "burst":
                    c.Fill(0.12f, 0.2f, 0.3f, 0.2f, 0.56f, 0.5f, 0.3f, 0.8f, 0.12f, 0.8f, 0.38f, 0.5f);
                    c.Fill(0.46f, 0.2f, 0.64f, 0.2f, 0.9f, 0.5f, 0.64f, 0.8f, 0.46f, 0.8f, 0.72f, 0.5f);
                    break;
                case "dash":
                    c.Fill(0.45f, 0.22f, 0.92f, 0.5f, 0.45f, 0.78f, 0.53f, 0.5f);
                    c.Line(0.1f, 0.5f, 0.4f, 0.5f, 0.07f).Line(0.16f, 0.33f, 0.36f, 0.33f, 0.06f).Line(0.16f, 0.67f, 0.36f, 0.67f, 0.06f);
                    break;
                case "sensor":
                    c.Disc(0.5f, 0.5f, 0.07f).Ring(0.5f, 0.5f, 0.22f, 0.06f).Ring(0.5f, 0.5f, 0.4f, 0.05f);
                    c.Cut(p => Polygon(p, Points(new[] { 0.5f, 0.5f, 1.2f, 1.1f, 1.2f, -0.1f })));
                    c.Line(0.5f, 0.5f, 0.86f, 0.74f, 0.05f).Disc(0.73f, 0.4f, 0.05f);
                    break;
                case "scanner":
                    c.Box(0.28f, 0.5f, 0.12f, 0.12f).Fill(0.4f, 0.44f, 0.4f, 0.56f, 0.9f, 0.8f, 0.9f, 0.2f);
                    c.Cut(p => Polygon(p, Points(new[] { 0.48f, 0.47f, 0.48f, 0.53f, 0.84f, 0.72f, 0.84f, 0.28f })));
                    break;
                case "shirt":
                    c.Outline(w, 0.32f, 0.88f, 0.42f, 0.82f, 0.58f, 0.82f, 0.68f, 0.88f, 0.94f, 0.7f, 0.84f, 0.5f, 0.72f, 0.56f, 0.72f, 0.1f,
                        0.28f, 0.1f, 0.28f, 0.56f, 0.16f, 0.5f, 0.06f, 0.7f);
                    break;
                case "volume":
                case "mute":
                    c.Fill(0.1f, 0.38f, 0.28f, 0.38f, 0.5f, 0.16f, 0.5f, 0.84f, 0.28f, 0.62f, 0.1f, 0.62f);
                    if (name == "volume") c.Arc(0.52f, 0.5f, 0.17f, -50, 50, 0.06f).Arc(0.52f, 0.5f, 0.32f, -50, 50, 0.06f);
                    else c.Line(0.62f, 0.36f, 0.9f, 0.64f, 0.07f).Line(0.62f, 0.64f, 0.9f, 0.36f, 0.07f);
                    break;
                case "pin":
                    c.Disc(0.5f, 0.62f, 0.3f).Fill(0.24f, 0.52f, 0.76f, 0.52f, 0.5f, 0.06f);
                    c.Cut(p => (p - new Vector2(0.5f, 0.63f)).magnitude - 0.12f);
                    break;
                case "store":
                    c.Outline(w, 0.12f, 0.6f, 0.88f, 0.6f, 0.8f, 0.86f, 0.2f, 0.86f);
                    c.Line(0.38f, 0.6f, 0.42f, 0.86f, w * 0.8f).Line(0.62f, 0.6f, 0.58f, 0.86f, w * 0.8f);
                    c.Line(0.2f, 0.6f, 0.2f, 0.1f, w).Line(0.8f, 0.6f, 0.8f, 0.1f, w).Line(0.16f, 0.1f, 0.84f, 0.1f, w);
                    c.BoxOutline(0.5f, 0.24f, 0.1f, 0.14f, w * 0.8f);
                    break;
                case "bag":
                    c.Outline(w, 0.22f, 0.1f, 0.78f, 0.1f, 0.8f, 0.64f, 0.66f, 0.78f, 0.34f, 0.78f, 0.2f, 0.64f);
                    c.Arc(0.5f, 0.78f, 0.12f, 0, 180, w);
                    c.BoxOutline(0.5f, 0.3f, 0.17f, 0.1f, w * 0.8f).Line(0.21f, 0.52f, 0.79f, 0.52f, w * 0.8f);
                    break;
                case "forum":
                    c.Outline(w, 0.1f, 0.34f, 0.1f, 0.84f, 0.9f, 0.84f, 0.9f, 0.34f, 0.42f, 0.34f, 0.24f, 0.14f, 0.26f, 0.34f);
                    c.Disc(0.32f, 0.59f, 0.05f).Disc(0.5f, 0.59f, 0.05f).Disc(0.68f, 0.59f, 0.05f);
                    break;
                case "book":
                    c.Outline(w, 0.08f, 0.2f, 0.47f, 0.13f, 0.47f, 0.84f, 0.08f, 0.88f);
                    c.Outline(w, 0.53f, 0.13f, 0.92f, 0.2f, 0.92f, 0.88f, 0.53f, 0.84f);
                    break;
                case "mail":
                    c.BoxOutline(0.5f, 0.5f, 0.4f, 0.28f, w);
                    c.Line(0.12f, 0.76f, 0.5f, 0.46f, w).Line(0.5f, 0.46f, 0.88f, 0.76f, w);
                    break;
                case "gear":
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4;
                        c.Line(0.5f + Mathf.Cos(a) * 0.3f, 0.5f + Mathf.Sin(a) * 0.3f, 0.5f + Mathf.Cos(a) * 0.43f, 0.5f + Mathf.Sin(a) * 0.43f, 0.13f);
                    }
                    c.Disc(0.5f, 0.5f, 0.33f).Cut(p => (p - Vector2.one * 0.5f).magnitude - 0.24f);
                    c.Ring(0.5f, 0.5f, 0.12f, w);
                    break;
                case "info":
                    c.Ring(0.5f, 0.5f, 0.42f, 0.06f).Line(0.5f, 0.24f, 0.5f, 0.52f, 0.08f).Disc(0.5f, 0.68f, 0.055f);
                    break;
                case "crosshair":
                    c.Ring(0.5f, 0.5f, 0.3f, 0.07f).Disc(0.5f, 0.5f, 0.08f);
                    c.Line(0.5f, 0.02f, 0.5f, 0.22f, 0.07f).Line(0.5f, 0.78f, 0.5f, 0.98f, 0.07f).Line(0.02f, 0.5f, 0.22f, 0.5f, 0.07f).Line(0.78f, 0.5f, 0.98f, 0.5f, 0.07f);
                    break;
                case "radio-on": c.Ring(0.5f, 0.5f, 0.42f, 0.07f).Disc(0.5f, 0.5f, 0.24f); break;
                case "radio-off": c.Ring(0.5f, 0.5f, 0.42f, 0.07f); break;
                case "run":
                    c.Disc(0.62f, 0.84f, 0.09f);
                    c.Line(0.56f, 0.68f, 0.44f, 0.42f, 0.09f).Line(0.44f, 0.42f, 0.62f, 0.26f, 0.08f).Line(0.62f, 0.26f, 0.6f, 0.06f, 0.08f);
                    c.Line(0.44f, 0.42f, 0.24f, 0.24f, 0.08f).Line(0.24f, 0.24f, 0.08f, 0.26f, 0.08f);
                    c.Line(0.54f, 0.64f, 0.76f, 0.52f, 0.07f).Line(0.52f, 0.66f, 0.3f, 0.6f, 0.07f).Line(0.3f, 0.6f, 0.22f, 0.46f, 0.07f);
                    break;
                case "none":
                    c.Ring(0.5f, 0.5f, 0.32f, 0.07f).Line(0.28f, 0.28f, 0.72f, 0.72f, 0.07f);
                    break;
                default: c.Disc(0.5f, 0.5f, 0.2f); break;
            }
            return Texture(IconSize, IconSize, (x, y) => c.alpha[(int)y * IconSize + (int)x]);
        }
    }
}
