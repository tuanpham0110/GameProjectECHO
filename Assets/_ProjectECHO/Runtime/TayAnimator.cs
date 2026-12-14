using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectEcho
{
    /// <summary>
    /// Hoạt ảnh TAY bằng rig Humanoid (Art/Characters/TAY/Animations). Lớp 0: di chuyển, cúi (tiến/lùi/trái/phải theo MoveX, MoveZ),
    /// nhảy, đáp, đứng dậy. Lớp 1 (toàn thân)
    /// và lớp 2 (nửa trên, mask) cùng phát cử chỉ: đứng yên thì lớp 1 thắng, đang đi thì chỉ nửa trên làm động tác để chân vẫn bước.
    /// Clip thiếu so với GDD 4.1.9 (bị bắt, nằm, nấp, ném, lướt…) không được thay bằng clip giả: bị bắt và lướt nghiêng node Visual,
    /// nằm nấp đặt dáng đứng yên nằm sấp bằng cách xoay node Visual, các chỗ nấp khác dùng tư thế cúi.
    /// Gắn trên node "Visual" con của TAY, thay <see cref="TayAvatar"/> khi có model rig.
    /// </summary>
    public sealed class TayAnimator : MonoBehaviour
    {
        public static readonly int SpeedId = Animator.StringToHash("Speed");
        public static readonly int CadenceId = Animator.StringToHash("Cadence");
        /// <summary>Hướng đi khi cúi theo trục của TAY (x phải, z trước), chia cho tốc độ bàn chân clip cúi, dài tối đa 1.</summary>
        public static readonly int MoveXId = Animator.StringToHash("MoveX"), MoveZId = Animator.StringToHash("MoveZ");
        public const int FullLayer = 1, UpperLayer = 2;
        public const string Locomotion = "Locomotion", Crouch = "Crouch", JumpAir = "JumpAir", Land = "Land", StandUp = "StandUp", Empty = "Empty", Unlock = "Unlock";

        public PlayerController player;
        public Animator animator;
        [Tooltip("Tốc độ bàn chân (m/s) của clip Run = ngưỡng Run trong blend tree; nhanh hơn thì tăng nhịp phát tới cadenceLimit.")]
        [Min(0.1f)] public float runSpeed = 2.6f;
        [Tooltip("Tốc độ bàn chân (m/s) của clip CrouchWalk.")]
        [Min(0.1f)] public float crouchSpeed = 0.9f;
        [Tooltip("Nhịp phát tối đa; nhanh hơn nữa (Dash) thì chấp nhận trượt chân.")]
        [Range(1, 3)] public float cadenceLimit = 2;
        [Range(0, 30)] public float dashLean = 12;
        [Tooltip("Camera gần đầu hơn khoảng này thì chỉ còn đổ bóng, model không che màn hình.")]
        [Min(0)] public float cameraClearance = 0.35f;
        [Header("Nằm nấp (chưa có clip Prone, GDD 4.1.9)")]
        [Tooltip("Hạ người về trước bao nhiêu độ khi đã nằm trong chỗ nấp kiểu Nằm.")]
        [Range(0, 90)] public float proneTilt = 90;
        [Tooltip("Lùi node Visual về sau (m) để thân nằm giữa điểm nấp thay vì dài ra trước mặt.")]
        public float proneCenter = 0.75f;
        [Tooltip("Nâng node Visual (m) để ngực và mặt không xuyên sàn khi nằm.")]
        public float proneLift = 0.27f;

        private Renderer[] renderers;
        private ShadowCastingMode[] shadowModes;
        private bool tucked;
        private Camera view;
        private Vector3 lastPosition;
        private float speed, airTime, act, moving, dash, captured, prone;
        private bool wasCrouched, repeatingRelay;
        private string baseState, action;
        private float actionTime;
        private bool frozen;
        private float frozenSpeed = 1;

        public string BaseState => baseState;
        public string Action => action;

        private void Awake()
        {
            if (player == null) player = GetComponentInParent<PlayerController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            renderers = GetComponentsInChildren<Renderer>(true);
            shadowModes = new ShadowCastingMode[renderers.Length];
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.Gestured += OnGesture;
                lastPosition = player.transform.position;
            }
            baseState = null;
            action = null;
            wasCrouched = repeatingRelay = false;
            speed = airTime = act = moving = dash = captured = prone = 0;
        }

        private void OnDisable()
        {
            if (player != null) player.Gestured -= OnGesture;
            Freeze(animator, false, ref frozen, ref frozenSpeed);
        }

        /// <summary>
        /// Lưu <c>animator.speed</c> và đặt 0 khi bắt đầu Pause, trả lại giá trị cũ khi hết Pause. Trả về true khi đang đóng băng
        /// (bỏ qua cập nhật trạng thái để các bộ đếm và blend không chạy tiếp).
        /// </summary>
        internal static bool Freeze(Animator animator, bool paused, ref bool frozen, ref float savedSpeed)
        {
            if (paused == frozen) return frozen;
            frozen = paused;
            if (animator == null) return frozen;
            if (paused)
            {
                savedSpeed = animator.speed;
                animator.speed = 0;
            }
            else animator.speed = savedSpeed;
            return frozen;
        }

        private void OnGesture(TayGesture gesture)
        {
            string state = gesture switch
            {
                TayGesture.PickLow => "PickLow",
                TayGesture.PickHigh => "PickHigh",
                TayGesture.OpenDoor => "OpenDoor",
                TayGesture.PushButton => "PushButton",
                TayGesture.PlaceMine => "PlaceMine",
                _ => null // Throw: chưa có clip ThrowItem
            };
            if (state != null) PlayAction(state);
        }

        /// <summary>
        /// Phát cử chỉ một lần. Controller thiếu clip của cử chỉ (rig chưa đủ hoạt ảnh) thì bỏ qua, TAY giữ dáng di chuyển
        /// thay vì treo lớp toàn thân ở một state không tồn tại.
        /// </summary>
        private void PlayAction(string state)
        {
            if (animator == null || !animator.isActiveAndEnabled || !Has(FullLayer, state)) return;
            repeatingRelay = false;
            action = state;
            actionTime = 0;
            animator.CrossFadeInFixedTime(state, 0.12f, FullLayer, 0);
            if (Has(UpperLayer, state)) animator.CrossFadeInFixedTime(state, 0.12f, UpperLayer, 0);
        }

        private bool Has(int layer, string state) =>
            animator.runtimeAnimatorController != null && layer < animator.layerCount && animator.HasState(layer, Animator.StringToHash(state));

        private void LateUpdate()
        {
            if (player == null || animator == null) return;
            // Pause: đóng băng Animator tại đúng tư thế hiện tại (kể cả đang bị bắt hoặc đang làm cử chỉ), không blend ra.
            if (Freeze(animator, GameClock.Paused, ref frozen, ref frozenSpeed)) return;
            if (animator.runtimeAnimatorController == null)
            {
                baseState = action = null;
                lastPosition = player.transform.position;
                TuckForCamera();
                return;
            }
            float delta = Time.deltaTime;
            if (delta <= 0) return;
            Vector3 position = player.transform.position;
            Vector3 velocity = (position - lastPosition) / delta;
            lastPosition = position;
            if (velocity.sqrMagnitude > 900) velocity = Vector3.zero; // dịch chuyển tức thời (respawn, vào chỗ nấp)
            float flat = new Vector2(velocity.x, velocity.z).magnitude;

            bool hiding = player.IsHiding;
            bool isCaptured = player.Level != null && player.Level.game.State.Current == GameState.Captured;
            bool grounded = player.Grounded || hiding;
            bool lying = player.IsLyingHidden && !isCaptured;
            bool crouched = (player.IsCrouched || hiding || isCaptured) && !lying;
            speed = Smooth(speed, hiding || isCaptured ? 0 : flat, 10, delta);
            airTime = grounded ? 0 : airTime + delta;
            moving = Smooth(moving, speed > 0.6f ? 1 : 0, 8, delta);
            dash = Smooth(dash, player.IsDashing ? 1 : 0, 20, delta);
            captured = Smooth(captured, isCaptured ? 1 : 0, 8, delta);
            prone = Smooth(prone, lying ? 1 : 0, 6, delta);

            animator.SetFloat(SpeedId, speed);
            Vector3 local = hiding || isCaptured ? Vector3.zero : player.transform.InverseTransformDirection(velocity);
            var direction = Vector2.ClampMagnitude(new Vector2(local.x, local.z) / crouchSpeed, 1);
            animator.SetFloat(MoveXId, direction.x, 0.1f, delta);
            animator.SetFloat(MoveZId, direction.y, 0.1f, delta);
            animator.SetFloat(CadenceId, Mathf.Clamp(speed / (crouched ? crouchSpeed : runSpeed), 1, cadenceLimit));
            TickBase(grounded, crouched, lying);
            TickAction(delta);

            // Lướt: chưa có clip Dash nên chồm người tới trước; bị bắt: chưa có clip Captured nên ngả người, ngồi thụp (cúi);
            // nằm nấp: chưa có clip Prone nên dáng đứng yên ngả hẳn về trước thành nằm sấp, thân nằm giữa điểm nấp.
            transform.localRotation = Quaternion.Euler(dashLean * dash - 14 * captured + proneTilt * prone, 0, 0);
            transform.localPosition = new Vector3(0, proneLift * prone, -proneCenter * prone);
            TuckForCamera();
        }

        private void TickBase(bool grounded, bool crouched, bool lying)
        {
            string target;
            bool finished = baseState != null && Finished(0, baseState, 0.95f);
            if (!grounded && (airTime > 0.3f || player.VerticalSpeed > 1)) target = JumpAir;
            else if (lying) target = Locomotion;
            else if (crouched) target = Crouch;
            else if (baseState == JumpAir) target = airTime == 0 && speed < 1.2f ? Land : Locomotion;
            else if (wasCrouched && speed < 0.6f) target = StandUp;
            else if (baseState is Land or StandUp && !finished && speed < 0.6f) target = baseState;
            else target = Locomotion;
            wasCrouched = crouched;
            if (target == baseState) return;
            float fade = target == JumpAir ? 0.1f : target == Land ? 0.06f : 0.22f;
            animator.CrossFadeInFixedTime(target, fade, 0);
            baseState = target;
        }

        private void TickAction(float delta)
        {
            if (animator.layerCount <= FullLayer) return;
            bool working = player.IsWorking;
            if (working && action != Unlock) PlayAction(Unlock);
            // GDD 4.1.9: chỉ lặp thao tác khi đứng trước bảng điều khiển, không bấm vào không khí khi di chuyển.
            bool usingRelay = AtRelayPanel();
            if (usingRelay && action == null) RepeatRelay();
            if (action != null)
            {
                actionTime += delta;
                bool done = action == Unlock ? !working : Finished(FullLayer, action, 1) || actionTime > 6;
                bool interrupted = (repeatingRelay && !usingRelay) || player.IsHiding || !player.Grounded || player.Level?.game?.State.Current == GameState.Captured;
                if (!interrupted && done && usingRelay && action == "PushButton") RepeatRelay();
                else if (done || interrupted)
                {
                    action = null;
                    animator.CrossFadeInFixedTime(Empty, 0.15f, FullLayer);
                    if (Has(UpperLayer, Empty)) animator.CrossFadeInFixedTime(Empty, 0.15f, UpperLayer);
                }
            }
            act = Smooth(act, action != null ? 1 : 0, action != null ? 14 : 8, delta);
            bool upper = animator.layerCount > UpperLayer;
            animator.SetLayerWeight(FullLayer, upper ? act * (1 - moving) : act);
            if (upper) animator.SetLayerWeight(UpperLayer, act * moving);
        }

        private void RepeatRelay()
        {
            PlayAction("PushButton");
            repeatingRelay = action == "PushButton";
        }

        private bool AtRelayPanel()
        {
            var level = player.Level;
            if (level == null || level.relay == null || level.game == null || !level.game.CanAct || level.game.Mission.Relay != RelayState.Transmitting ||
                !level.IsInRelayRange || !player.Grounded || player.IsCrouched || player.IsHiding || speed > 0.2f) return false;
            Vector3 offset = level.relay.transform.position - player.transform.position;
            offset.y = 0;
            return offset.sqrMagnitude <= 1.5f * 1.5f && Vector3.Dot(level.relay.transform.forward, offset.normalized) >= 0.5f &&
                Vector3.Dot(player.transform.forward, offset.normalized) >= 0.7f;
        }

        /// <summary>Trạng thái một lần đã phát gần hết. Ngay sau CrossFade, Animator còn báo trạng thái cũ nên phải so tên.</summary>
        private bool Finished(int layer, string state, float fraction)
        {
            if (animator.IsInTransition(layer)) return false;
            var info = animator.GetCurrentAnimatorStateInfo(layer);
            return info.shortNameHash == Animator.StringToHash(state) && info.normalizedTime >= fraction;
        }

        private void TuckForCamera()
        {
            if (view == null) view = Camera.main;
            if (view == null) return;
            bool close = (view.transform.position - (player.view != null ? player.view.Pivot : player.Eye)).sqrMagnitude < cameraClearance * cameraClearance;
            if (close == tucked) return;
            tucked = close;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (close)
                {
                    shadowModes[i] = renderers[i].shadowCastingMode;
                    renderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                else renderers[i].shadowCastingMode = shadowModes[i];
            }
        }

        private static float Smooth(float current, float target, float rate, float delta) =>
            Mathf.Lerp(current, target, 1 - Mathf.Exp(-rate * delta));
    }
}
