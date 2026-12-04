using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectEcho
{
    /// <summary>Tùy chỉnh của người chơi ở bảng Hiển thị và Điều khiển (mockup UI tr. 9–10), lưu bằng PlayerPrefs.</summary>
    public static class GameSettings
    {
        public const float MinSensitivity = 0.3f;
        public const float MaxSensitivity = 2f;
        public static readonly float[] UiScales = { 0.8f, 0.9f, 1f, 1.1f, 1.2f };
        public static readonly FullScreenMode[] Modes = { FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed };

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

        public static Values Defaults => new()
        {
            sensitivity = 1, brightness = 1, uiScale = Array.IndexOf(UiScales, 1f), mode = FullScreenMode.FullScreenWindow,
            width = Screen.currentResolution.width, height = Screen.currentResolution.height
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
                uiScale = PlayerPrefs.GetInt("echo.uiScale", d.uiScale),
                mode = (FullScreenMode)PlayerPrefs.GetInt("echo.screenMode", (int)Screen.fullScreenMode),
                width = PlayerPrefs.GetInt("echo.width", Screen.width),
                height = PlayerPrefs.GetInt("echo.height", Screen.height)
            });
        }

        /// <summary>Áp dụng chế độ màn hình đã lưu khi khởi động (chỉ khi người chơi từng bấm Áp dụng).</summary>
        public static void ApplyStoredScreen()
        {
            EnsureLoaded();
            if (PlayerPrefs.HasKey("echo.width")) ApplyScreen(current);
        }

        public static void Apply(Values values)
        {
            EnsureLoaded();
            current = Clamp(values);
            PlayerPrefs.SetFloat("echo.sensitivity", current.sensitivity);
            PlayerPrefs.SetFloat("echo.brightness", current.brightness);
            PlayerPrefs.SetInt("echo.uiScale", current.uiScale);
            PlayerPrefs.SetInt("echo.screenMode", (int)current.mode);
            PlayerPrefs.SetInt("echo.width", current.width);
            PlayerPrefs.SetInt("echo.height", current.height);
            PlayerPrefs.Save();
            ApplyScreen(current);
            Changed?.Invoke();
        }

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
