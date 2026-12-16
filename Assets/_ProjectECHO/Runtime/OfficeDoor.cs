using UnityEngine;
using UnityEngine.AI;

namespace ProjectEcho
{
    /// <summary>GDD 4.5.3: trạng thái khóa của cửa (đèn đỏ / vàng / xanh).</summary>
    public enum DoorLockState { Locked, Unlocking, Unlocked }

    public sealed class OfficeDoor : Interactable
    {
        [Tooltip("GDD 4.5.3: đèn trạng thái cửa khóa. Đỏ: khóa, vàng: đang mở khóa, xanh: đã mở khóa.")] public Renderer statusLight;
        public static readonly Color LockedLight = new(1, 0.1f, 0.06f);
        public static readonly Color UnlockingLight = new(1, 0.72f, 0.08f);
        public static readonly Color UnlockedLight = new(0.12f, 1, 0.32f);
        public DoorLockState LockState => locked ? unlocking ? DoorLockState.Unlocking : DoorLockState.Locked : DoorLockState.Unlocked;
        public Color StatusColor => LockState switch
        {
            DoorLockState.Locked => LockedLight,
            DoorLockState.Unlocking => UnlockingLight,
            _ => UnlockedLight
        };
        private bool unlocking;
        private MaterialPropertyBlock lightBlock;
        [Tooltip("Collider chặn khi cửa đóng.")] public GameObject panel;
        [Tooltip("Mesh hiển thị cánh cửa (ví dụ cánh cửa trong FBX).")] public GameObject[] visuals = System.Array.Empty<GameObject>();
        public NavMeshObstacle obstacle;
        public Collider Blocker => panel != null && panel.activeInHierarchy && panel.TryGetComponent<Collider>(out var c) ? c : null;
        public bool locked;
        public bool startsOpen = true;
        [Tooltip("GDD 4.5.3: giữ F để mở khóa, có thanh tiến độ; thời gian do Level Design đặt (GDD không ghi số). 0 = không mở khóa được.")]
        [Min(0)] public float unlockSeconds = 3;
        [Tooltip("GDD 4.3.9 và 4.5.2: cửa đóng cản trở Hunter truy đuổi 3 giây.")] [Min(0)] public float hunterOpenDelay = 3;
        [Tooltip("Xoay cánh cửa quanh bản lề khi mở; tắt để ẩn cánh cửa khi mở.")] public bool swingVisuals = true;
        [Range(10, 120)] public float swingAngle = 95;
        [Min(0.01f)] public float swingSeconds = 0.35f;
        public bool IsOpen { get; private set; }
        public override string Prompt => locked ? unlockSeconds > 0 ? "Giữ để mở khóa cửa" : "Cửa khóa" : IsOpen ? "Đóng cửa" : "Mở cửa";
        public override Vector3 Point => transform.position + Vector3.up;
        public override float HoldSeconds => locked ? unlockSeconds : 0;
        /// <summary>Cửa khóa không mở khóa được (unlockSeconds = 0) thì TAY không làm động tác mở.</summary>
        public override TayGesture GestureFor(PlayerController player) => locked ? TayGesture.None : TayGesture.OpenDoor;
        private float openAt;
        private bool unlockedThisRun;
        private Vector3[] closedPositions;
        private Quaternion[] closedRotations;
        private Vector3[] hinges;
        private float[] angles;
        private BoxCollider[] leafBlockers;
        private readonly Collider[] swingHits = new Collider[8];
        private float openAmount;
        private float openTarget;

        public override void Interact(PlayerController player)
        {
            if (locked)
            {
                if (unlockSeconds <= 0)
                {
                    player.Level.game.Notify("Cửa đang khóa.");
                    return;
                }
                // Tới đây là đã giữ F đủ unlockSeconds (InteractionSystem): mở khóa và mở cửa luôn.
                locked = false;
                unlocking = false;
                unlockedThisRun = true;
                ApplyLight();
                player.Level.game.Raise(MissionCue.DoorUnlocked);
                player.Level.game.Notify("Đã mở khóa cửa.", 2);
            }
            else if (IsOpen && IsOccupied(player.Level))
            {
                // Cánh cửa đóng lại sẽ kẹp TAY hoặc Hunter: giữ cửa mở tới khi lối cửa trống.
                player.Level.game.Notify("Có vật cản ở lối cửa, chưa đóng được.", 1.5f);
                return;
            }
            SetOpen(!IsOpen, false);
            player.Level.EmitNoise(transform.position, player.tuning.doorNoise);
        }

        /// <summary>Hunter yêu cầu mở cửa; trả về true khi cửa đang được xử lý (chưa mở xong) hoặc đã mở.</summary>
        public bool RequestHunterOpen() => RequestHunterOpen(Time.deltaTime);

        internal bool RequestHunterOpen(float delta)
        {
            if (locked) return false;
            if (IsOpen) return true;
            // Count only active interaction time; pausing or stunning must not finish opening a door.
            openAt += Mathf.Max(0, delta);
            if (openAt >= hunterOpenDelay) SetOpen(true, false);
            return true;
        }

        public void CancelHunterOpen() => openAt = 0;
        public override void ResetRun()
        {
            // Lượt mới khóa lại cửa mà người chơi đã mở khóa ở lượt trước.
            if (unlockedThisRun) locked = true;
            unlockedThisRun = false;
            unlocking = false;
            ApplyLight();
            SetOpen(startsOpen, true);
        }

        private void Start()
        {
            SetOpen(startsOpen, true);
            ApplyLight();
        }

        public override void HoldChanged(PlayerController player, bool holding, bool cancelled)
        {
            unlocking = holding && locked;
            ApplyLight();
            // GDD 4.5.3: hủy thao tác thì phải mở khóa lại; phát âm báo hủy khi đang chơi.
            if (cancelled && locked && player != null && player.Level.game.CanAct) player.Level.game.Raise(MissionCue.DoorUnlockCancelled);
        }

        private void ApplyLight()
        {
            if (statusLight == null) return;
            lightBlock ??= new MaterialPropertyBlock();
            Color color = StatusColor;
            lightBlock.SetColor("_BaseColor", color);
            lightBlock.SetColor("_EmissionColor", color * 2.2f);
            statusLight.SetPropertyBlock(lightBlock);
        }

        private void Update()
        {
            if (!swingVisuals || hinges == null || Mathf.Approximately(openAmount, openTarget)) return;
            float delta = GameClock.Delta;
            if (delta <= 0) return;
            float next = Mathf.MoveTowards(openAmount, openTarget, delta / swingSeconds);
            float amount = Mathf.SmoothStep(0, 1, next);
            if (WouldHitPlayer(Mathf.SmoothStep(0, 1, openAmount), amount)) return;
            openAmount = next;
            ApplySwing(amount);
        }

        // Chia nhỏ góc quét để cánh cửa không vượt qua TAY khi tốc độ khung hình thấp.
        private bool WouldHitPlayer(float from, float to)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) * swingAngle / 8f));
            for (int i = 0; i < leafBlockers.Length; i++)
            {
                var box = leafBlockers[i];
                if (box == null) continue;
                var bounds = new Bounds(box.center, box.size);
                int count = Physics.OverlapSphereNonAlloc(hinges[i], box.size.magnitude + PlayerClearance,
                    swingHits, Physics.IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
                for (int j = 0; j < count; j++)
                {
                    if (swingHits[j] is not CharacterController motor) continue;
                    // Chừa skinWidth để cửa không đẩy TAY. Vẫn cho xoay ra xa nếu đang sát cửa.
                    float clearance = motor.radius + motor.skinWidth + 0.01f;
                    Vector3 offset = motor.bounds.center - hinges[i];
                    float previous = bounds.SqrDistance(Quaternion.Inverse(box.transform.rotation) * offset);
                    for (int step = 1; step <= steps; step++)
                    {
                        float amount = Mathf.Lerp(from, to, (float)step / steps);
                        var local = Quaternion.AngleAxis(-angles[i] * amount, Vector3.up) * offset;
                        float distance = bounds.SqrDistance(local);
                        if (distance < clearance * clearance && distance < previous) return true;
                        previous = distance;
                    }
                }
            }
            return false;
        }

        /// <summary>TAY, Hunter hoặc bẫy EMP đang chiếm vùng cánh cửa khi đóng.</summary>
        public bool IsOccupied(LevelManager level)
        {
            if (level == null) return false;
            if (level.player != null && IsBlockedBy(level.player.transform.position, PlayerClearance)) return true;
            foreach (var device in FindObjectsByType<SupportDevice>(FindObjectsSortMode.None))
                if (device.Item == SupportItem.Emp && IsBlockedBy(device.transform.position, DeviceEffects.EmpHalfSize.z))
                    return true;
            var hunter = level.hunter;
            if (hunter == null || !hunter.gameObject.activeInHierarchy) return false;
            float radius = hunter.TryGetComponent<NavMeshAgent>(out var agent) ? agent.radius : PlayerClearance;
            return IsBlockedBy(hunter.transform.position, Mathf.Max(PlayerClearance, radius));
        }

        private const float PlayerClearance = 0.45f;

        /// <summary>
        /// Thân (cột cao 1,8 m quanh <paramref name="feet"/>) có chạm vùng cánh cửa đóng không. Cửa mở thì panel bị tắt nên
        /// Collider.bounds rỗng; dùng hình học BoxCollider (tâm, kích thước, xoay) vẫn đúng ở mọi góc xoay.
        /// </summary>
        public bool IsBlockedBy(Vector3 feet, float radius = PlayerClearance)
        {
            if (panel == null || !panel.TryGetComponent<Collider>(out var blocker)) return (feet - transform.position).sqrMagnitude < 1;
            foreach (float height in BodySamples)
            {
                Vector3 body = feet + Vector3.up * height;
                Vector3 closest = blocker is BoxCollider box
                    ? box.transform.TransformPoint(new Bounds(box.center, box.size).ClosestPoint(box.transform.InverseTransformPoint(body)))
                    : blocker.bounds.ClosestPoint(body);
                if ((closest - body).sqrMagnitude < radius * radius) return true;
            }
            return false;
        }

        private static readonly float[] BodySamples = { 0.3f, 0.9f, 1.5f };

        private void SetOpen(bool open, bool immediate)
        {
            openAt = 0;
            IsOpen = open;
            if (panel != null) panel.SetActive(!open);
            // Chỉ cửa khóa mới cắt NavMesh để Hunter tìm đường khác; cửa đóng chưa khóa vẫn nằm trên tuyến đường
            // và Hunter dừng lại mở cửa (HunterBrain.DetectDoorAhead).
            if (obstacle != null) obstacle.enabled = !open && locked;
            if (!swingVisuals)
            {
                foreach (var visual in visuals) if (visual != null) visual.SetActive(!open);
                return;
            }
            CacheHinges();
            openTarget = open ? 1 : 0;
            if (immediate || !Application.isPlaying) openAmount = openTarget;
            ApplySwing(Mathf.SmoothStep(0, 1, openAmount));
        }

        /// <summary>Bản lề nằm ở mép ngoài mỗi cánh (xa tâm khung cửa nhất); hai cánh mở về cùng một phía tường.</summary>
        private void CacheHinges()
        {
            if (hinges != null) return;
            int count = visuals.Length;
            closedPositions = new Vector3[count];
            closedRotations = new Quaternion[count];
            hinges = new Vector3[count];
            angles = new float[count];
            leafBlockers = new BoxCollider[count];
            Vector3 along = transform.right;
            if (panel != null && panel.TryGetComponent<BoxCollider>(out var box) && box.size.z > box.size.x) along = transform.forward;
            Vector3 normal = Vector3.Cross(Vector3.up, along);
            for (int i = 0; i < count; i++)
            {
                var visual = visuals[i];
                if (visual == null) continue;
                closedPositions[i] = visual.transform.position;
                closedRotations[i] = visual.transform.rotation;
                var renderers = visual.GetComponentsInChildren<Renderer>(true);
                Bounds bounds = new(visual.transform.position, Vector3.zero);
                if (renderers.Length > 0)
                {
                    bounds = renderers[0].bounds;
                    foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                }
                float side = Mathf.Sign(Vector3.Dot(bounds.center - transform.position, along));
                if (Mathf.Abs(Vector3.Dot(bounds.center - transform.position, along)) < 0.05f) side = 1;
                float half = Mathf.Abs(Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(along.x), 0, Mathf.Abs(along.z))));
                hinges[i] = bounds.center + along * (side * half);
                Vector3 leaf = bounds.center - hinges[i];
                leaf.y = 0;
                angles[i] = Vector3.Dot(Quaternion.Euler(0, swingAngle, 0) * leaf, normal) >= 0 ? swingAngle : -swingAngle;
                // Giữ collider dưới OfficeDoor để tia tương tác F nhận ra chính cánh cửa này.
                if (!Application.isPlaying || renderers.Length == 0) continue;
                var pivot = new GameObject(visual.name + " hinge") { layer = gameObject.layer };
                pivot.transform.position = hinges[i];
                pivot.transform.SetParent(transform, true);
                var blocker = pivot.AddComponent<BoxCollider>();
                blocker.center = bounds.center - hinges[i];
                blocker.size = bounds.size;
                leafBlockers[i] = blocker;
            }
        }

        private void ApplySwing(float amount)
        {
            if (hinges == null) return;
            for (int i = 0; i < visuals.Length; i++)
            {
                var visual = visuals[i];
                if (visual == null) continue;
                var rotation = Quaternion.AngleAxis(angles[i] * amount, Vector3.up);
                var position = hinges[i] + rotation * (closedPositions[i] - hinges[i]);
                visual.transform.SetPositionAndRotation(position, rotation * closedRotations[i]);
                var blocker = leafBlockers[i];
                if (blocker == null) continue;
                blocker.transform.rotation = rotation;
                blocker.enabled = IsOpen || amount > 0;
            }
        }
    }
}
