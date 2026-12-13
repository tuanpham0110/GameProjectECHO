using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectEcho
{
    /// <summary>
    /// Hiệu ứng thu thập tạm của gói dữ liệu. GDD 4.4.3 ghi phản hồi khi nhặt là "âm thanh, hiệu ứng thu thập và cập nhật HUD";
    /// GDD 4.8 (VFX) còn trống nên chưa có thiết kế. Hiệu ứng dùng lại phần hologram có sẵn của gói (vòng holo, cột sáng): vòng nở
    /// rộng và bay lên, cột sáng vọt cao và thu mảnh, kèm chớp đèn cyan, tất cả tắt dần trong <see cref="Duration"/> giây.
    /// Các phần đó dùng material cộng màu nên giảm _BaseColor về đen là mờ hẳn; không cần shader mới. Không collider,
    /// không đổ bóng, đứng yên khi Pause (<see cref="GameClock"/>). Thay bằng VFX thật khi GDD 4.8 có thiết kế.
    /// </summary>
    public sealed class DataPickupEffect : MonoBehaviour
    {
        public const float Duration = 0.7f;
        public const float FlashIntensity = 1.5f, FlashRange = 2.5f;
        public static readonly Color FlashColor = new(0.25f, 1f, 0.95f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private sealed class Part
        {
            public Renderer renderer;
            public Color color;
            public Vector3 position, scale, grow;
            public float rise;
        }

        private readonly List<Part> parts = new();
        private MaterialPropertyBlock block;
        private Light flash;
        private float elapsed;

        public float Progress => Mathf.Clamp01(elapsed / Duration);
        public bool Finished => elapsed >= Duration;
        public Light Flash => flash;
        public IReadOnlyList<Renderer> Renderers => parts.ConvertAll(p => p.renderer);

        /// <summary>Tạo hiệu ứng tại gói dữ liệu vừa nhặt. Gói đã bị ẩn vẫn đọc được mesh và material.</summary>
        public static DataPickupEffect Spawn(DataPickup source)
        {
            var root = new GameObject("Data pickup effect") { layer = 2 };
            root.transform.SetParent(source.transform.parent, false);
            root.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            var effect = root.AddComponent<DataPickupEffect>();
            foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material = renderer.sharedMaterial;
                var filter = renderer.GetComponent<MeshFilter>();
                if (material == null || material.renderQueue < (int)RenderQueue.Transparent || !material.HasProperty(BaseColorId) ||
                    filter == null || filter.sharedMesh == null) continue;
                effect.AddPart(renderer, filter.sharedMesh, material);
            }
            effect.flash = new GameObject("Flash") { layer = 2 }.AddComponent<Light>();
            effect.flash.transform.SetParent(root.transform, false);
            effect.flash.transform.localPosition = Vector3.up * 0.15f;
            effect.flash.type = LightType.Point;
            effect.flash.color = FlashColor;
            effect.flash.range = FlashRange;
            effect.flash.intensity = FlashIntensity;
            effect.flash.shadows = LightShadows.None;
            effect.block = new MaterialPropertyBlock();
            effect.Apply();
            return effect;
        }

        private void AddPart(Renderer source, Mesh mesh, Material material)
        {
            var node = new GameObject(source.name) { layer = 2 };
            node.transform.SetParent(transform, false);
            node.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            Vector3 parentScale = transform.lossyScale;
            Vector3 scale = source.transform.lossyScale;
            node.transform.localScale = new Vector3(scale.x / parentScale.x, scale.y / parentScale.y, scale.z / parentScale.z);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // Cột sáng (mesh cao) vọt lên và thu mảnh; vòng holo (mesh dẹt) nở rộng gấp 5 và bay lên 0,35 m.
            bool beam = mesh.bounds.size.y > 0.5f;
            parts.Add(new Part
            {
                renderer = renderer,
                color = material.GetColor(BaseColorId),
                position = node.transform.localPosition,
                scale = node.transform.localScale,
                grow = beam ? new Vector3(0.35f, 2.2f, 0.35f) : new Vector3(5, 1, 5),
                rise = beam ? 0 : 0.35f
            });
        }

        private void Update() => Tick(GameClock.Delta);

        internal void Tick(float delta)
        {
            if (Finished) return;
            elapsed += Mathf.Max(0, delta);
            Apply();
            if (Finished) Destroy(gameObject);
        }

        private void Apply()
        {
            float t = Progress;
            float spread = 1 - (1 - t) * (1 - t) * (1 - t);
            float fade = (1 - t) * (1 - t);
            foreach (var part in parts)
            {
                part.renderer.transform.localScale = Vector3.Scale(part.scale, Vector3.Lerp(Vector3.one, part.grow, spread));
                part.renderer.transform.localPosition = part.position + Vector3.up * (part.rise * spread);
                block.SetColor(BaseColorId, part.color * fade);
                part.renderer.SetPropertyBlock(block);
            }
            flash.intensity = FlashIntensity * fade;
        }
    }
}
