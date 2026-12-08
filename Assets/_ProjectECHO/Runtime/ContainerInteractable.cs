using UnityEngine;

namespace ProjectEcho
{
    /// <summary>GDD 4.5.4: Tủ đồ, Ngăn kéo, Hộp lưu trữ. None chỉ dùng trong LevelLayout (vật phẩm đặt tự do).</summary>
    public enum ContainerKind { None, Locker, Drawer, Container }

    /// <summary>
    /// GDD 4.5.4: vật thể chứa có trạng thái mở/đóng rõ ràng, nhấn F để mở hoặc đóng. Vật phẩm nhiệm vụ đặt bên trong
    /// (con của object này) chỉ nhặt được khi đã mở. Chuyển động là placeholder thủ tục cho tới khi có clip
    /// Locker_Open/Close, Drawer_Open/Close, Container_Open/Close.
    /// </summary>
    public sealed class ContainerInteractable : Interactable
    {
        public ContainerKind kind = ContainerKind.Drawer;
        [Tooltip("Phần chuyển động khi mở: bản lề cánh tủ, ngăn kéo hoặc bản lề nắp hộp.")] public Transform moving;
        public bool startsOpen;
        [Min(0.01f)] public float animationSeconds = 0.35f;
        [Tooltip("Góc mở cánh tủ (quanh trục Y) hoặc nắp hộp (quanh trục X).")] [Range(10, 180)] public float openAngle = 100;
        [Tooltip("Quãng kéo ra của ngăn kéo (m).")] [Min(0)] public float drawerTravel = 0.45f;
        public bool IsOpen { get; private set; }
        public float OpenAmount => openAmount;
        public override string Prompt => (IsOpen ? "Đóng " : "Mở ") + KindName(kind).ToLowerInvariant();
        public override Vector3 Point => transform.position + Vector3.up * (kind == ContainerKind.Locker ? 1 : 0.6f);
        /// <summary>Đang mở và còn vật phẩm bên trong thì F ưu tiên nhặt vật phẩm, không đóng lại.</summary>
        public override bool Available => !IsOpen || !HoldsItem;
        public override TayGesture GestureFor(PlayerController player) => TayGesture.OpenDoor;
        /// <summary>Còn vật phẩm (đang hiện) bên trong. Dùng danh sách đệm chung để quét mỗi frame không cấp phát.</summary>
        public bool HoldsItem
        {
            get
            {
                GetComponentsInChildren(false, Contents);
                bool any = Contents.Count > 0;
                Contents.Clear();
                return any;
            }
        }
        private static readonly System.Collections.Generic.List<DataPickup> Contents = new();
        private bool posed;
        private Vector3 closedPosition;
        private Quaternion closedRotation;
        private float openAmount;

        public static string KindName(ContainerKind kind) => kind switch
        {
            ContainerKind.Locker => "Tủ đồ",
            ContainerKind.Container => "Hộp lưu trữ",
            _ => "Ngăn kéo"
        };

        public override void Interact(PlayerController player)
        {
            if (!Available) return;
            SetOpen(!IsOpen, false);
        }

        /// <summary>Lượt mới đóng lại mọi vật thể chứa đã mở.</summary>
        public override void ResetRun() => SetOpen(startsOpen, true);

        private void Start()
        {
            if (!posed) SetOpen(startsOpen, true);
        }

        public void SetOpen(bool open, bool instant)
        {
            CapturePose();
            IsOpen = open;
            if (!instant) return;
            openAmount = open ? 1 : 0;
            ApplyPose();
        }

        private void Update()
        {
            float target = IsOpen ? 1 : 0;
            if (Mathf.Approximately(openAmount, target)) return;
            float delta = GameClock.Delta;
            if (delta <= 0) return;
            openAmount = Mathf.MoveTowards(openAmount, target, delta / animationSeconds);
            ApplyPose();
        }

        private void CapturePose()
        {
            if (posed || moving == null) return;
            posed = true;
            closedPosition = moving.localPosition;
            closedRotation = moving.localRotation;
        }

        private void ApplyPose()
        {
            if (moving == null) return;
            float t = Mathf.SmoothStep(0, 1, openAmount);
            switch (kind)
            {
                case ContainerKind.Drawer:
                    moving.localPosition = closedPosition + Vector3.forward * drawerTravel * t;
                    break;
                case ContainerKind.Container:
                    moving.localRotation = closedRotation * Quaternion.Euler(-openAngle * t, 0, 0);
                    break;
                default:
                    moving.localRotation = closedRotation * Quaternion.Euler(0, -openAngle * t, 0);
                    break;
            }
        }
    }
}
