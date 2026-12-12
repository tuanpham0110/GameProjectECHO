using UnityEngine;

namespace ProjectEcho
{
    /// <summary>Cử chỉ một lần của TAY. Throw chưa có clip (GDD 4.1.9 ThrowItem) nên lớp hoạt ảnh bỏ qua.</summary>
    public enum TayGesture { None, PickLow, PickHigh, OpenDoor, PushButton, PlaceMine, Throw }

    public abstract class Interactable : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public virtual Vector3 Point => transform.position;
        /// <summary>
        /// &gt; 0: tương tác có thời gian (giữ F, đứng yên, vẫn xoay camera được; GDD 4.5.3, 4.5.6). <see cref="Interact"/> chỉ được
        /// gọi khi giữ đủ thời gian.
        /// </summary>
        public virtual float HoldSeconds => 0;
        /// <summary>false: tạm không tương tác được nên InteractionSystem bỏ qua (ví dụ vật phẩm trong tủ chưa mở).</summary>
        public virtual bool Available => true;
        /// <summary>Bắt đầu hoặc kết thúc giữ F. <paramref name="cancelled"/>: nhả phím, di chuyển hoặc đổi mục tiêu trước khi đủ thời gian.</summary>
        public virtual void HoldChanged(PlayerController player, bool holding, bool cancelled) { }
        public virtual void ResetRun() { }
        /// <summary>Cử chỉ TAY phát khi tương tác xong (chỉ là hoạt ảnh).</summary>
        public virtual TayGesture GestureFor(PlayerController player) => TayGesture.None;

        /// <summary>Nhặt dưới sàn khi điểm tương tác thấp hơn tầm gối, còn lại nhặt ngang người.</summary>
        protected TayGesture PickGesture(PlayerController player) =>
            Point.y - player.transform.position.y < 0.55f ? TayGesture.PickLow : TayGesture.PickHigh;
        public abstract void Interact(PlayerController player);
    }
}
