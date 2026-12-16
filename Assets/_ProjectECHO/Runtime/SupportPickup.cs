using UnityEngine;

namespace ProjectEcho
{
    public sealed class SupportPickup : Interactable
    {
        public SupportItem item;
        private Renderer[] parts;
        private MaterialPropertyBlock[] original;
        private MaterialPropertyBlock glow;
        private bool scanned;
        public override string Prompt => PlayerEquipment.ItemName(item);
        public override TayGesture GestureFor(PlayerController player) => PickGesture(player);

        /// <summary>
        /// Decoy, Smoke Bomb và Giáp dùng chung prefab "Stun Grenade Pickup" (không thêm prefab mới); các phần phát sáng (renderer tên
        /// bắt đầu bằng "Accent": ống năng lượng, viền đế, cột chiếu) đổi màu theo loại để nhận ra, thân kim loại giữ nguyên.
        /// Prefab đời trước không có phần Accent thì tô cả vật như cũ.
        /// </summary>
        private void Awake()
        {
            parts = GetComponentsInChildren<Renderer>(true);
            if (item is SupportItem.Emp or SupportItem.Stun) return;
            var color = SupportDevice.ItemColor(item);
            bool accented = System.Array.Exists(parts, r => r.name.StartsWith("Accent", System.StringComparison.Ordinal));
            foreach (var renderer in parts)
            {
                if (!accented) SupportDevice.Tint(renderer, color);
                else if (renderer.name.StartsWith("Accent", System.StringComparison.Ordinal))
                    SupportDevice.Tint(renderer, color, true);
            }
        }

        internal void SetScanned(bool value)
        {
            if (value == scanned) return;
            scanned = value;
            // Lưu màu riêng của từng bộ phận để trả lại khi tia quét đi qua.
            if (original == null)
            {
                original = new MaterialPropertyBlock[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!parts[i].HasPropertyBlock()) continue;
                    original[i] = new MaterialPropertyBlock();
                    parts[i].GetPropertyBlock(original[i]);
                }
                glow = new MaterialPropertyBlock();
                glow.SetColor("_EmissionColor", DataPickup.ScanGlow);
                glow.SetColor("_BaseColor", Color.cyan);
            }
            for (int i = 0; i < parts.Length; i++)
                parts[i].SetPropertyBlock(value ? glow : original[i]);
        }

        private void OnDisable() => SetScanned(false);

        public override void Interact(PlayerController player)
        {
            player.Level.game.Inventory.Add(item);
            player.Level.game.Notify($"Đã nhặt {Prompt}.");
            gameObject.SetActive(false);
        }
        public override void ResetRun() => gameObject.SetActive(true);
    }
}
