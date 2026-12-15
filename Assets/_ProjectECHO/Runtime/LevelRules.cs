using System;
using UnityEngine;

namespace ProjectEcho
{
    public enum EscalationPolicy { VersusValidData, HighestReached }
    public enum Skill { None, BurstSprint, Dash, HunterSensor }
    // Thêm loại mới ở cuối để giữ nguyên giá trị đã serialize trong scene và layout (Emp = 0, Stun = 1, Armor = 2).
    public enum SupportItem { Emp, Stun, Armor, Decoy, Smoke }

    [CreateAssetMenu(menuName = "Project ECHO/Level Rules")]
    public sealed class LevelRules : ScriptableObject
    {
        public string levelId = "office-01";
        [Tooltip("Tên hiển thị ở menu chính và sảnh chuẩn bị.")] public string displayName = "Office · Level 03";
        [Min(1)] public int requiredData = 6;
        [Min(1)] public float timeLimit = 720;
        [Min(0.1f)] public float relaySeconds = 20;
        [Min(0.1f)] public float relayRadius = 3;
        [Tooltip("Bán kính tiếng ồn khi bắt đầu truyền Relay (GDD 2.4.1.4: tín hiệu Data Relay).")]
        [Min(0)] public float relayNoiseRadius = 15;
        public EscalationPolicy escalation = EscalationPolicy.VersusValidData;
        [Range(0, 0.99f)] public float searchThreshold = 0.30f;
        [Range(0, 0.99f)] public float huntThreshold = 0.70f;
        public bool invalidateCompletedRelay = true;
        [Min(0)] public int captureLoss = 2;
        [Min(0)] public float captureSeconds = 1.2f;
        [Min(0)] public float spawnProtection = 1.5f;
        [Tooltip("Duration of the non-blocking evidence pickup readout. Full text remains in the pause log.")]
        [Min(0)] public float evidenceReadoutSeconds = 5;
        [Tooltip("Duration of Hunter escalation, Relay Lockdown and exit-open HUD announcements.")]
        [Min(0.1f)] public float missionCueSeconds = 3.5f;
        [Tooltip("Chỉ dùng khi playtest: kỹ năng coi như đã mở dù hồ sơ chưa mở. Để trống trong bản bàn giao (GDD 6.8.4: kỹ năng mở theo tiến trình).")]
        public Skill[] playtestSkills = Array.Empty<Skill>();
        public Skill completionUnlock = Skill.BurstSprint;
        [Tooltip("Mô tả vị trí Relay trong briefing và HUD.")] public string relayLocation = "cạnh cổng thoát ở sảnh AETHER";
        [Tooltip("Mô tả vị trí cổng thoát trong briefing và HUD.")] public string exitLocation = "sảnh lễ tân, logo AETHER";

        public int GetThreat(int validData)
        {
            if (validData >= requiredData) return 4;
            float ratio = (float)validData / requiredData;
            if (ratio > huntThreshold) return 3;
            return ratio > searchThreshold ? 2 : 1;
        }

        private void OnValidate()
        {
            huntThreshold = Mathf.Max(huntThreshold, searchThreshold);
        }
    }
}
