using System.Collections.Generic;
using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Cấu trúc chiến dịch theo GDD 6.1.1: 5 Arc với bối cảnh, mục tiêu chính, thời lượng mỗi màn và danh sách Level dự kiến.
    /// Office là Level 3 của Arc 1 (chốt 2026-12-05); đây là Level duy nhất có trong bản dựng, các Level khác chỉ hiện tên theo GDD.
    /// Mở Arc kế tiếp khi đạt ít nhất 3/4 tổng số sao của Arc trước (3 sao × số Level của Arc đó).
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
            /// <summary>Level dự kiến theo GDD 6.1.1, theo thứ tự.</summary>
            public string[] levels;
            /// <summary>ID <see cref="LevelRules.levelId"/> của từng Level; null nếu Level chưa có trong bản dựng.</summary>
            public string[] levelIds;
        }

        /// <summary>Tỉ lệ sao cần đạt ở Arc trước để mở Arc kế tiếp.</summary>
        public const float UnlockShare = 0.75f;
        public const string OfficeId = "office-01";

        public static readonly Arc[] Arcs =
        {
            new()
            {
                number = 1, name = "Khu đô thị", english = "Urban District", duration = "12–15 phút",
                setting = "Trung tâm thương mại, bệnh viện, ga vận chuyển, khu công nghiệp và các cơ sở ngầm trong thành phố.",
                goal = "Điều tra những vụ mất tích bất thường và tìm kiếm manh mối về nơi các nạn nhân xuất hiện lần cuối.",
                levels = new[] { "Trung tâm thương mại", "Bệnh viện", "Văn phòng AETHER (Office)", "Kho vận", "Cơ sở sản xuất clone bí mật" },
                levelIds = new[] { null, null, OfficeId, null, null }
            },
            new()
            {
                number = 2, name = "Rừng rậm", english = "Overgrown Forest", duration = "15–18 phút",
                setting = "Trạm kiểm lâm, khu nhà nghiên cứu và các phòng thí nghiệm sinh học bị cây cối bao phủ.",
                goal = "Truy tìm những cơ sở nghiên cứu có liên quan đến các nạn nhân mất tích.",
                levels = new[] { "Trạm kiểm lâm", "Khu nhà nghiên cứu", "Phòng thí nghiệm sinh học", "Cơ sở nghiên cứu bị rừng bao phủ" }
            },
            new()
            {
                number = 3, name = "Hang động khổng lồ", english = "Underground Caverns", duration = "18–22 phút",
                setting = "Trạm khai thác, kho vận ngầm, khu lưu trữ sinh học và cơ sở xử lý mẫu.",
                goal = "Tìm hiểu quy mô hoạt động của Project ECHO và xác định số phận những người mất tích.",
                levels = new[] { "Trạm khai thác", "Kho vận ngầm", "Khu xử lý vật liệu", "Kho lưu trữ và xử lý mẫu clone" }
            },
            new()
            {
                number = 4, name = "Thành phố trên không", english = "Sky City", duration = "20–25 phút",
                setting = "Cảng tàu bay, khu cư trú đặc quyền, trung tâm nghiên cứu và kho lưu trữ ký ức.",
                goal = "Xâm nhập trung tâm điều hành của Hiệp Hội và tìm kiếm bằng chứng về kẻ đứng sau Project ECHO.",
                levels = new[] { "Cảng tàu bay", "Khu cư trú đặc quyền", "Trung tâm nghiên cứu", "Kho lưu trữ ký ức" }
            },
            new()
            {
                number = 5, name = "Cơ sở nguồn", english = "Origin Facility", duration = "25–30 phút",
                setting = "Cơ sở nghiên cứu tối mật nằm trong lõi hoặc khu vực biệt lập thuộc thành phố trên không.",
                goal = "Tiếp cận dữ liệu gốc của Project ECHO, đối diện Tiến sĩ Gick và ngăn chặn hệ thống nhân bản cưỡng bức.",
                levels = new[] { "Khu vực ngoại vi của cơ sở", "Khu lưu trữ và kiểm soát clone", "Trung tâm điều hành Project ECHO", "Lõi hệ thống và khu vực đối diện Original Subject A" }
            }
        };

        /// <summary>Arc chứa Level đang có (Office).</summary>
        public static Arc Current => Arcs[0];

        /// <summary>Mô tả ngắn của Office theo mockup Arc (UI tr. 11).</summary>
        public const string OfficeSummary = "Một vụ mất tích bí ẩn ở khu vực văn phòng.";

        public static string Title(Arc arc) => $"ARC {arc.number} – {arc.name.ToUpperInvariant()}";

        public static int MaxStars(Arc arc) => arc.levels.Length * 3;

        /// <summary>Số sao tối thiểu ở Arc này để mở Arc kế tiếp (làm tròn lên).</summary>
        public static int StarsToAdvance(Arc arc) => Mathf.CeilToInt(UnlockShare * MaxStars(arc) - 0.0001f);

        /// <summary>Tổng sao tốt nhất của các Level trong Arc (Level chưa có trong bản dựng tính 0).</summary>
        public static int Stars(Arc arc, System.Func<string, int> bestStars)
        {
            int total = 0;
            if (arc.levelIds != null)
                foreach (var id in arc.levelIds)
                    if (id != null) total += Mathf.Clamp(bestStars(id), 0, 3);
            return total;
        }

        /// <summary>Lý do Arc còn khóa; null nếu đã mở. Arc 1 luôn mở.</summary>
        public static string Lock(int index, System.Func<string, int> bestStars)
        {
            if (index <= 0) return null;
            var previous = Arcs[index - 1];
            int have = Stars(previous, bestStars), need = StarsToAdvance(previous);
            return have >= need ? null : $"Cần {need}/{MaxStars(previous)} sao ở Arc {previous.number} (đang có {have}).";
        }

        /// <summary>
        /// Arc mở kỹ năng theo tiến trình (GDD 2.3.2, 6.6.2, 6.8.4): Burst Sprint sau Level đầu Arc 1, Dash từ Arc 2,
        /// Hunter Sensor từ Arc 3. Nguồn duy nhất cho chữ "mở khóa" ở Chuẩn bị nhiệm vụ và Túi đồ.
        /// </summary>
        public static int SkillArc(Skill skill) => skill switch
        {
            Skill.BurstSprint => 1, Skill.Dash => 2, Skill.HunterSensor => 3, _ => 0
        };

        /// <summary>Vị trí (Arc, Level, 0-based) của một Level trong chiến dịch; false nếu Level không thuộc Arc nào.</summary>
        public static bool Position(string levelId, out int arc, out int level)
        {
            arc = level = -1;
            if (string.IsNullOrWhiteSpace(levelId)) return false;
            for (int a = 0; a < Arcs.Length; a++)
            {
                int index = Arcs[a].levelIds == null ? -1 : System.Array.IndexOf(Arcs[a].levelIds, levelId);
                if (index < 0) continue;
                arc = a;
                level = index;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Kỹ năng đã được mở trước khi vào Level này theo tiến trình GDD 6.6.2: Burst Sprint sau Level đầu Arc 1,
        /// Dash từ Arc 2, Hunter Sensor từ Arc 3. Office là Level 3 Arc 1 nên người chơi tới Office đã có Burst Sprint
        /// (Level 1–2 chưa có trong bản dựng, không bắt người chơi tự mở lại).
        /// </summary>
        public static bool EarnedBefore(Skill skill, string levelId)
        {
            if (!Position(levelId, out int arc, out int level)) return false;
            return skill switch
            {
                Skill.BurstSprint => arc > 0 || level >= 1,
                Skill.Dash => arc >= SkillArc(Skill.Dash) - 1,
                Skill.HunterSensor => arc >= SkillArc(Skill.HunterSensor) - 1,
                _ => false
            };
        }

        /// <summary>Điều kiện mở kỹ năng hiển thị cho người chơi (lấy từ <see cref="SkillArc"/>).</summary>
        public static string UnlockCondition(Skill skill) => skill switch
        {
            Skill.BurstSprint => "sau Level đầu Arc 1",
            _ when SkillArc(skill) > 0 => $"từ Arc {SkillArc(skill)}",
            _ => "chưa xác định"
        };

        /// <summary>Vị trí (0-based) của Level chơi được trong Arc, -1 nếu không có.</summary>
        public static int PlayableLevel(Arc arc) => arc.levelIds == null ? -1 : System.Array.FindIndex(arc.levelIds, id => id != null);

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
