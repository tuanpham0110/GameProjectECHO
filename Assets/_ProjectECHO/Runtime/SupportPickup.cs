namespace ProjectEcho
{
    public sealed class SupportPickup : Interactable
    {
        public SupportItem item;
        public override string Prompt => PlayerEquipment.ItemName(item);
        public override TayGesture GestureFor(PlayerController player) => PickGesture(player);

        /// <summary>
        /// Decoy, Smoke Bomb và Giáp dùng chung prefab "Stun Grenade Pickup" (không thêm prefab mới); các phần phát sáng (renderer tên
        /// bắt đầu bằng "Accent": ống năng lượng, viền đế, cột chiếu) đổi màu theo loại để nhận ra, thân kim loại giữ nguyên.
        /// Prefab đời trước không có phần Accent thì tô cả vật như cũ.
        /// </summary>
        private void Awake()
        {
            if (item is SupportItem.Emp or SupportItem.Stun) return;
            var color = SupportDevice.ItemColor(item);
            var renderers = GetComponentsInChildren<UnityEngine.Renderer>(true);
            bool accented = System.Array.Exists(renderers, r => r.name.StartsWith("Accent", System.StringComparison.Ordinal));
            foreach (var renderer in renderers)
            {
                if (!accented) SupportDevice.Tint(renderer, color);
                else if (renderer.name.StartsWith("Accent", System.StringComparison.Ordinal))
                {
                    var tint = new UnityEngine.MaterialPropertyBlock();
                    tint.SetColor("_BaseColor", color);
                    tint.SetColor("_EmissionColor", color * 1.6f);
                    renderer.SetPropertyBlock(tint);
                }
            }
        }
        public override void Interact(PlayerController player)
        {
            player.Level.game.Inventory.Add(item);
            player.Level.game.Notify($"Đã nhặt {Prompt}.");
            gameObject.SetActive(false);
        }
        public override void ResetRun() => gameObject.SetActive(true);
    }
}
