using System;
using UnityEngine;

namespace ProjectEcho
{
    [Serializable]
    public struct HunterTier
    {
        [Min(0.1f)] public float speedRatio;
        [Min(0.1f)] public float sight;
        [Range(1, 360)] public float angle;
        [Min(0)] public float hearing;
        [Min(0)] public float reaction;
        [Min(0.1f)] public float searchSeconds;
        public HunterTier(float speedRatio, float angle, float hearing, float reaction, float searchSeconds)
        {
            this.speedRatio = speedRatio;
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
        public HunterTier patrol = new(0.8f, 90, 0, 0, 3);
        public HunterTier search = new(1, 110, 0, 0, 5);
        public HunterTier hunt = new(1.1f, 130, 15, 0, 7);
        public HunterTier lockdown = new(1.2f, 150, 15, 0, 9);
        [Tooltip("GDD Draft 7.2 vùng đỏ: TAY trong bán kính này là bị bắt (trừ chỗ nấp tuyệt đối hoặc bị vật cản chắn).")]
        [Min(0.1f)] public float captureRange = 1.5f;
        [Tooltip("GDD Draft 7.2 vùng xanh lá: khi đang đuổi và TAY trong bán kính này, Hunter lao thẳng vào TAY.")]
        [Min(0.1f)] public float attackRange = 3;
        [Min(0.1f)] public float eyeHeight = 1.55f;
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
        [Min(0)] public float signalUncertainty = 1.25f;
        [Range(0, 1)] public float occludedHearing = 0.55f;
        [Tooltip("Khoảng cách Hunter nhận diện và xử lý cửa đóng trên tuyến đường.")] [Min(0.5f)] public float doorSearchRadius = 2.2f;
        [Tooltip("Gameplay Specification tr. 35: nấp tương đối quá 30 giây có nguy cơ bị kiểm tra (tr. 19 ghi 20 giây cho nằm/ngồi).")]
        [Min(1)] public float relativeHideCheckSeconds = 30;
        public LayerMask obstructionMask = ~0;

        public HunterTier ForLevel(int level) => level switch
        {
            4 => lockdown, 3 => hunt, 2 => search, _ => patrol
        };
    }
}
