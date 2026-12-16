using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectEcho.Tests
{
    public sealed partial class OfficePlayTests
    {
        private GameObject root;
        private LevelManager level;
        private GameManager game;
        private PlayerController player;
        private HunterBrain hunter;
        private NavMeshAgent agent;
        private LevelRules rules;
        private PlayerTuning tuning;
        private HunterProfile hunterProfile;
        private NavMeshData mesh;
        private NavMeshDataInstance meshInstance;
        private string saveDirectory;

        [SetUp] public void SetUp()
        {
            rules = ScriptableObject.CreateInstance<LevelRules>();
            // Level giả ngoài chiến dịch: kiểm tra luật khóa kỹ năng thuần, không kèm kỹ năng có sẵn theo vị trí Arc.
            rules.levelId = "test-level";
            tuning = ScriptableObject.CreateInstance<PlayerTuning>();
            hunterProfile = ScriptableObject.CreateInstance<HunterProfile>();
            hunterProfile.signalUncertainty = 0;
            rules.spawnProtection = 0;
            mesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = new Vector3(40, 0.2f, 40),
                    transform = Matrix4x4.TRS(new Vector3(0, -0.1f, 0), Quaternion.identity, Vector3.one) }
            }, new Bounds(Vector3.zero, new Vector3(50, 10, 50)), Vector3.zero, Quaternion.identity);
            meshInstance = NavMesh.AddNavMeshData(mesh);

            root = new GameObject("Gameplay audit fixture");
            root.SetActive(false);
            level = root.AddComponent<LevelManager>();
            game = root.AddComponent<GameManager>();
            game.enabled = false;
            game.level = level;
            level.game = game;
            level.rules = rules;
            player = Child("TAY").AddComponent<PlayerController>();
            player.enabled = false;
            player.gameObject.layer = 2;
            player.tuning = tuning;
            player.input = player.gameObject.AddComponent<ProjectEcho.PlayerInput>();
            player.equipment = player.gameObject.AddComponent<PlayerEquipment>();
            player.equipment.player = player;
            player.interaction = player.gameObject.AddComponent<InteractionSystem>();
            player.interaction.player = player;
            var view = Child("View").AddComponent<ThirdPersonCamera>();
            view.enabled = false;
            view.player = player;
            view.cameraRig = Child("Camera").AddComponent<CinemachineCamera>();
            view.cameraRig.enabled = false;
            level.player = player;
            level.cameraView = view;
            level.playerSpawn = Child("Player spawn", new Vector3(0, 0, 6)).transform;
            level.hunterSpawn = Child("Hunter spawn").transform;
            hunter = Child("Hunter").AddComponent<HunterBrain>();
            hunter.enabled = false;
            hunter.level = level;
            hunter.profile = hunterProfile;
            level.hunter = hunter;
            agent = hunter.GetComponent<NavMeshAgent>();
            level.relay = Child("Relay", new Vector3(0, 0, 6)).AddComponent<DataRelay>();
            level.exit = Child("Exit", new Vector3(15, 0, 15)).AddComponent<ExitGate>();
            level.interactions = Array.Empty<Interactable>();
            level.waypoints = Array.Empty<Transform>();
            root.SetActive(true);
            root.GetComponent<AudioFeedback>().enabled = false;
            // Disable automatic frame ticks; exercise the same runtime steps deterministically.
            Invoke(hunter, "OnEnable");
            saveDirectory = Path.Combine(Application.temporaryCachePath, "echo-audit-" + Guid.NewGuid());
            game.LoadProfile(new SaveSystem(saveDirectory));
            Physics.SyncTransforms();
        }

        [TearDown] public void TearDown()
        {
            foreach (var device in Object.FindObjectsByType<SupportDevice>(FindObjectsSortMode.None))
                Object.DestroyImmediate(device.gameObject);
            Object.DestroyImmediate(root);
            meshInstance.Remove();
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(rules);
            Object.DestroyImmediate(tuning);
            Object.DestroyImmediate(hunterProfile);
            if (Directory.Exists(saveDirectory)) Directory.Delete(saveDirectory, true);
        }

        [Test] public void EC01_EC02_LockedOrMissingSelectionCannotStart()
        {
            rules.playtestSkills = new[] { Skill.Dash };
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            Assert.That(game.Selected, Is.EqualTo(Skill.None));
            Assert.That(game.CanStart, Is.False, "A skill is unlocked, so one must be chosen.");
            Assert.That(game.State.Current, Is.EqualTo(GameState.Briefing));
            game.Select(Skill.Dash);
            Assert.That(game.CanStart, Is.True, "Choosing a skill equips it; there is no confirm step.");
        }

        [Test] public void EC03_EC06_NoUnlocksAndRepeatedStart()
        {
            StartRun();
            Assert.That(game.Equipped, Is.EqualTo(Skill.None));
            game.Step(3);
            game.Collect("one");
            game.StartRun();
            Assert.That(game.Timer.Remaining, Is.EqualTo(rules.timeLimit - 3));
            Assert.That(game.Mission.ValidData, Is.EqualTo(1));
        }

        [Test] public void EC04_EC05_ChangedSelectionEquipsAndIsKeptAfterLeavingBriefing()
        {
            rules.playtestSkills = new[] { Skill.Dash, Skill.BurstSprint };
            game.OpenBriefing();
            game.Select(Skill.Dash);
            Assert.That(game.CanStart, Is.True);
            game.Select(Skill.BurstSprint);
            Assert.That(game.Selected, Is.EqualTo(Skill.BurstSprint));
            Assert.That(game.CanStart, Is.True);
            game.OpenMainMenu();
            Assert.That(game.Selected, Is.EqualTo(Skill.BurstSprint));
            game.OpenBriefing();
            Assert.That(game.Selected, Is.EqualTo(Skill.BurstSprint));
            Assert.That(game.CanStart, Is.True);
            game.StartRun();
            Assert.That(game.Equipped, Is.EqualTo(Skill.BurstSprint));
            Assert.That(player.equipment.SkillActive, Is.False);
        }

        [TestCase(false)] [TestCase(true)]
        public void EC07_EC08_CapturePreservesSkillAndClockAndCancelsRelay(bool armored)
        {
            StartRun(Skill.Dash);
            rules.playtestSkills = new[] { Skill.Dash, Skill.BurstSprint };
            FillData();
            game.BeginRelay();
            game.Step(2);
            float remaining = game.Timer.Remaining;
            if (armored) game.Inventory.Add(SupportItem.Armor);
            Assert.That(game.TryCapture(), Is.True);
            Assert.That(game.TryCapture(), Is.False);
            game.Select(Skill.BurstSprint);            game.OpenBriefing();
            Assert.That(game.State.Current, Is.EqualTo(GameState.Captured));
            Assert.That(game.Equipped, Is.EqualTo(Skill.Dash));
            Assert.That(game.Timer.Remaining, Is.EqualTo(remaining));
            Assert.That(game.Mission.ValidData, Is.EqualTo(armored ? 6 : 4));
            Assert.That(game.Mission.Threat, Is.EqualTo(armored ? 4 : 2));
            Assert.That(game.Mission.Relay, Is.EqualTo(RelayState.Idle));
            Assert.That(game.Mission.RelayProgress, Is.Zero);
            Assert.That(game.Captures, Is.EqualTo(armored ? 0 : 1));
            Assert.That(game.LastCaptureCancelledRelay, Is.True);
            Assert.That(game.Status, Does.Contain(armored ? "truyền lại từ đầu" : "Truyền bị hủy"));
            Assert.That(game.Inventory.Count(SupportItem.Armor), Is.Zero);
            game.Step(rules.captureSeconds);
            Assert.That(game.Timer.Remaining, Is.EqualTo(remaining - rules.captureSeconds).Within(0.001f));
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            Assert.That(player.transform.position, Is.EqualTo(level.playerSpawn.position));
            game.Select(Skill.BurstSprint);            Assert.That(game.Equipped, Is.EqualTo(Skill.Dash));
            game.TogglePause();
            game.Select(Skill.BurstSprint);
            Assert.That(game.Selected, Is.EqualTo(Skill.Dash));
        }

        [Test] public void EC09_TimeoutDuringCaptureAllowsNewSelection()
        {
            StartRun(Skill.Dash);
            game.TryCapture();
            game.Step(rules.timeLimit);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Failed));
            rules.playtestSkills = new[] { Skill.Dash, Skill.BurstSprint };
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);            game.StartRun();
            Assert.That(game.Equipped, Is.EqualTo(Skill.BurstSprint));
            Assert.That(game.Timer.Remaining, Is.EqualTo(rules.timeLimit));
        }

        [Test] public void EC10_WinPersistsUnlockForNextBriefing()
        {
            StartRun();
            FillData();
            game.BeginRelay();
            game.Step(rules.relaySeconds);
            game.Step(level.exit.openSeconds);
            player.Teleport(level.exit.transform.position, Quaternion.identity);
            Assert.That(game.TryExit(), Is.True);
            game.OpenBriefing();
            Assert.That(game.IsUnlocked(Skill.BurstSprint), Is.True);
            Assert.That(new SaveSystem(saveDirectory).Load().unlocked, Does.Contain(Skill.BurstSprint));
        }

        private void WinRun()
        {
            FillData();
            game.BeginRelay();
            game.Step(rules.relaySeconds);
            game.Step(level.exit.openSeconds);
            player.Teleport(level.exit.transform.position, Quaternion.identity);
            Assert.That(game.TryExit(), Is.True);
        }

        // GDD 6.8.7 + 4.4.4: lần bắt có Giáp không tính vào đánh giá sao; GDD 4.4.5: xu = 100 + giây còn lại; lưu sao tốt nhất.
        [Test] public void WinAwardsStarsAndCoinsIgnoringArmorCaptureAndKeepsBestStars()
        {
            StartRun();
            game.Inventory.Add(SupportItem.Armor);
            Assert.That(game.TryCapture(), Is.True);
            game.Step(rules.captureSeconds);
            WinRun();
            var first = game.LastResult;
            Assert.That(first.Captures, Is.Zero);
            Assert.That(first.Stars, Is.EqualTo(3));
            Assert.That(first.Coins, Is.EqualTo(100 + Mathf.FloorToInt(game.Timer.Remaining)));
            Assert.That(game.BestStars, Is.EqualTo(3));

            StartRun(Skill.BurstSprint);
            Assert.That(game.TryCapture(), Is.True);
            game.Step(rules.captureSeconds);
            WinRun();
            Assert.That(game.LastResult.Captures, Is.EqualTo(1));
            Assert.That(game.LastResult.Stars, Is.EqualTo(2));
            var saved = new SaveSystem(saveDirectory).Load();
            Assert.That(saved.version, Is.EqualTo(SaveSystem.CurrentVersion));
            Assert.That(saved.completed.Find(record => record.id == rules.levelId).bestStars, Is.EqualTo(3), "Giữ kết quả tốt nhất.");
            Assert.That(saved.coins, Is.EqualTo(first.Coins + game.LastResult.Coins));
            Assert.That(GameplayHud.Stars(game.LastResult.Stars), Is.EqualTo("★★☆"));
        }

        /// <summary>GDD 4.1.7: nâng cấp mua bằng xu, một lần mỗi kỹ năng, lưu hồ sơ và đổi thông số khi chơi.</summary>
        [Test] public void UpgradeCostsCoinsPersistsAndShortensDashCooldown()
        {
            rules.playtestSkills = new[] { Skill.Dash };
            Assert.That(game.UpgradeBlocker(Skill.Dash), Does.Contain("400"), "Chưa có xu.");
            Assert.That(game.BuyUpgrade(Skill.Dash), Is.False);
            Assert.That(game.UpgradeBlocker(Skill.HunterSensor), Is.EqualTo("Kỹ năng chưa mở khóa."));
            StartRun(Skill.Dash);
            WinRun();
            int coins = game.Coins;
            Assert.That(coins, Is.GreaterThanOrEqualTo(tuning.upgradePrice));
            Assert.That(game.BuyUpgrade(Skill.Dash), Is.True);
            Assert.That(game.Coins, Is.EqualTo(coins - tuning.upgradePrice));
            Assert.That(game.IsUpgraded(Skill.Dash), Is.True);
            Assert.That(game.BuyUpgrade(Skill.Dash), Is.False, "Chỉ một bậc nâng cấp.");
            var saved = new SaveSystem(saveDirectory).Load();
            Assert.That(saved.upgrades, Is.EqualTo(new[] { Skill.Dash }));
            Assert.That(saved.coins, Is.EqualTo(coins - tuning.upgradePrice));

            StartRun(Skill.Dash);
            Assert.That(game.UpgradeBlocker(Skill.Dash), Is.Not.Null);
            var floor = Child("Floor", new Vector3(0, -0.1f, 6)).AddComponent<BoxCollider>();
            floor.size = new Vector3(20, 0.2f, 20);
            var motor = player.GetComponent<CharacterController>();
            motor.center = Vector3.up * (motor.height * 0.5f);
            Physics.SyncTransforms();
            player.ApplyMovement(Vector3.down * 0.2f);
            Invoke(player.equipment, "Activate");
            Assert.That(player.IsDashing, Is.True);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(tuning.dashCooldownUpgraded));
        }

        /// <summary>Dữ liệu cốt truyện đã nhặt được giữ cả khi lượt thất bại hoặc rời lượt giữa chừng.</summary>
        [Test] public void LoreSurvivesFailedAndAbandonedRuns()
        {
            StartRun();
            Assert.That(game.Collect("lore-a"), Is.True);
            game.Step(rules.timeLimit);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Failed));
            Assert.That(new SaveSystem(saveDirectory).Load().lore, Is.EqualTo(new[] { "lore-a" }));

            StartRun();
            Assert.That(game.Collect("lore-b"), Is.True);
            game.TogglePause();
            game.OpenMainMenu();
            Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(game.HasLore("lore-b"), Is.True);
            Assert.That(new SaveSystem(saveDirectory).Load().lore, Is.EqualTo(new[] { "lore-a", "lore-b" }));
            Assert.That(game.LoreCount, Is.EqualTo(2));
        }

        [Test] public void TimeoutGivesZeroStarsAndNoCoins()
        {
            StartRun();
            FillData();
            game.Step(rules.timeLimit);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Failed));
            Assert.That(game.LastResult.Completed, Is.False);
            Assert.That(game.LastResult.Stars, Is.Zero);
            Assert.That(game.LastResult.Coins, Is.Zero);
            Assert.That(game.Coins, Is.Zero);
            Assert.That(game.BestStars, Is.Zero);
            Assert.That(GameplayHud.ResultDetails(game.LastResult, game.BestStars, game.Coins), Does.StartWith("0 sao"));
        }

        [Test] public void EC11_CancelBeforeStartDoesNotPersistOrStartRun()
        {
            rules.playtestSkills = new[] { Skill.Dash };
            game.OpenBriefing();
            game.Select(Skill.Dash);
            game.OpenMainMenu();
            Assert.That(game.Selected, Is.EqualTo(Skill.Dash), "Choosing equips at once and is kept for this session.");
            Assert.That(game.IsRunning, Is.False);
            Assert.That(game.Timer.Remaining, Is.Zero);
            Assert.That(File.Exists(Path.Combine(saveDirectory, "echo-profile.json")), Is.False);
        }

        [Test] public void EC12_RevokedAndUnknownSkillCannotBeEquipped()
        {
            rules.playtestSkills = new[] { Skill.Dash, (Skill)999 };
            game.OpenBriefing();
            game.Select((Skill)999);
            Assert.That(game.Selected, Is.EqualTo(Skill.None));
            game.Select(Skill.Dash);            rules.playtestSkills = Array.Empty<Skill>();
            game.StartRun();
            Assert.That(game.CanStart, Is.False);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Briefing));
        }

        [Test] public void RelayRangePausesProgressAndClockKeepsRunning()
        {
            StartRun();
            FillData();
            game.BeginRelay();
            game.Step(5);
            player.Teleport(new Vector3(10, 0, 0), Quaternion.identity);
            game.Step(5);
            Assert.That(game.Mission.RelayProgress, Is.EqualTo(0.25f));
            Assert.That(level.relay.Available, Is.False, "Không yêu cầu bấm F lần nữa khi đang truyền.");
            Assert.That(game.Mission.Threat, Is.EqualTo(4));
            player.Teleport(level.relay.transform.position, Quaternion.identity);
            game.Step(5);
            Assert.That(game.Mission.RelayProgress, Is.EqualTo(0.5f));
            Assert.That(game.Timer.Remaining, Is.EqualTo(rules.timeLimit - 15));
        }

        [TestCase(0, 1, false, 2.8f)]
        [TestCase(2, 2, false, 3.5f)]
        [TestCase(5, 3, true, 5.5f)]
        [TestCase(6, 4, true, 6f)]
        public void HunterWalksAtLowerThreatAndRunsAtHigherThreat(int data, int threat, bool runs, float chase)
        {
            StartRun();
            for (int i = 0; i < data; i++) game.Collect(i.ToString());
            hunter.Step(0.01f);
            Assert.That(hunter.Threat, Is.EqualTo(threat));
            Assert.That(hunter.Runs, Is.EqualTo(runs));
            var tier = hunterProfile.ForLevel(threat);
            Assert.That(agent.speed, Is.EqualTo(chase).Within(0.001f));
            tuning.forwardSpeed *= 1.1f;
            tuning.sprintSpeed *= 1.1f;
            hunter.Step(0.01f);
            Assert.That(agent.speed, Is.EqualTo(chase * 1.1f).Within(0.001f));
            player.Teleport(hunter.transform.position + Vector3.back * 15, Quaternion.identity);
            hunter.Step(0.01f);
            Assert.That(agent.speed, Is.EqualTo(tier.patrolSpeed).Within(0.001f));
        }

        [Test] public void CannotStartOrFinishTransmissionFromRelayRoof()
        {
            StartRun();
            FillData();
            var roof = level.relay.transform.position + Vector3.up * 1.88f;
            player.Teleport(roof, Quaternion.identity);
            game.BeginRelay();
            Assert.That(game.Mission.Relay, Is.EqualTo(RelayState.Idle));
            player.Teleport(level.relay.transform.position, Quaternion.identity);
            game.BeginRelay();
            player.Teleport(roof, Quaternion.identity);
            game.Step(rules.relaySeconds);
            Assert.That(game.Mission.RelayProgress, Is.Zero);
        }

        [TestCase(1.2f), TestCase(1.88f), TestCase(2.41f)]
        public void HunterCatchesJumpingTayInHorizontalRange(float height)
        {
            StartRun();
            player.Teleport(hunter.transform.position + new Vector3(0, height, 1.3f), Quaternion.identity);
            hunter.Step(0.01f);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Captured));
        }

        [Test] public void StunRecoveryEnrageAndEmpUseTuningWithoutStacking()
        {
            StartRun();
            hunter.Step(0.01f);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Chase));
            Assert.That(agent.speed, Is.EqualTo(hunterProfile.patrol.ChaseSpeed(tuning, false)).Within(0.001f));
            Vector3? lastKnown = hunter.LastKnownPosition;
            Assert.That(hunter.ApplyStun(tuning.stunSeconds, tuning.enrageSeconds, tuning.enrageBonus), Is.True);
            hunter.Step(tuning.stunSeconds - hunterProfile.recoverySeconds - 0.01f);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Stunned));
            Assert.That(agent.isStopped, Is.True);
            hunter.Step(0.02f);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Recovery));
            hunter.Step(hunterProfile.recoverySeconds);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Chase));
            Assert.That(hunter.LastKnownPosition, Is.EqualTo(lastKnown));
            Assert.That(hunter.EnrageRemaining, Is.EqualTo(4));
            hunter.ApplyEmp(tuning.empSeconds);
            hunter.ApplyEmp(tuning.empSeconds);
            hunter.ApplyEmp(1);
            Assert.That(hunter.EmpRemaining, Is.EqualTo(8));
            Assert.That(hunter.CanTraverse, Is.False);
            hunter.Step(0.01f);
            Assert.That(agent.speed, Is.EqualTo(hunterProfile.patrol.ChaseSpeed(tuning, false) * 1.15f * 0.5f).Within(0.001f));
            hunter.Step(4);
            Assert.That(hunter.EnrageRemaining, Is.Zero);
            Assert.That(agent.speed, Is.EqualTo(hunterProfile.patrol.ChaseSpeed(tuning, false) * 0.5f).Within(0.001f));
            hunter.Step(4);
            Assert.That(hunter.CanTraverse, Is.True);
            Assert.That(agent.speed, Is.EqualTo(hunterProfile.patrol.ChaseSpeed(tuning, false)).Within(0.001f));
        }

        [Test] public void SmokeBlocksOnlyIntersectingSightAndPreservesHearingAndMemory()
        {
            StartRun();
            FillData();
            hunter.Step(0.01f);
            var last = hunter.LastKnownPosition;
            SupportDevice.Spawn(level, tuning, SupportItem.Smoke, new Vector3(0, 0, 3), Vector3.zero);
            var cloud = Object.FindFirstObjectByType<SupportDevice>();
            Invoke(cloud, "MakeCloud");
            Assert.That(hunter.CanSeePlayer(), Is.False);
            Assert.That(HunterPerception.HasSight(new Vector3(10, 1, 0), Vector3.forward, new Vector3(10, 1, 5), 8, 90, 1), Is.True);
            hunter.ApplySmoke(tuning.smokeConfuseSeconds);
            Assert.That(hunter.LastKnownPosition, Is.EqualTo(last));
            Vector3 noise = new(4, 0, 1);
            level.EmitNoise(noise, 15);
            Assert.That(hunter.LastKnownPosition, Is.EqualTo(noise));
            hunter.Step(tuning.smokeConfuseSeconds);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Search));
            Assert.That(hunter.LastKnownPosition, Is.EqualTo(noise));
            Assert.That(tuning.smokeSeconds, Is.InRange(3, 4));
            Object.DestroyImmediate(cloud.gameObject);
            hunter.transform.rotation = Quaternion.identity;
            Assert.That(hunter.CanSeePlayer(), Is.True);
        }

        [TestCase(false)] [TestCase(true)]
        public void AbsoluteHideAtLevelFourRequiresUnwitnessedEntry(bool witnessed)
        {
            StartRun();
            FillData();
            var spot = MakeHide(true);
            if (!witnessed) hunter.transform.rotation = Quaternion.Euler(0, 180, 0);
            EnterHide(spot);
            Assert.That(player.IsSafelyHidden, Is.EqualTo(!witnessed));
            Assert.That(player.HideWitnessed, Is.EqualTo(witnessed));
            Assert.That(game.CanBeCaptured, Is.EqualTo(witnessed));
            hunter.transform.rotation = Quaternion.identity;
            hunter.Step(0.01f);
            Assert.That(hunter.IsTrackingPlayer, Is.EqualTo(witnessed));
        }

        [Test] public void RelativeHideIsInvestigatedAfterThirtySecondsAndExposedAtEntrance()
        {
            StartRun();
            hunter.transform.rotation = Quaternion.Euler(0, 180, 0);
            var spot = MakeHide(false);
            EnterHide(spot);
            Invoke(player, "TickHide", 30f);
            hunter.Step(0.01f);
            Assert.That(hunter.LastKnownPosition, Is.Null);
            Invoke(player, "TickHide", 0.1f);
            hunter.Step(0.01f);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Investigate));
            Assert.That(hunter.LastKnownPosition, Is.EqualTo(spot.outside.position));
            agent.Warp(spot.outside.position + Vector3.back);
            hunter.Step(0.01f);
            Assert.That(player.IsHiding, Is.False);
        }

        [TestCase(false)] [TestCase(true)]
        public void HunterWaitsAtClosedDoorAndNeverOpensLockedDoor(bool locked)
        {
            StartRun();
            var door = Child("Door", new Vector3(0, 0, 1.5f)).AddComponent<OfficeDoor>();
            door.startsOpen = false;
            door.locked = locked;
            door.panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.panel.transform.SetParent(door.transform);
            door.panel.transform.localPosition = Vector3.up;
            door.panel.transform.localScale = new Vector3(3, 2, 0.2f);
            door.ResetRun();
            level.interactions = new Interactable[] { door };
            Physics.SyncTransforms();
            hunter.ReceiveScannerSignal(player.transform.position, 15);
            hunter.Step(1);
            Assert.That(agent.isStopped, Is.True);
            Assert.That(door.IsOpen, Is.False);
            Assert.That(hunter.transform.position.z, Is.LessThan(door.transform.position.z));
            game.TogglePause();
            hunter.Step(10);
            Assert.That(door.IsOpen, Is.False);
            game.TogglePause();
            hunter.Step(1);
            Assert.That(door.IsOpen, Is.False);
            hunter.Step(1);
            Assert.That(door.IsOpen, Is.EqualTo(!locked));
        }

        [Test] public void StalledAgentRepathsThenRebindsWithoutCrossingObstacles()
        {
            StartRun();
            hunter.Step(0.01f);
            Vector3 before = hunter.transform.position;
            // No frames elapse, simulating an agent whose requested movement makes no progress.
            for (int i = 0; i < hunterProfile.stuckRecoveryAttempts; i++)
                Invoke(hunter, "TrackMovement", hunterProfile.stuckSeconds + 0.01f);
            Assert.That(agent.isOnNavMesh, Is.True);
            Assert.That(hunter.NavigationIssue, Is.Null);
            Assert.That(Vector3.Distance(before, hunter.transform.position), Is.LessThan(0.1f));
            Assert.That(typeof(HunterBrain).GetField("stalledRepaths", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hunter), Is.EqualTo(0));
        }

        [Test] public void EmpNeedsSupportAndClearanceForTheWholeBody()
        {
            StartRun();
            var position = player.transform.position;
            var floor = Child("Floor", position - Vector3.up * 0.1f).AddComponent<BoxCollider>();
            floor.size = new Vector3(8, 0.2f, 10);
            var wall = Child("Door jamb", position + new Vector3(0.55f, 1, 1.2f)).AddComponent<BoxCollider>();
            wall.size = new Vector3(0.1f, 2, 0.3f);
            Physics.SyncTransforms();
            game.Inventory.Add(SupportItem.Emp);
            int before = game.Inventory.Count(SupportItem.Emp);
            Assert.That(player.equipment.TryPlaceEmp(Vector3.forward, out _), Is.False);
            Invoke(player.equipment, "UseItem");
            Assert.That(game.Inventory.Count(SupportItem.Emp), Is.EqualTo(before));
            wall.transform.position = position + new Vector3(0, 1, 1.65f);
            Physics.SyncTransforms();
            Assert.That(player.equipment.TryPlaceEmp(Vector3.forward, out _), Is.False);
            wall.enabled = false;
            Assert.That(player.equipment.TryPlaceEmp(Vector3.forward, out var placed), Is.True);
            Assert.That(placed.y, Is.EqualTo(position.y + DeviceEffects.EmpGroundOffset).Within(0.001f));
            Assert.That(player.equipment.TryPlaceEmp((Vector3.forward + Vector3.right).normalized, out _), Is.True);
            floor.size = new Vector3(1, 0.2f, 10);
            Physics.SyncTransforms();
            Assert.That(player.equipment.TryPlaceEmp(Vector3.forward, out _), Is.False);
        }

        /// <summary>GDD 4.3.9: EMP slows and blocks traversal only; capture range still applies.</summary>
        [Test] public void EmpSlowsButDoesNotPreventCapture()
        {
            StartRun();
            player.Teleport(Vector3.forward, Quaternion.identity);
            hunter.ApplyEmp(tuning.empSeconds);
            hunter.Step(0.1f);
            Assert.That(hunter.EmpRemaining, Is.GreaterThan(0));
            Assert.That(game.State.Current, Is.EqualTo(GameState.Captured));
        }

        /// <summary>GDD 4.3.9: no stun immunity while recovering or enraged; enrage restarts after the new stun.</summary>
        [TestCase(false)] [TestCase(true)]
        public void StunAppliesAgainDuringRecoveryOrEnrage(bool enraged)
        {
            StartRun();
            hunter.Step(0.01f);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Chase));
            Assert.That(hunter.ApplyStun(tuning.stunSeconds, tuning.enrageSeconds, tuning.enrageBonus), Is.True);
            hunter.Step(tuning.stunSeconds - hunterProfile.recoverySeconds + 0.01f);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Recovery));
            if (enraged)
            {
                hunter.Step(hunterProfile.recoverySeconds);
                Assert.That(hunter.EnrageRemaining, Is.EqualTo(tuning.enrageSeconds));
            }

            Assert.That(hunter.ApplyStun(tuning.stunSeconds, tuning.enrageSeconds, tuning.enrageBonus), Is.True);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Stunned));
            Assert.That(hunter.EnrageRemaining, Is.Zero);
            Assert.That(hunter.StunRemaining, Is.EqualTo(tuning.stunSeconds).Within(0.001f));
            hunter.Step(tuning.stunSeconds - hunterProfile.recoverySeconds - 0.01f);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Stunned));
            hunter.Step(hunterProfile.recoverySeconds + 0.02f);
            Assert.That(hunter.Current, Is.EqualTo(HunterState.Chase), "The pre-stun state survives a stun applied during Recovery.");
            Assert.That(hunter.EnrageRemaining, Is.EqualTo(tuning.enrageSeconds));
        }

        /// <summary>GDD 4.1.7: Dash is instant, 3 m, with a 40-second cooldown.</summary>
        [Test] public void DashUsesFortySecondCooldown()
        {
            Assert.That(tuning.dashCooldown, Is.EqualTo(40));
            Assert.That(tuning.dashDistance, Is.EqualTo(3));
            StartRun(Skill.Dash);
            var floor = Child("Floor", new Vector3(0, -0.1f, 6)).AddComponent<BoxCollider>();
            floor.size = new Vector3(20, 0.2f, 20);
            var motor = player.GetComponent<CharacterController>();
            motor.center = Vector3.up * (motor.height * 0.5f);
            Physics.SyncTransforms();
            player.ApplyMovement(Vector3.down * 0.2f);
            Assert.That(player.Grounded, Is.True);

            Invoke(player.equipment, "Activate");
            Assert.That(player.IsDashing, Is.True);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(40));
            player.equipment.Tick(39.9f, false);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(0.1f).Within(0.001f));
            player.equipment.Tick(0.1f, false);
            Assert.That(player.equipment.SkillSeconds, Is.Zero);
        }

        /// <summary>GDD 2.2.3.2: number keys select a carried item, Q uses it; G is not bound.</summary>
        [Test] public void UseItemIsBoundToQOnly()
        {
            var paths = new List<string>();
            foreach (var binding in player.input.UseItem.bindings) paths.Add(binding.path);
            Assert.That(paths, Is.EqualTo(new[] { "<Keyboard>/q" }));
            Assert.That(MissionGuide.Controls, Does.Contain("Q dùng").And.Not.Contain("G"));
        }

        [Test] public void CaptureNoticeSaysTheClockKeepsRunning()
        {
            StartRun();
            FillData();
            Assert.That(game.TryCapture(), Is.True);
            Assert.That(game.Status, Does.Contain("Mất 2 dữ liệu").And.Contain("Đồng hồ vẫn chạy"));
        }

        [Test] public void OnlyScannerHighlightsPickupsAndAttractsHunter()
        {
            StartRun();
            var equipment = player.equipment;
            var light = equipment.scannerLight = Child("Lamp", player.Eye).AddComponent<Light>();
            light.type = LightType.Spot;
            light.enabled = false;
            var tier = hunterProfile.patrol;
            var aim = player.view.transform.rotation;
            var data = Child("Data", player.Eye + aim * new Vector3(3, 0, 5)).AddComponent<DataPickup>();
            var item = Child("Item", player.Eye + aim * Vector3.forward * 4);
            var part = item.AddComponent<MeshRenderer>();
            var pickup = item.AddComponent<SupportPickup>();
            level.interactions = new Interactable[] { data, pickup };
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            void Press(Key key, float seconds)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                InputSystem.Update();
                equipment.Tick(seconds, true);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
            }
            try
            {
                Press(Key.T, tuning.scannerExposure + 1);
                Assert.That(light.enabled, Is.True);
                Assert.That(light.intensity, Is.EqualTo(tuning.flashlightIntensity));
                Assert.That(equipment.ScannerExposure, Is.Zero);
                Assert.That(hunter.LastKnownPosition, Is.Null);
                Assert.That(hunter.SightRange(tier), Is.EqualTo(tier.sight));
                Assert.That(data.Glow, Is.Null);
                Assert.That(part.HasPropertyBlock(), Is.False);

                Press(Key.R, 1);
                Assert.That(light.intensity, Is.EqualTo(tuning.scannerIntensity));
                Assert.That(hunter.SightRange(tier), Is.EqualTo(tier.sight * hunterProfile.lightSightMultiplier));
                Assert.That(data.Glow, Is.EqualTo(DataPickup.ScanGlow));
                Assert.That(part.HasPropertyBlock(), Is.True);
                player.view.transform.rotation = aim * Quaternion.Euler(60, 0, 0);
                equipment.Tick(0.1f, true);
                Assert.That(data.Glow, Is.Null);
                Assert.That(part.HasPropertyBlock(), Is.False);

                player.view.transform.rotation = aim;
                var wall = Child("Wall", player.Eye + aim * Vector3.forward * 2).AddComponent<BoxCollider>();
                Physics.SyncTransforms();
                equipment.Tick(0.1f, true);
                Assert.That(part.HasPropertyBlock(), Is.False);
                Assert.That(data.Glow, Is.EqualTo(DataPickup.ScanGlow));
                wall.enabled = false;
                equipment.Tick(0.1f, true);
                Assert.That(part.HasPropertyBlock(), Is.True);
                Press(Key.T, 0.1f);
                Assert.That(data.Glow, Is.Null);
                Assert.That(part.HasPropertyBlock(), Is.False);
                Assert.That(equipment.ScannerCooldown, Is.Positive);
                Press(Key.R, 0.1f);
                Assert.That(equipment.ScannerOn, Is.False);
                Assert.That(light.enabled, Is.True);
                equipment.Tick(0.1f, false);
                Assert.That(light.enabled, Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        [Test] public void ScannerSignalsAtTwentySecondsAndCannotBypassCooldown()
        {
            StartRun();
            player.equipment.scannerLight = Child("Scanner").AddComponent<Light>();
            player.equipment.scannerLight.enabled = false;
            Invoke(player.equipment, "ToggleScanner");
            player.equipment.Tick(19.9f, true);
            Assert.That(hunter.LastKnownPosition, Is.Null);
            player.equipment.Tick(0.11f, true);
            Assert.That(player.equipment.ScannerSignalled, Is.True);
            Assert.That(hunter.LastKnownPosition, Is.EqualTo(player.transform.position));
            Invoke(player.equipment, "ToggleScanner");
            Assert.That(player.equipment.ScannerCooldown, Is.EqualTo(tuning.scannerCooldown));
            Invoke(player.equipment, "ToggleScanner");
            Assert.That(player.equipment.ScannerOn, Is.False);
            player.equipment.Tick(tuning.scannerCooldown, false);
            Invoke(player.equipment, "ToggleScanner");
            Assert.That(player.equipment.ScannerOn, Is.True);
            Assert.That(player.equipment.ScannerSignalIn, Is.EqualTo(20));
            Assert.That(game.TryCapture(), Is.True);
            Assert.That(player.equipment.ScannerOn, Is.False);
        }

        [TestCase(0f)]
        [TestCase(2f)]
        public void ScannerNeedsTwentyContinuousSecondsAfterEachToggle(float rest)
        {
            StartRun();
            tuning.scannerCooldown = rest;
            player.equipment.scannerLight = Child("Scanner").AddComponent<Light>();
            player.equipment.scannerLight.enabled = false;
            Invoke(player.equipment, "ToggleScanner");
            player.equipment.Tick(19, true);
            Invoke(player.equipment, "ToggleScanner");
            Assert.That(player.equipment.ScannerExposure, Is.Zero);
            player.equipment.Tick(rest, true);
            Invoke(player.equipment, "ToggleScanner");
            Assert.That(player.equipment.ScannerSignalIn, Is.EqualTo(20));
            player.equipment.Tick(19, true);
            Assert.That(player.equipment.ScannerSignalled, Is.False);
            Assert.That(hunter.LastKnownPosition, Is.Null);
            player.equipment.Tick(1, true);
            Assert.That(player.equipment.ScannerSignalled, Is.True);
            Assert.That(hunter.LastKnownPosition, Is.EqualTo(player.transform.position));
        }

        [Test] public void ScannerPausesWithGameAndResetsWhenForcedOff()
        {
            StartRun();
            player.equipment.scannerLight = Child("Scanner").AddComponent<Light>();
            player.equipment.scannerLight.enabled = false;
            Invoke(player.equipment, "ToggleScanner");
            player.equipment.Tick(12, true);
            game.TogglePause();
            player.equipment.Tick(10, true);
            Assert.That(player.equipment.ScannerExposure, Is.EqualTo(12));
            game.TogglePause();
            player.equipment.Tick(1, false);
            Assert.That(player.equipment.ScannerExposure, Is.Zero);
            player.equipment.Tick(tuning.scannerCooldown, false);
            Invoke(player.equipment, "ToggleScanner");
            player.equipment.Tick(10, true);
            Assert.That(player.equipment.ScannerExposure, Is.EqualTo(10));
            Assert.That(game.TryCapture(), Is.True);
            Assert.That(player.equipment.ScannerExposure, Is.Zero);
            Assert.That(player.equipment.ScannerCooldown, Is.EqualTo(tuning.scannerCooldown));
        }

        [TestCase(15f, true)] [TestCase(15.01f, false)]
        public void HunterSensorUsesInclusiveFifteenMetreRange(float distance, bool detected)
        {
            StartRun(Skill.HunterSensor);
            agent.Warp(player.transform.position + Vector3.right * distance);
            player.Teleport(hunter.transform.position - Vector3.right * distance, Quaternion.identity);
            Invoke(player.equipment, "Activate");
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(5));
            Assert.That(player.equipment.SensorPosition.HasValue, Is.EqualTo(detected));
            Assert.That(player.equipment.SensorLocalOffset.HasValue, Is.EqualTo(detected));
        }

        [Test] public void HunterSensorSamplesPositionAndHeadingOnlyAtOneSecondPulses()
        {
            StartRun(Skill.HunterSensor);
            Invoke(player.equipment, "Activate");
            var firstPosition = player.equipment.SensorPosition;
            var firstOffset = player.equipment.SensorLocalOffset;
            agent.Warp(new Vector3(3, 0, 6));
            player.view.SetYaw(90);
            player.equipment.Tick(0.6f, false);
            Assert.That(player.equipment.SensorPosition, Is.EqualTo(firstPosition));
            Assert.That(player.equipment.SensorLocalOffset, Is.EqualTo(firstOffset));
            player.equipment.Tick(0.6f, false);
            Assert.That(player.equipment.SensorPosition, Is.EqualTo(hunter.transform.position));
            Assert.That(player.equipment.SensorLocalOffset.Value.z, Is.EqualTo(3).Within(0.01f));
            agent.Warp(new Vector3(4, 0, 6));
            player.equipment.Tick(0.7f, false);
            Assert.That(player.equipment.SensorLocalOffset.Value.z, Is.EqualTo(3).Within(0.01f));
            player.equipment.Tick(0.11f, false);
            Assert.That(player.equipment.SensorLocalOffset.Value.z, Is.EqualTo(4).Within(0.01f));
            agent.Warp(new Vector3(18, 0, 6));
            player.equipment.Tick(1, false);
            Assert.That(player.equipment.SensorPosition, Is.Null);
            Assert.That(player.equipment.SensorLocalOffset, Is.Null);
        }

        [Test] public void HunterSensorEndsAtFiveSecondsAndRequiresThirtySecondCooldown()
        {
            StartRun(Skill.HunterSensor);
            Invoke(player.equipment, "Activate");
            game.TogglePause();
            player.equipment.Tick(20, false);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(5));
            game.TogglePause();
            player.equipment.Tick(5, false);
            Assert.That(player.equipment.SkillActive, Is.False);
            Assert.That(player.equipment.SensorPosition, Is.Null);
            Assert.That(player.equipment.SensorLocalOffset, Is.Null);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(30));
            Invoke(player.equipment, "Activate");
            Assert.That(player.equipment.SkillActive, Is.False);
            player.equipment.Tick(29, false);
            Invoke(player.equipment, "Activate");
            Assert.That(player.equipment.SkillActive, Is.False);
            player.equipment.Tick(1, false);
            Invoke(player.equipment, "Activate");
            Assert.That(player.equipment.SkillActive, Is.True);
            player.equipment.Tick(6, false);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(29));
        }

        [Test] public void CaptureClearsSensorPingAndRetainsCooldown()
        {
            StartRun(Skill.HunterSensor);
            Invoke(player.equipment, "Activate");
            Assert.That(player.equipment.SensorPosition, Is.Not.Null);
            game.TryCapture();
            Assert.That(player.equipment.SensorPosition, Is.Null);
            Assert.That(player.equipment.SensorLocalOffset, Is.Null);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(30));
            game.Step(rules.captureSeconds);
            Invoke(player.equipment, "Activate");
            Assert.That(player.equipment.SkillActive, Is.False);
        }

        [TestCase(false)] [TestCase(true)]
        public void DataPickupRecordsEvidenceAndShowsNonBlockingReadout(bool authoredLore)
        {
            StartRun();
            var pickup = Child("Evidence").AddComponent<DataPickup>();
            pickup.dataId = "log-01";
            pickup.displayName = "Existing pickup";
            if (authoredLore)
            {
                pickup.category = MissionDataType.MemoryFragment;
                pickup.loreTitle = "Fragment 01";
                pickup.logSnippet = "A remembered voice.";
            }
            level.interactions = new Interactable[] { pickup };
            game.TogglePause();
            pickup.Interact(player);
            Assert.That(game.Mission.Evidence, Is.Empty);
            game.TogglePause();
            pickup.Interact(player);
            Assert.That(game.Mission.ValidData, Is.EqualTo(1));
            Assert.That(game.Mission.Evidence[0].Category, Is.EqualTo(pickup.category));
            Assert.That(game.Mission.Evidence[0].Title, Is.EqualTo(pickup.EvidenceTitle));
            Assert.That(pickup.gameObject.activeSelf, Is.False);
            Assert.That(game.CanAct, Is.True);
            Assert.That(game.EvidenceReadout, Does.Contain(pickup.EvidenceTitle));
            Assert.That(game.EvidenceReadout, Does.Not.Contain($"{pickup.EvidenceTitle} · {pickup.EvidenceTitle}"));
            if (authoredLore) Assert.That(game.EvidenceReadout, Does.Contain(pickup.logSnippet));
            game.Step(rules.evidenceReadoutSeconds);
            Assert.That(game.EvidenceReadout, Is.Null);
            Assert.That(game.Mission.Evidence.Count, Is.EqualTo(1));
            game.TryCapture();
            Assert.That(pickup.gameObject.activeSelf, Is.True);
            Assert.That(game.Mission.HasData(pickup.dataId), Is.False);
            Assert.That(game.Mission.Evidence.Count, Is.EqualTo(1));
            game.Step(rules.captureSeconds);
            pickup.Interact(player);
            Assert.That(game.Mission.Evidence.Count, Is.EqualTo(1));
            game.TogglePause();
            game.OpenBriefing();
            game.StartRun();
            Assert.That(game.Mission.Evidence, Is.Empty);
            Assert.That(game.EvidenceReadout, Is.Null);
        }

        // GDD 4.4.3: vật phẩm nhiệm vụ có viền sáng khi nằm trong phạm vi tương tác; tắt khi rời xa hoặc đã nhặt.
        [Test] public void DataPickupGlowsInsideInteractionRangeAndAgainAfterRespawn()
        {
            StartRun();
            var pickup = Child("Glow pickup").AddComponent<DataPickup>();
            pickup.dataId = "glow-01";
            level.interactions = new Interactable[] { pickup };
            Vector3 Front(float distance) => player.Eye + player.view.Heading * Vector3.forward * distance;

            pickup.transform.position = Front(player.tuning.interactionRange + 3);
            player.interaction.Refresh();
            Assert.That(pickup.IsNearby, Is.False);
            Assert.That(pickup.Glow, Is.Null);

            pickup.transform.position = Front(1);
            player.interaction.Refresh();
            Assert.That(player.interaction.Target, Is.EqualTo(pickup));
            Assert.That(pickup.IsNearby, Is.True);
            Assert.That(pickup.Glow, Is.EqualTo(DataPickup.NearGlow));
            pickup.SetScanned(true);
            Assert.That(pickup.Glow, Is.EqualTo(DataPickup.NearGlow), "Ở gần thì viền sáng ưu tiên hơn tín hiệu quét.");

            pickup.transform.position = Front(player.tuning.interactionRange + 3);
            player.interaction.Refresh();
            Assert.That(pickup.IsNearby, Is.False);
            Assert.That(pickup.Glow, Is.EqualTo(DataPickup.ScanGlow));

            pickup.transform.position = Front(1);
            player.interaction.Refresh();
            pickup.Interact(player);
            Assert.That(pickup.gameObject.activeSelf, Is.False);
            Assert.That(pickup.Glow, Is.Null);

            game.TryCapture();
            game.Step(rules.captureSeconds);
            Assert.That(pickup.gameObject.activeSelf, Is.True);
            pickup.transform.position = Front(1);
            player.interaction.Refresh();
            Assert.That(pickup.IsNearby, Is.True, "Vật phẩm bị mất rồi xuất hiện lại phải sáng lại khi tới gần.");
        }

        // GDD 4.5.4: vật phẩm trong Tủ đồ / Ngăn kéo / Hộp lưu trữ chỉ nhặt được khi đã mở (F); lượt mới đóng lại.
        [TestCase(ContainerKind.Locker)] [TestCase(ContainerKind.Drawer)] [TestCase(ContainerKind.Container)]
        public void DataInsideContainerNeedsOpeningAndNewRunClosesIt(ContainerKind kind)
        {
            StartRun();
            Vector3 forward = player.view.Heading * Vector3.forward;
            var box = Child("Container", player.transform.position + forward * 1.1f).AddComponent<ContainerInteractable>();
            box.kind = kind;
            box.moving = Child("Moving part").transform;
            box.moving.SetParent(box.transform, false);
            var pickup = Child("Boxed data").AddComponent<DataPickup>();
            pickup.transform.SetParent(box.transform, false);
            pickup.transform.localPosition = Vector3.up * 1.2f;
            pickup.dataId = "boxed";
            level.interactions = new Interactable[] { box, pickup };
            box.ResetRun();

            Assert.That(box.IsOpen, Is.False);
            Assert.That(pickup.Container, Is.EqualTo(box));
            Assert.That(pickup.Available, Is.False);
            player.interaction.Refresh();
            Assert.That(player.interaction.Target, Is.EqualTo(box), "Chưa mở thì F nhắm vào vật chứa, không nhắm vật phẩm.");
            Assert.That(box.Prompt, Does.StartWith("Mở"));
            pickup.Interact(player);
            Assert.That(game.Mission.HasData("boxed"), Is.False);
            Assert.That(pickup.gameObject.activeSelf, Is.True);

            box.Interact(player);
            Assert.That(box.IsOpen, Is.True);
            Assert.That(pickup.Available, Is.True);
            Assert.That(box.Available, Is.False, "Đang mở và còn vật phẩm thì F ưu tiên nhặt.");
            player.interaction.Refresh();
            Assert.That(player.interaction.Target, Is.EqualTo(pickup));
            pickup.Interact(player);
            Assert.That(game.Mission.HasData("boxed"), Is.True);
            Assert.That(box.Available, Is.True);
            Assert.That(box.Prompt, Does.StartWith("Đóng"));

            game.TogglePause();
            game.OpenBriefing();
            game.StartRun();
            Assert.That(box.IsOpen, Is.False);
            Assert.That(box.OpenAmount, Is.Zero);
            Assert.That(box.moving.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(box.moving.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(pickup.gameObject.activeSelf, Is.True);
            Assert.That(pickup.Available, Is.False);
        }

        [UnityTest] public IEnumerator ContainerAnimatesOpenProcedurally()
        {
            StartRun();
            var box = Child("Locker").AddComponent<ContainerInteractable>();
            box.kind = ContainerKind.Locker;
            box.animationSeconds = 0.05f;
            box.moving = Child("Door hinge").transform;
            box.moving.SetParent(box.transform, false);
            box.ResetRun();
            box.Interact(player);
            // Batch -nographics chạy frame rất nhanh nên chờ theo thời gian, không theo số frame.
            float until = Time.time + 1;
            while (box.OpenAmount < 1 && Time.time < until) yield return null;
            Assert.That(box.OpenAmount, Is.EqualTo(1));
            Assert.That(Quaternion.Angle(box.moving.localRotation, Quaternion.identity), Is.EqualTo(box.openAngle).Within(0.5f));
        }

        // GDD 4.5.7: Locked → Opening → Open → Extraction; chỉ thoát khi Open; bị bắt sau khi truyền xong thì cổng về Locked.
        [Test] public void ExitGateMovesThroughGddStatesAndRelocksAfterCapture()
        {
            var exit = level.exit;
            exit.barrier = Child("Gate panel");
            exit.barrier.transform.SetParent(exit.transform, false);
            exit.openIndicator = Child("Gate indicator");
            StartRun();
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Locked));
            Assert.That(exit.barrier.activeSelf, Is.True);
            FillData();
            game.BeginRelay();
            game.Step(rules.relaySeconds);
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Opening));
            Assert.That(level.relay.Available, Is.False);
            Assert.That(game.Status, Does.Not.Contain("đã mở"));
            Assert.That(exit.barrier.activeSelf, Is.True, "Đang mở vẫn chặn lối đi.");
            player.Teleport(exit.transform.position, Quaternion.identity);
            Assert.That(game.TryExit(), Is.False, "Chưa Open thì chưa thoát được.");
            // Rời lối thoát: đứng trong đó lúc cổng Open là Extraction ngay (GDD 4.5.7), bước sau cần cổng ở trạng thái Open.
            player.Teleport(level.relay.transform.position, Quaternion.identity);
            game.Step(exit.openSeconds * 0.5f);
            Assert.That(exit.OpenProgress, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(exit.barrier.transform.localPosition.y, Is.LessThan(0));
            game.Step(exit.openSeconds * 0.5f);
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Open));
            Assert.That(exit.barrier.activeSelf, Is.False);
            Assert.That(exit.openIndicator.activeSelf, Is.True);

            Assert.That(game.TryCapture(), Is.True);
            Assert.That(level.relay.Available, Is.True);
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Locked));
            Assert.That(exit.barrier.activeSelf, Is.True);
            Assert.That(exit.barrier.transform.localPosition, Is.EqualTo(Vector3.zero));
            game.Step(rules.captureSeconds);

            FillData();
            game.BeginRelay();
            game.Step(rules.relaySeconds);
            game.Step(exit.openSeconds);
            player.Teleport(exit.transform.position, Quaternion.identity);
            Assert.That(game.TryExit(), Is.True);
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Extraction));
            StartRun(Skill.BurstSprint);
            Assert.That(game.LastCaptureLost, Is.Zero);
            Assert.That(game.LastCaptureArmored, Is.False);
            Assert.That(game.LastCaptureCancelledRelay, Is.False);
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Locked));
        }

        // GDD 4.5.3: cửa khóa có đèn trạng thái (đỏ / vàng / xanh) và âm thanh khi mở khóa xong hoặc hủy.
        [Test] public void LockedDoorShowsStatusLightAndSignalsUnlockAndCancel()
        {
            StartRun();
            var door = Child("Locked door").AddComponent<OfficeDoor>();
            door.locked = true;
            door.startsOpen = false;
            door.statusLight = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
            door.statusLight.transform.SetParent(door.transform, false);
            Object.Destroy(door.statusLight.GetComponent<Collider>());
            door.ResetRun();
            var cues = new List<MissionCue>();
            game.Feedback += cues.Add;
            Color Light()
            {
                var block = new MaterialPropertyBlock();
                door.statusLight.GetPropertyBlock(block);
                return block.GetColor("_BaseColor");
            }
            Assert.That(door.LockState, Is.EqualTo(DoorLockState.Locked));
            Assert.That(((Vector4)(Light() - OfficeDoor.LockedLight)).magnitude, Is.LessThan(0.01f));

            door.HoldChanged(player, true, false);
            Assert.That(door.LockState, Is.EqualTo(DoorLockState.Unlocking));
            Assert.That(((Vector4)(Light() - OfficeDoor.UnlockingLight)).magnitude, Is.LessThan(0.01f));
            door.HoldChanged(player, false, true);
            Assert.That(door.LockState, Is.EqualTo(DoorLockState.Locked));
            Assert.That(((Vector4)(Light() - OfficeDoor.LockedLight)).magnitude, Is.LessThan(0.01f));
            Assert.That(cues, Is.EqualTo(new[] { MissionCue.DoorUnlockCancelled }));

            door.HoldChanged(player, true, false);
            door.HoldChanged(player, false, false);
            door.Interact(player);
            Assert.That(door.LockState, Is.EqualTo(DoorLockState.Unlocked));
            Assert.That(door.IsOpen, Is.True);
            Assert.That(((Vector4)(Light() - OfficeDoor.UnlockedLight)).magnitude, Is.LessThan(0.01f));
            Assert.That(cues, Is.EqualTo(new[] { MissionCue.DoorUnlockCancelled, MissionCue.DoorUnlocked }));

            door.ResetRun();
            Assert.That(door.LockState, Is.EqualTo(DoorLockState.Locked));
            Assert.That(((Vector4)(Light() - OfficeDoor.LockedLight)).magnitude, Is.LessThan(0.01f));
            game.Feedback -= cues.Add;
        }

        // GDD 4.3.9 / 6.9.5: phản hồi Hunter đo trong game: gần hơn hoặc cấp cao hơn thì nhịp tim mạnh hơn; nhiễu theo khoảng cách.
        [Test] public void HunterFeedbackIntensifiesWithDistanceAndThreat()
        {
            StartRun();
            var audio = game.GetComponent<AudioFeedback>();
            Assert.That(audio, Is.Not.Null);
            Vector3 tay = player.transform.position;
            hunter.transform.position = tay + Vector3.right * (audio.heartbeatRange + 5);
            audio.Measure();
            Assert.That(game.Mission.Threat, Is.EqualTo(1));
            Assert.That(audio.HeartbeatIntensity, Is.Zero);
            Assert.That(audio.StaticIntensity, Is.Zero);

            hunter.transform.position = tay + Vector3.right * audio.heartbeatRange * 0.5f;
            audio.Measure();
            float midBeat = audio.HeartbeatIntensity, midStatic = audio.StaticIntensity;
            Assert.That(midBeat, Is.GreaterThan(0));
            Assert.That(midStatic, Is.GreaterThan(0));

            hunter.transform.position = tay + Vector3.right * audio.heartbeatRange * 0.2f;
            audio.Measure();
            Assert.That(audio.HeartbeatIntensity, Is.GreaterThan(midBeat));
            Assert.That(audio.StaticIntensity, Is.GreaterThan(midStatic));

            hunter.transform.position = tay + Vector3.right * audio.heartbeatRange * 0.5f;
            FillData();
            Assert.That(game.Mission.Threat, Is.GreaterThan(1));
            audio.Measure();
            Assert.That(audio.HeartbeatIntensity, Is.GreaterThan(midBeat), "Cùng khoảng cách, Hunter cấp cao hơn thì tim đập mạnh hơn.");
            Assert.That(audio.StaticIntensity, Is.EqualTo(midStatic).Within(0.0001f), "Nhiễu chỉ phụ thuộc mức tiếp cận.");
        }

        [Test] public void MissionCuesFireOnceForEachSuccessfulTransitionIncludingRelayAtLevelFour()
        {
            StartRun();
            var cues = new List<MissionCue>();
            var threats = new List<int>();
            game.Feedback += cue =>
            {
                cues.Add(cue);
                if (cue == MissionCue.ThreatEscalated) threats.Add(game.Mission.Threat);
            };
            game.BeginRelay(); // Not enough data.
            Assert.That(cues, Is.Empty);
            FillData();
            Assert.That(threats, Is.EqualTo(new[] { 2, 3, 4 }));
            game.Collect("0"); // Duplicate cannot replay escalation.
            Assert.That(cues.Count, Is.EqualTo(3));
            game.BeginRelay();
            game.BeginRelay();
            Assert.That(cues.FindAll(cue => cue == MissionCue.RelayLockdown).Count, Is.EqualTo(1));
            player.Teleport(new Vector3(10, 0, 0), Quaternion.identity);
            game.Step(rules.relaySeconds);
            Assert.That(cues.Contains(MissionCue.ExitOpened), Is.False);
            player.Teleport(level.relay.transform.position, Quaternion.identity);
            game.Step(rules.relaySeconds);
            Assert.That(cues.FindAll(cue => cue == MissionCue.RelayCompleted).Count, Is.EqualTo(1));
            Assert.That(cues.Contains(MissionCue.ExitOpened), Is.False);
            game.Step(level.exit.openSeconds / 2);
            game.TogglePause();
            game.Step(level.exit.openSeconds);
            Assert.That(cues.Contains(MissionCue.ExitOpened), Is.False);
            game.TogglePause();
            game.Step(level.exit.openSeconds / 2);
            Assert.That(level.exit.IsOpen, Is.True);
            game.Step(1);
            Assert.That(cues.FindAll(cue => cue == MissionCue.ExitOpened).Count, Is.EqualTo(1));
            game.TryCapture();
            Assert.That(game.Mission.Threat, Is.EqualTo(2));
            Assert.That(threats.Count, Is.EqualTo(3), "Dropping a level is not an escalation.");
            game.Step(rules.captureSeconds);
            foreach (var entry in game.Mission.Evidence)
                if (!game.Mission.HasData(entry.Id)) game.Collect(entry.Id);
            game.BeginRelay();
            game.Step(rules.relaySeconds);
            Assert.That(cues.FindAll(cue => cue == MissionCue.RelayLockdown).Count, Is.EqualTo(2));
            Assert.That(cues.FindAll(cue => cue == MissionCue.RelayCompleted).Count, Is.EqualTo(2));
            Assert.That(cues.FindAll(cue => cue == MissionCue.ExitOpened).Count, Is.EqualTo(1));
            game.Step(level.exit.openSeconds);
            Assert.That(cues.FindAll(cue => cue == MissionCue.ExitOpened).Count, Is.EqualTo(2));
        }

        [TestCase(0f, 1)]
        [TestCase(1.5f, 0)]
        public void ExitCueHandlesInstantOpeningAndCancelledOpening(float openingSeconds, int expected)
        {
            level.exit.openSeconds = openingSeconds;
            StartRun();
            FillData();
            int opened = 0;
            game.Feedback += cue => { if (cue == MissionCue.ExitOpened) opened++; };
            game.BeginRelay();
            game.Step(rules.relaySeconds);
            Assert.That(opened, Is.EqualTo(expected));
            Assert.That(game.TryCapture(), Is.True);
            game.Step(rules.captureSeconds + 2);
            Assert.That(level.exit.State, Is.EqualTo(ExitGateState.Locked));
            Assert.That(opened, Is.EqualTo(expected));
        }

        [UnityTest] public IEnumerator EmpSuspendsAuthoredLinkTraversalAndResumesOnExpiry()
        {
            StartRun();
            agent.enabled = false;
            meshInstance.Remove();
            Object.DestroyImmediate(mesh);
            var sources = new List<NavMeshBuildSource>();
            foreach (float z in new[] { -5f, 8f }) sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = new Vector3(10, 0.2f, 10),
                transform = Matrix4x4.TRS(new Vector3(0, -0.1f, z), Quaternion.identity, Vector3.one)
            });
            mesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources,
                new Bounds(Vector3.zero, new Vector3(50, 10, 50)), Vector3.zero, Quaternion.identity);
            meshInstance = NavMesh.AddNavMeshData(mesh);
            var link = NavMesh.AddLink(new NavMeshLinkData
            {
                startPosition = new Vector3(0, 0, -1), endPosition = new Vector3(0, 0, 4),
                width = 1, bidirectional = true, agentTypeID = agent.agentTypeID
            });
            try
            {
                hunter.transform.position = new Vector3(0, 0, -2);
                agent.enabled = true;
                Assert.That(agent.isOnNavMesh, Is.True);
                agent.isStopped = false;
                agent.speed = 10;
                Assert.That(agent.SetDestination(new Vector3(0, 0, 6)), Is.True);
                // Chờ theo thời gian thực (không theo số frame): batchmode chạy frame rất nhanh nên 240 frame có thể chưa đủ.
                float deadline = Time.realtimeSinceStartup + 10f;
                while (!agent.isOnOffMeshLink && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(agent.isOnOffMeshLink, Is.True,
                    $"Agent must reach the authored link. pos={agent.transform.position} pending={agent.pathPending} " +
                    $"status={agent.pathStatus} hasPath={agent.hasPath} remaining={agent.remainingDistance:0.00} " +
                    $"velocity={agent.velocity} stopped={agent.isStopped} onMesh={agent.isOnNavMesh}");
                hunter.ApplyEmp(tuning.empSeconds);
                Vector3 stopped = hunter.transform.position;
                hunter.Step(0.1f);
                Assert.That(hunter.transform.position, Is.EqualTo(stopped));
                Assert.That(agent.isOnOffMeshLink, Is.True);
                hunter.Step(tuning.empSeconds);
                Assert.That(hunter.CanTraverse, Is.True);
                Assert.That(agent.isOnOffMeshLink, Is.False);
                Assert.That(hunter.transform.position.z, Is.GreaterThanOrEqualTo(4));
            }
            finally { NavMesh.RemoveLink(link); }
        }

        [TestCase(0f)] [TestCase(90f)] [TestCase(37f)]
        public void OpenDoorCannotCloseOnPlayerWithDisabledRotatedPanel(float yaw)
        {
            StartRun();
            var door = Child("Door", new Vector3(10, 0, 3)).AddComponent<OfficeDoor>();
            door.transform.rotation = Quaternion.Euler(0, yaw, 0);
            door.transform.localScale = new Vector3(1.5f, 1, 0.8f);
            var panel = Child("Panel");
            panel.transform.SetParent(door.transform, false);
            var box = panel.AddComponent<BoxCollider>();
            box.center = Vector3.up;
            box.size = new Vector3(1.6f, 2, 0.15f);
            door.panel = panel;
            door.startsOpen = true;
            door.ResetRun();
            int noises = 0;
            level.Noise += (_, _) => noises++;

            player.Teleport(door.transform.TransformPoint(new Vector3(0, 0, 0.03f)), Quaternion.identity);
            door.Interact(player);
            Assert.That(door.IsOpen, Is.True, "Closing must not reactivate a collider around TAY.");
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(noises, Is.Zero);

            player.Teleport(door.transform.position + door.transform.forward * 2, Quaternion.identity);
            door.Interact(player);
            Assert.That(door.IsOpen, Is.False, "Closing is allowed once TAY clears the panel.");
            Assert.That(panel.activeSelf, Is.True);
            Assert.That(noises, Is.EqualTo(1));
        }

        [TestCase(false)] [TestCase(true)]
        public void UnlockHoldIsCancelledByAirborneOrDashMovement(bool dash)
        {
            StartRun();
            var floor = Child("Floor", new Vector3(0, -0.1f, 6)).AddComponent<BoxCollider>();
            floor.size = new Vector3(20, 0.2f, 20);
            var motor = player.GetComponent<CharacterController>();
            motor.center = Vector3.up * (motor.height * 0.5f);
            Physics.SyncTransforms();
            player.ApplyMovement(Vector3.down * 0.2f);
            Assert.That(player.Grounded, Is.True);
            Vector3 standing = player.transform.position;
            var door = Child("Locked door", standing + Vector3.forward).AddComponent<OfficeDoor>();
            door.startsOpen = false;
            door.locked = true;
            door.ResetRun();
            level.interactions = new Interactable[] { door };
            // Batch/editor runs have no focused Game View, so keyboard input would reach the Editor instead of Play Mode actions.
            // Both settings are required for unfocused Play Mode to process player updates; restored below.
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
                InputSystem.Update();
                player.interaction.Refresh();
                Invoke(player.interaction, "TickHold", door.unlockSeconds * 0.25f);
                Assert.That(player.interaction.HoldProgress, Is.GreaterThan(0));
                Assert.That(door.locked, Is.True);

                if (dash) Assert.That(player.TryDash(), Is.True);
                else
                {
                    player.Teleport(standing + Vector3.up * 2, Quaternion.identity);
                    player.ApplyMovement(Vector3.down * 0.01f);
                    Assert.That(player.Grounded, Is.False);
                }
                Invoke(player.interaction, "TickHold", door.unlockSeconds + 1);
                Assert.That(player.interaction.HoldProgress, Is.Zero);
                Assert.That(door.locked, Is.True);

                player.Teleport(standing, Quaternion.identity);
                player.ApplyMovement(Vector3.down * 0.2f);
                Assert.That(player.Grounded, Is.True);
                Invoke(player.interaction, "TickHold", door.unlockSeconds * 0.25f);
                Assert.That(player.interaction.HoldProgress, Is.EqualTo(0.25f).Within(0.001f));
                Invoke(player.interaction, "TickHold", door.unlockSeconds);
                Assert.That(door.locked, Is.False);
                Assert.That(door.IsOpen, Is.True);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        private HideSpot MakeHide(bool absolute)
        {
            var spot = Child("Hide").AddComponent<HideSpot>();
            spot.absolute = absolute;
            spot.outside = Child("Outside", player.transform.position).transform;
            spot.inside = Child("Inside", player.transform.position + Vector3.forward).transform;
            return spot;
        }

        private void EnterHide(HideSpot spot)
        {
            // The fixture has a NavMesh but no rendered floor; seed the transition after the grounded input guard.
            typeof(PlayerController).GetField("hiding", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, spot);
            typeof(PlayerController).GetField("hideRemaining", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, 0.01f);
            Invoke(player, "TickHide", 0.02f);
        }

        private void StartRun(Skill skill = Skill.None)
        {
            if (skill != Skill.None) rules.playtestSkills = new[] { skill };
            game.OpenBriefing();
            if (skill != Skill.None) game.Select(skill);
            game.StartRun();
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            Physics.SyncTransforms();
        }

        private void FillData()
        {
            for (int i = 0; i < rules.requiredData; i++) game.Collect(i.ToString());
        }

        private GameObject Child(string name, Vector3 position = default)
        {
            var node = new GameObject(name);
            node.transform.SetParent(root.transform);
            node.transform.position = position;
            return node;
        }

        private static object Invoke(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    }
}
