using UnityEngine;

namespace ProjectEcho
{
    public abstract class Interactable : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public virtual Vector3 Point => transform.position;
        /// <summary>
        /// &gt; 0: tương tác có thời gian (giữ F, đứng yên, vẫn xoay camera được; Spec tr. 18, 49). <see cref="Interact"/> chỉ được
        /// gọi khi giữ đủ thời gian.
        /// </summary>
        public virtual float HoldSeconds => 0;
        /// <summary>false: tạm không tương tác được nên InteractionSystem bỏ qua (ví dụ vật phẩm trong tủ chưa mở).</summary>
        public virtual bool Available => true;
        /// <summary>Bắt đầu hoặc kết thúc giữ F. <paramref name="cancelled"/>: nhả phím, di chuyển hoặc đổi mục tiêu trước khi đủ thời gian.</summary>
        public virtual void HoldChanged(PlayerController player, bool holding, bool cancelled) { }
        public virtual void ResetRun() { }
        public abstract void Interact(PlayerController player);
    }
}
