using UnityEngine;

namespace ProjectEcho
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        public LevelManager Level { get; set; }
        public PlayerInput input;
        public PlayerTuning tuning;
        public InteractionSystem interaction;
        public PlayerEquipment equipment;
        public ThirdPersonCamera view;
        public Renderer body;
        private CharacterController motor;
        private float standingHeight;
        private float verticalSpeed;
        private float nextFootstep;
        private Vector3 dashVelocity;
        private float dashRemaining;
        private HideSpot hiding;
        private float hideRemaining;
        private bool exitingHide;
        private bool entryWitnessed;
        public bool IsSafelyHidden { get; private set; }
        /// <summary>
        /// GDD 2.4.2: TAY đã ở trong chỗ nấp kín nhưng Hunter đang đuổi và nhìn thấy trong lúc TAY vào, nên Hunter biết TAY ở đó.
        /// </summary>
        public bool HideWitnessed => hiding != null && hiding.absolute && entryWitnessed && hideRemaining <= 0 && !exitingHide;
        public bool IsHiding => hiding != null;
        public HideSpot CurrentHide => hiding;
        /// <summary>Đã vào hẳn chỗ nấp kiểu Nằm (không tính lúc đang vào hoặc đang ra).</summary>
        public bool IsLyingHidden => hiding != null && !hiding.absolute && hiding.prone && hideRemaining <= 0 && !exitingHide;
        public float HiddenSeconds { get; private set; }
        public bool IsCrouched => motor.height < standingHeight - 0.01f;
        public bool Grounded => motor.isGrounded;
        public bool IsDashing => dashRemaining > 0;
        public Vector3 Eye => transform.position + Vector3.up * (motor.height - 0.22f);
        public string HidePrompt { get; private set; }
        /// <summary>Đang giữ F cho tương tác có thời gian (mở khóa cửa): hoạt ảnh thao tác lặp.</summary>
        public bool IsWorking { get; private set; }
        public float VerticalSpeed => verticalSpeed;
        /// <summary>Cử chỉ một lần (nhặt, mở cửa, bấm nút, đặt bẫy) để lớp hoạt ảnh phát clip; không ảnh hưởng luật chơi.</summary>
        public event System.Action<TayGesture> Gestured;
        private void Awake()
        {
            motor = GetComponent<CharacterController>();
            // Mặc định 0,001 m bỏ qua bước rơi rất nhỏ khi đứng yên ở FPS cao, khiến isGrounded = false và E/Space bị từ chối.
            motor.minMoveDistance = 0;
            standingHeight = motor.height;
        }

        public void Bind(LevelManager level, ThirdPersonCamera cameraView)
        {
            Level = level;
            view = cameraView;
        }

        private void Start()
        {
            if (Level != null) view.ResetPose(Level.playerSpawn.rotation);
        }

        private void Update()
        {
            if (Level == null || !Level.game.CanAct)
            {
                interaction.Clear();
                return;
            }

            float delta = Time.deltaTime;
            if (IsHiding)
            {
                TickHide(delta);
                equipment.Tick(delta, false);
                return;
            }

            if (input.Crouch.IsPressed()) SetHeight(tuning.crouchHeight);
            else if (IsCrouched && HasStandingClearance(transform.position)) SetHeight(standingHeight);
            equipment.Tick(delta, true);
            Move(delta);
            interaction.Refresh();
            if (transform.position.y < Level.playerSpawn.position.y - 15) Level.RespawnPlayer();
        }

        private bool HasStandingClearance(Vector3 feet)
        {
            float radius = motor.radius - motor.skinWidth;
            return !Physics.CheckCapsule(feet + Vector3.up * (motor.height - radius),
                feet + Vector3.up * (standingHeight - radius), radius, Level.worldMask, QueryTriggerInteraction.Ignore);
        }

        private void SetHeight(float height)
        {
            motor.height = height;
            motor.center = Vector3.up * (height * 0.5f);
            if (body == null) return;
            body.transform.localPosition = motor.center;
            Vector3 scale = body.transform.localScale;
            scale.y = height * 0.5f;
            body.transform.localScale = scale;
        }

        private void Move(float delta)
        {
            if (Grounded && verticalSpeed < 0) verticalSpeed = -2;
            Vector2 move = input.Move.ReadValue<Vector2>();
            bool sprint = !IsCrouched && input.Sprint.IsPressed() && move.y > 0;
            float longitudinal = move.y >= 0 ? tuning.forwardSpeed : tuning.backSpeed;
            if (sprint) longitudinal = tuning.sprintSpeed;
            float lateral = IsCrouched ? tuning.crouchSpeed : tuning.strafeSpeed;
            if (IsCrouched) longitudinal = tuning.crouchSpeed;
            Vector3 horizontal = view.Heading * new Vector3(move.x * lateral, 0, move.y * longitudinal);
            // Đứng: quay theo hướng đi (bộ clip chỉ có đi/chạy tới trước). Cúi: giữ mặt theo hướng camera để đi lùi và đi ngang
            // dùng clip riêng (GDD 4.1.9, Docs/Design "crouch walk left/right", "di ngoi lui").
            if (horizontal.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, IsCrouched ? view.Heading : Quaternion.LookRotation(horizontal), 780 * delta);

            if (Grounded && !IsCrouched && input.Jump.WasPressedThisFrame() && dashRemaining <= 0)
            {
                verticalSpeed = Mathf.Sqrt(2 * tuning.gravity * tuning.jumpHeight);
                Level.EmitNoise(transform.position, tuning.jumpNoise);
            }
            verticalSpeed -= tuning.gravity * delta;
            if (dashRemaining > 0)
            {
                float dashStep = Mathf.Min(delta, dashRemaining);
                dashRemaining -= dashStep;
                motor.Move(dashVelocity * dashStep + Vector3.up * (verticalSpeed * dashStep));
                return;
            }

            Vector3 before = transform.position;
            ApplyMovement(horizontal * equipment.SpeedMultiplier * delta + Vector3.up * (verticalSpeed * delta));
            Vector3 traveled = transform.position - before;
            traveled.y = 0;
            if (Grounded && traveled.sqrMagnitude > 0.00005f && Time.time >= nextFootstep)
            {
                nextFootstep = Time.time + (sprint ? 0.29f : 0.48f);
                Level.EmitNoise(transform.position, IsCrouched ? tuning.crouchStepNoise : sprint ? tuning.sprintStepNoise : tuning.walkStepNoise);
            }
        }

        public CollisionFlags ApplyMovement(Vector3 displacement)
        {
            var flags = motor.Move(displacement);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0) verticalSpeed = 0;
            return flags;
        }

        public bool TryDash() => TryDash(out _);

        /// <summary>Kỹ năng đã mua nâng cấp (GDD 4.1.7) thì dùng thông số nâng cấp.</summary>
        public bool Upgraded(Skill skill) => Level != null && Level.game != null && Level.game.IsUpgraded(skill);

        /// <summary>Lướt theo hướng camera. Trả về lý do khi không lướt được để HUD báo cho người chơi.</summary>
        public bool TryDash(out string blocked)
        {
            blocked = !Grounded || IsCrouched ? "đang cúi hoặc trên không" : dashRemaining > 0 ? "đang lướt" : null;
            if (blocked != null) return false;
            Vector3 direction = view.Heading * Vector3.forward;
            float distance = tuning.DashDistance(Upgraded(Skill.Dash));
            float radius = motor.radius - motor.skinWidth;
            Vector3 bottom = transform.position + Vector3.up * (radius + 0.08f);
            Vector3 top = transform.position + Vector3.up * (standingHeight - radius);
            if (Physics.CapsuleCast(bottom, top, radius, direction, out var hit, distance,
                    Level.worldMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 lift = Vector3.up * tuning.dashVaultClearance;
                Vector3 landing = transform.position + direction * distance;
                blocked = hit.distance < motor.radius ? "vật cản ngay trước mặt"
                    : Physics.CapsuleCast(bottom, top, radius, Vector3.up, lift.magnitude, Level.worldMask, QueryTriggerInteraction.Ignore) ? "không đủ chỗ phía trên"
                    : Physics.CapsuleCast(bottom + lift, top + lift, radius, direction, distance, Level.worldMask, QueryTriggerInteraction.Ignore) ? "vật cản quá cao"
                    : !Physics.Raycast(landing + lift, Vector3.down, lift.magnitude + 0.25f, Level.worldMask, QueryTriggerInteraction.Ignore) ? "không có chỗ đáp"
                    : null;
                if (blocked != null) return false;
                motor.Move(lift);
                verticalSpeed = 0;
            }
            dashRemaining = tuning.dashDuration;
            dashVelocity = direction * (distance / tuning.dashDuration);
            Level.EmitNoise(transform.position, tuning.dashNoise);
            return true;
        }

        public void RequestHide(HideSpot spot)
        {
            if (!Level.game.CanAct || IsHiding || !Grounded || spot == null || !spot.isActiveAndEnabled ||
                spot.inside == null || spot.outside == null ||
                (transform.position - spot.outside.position).sqrMagnitude > tuning.hideInteractionRange * tuning.hideInteractionRange) return;
            hiding = spot;
            hideRemaining = Mathf.Max(0.001f, spot.entryDelay);
            entryWitnessed = WitnessedNow();
            HidePrompt = "Đang vào chỗ nấp…";
        }

        /// <summary>Check current sight at entry, independent of MonoBehaviour update order.</summary>
        private bool WitnessedNow() => Level.hunter.CanSeePlayer();

        internal void ExposeRelativeHide()
        {
            if (hiding == null || hiding.absolute || hideRemaining > 0) return;
            Place(hiding.outside.position, hiding.outside.rotation);
            ClearHiding();
            Level.game.Notify("Hunter đã kiểm tra chỗ nấp!", 2);
        }

        private void TickHide(float delta)
        {
            if (hideRemaining > 0)
            {
                if (!exitingHide) entryWitnessed |= WitnessedNow();
                hideRemaining -= delta;
                if (hideRemaining > 0) return;
                if (exitingHide)
                {
                    Place(hiding.outside.position, hiding.outside.rotation);
                    ClearHiding();
                    return;
                }
                entryWitnessed |= WitnessedNow();
                IsSafelyHidden = hiding.absolute && !entryWitnessed;
                Place(hiding.inside.position, hiding.inside.rotation);
                SetHeight(!hiding.absolute && hiding.prone ? tuning.proneHeight : tuning.crouchHeight);
                HiddenSeconds = 0;
                RefreshHidePrompt();
                return;
            }
            if (!exitingHide)
            {
                HiddenSeconds += delta;
                RefreshHidePrompt();
            }
            var leave = hiding.absolute ? input.Interact : input.Hide;
            if (!exitingHide && leave.WasPressedThisFrame())
            {
                exitingHide = true;
                IsSafelyHidden = false;
                hideRemaining = Mathf.Max(0.001f, hiding.exitDelay);
                HidePrompt = "Đang rời chỗ nấp…";
            }
        }

        /// <summary>Cho người chơi biết chỗ nấp có an toàn không và Hunter sắp tới kiểm tra chưa.</summary>
        private void RefreshHidePrompt()
        {
            if (hiding.absolute)
            {
                HidePrompt = IsSafelyHidden ? "Trong tủ kín · an toàn    F  Ra" : "Hunter đã thấy bạn vào tủ!    F  Ra ngay";
                return;
            }
            float check = Level.hunter.profile.relativeHideCheckSeconds;
            HidePrompt = $"{(hiding.prone ? "Nằm" : "Ngồi")} nấp · {Mathf.FloorToInt(HiddenSeconds)} s" +
                (HiddenSeconds >= check ? " · Hunter có thể tới kiểm tra" : HiddenSeconds >= check - 10 ? $" · Hunter kiểm tra sau {Mathf.CeilToInt(check - HiddenSeconds)} s" : "") +
                "    C  Ra";
        }

        public void Perform(TayGesture gesture)
        {
            if (gesture != TayGesture.None) Gestured?.Invoke(gesture);
        }

        public void SetWorking(bool working) => IsWorking = working;

        public void OnCaptured()
        {
            IsWorking = false;
            ClearHiding();
            equipment.OnCaptured();
        }

        public void ResetRun() => equipment.ResetRun();

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            IsWorking = false;
            ClearHiding();
            SetHeight(standingHeight);
            Place(position, rotation);
            view.ResetPose(rotation);
        }

        private void Place(Vector3 position, Quaternion rotation)
        {
            motor.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            motor.enabled = true;
            verticalSpeed = 0;
            dashRemaining = 0;
        }

        private void ClearHiding()
        {
            hiding = null;
            HiddenSeconds = 0;
            HidePrompt = null;
            IsSafelyHidden = false;
            exitingHide = false;
            entryWitnessed = false;
            hideRemaining = 0;
        }
    }
}
