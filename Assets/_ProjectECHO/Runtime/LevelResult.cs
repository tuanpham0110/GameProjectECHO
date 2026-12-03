using UnityEngine;

namespace ProjectEcho
{
    /// <summary>Kết quả một lượt chơi: sao (GDD 6.8.7) và xu (GDD 4.4.5).</summary>
    public readonly struct LevelResult
    {
        /// <summary>GDD 6.8.7: 2 sao khi còn dư ≥ 0,3 × tổng thời gian (Q20 chốt ≥) và bị bắt ≤ 2 lần.</summary>
        public const float TwoStarTime = 0.3f;
        public const int TwoStarCaptures = 2;
        /// <summary>GDD 6.8.7: 3 sao khi còn dư ≥ 0,5 × tổng thời gian và không bị bắt lần nào.</summary>
        public const float ThreeStarTime = 0.5f;
        /// <summary>GDD 4.4.5: xu = 100 + số giây còn lại (Q05: làm tròn xuống).</summary>
        public const int BaseCoins = 100;

        public bool Completed { get; }
        public int Stars { get; }
        public int Coins { get; }
        public float Remaining { get; }
        public int Captures { get; }

        private LevelResult(bool completed, int stars, int coins, float remaining, int captures)
        {
            Completed = completed;
            Stars = stars;
            Coins = coins;
            Remaining = remaining;
            Captures = captures;
        }

        /// <param name="captures">Số lần bị bắt, không gồm lần được Giáp bảo vệ (GDD 4.4.4).</param>
        public static LevelResult Evaluate(bool completed, float remaining, float timeLimit, int captures)
        {
            remaining = Mathf.Max(0, remaining);
            captures = Mathf.Max(0, captures);
            // GDD 6.8.7: thất bại do hết giờ thì không có sao và coi như chưa hoàn thành; xu chỉ nhận khi hoàn thành.
            if (!completed) return new LevelResult(false, 0, 0, remaining, captures);
            int stars = 1;
            if (Reaches(remaining, ThreeStarTime * timeLimit) && captures == 0) stars = 3;
            else if (Reaches(remaining, TwoStarTime * timeLimit) && captures <= TwoStarCaptures) stars = 2;
            return new LevelResult(true, stars, BaseCoins + Mathf.FloorToInt(remaining), remaining, captures);
        }

        /// <summary>So sánh ≥ có dung sai 1 ms: 0,3f × 720 trong float là 216,0000086 nên đúng 216 s vẫn phải đạt ngưỡng.</summary>
        private static bool Reaches(float remaining, float threshold) => remaining >= threshold - 0.001f;
    }
}
