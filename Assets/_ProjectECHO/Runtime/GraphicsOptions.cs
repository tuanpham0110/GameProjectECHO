using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectEcho
{
    /// <summary>
    /// Áp dụng phần Đồ họa của <see cref="GameSettings"/> lên scene đang chạy (UI tr. 20): khử răng cưa trên camera chính, bóng đổ
    /// (<see cref="ShadowsFor"/>) và Làm mờ chuyển động trên Volume
    /// post-processing (bản sao lúc chạy, không sửa asset). Chất lượng tổng thể và bề mặt do GameSettings đặt vào QualitySettings.
    /// Bản sao VolumeProfile chỉ tạo khi asset gốc chưa đúng tùy chọn, được theo dõi và hủy khi HUD bị hủy (<see cref="Release"/>)
    /// hoặc khi Volume của nó không còn; asset trên đĩa không bao giờ bị hủy.
    /// </summary>
    public static class GraphicsOptions
    {
        private static readonly Dictionary<Light, LightShadows> authored = new();
        /// <summary>Bản sao profile do lớp này tạo (volume.profile), theo Volume.</summary>
        private static readonly Dictionary<Volume, VolumeProfile> clones = new();
        internal static int RuntimeProfileCount => clones.Count;
        private const float BlurIntensity = 0.35f;

        public static void Apply(GameSettings.Values values)
        {
            var camera = Camera.main;
            if (camera != null && camera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
            {
                data.antialiasing = values.antialiasing switch
                {
                    0 => AntialiasingMode.None,
                    2 => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                    3 => AntialiasingMode.TemporalAntiAliasing,
                    _ => AntialiasingMode.FastApproximateAntialiasing
                };
                data.renderShadows = true;
            }
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!authored.TryGetValue(light, out var shadows)) authored[light] = shadows = light.shadows;
                light.shadows = ShadowsFor(values.shadows, light.type, shadows);
            }
            var dead = new List<Light>();
            foreach (var light in authored.Keys) if (light == null) dead.Add(light);
            foreach (var light in dead) authored.Remove(light);
            ApplyMotionBlur(values.motionBlur);
        }

        /// <summary>
        /// Bóng đổ của một đèn theo mức Cao / Trung bình / Thấp: Cao giữ như thiết kế ánh sáng, Trung bình đổi bóng mềm thành
        /// bóng cứng, Thấp chỉ để đèn hướng đổ bóng (cứng). Đèn vốn không đổ bóng thì giữ nguyên.
        /// </summary>
        internal static LightShadows ShadowsFor(int level, LightType type, LightShadows authoredShadows)
        {
            if (authoredShadows == LightShadows.None || level <= 0) return authoredShadows;
            if (level >= 2 && type != LightType.Directional) return LightShadows.None;
            return LightShadows.Hard;
        }

        private static void ApplyMotionBlur(bool enabled)
        {
            ReleaseOrphans();
            foreach (var volume in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!volume.isGlobal || volume.sharedProfile == null) continue;
                bool ours = clones.TryGetValue(volume, out var owned) && volume.HasInstantiatedProfile() && volume.profile == owned;
                var current = ours ? owned : volume.HasInstantiatedProfile() ? volume.profile : volume.sharedProfile;
                bool has = current.TryGet<MotionBlur>(out var blur);
                // Asset đã đúng tùy chọn thì không tạo bản sao.
                if (enabled ? has && blur.active && Matches(blur) : !has || !blur.active) continue;
                if (!ours)
                {
                    if (owned != null) DestroyProfile(owned); // bản sao cũ không còn gắn với Volume
                    // volume.profile tạo bản sao riêng cho lần chạy này, asset gốc giữ nguyên.
                    owned = volume.profile;
                    clones[volume] = owned;
                    has = owned.TryGet(out blur);
                }
                if (!has) blur = owned.Add<MotionBlur>();
                blur.active = enabled;
                blur.intensity.Override(BlurIntensity);
                blur.quality.Override(MotionBlurQuality.Medium);
            }
        }

        private static bool Matches(MotionBlur blur) =>
            blur.intensity.overrideState && Mathf.Approximately(blur.intensity.value, BlurIntensity) &&
            blur.quality.overrideState && blur.quality.value == MotionBlurQuality.Medium;

        /// <summary>Trả Volume về profile gốc và hủy mọi bản sao lúc chạy (gọi khi HUD/scene bị hủy).</summary>
        public static void Release()
        {
            foreach (var pair in clones)
            {
                if (pair.Key != null && pair.Key.HasInstantiatedProfile() && pair.Key.profile == pair.Value) pair.Key.profile = null;
                DestroyProfile(pair.Value);
            }
            clones.Clear();
        }

        private static void ReleaseOrphans()
        {
            List<Volume> dead = null;
            foreach (var pair in clones)
            {
                if (pair.Key != null) continue;
                DestroyProfile(pair.Value);
                (dead ??= new List<Volume>()).Add(pair.Key);
            }
            if (dead != null) foreach (var volume in dead) clones.Remove(volume);
        }

        /// <summary>Hủy bản sao profile cùng các component (cũng là bản sao) của nó.</summary>
        private static void DestroyProfile(VolumeProfile profile)
        {
            if (profile == null) return;
            foreach (var component in profile.components) Dispose(component);
            Dispose(profile);
        }

        private static void Dispose(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }
    }
}
