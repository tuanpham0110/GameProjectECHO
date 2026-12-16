using System;
using UnityEngine;

namespace ProjectEcho
{
    [Serializable]
    public struct HunterTier
    {
        [Min(0.1f)] public float patrolSpeed;
        [Tooltip("Tỷ lệ tốc độ truy đuổi so với TAY (GDD 4.3.5).")]
        [Min(0.1f)] public float chaseRatio;
        [Min(0.1f)] public float sight;
        [Range(1, 360)] public float angle;
        [Min(0)] public float hearing;
        [Min(0)] public float reaction;
        [Min(0.1f)] public float searchSeconds;

        public float ChaseSpeed(PlayerTuning tay, bool runs) =>
            chaseRatio * (runs ? tay.sprintSpeed : tay.forwardSpeed);

        public HunterTier(float patrolSpeed, float chaseRatio, float angle, float hearing, float reaction, float searchSeconds)
        {
            this.patrolSpeed = patrolSpeed;
            this.chaseRatio = chaseRatio;
            sight = 8;
            this.angle = angle;
            this.hearing = hearing;
            this.reaction = reaction;
            this.searchSeconds = searchSeconds;
        }
    }

    [CreateAssetMenu(menuName = "Project ECHO/Hunter Profile")]
    public sealed class HunterProfile : ScriptableObject
    {
        // GDD 2.4.3: nhìn thấy TAY là chuyển Chase ngay, không có thanh nghi ngờ, nên reaction mặc định = 0.
        public HunterTier patrol = new(1.5f, 0.8f, 90, 0, 0, 3);
        public HunterTier search = new(1.8f, 1f, 110, 0, 0, 5);
        public HunterTier hunt = new(3.2f, 1.1f, 130, 15, 0, 7);
        public HunterTier lockdown = new(3.8f, 1.2f, 150, 15, 0, 9);
        [Tooltip("GDD 4.3.5: phạm vi bắt 1,5 m ở mọi cấp (trừ chỗ nấp tuyệt đối hoặc bị vật cản chắn).")]
        [Min(0.1f)] public float captureRange = 1.5f;
        [Tooltip("\"vùng tấn công\" (GDD 4.3.6) chưa có số; 3 m là số tài liệu cũ. Đang đuổi và TAY trong bán kính này thì Hunter lao thẳng vào TAY.")]
        [Min(0.1f)] public float attackRange = 3;
        [Tooltip("GDD 2.4.1.2: bật đèn pin (T) khiến Hunter dễ nhận biết TAY hơn nhưng không ghi số; ×1,5 tầm nhìn là số tạm, chờ chốt.")]
        [Min(1)] public float lightSightMultiplier = 1.5f;
        [Min(0.1f)] public float eyeHeight = 1.85f;
        [Tooltip("Độ cao Hunter có thể với tay tới, không thay đổi tầm nhìn hay bán kính bắt ngang.")]
        [Min(0.1f)] public float reachHeight = 2.5f;
        [Min(0.1f)] public float investigateSeconds = 4;
        [Tooltip("Thời gian tối đa Hunter cấp 4 phục kích tại Relay/cổng trước khi quay lại tìm kiếm.")]
        [Min(0.1f)] public float ambushSeconds = 8;
        [Min(0.1f)] public float repathSeconds = 0.22f;
        [Min(0.1f)] public float stuckSeconds = 1.6f;
        [Tooltip("Minimum movement speed before a moving agent is considered stalled (m/s).")]
        [Min(0)] public float stuckSpeed = 0.05f;
        [Tooltip("Consecutive stalled repaths before rebinding to the nearest visible NavMesh point.")]
        [Min(1)] public int stuckRecoveryAttempts = 3;
        [Min(0.1f)] public float recoverySampleRadius = 1.25f;
        [Tooltip("Final portion of stun spent recovering; does not extend the total stun duration.")]
        [Min(0)] public float recoverySeconds = 0.45f;
        [Tooltip("Độ lệch vị trí khi Hunter nhận tín hiệu; số tài liệu cũ, GDD không có.")]
        [Min(0)] public float signalUncertainty = 1.25f;
        [Tooltip("Hệ số tầm nghe khi bị tường chắn; số tài liệu cũ, GDD không có.")]
        [Range(0, 1)] public float occludedHearing = 0.55f;
        [Tooltip("Khoảng cách Hunter nhận diện và xử lý cửa đóng trên tuyến đường.")] [Min(0.5f)] public float doorSearchRadius = 2.2f;
        [Tooltip("GDD 4.5.5 nói nấp tương đối quá lâu có thể bị kiểm tra nhưng không ghi số; 30 giây là số tài liệu cũ.")]
        [Min(1)] public float relativeHideCheckSeconds = 30;
        public LayerMask obstructionMask = ~0;

        public HunterTier ForLevel(int level) => level switch
        {
            4 => lockdown, 3 => hunt, 2 => search, _ => patrol
        };
    }
}
