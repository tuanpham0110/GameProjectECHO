using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// GDD 4.3.9 và 6.9.5: cường độ phản hồi khi Hunter tiếp cận. Nhịp tim tăng theo cả khoảng cách lẫn cấp nguy hiểm;
    /// nhiễu màn hình và nhiễu âm tăng khi Hunter đến gần. Tách thành hàm thuần để test và để HUD, âm thanh dùng chung.
    /// </summary>
    public static class HunterFeedback
    {
        public const int MaxThreat = 4;
        /// <summary>Đang bị đuổi thì luôn coi như Hunter ở khá gần.</summary>
        public const float ChaseCloseness = 0.6f;

        /// <summary>0 khi Hunter ở ngoài <paramref name="range"/>, 1 khi sát TAY.</summary>
        public static float Closeness(float distance, float range, bool chasing)
        {
            float closeness = Mathf.Clamp01(1 - distance / Mathf.Max(0.01f, range));
            return chasing ? Mathf.Max(closeness, ChaseCloseness) : closeness;
        }

        /// <summary>0 ở cấp 1, 1 ở cấp 4.</summary>
        public static float Danger(int threat) => Mathf.Clamp01((threat - 1) / (float)(MaxThreat - 1));

        /// <summary>Cường độ nhịp tim 0..1: 70% do khoảng cách, 30% do cấp nguy hiểm (GDD 4.3.9: tăng khi mức nguy hiểm tăng).</summary>
        public static float Heartbeat(float closeness, int threat) => Mathf.Clamp01(0.7f * Mathf.Clamp01(closeness) + 0.3f * Danger(threat));

        /// <summary>Khoảng cách giữa hai nhịp tim (s): chậm 1,15 s khi yên, nhanh 0,42 s khi nguy hiểm nhất.</summary>
        public static float BeatInterval(float heartbeat) => Mathf.Lerp(1.15f, 0.42f, Mathf.Clamp01(heartbeat));

        /// <summary>Cường độ nhiễu màn hình / nhiễu âm 0..1, tăng nhanh dần khi Hunter tiếp cận.</summary>
        public static float Static(float closeness) => Mathf.Clamp01(closeness) * Mathf.Clamp01(closeness);
    }
}
