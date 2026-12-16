using System.Collections.Generic;

namespace ProjectEcho
{
    /// <summary>
    /// Dữ liệu hiển thị cho các màn sảnh (Chuẩn bị nhiệm vụ, Arc, Cửa hàng, Túi đồ), tách khỏi phần dựng uGUI trong
    /// <see cref="GameplayHud"/>. Mọi con số lấy từ <see cref="PlayerTuning"/>, <see cref="LevelRules"/> và <see cref="Campaign"/>
    /// để chữ trên màn hình luôn khớp thông số thật.
    /// </summary>
    public static class MenuPresenter
    {
        /// <summary>Thứ tự theo GDD 4.1.7 (Kỹ năng 1 Tốc biến, 2 Bứt tốc, 3 Cảm biến) và mockup Chuẩn bị nhiệm vụ.</summary>
        public static readonly Skill[] Skills = { Skill.Dash, Skill.BurstSprint, Skill.HunterSensor };

        public readonly struct Stat
        {
            public readonly string name, from, to;
            public Stat(string name, string from, string to)
            {
                this.name = name;
                this.from = from;
                this.to = to;
            }
        }

        /// <summary>Một ô vật phẩm trong Túi đồ (UI tr. 16). <c>item</c> null là đèn Scanner luôn mang theo.</summary>
        public readonly struct BagItem
        {
            public readonly SupportItem? item;
            public readonly string name, icon, effect;
            public BagItem(SupportItem? item, string name, string icon, string effect)
            {
                this.item = item;
                this.name = name;
                this.icon = icon;
                this.effect = effect;
            }
        }

        /// <summary>Một mốc Level trên lộ trình của Arc (UI tr. 11).</summary>
        public readonly struct LevelNode
        {
            public readonly int index;
            public readonly string name, levelId;
            public readonly int stars;
            public bool Playable => levelId != null;
            public LevelNode(int index, string name, string levelId, int stars)
            {
                this.index = index;
                this.name = name;
                this.levelId = levelId;
                this.stars = stars;
            }
        }

        public static string SkillLabel(Skill value) => value switch
        {
            // Tên hiển thị theo mockup (UI tr. 15, 24; Full tr. 24) và GDD 4.1.7: Tốc biến (Dash), Bứt tốc (Burst Sprint), Cảm biến Hunter.
            Skill.BurstSprint => "Bứt Tốc", Skill.Dash => "Tốc Biến", Skill.HunterSensor => "Cảm Biến", _ => "Không có kỹ năng"
        };

        /// <summary>Mô tả ngắn một dòng (UI tr. 15).</summary>
        public static string SkillBlurb(Skill value) => value switch
        {
            Skill.BurstSprint => "Tăng tốc độ di chuyển trong thời gian ngắn",
            Skill.Dash => "Lướt nhanh một đoạn, vượt vật cản thấp",
            Skill.HunterSensor => "Phát hiện vị trí Hunter",
            _ => ""
        };

        /// <summary>Tác dụng và giới hạn ở bậc hiện tại.</summary>
        public static string SkillDescription(Skill value, PlayerTuning tuning, bool upgraded = false) => value switch
        {
            Skill.BurstSprint => $"Tăng tốc ×{tuning.burstMultiplier:0.##} trong {tuning.BurstDuration(upgraded):0.#} s, hồi {tuning.BurstCooldown(upgraded):0} s",
            Skill.Dash => $"Lướt {tuning.DashDistance(upgraded):0.#} m qua vật cản thấp, hồi {tuning.DashCooldown(upgraded):0} s",
            _ => $"Định vị Hunter trong {tuning.SensorRange(upgraded):0} m, {tuning.SensorDuration(upgraded):0.#} s, hồi {tuning.SensorCooldown(upgraded):0} s"
        };

        /// <summary>"Mô tả" của hộp Thông tin kỹ năng (UI tr. 37–39), theo GDD 4.1.7 và 6.6.2.</summary>
        public static string SkillSummary(Skill value) => value switch
        {
            Skill.Dash => "Lướt nhanh một đoạn ngắn về phía trước, vượt qua vật cản thấp hoặc khe hở hợp lệ. Không xuyên qua tường, cửa đóng hay Hunter.",
            Skill.BurstSprint => "Tăng tốc độ di chuyển trong thời gian ngắn. Không duy trì liên tục được.",
            Skill.HunterSensor => "Quét khu vực quanh TAY và hiện vị trí Hunter trên bản đồ nhỏ nếu Hunter nằm trong phạm vi.",
            _ => ""
        };

        /// <summary>"Công dụng" của hộp Thông tin kỹ năng: vai trò trong gameplay (GDD 6.6.2, 6.6.3).</summary>
        public static string SkillUse(Skill value) => value switch
        {
            Skill.Dash => "Tạo khoảng cách với Hunter, né tránh và đi tắt qua chỗ hẹp. Hợp với màn nhiều vật cản.",
            Skill.BurstSprint => "Vượt đoạn đường nguy hiểm và thoát khỏi Hunter khi bị truy đuổi. Hợp với màn có tuyến đường dài.",
            Skill.HunterSensor => "Nắm hướng di chuyển của Hunter để chọn tuyến đường an toàn hơn. Không khống chế được Hunter.",
            _ => ""
        };

        /// <summary>Thông số ở bậc hiện tại cho dải chỉ số của hộp Thông tin kỹ năng (biểu tượng, tên, giá trị).</summary>
        public static (string icon, string name, string value)[] SkillInfoStats(Skill skill, PlayerTuning t, bool upgraded) => skill switch
        {
            Skill.Dash => new[]
            {
                ("timer", "Hồi chiêu", $"{t.DashCooldown(upgraded):0} s"),
                ("run", "Khoảng cách", $"{t.DashDistance(upgraded):0.#} m"),
                ("diamond", "Hiệu lực", "Tức thời")
            },
            Skill.BurstSprint => new[]
            {
                ("timer", "Hồi chiêu", $"{t.BurstCooldown(upgraded):0} s"),
                ("run", "Tốc độ tăng", $"{(t.burstMultiplier - 1) * 100:0}%"),
                ("diamond", "Hiệu lực", $"{t.BurstDuration(upgraded):0.#} s")
            },
            _ => new[]
            {
                ("timer", "Hồi chiêu", $"{t.SensorCooldown(upgraded):0} s"),
                ("signal", "Phạm vi", $"{t.SensorRange(upgraded):0} m"),
                ("diamond", "Hiệu lực", $"{t.SensorDuration(upgraded):0.#} s"),
                ("retry", "Cập nhật", $"mỗi {t.sensorInterval:0.#} s")
            }
        };

        /// <summary>Thông số đổi khi mua bậc nâng cấp (GDD 4.1.7; một nút mua cả bậc).</summary>
        public static Stat[] UpgradeStats(Skill skill, PlayerTuning t) => skill switch
        {
            Skill.Dash => new[]
            {
                new Stat("Khoảng cách lướt", $"{t.DashDistance(false):0.#} m", $"{t.DashDistance(true):0.#} m"),
                new Stat("Hồi chiêu", $"{t.DashCooldown(false):0} s", $"{t.DashCooldown(true):0} s")
            },
            Skill.BurstSprint => new[]
            {
                new Stat("Thời gian hiệu lực", $"{t.BurstDuration(false):0.#} s", $"{t.BurstDuration(true):0.#} s"),
                new Stat("Hồi chiêu", $"{t.BurstCooldown(false):0} s", $"{t.BurstCooldown(true):0} s")
            },
            _ => new[]
            {
                new Stat("Thời gian hiệu lực", $"{t.SensorDuration(false):0.#} s", $"{t.SensorDuration(true):0.#} s"),
                new Stat("Hồi chiêu", $"{t.SensorCooldown(false):0} s", $"{t.SensorCooldown(true):0} s"),
                new Stat("Phạm vi", $"{t.SensorRange(false):0} m", $"{t.SensorRange(true):0} m")
            }
        };

        /// <summary>Trạng thái kỹ năng một dòng (khóa kèm điều kiện mở theo <see cref="Campaign.UnlockCondition"/>).</summary>
        public static string SkillState(bool unlocked, bool upgraded, Skill skill) =>
            !unlocked ? $"KHÓA · mở {Campaign.UnlockCondition(skill)}" : upgraded ? "CẤP 2 (TỐI ĐA)" : "CẤP 1";

        /// <summary>Tác dụng vật phẩm lấy từ PlayerTuning để khớp thông số thật.</summary>
        public static string ItemEffect(SupportItem item, PlayerTuning t) => item switch
        {
            SupportItem.Emp => $"Đặt bẫy; Hunter dẫm phải bị làm chậm trong {t.empSeconds:0.#} s (bán kính {t.empRadius:0.#} m).",
            SupportItem.Stun => $"Ném; Hunter trong {t.stunRadius:0.#} m bị choáng {t.stunSeconds:0.#} s, sau đó nổi giận nhanh hơn trong {t.enrageSeconds:0.#} s.",
            SupportItem.Decoy => $"Ném mồi nhử; Hunter bị kéo tới và mất {t.decoySeconds:0.#} s để phá.",
            SupportItem.Smoke => $"Khói bán kính {t.smokeRadius:0.#} m trong {t.smokeSeconds:0.#} s; Hunter trong khói mất dấu {t.smokeConfuseSeconds:0.#} s.",
            _ => "Giáp tự dùng một lần khi bị bắt. Bạn giữ các gói dữ liệu và không bị tính lần bắt này khi xếp sao. Nếu đang truyền, bạn phải bắt đầu lại ở Relay."
        };

        public static string ItemIcon(SupportItem item) => item switch
        {
            SupportItem.Emp => "emp", SupportItem.Stun => "stun", SupportItem.Decoy => "decoy", SupportItem.Smoke => "smoke", _ => "armor"
        };

        /// <summary>Ô vật phẩm của Túi đồ: đèn pin (Scanner trong code, luôn mang) rồi các vật phẩm hỗ trợ nhặt trong màn.</summary>
        public static List<BagItem> BagItems(PlayerTuning t)
        {
            var items = new List<BagItem>
            {
                new(null, "Đèn pin", "scanner",
                    $"T soi thường, không thu hút Hunter. R quét dữ liệu và vật phẩm. Khi quét, Hunter thấy TAY từ xa hơn và nhận tín hiệu sau mỗi {t.scannerExposure:0} giây. Nhấn lại phím đang dùng để tắt.")
            };
            foreach (var item in new[] { SupportItem.Smoke, SupportItem.Stun, SupportItem.Emp, SupportItem.Decoy, SupportItem.Armor })
                items.Add(new BagItem(item, PlayerEquipment.ItemName(item), ItemIcon(item), ItemEffect(item, t)));
            return items;
        }

        /// <summary>Các mốc Level của Arc theo thứ tự, kèm sao tốt nhất của Level có trong bản dựng.</summary>
        public static List<LevelNode> ArcLevels(Campaign.Arc arc, System.Func<string, int> bestStars)
        {
            var nodes = new List<LevelNode>();
            for (int i = 0; i < arc.levels.Length; i++)
            {
                string id = arc.levelIds != null && i < arc.levelIds.Length ? arc.levelIds[i] : null;
                nodes.Add(new LevelNode(i, arc.levels[i], id, id != null ? UnityEngine.Mathf.Clamp(bestStars(id), 0, 3) : 0));
            }
            return nodes;
        }

        /// <summary>Mục tiêu nhiệm vụ của màn (khung "Nhiệm vụ của bạn", Full tr. 8).</summary>
        public static string Objectives(LevelRules rules) =>
            $"Thu thập đủ {rules.requiredData} gói dữ liệu, truyền tại Data Relay ({rules.relaySeconds:0} giây) rồi thoát qua cổng " +
            $"trước khi hết {MissionGuide.Clock(rules.timeLimit)}.";
    }
}
