using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProjectEcho.Tests
{
    /// <summary>Đi qua menu thật của scene Office bằng các nút uGUI: Sảnh → Arc → Cửa hàng → Túi đồ → Cài đặt → dịch vụ → vào chơi → tạm dừng → sảnh.</summary>
    public sealed partial class MenuFlowPlayTests
    {
        private const string Scene = "Office_Level01";
        private string saveDirectory;
        private GameManager game;

        [UnitySetUp] public IEnumerator SetUp()
        {
            // Chuỗi logo khởi động chỉ bật trong test riêng của nó; các test khác vào thẳng màn tải dựng menu.
            GameplayHud.SplashOverride = false;
            yield return SceneManager.LoadSceneAsync(Scene, LoadSceneMode.Single);
            yield return null;
            game = Object.FindFirstObjectByType<GameManager>();
            Assert.That(game, Is.Not.Null);
            // Hồ sơ tạm để không đụng hồ sơ thật của máy.
            saveDirectory = Path.Combine(Application.temporaryCachePath, "echo-menu-" + Guid.NewGuid());
            game.LoadProfile(new SaveSystem(saveDirectory));
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameplayHud.SplashOverride = null;
            var empty = SceneManager.CreateScene("Menu flow cleanup " + Guid.NewGuid());
            SceneManager.SetActiveScene(empty);
            var office = SceneManager.GetSceneByName(Scene);
            if (office.isLoaded) yield return SceneManager.UnloadSceneAsync(office);
            if (Directory.Exists(saveDirectory)) Directory.Delete(saveDirectory, true);
        }

        private static Button Find(string name)
        {
            foreach (var button in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (button.name == name && button.isActiveAndEnabled) return button;
            return null;
        }

        private static IEnumerator Click(string name)
        {
            var button = Find(name);
            Assert.That(button, Is.Not.Null, $"Không thấy nút \"{name}\".");
            Assert.That(button.interactable, Is.True, $"Nút \"{name}\" đang khóa.");
            button.onClick.Invoke();
            yield return null;
            yield return null;
        }

        private static bool Has(string name) => Find(name) != null;

#if UNITY_EDITOR
        [UnityTest] public IEnumerator OfficeCharactersStandOnFloor()
        {
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            var level = game.level;
            level.hunter.enabled = false;
            level.hunter.GetComponentInChildren<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            yield return new WaitForSeconds(0.6f);
            foreach (var actor in new[] { level.player.transform, level.hunter.transform })
            {
                Assert.That(Physics.Raycast(actor.position + Vector3.up * 0.3f, Vector3.down,
                    out var hit, 0.6f, level.worldMask, QueryTriggerInteraction.Ignore), Is.True);
                var bounds = CharacterAnimationPlayTests.LocalMeshBounds(actor.gameObject);
                Assert.That(actor.position.y + bounds.min.y, Is.EqualTo(hit.point.y).Within(0.006f), actor.name);
            }
        }
#endif

        private static void AssertInFrame(Camera camera, Vector3 point)
        {
            var screen = camera.WorldToViewportPoint(point);
            Assert.That(screen.z, Is.GreaterThan(camera.nearClipPlane));
            Assert.That(screen.x, Is.InRange(0f, 1f));
            Assert.That(screen.y, Is.InRange(0f, 1f));
        }

        private void AssertCaptureFeetOnFloor(Transform stage)
        {
            var camera = game.level.GetComponent<CaptureSequence>().output;
            var left = Vector3.up * float.MaxValue;
            var right = left;
            var mesh = new Mesh();
            try
            {
                foreach (var skin in stage.Find("Hunter(Clone)").GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(mesh, true);
                    var toStage = stage.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                    foreach (var vertex in mesh.vertices)
                    {
                        Vector3 p = toStage.MultiplyPoint3x4(vertex);
                        if (p.x < 0 && p.y < left.y) left = p;
                        if (p.x >= 0 && p.y < right.y) right = p;
                    }
                }
            }
            finally { Object.Destroy(mesh); }

            foreach (var foot in new[] { left, right })
            {
                Vector3 sole = stage.TransformPoint(foot);
                AssertInFrame(camera, sole);
                Assert.That(Physics.Raycast(sole + Vector3.up * 0.2f, Vector3.down, out var hit,
                    0.4f, game.level.worldMask, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(sole.y - hit.point.y, Is.InRange(-0.012f, 0.003f),
                    $"Hunter at {game.CaptureProgress:P0}: sole {sole:F4}, floor {hit.point.y:F4}");
            }
        }

        [UnityTest] public IEnumerator OfficeCaptureUsesBothRigsLowCameraAndRestoresPlay()
        {
            var level = game.level;
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            level.hunter.enabled = false;
            var sequence = level.GetComponent<CaptureSequence>();
            var camera = sequence.output;
            var player = level.player;
            Assert.That(level.playerSpawn.position.x, Is.EqualTo(-20.5f).Within(0.1f));
            Assert.That(level.playerSpawn.forward.x, Is.GreaterThan(0.99f));
            for (int i = 0; i < 8; i++) yield return null;
            var viewport = camera.WorldToViewportPoint(level.cameraView.Pivot);
            Assert.That(Vector3.Distance(camera.transform.position, level.cameraView.Pivot), Is.EqualTo(1.75f).Within(0.03f));
#if UNITY_EDITOR
            var bounds = CharacterAnimationPlayTests.LocalMeshBounds(player.gameObject);
            AssertInFrame(camera, player.transform.TransformPoint(bounds.center + Vector3.up * bounds.extents.y));
            AssertInFrame(camera, player.transform.TransformPoint(bounds.center - Vector3.up * bounds.extents.y));
#endif
            Assert.That(viewport.x, Is.EqualTo(0.5f).Within(0.02f));
            Assert.That(viewport.y, Is.EqualTo(0.5f).Within(0.03f));
            Assert.That(Resources.Load<Texture2D>("UI/Art/item_decoy"), Is.Not.Null);
            var origin = level.playerSpawn.position + Vector3.right * 2;
            level.hunter.GetComponent<NavMeshAgent>().Warp(origin);
            game.Step(level.rules.spawnProtection);
            Assert.That(game.TryCapture(), Is.True);
            yield return null;
            Assert.That(sequence.Showing, Is.True);
            Assert.That(camera.transform.position.y, Is.LessThan(0.6f));
            Assert.That(camera.transform.forward.y, Is.GreaterThan(0.1f));
            var stage = level.transform.Find("Capture");
            Assert.That(stage.childCount, Is.EqualTo(2));
            var cameraOffset = stage.InverseTransformPoint(camera.transform.position);
            Assert.That(new Vector2(cameraOffset.x, cameraOffset.z - 0.55f).magnitude, Is.EqualTo(3.05f).Within(0.02f));
            AssertCaptureFeetOnFloor(stage);
            var hunterLight = camera.transform.Find("Capture Hunter light").GetComponent<Light>();
            Assert.That(hunterLight.enabled, Is.True);
            Assert.That(hunterLight.intensity, Is.LessThan(camera.transform.Find(CharacterLight.Name).GetComponent<Light>().intensity));
            foreach (var part in stage.Find("Hunter(Clone)").GetComponentsInChildren<Renderer>())
            {
                Assert.That(part.renderingLayerMask & CharacterLight.Layer, Is.Zero);
                Assert.That(part.renderingLayerMask & CharacterLight.CaptureHunterLayer, Is.Not.Zero);
            }
            foreach (Transform rig in stage)
                Assert.That(rig.GetComponent<Animator>().isActiveAndEnabled, Is.True, rig.name);
            var hip = stage.Find("Tay(Clone)/Main character/mixamorig:Hips");
            float start = hip.position.y;
            game.Step(1.25f);
            yield return null;
            Assert.That(hip.position.y, Is.GreaterThan(start + 0.7f));
            var head = Array.Find(hip.GetComponentsInChildren<Transform>(), t => t.name == "mixamorig:Head");
            Assert.That(head, Is.Not.Null);
            AssertInFrame(camera, head.position);
            AssertCaptureFeetOnFloor(stage);
            game.TogglePause();
            var held = hip.position;
            yield return null;
            Assert.That(hip.position, Is.EqualTo(held));
            AssertCaptureFeetOnFloor(stage);
            game.TogglePause();
            game.Step(1.4f);
            yield return null;
            AssertCaptureFeetOnFloor(stage);
            game.Step(level.rules.captureSeconds);
            yield return null;
            Assert.That(sequence.Showing, Is.False);
            Assert.That(hunterLight.enabled, Is.False);
            Assert.That(player.GetComponentInChildren<TayAnimator>(), Is.Not.Null);
            Assert.That(level.hunter.GetComponentInChildren<HunterAvatar>(), Is.Not.Null);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            Assert.That(camera.transform.position.x, Is.LessThan(player.transform.position.x));
        }

        [UnityTest] public IEnumerator ArmoredCaptureRepositionsBothRigsBesideWall()
        {
            var level = game.level;
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            level.hunter.enabled = false;
            var origin = level.playerSpawn.position + Vector3.right * 3;
            level.hunter.GetComponent<NavMeshAgent>().Warp(origin);
            level.player.Teleport(origin + Vector3.left * 0.55f, Quaternion.identity);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = origin + Vector3.left * 1.2f + Vector3.up * 1.5f;
            wall.transform.localScale = new Vector3(0.2f, 3, 6);
            Physics.SyncTransforms();
            game.Inventory.Add(SupportItem.Armor);
            game.Step(level.rules.spawnProtection);
            Assert.That(game.TryCapture(), Is.True);
            yield return null;
            Assert.That(game.LastCaptureArmored, Is.True);
            Assert.That(level.GetComponent<CaptureSequence>().Showing, Is.True);
            var stage = level.transform.Find("Capture");
            foreach (float z in new[] { 0f, 1.2f })
                Assert.That(stage.TransformPoint(0, 1, z).x, Is.GreaterThan(wall.GetComponent<Collider>().bounds.max.x + 0.25f));
            game.Step(1.25f);
            yield return null;
            AssertCaptureFeetOnFloor(stage);
            Object.Destroy(wall);
        }

        [UnityTest] public IEnumerator ClimbGuardsCoverPrinterAndServerCabinetWithoutBlockingSight()
        {
            yield return null;
            var guards = Array.FindAll(Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None),
                box => box.name.StartsWith("Desk clearance ", StringComparison.Ordinal));
            Assert.That(guards.Length, Is.GreaterThan(27));
            foreach (var guard in guards)
                Assert.That(guard.gameObject.layer, Is.EqualTo(2), guard.name);
            foreach (var point in new[] { new Vector3(-8.75f, 1.3f, -11.43f), new Vector3(7.21f, 1.85f, -25.25f),
                         new Vector3(7.21f, 2.35f, -27.06f) })
                Assert.That(Array.Exists(guards, g => g.enabled && !g.isTrigger && g.bounds.Contains(point)), Is.True, point.ToString());
            Assert.That(Physics.GetIgnoreLayerCollision(game.level.player.gameObject.layer, 2), Is.False);
        }

        [UnityTest, Timeout(120000)] public IEnumerator LevelOneHunterReachesDecoyBeyondThirtySeconds()
        {
            var level = game.level;
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            game.captureSuppressed = true;
            level.player.enabled = false;
            level.player.GetComponent<CharacterController>().enabled = false;
            level.player.transform.position = Vector3.up * 40;
            float previous = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 30;
                yield return null;
                Assert.That(NavMesh.SamplePosition(new Vector3(-14, 0, -38), out var hit, 2, NavMesh.AllAreas), Is.True);
                SupportDevice.Spawn(level, level.player.tuning, SupportItem.Decoy, hit.position + Vector3.up * 0.3f, Vector3.zero);
                yield return new WaitForSeconds(32);
                Assert.That(level.hunter.LuredBy, Is.Not.Null);
                float timeout = Time.time + 30;
                while (level.hunter.LuredBy != null && Time.time < timeout) yield return null;
                Assert.That(level.hunter.LuredBy, Is.Null);
                Assert.That(Vector3.Distance(level.hunter.transform.position, hit.position), Is.LessThan(1.5f));
            }
            finally { Time.captureDeltaTime = previous; }
        }

        [UnityTest] public IEnumerator OfficeClimbRoutesAreBlockedAboveFurnitureButNotInAisles()
        {
            yield return null;
            foreach (var point in new[]
            {
                new Vector3(-16.5f, 1.24f, -33), new Vector3(-15.25f, 0.84f, -31.5f),
                new Vector3(-11.75f, 0.82f, -31.5f), new Vector3(0.25f, 1.1f, -47),
                new Vector3(21, 1.88f, -29), new Vector3(-7.5f, 2.24f, -23.5f),
                new Vector3(6.75f, 2.24f, -21.75f), new Vector3(7, 2.37f, -13.5f)
            })
                Assert.That(StandingSpaceBlocked(point), Is.True, point.ToString());

            foreach (var point in new[] { new Vector3(7.9f, 0.02f, -42.2f), new Vector3(10.1f, 0.02f, -42),
                         new Vector3(-17.1f, 0.02f, -46) })
                Assert.That(StandingSpaceBlocked(point), Is.False, point.ToString());
        }

        private static bool StandingSpaceBlocked(Vector3 feet) =>
            Physics.CheckCapsule(feet + Vector3.up * 0.35f, feet + Vector3.up * 1.47f, 0.31f,
                1 << LayerMask.NameToLayer("Ignore Raycast"), QueryTriggerInteraction.Ignore);

        [UnityTest] public IEnumerator OfficeDeskBlocksJumpAndDecoyStaysAtLandingPoint()
        {
            var level = game.level;
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            level.hunter.enabled = false;
            var player = level.player;
            var origin = player.transform.position;
            SupportDevice.Spawn(level, player.tuning, SupportItem.Decoy, origin + Vector3.up + Vector3.right * 2, Vector3.zero);
            var device = Object.FindFirstObjectByType<SupportDevice>();
            Assert.That((device.transform.GetChild(0).GetComponent<Renderer>().bounds.center - device.transform.position).magnitude, Is.LessThan(0.02f));
            yield return new WaitForSeconds(1.1f);
            var decoy = device.GetComponentInChildren<DeviceAnimation>().transform.Find("DecoyActive(Clone)");
            Assert.That(decoy.GetComponent<Animator>().isActiveAndEnabled, Is.True);
            var baseDisc = decoy.Find("Hologram");
            Assert.That((baseDisc.GetComponent<Renderer>().bounds.center - device.transform.position).magnitude, Is.LessThan(0.05f));
            level.hunter.GetComponent<NavMeshAgent>().Warp(origin + Vector3.right * 2.5f);
            game.Step(level.rules.spawnProtection);
            Assert.That(game.TryCapture(), Is.True);
            yield return null;
            Assert.That(Array.Exists(device.GetComponentsInChildren<Renderer>(), mesh => mesh.forceRenderingOff), Is.True);
            game.Step(level.rules.captureSeconds);
            yield return null;
            Assert.That(Array.Exists(device.GetComponentsInChildren<Renderer>(), mesh => mesh.forceRenderingOff), Is.False);
            player.Teleport(new Vector3(-4.82f, 0.05f, -12.15f), Quaternion.identity);
            float velocity = Mathf.Sqrt(2 * player.tuning.gravity * player.tuning.jumpHeight);
            float peak = 0;
            for (int i = 0; i < 65; i++)
            {
                velocity -= player.tuning.gravity / 60;
                player.ApplyMovement(new Vector3(0, velocity, -3) / 60);
                peak = Mathf.Max(peak, player.transform.position.y);
            }
            Assert.That(peak, Is.GreaterThan(1));
            Assert.That(player.transform.position.z, Is.GreaterThan(-12.94f));
            Assert.That(player.transform.position.y, Is.LessThan(0.15f));
        }

        [UnityTest] public IEnumerator TayCannotCrossSwingingOrOpenDoorLeavesButCanUseTheGap()
        {
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            game.level.hunter.enabled = false;
            yield return null;
            var player = game.level.player;
            var motor = player.GetComponent<CharacterController>();
            var doors = Object.FindObjectsByType<OfficeDoor>(FindObjectsSortMode.None);
            var door = Array.Find(doors, d => d.name == "Server Room South Door");
            door.startsOpen = false;
            door.ResetRun();
            Physics.SyncTransforms();
            var leaves = Array.ConvertAll(door.visuals, v => v.GetComponentInChildren<Renderer>());
            var closed = Array.ConvertAll(leaves, r => r.transform.rotation);
            void CheckLeaves()
            {
                for (int i = 0; i < leaves.Length; i++)
                {
                    var leaf = leaves[i];
                    Vector3 normal = leaf.transform.rotation * Quaternion.Inverse(closed[i]) * Vector3.back;
                    Vector3 center = leaf.bounds.center;
                    center.y = door.transform.position.y + 0.04f;
                    player.Teleport(center - normal * 0.6f, Quaternion.LookRotation(normal));
                    Physics.SyncTransforms();
                    var flags = motor.Move(normal * 1.2f);
                    Assert.That(flags.HasFlag(CollisionFlags.Sides), Is.True, leaf.name);
                    Assert.That(Vector3.Dot(player.transform.position - center, normal), Is.LessThan(-0.2f), leaf.name);
                }
            }

            door.swingSeconds = 1;
            door.Interact(player);
            yield return new WaitForSeconds(0.45f);
            Assert.That(Quaternion.Angle(closed[0], leaves[0].transform.rotation), Is.InRange(20f, 85f));
            CheckLeaves();
            var approach = door.transform.position + new Vector3(0, 0.04f, 1);
            player.Teleport(approach, Quaternion.identity);
            yield return new WaitForSeconds(0.65f);
            Assert.That(Quaternion.Angle(closed[0], leaves[0].transform.rotation), Is.EqualTo(door.swingAngle).Within(0.1f));
            CheckLeaves();
            player.Teleport(approach, Quaternion.LookRotation(Vector3.back));
            Physics.SyncTransforms();
            motor.Move(Vector3.back * 2);
            Assert.That(player.transform.position.z, Is.LessThan(door.transform.position.z - 0.8f));

            // Khi TAY đứng trong cung quét, cửa phải dừng rồi tiếp tục mở khi TAY lùi ra.
            door.ResetRun();
            door.swingSeconds = 0.1f;
            player.Teleport(door.transform.position + new Vector3(0, 0.04f, -0.6f), Quaternion.identity);
            Physics.SyncTransforms();
            door.Interact(player);
            yield return new WaitForSeconds(0.2f);
            Assert.That(Quaternion.Angle(closed[0], leaves[0].transform.rotation), Is.LessThan(45f));
            player.Teleport(approach, Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            Assert.That(Quaternion.Angle(closed[0], leaves[0].transform.rotation), Is.EqualTo(door.swingAngle).Within(0.1f));
        }

        [UnityTest] public IEnumerator EmpFitsOpenOfficeDoorwaysAndKeepsTheDoorOpen()
        {
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            var level = game.level;
            level.hunter.enabled = false;
            yield return null;
            var player = level.player;
            var doors = Object.FindObjectsByType<OfficeDoor>(FindObjectsSortMode.None);
            var open = Array.FindAll(doors, d => d.startsOpen);
            Assert.That(open.Length, Is.EqualTo(11));
            foreach (var door in open)
            {
                var box = door.panel.GetComponent<BoxCollider>();
                bool alongZ = box.size.x > box.size.z;
                var heading = alongZ ? Vector3.forward : Vector3.right;
                float distance = 0.4f + (alongZ ? DeviceEffects.EmpHalfSize.z : DeviceEffects.EmpHalfSize.x);
                player.Teleport(door.transform.position - heading * distance + Vector3.up * 0.04f, Quaternion.LookRotation(heading));
                Physics.SyncTransforms();
                Assert.That(player.equipment.TryPlaceEmp(heading, out var placed), Is.True, door.name);
                Assert.That(Vector3.Distance(placed, door.transform.position), Is.LessThan(0.12f), door.name);
            }

            var server = Array.Find(open, door => door.name == "Server Room South Door");
            var center = server.transform.position;
            player.Teleport(center + new Vector3(0, 0.04f, -1), Quaternion.identity);
            Physics.SyncTransforms();
            game.Inventory.Add(SupportItem.Emp);
            int count = game.Inventory.Count(SupportItem.Emp);
            player.equipment.UseItem();
            Assert.That(game.Inventory.Count(SupportItem.Emp), Is.EqualTo(count - 1));
            var trap = Object.FindFirstObjectByType<SupportDevice>();
            Assert.That(Vector3.Distance(trap.transform.position, center), Is.LessThan(0.12f));
            server.Interact(player);
            Assert.That(server.IsOpen, Is.True);
            Object.Destroy(trap.gameObject);
            yield return null;
            server.Interact(player);
            Assert.That(server.IsOpen, Is.False);
            Physics.SyncTransforms();
            Assert.That(player.equipment.TryPlaceEmp(Vector3.forward, out _), Is.False);
        }

        [UnityTest] public IEnumerator OfficeDeviceEffectsAppearAndExpire()
        {
            var level = game.level;
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            level.hunter.enabled = false;
            var tuning = level.player.tuning;
            Assert.That(level.player.equipment.TryPlaceEmp(level.playerSpawn.forward, out var entry), Is.True,
                "The shallow entry arrow must allow placement");
            Assert.That(Mathf.Abs(entry.y - DeviceEffects.EmpGroundOffset), Is.LessThan(0.02f));
            var origin = level.player.transform.position + Vector3.right * 2;
            SupportDevice.Spawn(level, tuning, SupportItem.Emp, level.hunter.transform.position + Vector3.up * 0.08f, Vector3.zero);
            SupportDevice.Spawn(level, tuning, SupportItem.Stun, origin + Vector3.up, Vector3.zero);
            SupportDevice.Spawn(level, tuning, SupportItem.Smoke, origin + Vector3.up, Vector3.zero);
            var devices = Object.FindObjectsByType<SupportDevice>(FindObjectsSortMode.None);
            Assert.That(devices.Length, Is.EqualTo(3));
            var trap = Array.Find(devices, device => device.Item == SupportItem.Emp);
            var placed = trap.transform.Find("Device/Bay").GetComponent<MeshFilter>();
            var mesh = placed.sharedMesh;
            var bounds = placed.GetComponent<Renderer>().bounds;
            Assert.That(trap.GetComponentsInChildren<Renderer>().Length, Is.EqualTo(1));
            var half = DeviceEffects.EmpHalfSize;
            Assert.That(Mathf.Max(bounds.size.x, bounds.size.z), Is.EqualTo(1.2f).Within(0.01f));
            Assert.That(Vector3.Distance(half, bounds.extents), Is.LessThan(0.01f));
            foreach (var device in devices)
            {
                var visual = device.transform.Find("Device");
                Assert.That(visual.Find("Pad"), Is.Null);
                if (device.Item != SupportItem.Emp)
                {
                    Assert.That(visual.Find("Body"), Is.Not.Null);
                    Assert.That(visual.Find("Accent cell"), Is.Not.Null);
                }
                Assert.That(visual.GetComponentsInChildren<Collider>(), Is.Empty);
            }
            yield return new WaitForSeconds(1.25f);
            var effects = Object.FindObjectsByType<DeviceAnimation>(FindObjectsSortMode.None);
            Assert.That(effects.Length, Is.EqualTo(3));
            var active = Array.Find(effects, effect => effect.name == "Emp effect").transform.GetChild(0).Find("Bay");
            Assert.That(active.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            var triggered = active.GetComponent<Renderer>().bounds;
            var field = active.parent.Find("EMP_Field").GetComponent<Renderer>().bounds;
            Assert.That(tuning.empRadius, Is.EqualTo(2f));
            Assert.That(field.extents.x, Is.EqualTo(tuning.empRadius).Within(0.02f));
            Assert.That(field.extents.z, Is.EqualTo(tuning.empRadius).Within(0.02f));
            Assert.That(Vector3.Distance(bounds.center, triggered.center), Is.LessThan(0.001f));
            Assert.That(Vector3.Distance(bounds.size, triggered.size), Is.LessThan(0.001f));
            foreach (var effect in effects)
                Assert.That(effect.transform.GetChild(0).GetComponent<Animator>().isActiveAndEnabled, Is.True, effect.name);
            Assert.That(SupportDevice.SmokeBlocks(origin, origin + Vector3.up), Is.True);
            yield return new WaitForSeconds(tuning.smokeSeconds + 0.3f);
            Assert.That(Object.FindObjectsByType<DeviceAnimation>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(SupportDevice.SmokeBlocks(origin, origin + Vector3.up), Is.False);
        }

        [UnityTest] public IEnumerator OfficeMissionClipsHaveNonSilentSamples()
        {
            var audio = game.GetComponent<AudioFeedback>();
            Assert.That(audio, Is.Not.Null);
            void Check(AudioClip clip, string cue)
            {
                Assert.That(clip, Is.Not.Null, cue);
                Assert.That(clip.samples, Is.Positive, cue);
                var samples = new float[clip.samples * clip.channels];
                Assert.That(clip.GetData(samples, 0), Is.True, cue);
                float peak = 0;
                foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                Assert.That(peak, Is.InRange(0.001f, 1.001f), cue);
            }

            Check(audio.collect, nameof(audio.collect));
            Check(audio.capture, nameof(audio.capture));
            Check(audio.relayBeep, nameof(audio.relayBeep));
            Check(audio.relayDone, nameof(audio.relayDone));
            Check(audio.success, nameof(audio.success));
            yield break;
        }

        [UnityTest] public IEnumerator LobbyMusicAndCityEffectsRespectSeparateMixControls()
        {
            var audio = game.GetComponent<AudioFeedback>();
            AudioSource Voice(AudioClip clip) => Array.Find(audio.GetComponents<AudioSource>(), source => source.clip == clip);
            var music = Voice(audio.lobbyTheme);
            var city = Voice(audio.cityAmbience);
            Assert.That(music, Is.Not.Null);
            Assert.That(city, Is.Not.Null);
            Assert.That(city, Is.Not.SameAs(music));
            // Thay giá trị trong bộ nhớ để bài thử không ghi PlayerPrefs của người dùng.
            var field = typeof(GameSettings).GetField("current", BindingFlags.Static | BindingFlags.NonPublic);
            var saved = GameSettings.Current;
            try
            {
                var mix = saved;
                mix.music = 1;
                mix.effects = 0;
                field.SetValue(null, mix);
                yield return null;
                Assert.That(music.volume, Is.Positive);
                Assert.That(city.volume, Is.Zero);

                mix.music = 0;
                mix.effects = 1;
                field.SetValue(null, mix);
                yield return null;
                Assert.That(music.volume, Is.Zero);
                Assert.That(city.volume, Is.Positive);
            }
            finally { field.SetValue(null, saved); }
        }

        private static bool HasNode(string name)
        {
            foreach (var rect in Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None))
                if (rect.name == name && rect.gameObject.activeInHierarchy) return true;
            return false;
        }

#if UNITY_EDITOR
        [UnityTest] public IEnumerator TayFitsBehindTheOfficeSofaThroughTheProneCycle()
        {
            var level = game.level;
            var player = level.player;
            var spot = Array.Find(level.interactions, item => item is HideSpot { prone: true }) as HideSpot;
            Assert.That(spot, Is.Not.Null);
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            level.hunter.enabled = false;
            player.Teleport(spot.outside.position, spot.inside.rotation);
            yield return new WaitForSeconds(0.3f);
            player.RequestHide(spot);
            Assert.That(player.IsHiding, Is.True);
            yield return new WaitForSeconds(spot.entryDelay + 0.05f);
            Assert.That(player.IsLyingHidden, Is.True);
            // Đo mesh của prefab thật khi hạ người và suốt một chu kỳ nằm sau sofa.
            for (int i = 0; i <= 28; i++)
            {
                var bounds = CharacterAnimationPlayTests.LocalMeshBounds(player.gameObject);
                Assert.That(bounds.min.y, Is.GreaterThan(-0.03f), $"Xuyên sàn ở mẫu {i}: {bounds}");
                Assert.That(Mathf.Max(-bounds.min.x, bounds.max.x), Is.LessThan(0.44f), $"Khe sofa ở mẫu {i}: {bounds}");
                if (i >= 8)
                {
                    Assert.That(bounds.max.y, Is.LessThan(player.tuning.proneHeight), $"Mẫu {i}: {bounds}");
                    Assert.That(Mathf.Max(-bounds.min.z, bounds.max.z), Is.LessThan(0.9f), $"Mẫu {i}: {bounds}");
                }
                yield return new WaitForSeconds(0.1f);
            }

            var neck = player.GetComponentInChildren<TayAnimator>().animator.GetBoneTransform(HumanBodyBones.Neck);
            game.TogglePause();
            yield return null;
            var paused = neck.rotation;
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(Quaternion.Angle(paused, neck.rotation), Is.LessThan(1f));
            game.TogglePause();
        }
#endif

        [UnityTest] public IEnumerator ArmorBannerSeparatesKeptPacketsFromCancelledTransmission()
        {
            var level = game.level;
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            level.hunter.enabled = false;
            game.Step(level.rules.spawnProtection);
            foreach (var item in level.interactions)
                if (item is DataPickup data) game.Collect(data.dataId);
            level.player.Teleport(level.relay.transform.position, level.relay.transform.rotation);
            game.BeginRelay();
            game.Step(level.rules.relaySeconds / 2);
            Assert.That(game.Mission.RelayProgress, Is.EqualTo(0.5f).Within(0.001f));
            game.Inventory.Add(SupportItem.Armor);
            Assert.That(game.TryCapture(), Is.True);
            yield return null;
            yield return null;
            var labels = GameObject.Find("Captured").GetComponentsInChildren<Text>();
            Assert.That(Array.Exists(labels, t => t.text == "GIÁP ĐÃ KÍCH HOẠT"), Is.True);
            Assert.That(Array.Exists(labels, t => t.text == "Giữ nguyên dữ liệu · Truyền bị hủy"), Is.True);
            Assert.That(game.Mission.ValidData, Is.EqualTo(level.rules.requiredData));
            Assert.That(game.Captures, Is.Zero);
            game.Step(level.rules.captureSeconds);
            Assert.That(level.IsInRelayRange, Is.False);
            level.player.Teleport(level.relay.transform.position, level.relay.transform.rotation);
            game.Step(1);
            Assert.That(game.Mission.RelayProgress, Is.Zero);
            Assert.That(level.relay.Available, Is.True);
            level.relay.Interact(level.player);
            game.Step(1);
            Assert.That(game.Mission.RelayProgress, Is.EqualTo(1 / level.rules.relaySeconds).Within(0.001f));
        }

        [UnityTest] public IEnumerator ServerRelayAcceptsFAndRequiresCrossingTheLobbyGate()
        {
            var level = game.level;
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            level.hunter.enabled = false;
            var player = level.player;
            var panel = level.relay.transform;
            var aisle = panel.position + Vector3.up * 1.4f - panel.forward * 3.1f;
            Assert.That(Physics.Linecast(aisle, aisle + panel.forward * 2.4f, level.worldMask, QueryTriggerInteraction.Ignore),
                Is.False, "Dãy rack không được che màn hình Relay.");
            Assert.That(level.IsInRelayRange, Is.False, "Điểm hồi sinh phải nằm ngoài vùng truyền.");
            Assert.That(level.rules.requiredData, Is.EqualTo(6));
            Assert.That(level.rules.relaySeconds, Is.EqualTo(20));
            foreach (var item in level.interactions)
                if (item is DataPickup data) game.Collect(data.dataId);
            player.Teleport(panel.position - panel.forward, panel.rotation);
            yield return null;
            yield return null;
            yield return PressInteract(level.relay);
            Assert.That(game.Mission.Relay, Is.EqualTo(RelayState.Transmitting));
            Assert.That(level.exit.State, Is.EqualTo(ExitGateState.Locked));
            var gate = level.exit.transform;
            var approach = gate.position - gate.forward * 1.75f - gate.right * 0.22f;
            float ExitRouteLength()
            {
                Assert.That(NavMesh.SamplePosition(approach, out var start, 0.35f, NavMesh.AllAreas), Is.True);
                Assert.That(NavMesh.SamplePosition(level.exit.passage.position, out var end, level.exit.passageRadius, NavMesh.AllAreas), Is.True);
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) return float.PositiveInfinity;
                float length = 0;
                var corners = path.corners;
                for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
                return length;
            }
            Assert.That(ExitRouteLength(), Is.GreaterThan(3.5f), "Cổng đang khóa phải chặn đường đi thẳng.");
            Assert.That(level.exit.barrier.activeSelf, Is.True);
            game.Step(level.rules.relaySeconds);
            game.Step(level.exit.openSeconds);
            yield return null;
            yield return null;
            Assert.That(level.exit.IsOpen, Is.True);
            Assert.That(level.exit.barrier.activeSelf, Is.False);
            Assert.That(level.exit.openIndicator.activeSelf, Is.True);
            Assert.That(ExitRouteLength(), Is.LessThan(3.1f), "Từ sảnh phải đi thẳng qua cổng đã mở.");
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            WalkThroughLobbyGate(approach);
        }

        private IEnumerator PressInteract(Interactable target)
        {
            var level = game.level;
            var player = level.player;
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return null;
                Assert.That(player.input.Interact.enabled, Is.True);
                Assert.That(player.interaction.Target, Is.SameAs(target), target.name);
                if (target == level.relay) Assert.That(level.IsInRelayRange, Is.True);
                yield return Press(keyboard, Key.F);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        private void WalkThroughLobbyGate(Vector3 approach)
        {
            var level = game.level;
            var player = level.player;
            player.Teleport(approach, level.exit.transform.rotation);
            Assert.That(level.IsInRelayRange, Is.False, "Sảnh phải nằm ngoài vùng truyền của phòng máy chủ.");
            Assert.That(level.IsAtExit, Is.False);
            for (int i = 0; i < 14 && !level.IsAtExit; i++)
                player.ApplyMovement(level.exit.transform.forward * 0.2f + Vector3.down * 0.02f);
            Assert.That(level.IsAtExit, Is.True, $"TAY bị vướng tại {player.transform.position}.");
            game.Step(0.01f);
            Assert.That(game.State.Current, Is.EqualTo(GameState.Complete));
        }

        [UnityTest] public IEnumerator OfficeResultsMatchWorldStateAndPersistOnlyEarnedRewards()
        {
            var level = game.level;
            Assert.That(level.rules.playtestSkills, Is.Null.Or.Empty);
            var scaler = Object.FindFirstObjectByType<GameplayHud>().GetComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1920, 1080) / Mathf.Max(GameSettings.UiScales);
            yield return null;
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            level.hunter.enabled = false;
            var types = new HashSet<MissionDataType>();
            int packets = 0;
            foreach (var item in level.interactions)
            {
                if (item is not DataPickup data) continue;
                if (data.Container != null) data.Container.SetOpen(true, true);
                Assert.That(data.Available, Is.True);
                Assert.That(data.models.Length, Is.EqualTo(5));
                foreach (var model in data.models)
                {
                    bool current = data.category.ToString() == model.name;
                    Assert.That(model.activeInHierarchy, Is.EqualTo(current), data.dataId + " / " + model.name);
                    if (current) Assert.That(model.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThanOrEqualTo(3));
                }
                types.Add(data.category);
                data.Interact(level.player);
                Assert.That(game.Mission.ValidData, Is.EqualTo(++packets));
            }
            Assert.That(types.Count, Is.EqualTo(5));
            Assert.That(packets, Is.EqualTo(level.rules.requiredData));
            var panel = level.relay.transform;
            var aisle = panel.position + Vector3.up * 1.4f - panel.forward * 3.1f;
            Assert.That(Physics.Linecast(aisle, aisle + panel.forward * 2.4f, level.worldMask, QueryTriggerInteraction.Ignore),
                Is.False, "Dãy rack không được che màn hình Relay.");
            level.player.Teleport(panel.position - panel.forward, panel.rotation);
            game.BeginRelay();
            Assert.That(game.Mission.Relay, Is.EqualTo(RelayState.Transmitting));
            var driver = level.player.GetComponentInChildren<TayAnimator>();
            yield return new WaitForSeconds(1.9f);
            Assert.That(driver.Action, Is.EqualTo("PushButton"));
            var block = new MaterialPropertyBlock();
            level.relay.screen.GetPropertyBlock(block, level.relay.screenIndex);
            var color = block.GetColor("_EmissionColor");
            Assert.That(color.g, Is.GreaterThan(0));
            float progress = game.Mission.RelayProgress;
            game.TogglePause();
            yield return new WaitForSecondsRealtime(0.25f);
            level.relay.screen.GetPropertyBlock(block, level.relay.screenIndex);
            Assert.That(block.GetColor("_EmissionColor"), Is.EqualTo(color));
            Assert.That(game.Mission.RelayProgress, Is.EqualTo(progress));
            game.TogglePause();
            level.player.Teleport(level.playerSpawn.position, level.playerSpawn.rotation);
            yield return null;
            yield return null;
            Assert.That(driver.Action, Is.Null);
            level.player.Teleport(panel.position - panel.forward, panel.rotation);
            game.Step(level.rules.relaySeconds);
            yield return null;
            yield return null;
            var opening = Object.FindObjectsByType<Text>(FindObjectsSortMode.None);
            Assert.That(Array.Exists(opening, t => t.text == "CỔNG THOÁT ĐANG MỞ…"), Is.True);
            Assert.That(Array.Exists(opening, t => t.text.Contains("CỔNG ĐÃ MỞ")), Is.False);
            game.Step(level.exit.openSeconds);
            yield return null;
            yield return null;
            var opened = Object.FindObjectsByType<Text>(FindObjectsSortMode.None);
            Assert.That(Array.Exists(opened, t => t.text.StartsWith("CỔNG THOÁT ĐÃ MỞ")), Is.True);
            Assert.That(Array.Exists(opened, t => t.text.Contains("CỔNG ĐÃ MỞ")), Is.True);
            level.player.Teleport(level.exit.passage.position, level.exit.transform.rotation);
            Assert.That(game.TryExit(), Is.True);
            yield return null;
            yield return null;
            Assert.That(game.State.Current, Is.EqualTo(GameState.Complete));
            Assert.That(game.LastResult.Stars, Is.EqualTo(3));
            AssertInsideFrame("Hoàn thành");
            string rewardedTime = MissionGuide.Clock(game.LastResult.Coins - LevelResult.BaseCoins);
            Assert.That(Array.Exists(Object.FindObjectsByType<Text>(FindObjectsSortMode.None), t => t.text == rewardedTime),
                Is.True, "Đồng hồ trên màn kết quả phải khớp số giây được thưởng.");
            int coins = game.Coins;
            Assert.That(coins, Is.EqualTo(game.LastResult.Coins));
            yield return Click("CHƠI LẠI");
            Assert.That(game.Mission.ValidData, Is.Zero);
            game.Step(game.Timer.Remaining);
            yield return null;
            yield return null;
            Assert.That(game.State.Current, Is.EqualTo(GameState.Failed));
            Assert.That(game.LastResult.Coins, Is.Zero);
            AssertInsideFrame("Hết giờ");
            yield return Click("SẢNH CHÍNH");
            game.LoadProfile(new SaveSystem(saveDirectory));
            Assert.That(game.Coins, Is.EqualTo(coins));
            Assert.That(game.BestStars, Is.EqualTo(3));
            Assert.That(game.LoreCount, Is.EqualTo(packets));
        }

        [UnityTest] public IEnumerator LobbyScreensAreWiredToRealLogic()
        {
            yield return null;
            Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(HasNode("Lobby art"), Is.True, "Ảnh sảnh từ mockup được nạp từ Resources.");
            var portrait = Resources.Load<Texture2D>("UI/Art/avatar_tay");
            Assert.That(portrait, Is.Not.Null);
            var images = Object.FindFirstObjectByType<GameplayHud>().GetComponentsInChildren<RawImage>();
            Assert.That(Array.Exists(images, image => image.texture == portrait && image.isActiveAndEnabled), Is.True);
            Assert.That(HasNode("Art avatar_guest"), Is.False, "Sảnh chính dùng chân dung TAY theo mockup trang 6.");
            foreach (var name in new[] { "BẮT ĐẦU CHƠI", "Đổi Arc", "Cửa hàng", "Túi đồ", "Sảnh chính", "Diễn đàn", "Hướng dẫn chơi", "Hòm thư", "Cài đặt" })
                Assert.That(Has(name), Is.True, name);

            // Arc: Arc 1 vào được Level, Arc 2–5 khóa (chưa có nội dung).
            yield return Click("Đổi Arc");
            Assert.That(Find("VÀO LEVEL").interactable, Is.True);
            yield return Click("ARC 3");
            Assert.That(Find("VÀO LEVEL").interactable, Is.False, "Arc khóa thì nút vào hiện nhưng không bấm được (mockup tr. 20).");
            yield return Click("ARC 1");
            yield return Click("BACK");
            Assert.That(Has("BẮT ĐẦU CHƠI"), Is.True);

            // Cửa hàng: hồ sơ mới 0 xu nên nút nâng cấp khóa.
            yield return Click("Cửa hàng");
            yield return Click("NÂNG CẤP KỸ NĂNG");
            var buy = Find($"NÂNG CẤP · {game.level.player.tuning.upgradePrice} xu");
            Assert.That(buy, Is.Not.Null);
            Assert.That(buy.interactable, Is.False);
            Assert.That(buy.GetComponentInChildren<Text>().color.a, Is.GreaterThan(0.9f), "Giá vẫn đọc được khi chưa đủ xu.");
            yield return Click(">");
            yield return Click("TRANG PHỤC");
            yield return Click("BACK");

            yield return Click("Túi đồ");
            yield return Click("KỸ NĂNG");
            yield return Click("VẬT PHẨM");
            yield return Click("BACK");

            // Cài đặt: tab, hộp thoại Thoát quay lại đúng tab, ESC (BackOverride) về sảnh.
            yield return Click("Cài đặt");
            Assert.That(HasNode("Âm thanh"), Is.True);
            yield return Click("ĐỒ HỌA");
            Assert.That(HasNode("Đồ họa"), Is.True);
            yield return Click("TÀI KHOẢN");
            Assert.That(HasNode("Art avatar_guest"), Is.True);
            Assert.That(Find("ĐĂNG XUẤT").interactable, Is.False, "Chưa có dịch vụ tài khoản.");
            yield return Click("THOÁT");
            Assert.That(Has("THOÁT GAME"), Is.True);
            yield return Click("Ở LẠI");
            Assert.That(HasNode("Tài khoản"), Is.True);
            Assert.That(game.BackOverride(), Is.True);
            yield return null;
            yield return null;
            Assert.That(Has("BẮT ĐẦU CHƠI"), Is.True);

            yield return Click("Diễn đàn");
            Assert.That(Has("ĐÓNG"), Is.True);
            yield return Click("ĐÓNG");
            yield return Click("Hướng dẫn chơi");
            yield return Click("ĐÃ HIỂU");

            // Vào chơi rồi tạm dừng, thoát về sảnh.
            yield return Click("BẮT ĐẦU CHƠI");
            Assert.That(game.State.Current, Is.EqualTo(GameState.Briefing));
            if (!game.CanStart)
            {
                // Scene có kỹ năng playtest đã mở: chọn là trang bị luôn, không có bước xác nhận (mockup UI tr. 14).
                foreach (var skill in new[] { Skill.BurstSprint, Skill.Dash, Skill.HunterSensor })
                    if (game.IsUnlocked(skill)) { game.Select(skill); break; }
                yield return null;
            }
            Assert.That(Has("XÁC NHẬN"), Is.False);
            yield return Click("VÀO GAME");
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            game.TogglePause();
            yield return null;
            yield return null;
            Assert.That(Has("TIẾP TỤC"), Is.True);
            yield return Click("THOÁT");
            Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(Has("BẮT ĐẦU CHƠI"), Is.True);
        }
    
        // ------------------------------------------------------------------ Bàn phím thật qua Input System (P1)

        private static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        [UnityTest] public IEnumerator KeyboardArrowsEnterAndEscapeDriveTheLobby()
        {
            // Batch/editor không có Game View được focus: cho mọi thiết bị đi vào Play Mode, khôi phục ở cuối.
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return null;
                yield return null;
                var events = EventSystem.current;
                Assert.That(events, Is.Not.Null);
                // Lúc mới vào sảnh, màn tải (dựng trước các menu) phủ lên: Enter không được bấm nút "BẮT ĐẦU CHƠI" nằm phía sau.
                var hud = Object.FindFirstObjectByType<GameplayHud>();
                Assert.That(hud.MenusWarm, Is.False, "Lần đầu vào sảnh phải có bước dựng trước menu.");
                yield return Press(keyboard, Key.Enter);
                Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu), "Enter trong lúc màn tải hiện không được mở màn chuẩn bị.");
                for (int frame = 0; frame < 120 && !hud.MenusWarm; frame++) yield return null;
                Assert.That(hud.MenusWarm, Is.True, "Màn tải phải xong trong 120 frame.");
                var first = events.currentSelectedGameObject;
                Assert.That(first, Is.Not.Null, "Sảnh phải focus sẵn một nút để chơi bằng bàn phím.");

                GameObject moved = first;
                foreach (var key in new[] { Key.DownArrow, Key.UpArrow, Key.RightArrow, Key.LeftArrow })
                {
                    yield return Press(keyboard, key);
                    moved = events.currentSelectedGameObject;
                    if (moved != first) break;
                }
                Assert.That(moved, Is.Not.Null);
                Assert.That(moved, Is.Not.SameAs(first), "Phím mũi tên chuyển focus giữa các nút.");
                Assert.That(moved.GetComponent<Selectable>(), Is.Not.Null);

                events.SetSelectedGameObject(Find("Cài đặt").gameObject);
                yield return Press(keyboard, Key.Enter);
                Assert.That(HasNode("Âm thanh"), Is.True, "Enter kích hoạt nút đang focus.");
                var inside = events.currentSelectedGameObject;
                Assert.That(inside, Is.Not.Null, "Mở màn mới thì focus chuyển vào màn đó.");
                Assert.That(inside.activeInHierarchy, Is.True);

                yield return Press(keyboard, Key.Escape);
                Assert.That(Has("BẮT ĐẦU CHƠI"), Is.True, "Esc đóng Cài đặt về sảnh.");
                Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu));
                Assert.That(events.currentSelectedGameObject, Is.Not.Null, "Về sảnh vẫn có nút được focus.");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        // ------------------------------------------------------------------ Reset theo tab (mockup UI tr. 18–23)

        private static readonly FieldInfo PendingField = typeof(GameplayHud).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic);

        [UnityTest] public IEnumerator HalfScreenShowsItsSizeWithoutLosingTheSelectedResolution()
        {
            var hud = Object.FindFirstObjectByType<GameplayHud>();
            yield return Click("Cài đặt");
            yield return Click("HIỂN THỊ");
            yield return Click("KHÔI PHỤC MẶC ĐỊNH");
            var resolution = Find("Độ phân giải");
            var original = resolution.GetComponentInChildren<Text>().text;
            yield return Click("Chế độ màn hình");
            yield return Click("NỬA MÀN HÌNH");
            var half = (GameSettings.Values)PendingField.GetValue(hud);
            Assert.That(half.mode, Is.EqualTo(GameSettings.DisplayMode.HalfScreen));
            var target = GameSettings.ResolveDisplay(half, GameSettings.DisplaySize);
            Assert.That(resolution.interactable, Is.False);
            Assert.That(resolution.GetComponentInChildren<Text>().text, Is.EqualTo($"{target.width} × {target.height}"));
            yield return Click("Chế độ màn hình");
            yield return Click("CỬA SỔ VIỀN");
            Assert.That(resolution.interactable, Is.True);
            Assert.That(resolution.GetComponentInChildren<Text>().text, Is.EqualTo(original));
        }

        [UnityTest] public IEnumerator SettingsResetOnlyRestoresTheOpenTab()
        {
            var hud = Object.FindFirstObjectByType<GameplayHud>();
            var stored = GameSettings.Current;
            var d = GameSettings.Defaults;
            yield return Click("Cài đặt");
            var changed = (GameSettings.Values)PendingField.GetValue(hud);
            changed.master = 0.13f;
            changed.mute = true;
            changed.sensitivity = 1.7f;
            changed.uiScale = d.uiScale == GameSettings.UiScales.Length - 1 ? 0 : GameSettings.UiScales.Length - 1;
            changed.brightness = 0.6f;
            changed.mode = d.mode == GameSettings.DisplayMode.Windowed ? GameSettings.DisplayMode.Fullscreen : GameSettings.DisplayMode.Windowed;
            changed.quality = d.quality == 0 ? 1 : 0;
            changed.motionBlur = !d.motionBlur;
            PendingField.SetValue(hud, changed);

            GameSettings.Values Pending() => (GameSettings.Values)PendingField.GetValue(hud);

            yield return Click("HIỂN THỊ");
            yield return Click("KHÔI PHỤC MẶC ĐỊNH");
            var after = Pending();
            Assert.That((after.uiScale, after.brightness, after.mode), Is.EqualTo((d.uiScale, d.brightness, d.mode)), "Hiển thị về mặc định.");
            Assert.That((after.master, after.mute, after.sensitivity, after.quality, after.motionBlur),
                Is.EqualTo((0.13f, true, 1.7f, changed.quality, changed.motionBlur)), "Tab khác giữ nguyên thay đổi chưa áp dụng.");

            yield return Click("ÂM THANH");
            yield return Click("KHÔI PHỤC MẶC ĐỊNH");
            after = Pending();
            Assert.That((after.master, after.mute), Is.EqualTo((d.master, d.mute)));
            Assert.That((after.sensitivity, after.quality), Is.EqualTo((1.7f, changed.quality)));

            yield return Click("ĐIỀU KHIỂN");
            yield return Click("KHÔI PHỤC MẶC ĐỊNH");
            after = Pending();
            Assert.That(after.sensitivity, Is.EqualTo(d.sensitivity));
            Assert.That((after.quality, after.motionBlur), Is.EqualTo((changed.quality, changed.motionBlur)));

            yield return Click("ĐỒ HỌA");
            yield return Click("KHÔI PHỤC MẶC ĐỊNH");
            after = Pending();
            Assert.That((after.quality, after.motionBlur), Is.EqualTo((d.quality, d.motionBlur)));

            // Chưa bấm Áp dụng: cài đặt đang dùng không đổi.
            Assert.That(game.BackOverride(), Is.True);
            yield return null;
            yield return null;
            var now = GameSettings.Current;
            Assert.That((now.uiScale, now.master, now.sensitivity, now.quality), Is.EqualTo((stored.uiScale, stored.master, stored.sensitivity, stored.quality)));
        }

        // ------------------------------------------------------------------ Không tràn khung ở UI 120%

        private static readonly Vector3[] Corners = new Vector3[4];

        private static Rect WorldRect(RectTransform rect)
        {
            rect.GetWorldCorners(Corners);
            return Rect.MinMaxRect(Corners[0].x, Corners[0].y, Corners[2].x, Corners[2].y);
        }

        /// <summary>Mọi phần tử của màn đang mở (và chữ của nó) nằm trong khung menu, khung menu nằm trong màn hình.</summary>
        private static void AssertInsideFrame(string screen)
        {
            var hud = Object.FindFirstObjectByType<GameplayHud>();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var frame = (RectTransform)typeof(GameplayHud).GetField("menu", flags).GetValue(hud);
            var screenRect = WorldRect((RectTransform)typeof(GameplayHud).GetField("menuRoot", flags).GetValue(hud));
            Assert.That(frame, Is.Not.Null, screen);
            var outer = WorldRect(frame);
            float slack = 1.5f * Mathf.Abs(frame.lossyScale.x);
            Assert.That(outer.xMin >= screenRect.xMin - slack && outer.xMax <= screenRect.xMax + slack &&
                        outer.yMin >= screenRect.yMin - slack && outer.yMax <= screenRect.yMax + slack, Is.True,
                $"{screen}: khung menu {outer} vượt màn hình {screenRect}.");
            bool Inside(float min, float max, float lo, float hi) => min >= lo - slack && max <= hi + slack;
            var problems = new List<string>();
            foreach (var rect in frame.GetComponentsInChildren<RectTransform>(false))
            {
                var r = WorldRect(rect);
                if (r.width > 0.01f && r.height > 0.01f && !(Inside(r.xMin, r.xMax, outer.xMin, outer.xMax) && Inside(r.yMin, r.yMax, outer.yMin, outer.yMax)))
                    problems.Add($"{rect.name} {r}");
                if (!rect.TryGetComponent<Text>(out var text) || !text.enabled || string.IsNullOrEmpty(text.text)) continue;
                float scale = Mathf.Abs(rect.lossyScale.x);
                if (text.horizontalOverflow == HorizontalWrapMode.Wrap && text.verticalOverflow == VerticalWrapMode.Overflow &&
                    text.preferredHeight > rect.rect.height + 2)
                    problems.Add($"{rect.name}: chữ cao {text.preferredHeight:0} > ô {rect.rect.height:0} \"{text.text}\"");
                if (text.horizontalOverflow == HorizontalWrapMode.Overflow)
                {
                    // Chữ không xuống dòng: phần thừa tràn theo căn lề, vẫn phải nằm trong khung menu.
                    float width = text.preferredWidth * scale;
                    int column = (int)text.alignment % 3;
                    float left = column == 0 ? r.xMin : column == 1 ? r.center.x - width / 2 : r.xMax - width;
                    if (!Inside(left, left + width, outer.xMin, outer.xMax)) problems.Add($"{rect.name}: chữ tràn khung \"{text.text}\"");
                }
            }
            Assert.That(problems, Is.Empty, $"{screen}: phần tử tràn ngoài khung 1920×1080.");
        }

        [UnityTest] public IEnumerator MenusStayInsideTheScreenAtTheLargestUiScale()
        {
            var scaler = Object.FindFirstObjectByType<GameplayHud>().GetComponent<CanvasScaler>();
            // Đặt thẳng mức lớn nhất lên CanvasScaler (không ghi PlayerPrefs của máy).
            scaler.referenceResolution = new Vector2(1920, 1080) / Mathf.Max(GameSettings.UiScales);
            yield return null;
            yield return null;
            AssertInsideFrame("Sảnh");

            yield return Click("Đổi Arc");
            AssertInsideFrame("Arc 1");
            yield return Click("Access Key");
            Assert.That(HasNode("Art lore_access"), Is.True);
            AssertInsideFrame("Access Key");
            yield return Click("ARC 3");
            AssertInsideFrame("Arc 3");
            yield return Click("ARC 5");
            AssertInsideFrame("Arc 5");
            Assert.That(Find("VÀO LEVEL").interactable, Is.False);
            foreach (var text in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
                Assert.That(text.text, Does.Not.Contain("mở Arc kế tiếp"));
            yield return Click("BACK");

            yield return Click("Cửa hàng");
            AssertInsideFrame("Cửa hàng · Trang phục");
            yield return Click("NÂNG CẤP KỸ NĂNG");
            AssertInsideFrame("Cửa hàng · Nâng cấp");
            yield return Click("BACK");

            yield return Click("Túi đồ");
            foreach (var tab in new[] { "TRANG PHỤC", "KỸ NĂNG", "VẬT PHẨM" })
            {
                yield return Click(tab);
                AssertInsideFrame("Túi đồ · " + tab);
            }
            yield return Click("BACK");

            yield return Click("Cài đặt");
            foreach (var tab in new[] { "ÂM THANH", "HIỂN THỊ", "ĐỒ HỌA", "ĐIỀU KHIỂN", "TÀI KHOẢN" })
            {
                yield return Click(tab);
                AssertInsideFrame("Cài đặt · " + tab);
            }
            Assert.That(game.BackOverride(), Is.True);
            yield return null;
            yield return null;

            yield return Click("BẮT ĐẦU CHƠI");
            AssertInsideFrame("Chuẩn bị nhiệm vụ");
            yield return Click("BACK");
            Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu));
        }

        // ------------------------------------------------------------------ Vòng đời tài nguyên tạo lúc chạy

        [UnityTest] public IEnumerator RuntimeTextureClipsAndProfileClonesAreReleasedWithTheScene()
        {
            var asset = Object.FindFirstObjectByType<Volume>().sharedProfile;
            Assert.That(asset, Is.Not.Null);
            bool assetHadBlur = asset.Has<MotionBlur>();
            for (int cycle = 0; cycle < 3; cycle++)
            {
                if (cycle > 0)
                {
                    yield return SceneManager.LoadSceneAsync(Scene, LoadSceneMode.Single);
                    yield return null;
                    game = Object.FindFirstObjectByType<GameManager>();
                    game.LoadProfile(new SaveSystem(saveDirectory));
                }
                var hud = Object.FindFirstObjectByType<GameplayHud>();
                var noise = hud.NoiseTextureForTests;
                Assert.That(noise, Is.Not.Null);
                var feedback = game.GetComponent<AudioFeedback>();
                Assert.That(feedback.SynthesizedClipCount, Is.GreaterThan(0));
                var clips = new List<AudioClip>((List<AudioClip>)typeof(AudioFeedback)
                    .GetField("synthesized", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(feedback));

                var volume = Object.FindFirstObjectByType<Volume>();
                var values = GameSettings.Current;
                values.motionBlur = true;
                GraphicsOptions.Apply(values);
                GraphicsOptions.Apply(values);
                Assert.That(GraphicsOptions.RuntimeProfileCount, Is.EqualTo(1), "Một bản sao cho Volume, không nhân bản lại mỗi lần áp dụng.");
                Assert.That(volume.HasInstantiatedProfile(), Is.True);
                var clone = volume.profile;
                Assert.That(clone, Is.Not.SameAs(asset));
                Assert.That(clone.TryGet<MotionBlur>(out var blur) && blur.active, Is.True);
                Assert.That(volume.sharedProfile, Is.SameAs(asset));
                Assert.That(asset.Has<MotionBlur>(), Is.EqualTo(assetHadBlur), "Asset gốc không bị sửa.");
                values.motionBlur = false;
                GraphicsOptions.Apply(values);
                Assert.That(GraphicsOptions.RuntimeProfileCount, Is.EqualTo(1));

                var empty = SceneManager.CreateScene("Lifecycle " + cycle + " " + Guid.NewGuid());
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneByName(Scene));
                yield return null;
                yield return null;
                Assert.That(noise == null, Is.True, "Texture nhiễu bị hủy cùng HUD.");
                Assert.That(clone == null, Is.True, "Bản sao VolumeProfile bị hủy.");
                Assert.That(GraphicsOptions.RuntimeProfileCount, Is.Zero);
                foreach (var clip in clips) Assert.That(clip == null, Is.True, "AudioClip tổng hợp bị hủy cùng scene.");
                Assert.That(asset.Has<MotionBlur>(), Is.EqualTo(assetHadBlur));
            }
        }

        // ------------------------------------------------------------------ Dropdown Cài đặt (UI-06)

        /// <summary>Đối tượng UI trên cùng tại tâm của <paramref name="target"/> (canvas Screen Space Overlay).</summary>
        private static GameObject TopHit(RectTransform target)
        {
            var events = EventSystem.current;
            var data = new PointerEventData(events) { position = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)) };
            var hits = new List<RaycastResult>();
            events.RaycastAll(data, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        [UnityTest] public IEnumerator SettingsDropdownOpensNavigatesClosesAndBlocksClicks()
        {
            var hud = Object.FindFirstObjectByType<GameplayHud>();
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                GameSettings.Values Pending() => (GameSettings.Values)PendingField.GetValue(hud);
                var events = EventSystem.current;
                var stored = GameSettings.Current;
                yield return Click("Cài đặt");
                yield return Click("ĐỒ HỌA");
                int before = Pending().shadows;
                var apply = (RectTransform)Find("ÁP DỤNG").transform;
                var direct = TopHit(apply);
                Assert.That(direct != null && direct.transform.IsChildOf(apply), Is.True, "Danh sách đóng: bấm vào Áp dụng chạm đúng nút.");

                // Mở: focus vào dòng đang chọn, trong danh sách.
                yield return Click("Chất lượng bóng đổ");
                Assert.That(hud.DropdownOpen, Is.True, "Bấm ô dropdown mở danh sách.");
                var current = events.currentSelectedGameObject;
                Assert.That(current, Is.Not.Null);
                Assert.That(current.name, Is.EqualTo(GameSettings.Levels[before]), "Focus bắt đầu ở giá trị đang chọn.");

                // Không bấm xuyên: điểm của nút Áp dụng giờ thuộc lớp chắn của dropdown.
                var hit = TopHit(apply);
                Assert.That(hit, Is.Not.Null);
                Assert.That(hit.transform.IsChildOf(apply), Is.False, "Lớp chắn phải che control phía sau.");

                // Mũi tên đi trong danh sách, không thoát ra control phía sau.
                yield return Press(keyboard, before == 0 ? Key.DownArrow : Key.UpArrow);
                var moved = events.currentSelectedGameObject;
                Assert.That(moved, Is.Not.SameAs(current), "Mũi tên chuyển focus giữa các dòng.");
                Assert.That(Array.IndexOf(GameSettings.Levels, moved.name), Is.GreaterThanOrEqualTo(0), "Focus vẫn ở trong danh sách.");

                // Esc chỉ đóng danh sách, không đổi giá trị, không đóng Cài đặt.
                yield return Press(keyboard, Key.Escape);
                Assert.That(hud.DropdownOpen, Is.False, "Esc đóng danh sách.");
                Assert.That(Pending().shadows, Is.EqualTo(before), "Esc không đổi giá trị.");
                Assert.That(Has("ÁP DỤNG"), Is.True, "Esc lần đầu không đóng màn Cài đặt.");
                Assert.That(events.currentSelectedGameObject, Is.SameAs(Find("Chất lượng bóng đổ").gameObject), "Focus trả về ô dropdown.");

                // Bấm ra ngoài (lớp chắn) đóng danh sách, không đổi giá trị.
                yield return Click("Chất lượng bóng đổ");
                var shield = GameObject.Find("Dropdown");
                Assert.That(shield, Is.Not.Null);
                shield.GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(hud.DropdownOpen, Is.False, "Bấm ra ngoài đóng danh sách.");
                Assert.That(Pending().shadows, Is.EqualTo(before));

                // Chọn một dòng: giá trị chờ đổi, ô hiện giá trị mới; cài đặt thật chỉ đổi khi bấm Áp dụng.
                int target = (before + 1) % GameSettings.Levels.Length;
                yield return Click("Chất lượng bóng đổ");
                yield return Click(GameSettings.Levels[target]);
                Assert.That(hud.DropdownOpen, Is.False, "Chọn xong thì danh sách đóng.");
                Assert.That(Pending().shadows, Is.EqualTo(target));
                var field = Find("Chất lượng bóng đổ").GetComponentInChildren<Text>();
                Assert.That(field.text, Is.EqualTo(GameSettings.Levels[target]), "Ô dropdown hiện giá trị vừa chọn.");
                Assert.That(GameSettings.Current.shadows, Is.EqualTo(stored.shadows), "Chưa Áp dụng thì cài đặt đang dùng không đổi.");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        // ------------------------------------------------------------------ Review 2026-12-12

        private static IEnumerator WaitWarm(GameplayHud hud)
        {
            for (int frame = 0; frame < 240 && !hud.BootDone; frame++) yield return null;
            Assert.That(hud.BootDone, Is.True, "Màn tải phải xong.");
        }

        private static void AssertFocused(string screen)
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Assert.That(selected, Is.Not.Null, $"{screen}: phải có nút được focus để phím mũi tên đi được.");
            Assert.That(selected.activeInHierarchy, Is.True, screen);
            var selectable = selected.GetComponent<Selectable>();
            Assert.That(selectable != null && selectable.IsInteractable(), Is.True, $"{screen}: nút focus ({selected.name}) phải bấm được.");
        }

        /// <summary>Review 2026-12-12: Cửa hàng/Túi đồ tab Trang phục, Túi đồ tab Kỹ năng và Arc khóa từng mở ra mà không có focus.</summary>
        [UnityTest] public IEnumerator EveryLobbyScreenHasKeyboardFocus()
        {
            yield return WaitWarm(Object.FindFirstObjectByType<GameplayHud>());
            yield return Click("Cửa hàng");
            yield return Click("TRANG PHỤC");
            AssertFocused("Cửa hàng · Trang phục");
            yield return Click("NÂNG CẤP KỸ NĂNG");
            AssertFocused("Cửa hàng · Nâng cấp");
            yield return Click("BACK");

            yield return Click("Túi đồ");
            foreach (var tab in new[] { "TRANG PHỤC", "KỸ NĂNG", "VẬT PHẨM" })
            {
                yield return Click(tab);
                AssertFocused("Túi đồ · " + tab);
            }
            yield return Click("BACK");

            yield return Click("Đổi Arc");
            AssertFocused("Arc 1");
            yield return Click("ARC 3");
            Assert.That(Find("VÀO LEVEL").interactable, Is.False);
            AssertFocused("Arc 3 (khóa)");
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("ARC 3"), "Arc khóa: focus thẻ Arc đang chọn.");
        }

        /// <summary>UI tr. 23: hộp THOÁT GAME nằm trên tab Cài đặt đã mở nó (làm mờ, không bấm được), focus trong hộp thoại.</summary>
        [UnityTest] public IEnumerator QuitDialogSitsOverTheSettingsTabThatOpenedIt()
        {
            yield return WaitWarm(Object.FindFirstObjectByType<GameplayHud>());
            yield return Click("Cài đặt");
            yield return Click("ĐIỀU KHIỂN");
            yield return Click("THOÁT");
            Assert.That(Has("THOÁT GAME"), Is.True);
            Assert.That(HasNode("Settings behind"), Is.True, "Màn Cài đặt vẫn hiện phía sau hộp thoại.");
            Assert.That(HasNode("Điều khiển"), Is.True, "Phía sau đúng tab đã mở hộp thoại.");
            var behind = GameObject.Find("Settings behind").GetComponent<CanvasGroup>();
            Assert.That(behind.interactable || behind.blocksRaycasts, Is.False, "Lớp phía sau không nhận chuột/bàn phím.");
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Ở LẠI"));
            yield return Click("Ở LẠI");
            Assert.That(HasNode("Settings behind"), Is.False);
            Assert.That(HasNode("Điều khiển"), Is.True, "Ở LẠI quay về đúng tab.");
            AssertFocused("Cài đặt · Điều khiển");
        }

        /// <summary>
        /// UI tr. 10 → 9 → 1: logo studio, logo game rồi key art kèm thanh chuẩn bị giao diện; màn tải không tắt sớm khi menu đã dựng
        /// xong; bấm phím bỏ qua tới key art và vào sảnh ngay khi menu sẵn sàng.
        /// </summary>
        [UnityTest] public IEnumerator BootShowsStudioLogoGameLogoThenKeyArtAndCanBeSkipped()
        {
            var focus = InputSystem.settings.editorInputBehaviorInPlayMode;
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            GameplayHud.SplashOverride = true;
            GameplayHud.ResetSplash();
            try
            {
                yield return SceneManager.LoadSceneAsync(Scene, LoadSceneMode.Single);
                yield return null;
                game = Object.FindFirstObjectByType<GameManager>();
                game.LoadProfile(new SaveSystem(saveDirectory));
                var hud = Object.FindFirstObjectByType<GameplayHud>();
                for (int frame = 0; frame < 30 && !HasNode("Loading"); frame++) yield return null;
                Assert.That(hud.transform.Find("Loading/Studio logo/Image"), Is.Not.Null, "Ảnh logo studio (UI tr. 10) được nạp.");
                Assert.That(hud.transform.Find("Loading/Game logo/Image"), Is.Not.Null, "Ảnh logo game (UI tr. 9) được nạp.");
                Assert.That(hud.transform.Find("Loading/Key art/Image"), Is.Not.Null, "Ảnh key art (UI tr. 1) được nạp.");
                Assert.That(hud.SplashPhase, Is.EqualTo(0), "Mở game bắt đầu bằng logo studio.");

                float start = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - start < GameplayHud.StudioSeconds + 0.3f) yield return null;
                Assert.That(hud.SplashPhase, Is.EqualTo(1), "Sau logo studio là logo game.");
                Assert.That(hud.BootDone, Is.False, "Màn tải không tắt khi chuỗi logo chưa xong, kể cả khi menu đã dựng xong.");

                yield return Press(keyboard, Key.Space);
                Assert.That(hud.SplashPhase, Is.GreaterThanOrEqualTo(2), "Bấm phím bỏ qua tới key art.");
                yield return WaitWarm(hud);
                Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu), "Phím bỏ qua không bấm nhầm nút sảnh phía sau.");
                AssertFocused("Sảnh sau màn khởi động");
            }
            finally
            {
                GameplayHud.SplashOverride = false;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = focus;
                InputSystem.settings.backgroundBehavior = background;
            }
        }
    }
}
