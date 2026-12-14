using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectEcho.Tests
{
    /// <summary>
    /// Test hồi quy cho các lỗi đã sửa, trên cùng fixture Gameplay của <see cref="OfficePlayTests"/>:
    /// lưu hồ sơ khi ghi lỗi, điều kiện thoát, bị bắt cùng khung hình, Pause, Dash, cửa, nâng cấp, cổng có collider thật.
    /// </summary>
    public sealed partial class OfficePlayTests
    {
        private SaveProfile Profile =>
            (SaveProfile)typeof(GameManager).GetField("profile", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);

        /// <summary>Chặn ghi hồ sơ: thư mục trùng tên file tạm làm File.WriteAllText thất bại (giống đĩa từ chối ghi).</summary>
        private string BlockSaving()
        {
            string blocker = Path.Combine(saveDirectory, "echo-profile.json.tmp");
            Directory.CreateDirectory(blocker);
            return blocker;
        }

        private SaveProfile OnDisk => new SaveSystem(saveDirectory).Load();

        private void Ground()
        {
            var floor = Child("Floor", new Vector3(0, -0.1f, 0)).AddComponent<BoxCollider>();
            floor.size = new Vector3(40, 0.2f, 40);
            var motor = player.GetComponent<CharacterController>();
            motor.center = Vector3.up * (motor.height * 0.5f);
            Physics.SyncTransforms();
            player.ApplyMovement(Vector3.down * 0.2f);
            Assert.That(player.Grounded, Is.True);
        }

        private void SimulateDash()
        {
            for (int i = 0; i < 30; i++) Invoke(player, "Move", 0.02f);
            Physics.SyncTransforms();
        }

        private void OpenGate()
        {
            FillData();
            game.BeginRelay();
            game.Step(rules.relaySeconds);
            game.Step(level.exit.openSeconds);
            Assert.That(level.exit.IsOpen, Is.True);
        }

        /// <summary>Bỏ lượt đang chơi (Pause → Sảnh) để StartRun kế tiếp mở lượt mới với kỹ năng khác.</summary>
        private void LeaveRun()
        {
            game.TogglePause();
            game.OpenMainMenu();
            Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu));
        }

        private static IEnumerator Seconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        // ------------------------------------------------------------------ Hồ sơ: lưu khi ghi lỗi, đọc hồ sơ hỏng

        [Test] public void CollectedLoreIsReadableFromANewSaveSystemImmediately()
        {
            StartRun();
            Assert.That(game.Collect("lore-now", "Clone ID", MissionDataType.CloneId), Is.True);
            Assert.That(OnDisk.lore, Is.EqualTo(new[] { "lore-now" }), "Lore phải nằm trên đĩa ngay khi nhặt, không chờ hết lượt.");
            Assert.That(game.HasUnsavedChanges, Is.False);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
        }

        [Test] public void FailedUpgradeSaveRollsBackAndSucceedsOnRetry()
        {
            rules.playtestSkills = new[] { Skill.Dash };
            StartRun(Skill.Dash);
            WinRun();
            int coins = game.Coins;
            Assert.That(coins, Is.GreaterThanOrEqualTo(tuning.upgradePrice));

            string blocker = BlockSaving();
            Assert.That(game.BuyUpgrade(Skill.Dash, out string error), Is.False);
            Assert.That(error, Does.Contain("Không lưu được"));
            Assert.That(game.Coins, Is.EqualTo(coins), "Xu được hoàn lại.");
            Assert.That(game.IsUpgraded(Skill.Dash), Is.False, "Không báo đã nâng cấp khi chưa ghi được.");
            Assert.That(game.SaveFailed, Is.True);
            Assert.That(game.HasUnsavedChanges, Is.True);
            Assert.That(OnDisk.upgrades, Is.Empty);
            Assert.That(OnDisk.coins, Is.EqualTo(coins));

            Directory.Delete(blocker);
            Assert.That(game.BuyUpgrade(Skill.Dash, out error), Is.True, error);
            Assert.That(error, Is.Null);
            Assert.That(game.HasUnsavedChanges, Is.False);
            Assert.That(game.SaveFailed, Is.False);
            Assert.That(OnDisk.upgrades, Is.EqualTo(new[] { Skill.Dash }));
            Assert.That(OnDisk.coins, Is.EqualTo(coins - tuning.upgradePrice));
        }

        [Test] public void FailedLoreSaveStaysDirtyAndIsWrittenByTheNextSave()
        {
            StartRun();
            string blocker = BlockSaving();
            Assert.That(game.Collect("lore-1"), Is.True);
            Assert.That(game.HasLore("lore-1"), Is.True);
            Assert.That(game.HasUnsavedChanges, Is.True);
            Assert.That(game.SaveFailed, Is.True);
            Assert.That(OnDisk.lore, Is.Empty);

            Directory.Delete(blocker);
            Assert.That(game.Collect("lore-2"), Is.True);
            Assert.That(OnDisk.lore, Is.EqualTo(new[] { "lore-1", "lore-2" }), "Lần ghi kế tiếp ghi cả lore trước đó.");
            Assert.That(game.HasUnsavedChanges, Is.False);

            blocker = BlockSaving();
            Assert.That(game.Collect("lore-3"), Is.True);
            Directory.Delete(blocker);
            game.TogglePause();
            game.OpenMainMenu();
            Assert.That(OnDisk.lore, Is.EqualTo(new[] { "lore-1", "lore-2", "lore-3" }), "Rời lượt cũng ghi lại hồ sơ còn dirty.");
            Assert.That(game.HasUnsavedChanges, Is.False);
        }

        // ------------------------------------------------------------------ Điều kiện thoát (GDD 2.8, 4.5.7)

        [Test] public void ExitInteractOutsideThePassageDoesNotWinAndEnteringItExtracts()
        {
            var exit = level.exit;
            exit.passage = Child("Passage", exit.transform.position + Vector3.forward * 1.5f).transform;
            StartRun();
            OpenGate();

            // Đứng ngay trước cổng (trong activationRadius cũ 1,75 m) nhưng chưa vào lối thoát.
            player.Teleport(exit.transform.position, Quaternion.identity);
            Assert.That(level.IsAtExit, Is.False);
            exit.Interact(player);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing), "Bấm F ở cổng không được tính là thoát.");
            Assert.That(game.Status, Does.Contain("Đi qua cổng"));
            game.Step(0.1f);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Open));

            player.Teleport(exit.passage.position + Vector3.right * 0.3f, Quaternion.identity);
            Assert.That(level.IsAtExit, Is.True);
            game.Step(0.02f);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Complete), "Vào lối thoát khi cổng Open là Extraction.");
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Extraction));
        }

        // ------------------------------------------------------------------ Bị bắt cùng khung hình

        [Test] public void CaptureInTheFrameRelayCompletesVoidsTheDelivery()
        {
            StartRun();
            FillData();
            game.BeginRelay();
            game.Step(rules.relaySeconds);
            Assert.That(game.Mission.Relay, Is.EqualTo(RelayState.Complete));
            Assert.That(game.TryCapture(), Is.True);
            Assert.That(game.Mission.Relay, Is.Not.EqualTo(RelayState.Complete));
            Assert.That(level.exit.State, Is.EqualTo(ExitGateState.Locked));
            player.Teleport(level.exit.transform.position, Quaternion.identity);
            Assert.That(game.TryExit(), Is.False);
            game.Step(rules.captureSeconds);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            Assert.That(level.exit.State, Is.EqualTo(ExitGateState.Locked));
        }

        [TestCase(true)] [TestCase(false)]
        public void CaptureAndExtractionInOneFrameHaveExactlyOneOutcome(bool exitFirst)
        {
            StartRun();
            OpenGate();
            player.Teleport(level.exit.transform.position, Quaternion.identity);
            bool exited, captured;
            if (exitFirst)
            {
                exited = game.TryExit();
                captured = game.TryCapture();
            }
            else
            {
                captured = game.TryCapture();
                exited = game.TryExit();
            }
            Assert.That(exited, Is.EqualTo(exitFirst));
            Assert.That(captured, Is.EqualTo(!exitFirst));
            Assert.That(game.State.Current, Is.EqualTo(exitFirst ? GameState.Complete : GameState.Captured));
            Assert.That(game.Captures, Is.EqualTo(exitFirst ? 0 : 1));
            if (exitFirst) Assert.That(game.BestStars, Is.EqualTo(3));
            else
            {
                Assert.That(game.BestStars, Is.Zero);
                Assert.That(level.exit.State, Is.EqualTo(ExitGateState.Locked));
            }
        }

        [TestCase(true)] [TestCase(false)]
        public void CaptureAndTimeoutInOneFrameEndAsTimeout(bool captureFirst)
        {
            StartRun();
            FillData();
            game.Step(rules.timeLimit - 0.5f);
            if (captureFirst) Assert.That(game.TryCapture(), Is.True);
            game.Step(1);
            if (!captureFirst) Assert.That(game.TryCapture(), Is.False);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Failed));
            Assert.That(game.LastResult.Completed, Is.False);
            Assert.That(game.LastResult.Coins, Is.Zero);
            Assert.That(game.Coins, Is.Zero);
        }

        // ------------------------------------------------------------------ Pause (mockup UI tr. 31)

        [Test] public void PauseDuringCaptureHoldsTheCaptureAndResumesToCaptured()
        {
            StartRun();
            Assert.That(game.TryCapture(), Is.True);
            game.Step(rules.captureSeconds * 0.5f);
            float remaining = game.Timer.Remaining;
            float fade = game.CaptureFade;
            game.TogglePause();
            Assert.That(game.State.Current, Is.EqualTo(GameState.Paused));
            Assert.That(GameClock.Paused, Is.True);
            Assert.That(GameClock.Delta, Is.Zero);
            game.Step(10);
            Assert.That(game.Timer.Remaining, Is.EqualTo(remaining), "Pause dừng đồng hồ.");
            game.TogglePause();
            Assert.That(game.State.Current, Is.EqualTo(GameState.Captured), "Hết Pause quay về đúng trạng thái bị bắt.");
            Assert.That(GameClock.Paused, Is.False);
            Assert.That(game.CaptureFade, Is.EqualTo(fade).Within(0.0001f));
            game.Step(rules.captureSeconds * 0.5f);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
        }

        [UnityTest] public IEnumerator PauseFreezesDoorSwingAndLockerLid()
        {
            StartRun();
            var door = Child("Swing door", new Vector3(10, 0, 3)).AddComponent<OfficeDoor>();
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(leaf.GetComponent<Collider>());
            leaf.transform.SetParent(door.transform, false);
            leaf.transform.localPosition = new Vector3(0.4f, 1, 0);
            leaf.transform.localScale = new Vector3(0.8f, 2, 0.05f);
            door.visuals = new[] { leaf };
            door.startsOpen = false;
            var box = Child("Locker").AddComponent<ContainerInteractable>();
            box.kind = ContainerKind.Locker;
            box.animationSeconds = 0.3f;
            box.moving = Child("Locker hinge").transform;
            box.moving.SetParent(box.transform, false);
            yield return null; // Start của cửa chạy trước khi tương tác
            door.ResetRun();
            box.ResetRun();
            Quaternion closed = leaf.transform.rotation;

            door.Interact(player);
            box.Interact(player);
            game.TogglePause();
            yield return Seconds(0.5f);
            Assert.That(Quaternion.Angle(leaf.transform.rotation, closed), Is.LessThan(0.01f), "Cánh cửa đứng yên khi Pause.");
            Assert.That(box.OpenAmount, Is.Zero, "Nắp tủ đứng yên khi Pause.");

            game.TogglePause();
            float until = Time.realtimeSinceStartup + 3;
            while ((box.OpenAmount < 1 || Quaternion.Angle(leaf.transform.rotation, closed) < door.swingAngle - 0.5f) && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.That(box.OpenAmount, Is.EqualTo(1));
            Assert.That(Quaternion.Angle(leaf.transform.rotation, closed), Is.EqualTo(door.swingAngle).Within(0.5f));
        }

#if UNITY_EDITOR
        /// <summary>Tạo prefab dưới holder đang tắt để cấu hình (tắt HunterBrain, NavMeshAgent) trước Awake/OnEnable.</summary>
        private static GameObject SpawnPrefab(string path, Vector3 position, System.Action<GameObject> configure = null)
        {
            var holder = new GameObject("Prefab holder");
            holder.SetActive(false);
            var instance = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path), holder.transform);
            instance.transform.position = position;
            configure?.Invoke(instance);
            holder.SetActive(true);
            return instance;
        }

        private static void Despawn(GameObject instance)
        {
            if (instance != null) Object.Destroy(instance.transform.parent != null ? instance.transform.parent.gameObject : instance);
        }

        private static void SetHunterState(HunterBrain brain, HunterState state) =>
            typeof(HunterBrain).GetProperty(nameof(HunterBrain.Current)).SetValue(brain, state);

        [UnityTest] public IEnumerator PauseFreezesTayGestureAndResumesIt()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(-10, -0.5f, -10);
            ground.transform.localScale = new Vector3(6, 1, 6);
            var tay = SpawnPrefab("Assets/_ProjectECHO/Prefabs/TAY.prefab", new Vector3(-10, 0, -10));
            try
            {
                Physics.SyncTransforms();
                var body = tay.GetComponent<PlayerController>();
                var driver = tay.GetComponentInChildren<TayAnimator>();
                StartRun();
                for (float t = 0; t < 0.3f; t += Time.deltaTime)
                {
                    body.ApplyMovement(Vector3.down * Time.deltaTime);
                    yield return null;
                }
                body.Perform(TayGesture.PickLow);
                yield return Seconds(0.25f);
                string action = driver.Action;
                Assert.That(action, Is.Not.Null);

                game.TogglePause();
                yield return null;
                var info = driver.animator.GetCurrentAnimatorStateInfo(TayAnimator.FullLayer);
                yield return Seconds(0.5f);
                Assert.That(driver.animator.speed, Is.Zero);
                Assert.That(driver.Action, Is.EqualTo(action), "Cử chỉ không bị hủy khi Pause.");
                var frozen = driver.animator.GetCurrentAnimatorStateInfo(TayAnimator.FullLayer);
                Assert.That(frozen.fullPathHash, Is.EqualTo(info.fullPathHash));
                Assert.That(frozen.normalizedTime, Is.EqualTo(info.normalizedTime).Within(0.001f));

                game.TogglePause();
                yield return null;
                Assert.That(driver.animator.speed, Is.EqualTo(1));
                float until = Time.realtimeSinceStartup + 4;
                while (driver.Action != null && Time.realtimeSinceStartup < until) yield return null;
                Assert.That(driver.Action, Is.Null, "Hết Pause cử chỉ chạy tiếp tới hết.");
            }
            finally
            {
                Despawn(tay);
                Object.Destroy(ground);
            }
        }

        [UnityTest] public IEnumerator PauseWhileCapturedKeepsTayAndHunterCapturePose()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(-10, -0.5f, -10);
            ground.transform.localScale = new Vector3(8, 1, 8);
            var tay = SpawnPrefab("Assets/_ProjectECHO/Prefabs/TAY.prefab", new Vector3(-10, 0, -10));
            var beast = SpawnPrefab("Assets/_ProjectECHO/Prefabs/Hunter.prefab", new Vector3(-8, 0, -10), instance =>
            {
                instance.GetComponent<HunterBrain>().enabled = false;
                instance.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            });
            try
            {
                Physics.SyncTransforms();
                var brain = beast.GetComponent<HunterBrain>();
                var avatar = beast.GetComponentInChildren<HunterAvatar>();
                var body = tay.GetComponent<PlayerController>();
                var driver = tay.GetComponentInChildren<TayAnimator>();
                yield return null; // Start() của prefab chạy khi chưa gắn Level (TAY đứng riêng, không có camera)
                StartRun();
                Assert.That(game.TryCapture(), Is.True);
                body.Level = level; // TAY đọc trạng thái Captured của GameManager này
                SetHunterState(brain, HunterState.Capture);
                yield return Seconds(0.6f);
                Assert.That(avatar.BaseState, Is.EqualTo(HunterAvatar.Capture));
                var hips = driver.animator.GetBoneTransform(HumanBodyBones.Hips);

                game.TogglePause();
                yield return null;
                Vector3 pose = hips.position;
                Vector3 hunterPose = avatar.transform.localPosition;
                float hunterTime = avatar.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                yield return Seconds(0.5f);
                Assert.That(Vector3.Distance(hips.position, pose), Is.LessThan(0.001f), "TAY giữ tư thế bị bắt khi Pause.");
                Assert.That(avatar.BaseState, Is.EqualTo(HunterAvatar.Capture));
                Assert.That(avatar.animator.speed, Is.Zero);
                Assert.That(avatar.animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(hunterTime).Within(0.001f));
                Assert.That(avatar.transform.localPosition, Is.EqualTo(hunterPose));

                game.TogglePause();
                yield return null;
                Assert.That(game.State.Current, Is.EqualTo(GameState.Captured));
                Assert.That(avatar.animator.speed, Is.EqualTo(1));
                Assert.That(driver.animator.speed, Is.EqualTo(1));
            }
            finally
            {
                tay.GetComponent<PlayerController>().Level = null;
                Despawn(tay);
                Despawn(beast);
                Object.Destroy(ground);
            }
        }

        // ------------------------------------------------------------------ Nâng cấp trên asset thật (GDD 4.1.7)

        [TestCase(false)] [TestCase(true)]
        public void ShippedTuningUpgradesChangeTheRealSkills(bool upgraded)
        {
            var shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/_ProjectECHO/Settings/TAY_Tuning.asset");
            Assert.That(shipped, Is.Not.Null);
            player.tuning = shipped; // chỉ đọc, không sửa asset
            rules.playtestSkills = new[] { Skill.BurstSprint, Skill.Dash, Skill.HunterSensor };
            if (upgraded) Profile.upgrades.AddRange(rules.playtestSkills);
            Ground();

            StartRun(Skill.BurstSprint);
            player.ApplyMovement(Vector3.down * 0.2f);
            Assert.That(player.Grounded, Is.True);
            Invoke(player.equipment, "Activate");
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(upgraded ? 8 : 4));
            player.equipment.Tick(upgraded ? 8 : 4, false);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(upgraded ? 20 : 25));

            LeaveRun();
            StartRun(Skill.Dash);
            Assert.That(game.Equipped, Is.EqualTo(Skill.Dash));
            player.Teleport(new Vector3(0, 0, 0), Quaternion.identity);
            player.ApplyMovement(Vector3.down * 0.2f);
            Vector3 start = player.transform.position;
            Invoke(player.equipment, "Activate");
            Assert.That(player.IsDashing, Is.True);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(upgraded ? 30 : 40));
            SimulateDash();
            Assert.That(Vector3.ProjectOnPlane(player.transform.position - start, Vector3.up).magnitude, Is.EqualTo(upgraded ? 5 : 3).Within(0.15f));

            LeaveRun();
            StartRun(Skill.HunterSensor);
            Assert.That(game.Equipped, Is.EqualTo(Skill.HunterSensor));
            player.Teleport(level.playerSpawn.position, Quaternion.identity);
            agent.Warp(level.playerSpawn.position + Vector3.back * 18);
            Invoke(player.equipment, "Activate");
            Assert.That(player.equipment.SensorPosition.HasValue, Is.EqualTo(upgraded), "Hunter cách 18 m: chỉ thấy với tầm 20 m.");
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(upgraded ? 10 : 5));
            player.equipment.Tick(upgraded ? 10 : 5, false);
            Assert.That(player.equipment.SkillSeconds, Is.EqualTo(upgraded ? 20 : 30));
        }
#endif

        // ------------------------------------------------------------------ Dash và vật cản

        [TestCase(false, 0f)] [TestCase(true, 0f)] [TestCase(false, 35f)] [TestCase(true, 35f)]
        public void DashNeverPassesAThinTallWall(bool upgraded, float yaw)
        {
            if (upgraded) Profile.upgrades.Add(Skill.Dash);
            Ground();
            StartRun(Skill.Dash);
            var wall = Child("Thin wall", new Vector3(0, 1.5f, 8)).AddComponent<BoxCollider>();
            wall.size = new Vector3(12, 3, 0.05f);
            player.Teleport(new Vector3(0, 0, 6), Quaternion.Euler(0, yaw, 0));
            Physics.SyncTransforms();
            player.ApplyMovement(Vector3.down * 0.2f);
            Vector3 start = player.transform.position;
            Assert.That(player.TryDash(out string blocked), Is.False);
            Assert.That(blocked, Is.EqualTo("vật cản quá cao"));
            SimulateDash();
            Assert.That(player.transform.position.z, Is.LessThan(8));
            Assert.That(Vector3.Distance(player.transform.position, start), Is.LessThan(0.05f));
        }

        [TestCase(false)] [TestCase(true)]
        public void DashRangeDecidesWhetherAWallFourMetresAwayBlocks(bool upgraded)
        {
            if (upgraded) Profile.upgrades.Add(Skill.Dash);
            Ground();
            StartRun(Skill.Dash);
            var wall = Child("Wall at 4 m", new Vector3(0, 1.5f, 10)).AddComponent<BoxCollider>();
            wall.size = new Vector3(12, 3, 0.05f);
            player.Teleport(new Vector3(0, 0, 6), Quaternion.identity);
            Physics.SyncTransforms();
            player.ApplyMovement(Vector3.down * 0.2f);
            Assert.That(player.TryDash(out _), Is.EqualTo(!upgraded), "Lướt 3 m dừng trước tường, lướt 5 m sẽ đâm vào tường.");
            SimulateDash();
            Assert.That(player.transform.position.z, Is.LessThan(10));
            if (!upgraded) Assert.That(player.transform.position.z, Is.EqualTo(9).Within(0.15f));
        }

        [TestCase(false)] [TestCase(true)]
        public void DashStopsAtAClosedDoorAndPassesAnOpenOne(bool open)
        {
            Ground();
            StartRun(Skill.Dash);
            var door = Child("Door", new Vector3(0, 0, 7.5f)).AddComponent<OfficeDoor>();
            var panel = Child("Panel");
            panel.transform.SetParent(door.transform, false);
            var box = panel.AddComponent<BoxCollider>();
            box.center = Vector3.up;
            box.size = new Vector3(1.6f, 2, 0.15f);
            door.panel = panel;
            door.swingVisuals = false;
            door.startsOpen = open;
            door.ResetRun();
            player.Teleport(new Vector3(0, 0, 6), Quaternion.identity);
            Physics.SyncTransforms();
            player.ApplyMovement(Vector3.down * 0.2f);
            Assert.That(player.TryDash(out string blocked), Is.EqualTo(open), blocked);
            SimulateDash();
            if (open) Assert.That(player.transform.position.z, Is.EqualTo(9).Within(0.15f));
            else Assert.That(player.transform.position.z, Is.LessThan(7.5f));
        }

        // ------------------------------------------------------------------ Cửa và chỗ nấp (GDD 4.5.3, 4.5.5)

        [TestCase(0f)] [TestCase(37f)] [TestCase(90f)] [TestCase(145f)]
        public void DoorCannotCloseOnTheHunterAtAnyRotation(float yaw)
        {
            StartRun();
            var door = Child("Door", new Vector3(10, 0, 3)).AddComponent<OfficeDoor>();
            door.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var panel = Child("Panel");
            panel.transform.SetParent(door.transform, false);
            var box = panel.AddComponent<BoxCollider>();
            box.center = Vector3.up;
            box.size = new Vector3(1.6f, 2, 0.15f);
            door.panel = panel;
            door.swingVisuals = false;
            door.startsOpen = true;
            door.ResetRun();

            Assert.That(agent.Warp(door.transform.TransformPoint(new Vector3(0.5f, 0, 0.3f))), Is.True);
            Assert.That(door.IsOccupied(level), Is.True);
            door.Interact(player);
            Assert.That(door.IsOpen, Is.True, "Không đóng cửa kẹp Hunter.");
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(game.Status, Does.Contain("vật cản"));

            Assert.That(agent.Warp(door.transform.TransformPoint(new Vector3(0, 0, 2.5f))), Is.True);
            Assert.That(door.IsOccupied(level), Is.False);
            door.Interact(player);
            Assert.That(door.IsOpen, Is.False, "Hunter đã ra khỏi lối cửa thì đóng được.");
        }

        [Test] public void LeavingAHideSpotWhoseExitTheHunterOccupiesExposesTay()
        {
            StartRun();
            hunter.transform.rotation = Quaternion.Euler(0, 180, 0); // không thấy TAY vào tủ
            var spot = MakeHide(true);
            EnterHide(spot);
            Assert.That(player.IsHiding, Is.True);
            Assert.That(game.CanBeCaptured, Is.False, "Trong tủ kín, không bị nhìn thấy: an toàn.");
            Assert.That(agent.Warp(spot.outside.position), Is.True);
            typeof(PlayerController).GetField("exitingHide", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, true);
            typeof(PlayerController).GetField("hideRemaining", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, 0.01f);
            Invoke(player, "TickHide", 0.02f);
            Assert.That(player.IsHiding, Is.False);
            Assert.That(player.IsSafelyHidden, Is.False);
            Assert.That(Vector3.Distance(player.transform.position, spot.outside.position), Is.LessThan(0.01f));
            Assert.That(game.CanBeCaptured, Is.True, "Ra chỗ nấp ngay cạnh Hunter thì bị bắt được.");
            Assert.That(game.TryCapture(), Is.True);
        }

        // ------------------------------------------------------------------ Tiến trình sao

        [Test] public void LowerStarReplayKeepsBestStarsAndArcProgress()
        {
            // Tính sao Arc 1 nên Level giả phải là Office; Office (Level 3 Arc 1) đã có Bứt Tốc nên luôn phải chọn kỹ năng.
            rules.levelId = Campaign.OfficeId;
            StartRun(Skill.BurstSprint);
            WinRun();
            Assert.That(game.BestStars, Is.EqualTo(3));
            int arcStars = Campaign.Stars(Campaign.Arcs[0], game.StarsOf);
            Assert.That(arcStars, Is.EqualTo(3));

            StartRun(Skill.BurstSprint);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(game.TryCapture(), Is.True);
                game.Step(rules.captureSeconds);
            }
            WinRun();
            Assert.That(game.LastResult.Stars, Is.EqualTo(1));
            Assert.That(game.BestStars, Is.EqualTo(3));
            Assert.That(Campaign.Stars(Campaign.Arcs[0], game.StarsOf), Is.EqualTo(arcStars));
            Assert.That(OnDisk.completed.Find(r => r.id == rules.levelId).bestStars, Is.EqualTo(3));
            Assert.That(Campaign.Lock(1, game.StarsOf), Does.Contain("đang có 3"));
        }

        // ------------------------------------------------------------------ Cổng có collider thật

        [Test] public void ExitGateBarrierColliderBlocksUntilOpenThenTheWalkThroughExtracts()
        {
            var exit = level.exit;
            var barrier = Child("Gate barrier");
            barrier.transform.SetParent(exit.transform, false);
            barrier.transform.localPosition = Vector3.up;
            barrier.AddComponent<BoxCollider>().size = new Vector3(4, 2, 0.2f);
            exit.barrier = barrier;
            exit.passage = Child("Passage", exit.transform.position + Vector3.forward).transform;
            Ground();
            StartRun();
            Assert.That(exit.State, Is.EqualTo(ExitGateState.Locked));

            void WalkThroughGate()
            {
                player.Teleport(exit.transform.position + Vector3.back * 1.5f, Quaternion.identity);
                Physics.SyncTransforms();
                for (int i = 0; i < 25; i++) player.ApplyMovement(new Vector3(0, -0.02f, 0.1f));
                Physics.SyncTransforms();
            }

            WalkThroughGate();
            Assert.That(player.transform.position.z, Is.LessThan(exit.transform.position.z), "Cổng khóa: tấm chắn chặn TAY.");
            game.Step(0.02f);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));

            player.Teleport(level.relay.transform.position, Quaternion.identity);
            OpenGate();
            Assert.That(barrier.activeSelf, Is.False);
            WalkThroughGate();
            Assert.That(level.IsAtExit, Is.True, $"TAY đi qua cổng mở tới lối thoát (z={player.transform.position.z:0.00}).");
            game.Step(0.02f);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Complete));
        }

        // ------------------------------------------------------------------ Vòng đời tài nguyên tạo lúc chạy

        [Test] public void OfficeSoundsHaveHeadroomAndSeamlessLoopsWithoutConsumingGameplayRandom()
        {
            var before = Random.state;
            var feedback = root.AddComponent<AudioFeedback>();
            feedback.enabled = false;
            Assert.That(Random.state, Is.EqualTo(before));
            foreach (var clip in new[] { feedback.lobbyTheme, feedback.cityAmbience, feedback.staticNoise,
                         feedback.hunterMechanical, feedback.collect, feedback.relayDone, feedback.success, feedback.timeout })
            {
                var data = new float[clip.samples];
                Assert.That(clip.GetData(data, 0), Is.True, clip.name);
                float peak = 0;
                foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
                Assert.That(peak, Is.InRange(0.08f, 0.96f), clip.name);
                if (clip == feedback.staticNoise || clip == feedback.cityAmbience) continue;
                Assert.That(Mathf.Abs(data[0] - data[^1]), Is.LessThan(0.02f), clip.name);
            }
        }

        [UnityTest] public IEnumerator SynthesizedClipsAreDestroyedWithTheirAudioFeedback()
        {
            int before = Resources.FindObjectsOfTypeAll<AudioClip>().Length;
            for (int cycle = 0; cycle < 3; cycle++)
            {
                var feedback = root.AddComponent<AudioFeedback>();
                feedback.enabled = false; // Awake đã tạo clip; không cần Start (gắn nguồn âm vào Hunter)
                Assert.That(feedback.SynthesizedClipCount, Is.GreaterThan(0));
                var clips = new System.Collections.Generic.List<AudioClip>((System.Collections.Generic.List<AudioClip>)typeof(AudioFeedback)
                    .GetField("synthesized", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(feedback));
                Object.Destroy(feedback);
                yield return null;
                yield return null;
                foreach (var clip in clips) Assert.That(clip == null, Is.True, "Clip tổng hợp phải bị hủy cùng AudioFeedback.");
            }
            Assert.That(Resources.FindObjectsOfTypeAll<AudioClip>().Length, Is.LessThanOrEqualTo(before), "Không rò AudioClip qua các lần tạo/hủy.");
        }
    }
}
