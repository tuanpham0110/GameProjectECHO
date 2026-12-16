using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Điều khiển hoạt ảnh model Hunter (Art/Characters/Hunter). Lớp 0: Locomotion trộn Idle(0)↔Walk(1)↔FastWalk(1,5)↔Run(2) theo Move (từ cấp báo động),
    /// nhịp bước theo Cadence để chân khớp tốc độ NavMeshAgent; trạng thái AI có clip riêng (Hunter_Actions.fbx): Ambush cúi rình,
    /// đứng tìm dưới bàn, kiểm tra chỗ nấp, phá Decoy, choáng, bắt. Lớp 1 (nửa trên): gầm khi bắt đầu đuổi, giật khi dính EMP.
    /// Controller thiếu trạng thái nào thì trạng thái đó dùng tư thế thủ tục cũ trên node Visual. Gắn trên node "Visual".
    /// </summary>
    public sealed class HunterAvatar : MonoBehaviour
    {
        public static readonly int MoveId = Animator.StringToHash("Move");
        public static readonly int CadenceId = Animator.StringToHash("Cadence");
        // FastWalk có hai bước dài 1,26 m trong 0,9 giây trên model cao 2,35 m.
        public const float FastWalkSpeed = 2.8f;
        public const float FastWalkMove = 1.5f;
        public const int UpperLayer = 1;
        public const string Locomotion = "Locomotion", Prowl = "Prowl", LookLow = "LookLow", Expose = "Expose", Smash = "Smash",
            Stunned = "Stunned", Capture = "Capture", Roar = "Roar", Jolt = "Jolt", Empty = "Empty";

        public HunterBrain hunter;
        public Animator animator;
        [Tooltip("Tốc độ (m/s) mà clip Walk khớp chân ở Cadence = 1, đã nhân tỉ lệ model.")]
        [Min(0.1f)] public float clipSpeed = 0.95f;
        [Tooltip("Tốc độ (m/s) mà clip Run khớp chân ở Cadence = 1, đã nhân tỉ lệ model.")]
        [Min(0.1f)] public float runClipSpeed = 2.5f;
        [Tooltip("Tốc độ (m/s) mà clip đi cúi rình khớp chân ở Cadence = 1, đã nhân tỉ lệ model.")]
        [Min(0.1f)] public float prowlClipSpeed = 0.8f;
        [Tooltip("Dưới tốc độ này Hunter coi như đứng yên (Idle).")]
        [Min(0.01f)] public float moveThreshold = 0.35f;
        [Tooltip("Giới hạn nhịp bước; chặn trên để chân không rung loạn, chấp nhận trượt nhẹ.")]
        public Vector2 cadenceRange = new(0.75f, 4.3f);
        [Header("Tư thế thủ tục (khi controller thiếu clip)")]
        [Range(0, 20)] public float chaseLean = 9;
        [Range(0, 40)] public float stunSlump = 22;
        [Range(0, 30)] public float captureLunge = 14;

        private Vector3 lastPosition;
        private float speed, move, lean, slump, lunge, shake, exposeTime, upper;
        private HunterState previous;
        private bool wasEmp;
        private string baseState, upperState;
        private bool frozen;
        private float frozenSpeed = 1;

        public string BaseState => baseState;
        public string UpperState => upperState;

        private void Awake()
        {
            if (hunter == null) hunter = GetComponentInParent<HunterBrain>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            lastPosition = hunter != null ? hunter.transform.position : transform.position;
            speed = move = lean = slump = lunge = exposeTime = upper = 0;
            baseState = upperState = null;
            if (hunter != null)
            {
                previous = hunter.Current;
                hunter.HideChecked += OnHideChecked;
            }
        }

        private void OnDisable()
        {
            if (hunter != null) hunter.HideChecked -= OnHideChecked;
            TayAnimator.Freeze(animator, false, ref frozen, ref frozenSpeed);
        }

        private void OnHideChecked()
        {
            if (exposeTime <= 0) exposeTime = 0.95f;
        }

        private void LateUpdate()
        {
            if (hunter == null) return;
            // Pause: giữ nguyên tư thế (kể cả clip bắt giữ / choáng) và tư thế thủ tục cho tới khi chơi tiếp.
            if (TayAnimator.Freeze(animator, GameClock.Paused, ref frozen, ref frozenSpeed)) return;
            float delta = Time.deltaTime;
            if (delta <= 0) return;
            Vector3 position = hunter.transform.position;
            Vector3 velocity = Vector3.ProjectOnPlane(position - lastPosition, Vector3.up) / delta;
            lastPosition = position;
            if (velocity.sqrMagnitude > 900) velocity = Vector3.zero; // ResetRun/Warp dịch chuyển tức thời
            speed = Smooth(speed, velocity.magnitude, 10, delta);
            exposeTime = Mathf.Max(0, exposeTime - delta);

            var state = hunter.Current;
            bool stunned = state == HunterState.Stunned;
            bool capturing = state == HunterState.Capture;
            bool walking = speed > moveThreshold && !stunned && !capturing;
            bool chasing = state == HunterState.Chase;
            // Cấp báo động chọn dáng, tốc độ thực chỉ điều chỉnh nhịp chân (kể cả khi dính EMP).
            // Chuyển dần sang sải dài khi tăng tốc, trở về bước thường khi EMP làm chậm.
            float stride = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.85f, 2.65f, speed));
            float gait = !walking ? 0 : hunter.Runs ? 2 : Mathf.Lerp(1, FastWalkMove, stride);
            move = Smooth(move, gait, 8, delta);

            // Rình (cúi) chỉ khi phục kích hoặc đi đủ chậm để clip đi cúi không trượt chân.
            bool slow = speed <= prowlClipSpeed * cadenceRange.y;
            string target = capturing ? Capture
                : stunned ? Stunned
                : exposeTime > 0 ? Expose
                : hunter.SmashingDecoy ? Smash
                : state == HunterState.Ambush && slow ? Prowl
                : state == HunterState.Search && !walking ? LookLow
                : Locomotion;
            if (!Has(0, target)) target = Locomotion;
            bool prowling = target == Prowl;
            float gaitSpeed = prowling ? prowlClipSpeed : hunter.Runs ? runClipSpeed
                : Mathf.Lerp(clipSpeed, FastWalkSpeed, stride);
            // Tốc độ đo từ quãng đường thực đã bao gồm hiệu ứng EMP và tăng tốc.
            float cadence = Mathf.Lerp(1, Mathf.Clamp(speed / gaitSpeed, cadenceRange.x, cadenceRange.y), Mathf.Clamp01(move));
            if (stunned && target == Locomotion) cadence = 0.18f; // không có clip choáng: gần như đông cứng
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetFloat(MoveId, prowling ? Mathf.Clamp01(speed / prowlClipSpeed) : move);
                animator.SetFloat(CadenceId, target is Locomotion or Prowl ? cadence : 1);
                if (target != baseState)
                {
                    animator.CrossFadeInFixedTime(target, target is Capture or Expose ? 0.12f : 0.25f, 0);
                    baseState = target;
                }
                TickUpper(state, delta);
            }
            else
            {
                // Thiếu controller: chỉ dùng tư thế thủ tục. Khi gắn lại, phát lại trạng thái hiện tại.
                baseState = Locomotion;
                upperState = null;
                upper = 0;
            }
            previous = state;

            // Tư thế thủ tục chỉ còn cho trạng thái không có clip.
            bool stunClip = baseState == Stunned, captureClip = baseState == Capture;
            lean = Smooth(lean, chasing && hunter.Runs ? chaseLean * Mathf.Clamp01(move - 1) : 0, 6, delta);
            slump = Smooth(slump, stunned && !stunClip ? 1 : 0, stunned ? 14 : 5, delta);
            lunge = Smooth(lunge, capturing && !captureClip ? 1 : 0, 10, delta);
            shake = stunned && !stunClip ? Mathf.PerlinNoise(Time.time * 18, 0.3f) - 0.5f : 0;
            float floor = hunter.level != null ? hunter.level.FloorOffset(position) : 0;
            // Ở Idle đế chân thấp hơn gốc rig 2,3 cm. Giảm dần phần bù khi chuyển sang bước đi.
            float sole = 0.023f * (1 - Mathf.Clamp01(move));
            transform.localPosition = new Vector3(0, floor + sole - 0.12f * slump, 0.18f * lunge);
            transform.localRotation = Quaternion.Euler(lean + stunSlump * slump + captureLunge * lunge, 0, shake * 9 * slump);
        }

        /// <summary>Gầm khi vừa chuyển sang Chase, giật người khi vừa dính EMP; nửa thân dưới vẫn chạy theo lớp 0.</summary>
        private void TickUpper(HunterState state, float delta)
        {
            bool emp = hunter.EmpRemaining > 0;
            string cue = state == HunterState.Chase && previous is not (HunterState.Chase or HunterState.Stunned or HunterState.Recovery) ? Roar
                : emp && !wasEmp ? Jolt : null;
            wasEmp = emp;
            if (cue != null && Has(UpperLayer, cue) && baseState == Locomotion)
            {
                animator.CrossFadeInFixedTime(cue, 0.1f, UpperLayer, 0);
                upperState = cue;
            }
            if (upperState != null && (baseState != Locomotion || Finished(UpperLayer, upperState)))
            {
                animator.CrossFadeInFixedTime(Empty, 0.2f, UpperLayer);
                upperState = null;
            }
            upper = Smooth(upper, upperState != null ? 1 : 0, upperState != null ? 12 : 6, delta);
            if (animator.layerCount > UpperLayer) animator.SetLayerWeight(UpperLayer, upper);
        }

        private bool Finished(int layer, string state)
        {
            if (animator.IsInTransition(layer)) return false;
            var info = animator.GetCurrentAnimatorStateInfo(layer);
            return info.shortNameHash == Animator.StringToHash(state) && info.normalizedTime >= 0.92f;
        }

        private bool Has(int layer, string state) =>
            animator != null && animator.runtimeAnimatorController != null && layer < animator.layerCount && animator.HasState(layer, Animator.StringToHash(state));

        private static float Smooth(float current, float target, float rate, float delta) =>
            Mathf.Lerp(current, target, 1 - Mathf.Exp(-rate * delta));
    }
}
