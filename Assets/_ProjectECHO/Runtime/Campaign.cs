using System.Collections.Generic;
using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Cấu trúc chiến dịch theo GDD (mục Arc): 5 Arc, bối cảnh, mục tiêu chính và thời lượng mỗi màn. Dự án hiện chỉ có một Level
    /// chơi được (Office, UI ghi "Level 1 – Một vụ mất tích bí ẩn ở khu vực văn phòng") thuộc Arc 1; các Arc khác chưa có nội dung
    /// nên chỉ hiện thông tin GDD và trạng thái khóa, không tạo Level giả.
    /// </summary>
    public static class Campaign
    {
        public sealed class Arc
        {
            public int number;
            public string name;
            public string english;
            public string setting;
            public string goal;
            public string duration;
            /// <summary>Có Level chơi được trong dự án.</summary>
            public bool playable;
        }

        public static readonly Arc[] Arcs =
        {
            new()
            {
                number = 1, name = "Khu đô thị", english = "Urban District", duration = "12–15 phút", playable = true,
                setting = "Trung tâm thương mại, bệnh viện, ga vận chuyển, khu công nghiệp và các cơ sở ngầm trong thành phố.",
                goal = "Điều tra những vụ mất tích bất thường và tìm kiếm manh mối về nơi các nạn nhân xuất hiện lần cuối."
            },
            new()
            {
                number = 2, name = "Rừng rậm", english = "Overgrown Forest", duration = "15–18 phút",
                setting = "Trạm kiểm lâm, khu nhà nghiên cứu và các phòng thí nghiệm sinh học bị cây cối bao phủ.",
                goal = "Truy tìm những cơ sở nghiên cứu có liên quan đến các nạn nhân mất tích."
            },
            new()
            {
                number = 3, name = "Hang động khổng lồ", english = "Underground Caverns", duration = "18–22 phút",
                setting = "Trạm khai thác, kho vận ngầm, khu lưu trữ sinh học và cơ sở xử lý mẫu.",
                goal = "Tìm hiểu quy mô hoạt động của Project ECHO và xác định số phận những người mất tích."
            },
            new()
            {
                number = 4, name = "Thành phố trên không", english = "Sky City", duration = "20–25 phút",
                setting = "Cảng tàu bay, khu cư trú đặc quyền, trung tâm nghiên cứu và kho lưu trữ ký ức.",
                goal = "Xâm nhập trung tâm điều hành của Hiệp Hội và tìm kiếm bằng chứng về kẻ đứng sau Project ECHO."
            },
            new()
            {
                number = 5, name = "Origin Facility", english = "Origin Facility", duration = "25–30 phút",
                setting = "Cơ sở nghiên cứu tối mật nằm trong lõi hoặc khu vực biệt lập thuộc thành phố trên không.",
                goal = "Tiếp cận dữ liệu gốc của Project ECHO, đối diện Tiến sĩ Gick và ngăn chặn hệ thống nhân bản cưỡng bức."
            }
        };

        /// <summary>Arc chứa Level đang có (Office).</summary>
        public static Arc Current => Arcs[0];

        /// <summary>Mô tả ngắn của Level 1 theo mockup Arc (UI tr. 11).</summary>
        public const string LevelOneSummary = "Một vụ mất tích bí ẩn ở khu vực văn phòng.";

        public static string Title(Arc arc) => $"ARC {arc.number} – {arc.name.ToUpperInvariant()}";

        /// <summary>Lý do Arc chưa vào được; null nếu vào được.</summary>
        public static string Lock(Arc arc) => arc.playable ? null : "Chưa có Level trong bản dựng này.";

        /// <summary>Số vật phẩm cốt truyện của Level theo loại: tổng đặt trong màn và số đã từng nhặt (lưu trong hồ sơ).</summary>
        public static Dictionary<MissionDataType, Vector2Int> Lore(IEnumerable<DataPickup> pickups, System.Func<string, bool> collected)
        {
            var counts = new Dictionary<MissionDataType, Vector2Int>();
            foreach (MissionDataType type in System.Enum.GetValues(typeof(MissionDataType))) counts[type] = Vector2Int.zero;
            var seen = new HashSet<string>();
            foreach (var pickup in pickups)
            {
                if (pickup == null || string.IsNullOrWhiteSpace(pickup.dataId) || !seen.Add(pickup.dataId)) continue;
                var count = counts[pickup.category];
                count.y++;
                if (collected(pickup.dataId)) count.x++;
                counts[pickup.category] = count;
            }
            return counts;
        }
    }
}
