using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Tùy chỉnh của người chơi ở bảng Cài đặt (UI tr. 18–21): Âm thanh, Hiển thị, Đồ họa, Điều khiển; lưu bằng PlayerPrefs.
    /// Phần đồ họa gắn với camera/ánh sáng của scene do <see cref="GraphicsOptions"/> áp dụng.
    /// </summary>
    public static class GameSettings
    {
        public const float MinSensitivity = 0.3f;
        public const float MaxSensitivity = 2f;
        /// <summary>
        /// Kích thước giao diện theo UI Design Full tr. 38: 100%, 80%, 60%, 50% (chỉ thu nhỏ). Menu là bố cục toàn màn hình
        /// 1920×1080 nên không thể phóng lớn hơn 100% mà không tràn; mọi mức ở đây đều thu nhỏ thật cả menu lẫn HUD.
        /// </summary>
        public static readonly float[] UiScales = { 1f, 0.8f, 0.6f, 0.5f };
        /// <summary>Các mức của bản cũ (lưu theo chỉ số ở khóa "echo.uiScale"), chỉ để đọc lại tùy chọn đã lưu.</summary>
        private static readonly float[] LegacyUiScales = { 0.8f, 0.9f, 1f, 1.1f, 1.2f };
        public static readonly FullScreenMode[] Modes = { FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed };
        /// <summary>Mức chung cho Chất lượng bề mặt / Bóng đổ: 0 Cao, 1 Thấp, 2 Tắt (bề mặt không có mức Tắt).</summary>
        public static readonly string[] Levels = { "CAO", "THẤP", "TẮT" };
        public static readonly string[] AntialiasingNames = { "TẮT", "FXAA", "SMAA" };

        [Serializable]
        public struct Values
        {
            /// <summary>Hệ số nhân với PlayerTuning.mouseSensitivity (1 = 100%).</summary>
            public float sensitivity;
            /// <summary>0..1; dưới 1 thì phủ lớp tối lên khung hình game.</summary>
            public float brightness;
            /// <summary>Chỉ số trong <see cref="UiScales"/>.</summary>
            public int uiScale;
            public FullScreenMode mode;
            public int width;
            public int height;
            // Âm thanh (0..1).
            public float master;
            public float music;
            public float effects;
            public float voice;
            public bool mute;
            // Đồ họa.
            /// <summary>Chỉ số QualitySettings (dự án có Mobile, PC).</summary>
            public int quality;
            /// <summary>0 Cao (texture đầy đủ), 1 Thấp (giảm một mip).</summary>
            public int textures;
            /// <summary>0 Cao, 1 Thấp (chỉ đèn chính đổ bóng), 2 Tắt.</summary>
            public int shadows;
            /// <summary>0 Tắt, 1 FXAA, 2 SMAA.</summary>
            public int antialiasing;
            public bool motionBlur;
        }

        private static Values current;
        private static bool loaded;
        public static event Action Changed;

        public static Values Current
        {
            get
            {
                EnsureLoaded();
                return current;
            }
        }

        public static float Sensitivity => Current.sensitivity;
        public static float UiScale => UiScales[Mathf.Clamp(Current.uiScale, 0, UiScales.Length - 1)];
        /// <summary>Hệ số âm lượng hiệu ứng (đã nhân âm lượng tổng qua AudioListener).</summary>
        public static float Effects => Current.effects;

        /// <summary>Các tab có nút "Khôi phục mặc định" riêng (UI tr. 18–21).</summary>
        public enum Section { Audio, Display, Graphics, Controls }

        /// <summary>
        /// Khôi phục mặc định đúng các trường của một tab, giữ nguyên mọi trường của tab khác (kể cả thay đổi chưa áp dụng).
        /// Hiển thị: chế độ màn hình, độ phân giải, độ sáng, kích thước giao diện. Âm thanh: 4 thanh trượt và tắt tiếng.
        /// Đồ họa: chất lượng, bề mặt, bóng đổ, khử răng cưa, làm mờ chuyển động. Điều khiển: độ nhạy chuột.
        /// </summary>
        public static Values ResetSection(Values values, Section section)
        {
            var d = Defaults;
            switch (section)
            {
                case Section.Display:
                    values.mode = d.mode;
                    values.width = d.width;
                    values.height = d.height;
                    values.brightness = d.brightness;
                    values.uiScale = d.uiScale;
                    break;
                case Section.Audio:
                    values.master = d.master;
                    values.music = d.music;
                    values.effects = d.effects;
                    values.voice = d.voice;
                    values.mute = d.mute;
                    break;
                case Section.Graphics:
                    values.quality = d.quality;
                    values.textures = d.textures;
                    values.shadows = d.shadows;
                    values.antialiasing = d.antialiasing;
                    values.motionBlur = d.motionBlur;
                    break;
                default:
                    values.sensitivity = d.sensitivity;
                    break;
            }
            return values;
        }

        public static Values Defaults => new()
        {
            sensitivity = 1, brightness = 1, uiScale = Array.IndexOf(UiScales, 1f), mode = FullScreenMode.FullScreenWindow,
            width = Screen.currentResolution.width, height = Screen.currentResolution.height,
            master = 0.8f, music = 0.5f, effects = 0.7f, voice = 0.9f, mute = false,
            quality = Mathf.Max(0, QualitySettings.names.Length - 1), textures = 0, shadows = 0, antialiasing = 1, motionBlur = false
        };

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            var d = Defaults;
            current = Clamp(new Values
            {
                sensitivity = PlayerPrefs.GetFloat("echo.sensitivity", d.sensitivity),
                brightness = PlayerPrefs.GetFloat("echo.brightness", d.brightness),
                uiScale = StoredUiScale(d.uiScale),
                mode = (FullScreenMode)PlayerPrefs.GetInt("echo.screenMode", (int)Screen.fullScreenMode),
                width = PlayerPrefs.GetInt("echo.width", Screen.width),
                height = PlayerPrefs.GetInt("echo.height", Screen.height),
                master = PlayerPrefs.GetFloat("echo.master", d.master),
                music = PlayerPrefs.GetFloat("echo.music", d.music),
                effects = PlayerPrefs.GetFloat("echo.effects", d.effects),
                voice = PlayerPrefs.GetFloat("echo.voice", d.voice),
                mute = PlayerPrefs.GetInt("echo.mute", 0) != 0,
                quality = PlayerPrefs.GetInt("echo.quality", QualitySettings.GetQualityLevel()),
                textures = PlayerPrefs.GetInt("echo.textures", d.textures),
                shadows = PlayerPrefs.GetInt("echo.shadows", d.shadows),
                antialiasing = PlayerPrefs.GetInt("echo.antialiasing", d.antialiasing),
                motionBlur = PlayerPrefs.GetInt("echo.motionBlur", 0) != 0
            });
            ApplyAudio(current);
        }

        /// <summary>Đọc kích thước giao diện đã lưu: khóa mới lưu phần trăm; khóa cũ (chỉ số theo bảng mức cũ) đổi về mức gần nhất.</summary>
        private static int StoredUiScale(int fallback)
        {
            float value;
            if (PlayerPrefs.HasKey("echo.uiScalePercent")) value = PlayerPrefs.GetInt("echo.uiScalePercent") / 100f;
            else if (PlayerPrefs.HasKey("echo.uiScale")) value = LegacyUiScales[Mathf.Clamp(PlayerPrefs.GetInt("echo.uiScale"), 0, LegacyUiScales.Length - 1)];
            else return fallback;
            return NearestUiScale(value);
        }

        /// <summary>Chỉ số mức gần nhất với <paramref name="value"/>; cách đều thì chọn mức lớn hơn.</summary>
        public static int NearestUiScale(float value)
        {
            int best = 0;
            for (int i = 1; i < UiScales.Length; i++)
            {
                float d = Mathf.Abs(UiScales[i] - value), b = Mathf.Abs(UiScales[best] - value);
                if (d < b - 0.0001f || (Mathf.Abs(d - b) <= 0.0001f && UiScales[i] > UiScales[best])) best = i;
            }
            return best;
        }

        /// <summary>Áp dụng chế độ màn hình đã lưu khi khởi động (chỉ khi người chơi từng bấm Áp dụng).</summary>
        public static void ApplyStoredScreen()
        {
            EnsureLoaded();
            if (PlayerPrefs.HasKey("echo.width")) ApplyScreen(current);
            if (PlayerPrefs.HasKey("echo.quality")) ApplyQuality(current);
        }

        public static void Apply(Values values)
        {
            EnsureLoaded();
            current = Clamp(values);
            PlayerPrefs.SetFloat("echo.sensitivity", current.sensitivity);
            PlayerPrefs.SetFloat("echo.brightness", current.brightness);
            PlayerPrefs.SetInt("echo.uiScalePercent", Mathf.RoundToInt(UiScales[current.uiScale] * 100));
            PlayerPrefs.SetInt("echo.screenMode", (int)current.mode);
            PlayerPrefs.SetInt("echo.width", current.width);
            PlayerPrefs.SetInt("echo.height", current.height);
            PlayerPrefs.SetFloat("echo.master", current.master);
            PlayerPrefs.SetFloat("echo.music", current.music);
            PlayerPrefs.SetFloat("echo.effects", current.effects);
            PlayerPrefs.SetFloat("echo.voice", current.voice);
            PlayerPrefs.SetInt("echo.mute", current.mute ? 1 : 0);
            PlayerPrefs.SetInt("echo.quality", current.quality);
            PlayerPrefs.SetInt("echo.textures", current.textures);
            PlayerPrefs.SetInt("echo.shadows", current.shadows);
            PlayerPrefs.SetInt("echo.antialiasing", current.antialiasing);
            PlayerPrefs.SetInt("echo.motionBlur", current.motionBlur ? 1 : 0);
            PlayerPrefs.Save();
            ApplyScreen(current);
            ApplyQuality(current);
            ApplyAudio(current);
            Changed?.Invoke();
        }

        /// <summary>Âm lượng tổng và Tắt tiếng đi qua AudioListener nên áp dụng cho mọi nguồn âm.</summary>
        private static void ApplyAudio(Values values) => AudioListener.volume = values.mute ? 0 : values.master;

        /// <summary>
        /// Mức chất lượng của dự án và độ phân giải texture. Trong Editor không đổi để khỏi ghi đè thiết lập dự án khi thoát Play Mode.
        /// </summary>
        private static void ApplyQuality(Values values)
        {
#if !UNITY_EDITOR
            if (QualitySettings.GetQualityLevel() != values.quality) QualitySettings.SetQualityLevel(values.quality, true);
            QualitySettings.globalTextureMipmapLimit = values.textures;
#endif
        }

        public static string QualityName(int index) =>
            index >= 0 && index < QualitySettings.names.Length ? QualitySettings.names[index] switch
            {
                "PC" => "CAO (PC)",
                "Mobile" => "THẤP (MOBILE)",
                var name => name.ToUpperInvariant()
            } : "?";

        private static void ApplyScreen(Values values)
        {
#if !UNITY_EDITOR
            if (Screen.fullScreenMode != values.mode || Screen.width != values.width || Screen.height != values.height)
                Screen.SetResolution(values.width, values.height, values.mode);
#endif
        }

        private static Values Clamp(Values v)
        {
            v.sensitivity = Mathf.Clamp(v.sensitivity, MinSensitivity, MaxSensitivity);
            v.brightness = Mathf.Clamp01(v.brightness);
            v.uiScale = Mathf.Clamp(v.uiScale, 0, UiScales.Length - 1);
            if (Array.IndexOf(Modes, v.mode) < 0) v.mode = FullScreenMode.FullScreenWindow;
            v.master = Mathf.Clamp01(v.master);
            v.music = Mathf.Clamp01(v.music);
            v.effects = Mathf.Clamp01(v.effects);
            v.voice = Mathf.Clamp01(v.voice);
            v.quality = Mathf.Clamp(v.quality, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            v.textures = Mathf.Clamp(v.textures, 0, 1);
            v.shadows = Mathf.Clamp(v.shadows, 0, 2);
            v.antialiasing = Mathf.Clamp(v.antialiasing, 0, 2);
            if (v.width < 640 || v.height < 360)
            {
                v.width = Screen.currentResolution.width;
                v.height = Screen.currentResolution.height;
            }
            return v;
        }

        /// <summary>Các độ phân giải màn hình hỗ trợ (không trùng, lớn trước), luôn gồm độ phân giải đang chọn.</summary>
        public static List<Vector2Int> Resolutions(Vector2Int selected)
        {
            var list = new List<Vector2Int>();
            foreach (var resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (size.x >= 640 && !list.Contains(size)) list.Add(size);
            }
            if (!list.Contains(selected)) list.Add(selected);
            list.Sort((a, b) => b.x != a.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));
            return list;
        }

        public static string ModeName(FullScreenMode mode) => mode switch
        {
            FullScreenMode.ExclusiveFullScreen => "TOÀN MÀN HÌNH (ĐỘC QUYỀN)",
            FullScreenMode.Windowed => "CỬA SỔ",
            _ => "TOÀN MÀN HÌNH"
        };
    }
}
