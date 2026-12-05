using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Nhận root motion thay cho Animator rồi bỏ đi. Clip Humanoid không nướng Y (JumpAir) khi đó chỉ còn tư thế tương đối gốc,
    /// nên độ cao nhảy do CharacterController quyết định; thiếu component này thân TAY tự bay thêm 1 m theo clip.
    /// Đặt trên GameObject có Animator.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class RootMotionSink : MonoBehaviour
    {
        private void OnAnimatorMove() { }
    }
}
