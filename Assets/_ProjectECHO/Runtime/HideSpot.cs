using UnityEngine;

namespace ProjectEcho
{
    public sealed class HideSpot : Interactable
    {
        public Transform inside;
        public Transform outside;
        [Tooltip("Chỗ nấp tuyệt đối (tủ kín): vào/ra bằng F, an toàn kể cả Hunter cấp 4.")] public bool absolute;
        [Tooltip("Chỗ nấp tương đối: bật = Nằm (sofa, giường, xe), tắt = Ngồi (gầm bàn). Vào/ra bằng C. Gameplay Specification mục Nằm/Ngồi.")]
        public bool prone;
        [Min(0)] public float entryDelay = 1;
        [Min(0)] public float exitDelay = 0.8f;
        public override string Prompt => absolute ? "Vào tủ kín" : prone ? "Nằm nấp" : "Ngồi nấp";
        public override Vector3 Point => outside != null ? outside.position + Vector3.up * 0.5f : base.Point;
        public override void Interact(PlayerController player) => player.RequestHide(this);
    }
}
