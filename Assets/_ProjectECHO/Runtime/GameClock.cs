using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Đồng hồ trình diễn của thế giới game: dừng khi Pause. Dùng cho chuyển động thủ tục (cánh cửa, nắp tủ) và hoạt ảnh nhân vật
    /// để mọi thứ đứng yên cùng lúc với logic gameplay (game không dùng Time.timeScale). GameManager đang bật là nguồn trạng thái.
    /// </summary>
    public static class GameClock
    {
        private static GameManager source;

        /// <summary>Đang tạm dừng (Pause), kể cả Pause mở ra từ lúc bị bắt.</summary>
        public static bool Paused => source != null && source.State.Current == GameState.Paused;

        /// <summary>Time.deltaTime, hoặc 0 khi đang Pause.</summary>
        public static float Delta => Paused ? 0 : Time.deltaTime;

        internal static void Attach(GameManager game) => source = game;

        internal static void Detach(GameManager game)
        {
            if (source == game) source = null;
        }
    }
}
