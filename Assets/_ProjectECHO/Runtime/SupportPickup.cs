namespace ProjectEcho
{
    public sealed class SupportPickup : Interactable
    {
        public SupportItem item;
        public override string Prompt => PlayerEquipment.ItemName(item);
        public override TayGesture GestureFor(PlayerController player) => PickGesture(player);

        /// <summary>
        /// Decoy, Smoke Bomb và Giáp dùng chung prefab "Stun Grenade Pickup" (không thêm prefab mới); tô màu riêng để nhận ra.
        /// </summary>
        private void Awake()
        {
            if (item is SupportItem.Emp or SupportItem.Stun) return;
            foreach (var renderer in GetComponentsInChildren<UnityEngine.Renderer>(true))
                SupportDevice.Tint(renderer, SupportDevice.ItemColor(item));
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
