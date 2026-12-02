using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Điều khiển hoạt ảnh model Hunter (Art/Characters/Hunter): Animator chỉ có một trạng thái Locomotion trộn Idle↔Walk
    /// theo tham số Move, nhịp bước theo Cadence để chân khớp tốc độ NavMeshAgent. Trạng thái không có clip riêng
    /// (choáng, bắt, phục kích) được làm thủ tục trên node Visual: khụy, rung, chồm về phía TAY. Gắn trên node "Visual".
    /// </summary>
    public sealed class HunterAvatar : MonoBehaviour
    {
        public static readonly int MoveId = Animator.StringToHash("Move");
        public static readonly int CadenceId = Animator.StringToHash("Cadence");

        public HunterBrain hunter;
        public Animator animator;
        [Tooltip("Tốc độ (m/s) mà clip Walk khớp chân ở Cadence = 1, đã nhân tỉ lệ model.")]
        [Min(0.1f)] public float clipSpeed = 0.95f;
        [Tooltip("Dưới tốc độ này Hunter coi như đứng yên (Idle).")]
        [Min(0.01f)] public float moveThreshold = 0.35f;
        [Tooltip("Giới hạn nhịp bước. Chase cấp 4 nhanh gấp ~6 lần clip; chặn trên để chân không rung loạn, chấp nhận trượt nhẹ.")]
        public Vector2 cadenceRange = new(0.75f, 3.2f);
        [Header("Tư thế thủ tục")]
        [Range(0, 20)] public float chaseLean = 9;
        [Range(0, 40)] public float stunSlump = 22;
        [Range(0, 30)] public float captureLunge = 14;

        private Vector3 lastPosition;
        private float speed, move, lean, slump, lunge, shake;

        private void Awake()
        {
            if (hunter == null) hunter = GetComponentInParent<HunterBrain>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            lastPosition = hunter != null ? hunter.transform.position : transform.position;
            speed = move = lean = slump = lunge = 0;
        }

        private void LateUpdate()
        {
            if (hunter == null) return;
            float delta = Time.deltaTime;
            if (delta <= 0) return;
            Vector3 position = hunter.transform.position;
            Vector3 velocity = Vector3.ProjectOnPlane(position - lastPosition, Vector3.up) / delta;
            lastPosition = position;
            if (velocity.sqrMagnitude > 900) velocity = Vector3.zero; // ResetRun/Warp dịch chuyển tức thời
            speed = Smooth(speed, velocity.magnitude, 10, delta);

            var state = hunter.Current;
            bool stunned = state == HunterState.Stunned;
            bool capturing = state == HunterState.Capture;
            move = Smooth(move, speed > moveThreshold && !stunned && !capturing ? 1 : 0, 8, delta);
            float cadence = Mathf.Lerp(1, Mathf.Clamp(speed / clipSpeed, cadenceRange.x, cadenceRange.y), move);
            if (stunned) cadence = 0.18f;             // gần như đông cứng, chỉ còn co giật nhẹ
            else if (hunter.EmpRemaining > 0) cadence *= 0.8f;
            if (animator != null)
            {
                animator.SetFloat(MoveId, move);
                animator.SetFloat(CadenceId, cadence);
            }

            bool chasing = state == HunterState.Chase;
            lean = Smooth(lean, chasing ? chaseLean * move : 0, 6, delta);
            slump = Smooth(slump, stunned ? 1 : 0, stunned ? 14 : 5, delta);
            lunge = Smooth(lunge, capturing ? 1 : 0, 10, delta);
            shake = stunned ? Mathf.PerlinNoise(Time.time * 18, 0.3f) - 0.5f : 0;
            transform.localPosition = new Vector3(0, -0.12f * slump, 0.18f * lunge);
            transform.localRotation = Quaternion.Euler(lean + stunSlump * slump + captureLunge * lunge, 0, shake * 9 * slump);
        }

        private static float Smooth(float current, float target, float rate, float delta) =>
            Mathf.Lerp(current, target, 1 - Mathf.Exp(-rate * delta));
    }
}
