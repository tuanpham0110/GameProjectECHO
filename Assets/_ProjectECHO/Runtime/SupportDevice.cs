using System.Collections.Generic;
using UnityEngine;

namespace ProjectEcho
{
    public sealed class SupportDevice : MonoBehaviour
    {
        private static readonly List<SupportDevice> Clouds = new();
        private LevelManager level;
        private PlayerTuning tuning;
        private SupportItem item;
        private Vector3 velocity;
        private float fuse;
        private bool deployed;
        private float cloudRemaining;
        private bool confusedHunter;
        private DeviceEffects effects;
        private GameObject disc;

        public SupportItem Item => item;

        public static void Spawn(LevelManager level, PlayerTuning tuning, SupportItem item, Vector3 position, Vector3 velocity)
        {
            var node = GameObject.CreatePrimitive(item switch
            {
                SupportItem.Emp => PrimitiveType.Cylinder,
                SupportItem.Decoy => PrimitiveType.Cube,
                _ => PrimitiveType.Sphere
            });
            node.name = PlayerEquipment.ItemName(item);
            node.layer = 2;
            node.GetComponent<Collider>().enabled = false;
            node.transform.SetPositionAndRotation(position, Quaternion.identity);
            node.transform.localScale = item switch
            {
                SupportItem.Emp => new Vector3(0.33f, 0.07f, 0.33f),
                SupportItem.Decoy => new Vector3(0.22f, 0.14f, 0.22f),
                _ => Vector3.one * 0.21f
            };
            Tint(node.GetComponent<Renderer>(), ItemColor(item));
            var device = node.AddComponent<SupportDevice>();
            device.level = level;
            device.effects = level.GetComponent<DeviceEffects>();
            if (item == SupportItem.Decoy && device.effects != null)
            {
                node.GetComponent<Renderer>().enabled = false;
                device.disc = Instantiate(device.effects.decoyDisc, node.transform, false);
                device.disc.transform.localScale = Vector3.one * 2f;
                DeviceEffects.CenterDisc(device.disc.transform, device.disc.GetComponent<Renderer>());
            }
            device.tuning = tuning;
            device.item = item;
            device.velocity = velocity;
            device.fuse = 0.9f;
        }

        /// <summary>Màu nhận diện từng công cụ, dùng chung cho thiết bị đã ném và pickup trên map.</summary>
        public static Color ItemColor(SupportItem item) => item switch
        {
            SupportItem.Emp => new Color(0.16f, 0.86f, 0.95f),
            SupportItem.Decoy => new Color(0.78f, 0.36f, 1),
            SupportItem.Smoke => new Color(0.55f, 0.58f, 0.6f),
            SupportItem.Armor => new Color(0.32f, 0.9f, 0.45f),
            _ => new Color(1, 0.56f, 0.17f)
        };

        public static void Tint(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(tint);
        }

        /// <summary>
        /// GDD 4.3.9, 4.4.4: Hunter mất tầm nhìn khi đường nhìn bị khói che khuất (vẫn nghe được). Đường nhìn không đi qua khói
        /// thì khói không có tác dụng. Bán kính và thời gian mây khói chờ Design chốt.
        /// </summary>
        public static bool SmokeBlocks(Vector3 from, Vector3 to)
        {
            foreach (var cloud in Clouds)
            {
                Vector3 center = cloud.transform.position;
                float radius = cloud.tuning.smokeRadius;
                Vector3 segment = to - from;
                float t = segment.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(center - from, segment) / segment.sqrMagnitude) : 0;
                if ((from + segment * t - center).sqrMagnitude <= radius * radius) return true;
            }
            return false;
        }

        private void OnDisable() => Clouds.Remove(this);

        private void Update()
        {
            if (!level.game.IsRunning) return;
            var hunter = level.hunter;
            Vector3 position = transform.position;
            if (item == SupportItem.Emp)
            {
                if (InRange(hunter, position, tuning.empRadius))
                {
                    hunter.ApplyEmp(tuning.empSeconds);
                    if (effects != null) effects.Play(this, tuning);
                    level.game.Notify($"Bẫy EMP kích hoạt: Hunter chậm {(1 - tuning.empSlow) * 100:0}% và không vượt vật cản trong {tuning.empSeconds:0} s.", 3);
                    Destroy(gameObject);
                }
                return;
            }

            float delta = Time.deltaTime;
            if (deployed)
            {
                if (item == SupportItem.Decoy) TickDecoy(hunter);
                else if (item == SupportItem.Smoke) TickSmoke(hunter, delta);
                return;
            }

            fuse -= delta;
            velocity += Physics.gravity * delta;
            Vector3 step = velocity * delta;
            if (Physics.SphereCast(position, 0.1f, step.normalized, out var hit, step.magnitude, level.worldMask, QueryTriggerInteraction.Ignore))
            {
                position += step.normalized * Mathf.Max(0, hit.distance - 0.015f);
                velocity = Vector3.Reflect(velocity, hit.normal) * 0.42f;
            }
            else position += step;
            transform.position = position;
            if (fuse > 0) return;

            switch (item)
            {
                case SupportItem.Decoy:
                    Settle();
                    if (effects != null)
                    {
                        disc.SetActive(false);
                        effects.Play(this, tuning);
                    }
                    level.game.Notify("Mồi nhử phát tín hiệu giả. Hunter sẽ bỏ hướng đi để tới phá thiết bị.", 3);
                    return;
                case SupportItem.Smoke:
                    Settle();
                    MakeCloud();
                    level.game.Notify("Bom khói: Hunter không nhìn xuyên qua vùng khói.", 3);
                    return;
            }

            if (effects != null) effects.Play(this, tuning);
            bool inRange = InRange(hunter, position, tuning.stunRadius);
            bool stunned = inRange && hunter.ApplyStun(tuning.stunSeconds, tuning.enrageSeconds, tuning.enrageBonus);
            level.game.Notify(stunned ? $"Stun trúng: Hunter choáng {tuning.stunSeconds:0} s, sau đó nổi giận và nhanh hơn."
                : inRange ? "Stun không có tác dụng: Hunter đang ở ngoài đường đi hợp lệ."
                : "Stun nổ trượt Hunter. Tiếng nổ có thể thu hút Hunter.", 3);
            level.EmitNoise(position, tuning.stunNoise);
            Destroy(gameObject);
        }

        /// <summary>Dừng thiết bị trên mặt sàn bên dưới (nếu có) sau khi ném.</summary>
        private void Settle()
        {
            deployed = true;
            velocity = Vector3.zero;
            if (Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out var ground, 6, level.worldMask, QueryTriggerInteraction.Ignore))
                transform.position = ground.point + Vector3.up * transform.localScale.y * 0.5f;
        }

        /// <summary>
        /// GDD chỉ nói Decoy "có thể chuyển hướng điều tra tín hiệu giả nếu công cụ được giữ trong phiên bản cuối". Hành vi bỏ
        /// hướng đi để chạy tới phá Decoy theo tài liệu cũ, chờ Design xác nhận.
        /// </summary>
        private void TickDecoy(HunterBrain hunter)
        {
            if (hunter.LuredBy == this) return;
            if (hunter.LuredBy == null) hunter.ApplyDecoy(this);
        }

        private void MakeCloud()
        {
            cloudRemaining = tuning.smokeSeconds;
            Clouds.Add(this);
            GetComponent<Renderer>().enabled = false;
            if (effects != null)
            {
                effects.Play(this, tuning);
                return;
            }
            // Scene thử không gắn FBX.
            var color = ItemColor(SupportItem.Smoke);
            float r = tuning.smokeRadius;
            var offsets = new[] { Vector3.zero, new Vector3(0.45f, 0.1f, 0.2f), new Vector3(-0.4f, 0.15f, 0.3f), new Vector3(0.1f, 0.2f, -0.45f), new Vector3(-0.2f, 0.45f, -0.1f) };
            foreach (var offset in offsets)
            {
                var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.name = "Smoke puff";
                puff.layer = 2;
                puff.GetComponent<Collider>().enabled = false;
                puff.transform.SetParent(transform, false);
                puff.transform.position = transform.position + offset * r + Vector3.up * r * 0.35f;
                // Cha đang co nhỏ (0,21) nên quy đổi để khối khói có đường kính ~1,25 × bán kính vùng khói.
                puff.transform.localScale = new Vector3(r * 1.25f / transform.lossyScale.x, r * 1.25f / transform.lossyScale.y, r * 1.25f / transform.lossyScale.z);
                var renderer = puff.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Tint(renderer, color);
            }
        }

        private void TickSmoke(HunterBrain hunter, float delta)
        {
            cloudRemaining -= delta;
            if (cloudRemaining <= 0)
            {
                Destroy(gameObject);
                return;
            }
            float r = tuning.smokeRadius;
            if (!confusedHunter && (hunter.transform.position - transform.position).sqrMagnitude <= r * r)
                confusedHunter = hunter.ApplySmoke(tuning.smokeConfuseSeconds);
        }

        private bool InRange(HunterBrain hunter, Vector3 origin, float radius)
        {
            Vector3 target = hunter.transform.position + Vector3.up * 0.6f;
            return (target - origin).sqrMagnitude <= radius * radius &&
                !Physics.Linecast(origin, target, level.worldMask, QueryTriggerInteraction.Ignore);
        }
    }
}
