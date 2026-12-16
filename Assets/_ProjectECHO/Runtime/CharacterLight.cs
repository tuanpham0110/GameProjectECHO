using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectEcho
{
    /// <summary>
    /// Đèn phụ gắn theo camera, chỉ chiếu lên nhân vật (rendering layer riêng): giữ hình khối và màu áo TAY/Hunter đọc được trong
    /// phòng tối mà không làm sáng môi trường, như ánh sáng phụ của mockup HUD (UI tr. 27) (review map 2026-12-10, M01).
    /// Không đổ bóng; nhân vật vẫn nhận đèn phòng và ánh sáng gián tiếp bake như mọi vật khác.
    /// </summary>
    public static class CharacterLight
    {
        /// <summary>Bit rendering layer dành cho nhân vật (bit 0 là Default mà mọi đèn khác chiếu tới).</summary>
        public const uint Layer = 1u << 1;
        internal const uint CaptureHunterLayer = 1u << 2;
        public const string Name = "Character light";

        public static Light Attach(Transform camera, params Component[] characters)
            => Attach(camera, Name, Layer, 135f, characters);

        internal static Light AttachCaptureHunter(Transform camera, Transform rig) =>
            Attach(camera, "Capture Hunter light", CaptureHunterLayer, 24f, rig);

        private static Light Attach(Transform camera, string name, uint layer, float intensity, params Component[] characters)
        {
            if (camera == null) return null;
            var existing = camera.Find(name);
            var light = existing != null ? existing.GetComponent<Light>() : new GameObject(name).AddComponent<Light>();
            if (existing == null)
            {
                light.transform.SetParent(camera, false);
                light.transform.localPosition = new Vector3(-0.65f, 1.15f, -2);
                light.transform.localRotation = Quaternion.Euler(14, 8, 0);
                light.type = LightType.Spot;
                light.spotAngle = 62;
                light.innerSpotAngle = 30;
                // Lùi đèn để hạn chế cháy sáng khi camera ép sát lưng TAY.
                light.range = 12;
                light.intensity = intensity;
                light.color = new Color(0.84f, 0.91f, 1f);
                light.shadows = LightShadows.None;
                light.GetUniversalAdditionalLightData().renderingLayers = layer;
            }
            foreach (var character in characters)
                if (character != null)
                    foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
                        renderer.renderingLayerMask |= layer;
            return light;
        }
    }
}
