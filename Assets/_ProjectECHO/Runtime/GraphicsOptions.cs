using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectEcho
{
    /// <summary>
    /// Áp dụng phần Đồ họa của <see cref="GameSettings"/> lên scene đang chạy (UI tr. 20): khử răng cưa trên camera chính, bóng đổ
    /// (Cao: như thiết kế ánh sáng, Thấp: chỉ đèn hướng đổ bóng, Tắt: camera không vẽ bóng) và Làm mờ chuyển động trên Volume
    /// post-processing (bản sao lúc chạy, không sửa asset). Chất lượng tổng thể và bề mặt do GameSettings đặt vào QualitySettings.
    /// </summary>
    public static class GraphicsOptions
    {
        private static readonly Dictionary<Light, LightShadows> authored = new();

        public static void Apply(GameSettings.Values values)
        {
            var camera = Camera.main;
            if (camera != null && camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
            {
                data.antialiasing = values.antialiasing switch
                {
                    0 => AntialiasingMode.None,
                    2 => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                    _ => AntialiasingMode.FastApproximateAntialiasing
                };
                data.renderShadows = values.shadows < 2;
            }
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!authored.TryGetValue(light, out var shadows)) authored[light] = shadows = light.shadows;
                light.shadows = values.shadows == 1 && light.type != LightType.Directional ? LightShadows.None : shadows;
            }
            var dead = new List<Light>();
            foreach (var light in authored.Keys) if (light == null) dead.Add(light);
            foreach (var light in dead) authored.Remove(light);
            ApplyMotionBlur(values.motionBlur);
        }

        private static void ApplyMotionBlur(bool enabled)
        {
            foreach (var volume in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!volume.isGlobal || volume.sharedProfile == null) continue;
                // volume.profile tạo bản sao riêng cho lần chạy này, asset gốc giữ nguyên.
                var profile = volume.profile;
                if (!profile.TryGet<MotionBlur>(out var blur))
                {
                    if (!enabled) continue;
                    blur = profile.Add<MotionBlur>();
                }
                blur.active = enabled;
                blur.intensity.Override(0.35f);
                blur.quality.Override(MotionBlurQuality.Medium);
            }
        }
    }
}
