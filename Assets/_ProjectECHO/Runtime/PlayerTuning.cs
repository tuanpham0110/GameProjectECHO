using UnityEngine;

namespace ProjectEcho
{
    [CreateAssetMenu(menuName = "Project ECHO/Player Tuning")]
    public sealed class PlayerTuning : ScriptableObject
    {
        [Min(0.1f)] public float forwardSpeed = 3.5f;
        [Min(0.1f)] public float backSpeed = 2.5f;
        [Min(0.1f)] public float strafeSpeed = 3.5f;
        [Min(0.1f)] public float sprintSpeed = 5;
        [Min(0.1f)] public float crouchSpeed = 1.7f;
        [Min(0.7f)] public float crouchHeight = 1.05f;
        [Tooltip("Chiều cao thân khi Nằm nấp (GDD 2.2.2 Prone). Không nhỏ hơn 2 × bán kính CharacterController.")]
        [Min(0.7f)] public float proneHeight = 0.7f;
        [Min(0.1f)] public float jumpHeight = 1.2f;
        [Min(0.1f)] public float gravity = 15;
        [Min(0.01f)] public float mouseSensitivity = 0.12f;
        [Min(0.1f)] public float interactionRange = 2.2f;
        [Tooltip("Gameplay Specification tr. 35: range to a hide entrance, in metres.")]
        [Min(0.1f)] public float hideInteractionRange = 1.5f;
        [Min(1)] public float scannerExposure = 20;
        [Tooltip("Minimum seconds off before re-enabling. Exposure also decays instead of resetting; 0 disables only this cooldown.")]
        [Min(0)] public float scannerCooldown = 2;
        [Tooltip("Exposure seconds removed per second with Scanner off. Group C playtest default.")]
        [Min(0)] public float scannerDecayRate = 1;
        [Min(0.1f)] public float scannerSignalRadius = 15;
        [Tooltip("Tầm chiếu của đèn Scanner (gán vào Light khi bắt đầu lượt). Tài liệu chưa quy định.")]
        [Min(0.5f)] public float scannerRange = 9;
        [Tooltip("Góc chiếu của đèn Scanner (độ). Tài liệu chưa quy định.")]
        [Range(5, 120)] public float scannerAngle = 50;

        [Header("Tiếng ồn cho Hunter (bán kính, m). Gameplay Specification tr. 14: Noise Event có bán kính xác định.")]
        [Min(0)] public float crouchStepNoise = 2;
        [Min(0)] public float walkStepNoise = 6;
        [Min(0)] public float sprintStepNoise = 13;
        [Min(0)] public float jumpNoise = 7;
        [Min(0)] public float dashNoise = 12;
        [Min(0)] public float doorNoise = 6;
        [Min(0)] public float stunNoise = 15;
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
        [Min(0.1f)] public float empRadius = 2;
        [Min(0.1f)] public float empSeconds = 8;
        [Tooltip("Hệ số tốc độ Hunter khi dính EMP (Gameplay Specification tr. 23, 31: giảm 50%).")]
        [Range(0.05f, 1)] public float empSlow = 0.5f;
        [Tooltip("Vận tốc ném Stun/Decoy/Smoke theo hướng camera và lên trên (m/s).")]
        [Min(0)] public float throwSpeed = 7;
        [Min(0)] public float throwLift = 3;
        [Min(0.1f)] public float stunRadius = 3.2f;
        [Min(0.1f)] public float stunSeconds = 5;
        [Min(0.1f)] public float enrageSeconds = 4;
        [Range(0, 1)] public float enrageBonus = 0.15f;
        [Tooltip("GDD Draft mục 9: Hunter bỏ hướng đi hiện tại, chạy tới đập nát Decoy, mất khoảng 6 giây.")]
        [Min(0.1f)] public float decoySeconds = 6;
        [Tooltip("GDD Draft mục 9, Spec: Hunter trong khói mất phương hướng 3–4 giây.")]
        [Min(0.1f)] public float smokeConfuseSeconds = 3.5f;
        [Tooltip("Bán kính vùng khói. Tài liệu chưa quy định, giá trị khởi điểm để playtest.")]
        [Min(0.5f)] public float smokeRadius = 3;
        [Tooltip("Gameplay Specification tr. 32: vùng khói chặn tầm nhìn trong 3–4 giây.")]
        [Min(0.5f)] public float smokeSeconds = 3.5f;
    }
}
