using UnityEngine;

namespace ProjectEcho
{
    public enum MissionDataType { ResearchFile, MemoryFragment, CloneId, DnaSample, AccessKey }

    public sealed class DataPickup : Interactable
    {
        public string dataId;
        public string displayName = "Gói dữ liệu";
        public MissionDataType category;
        [Tooltip("Các mẫu 3D theo thứ tự MissionDataType. Vòng và cột sáng dùng chung nằm ngoài các nhóm này.")]
        public GameObject[] models;

        private void Awake()
        {
            if (models == null || (uint)category >= models.Length || models[(int)category] == null) return;
            for (int i = 0; i < models.Length; i++)
                if (models[i] != null) models[i].SetActive(i == (int)category);
        }

        public string loreTitle;
        [TextArea(2, 5)] public string logSnippet;
        public string EvidenceTitle => !string.IsNullOrWhiteSpace(loreTitle) ? loreTitle :
            !string.IsNullOrWhiteSpace(displayName) ? displayName : CategoryName(category);
        private Renderer[] renderers;
        private MaterialPropertyBlock highlight;
        private bool scanned;
        private bool nearby;
        public override string Prompt => EvidenceTitle;
        /// <summary>GDD 4.5.4: vật phẩm nằm trong tủ, ngăn kéo hoặc hộp thì phải mở vật chứa trước.</summary>
        public ContainerInteractable Container => GetComponentInParent<ContainerInteractable>(true);
        public override bool Available => Container is not { IsOpen: false };
        public override TayGesture GestureFor(PlayerController player) => PickGesture(player);

        public override void Interact(PlayerController player)
        {
            var container = Container;
            if (container != null && !container.IsOpen)
            {
                player.Level.game.Notify($"Mở {ContainerInteractable.KindName(container.kind).ToLowerInvariant()} trước.");
                return;
            }
            // GDD 4.4.3: nhặt xong có âm thanh, hiệu ứng thu thập và cập nhật HUD.
            if (player.Level.game.Collect(dataId, EvidenceTitle, category, PlayerFacing(logSnippet))) DataPickupEffect.Spawn(this);
        }

        public static string CategoryName(MissionDataType type) => type switch
        {
            MissionDataType.MemoryFragment => "Memory Fragment",
            MissionDataType.CloneId => "Clone ID",
            MissionDataType.DnaSample => "DNA Sample",
            MissionDataType.AccessKey => "Access Key",
            _ => "Research File"
        };
        /// <summary>Tên tiếng Việt theo bảng GDD 4.4.2.</summary>
        public static string CategoryTitle(MissionDataType type) => type switch
        {
            MissionDataType.MemoryFragment => "Mảnh ký ức",
            MissionDataType.CloneId => "Mã định danh bản sao",
            MissionDataType.DnaSample => "Mẫu DNA",
            MissionDataType.AccessKey => "Khóa truy cập",
            _ => "Hồ sơ nghiên cứu"
        };

        /// <summary>Chức năng của từng loại theo GDD 4.4.2, dùng làm nội dung lore tạm.</summary>
        public static string CategoryPurpose(MissionDataType type) => type switch
        {
            MissionDataType.MemoryFragment => "Lưu trữ những đoạn ký ức được sao chép, có liên hệ với Tiến sĩ Gick và nguồn gốc của TAY.",
            MissionDataType.CloneId => "Chứa thông tin định danh và hồ sơ của các cá thể nhân bản.",
            MissionDataType.DnaSample => "Lưu trữ mẫu sinh học phục vụ việc xác định nguồn gốc và quá trình biến đổi của các cá thể nhân bản.",
            MissionDataType.AccessKey => "Đại diện cho dữ liệu xác thực và quyền truy cập vào các hệ thống bảo mật của Hiệp Hội.",
            _ => "Chứa thông tin về các thí nghiệm, quy trình nghiên cứu và hoạt động của Hiệp Hội."
        };

        public const string PlaceholderTag = "[Lore tạm · chờ nội dung chính thức]";

        /// <summary>Q13: chưa có lore chính thức nên dùng tiêu đề và đoạn trích tạm có cấu trúc, dễ tìm để thay sau.</summary>
        public static string PlaceholderTitle(MissionDataType type, int number) => $"{CategoryTitle(type)} #{number:00}";
        public static string PlaceholderSnippet(MissionDataType type) => $"{PlaceholderTag} {CategoryPurpose(type)}";

        /// <summary>
        /// Đoạn trích đưa ra màn hình: bỏ nhãn <see cref="PlaceholderTag"/> (nhãn chỉ để tìm và thay trong dữ liệu), giữ phần mô tả
        /// theo GDD 4.4.2. Lore riêng từng vật phẩm vẫn chờ nội dung chính thức.
        /// </summary>
        public static string PlayerFacing(string snippet) =>
            string.IsNullOrEmpty(snippet) || !snippet.StartsWith(PlaceholderTag) ? snippet : snippet.Substring(PlaceholderTag.Length).TrimStart();

        public void SetCollected(bool value)
        {
            if (value)
            {
                scanned = false;
                nearby = false;
                ApplyHighlight();
            }
            gameObject.SetActive(!value);
        }

        /// <summary>Phát sáng khi máy quét (đèn pin quét) bắt được tín hiệu.</summary>
        public void SetScanned(bool value)
        {
            if (value == scanned) return;
            scanned = value;
            ApplyHighlight();
        }

        /// <summary>GDD 4.4.3: dấu hiệu nhận diện là viền sáng khi vật phẩm nằm trong phạm vi tương tác.</summary>
        public void SetNearby(bool value)
        {
            if (value == nearby) return;
            nearby = value;
            ApplyHighlight();
        }

        public bool IsNearby => nearby;
        public static readonly Color ScanGlow = new(0.02f, 1.8f, 1.56f);
        public static readonly Color NearGlow = new(0.9f, 3.2f, 2.9f);
        /// <summary>Màu phát sáng đang áp dụng, null khi không sáng.</summary>
        public Color? Glow => nearby ? NearGlow : scanned ? ScanGlow : null;

        private void ApplyHighlight()
        {
            renderers ??= GetComponentsInChildren<Renderer>(true);
            highlight ??= new MaterialPropertyBlock();
            var glow = Glow;
            if (glow.HasValue) highlight.SetColor("_EmissionColor", glow.Value);
            foreach (var renderer in renderers) renderer.SetPropertyBlock(glow.HasValue ? highlight : null);
        }
    }
}
