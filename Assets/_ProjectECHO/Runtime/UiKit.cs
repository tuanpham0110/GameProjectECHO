using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Bộ component dùng chung theo UI Design Full (tr. 6, 12, 13, 24, 27, 29, 31–33): nút cam, nút phụ, tab, chip, banner
    /// lục giác, ô dropdown, ô vật phẩm, thanh nav. Mỗi kiểu được vẽ đúng kích thước hiển thị (không kéo giãn 9-slice nên góc
    /// vát, gradient và sọc không bị méo) và theo từng trạng thái normal/hover/pressed/disabled để dùng với SpriteSwap.
    /// Kết quả được cache theo kiểu + kích thước + trạng thái nên mở lại menu không vẽ lại.
    /// Lần vẽ đầu cũng phải nhanh để mở menu không khựng: hình gốc vẽ một lần, trạng thái chỉ khác màu được suy ra bằng một lượt
    /// biến màu; mỗi lớp chỉ duyệt pixel trong khung bao của hình; các hàng chia cho nhiều luồng CPU; sprite lớn vẽ ít siêu mẫu hơn.
    /// </summary>
    internal static class UiKit
    {
        public enum Style { Primary, Secondary, Tab, TabActive, Chip, Banner, Field, Option, OptionActive, Slot, SlotActive, Nav, Card, CardActive, Frame, FrameActive, Timer, TimerAlarm, HunterBar, Segment, BannerGold, BannerRed }
        public enum State { Normal, Hover, Pressed, Disabled }

        private const float MaxScale = 1.5f;
        /// <summary>Số pixel tối đa (đã siêu mẫu) cho một sprite: nút nhỏ vẫn vẽ 1,5×, khung lớn hạ dần về 1× (đủ nét ở 1080p).</summary>
        private const float PixelBudget = 360_000f;
        private static readonly Dictionary<string, Sprite> Cache = new();

        /// <summary>Kiểu có hình/màu riêng khi hover/nhấn; các kiểu khác chỉ đổi màu theo trạng thái nên suy ra từ hình gốc.</summary>
        private static bool StateShaped(Style style) => style is Style.Secondary or Style.Card or Style.CardActive or Style.Frame or Style.FrameActive
            or Style.Tab or Style.TabActive or Style.Chip or Style.Field or Style.Option or Style.OptionActive;

        private static string Key(Style style, int w, int h, State state) => $"{style}:{w}x{h}:{state}";

        /// <summary>Bốn sprite normal/hover/pressed/disabled cho SpriteSwap, vẽ hình gốc một lần.</summary>
        public static (Sprite normal, Sprite hover, Sprite pressed, Sprite disabled) GetStates(Style style, Vector2 size)
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(size.x)), h = Mathf.Max(8, Mathf.RoundToInt(size.y));
            Painter normal = null;
            Sprite Derived(State state)
            {
                string key = Key(style, w, h, state);
                if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
                if (StateShaped(style) && state is State.Hover or State.Pressed) return Get(style, size, state);
                normal ??= Paint(style, w, h, State.Normal);
                return Store(key, normal.Derive(state));
            }
            return (Derived(State.Normal), Derived(State.Hover), Derived(State.Pressed), Derived(State.Disabled));
        }

        public static readonly Color Cyan = new(0.25f, 0.88f, 0.93f);
        public static readonly Color OrangeInk = new(0.29f, 0.16f, 0.0f);

        public static Sprite Get(Style style, Vector2 size, State state = State.Normal)
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(size.x)), h = Mathf.Max(8, Mathf.RoundToInt(size.y));
            string key = Key(style, w, h, state);
            if (Cache.TryGetValue(key, out var sprite) && sprite != null) return sprite;
            if (StateShaped(style) && state is State.Hover or State.Pressed) return Store(key, Paint(style, w, h, state));
            var painted = Paint(style, w, h, State.Normal);
            return Store(key, state == State.Normal ? painted : painted.Derive(state));
        }

        /// <summary>Tổng thời gian vẽ (ms) và số sprite đã vẽ từ đầu phiên, để đo độ khựng khi mở menu.</summary>
        internal static double PaintMilliseconds { get; private set; }
        internal static int PaintCount { get; private set; }

        private static Painter Paint(Style style, int w, int h, State state)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { return PaintNow(style, w, h, state); }
            finally { PaintMilliseconds += watch.Elapsed.TotalMilliseconds; PaintCount++; }
        }

        private static Painter PaintNow(Style style, int w, int h, State state)
        {
            float scale = Mathf.Clamp(Mathf.Sqrt(PixelBudget / (w * h)), 1, MaxScale);
            scale = Mathf.Min(scale, 2048f / w, 2048f / h);
            var p = new Painter(w, h, scale);
            Draw(p, style, w, h, state);
            return p;
        }

        private static Sprite Store(string key, Painter painter)
        {
            var texture = painter.ToTexture(key);
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f, 100 * painter.Scale, 0, SpriteMeshType.FullRect);
            sprite.name = texture.name;
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>Khung lớn (bảng nội dung): nền tối trong suốt, viền 2 px góc vuông, 9-slice nên dùng được ở mọi kích thước.</summary>
        public static Sprite Plate => Sliced("plate", 2, new Color(0.012f, 0.063f, 0.086f, 0.80f), new Color(0.25f, 0.85f, 0.9f, 0.9f));
        /// <summary>Khung tối nhẹ hơn cho thẻ con bên trong bảng.</summary>
        public static Sprite Inset => Sliced("inset", 2, new Color(0.02f, 0.10f, 0.13f, 0.85f), new Color(0.25f, 0.85f, 0.9f, 0.55f));
        /// <summary>Khung đặc cho lớp nổi (danh sách dropdown): che hẳn nội dung phía sau.</summary>
        public static Sprite InsetSolid => Sliced("inset-solid", 2, new Color(0.012f, 0.055f, 0.072f, 1f), new Color(0.25f, 0.85f, 0.9f, 0.9f));
        /// <summary>Khung vàng của thẻ đang nhấn mạnh (vd "Nhiệm vụ của bạn").</summary>
        public static Sprite InsetGold => Sliced("inset-gold", 2, new Color(0.06f, 0.07f, 0.04f, 0.85f), new Color(1f, 0.82f, 0.25f, 0.95f));

        private static Sprite Sliced(string name, float stroke, Color fill, Color edge)
        {
            string key = "sliced:" + name;
            if (Cache.TryGetValue(key, out var sprite) && sprite != null) return sprite;
            var p = new Painter(32, 32, 1);
            var shape = Shape.Box(0, 0, 32, 32, 0, 0, 0, 0);
            p.Fill(shape, (_, _) => fill);
            p.Stroke(shape, stroke, edge);
            var texture = p.ToTexture(key);
            sprite = Sprite.Create(texture, new Rect(0, 0, 32, 32), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 8);
            sprite.name = key;
            Cache[key] = sprite;
            return sprite;
        }

        private static void Draw(Painter p, Style style, float w, float h, State state)
        {
            switch (style)
            {
                case Style.Primary: Primary(p, w, h, state); break;
                case Style.Secondary: Secondary(p, w, h, state, Mathf.Min(h * 0.28f, 18), false); break;
                case Style.Tab: Tab(p, w, h, state, false); break;
                case Style.TabActive: Tab(p, w, h, state, true); break;
                case Style.Chip: Chip(p, w, h, state); break;
                case Style.Banner: Banner(p, w, h, Rgb(90, 238, 248), Rgb(64, 224, 236, 0.5f), Rgb(12, 58, 68, 0.95f)); break;
                case Style.BannerGold: Banner(p, w, h, Rgb(255, 205, 70), Rgb(255, 190, 50, 0.45f), Rgb(40, 34, 10, 0.95f)); break;
                case Style.BannerRed: Banner(p, w, h, Rgb(255, 96, 80), Rgb(255, 70, 60, 0.5f), Rgb(52, 12, 12, 0.95f)); break;
                case Style.Field: Rounded(p, w, h, state, 8, false); break;
                case Style.Option: Rounded(p, w, h, state, 6, false, true); break;
                case Style.OptionActive: Rounded(p, w, h, state, 6, true, true); break;
                case Style.Slot: Slot(p, w, h, state, false); break;
                case Style.SlotActive: Slot(p, w, h, state, true); break;
                case Style.Nav: Nav(p, w, h); break;
                case Style.Card: Secondary(p, w, h, state, Mathf.Min(h * 0.12f, 14), false); break;
                case Style.CardActive: Secondary(p, w, h, state, Mathf.Min(h * 0.12f, 14), true); break;
                case Style.Frame: Outline(p, w, h, state, false); break;
                case Style.FrameActive: Outline(p, w, h, state, true); break;
                case Style.Timer: Timer(p, w, h, false); break;
                case Style.TimerAlarm: Timer(p, w, h, true); break;
                case Style.HunterBar: HunterBar(p, w, h); break;
                case Style.Segment: p.Fill(Shape.Poly(new Vector2(h * 0.45f, 0), new Vector2(w, 0), new Vector2(w - h * 0.45f, h), new Vector2(0, h)), (_, _) => Color.white); break;
            }
            // Màu theo trạng thái áp ở Derive (normal → hover/pressed/disabled); hình riêng của hover/pressed cũng qua đây.
            if (state is State.Hover or State.Pressed) p.Finish(state);
        }

        private static Color Rgb(int r, int g, int b, float a = 1) => new(r / 255f, g / 255f, b / 255f, a);

        /// <summary>Nút cam chính (tr. 6 "BẮT ĐẦU CHƠI", tr. 24 "VÀO GAME"): viền cam ngoài, khe tối, khối cam vát góc dưới phải,
        /// viền vàng phát sáng bên trong, góc dưới phải có hai sọc chéo.</summary>
        private static void Primary(Painter p, float w, float h, State state)
        {
            // Nút cao (vd nút mua gộp nhiều dòng) giữ góc vát và sọc theo cỡ nút chuẩn thay vì phóng theo chiều cao.
            float k = Mathf.Min(h, 110) / 94f;
            float g = Mathf.Max(4, Mathf.Round(6 * k));
            float c = Mathf.Min(h, 110) * 0.46f;
            var outer = Shape.Box(0, 0, w, h, 0, 0, 0, 0);
            var inner = Shape.Box(g, g, w - g, h - g, 0, 0, c, 0);
            p.Fill(outer, (_, _) => Rgb(40, 20, 0, 0.92f));
            // Tam giác góc dưới phải (giữa đường vát trong và góc vuông ngoài) có hai sọc tối song song đường vát.
            float line = (w - g - c) + (h - g) + 3 * 1.41421f * k;
            var corner = Shape.Poly(new Vector2(line - h, h), new Vector2(w, h), new Vector2(w, line - w));
            p.Fill(corner, (x, y) =>
            {
                float t = (x + y - line) * 0.70710678f / k;
                bool stripe = (t > 6 && t < 11) || (t > 16 && t < 21);
                return stripe ? Rgb(70, 32, 0) : Rgb(238, 140, 12);
            });
            p.Stroke(outer, Mathf.Max(2, 2 * k), Rgb(255, 160, 28));
            p.Fill(inner, (x, y) =>
            {
                float u = x / w;
                float center = 1 - Mathf.Pow(Mathf.Abs(2 * u - 1), 2);
                Color baseColor = Color.Lerp(Rgb(196, 100, 0), Rgb(252, 156, 10), center);
                float rim = Mathf.Clamp01(1 - Mathf.Min(y, h - y) / (Mathf.Min(h, 110) * 0.3f));
                return Color.Lerp(baseColor, Rgb(255, 214, 80), rim * 0.55f);
            });
            p.InnerGlow(inner, 9 * k, Rgb(255, 236, 120, 0.75f));
            p.Stroke(inner, Mathf.Max(1.5f, 2 * k), Rgb(255, 242, 140));
        }

        /// <summary>Nút phụ / thẻ: nền xanh đen trong suốt, viền cyan 2 px, vát góc trên trái và dưới phải.</summary>
        private static void Secondary(Painter p, float w, float h, State state, float c, bool active)
        {
            var shape = Shape.Box(1, 1, w - 1, h - 1, c, 0, c, 0);
            Color top = Rgb(8, 38, 46, 0.9f), bottom = Rgb(3, 18, 24, 0.9f), edge = Cyan;
            if (state == State.Hover) { top = Rgb(16, 72, 82, 0.95f); bottom = Rgb(6, 34, 42, 0.95f); edge = Rgb(150, 248, 255); }
            if (state == State.Pressed) { top = Rgb(22, 96, 106, 0.95f); bottom = Rgb(10, 52, 60, 0.95f); edge = Rgb(170, 250, 255); }
            if (active) edge = Rgb(255, 210, 70);
            p.Fill(shape, (_, y) => Color.Lerp(top, bottom, y / h));
            if (active) p.InnerGlow(shape, 10, Rgb(255, 200, 60, 0.35f));
            else if (state == State.Hover) p.InnerGlow(shape, 10, Rgb(64, 224, 236, 0.35f));
            p.Stroke(shape, 2, edge);
        }

        /// <summary>Chỉ viền (đặt đè lên tranh): cyan 2 px, hoặc vàng 3 px có quầng trong khi được chọn.</summary>
        private static void Outline(Painter p, float w, float h, State state, bool active)
        {
            float c = Mathf.Min(h * 0.12f, 14);
            var shape = Shape.Box(1, 1, w - 1, h - 1, c, 0, c, 0);
            if (active)
            {
                p.InnerGlow(shape, 12, Rgb(255, 200, 60, 0.5f));
                p.Stroke(shape, 3, Rgb(255, 214, 70));
            }
            else
            {
                if (state == State.Hover) p.InnerGlow(shape, 12, Rgb(64, 224, 236, 0.4f));
                p.Stroke(shape, 2, state == State.Hover ? Rgb(160, 248, 255) : Rgb(64, 224, 236, 0.85f));
            }
        }

        /// <summary>
        /// Khung đồng hồ HUD (Full tr. 9): hai cánh gấp viền cyan, dải cam bên dưới mỗi cánh, ô lục giác ở giữa chứa giờ.
        /// Tọa độ lấy theo mockup 3840 px (ảnh 1282 × 250) rồi co về kích thước yêu cầu. Bản báo động đổi cyan thành đỏ.
        /// </summary>
        private static void Timer(Painter p, float w, float h, bool alarm)
        {
            float sx = w / 641f, sy = h / 110f;
            Vector2 P(float x, float y) => new(x * 0.5f * sx, (y - 30) * 0.5f * sy);
            Vector2[] Mirror(Vector2[] points)
            {
                var result = new Vector2[points.Length];
                for (int i = 0; i < points.Length; i++) result[points.Length - 1 - i] = new Vector2(w - points[i].x, points[i].y);
                return result;
            }
            Color edge = alarm ? Rgb(255, 80, 64) : Rgb(96, 236, 246), fill = alarm ? Rgb(40, 6, 6, 0.85f) : Rgb(3, 22, 28, 0.82f);
            Color band = alarm ? Rgb(255, 120, 60) : Rgb(255, 160, 28);
            var orange = new[] { P(60, 115), P(355, 115), P(445, 196), P(370, 196), P(310, 150), P(98, 150) };
            var wing = new[] { P(20, 72), P(48, 44), P(215, 44), P(230, 66), P(372, 66), P(390, 44), P(420, 44), P(500, 120), P(470, 140), P(400, 100), P(48, 100) };
            foreach (var points in new[] { orange, Mirror(orange) })
            {
                var shape = Shape.Path(points);
                p.Fill(shape, (_, _) => Rgb(3, 16, 20, 0.55f));
                p.Stroke(shape, 2.2f, band);
            }
            foreach (var points in new[] { wing, Mirror(wing) })
            {
                var shape = Shape.Path(points);
                p.Fill(shape, (_, _) => fill);
                p.Stroke(shape, 2.4f, edge);
            }
            var box = Shape.Poly(P(450, 181), P(500, 122), P(782, 122), P(832, 181), P(782, 240), P(500, 240));
            p.OuterGlow(box, 6, new Color(edge.r, edge.g, edge.b, 0.35f));
            p.Fill(box, (_, y) => Color.Lerp(alarm ? Rgb(50, 8, 8, 0.95f) : Rgb(6, 34, 42, 0.95f), alarm ? Rgb(24, 4, 4, 0.95f) : Rgb(2, 14, 18, 0.95f), y / h));
            var inner = Shape.Poly(P(466, 181), P(508, 132), P(774, 132), P(816, 181), P(774, 230), P(508, 230));
            p.Stroke(inner, 1, new Color(edge.r, edge.g, edge.b, 0.35f));
            p.Stroke(box, 2.6f, edge);
        }

        /// <summary>Thanh cấp Hunter (Full tr. 9/10): vạch mảnh phía trên và khung dài xiên, đầu phải nhọn; ô màu cấp vẽ riêng bằng Segment.</summary>
        private static void HunterBar(Painter p, float w, float h)
        {
            var thin = Shape.Poly(new Vector2(14, 2), new Vector2(w - 34, 2), new Vector2(w - 28, 8), new Vector2(20, 8));
            p.Fill(thin, (_, _) => Rgb(3, 20, 26, 0.8f));
            p.Stroke(thin, 1.2f, Rgb(64, 224, 236, 0.8f));
            var frame = Shape.Poly(new Vector2(12, 14), new Vector2(w - 30, 14), new Vector2(w - 4, h * 0.5f + 7), new Vector2(w - 30, h - 1), new Vector2(0, h - 1));
            p.Fill(frame, (_, _) => Rgb(3, 20, 26, 0.82f));
            p.Stroke(frame, 1.6f, Rgb(64, 224, 236, 0.9f));
        }

        /// <summary>Tab (tr. 12/13/29): vát góc trên trái, có vạch nghiêng ở góc vát; tab đang chọn tô cam, chữ nâu đậm.</summary>
        private static void Tab(Painter p, float w, float h, State state, bool active)
        {
            float c = Mathf.Min(h * 0.36f, 18);
            var shape = Shape.Box(1, 1, w - 1, h - 1, c + 5, 0, 0, 0);
            if (active)
            {
                p.Fill(shape, (x, y) =>
                {
                    float center = 1 - Mathf.Pow(Mathf.Abs(2 * x / w - 1), 2);
                    return Color.Lerp(Color.Lerp(Rgb(232, 122, 0), Rgb(255, 170, 30), center), Rgb(255, 205, 70), Mathf.Clamp01(1 - y / (h * 0.35f)) * 0.5f);
                });
                p.InnerGlow(shape, 7, Rgb(255, 236, 130, 0.7f));
                p.Stroke(shape, 2, Rgb(255, 228, 110));
            }
            else
            {
                Color fill = state == State.Hover ? Rgb(12, 52, 60, 0.94f) : state == State.Pressed ? Rgb(18, 74, 84, 0.95f) : Rgb(5, 22, 28, 0.9f);
                p.Fill(shape, (_, _) => fill);
                p.Stroke(shape, 2, state == State.Hover ? Rgb(170, 248, 255) : Rgb(150, 210, 220));
            }
            // Vạch nghiêng song song cạnh vát, nằm ở tam giác góc trên trái.
            float k0 = c - 1, k1 = c + 3;
            var accent = Shape.Poly(new Vector2(0, k0), new Vector2(k0, 0), new Vector2(k1, 0), new Vector2(0, k1));
            p.Fill(accent, (_, _) => active ? Rgb(255, 214, 80) : Cyan);
        }

        /// <summary>Chip (xu, hồ sơ, BACK): bát giác vát nhỏ, viền cyan, nền tối, vạch sáng ở đáy.</summary>
        private static void Chip(Painter p, float w, float h, State state)
        {
            float c = Mathf.Min(h * 0.24f, 11);
            var shape = Shape.Box(1, 1, w - 1, h - 1, c, c, c, c);
            Color fill = state == State.Hover ? Rgb(12, 54, 62, 0.92f) : state == State.Pressed ? Rgb(18, 76, 86, 0.94f) : Rgb(3, 18, 24, 0.82f);
            p.Fill(shape, (_, _) => fill);
            p.Stroke(shape, 2, state == State.Hover ? Rgb(160, 248, 255) : Rgb(64, 224, 236, 0.95f));
            p.Fill(Shape.Box(w * 0.18f, h - 5, w * 0.82f, h - 3.5f, 0, 0, 0, 0), (_, _) => Rgb(64, 224, 236, 0.55f));
        }

        /// <summary>Banner tiêu đề lục giác (tr. 12/24 "CỬA HÀNG", "MÀN 02"): hai đầu nhọn, viền cyan sáng có quầng,
        /// đường trong mảnh và vạch cam ở cạnh xiên trên trái.</summary>
        private static void Banner(Painter p, float w, float h, Color edge, Color glow, Color top)
        {
            float m = 7, hh = h - 2 * m, pt = hh * 0.42f;
            var shape = Shape.Poly(new Vector2(m, h / 2), new Vector2(m + pt, m), new Vector2(w - m - pt, m), new Vector2(w - m, h / 2),
                new Vector2(w - m - pt, h - m), new Vector2(m + pt, h - m));
            p.OuterGlow(shape, m, glow);
            p.Fill(shape, (_, y) => Color.Lerp(top, Rgb(4, 22, 28, 0.95f), y / h));
            var inner = Shape.Poly(new Vector2(m + 7, h / 2), new Vector2(m + pt + 4, m + 6), new Vector2(w - m - pt - 4, m + 6), new Vector2(w - m - 7, h / 2),
                new Vector2(w - m - pt - 4, h - m - 6), new Vector2(m + pt + 4, h - m - 6));
            p.Stroke(inner, 1, new Color(edge.r, edge.g, edge.b, 0.35f));
            p.Stroke(shape, 3, edge);
            p.Segment(new Vector2(m + pt * 0.15f - 3, h / 2 - hh * 0.36f - 4), new Vector2(m + pt * 0.85f - 3, m + hh * 0.07f - 4), 2.5f, Rgb(255, 160, 28));
        }

        /// <summary>Ô dropdown và dòng lựa chọn (tr. 31–33): bo góc, viền cyan, nền tối gradient; dòng đang chọn viền cam.</summary>
        private static void Rounded(Painter p, float w, float h, State state, float r, bool active, bool solid = false)
        {
            var shape = Shape.Round(1, 1, w - 1, h - 1, r);
            float alpha = solid ? 1 : 0.94f;
            Color top = Rgb(8, 36, 44, alpha), bottom = Rgb(3, 16, 20, alpha), edge = Rgb(64, 224, 236, 0.9f);
            if (state == State.Hover) { top = Rgb(18, 78, 88, 0.96f); bottom = Rgb(8, 40, 48, 0.96f); edge = Rgb(160, 248, 255); }
            if (state == State.Pressed) { top = Rgb(24, 100, 110, 0.96f); bottom = Rgb(12, 56, 64, 0.96f); edge = Rgb(180, 250, 255); }
            if (active) { edge = Rgb(255, 196, 60); top = Color.Lerp(top, Rgb(70, 50, 10, 0.95f), 0.35f); }
            p.Fill(shape, (_, y) => Color.Lerp(top, bottom, y / h));
            p.Stroke(shape, 2, edge);
        }

        /// <summary>Ô vật phẩm HUD (tr. 9): vát trên trái/dưới phải; ô đang chọn viền cam dày, nền ám cam.</summary>
        private static void Slot(Painter p, float w, float h, State state, bool active)
        {
            float c = Mathf.Min(w, h) * 0.2f;
            var shape = Shape.Box(2, 2, w - 2, h - 2, c, 0, c, 0);
            var inner = Shape.Box(8, 8, w - 8, h - 8, c - 3, 0, c - 3, 0);
            if (active)
            {
                p.OuterGlow(shape, 2, Rgb(255, 160, 28, 0.6f));
                p.Fill(shape, (_, y) => Color.Lerp(Rgb(38, 58, 69, 0.95f), Rgb(13, 25, 34, 0.95f), y / h));
                p.Stroke(inner, 1.2f, Rgb(255, 214, 90, 0.55f));
                p.Stroke(shape, 3, Rgb(255, 160, 28));
            }
            else
            {
                p.Fill(shape, (_, y) => Color.Lerp(Rgb(6, 32, 40, 0.78f), Rgb(2, 14, 18, 0.78f), y / h));
                p.Stroke(inner, 1, Rgb(64, 224, 236, 0.3f));
                p.Stroke(shape, 2, Rgb(64, 224, 236, 0.9f));
            }
        }

        /// <summary>Thanh nav dưới cùng (tr. 6/13): liền một dải, hai đầu vát, viền trên cyan sáng.</summary>
        private static void Nav(Painter p, float w, float h)
        {
            float c = h * 0.45f;
            var shape = Shape.Box(1, 1, w - 1, h - 1, c, c, 0, 0);
            p.Fill(shape, (_, y) => Color.Lerp(Rgb(6, 34, 42, 0.9f), Rgb(2, 14, 18, 0.92f), y / h));
            p.Stroke(shape, 1.5f, Rgb(64, 224, 236, 0.45f));
            p.Segment(new Vector2(c + 2, 2), new Vector2(w - c - 2, 2), 2, Rgb(100, 236, 246));
        }

        /// <summary>Đa giác lồi hoặc hình chữ nhật bo góc, cho SDF (đơn vị pixel thiết kế, âm ở trong).</summary>
        private readonly struct Shape
        {
            private readonly Vector2[] points;
            private readonly Vector2[] normals;
            private readonly float[] offsets;
            private readonly Vector4 round;
            private readonly float radius;
            /// <summary>Khung bao (x0, y0, x1, y1) theo pixel thiết kế.</summary>
            public readonly Vector4 Bounds;

            private Shape(Vector2[] points, Vector4 round, float radius)
            {
                this.points = points;
                this.round = round;
                this.radius = radius;
                normals = null;
                offsets = null;
                if (points == null) Bounds = round;
                else
                {
                    Vector4 b = new(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
                    foreach (var point in points) b = new Vector4(Mathf.Min(b.x, point.x), Mathf.Min(b.y, point.y), Mathf.Max(b.z, point.x), Mathf.Max(b.w, point.y));
                    Bounds = b;
                }
                if (points == null || radius < 0) return;
                Vector2 centroid = Vector2.zero;
                foreach (var point in points) centroid += point;
                centroid /= points.Length;
                normals = new Vector2[points.Length];
                offsets = new float[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 a = points[i], b = points[(i + 1) % points.Length];
                    Vector2 n = new Vector2(b.y - a.y, a.x - b.x).normalized;
                    if (Vector2.Dot(n, (a + b) * 0.5f - centroid) < 0) n = -n;
                    normals[i] = n;
                    offsets[i] = Vector2.Dot(n, a);
                }
            }

            public static Shape Poly(params Vector2[] points) => new(points, Vector4.zero, 0);

            /// <summary>Đa giác bất kỳ (cả lõm), SDF chính xác theo Inigo Quilez.</summary>
            public static Shape Path(params Vector2[] points) => new(points, Vector4.zero, -1);

            /// <summary>Chữ nhật vát góc: tl, tr, br, bl là độ dài cạnh vát (0 = góc vuông). Trục y hướng xuống.</summary>
            public static Shape Box(float x0, float y0, float x1, float y1, float tl, float tr, float br, float bl)
            {
                var list = new List<Vector2>(8);
                if (tl > 0) { list.Add(new Vector2(x0, y0 + tl)); list.Add(new Vector2(x0 + tl, y0)); } else list.Add(new Vector2(x0, y0));
                if (tr > 0) { list.Add(new Vector2(x1 - tr, y0)); list.Add(new Vector2(x1, y0 + tr)); } else list.Add(new Vector2(x1, y0));
                if (br > 0) { list.Add(new Vector2(x1, y1 - br)); list.Add(new Vector2(x1 - br, y1)); } else list.Add(new Vector2(x1, y1));
                if (bl > 0) { list.Add(new Vector2(x0 + bl, y1)); list.Add(new Vector2(x0, y1 - bl)); } else list.Add(new Vector2(x0, y1));
                return new Shape(list.ToArray(), Vector4.zero, 0);
            }

            public static Shape Round(float x0, float y0, float x1, float y1, float r) => new(null, new Vector4(x0, y0, x1, y1), r);

            public float Distance(float x, float y)
            {
                if (points == null)
                {
                    float cx = (round.x + round.z) * 0.5f, cy = (round.y + round.w) * 0.5f;
                    float hx = (round.z - round.x) * 0.5f - radius, hy = (round.w - round.y) * 0.5f - radius;
                    float qx = Mathf.Abs(x - cx) - hx, qy = Mathf.Abs(y - cy) - hy;
                    return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                }
                if (radius < 0) return General(new Vector2(x, y), points);
                float d = float.MinValue;
                for (int i = 0; i < normals.Length; i++) d = Mathf.Max(d, normals[i].x * x + normals[i].y * y - offsets[i]);
                return d;
            }
        }

        private static float General(Vector2 p, Vector2[] v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i], q = p - v[i];
                Vector2 b = q - e * Mathf.Clamp01(Vector2.Dot(q, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * q.y > e.y * q.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        /// <summary>Bộ đệm màu (alpha thẳng) vẽ chồng từng lớp; tọa độ là pixel thiết kế, y hướng xuống.</summary>
        private sealed class Painter
        {
            /// <summary>Lớp nhỏ hơn ngưỡng này (pixel) vẽ một luồng; lớn hơn thì chia hàng cho các luồng CPU.</summary>
            private const int ParallelPixels = 24_000;
            private readonly int width, height;
            private readonly float scale;
            private readonly Color[] pixels;

            public float Scale => scale;

            public Painter(float w, float h, float scale)
            {
                this.scale = scale;
                width = Mathf.Max(1, Mathf.RoundToInt(w * scale));
                height = Mathf.Max(1, Mathf.RoundToInt(h * scale));
                pixels = new Color[width * height];
            }

            private Painter(Painter source)
            {
                scale = source.scale;
                width = source.width;
                height = source.height;
                pixels = (Color[])source.pixels.Clone();
            }

            /// <summary>
            /// Vẽ một lớp trong khung bao (pixel thiết kế, đã nới theo viền/quầng). Pixel ngoài khung chắc chắn không bị phủ nên bỏ qua.
            /// Mỗi hàng chỉ ghi pixel của chính nó nên các hàng vẽ song song an toàn (hàm phủ/màu chỉ đọc dữ liệu).
            /// </summary>
            private void Each(Vector4 bounds, Func<float, float, float> coverage, Func<float, float, Color> color)
            {
                int px0 = Mathf.Clamp(Mathf.FloorToInt(bounds.x * scale) - 1, 0, width), px1 = Mathf.Clamp(Mathf.CeilToInt(bounds.z * scale) + 1, 0, width);
                int py0 = Mathf.Clamp(Mathf.FloorToInt(bounds.y * scale) - 1, 0, height), py1 = Mathf.Clamp(Mathf.CeilToInt(bounds.w * scale) + 1, 0, height);
                if (px1 <= px0 || py1 <= py0) return;
                void Row(int py)
                {
                    float y = (py + 0.5f) / scale;
                    int row = (height - 1 - py) * width;
                    for (int px = px0; px < px1; px++)
                    {
                        float x = (px + 0.5f) / scale;
                        float cov = coverage(x, y);
                        if (cov <= 0) continue;
                        int index = row + px;
                        Color src = color(x, y);
                        float a = src.a * Mathf.Clamp01(cov);
                        Color dst = pixels[index];
                        float outA = a + dst.a * (1 - a);
                        if (outA <= 0) continue;
                        pixels[index] = new Color(
                            (src.r * a + dst.r * dst.a * (1 - a)) / outA,
                            (src.g * a + dst.g * dst.a * (1 - a)) / outA,
                            (src.b * a + dst.b * dst.a * (1 - a)) / outA, outA);
                    }
                }
                if ((px1 - px0) * (py1 - py0) < ParallelPixels)
                    for (int py = py0; py < py1; py++) Row(py);
                else Parallel.For(py0, py1, Row);
            }

            private static Vector4 Grow(Vector4 b, float m) => new(b.x - m, b.y - m, b.z + m, b.w + m);

            private float Cover(float d) => 0.5f - d * scale;

            public void Fill(Shape shape, Func<float, float, Color> color) => Each(Grow(shape.Bounds, 1), (x, y) => Cover(shape.Distance(x, y)), color);

            public void Stroke(Shape shape, float stroke, Color color) =>
                Each(Grow(shape.Bounds, 1), (x, y) => Cover(Mathf.Abs(shape.Distance(x, y) + stroke * 0.5f) - stroke * 0.5f), (_, _) => color);

            public void InnerGlow(Shape shape, float radius, Color color) => Each(Grow(shape.Bounds, 1), (x, y) =>
            {
                float d = shape.Distance(x, y);
                return d > 0 ? 0 : Mathf.Min(Cover(d), Mathf.Pow(Mathf.Clamp01(1 + d / radius), 2.2f));
            }, (_, _) => color);

            public void OuterGlow(Shape shape, float radius, Color color) => Each(Grow(shape.Bounds, radius + 1), (x, y) =>
            {
                float d = shape.Distance(x, y);
                return d <= 0 ? 0 : Mathf.Pow(Mathf.Clamp01(1 - d / radius), 2f);
            }, (_, _) => color);

            public void Segment(Vector2 a, Vector2 b, float stroke, Color color) => Each(
                Grow(new Vector4(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)), stroke + 1), (x, y) =>
            {
                Vector2 p = new(x, y), ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                return Cover((p - (a + ab * t)).magnitude - stroke * 0.5f);
            }, (_, _) => color);

            /// <summary>Bản sao đã biến màu theo trạng thái (hình gốc giữ nguyên để suy ra các trạng thái khác).</summary>
            public Painter Derive(State state)
            {
                var copy = new Painter(this);
                copy.Finish(state);
                return copy;
            }

            /// <summary>Biến đổi màu theo trạng thái: hover sáng hơn, pressed tối hơn, disabled mất màu và mờ.</summary>
            public void Finish(State state)
            {
                if (state == State.Normal) return;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color c = pixels[i];
                    switch (state)
                    {
                        case State.Hover: c = new Color(Mathf.Min(1, c.r * 1.1f + 0.03f), Mathf.Min(1, c.g * 1.1f + 0.03f), Mathf.Min(1, c.b * 1.1f + 0.03f), c.a); break;
                        case State.Pressed: c = new Color(c.r * 0.84f, c.g * 0.84f, c.b * 0.84f, c.a); break;
                        case State.Disabled:
                            float gray = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                            c = new Color(Mathf.Lerp(c.r, gray, 0.8f) * 0.5f, Mathf.Lerp(c.g, gray, 0.8f) * 0.5f, Mathf.Lerp(c.b, gray, 0.8f) * 0.52f, c.a * 0.85f);
                            break;
                    }
                    pixels[i] = c;
                }
            }

            public Texture2D ToTexture(string name)
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "UiKit " + name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                return texture;
            }
        }
    }
}
