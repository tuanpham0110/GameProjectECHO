using UnityEngine;

namespace ProjectEcho
{
    [CreateAssetMenu(menuName = "Project ECHO/Player Tuning")]
    public sealed class PlayerTuning : ScriptableObject
    {
        [Min(0.1f)] public float forwardSpeed = 3.5f;
        [Min(0.1f)] public float backSpeed = 2.5f;
        [Tooltip("Q02: GDD 4.1.5 ghi \"Chưa xác định\"; giá trị tạm chờ Design chốt.")]
        [Min(0.1f)] public float strafeSpeed = 3.5f;
        [Tooltip("Q02: GDD mới không ghi tốc độ chạy Shift; giá trị tạm chờ Design chốt.")]
        [Min(0.1f)] public float sprintSpeed = 5;
        [Tooltip("Q02: GDD 4.1.5 chỉ ghi \"thấp hơn tốc độ thông thường, cần xác định\".")]
        [Min(0.1f)] public float crouchSpeed = 1.7f;
        [Min(0.7f)] public float crouchHeight = 1.05f;
        [Tooltip("Chiều cao thân khi Nằm nấp (GDD 2.2.2 Prone). Không nhỏ hơn 2 × bán kính CharacterController.")]
        [Min(0.7f)] public float proneHeight = 0.7f;
        [Min(0.1f)] public float jumpHeight = 1.2f;
        [Min(0.1f)] public float gravity = 15;
        [Min(0.01f)] public float mouseSensitivity = 0.12f;
        [Tooltip("Q02: phạm vi tương tác chung, GDD chưa quy định.")]
        [Min(0.1f)] public float interactionRange = 2.2f;
        [Tooltip("GDD 4.1.5: phạm vi tương tác với chỗ nấp 1,5 m.")]
        [Min(0.1f)] public float hideInteractionRange = 1.5f;
        [Tooltip("GDD 4.4.4: Scanner phát tín hiệu điện từ sau 20 giây quét liên tục.")]
        [Min(1)] public float scannerExposure = 20;
        [Tooltip("Q08 (quyết định playtest, GDD không có): số giây phải tắt trước khi bật lại. Độ phơi nhiễm giảm dần thay vì về 0; 0 = bỏ hồi chiêu này.")]
        [Min(0)] public float scannerCooldown = 2;
        [Tooltip("Q08 (quyết định playtest, GDD không có): số giây phơi nhiễm giảm mỗi giây khi tắt Scanner.")]
        [Min(0)] public float scannerDecayRate = 1;
        [Tooltip("Q08: GDD chỉ nói \"phát tín hiệu\", không có bán kính.")]
        [Min(0.1f)] public float scannerSignalRadius = 15;
        [Tooltip("Tầm chiếu của đèn Scanner (gán vào Light khi bắt đầu lượt). Tài liệu chưa quy định.")]
        [Min(0.5f)] public float scannerRange = 9;
        [Tooltip("Góc chiếu của đèn Scanner (độ). Tài liệu chưa quy định.")]
        [Range(5, 120)] public float scannerAngle = 50;

        [Header("Tiếng ồn cho Hunter (bán kính, m). Q09: GDD 2.4.1.3 \"chưa chốt\"; số lấy từ tài liệu cũ, chờ Design chốt.")]
        [Min(0)] public float crouchStepNoise = 2;
        [Min(0)] public float walkStepNoise = 6;
        [Min(0)] public float sprintStepNoise = 13;
        [Min(0)] public float jumpNoise = 7;
        [Min(0)] public float dashNoise = 12;
        [Min(0)] public float doorNoise = 6;
        [Min(0)] public float stunNoise = 15;
        [Tooltip("Q03: GDD 4.1.7 không ghi Burst Sprint tăng tốc bao nhiêu.")]
        [Min(1)] public float burstMultiplier = 1.45f;
        [Min(0.1f)] public float burstDuration = 4;
        [Min(0)] public float burstCooldown = 25;
        [Min(0.1f)] public float dashDistance = 3;
        [Min(0.1f)] public float dashDuration = 0.24f;
        [Tooltip("GDD 4.1.7: Dash hồi chiêu 40 s (nâng cấp 30 s).")]
        [Min(0)] public float dashCooldown = 40;
        [Min(0.1f)] public float dashVaultClearance = 0.65f;
        [Min(0.1f)] public float sensorRange = 15;
        [Min(0.1f)] public float sensorDuration = 5;
        [Min(0.1f)] public float sensorInterval = 1;
        [Min(0)] public float sensorCooldown = 30;
        [Tooltip("Q06: bán kính kích hoạt EMP, GDD chưa quy định.")]
        [Min(0.1f)] public float empRadius = 2;
        [Tooltip("GDD 4.3.9, 4.4.4: EMP có hiệu lực 8 giây.")]
        [Min(0.1f)] public float empSeconds = 8;
        [Tooltip("GDD 4.3.9, 4.4.4: EMP giảm 50% tốc độ Hunter.")]
        [Range(0.05f, 1)] public float empSlow = 0.5f;
        [Tooltip("Vận tốc ném Stun/Decoy/Smoke theo hướng camera và lên trên (m/s).")]
        [Min(0)] public float throwSpeed = 7;
        [Min(0)] public float throwLift = 3;
        [Tooltip("Q06: bán kính Stun, GDD chưa quy định.")]
        [Min(0.1f)] public float stunRadius = 3.2f;
        [Tooltip("GDD 4.4.4: Stun làm Hunter dừng 3–5 giây.")]
        [Min(0.1f)] public float stunSeconds = 5;
        [Tooltip("GDD 4.4.4: sau Stun Hunter nổi giận +15% tốc độ trong 4 giây.")]
        [Min(0.1f)] public float enrageSeconds = 4;
        [Range(0, 1)] public float enrageBonus = 0.15f;
        [Tooltip("Q06: GDD chỉ nói Decoy \"có thể chuyển hướng… nếu công cụ được giữ\"; 6 giây là số tài liệu cũ, chờ Design chốt.")]
        [Min(0.1f)] public float decoySeconds = 6;
        [Tooltip("GDD 4.3.9: Hunter trong khói mất tầm nhìn, dò tìm 3–4 giây.")]
        [Min(0.1f)] public float smokeConfuseSeconds = 3.5f;
        [Tooltip("Q06: bán kính vùng khói, GDD chưa quy định.")]
        [Min(0.5f)] public float smokeRadius = 3;
        [Tooltip("Q06: thời gian mây khói tồn tại, GDD chưa quy định (đang bằng thời gian dò tìm 3–4 s của GDD 4.3.9).")]
        [Min(0.5f)] public float smokeSeconds = 3.5f;

        [Header("Nâng cấp kỹ năng (GDD 4.1.7, cột \"Cơ chế nâng cấp\")")]
        [Min(0.1f)] public float dashDistanceUpgraded = 5;
        [Min(0)] public float dashCooldownUpgraded = 30;
        [Min(0.1f)] public float burstDurationUpgraded = 8;
        [Min(0)] public float burstCooldownUpgraded = 20;
        [Min(0.1f)] public float sensorDurationUpgraded = 10;
        [Min(0)] public float sensorCooldownUpgraded = 20;
        [Min(0.1f)] public float sensorRangeUpgraded = 20;
        [Tooltip("Giá mỗi bậc nâng cấp (xu). GDD chỉ nói mua bằng xu; giá lấy từ mockup Cửa hàng (UI tr. 24–25).")]
        [Min(0)] public int upgradePrice = 400;

        public float DashDistance(bool upgraded) => upgraded ? dashDistanceUpgraded : dashDistance;
        public float DashCooldown(bool upgraded) => upgraded ? dashCooldownUpgraded : dashCooldown;
        public float BurstDuration(bool upgraded) => upgraded ? burstDurationUpgraded : burstDuration;
        public float BurstCooldown(bool upgraded) => upgraded ? burstCooldownUpgraded : burstCooldown;
        public float SensorDuration(bool upgraded) => upgraded ? sensorDurationUpgraded : sensorDuration;
        public float SensorCooldown(bool upgraded) => upgraded ? sensorCooldownUpgraded : sensorCooldown;
        public float SensorRange(bool upgraded) => upgraded ? sensorRangeUpgraded : sensorRange;

        /// <summary>Thời gian hiệu lực (0 với Dash tức thời) và hồi chiêu của kỹ năng ở bậc hiện tại.</summary>
        public float Duration(Skill skill, bool upgraded) => skill switch
        {
            Skill.BurstSprint => BurstDuration(upgraded), Skill.HunterSensor => SensorDuration(upgraded), _ => 0
        };

        public float Cooldown(Skill skill, bool upgraded) => skill switch
        {
            Skill.BurstSprint => BurstCooldown(upgraded), Skill.Dash => DashCooldown(upgraded), Skill.HunterSensor => SensorCooldown(upgraded), _ => 0
        };
    }
}
