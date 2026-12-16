using UnityEngine;
using UnityEngine.AI;

namespace ProjectEcho
{
    public enum HunterState { Patrol, Investigate, Search, Chase, Ambush, Capture, Stunned, Recovery }

    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class HunterBrain : MonoBehaviour
    {
        public HunterProfile profile;
        public LevelManager level;
        public HunterState Current { get; private set; }
        public bool IsTrackingPlayer { get; private set; }
        public Vector3? LastKnownPosition { get; private set; }
        public int Threat => level != null ? level.game.Mission.Threat : 1;
        public bool Runs => Threat >= 3;
        public string NavigationIssue { get; private set; }
        /// <summary>Thời gian còn lại của EMP (chậm 50 %) và của Enrage sau choáng, cho HUD và kiểm thử.</summary>
        public float EmpRemaining => emp;
        public bool CanTraverse => emp <= 0 && Current is not (HunterState.Stunned or HunterState.Recovery);
        public float EnrageRemaining => enrage;
        public float StunRemaining => Current == HunterState.Stunned ? stun : Current == HunterState.Recovery ? recovery : 0;
        /// <summary>Decoy mà Hunter đang bị dụ tới phá (GDD 2.6.2, 4.3.9); null khi không bị dụ.</summary>
        public SupportDevice LuredBy => decoy != null ? decoy : null;
        /// <summary>Số giây Hunter còn mất phương hướng trong khói.</summary>
        public float SmokeRemaining => confused;
        /// <summary>Đang đứng phá Decoy (để hoạt ảnh đập).</summary>
        public bool SmashingDecoy => decoy != null && decoyWork > 0;
        /// <summary>Hunter cúi xuống kiểm tra chỗ nấp tương đối (GDD 4.5.5); chỉ dùng cho hoạt ảnh.</summary>
        public event System.Action HideChecked;
        private SupportDevice decoy;
        private float decoyWork;
        private float decoyStalled, bestDecoyDistance;
        private float confused;
        private NavMeshAgent agent;
        private NavMeshPath candidatePath;
        /// <summary>Bộ đệm góc đường dùng lại (NavMeshPath.corners cấp phát mảng mới mỗi lần đọc).</summary>
        private Vector3[] cornerBuffer = new Vector3[32];
        private Vector3? goal;
        private Vector3 searchOrigin;
        private float reaction;
        private float stateElapsed;
        private float scanTime;
        private float repath;
        private float stuck;
        private float stun;
        private float recovery;
        private float emp;
        private float enrage;
        private float enrageDuration;
        private float enrageBonus;
        private HunterState beforeStun;
        private int waypoint;
        private int failedPaths;
        private int stalledRepaths;
        private Vector3 previous;
        private OfficeDoor pendingDoor;
        private Vector3? doorDestination;
        private HideSpot checkedHide;
        private Vector3 Eye => transform.position + Vector3.up * profile.eyeHeight;
        private int Obstacles => profile.obstructionMask & level.worldMask;
        private bool Arrived => goal.HasValue && !agent.pathPending &&
            (agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, 0.25f) ||
                (!agent.hasPath && (transform.position - goal.Value).sqrMagnitude <= 0.16f));

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            // Authored links are the only permitted traversal routes. EMP can suspend one mid-crossing.
            agent.autoTraverseOffMeshLink = false;
            candidatePath = new NavMeshPath();
        }

        private void Start()
        {
            ResetRun(level.hunterSpawn);
        }

        private void OnEnable()
        {
            if (level != null) level.Noise += OnNoise;
        }

        private void OnDisable()
        {
            if (level != null) level.Noise -= OnNoise;
        }

        private void Update()
        {
            if (!level.game.CanAct)
            {
                IsTrackingPlayer = false;
                if (agent.isOnNavMesh) agent.isStopped = true;
                // Hiệu ứng bắt giữ (GDD 6.9.5): Hunter quay mặt vào TAY trong lúc màn hình tối dần.
                if (Current == HunterState.Capture && level.game.State.Current == GameState.Captured) FacePlayer(Time.deltaTime);
                return;
            }

            Step(Time.deltaTime);
        }

        internal void Step(float delta)
        {
            if (!level.game.CanAct || delta <= 0) return;
            repath -= delta;
            if (!agent.isOnNavMesh && !TryRecoverNavigation()) return;
            emp = Mathf.Max(0, emp - delta);
            stateElapsed += delta;
            if (Current == HunterState.Stunned || Current == HunterState.Recovery)
            {
                TickDisabled(delta);
                return;
            }

            enrage = Mathf.Max(0, enrage - delta);
            HunterTier tier = profile.ForLevel(Threat);
            agent.isStopped = false;
            if (confused > 0)
            {
                TickConfused(delta);
                return;
            }
            bool lured = LuredBy != null;
            if (lured && SpotsPlayerWhileLured(tier))
            {
                FinishDecoy(false);
                level.game.Notify("Hunter thấy TAY ở cự ly gần, bỏ mồi nhử.", 2.5f);
                lured = false;
            }
            if (lured) IsTrackingPlayer = false;
            else Observe(tier, delta);
            float speed = Current == HunterState.Chase && IsTrackingPlayer ? tier.ChaseSpeed(level.player.tuning, Runs) : tier.patrolSpeed;
            agent.speed = speed * (emp > 0 ? level.player.tuning.empSlow : 1) * (enrage > 0 ? 1 + enrageBonus : 1);
            if (TryCapture()) return;
            if (!lured) CheckLongHide();
            DetectDoorAhead();
            if (TickDoor(delta)) return;
            if (TickTraversal(delta)) return;
            if (lured && TickDecoy(delta)) return;

            switch (Current)
            {
                case HunterState.Chase:
                    if (IsTrackingPlayer && LastKnownPosition.HasValue)
                    {
                        // GDD 4.3.6 vùng tấn công (bán kính chờ chốt): TAY đủ gần thì Hunter lao thẳng vào, không chờ chu kỳ tính lại đường.
                        if ((transform.position - level.player.transform.position).sqrMagnitude <= profile.attackRange * profile.attackRange)
                            repath = 0;
                        MoveTo(LastKnownPosition.Value);
                    }
                    else if (LastKnownPosition.HasValue) Enter(HunterState.Investigate, LastKnownPosition);
                    break;
                case HunterState.Investigate:
                    if (Arrived || stateElapsed >= profile.investigateSeconds * 2 || !goal.HasValue)
                        Enter(HunterState.Search, LastKnownPosition);
                    break;
                case HunterState.Search:
                    if (stateElapsed >= tier.searchSeconds) ReturnToRoute();
                    else if (Arrived || !goal.HasValue) ScanArea();
                    break;
                case HunterState.Ambush:
                    if (!goal.HasValue) MoveTo(level.game.Mission.CanExit ? level.exit.transform.position : level.relay.transform.position);
                    if (Arrived || stateElapsed >= profile.ambushSeconds)
                    {
                        searchOrigin = goal ?? transform.position;
                        Enter(HunterState.Search);
                    }
                    break;
                default:
                    FollowRoute();
                    break;
            }
            TrackMovement(delta);
        }

        private bool TickTraversal(float delta)
        {
            if (!agent.isOnOffMeshLink) return false;
            agent.isStopped = true;
            if (!CanTraverse) return true;
            Vector3 end = agent.currentOffMeshLinkData.endPos + Vector3.up * agent.baseOffset;
            transform.position = Vector3.MoveTowards(transform.position, end, agent.speed * delta);
            if ((transform.position - end).sqrMagnitude <= 0.0001f) agent.CompleteOffMeshLink();
            stuck = 0;
            return true;
        }

        internal bool CanSeePlayer()
        {
            if (confused > 0 || Current is HunterState.Stunned or HunterState.Recovery) return false;
            HunterTier tier = profile.ForLevel(Threat);
            return !level.player.IsSafelyHidden &&
                HunterPerception.HasSight(Eye, transform.forward, level.player.Eye, SightRange(tier), tier.angle, Obstacles);
        }

        /// <summary>GDD 2.4.1.2: đèn pin đang bật làm TAY lộ diện từ xa hơn (<see cref="HunterProfile.lightSightMultiplier"/>).</summary>
        internal float SightRange(HunterTier tier) =>
            tier.sight * (level.player.equipment != null && level.player.equipment.ScannerOn ? profile.lightSightMultiplier : 1);

        /// <summary>
        /// Decoy làm Hunter bỏ hướng đi để tới phá nhưng không làm Hunter mù: TAY lọt vào vùng tấn công (GDD 4.3.6) trong
        /// tầm nhìn thì Hunter bỏ Decoy.
        /// </summary>
        private bool SpotsPlayerWhileLured(HunterTier tier)
        {
            var player = level.player;
            return !player.IsSafelyHidden &&
                HunterPerception.HasSight(Eye, transform.forward, player.Eye, Mathf.Min(tier.sight, profile.attackRange), tier.angle, Obstacles);
        }

        private void FacePlayer(float delta)
        {
            Vector3 offset = level.player.transform.position - transform.position;
            offset.y = 0;
            if (offset.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), agent.angularSpeed * delta);
        }

        private void Observe(HunterTier tier, float delta)
        {
            var player = level.player;
            if (player.HideWitnessed)
            {
                // GDD 2.4.2, 4.3.8: Hunter đã thấy TAY vào chỗ nấp kín nên biết TAY ở đó, tới cửa tủ và lôi TAY ra.
                IsTrackingPlayer = true;
                LastKnownPosition = player.CurrentHide.outside.position;
                if (Current != HunterState.Chase) Enter(HunterState.Chase, LastKnownPosition);
                return;
            }
            IsTrackingPlayer = CanSeePlayer();
            if (!IsTrackingPlayer)
            {
                reaction = 0;
                return;
            }
            LastKnownPosition = player.transform.position;
            reaction += delta;
            if (reaction >= tier.reaction && Current != HunterState.Chase) Enter(HunterState.Chase, LastKnownPosition);
        }

        /// <summary>
        /// GDD 4.3.5, 4.3.6 vùng bắt giữ (1,5 m): TAY trong bán kính bắt là bị bắt, kể cả khi đứng sau lưng Hunter, trừ khi đang ở chỗ nấp
        /// tuyệt đối hợp lệ (<see cref="GameManager.CanBeCaptured"/>). Tường/cửa đóng giữa hai bên thì không bắt xuyên qua.
        /// </summary>
        private bool TryCapture()
        {
            // GDD 4.3.9: EMP chỉ giảm tốc và khóa vượt vật cản, không ngăn bắt. Stun dừng hẳn Hunter (TickDisabled).
            if (!level.game.CanBeCaptured) return false;
            var player = level.player;
            // GDD 2.4.2: Hunter đã thấy TAY vào tủ thì đứng ở cửa tủ là lôi được TAY ra; vách tủ không được chặn việc bắt.
            bool atWitnessedLocker = player.HideWitnessed &&
                (transform.position - player.CurrentHide.outside.position).sqrMagnitude <= profile.captureRange * profile.captureRange;
            if (!atWitnessedLocker)
            {
                // Bắt trong tầm ngang kể cả khi TAY đang nhảy. Không bắt xuyên sàn, tường hoặc cửa.
                Vector3 delta = player.transform.position - transform.position;
                if (delta.y > profile.reachHeight || delta.y < -profile.eyeHeight) return false;
                delta.y = 0;
                if (delta.sqrMagnitude > profile.captureRange * profile.captureRange) return false;
                if (!HunterPerception.IsClear(Eye, player.Eye, Obstacles)) return false;
            }
            if (!level.game.TryCapture()) return false;
            Enter(HunterState.Capture);
            agent.isStopped = true;
            LastKnownPosition = null;
            IsTrackingPlayer = false;
            return true;
        }

        private void OnNoise(Vector3 position, float radius)
        {
            if (!level.game.CanAct || IsTrackingPlayer || Current is HunterState.Stunned or HunterState.Recovery || LuredBy != null) return;
            float range = Mathf.Min(profile.ForLevel(Threat).hearing, radius);
            if (!HunterPerception.IsClear(Eye, position + Vector3.up * 0.8f, Obstacles))
                range *= profile.occludedHearing;
            if (range > 0 && (transform.position - position).sqrMagnitude <= range * range) InvestigateSignal(position);
        }

        public void ReceiveScannerSignal(Vector3 position, float radius)
        {
            if (!level.game.CanAct || IsTrackingPlayer || Current is HunterState.Stunned or HunterState.Recovery || LuredBy != null) return;
            if ((transform.position - position).sqrMagnitude <= radius * radius) InvestigateSignal(position);
        }

        private void InvestigateSignal(Vector3 position)
        {
            Vector2 uncertainty = Random.insideUnitCircle * profile.signalUncertainty;
            LastKnownPosition = position + new Vector3(uncertainty.x, 0, uncertainty.y);
            // GDD 4.3.9 Bom khói: không vô hiệu thính giác; ghi nhận vị trí, hết mất phương hướng mới đi điều tra.
            if (confused > 0) return;
            Enter(HunterState.Investigate, LastKnownPosition);
        }

        /// <summary>GDD 2.6.2, 4.3.9 Decoy: Hunter bỏ hướng đi hiện tại (kể cả đang đuổi) để chạy tới phá Decoy.</summary>
        public bool ApplyDecoy(SupportDevice device)
        {
            if (device == null || LuredBy != null || Current is HunterState.Stunned or HunterState.Recovery || !agent.isOnNavMesh) return false;
            decoy = device;
            decoyWork = 0;
            decoyStalled = 0;
            bestDecoyDistance = float.PositiveInfinity;
            IsTrackingPlayer = false;
            ReleaseDoor();
            Enter(HunterState.Investigate, device.transform.position);
            return true;
        }

        /// <summary>Đi tới Decoy rồi đứng phá trong <see cref="PlayerTuning.decoySeconds"/>. Trả về true khi còn bận với Decoy.</summary>
        private bool TickDecoy(float delta)
        {
            Vector3 target = decoy.transform.position;
            Vector3 offset = target - transform.position;
            offset.y = 0;
            if (offset.sqrMagnitude > 1.3f * 1.3f)
            {
                // Tính thời gian không tiến triển thay vì giới hạn tổng thời gian đi.
                // Dùng độ dài đường còn lại vì đi vòng qua cửa có thể xa mồi hơn lúc đầu.
                decoyStalled += delta;
                if (agent.hasPath && !agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathComplete &&
                    agent.remainingDistance < bestDecoyDistance - 0.5f)
                {
                    bestDecoyDistance = agent.remainingDistance;
                    decoyStalled = 0;
                }
                if (decoyStalled > 30 || failedPaths >= 5)
                {
                    FinishDecoy(false);
                    return false;
                }
                if (!goal.HasValue || (goal.Value - target).sqrMagnitude > 1) MoveTo(target);
                TrackMovement(delta);
                return true;
            }
            agent.isStopped = true;
            if (offset.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), agent.angularSpeed * delta);
            decoyWork += delta;
            if (decoyWork >= level.player.tuning.decoySeconds) FinishDecoy(true);
            return true;
        }

        private void FinishDecoy(bool destroyed)
        {
            Vector3 spot = decoy.transform.position;
            Destroy(decoy.gameObject);
            decoy = null;
            if (destroyed) level.game.Notify("Hunter đã phá mồi nhử và quay lại tìm kiếm.", 2.5f);
            searchOrigin = spot;
            Enter(HunterState.Search, spot);
        }

        /// <summary>GDD 4.3.9 Bom khói: Hunter mất tầm nhìn, dò tìm 3–4 giây. Trả về false nếu đang choáng.</summary>
        public bool ApplySmoke(float seconds)
        {
            if (Current is HunterState.Stunned or HunterState.Recovery) return false;
            confused = Mathf.Max(confused, seconds);
            IsTrackingPlayer = false;
            return true;
        }

        /// <summary>Đứng xoay loạn trong khói, không nhìn thấy TAY nhưng vẫn có thể bắt nếu TAY lọt vào vùng đỏ.</summary>
        private void TickConfused(float delta)
        {
            agent.isStopped = true;
            IsTrackingPlayer = false;
            confused = Mathf.Max(0, confused - delta);
            transform.Rotate(0, Mathf.Sin(stateElapsed * 4.5f) * 260 * delta, 0);
            if (TryCapture()) return;
            if (confused > 0) return;
            // Không mất vị trí cuối cùng đã biết (GDD 4.3.9 chỉ mất tầm nhìn): hết khói thì tìm tiếp quanh đó.
            Enter(HunterState.Search, LastKnownPosition ?? transform.position);
        }

        private void FollowRoute()
        {
            if (Current == HunterState.Capture) Enter(HunterState.Patrol);
            if (level.waypoints.Length == 0 || (goal.HasValue && !Arrived) || repath > 0) return;
            if (Threat == 4 && waypoint % 3 == 2)
            {
                waypoint++;
                Enter(HunterState.Ambush);
                return;
            }
            if (Threat is 2 or 3 && waypoint % 2 == 1)
            {
                searchOrigin = level.waypoints[waypoint++ % level.waypoints.Length].position;
                Enter(HunterState.Search);
                MoveTo(searchOrigin);
                return;
            }
            MoveTo(level.waypoints[waypoint++ % level.waypoints.Length].position);
        }

        private void ScanArea()
        {
            if (stateElapsed < scanTime) return;
            scanTime = stateElapsed + 0.8f;
            Vector2 offset = Random.insideUnitCircle * (2 + Threat * 0.6f);
            MoveTo(searchOrigin + new Vector3(offset.x, 0, offset.y));
        }

        private void ReturnToRoute()
        {
            LastKnownPosition = null;
            Enter(HunterState.Patrol);
        }

        private void Enter(HunterState state, Vector3? location = null)
        {
            Current = state;
            stateElapsed = 0;
            scanTime = 0;
            repath = 0;
            if (location.HasValue)
            {
                searchOrigin = location.Value;
                MoveTo(location.Value);
            }
            else goal = null;
        }

        private bool MoveTo(Vector3 target)
        {
            if (!agent.isOnNavMesh || agent.isOnOffMeshLink || repath > 0) return false;
            repath = profile.repathSeconds;
            // Ghế có thể có đảo NavMesh riêng trên đệm. Khi thấy TAY trên cao,
            // tìm điểm tiếp cận trên sàn, giữ nguyên vị trí thật để kiểm tra tầm bắt.
            if (Current == HunterState.Chase && IsTrackingPlayer && target.y > transform.position.y + 0.45f)
            {
                target.y = transform.position.y;
                if (agent.Raycast(target, out var edge) &&
                    (edge.position - target).sqrMagnitude <= profile.attackRange * profile.attackRange)
                    target = edge.position;
            }
            if (NavMesh.SamplePosition(target, out var hit, 2.5f, agent.areaMask) &&
                agent.CalculatePath(hit.position, candidatePath))
            {
                if (candidatePath.status == NavMeshPathStatus.PathComplete)
                {
                    goal = hit.position;
                    failedPaths = 0;
                    NavigationIssue = null;
                    ReleaseDoor();
                    return agent.SetPath(candidatePath);
                }
                // Đường bị chặn một phần: nếu điểm cuối nằm sát một cửa đóng chưa khóa, đi tới cửa rồi mở theo luật cửa.
                int corners = candidatePath.status == NavMeshPathStatus.PathPartial ? Corners(candidatePath) : 0;
                if (corners > 0)
                {
                    Vector3 end = cornerBuffer[corners - 1];
                    var door = ClosedDoorNear(end, profile.doorSearchRadius);
                    if (door != null)
                    {
                        HoldDoor(door, hit.position);
                        goal = end;
                        failedPaths = 0;
                        NavigationIssue = null;
                        return agent.SetPath(candidatePath);
                    }
                }
            }

            goal = null;
            agent.ResetPath();
            failedPaths++;
            NavigationIssue = "Mục tiêu nằm ngoài đường đi hợp lệ.";
            if (!TryOpenDoor()) ReleaseDoor();
            return false;
        }

        private OfficeDoor ClosedDoorNear(Vector3 point, float radius)
        {
            OfficeDoor best = null;
            float bestDistance = radius * radius;
            foreach (var target in level.interactions)
            {
                if (target is not OfficeDoor door || door.IsOpen || door.locked || !door.isActiveAndEnabled) continue;
                float distance = (door.transform.position - point).sqrMagnitude;
                if (distance > bestDistance) continue;
                bestDistance = distance;
                best = door;
            }
            return best;
        }

        private void HoldDoor(OfficeDoor door, Vector3 destination)
        {
            if (pendingDoor != null && pendingDoor != door) pendingDoor.CancelHunterOpen();
            pendingDoor = door;
            doorDestination = destination;
        }

        private void ReleaseDoor()
        {
            if (pendingDoor != null) pendingDoor.CancelHunterOpen();
            pendingDoor = null;
            doorDestination = null;
        }

        /// <summary>Đứng tại cửa đóng cho tới khi mở xong, sau đó tính lại đường tới đích ban đầu.</summary>
        private bool TickDoor(float delta)
        {
            if (pendingDoor == null) return false;
            if (pendingDoor.locked)
            {
                Vector3? destination = doorDestination;
                ReleaseDoor();
                agent.ResetPath();
                agent.isStopped = true;
                repath = 0;
                if (destination.HasValue) MoveTo(destination.Value);
                return true;
            }
            if (pendingDoor.IsOpen)
            {
                Vector3? destination = doorDestination;
                pendingDoor = null;
                doorDestination = null;
                agent.isStopped = false;
                if (destination.HasValue && (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete))
                {
                    repath = 0;
                    MoveTo(destination.Value);
                }
                return false;
            }
            Vector3 offset = pendingDoor.transform.position - transform.position;
            offset.y = 0;
            if (offset.sqrMagnitude > profile.doorSearchRadius * profile.doorSearchRadius) return false;
            agent.isStopped = true;
            if (offset.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), agent.angularSpeed * delta);
            pendingDoor.RequestHunterOpen(delta);
            stuck = 0;
            return true;
        }

        /// <summary>Đọc góc đường một lần vào <see cref="cornerBuffer"/> (nới bộ đệm khi đường dài hơn).</summary>
        private int Corners(NavMeshPath path)
        {
            int count = path.GetCornersNonAlloc(cornerBuffer);
            if (count < cornerBuffer.Length) return count;
            cornerBuffer = path.corners;
            return cornerBuffer.Length;
        }

        /// <summary>Tìm cửa đóng chưa khóa mà đoạn đường sắp đi (≤ 2 m) cắt qua.</summary>
        private void DetectDoorAhead()
        {
            if (pendingDoor != null || !agent.hasPath || agent.pathPending) return;
            OfficeDoor near = null;
            foreach (var target in level.interactions)
            {
                if (target is not OfficeDoor door || door.IsOpen || door.Blocker == null) continue;
                if ((door.transform.position - transform.position).sqrMagnitude > 9) continue;
                near = door;
                break;
            }
            if (near == null) return;
            int count = Corners(agent.path);
            Vector3 from = transform.position;
            float budget = 2.0f;
            for (int i = 0; i < count && budget > 0; i++)
            {
                Vector3 to = cornerBuffer[i];
                Vector3 step = to - from;
                step.y = 0;
                float length = step.magnitude;
                if (length < 0.01f) continue;
                float span = Mathf.Min(length, budget);
                foreach (var target in level.interactions)
                {
                    if (target is not OfficeDoor door || door.IsOpen) continue;
                    var blocker = door.Blocker;
                    if (blocker == null) continue;
                    Bounds bounds = blocker.bounds;
                    bounds.Expand(new Vector3(0.3f, 0, 0.3f));
                    var ray = new Ray(new Vector3(from.x, bounds.center.y, from.z), step / length);
                    if (bounds.IntersectRay(ray, out float distance) && distance <= span)
                    {
                        HoldDoor(door, agent.destination);
                        return;
                    }
                }
                budget -= length;
                from = to;
            }
        }

        private bool TryOpenDoor()
        {
            var door = ClosedDoorNear(transform.position, profile.doorSearchRadius);
            if (door == null) return false;
            HoldDoor(door, doorDestination ?? goal ?? LastKnownPosition ?? door.transform.position);
            return true;
        }

        /// <summary>
        /// GDD 4.5.5: nấp tương đối quá lâu khiến Hunter tới kiểm tra (thời gian có thể điều chỉnh).
        /// Hunter chỉ nhận vị trí chỗ nấp (có sai số), không nhận vị trí chính xác của TAY.
        /// </summary>
        private void CheckLongHide()
        {
            var player = level.player;
            var spot = player.CurrentHide;
            if (spot != null && !spot.absolute && spot.outside != null && Current is (HunterState.Investigate or HunterState.Search) &&
                (transform.position - spot.outside.position).sqrMagnitude <= profile.captureRange * profile.captureRange &&
                HunterPerception.IsClear(Eye, spot.outside.position + Vector3.up * profile.eyeHeight, Obstacles))
            {
                HideChecked?.Invoke();
                player.ExposeRelativeHide();
                return;
            }
            if (spot == null || spot.absolute || player.HiddenSeconds <= profile.relativeHideCheckSeconds)
            {
                if (spot == null) checkedHide = null;
                return;
            }
            if (checkedHide == spot || Current is HunterState.Chase or HunterState.Investigate) return;
            checkedHide = spot;
            InvestigateSignal(spot.outside != null ? spot.outside.position : spot.transform.position);
        }

        private void TrackMovement(float delta)
        {
            Vector3 position = transform.position;
            bool intendsToMove = goal.HasValue && !Arrived && !agent.pathPending && !agent.isStopped;
            float minimumStep = profile.stuckSpeed * delta;
            bool stalled = intendsToMove && (position - previous).sqrMagnitude <= minimumStep * minimumStep;
            stuck = stalled ? stuck + delta : 0;
            if (!stalled && (position - previous).sqrMagnitude > minimumStep * minimumStep) stalledRepaths = 0;
            previous = position;
            bool blocked = stuck >= profile.stuckSeconds || failedPaths >= 5 || (intendsToMove && agent.isPathStale);
            if (!blocked) return;
            Vector3? destination = goal ?? LastKnownPosition;
            stuck = 0;
            failedPaths = 0;
            repath = 0;
            if (TryOpenDoor()) return;
            if (++stalledRepaths >= profile.stuckRecoveryAttempts && TryRecoverNavigation())
            {
                stalledRepaths = 0;
                if (destination.HasValue) MoveTo(destination.Value);
                return;
            }
            if (destination.HasValue && MoveTo(destination.Value))
            {
                if (agent.velocity.sqrMagnitude > 0.01f) return;
                Vector3 side = Vector3.Cross(Vector3.up, transform.forward) * 0.8f;
                if (MoveAside(position, side) || MoveAside(position, -side)) return;
            }
            if (Current != HunterState.Chase) ReturnToRoute();
        }

        private bool MoveAside(Vector3 position, Vector3 offset)
        {
            if (!NavMesh.SamplePosition(position + offset, out var nearby, 0.45f, agent.areaMask) ||
                (nearby.position - position).sqrMagnitude < 0.09f ||
                !HunterPerception.IsClear(Eye, nearby.position + Vector3.up * profile.eyeHeight, Obstacles)) return false;
            repath = 0;
            return MoveTo(nearby.position);
        }

        private bool TryRecoverNavigation()
        {
            IsTrackingPlayer = false;
            if (repath > 0) return false;
            repath = profile.stuckSeconds;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (NavMesh.SamplePosition(transform.position, out var nearest, profile.recoverySampleRadius, filter) &&
                HunterPerception.IsClear(Eye, nearest.position + Vector3.up * profile.eyeHeight, Obstacles) &&
                BindAgent(nearest.position))
            {
                previous = transform.position;
                stuck = 0;
                repath = 0;
                NavigationIssue = null;
                return true;
            }
            NavigationIssue = "Hunter chưa thể trở lại NavMesh từ vị trí hiện tại.";
            return false;
        }

        public void ApplyEmp(float seconds) => emp = Mathf.Max(emp, seconds);

        /// <summary>
        /// Choáng Hunter (GDD 4.3.9). Không có miễn choáng: trúng lúc đang hồi phục hoặc nổi giận vẫn choáng lại;
        /// Enrage cũ kết thúc, Enrage mới bắt đầu sau lần choáng này. Trả về false chỉ khi Hunter không ở trên NavMesh.
        /// </summary>
        public bool ApplyStun(float seconds, float fasterFor, float speedBonus)
        {
            if (!agent.isOnNavMesh) return false;
            if (Current is not (HunterState.Stunned or HunterState.Recovery)) beforeStun = Current;
            if (Current != HunterState.Stunned) Enter(HunterState.Stunned);
            enrage = 0;
            recovery = 0;
            stun = Mathf.Max(stun, seconds);
            enrageDuration = fasterFor;
            enrageBonus = speedBonus;
            IsTrackingPlayer = false;
            ReleaseDoor();
            agent.isStopped = true;
            return true;
        }

        private void TickDisabled(float delta)
        {
            agent.isStopped = true;
            if (Current == HunterState.Stunned)
            {
                stun -= delta;
                if (stun > profile.recoverySeconds) return;
                // Recovery occupies the final part of the stun, keeping total disable time within 3–5 seconds.
                recovery = Mathf.Max(0, stun);
                Enter(HunterState.Recovery);
                if (recovery > 0) return;
            }
            recovery -= delta;
            if (recovery > 0) return;
            enrage = enrageDuration;
            // GDD 4.3.7 Stunned/Recovery: hết choáng thì tiếp tục Chase hoặc Investigate theo trạng thái trước khi bị choáng.
            if (beforeStun == HunterState.Chase && LastKnownPosition.HasValue) Enter(HunterState.Chase, LastKnownPosition);
            else if (LastKnownPosition.HasValue) Enter(HunterState.Investigate, LastKnownPosition);
            else ReturnToRoute();
        }

        public void ResetRun(Transform spawn)
        {
            if (agent.isOnNavMesh) agent.ResetPath();
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(spawn.position, out var hit, 2, filter) || !BindAgent(hit.position))
            {
                NavigationIssue = "Hunter Spawn chưa kết nối NavMesh.";
                Debug.LogWarning($"Project ECHO: {NavigationIssue}", this);
            }
            else NavigationIssue = null;
            transform.rotation = spawn.rotation;
            previous = transform.position;
            LastKnownPosition = null;
            IsTrackingPlayer = false;
            waypoint = 0;
            ReleaseDoor();
            checkedHide = null;
            failedPaths = 0;
            stalledRepaths = 0;
            reaction = stuck = stun = recovery = emp = enrage = 0;
            decoy = null;
            decoyWork = decoyStalled = confused = 0;
            beforeStun = HunterState.Patrol;
            Enter(HunterState.Patrol);
        }

        private bool BindAgent(Vector3 position)
        {
            if (!agent.enabled)
            {
                transform.position = position;
                agent.enabled = true;
            }
            return agent.Warp(position);
        }
    }
}
