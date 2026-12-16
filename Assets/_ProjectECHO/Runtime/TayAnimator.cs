using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectEcho
{
    /// <summary>
    /// Hoạt ảnh TAY bằng rig Humanoid (Art/Characters/TAY/Animations). Lớp 0: di chuyển, cúi (tiến/lùi/trái/phải theo MoveX, MoveZ),
    /// nhảy, đáp, đứng dậy. Lớp 1 (toàn thân)
    /// và lớp 2 (nửa trên, mask) cùng phát cử chỉ: đứng yên thì lớp 1 thắng, đang đi thì chỉ nửa trên làm động tác để chân vẫn bước.
    /// Clip thiếu so với GDD 4.1.9 (bị bắt, nằm, nấp, ném, lướt…) không được thay bằng clip giả: bị bắt và lướt nghiêng node Visual,
    /// ném và nằm nấp điều khiển xương trên rig Humanoid, các chỗ nấp khác dùng tư thế cúi.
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
        private const float LieDownSeconds = 0.8f, ProneLoopSeconds = 2f, RiseSeconds = 0.55f;
        private float speed, airTime, act, moving, dash, captured, prone, tuckLegs;
        private bool wasCrouched, repeatingRelay;
        private string baseState, action;
        private float actionTime;
        private const float ThrowSeconds = 0.7f;
        private float throwRemaining;
        private Vector3 throwDirection;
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
            throwRemaining = 0;
            wasCrouched = repeatingRelay = false;
            speed = airTime = act = moving = dash = captured = prone = tuckLegs = 0;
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
            if (gesture == TayGesture.Throw)
            {
                // Vật phẩm đã rời tay ở PlayerEquipment.UseItem. Giữ hướng lúc thả dù camera quay sau đó.
                throwDirection = player.view != null ? player.view.Heading * Vector3.forward : player.transform.forward;
                throwRemaining = ThrowSeconds;
                return;
            }
            string state = gesture switch
            {
                TayGesture.PickLow => "PickLow",
                TayGesture.PickHigh => "PickHigh",
                TayGesture.OpenDoor => "OpenDoor",
                TayGesture.PushButton => "PushButton",
                TayGesture.PlaceMine => "PlaceMine",
                _ => null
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
            throwRemaining = 0;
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
            if (Freeze(animator, GameClock.Paused, ref frozen, ref frozenSpeed))
            {
                // Animator vẫn ghi tư thế clip khi speed = 0.
                if (prone > 0 || tuckLegs > 0) PoseProne(Mathf.SmoothStep(0, 1, prone));
                else if (throwRemaining > 0) PoseThrow();
                return;
            }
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
            prone = Mathf.MoveTowards(prone, lying ? 1 : 0, delta / (lying ? LieDownSeconds : RiseSeconds));
            bool narrow = player.CurrentHide != null && player.CurrentHide.prone && !player.CurrentHide.absolute;
            tuckLegs = Mathf.MoveTowards(tuckLegs, narrow ? 1 : 0, delta / 0.2f);

            animator.SetFloat(SpeedId, speed);
            Vector3 local = hiding || isCaptured ? Vector3.zero : player.transform.InverseTransformDirection(velocity);
            var direction = Vector2.ClampMagnitude(new Vector2(local.x, local.z) / crouchSpeed, 1);
            animator.SetFloat(MoveXId, direction.x, 0.1f, delta);
            animator.SetFloat(MoveZId, direction.y, 0.1f, delta);
            // Dáng nền Idle dài 3 s. Khi nằm, đồng bộ nhịp thở theo chu kỳ 2 s của GDD 4.1.9.
            float cadence = Mathf.Clamp(speed / (crouched ? crouchSpeed : runSpeed), 1, cadenceLimit);
            animator.SetFloat(CadenceId, lying ? 3f / ProneLoopSeconds : cadence);
            TickBase(grounded, crouched, lying);
            TickAction(delta);

            float weight = Mathf.SmoothStep(0, 1, prone);
            float tilt = proneTilt * weight;
            transform.localRotation = Quaternion.Euler(dashLean * dash - 14 * captured + tilt, 0, 0);
            if (weight > 0 || tuckLegs > 0) PoseProne(weight);
            else
            {
                float offset = player.Level != null && grounded && !hiding && !isCaptured
                    ? player.Level.FloorOffset(position) : 0;
                transform.localPosition = Vector3.up * offset;
            }
            if (hiding || isCaptured || player.IsWorking || weight > 0 || tuckLegs > 0) throwRemaining = 0;
            if (throwRemaining > 0)
            {
                throwRemaining = Mathf.Max(0, throwRemaining - delta);
                PoseThrow();
            }
            TuckForCamera();
        }

        // GDD 4.1.9 ThrowItem. Vung cánh tay phải rồi thu về dáng nền, giữ nguyên chân và hướng di chuyển.
        private void PoseThrow()
        {
            if (!animator.isActiveAndEnabled || animator.runtimeAnimatorController == null || !animator.isHuman) return;
            var shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (shoulder == null || elbow == null || hand == null) return;

            float t = ThrowSeconds - throwRemaining;
            float weight = Mathf.SmoothStep(0, 1, t / 0.09f) * Mathf.SmoothStep(0, 1, throwRemaining / 0.36f);
            float swing = Mathf.SmoothStep(0, 1, t / 0.27f);
            var frame = player.transform;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(frame.forward, throwDirection, Vector3.up), -45, 55);
            var aim = Quaternion.AngleAxis(yaw, Vector3.up) * frame.rotation;
            Point(shoulder, elbow, Vector3.Lerp(new Vector3(0.85f, 0.32f, -0.32f), new Vector3(0.27f, 0.06f, 1), swing));
            Point(elbow, hand, Vector3.Lerp(new Vector3(-0.18f, 1, 0.1f), new Vector3(-0.15f, 0.3f, 1), swing));

            void Point(Transform bone, Transform end, Vector3 direction)
            {
                var rotation = Quaternion.FromToRotation(end.position - bone.position, aim * direction);
                bone.rotation = Quaternion.Slerp(Quaternion.identity, rotation, weight) * bone.rotation;
            }
        }

        // Chống khuỷu tay, đưa cẳng tay ra trước và ngẩng đầu. Chỉ tác động đến tư thế sau khi Animator lấy mẫu.
        private void PoseProne(float weight)
        {
            // Giữ hông gần tâm chỗ nấp khi trọng tâm chuyển từ chân sang thân.
            transform.localPosition = new Vector3(0, proneLift * weight, -proneCenter * Mathf.Sin(proneTilt * weight * Mathf.Deg2Rad));
            if (!animator.isHuman || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            var frame = player.transform;
            // Clip cúi xoè chân rộng hơn khe sofa. Thu cẳng chân vào dưới gối trước khi hạ người.
            float tuck = tuckLegs * (1 - weight);
            if (tuck > 0)
            {
                float lift = Mathf.Max(
                    Tuck(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes),
                    Tuck(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes));
                transform.localPosition += Vector3.up * Mathf.Max(0, lift) * tuckLegs;
            }
            if (weight <= 0) return;
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-22 * weight, frame.right) * neck.rotation;
            Brace(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -1);
            Brace(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 1);

            float Tuck(HumanBodyBones knee, HumanBodyBones ankle, HumanBodyBones toes)
            {
                var shin = animator.GetBoneTransform(knee);
                var foot = animator.GetBoneTransform(ankle);
                var toe = animator.GetBoneTransform(toes);
                if (shin == null || foot == null || toe == null) return 0;
                Vector3 axis = foot.position - shin.position;
                var turn = Quaternion.FromToRotation(axis, Vector3.ProjectOnPlane(axis, frame.right));
                shin.rotation = Quaternion.Slerp(Quaternion.identity, turn, tuck) * shin.rotation;
                // Gót và mũi giày của rig TAY cao lần lượt 14 cm và 6 cm so với đế.
                return Mathf.Max(0.14f - frame.InverseTransformPoint(foot.position).y,
                    0.06f - frame.InverseTransformPoint(toe.position).y);
            }

            void Brace(HumanBodyBones arm, HumanBodyBones elbow, HumanBodyBones wrist, float side)
            {
                var upper = animator.GetBoneTransform(arm);
                var lower = animator.GetBoneTransform(elbow);
                var hand = animator.GetBoneTransform(wrist);
                if (upper == null || lower == null || hand == null) return;
                Aim(upper, lower, new Vector3(0.52f * side, -0.85f, -0.22f));
                Aim(lower, hand, new Vector3(0.08f * side, -0.1f, 1));
            }

            void Aim(Transform bone, Transform end, Vector3 direction)
            {
                var turn = Quaternion.FromToRotation(end.position - bone.position, frame.TransformDirection(direction));
                bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
            }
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
            float fade = target switch
            {
                Locomotion when lying => LieDownSeconds,
                Crouch when prone > 0 => RiseSeconds,
                JumpAir => 0.1f,
                Land => 0.06f,
                _ => 0.22f
            };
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
