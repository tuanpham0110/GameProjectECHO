#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectEcho.Tests
{
    public sealed partial class OfficePlayTests
    {
        // GDD 4.4.3: nhặt gói dữ liệu có hiệu ứng thu thập. Hiệu ứng tạm (GDD 4.8 còn trống) dùng lại hologram của prefab Mission Data:
        // vòng holo nở rộng, mọi phần mờ dần cùng chớp đèn rồi tự hủy; không có collider nên không cản TAY hay Hunter.
        [Test] public void CollectingDataPlaysAFadingEffectFromItsHologram()
        {
            StartRun();
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ProjectECHO/Prefabs/Mission Data.prefab");
            var pickup = Object.Instantiate(prefab, root.transform).GetComponent<DataPickup>();
            pickup.dataId = "fx-01";
            pickup.transform.position = player.transform.position + Vector3.forward;
            level.interactions = new Interactable[] { pickup };
            var holograms = pickup.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.sharedMaterial != null && r.sharedMaterial.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent).ToArray();
            Assert.That(holograms.Length, Is.GreaterThanOrEqualTo(2), "Prefab có vòng holo và cột sáng.");

            game.TogglePause();
            pickup.Interact(player);
            Assert.That(root.GetComponentsInChildren<DataPickupEffect>(true), Is.Empty, "Không nhặt được thì không có hiệu ứng.");
            game.TogglePause();
            pickup.Interact(player);
            Assert.That(pickup.gameObject.activeSelf, Is.False);
            var effect = root.GetComponentsInChildren<DataPickupEffect>().Single();
            Assert.That(Vector3.Distance(effect.transform.position, pickup.transform.position), Is.LessThan(0.001f));
            Assert.That(effect.Renderers.Count, Is.EqualTo(holograms.Length));
            Assert.That(effect.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(effect.Renderers.All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off), Is.True);
            Assert.That(effect.Flash.intensity, Is.EqualTo(DataPickupEffect.FlashIntensity));

            var ring = effect.Renderers.OrderBy(r => r.bounds.size.y).First();
            float width = ring.bounds.size.x;
            Color start = ring.sharedMaterial.GetColor("_BaseColor");
            effect.Tick(DataPickupEffect.Duration * 0.5f);
            Assert.That(ring.bounds.size.x, Is.GreaterThan(width * 2), "Vòng holo nở rộng.");
            var tint = new MaterialPropertyBlock();
            ring.GetPropertyBlock(tint);
            Assert.That(tint.GetColor("_BaseColor").maxColorComponent, Is.LessThan(start.maxColorComponent * 0.5f), "Mờ dần.");
            Assert.That(effect.Flash.intensity, Is.LessThan(DataPickupEffect.FlashIntensity * 0.5f));
            effect.Tick(DataPickupEffect.Duration);
            Assert.That(effect.Finished, Is.True);
            Assert.That(effect.Flash.intensity, Is.EqualTo(0).Within(1e-4f));
        }
    }
}
#endif
