using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProjectEcho.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectEcho.Tests
{
    public sealed class LayoutAndDoorTests
    {
        [TestCase(false)] [TestCase(true)]
        public void HunterControllerRepairPreservesGuidReferencesAndIsRepeatable(bool existingTree)
        {
            string path = "Assets/__EchoControllerTest-" + Guid.NewGuid().ToString("N") + ".controller";
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var idle = new AnimationClip { name = "Idle" };
            var walk = new AnimationClip { name = "Walk" };
            var holder = new GameObject("Controller reference");
            try
            {
                AssetDatabase.AddObjectToAsset(idle, controller);
                AssetDatabase.AddObjectToAsset(walk, controller);
                var machine = controller.layers[0].stateMachine;
                var state = machine.AddState("Locomotion");
                machine.defaultState = state;
                if (existingTree)
                {
                    var broken = new BlendTree { name = "Broken", blendParameter = "Wrong" };
                    AssetDatabase.AddObjectToAsset(broken, controller);
                    state.motion = broken;
                    // The fixture is deliberately invalid; Unity reports it once the Animator binds the controller.
                    LogAssert.Expect(LogType.Error, new Regex("BlendTree \"Broken\".*uses parameter \"Wrong\" which does not exist"));
                }
                controller.AddParameter("Move", AnimatorControllerParameterType.Bool);
                var animator = holder.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                string guid = AssetDatabase.AssetPathToGUID(path);
                CharacterModels.ConfigureHunterController(controller, idle, walk);
                var repaired = state.motion as BlendTree;
                Assert.That(repaired, Is.Not.Null);
                AssetDatabase.SaveAssets();
                int assetCount = AssetDatabase.LoadAllAssetsAtPath(path).Length;

                CharacterModels.ConfigureHunterController(controller, idle, walk);
                AssetDatabase.SaveAssets();
                Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
                Assert.That(animator.runtimeAnimatorController, Is.SameAs(controller));
                Assert.That(machine.defaultState, Is.SameAs(state));
                Assert.That(state.motion, Is.SameAs(repaired));
                Assert.That(AssetDatabase.LoadAllAssetsAtPath(path).Length, Is.EqualTo(assetCount));
                Assert.That(controller.parameters.Count(p => p.name == "Move" && p.type == AnimatorControllerParameterType.Float), Is.EqualTo(1));
                Assert.That(controller.parameters.Single(p => p.name == "Cadence").defaultFloat, Is.EqualTo(1));
                Assert.That(repaired.blendParameter, Is.EqualTo("Move"));
                Assert.That(repaired.children.Select(child => child.motion), Is.EqualTo(new Motion[] { idle, walk }));
                Assert.That(repaired.children.Select(child => child.threshold), Is.EqualTo(new[] { 0f, 1f }));
                Assert.That(state.speedParameter, Is.EqualTo("Cadence"));
                Assert.That(state.speedParameterActive, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(holder);
                AssetDatabase.DeleteAsset(path);
            }
        }

        [TestCase("Props/Data amber")] [TestCase("Props/Prop cyan glow")]
        [TestCase("Props/Prop green glow")] [TestCase("Props/Prop energy cell")] [TestCase("Props/Prop magenta glow")]
        [TestCase("Hunter visor")] [TestCase("Locked gate")] [TestCase("Sensor")]
        [TestCase("Hide marker")] [TestCase("Floor marking")]
        public void GeneratedSignalMaterialsKeepEmissionEnabled(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(OfficeLevelTools.Root + "/Generated/" + name + ".mat");
            Assert.That(material, Is.Not.Null);
            Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
            Assert.That(material.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(0));
            Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True);
            Assert.That(material.globalIlluminationFlags & MaterialGlobalIlluminationFlags.AnyEmissive, Is.Not.EqualTo(MaterialGlobalIlluminationFlags.None),
                "URP material validation uses the GI flags to retain the emission keyword.");
            Assert.That(material.globalIlluminationFlags & MaterialGlobalIlluminationFlags.EmissiveIsBlack,
                Is.EqualTo(MaterialGlobalIlluminationFlags.None));
        }

        [Test] public void OnlyMissionPickupsUseTheVioletAndAmberPalette()
        {
            GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{OfficeLevelTools.Root}/Prefabs/{name}.prefab");
            var data = Prefab("Mission Data").GetComponent<DataPickup>();
            Assert.That(data.models.Length, Is.EqualTo(Enum.GetValues(typeof(MissionDataType)).Length));
            foreach (var model in data.models)
            {
                var body = model.transform.Find("Body").GetComponent<MeshRenderer>().sharedMaterial;
                Assert.That(body.name, Is.EqualTo("Data violet"));
                var color = body.GetColor("_BaseColor");
                Assert.That(color.b > color.r && color.r > color.g, Is.True);
                var trim = model.transform.Find(model.name == "ResearchFile" ? "Glow" : "Trim");
                var accent = trim.GetComponent<MeshRenderer>().sharedMaterial;
                Assert.That(accent.name, Is.EqualTo("Data amber"));
                Assert.That(accent.IsKeywordEnabled("_EMISSION"), Is.True);
            }
            foreach (string name in new[] { "Data Relay", "Exit Gate", "EMP Mine Pickup", "Stun Grenade Pickup" })
                foreach (var renderer in Prefab(name).GetComponentsInChildren<MeshRenderer>(true))
                    Assert.That(new[] { "Data violet", "Data amber" }, Does.Not.Contain(renderer.sharedMaterial.name), name);
        }

        [Test] public void OfficeQuarantinesOnlyTheTwoOutlyingMeshesAndTheirProxies()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLook.ModelPath);
            var proxy = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLevelTools.AssetsFolder + "/Office_Level01_Collision.prefab");
            foreach (string name in new[] { "Cube.006", "Wall.046" })
            {
                var node = model.transform.Find(name);
                Assert.That(node, Is.Not.Null);
                Assert.That(node.localPosition.z, Is.GreaterThan(10));
                Assert.That(node.gameObject.activeSelf, Is.False);
                var collider = proxy.transform.Find(name);
                Assert.That(collider == null || !collider.gameObject.activeSelf, Is.True, name);
            }
            Assert.That(model.GetComponentsInChildren<MeshRenderer>(true).Count(r => OfficeLook.OutsideOffice(r.transform)), Is.EqualTo(2));
        }

        [TestCase("Cube.012", "Cube.012")] // Đai
        [TestCase("Cube.013", "Cube.001")] // Áo
        [TestCase("Cube.016", "Cube.016")] // Thân
        public void TayRigUsesCorrectedJumpSkin(string rigPart, string jumpPart)
        {
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModels.TayRigPath);
            var jump = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModels.TayAnimationFolder + "/TAY_Jump.fbx");
            var actual = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == rigPart);
            var expected = jump.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == jumpPart);
            // Unity có thể sắp xếp lại các đỉnh và xương khi import hai file FBX.
            Assert.That(actual.sharedMesh.vertexCount, Is.EqualTo(expected.sharedMesh.vertexCount));
            Assert.That(SkinWeights(actual), Is.EquivalentTo(SkinWeights(expected)));
        }

        private static System.Collections.Generic.IEnumerable<(Vector3, string, float)> SkinWeights(SkinnedMeshRenderer skin)
        {
            var bones = skin.bones;
            var vertices = skin.sharedMesh.vertices;
            var weights = skin.sharedMesh.boneWeights;
            for (int i = 0; i < vertices.Length; i++)
            {
                var w = weights[i];
                yield return (vertices[i], bones[w.boneIndex0].name, w.weight0);
                if (w.weight1 > 0) yield return (vertices[i], bones[w.boneIndex1].name, w.weight1);
                if (w.weight2 > 0) yield return (vertices[i], bones[w.boneIndex2].name, w.weight2);
                if (w.weight3 > 0) yield return (vertices[i], bones[w.boneIndex3].name, w.weight3);
            }
        }

        [Test] public void TayRestAndStandUpFollowGddDurations()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterModels.TayControllerPath);
            var states = controller.layers[0].stateMachine.states;
            var stand = states.Single(s => s.state.name == TayAnimator.StandUp).state;
            Assert.That(((AnimationClip)stand.motion).length / stand.speed, Is.EqualTo(0.6f).Within(0.001f));
            foreach (var (name, clip, seconds) in new[] { (TayAnimator.Locomotion, "Idle", 3f), (TayAnimator.Crouch, "CrouchIdle", 2f) })
            {
                var tree = (BlendTree)states.Single(s => s.state.name == name).state.motion;
                var rest = tree.children.Single(child => child.motion.name == clip);
                Assert.That(((AnimationClip)rest.motion).length / rest.timeScale, Is.EqualTo(seconds).Within(0.001f));
            }
        }

        [Test] public void OfficeRelayLayoutMatchesTheServerRoom()
        {
            var layout = OfficeLevelTools.Layout(OfficeLevelTools.Office);
            var defaults = ScriptableObject.CreateInstance<LevelLayout>();
            try
            {
                LevelLayouts.FillOffice(defaults);
                Assert.That(layout.relay.position, Is.EqualTo(defaults.relay.position));
                Assert.That(layout.relay.yaw, Is.EqualTo(defaults.relay.yaw));
                Assert.That(layout.relay.position, Is.EqualTo(new Vector3(21.82f, 0, -28.6f)));
                Assert.That(layout.relay.yaw, Is.EqualTo(180f));
                Assert.That(layout.exit.position, Is.EqualTo(new Vector3(-17.3f, 0, -38.08f)));
            }
            finally { Object.DestroyImmediate(defaults); }
        }

        [Test] public void OnlyTheRelayInterfaceChangesColorDuringTransmission()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ProjectECHO/Prefabs/Data Relay.prefab");
            var relay = Object.Instantiate(prefab).GetComponent<DataRelay>();
            try
            {
                var materials = relay.screen.sharedMaterials;
                Assert.That(materials[relay.screenIndex].IsKeywordEnabled("_EMISSION"), Is.True);
                relay.SetStage(MissionStage.Transmit);
                var block = new MaterialPropertyBlock();
                for (int i = 0; i < materials.Length; i++)
                {
                    relay.screen.GetPropertyBlock(block, i);
                    if (i == relay.screenIndex) Assert.That(block.GetColor("_EmissionColor").g, Is.GreaterThan(0));
                    else Assert.That(block.isEmpty, Is.True, materials[i].name);
                }
            }
            finally { Object.DestroyImmediate(relay.gameObject); }
        }

        [Test] public void ServerUsesTheConsoleAndLobbyUsesRetractingLasers()
        {
            var relay = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ProjectECHO/Prefabs/Data Relay.prefab").GetComponent<DataRelay>();
            var exit = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ProjectECHO/Prefabs/Exit Gate.prefab").GetComponent<ExitGate>();
            var map = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLook.ModelPath);
            var source = map.transform.Find(OfficeLook.RelaySource);
            Assert.That(source.gameObject.activeSelf, Is.False);
            var collision = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLevelTools.AssetsFolder + "/Office_Level01_Collision.prefab");
            Assert.That(collision.transform.Find(OfficeLook.RelaySource), Is.Null);
            Assert.That(relay.screen.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(source.GetComponent<MeshFilter>().sharedMesh));
            Assert.That(relay.screen.sharedMaterials[relay.screenIndex].name, Is.EqualTo("Cyan interface"));
            Assert.That(Vector3.Distance(relay.screen.bounds.size, relay.GetComponent<BoxCollider>().size), Is.LessThan(0.001f));
            Assert.That(exit.barrier.GetComponent<MeshFilter>().sharedMesh.name, Is.EqualTo("Exit Laser"));
            Assert.That(exit.barrier.GetComponent<BoxCollider>(), Is.Not.Null);
            Assert.That(exit.barrier.GetComponent<MeshFilter>().sharedMesh.bounds.max.y, Is.LessThan(exit.retractDistance));
            Assert.That(exit.openIndicator.transform.IsChildOf(exit.barrier.transform), Is.False);
        }

        [Test] public void OfficeDoorLeavesMatchLayoutAndFbx()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLook.ModelPath);
            var layout = AssetDatabase.LoadAssetAtPath<LevelLayout>(OfficeLevelTools.Root + "/Settings/Office_Level01_Layout.asset");
            var defaults = ScriptableObject.CreateInstance<LevelLayout>();
            try
            {
                LevelLayouts.FillOffice(defaults);
                Assert.That(layout.collisionExclusions, Is.EqualTo(defaults.collisionExclusions));
                Assert.That(layout.doors.Length, Is.EqualTo(14));
                Assert.That(layout.doors.Length, Is.EqualTo(defaults.doors.Length));
                foreach (var door in layout.doors)
                {
                    var expected = defaults.doors.Single(d => d.name == door.name);
                    Assert.That(door.modelPaths, Is.EqualTo(expected.modelPaths), door.name);
                    Assert.That(door.center, Is.EqualTo(expected.center), door.name);
                    foreach (string path in door.modelPaths)
                    {
                        var leaf = model.transform.Find(path);
                        Assert.That(leaf, Is.Not.Null, path);
                        var offset = leaf.GetComponent<MeshRenderer>().bounds.center - door.center;
                        Assert.That(new Vector2(offset.x, offset.z).magnitude, Is.LessThan(0.41f), path);
                    }
                }
            }
            finally { Object.DestroyImmediate(defaults); }
        }

        [Test] public void OfficeSignsAndNeonKeepTheirEmissionAfterImport()
        {
            var materials = AssetDatabase.LoadAllAssetsAtPath(OfficeLook.ModelPath).OfType<Material>().ToDictionary(m => m.name);
            foreach (string name in new[] { "NeonPink.007", "NeonCyan", "ScrPinkLines", "ScrCyanLines.002",
                         "Exit sign.002", "Pink luminous", "Cyan luminous", "Blue laptop luminous" })
            {
                var material = materials[name];
                Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True, name);
                Assert.That(material.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(0.2f), name);
                Assert.That(material.globalIlluminationFlags, Is.EqualTo(MaterialGlobalIlluminationFlags.BakedEmissive), name);
            }
            var existing = materials["Pink luminous.004"].GetColor("_EmissionColor");
            Assert.That(existing.b, Is.GreaterThan(existing.r), "Keep the original cyan emission despite the name.");
            Assert.That(materials["Screens _ dark glass"].IsKeywordEnabled("_EMISSION"), Is.False);
        }

        [Test] public void BothTayActionLayersFollowGestureDurations()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterModels.TayControllerPath);
            foreach (int layer in new[] { TayAnimator.FullLayer, TayAnimator.UpperLayer })
            foreach (string name in new[] { "PickLow", "PickHigh", "OpenDoor", "PlaceMine", "PushButton", TayAnimator.Unlock })
            {
                var state = controller.layers[layer].stateMachine.states.Single(s => s.state.name == name).state;
                float seconds = name == TayAnimator.Unlock ? 1 : name == "PushButton" ? 1.5f : 0.8f;
                Assert.That(((AnimationClip)state.motion).length / state.speed, Is.EqualTo(seconds).Within(0.001f), name);
            }
        }

        [Test] public void HunterFastWalkKeepsOneFootDownAndThePlantedToeStill()
        {
            var hunter = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLevelTools.Root + "/Prefabs/Hunter.prefab"));
            try
            {
                var rig = hunter.GetComponentInChildren<Animator>();
                var clip = rig.runtimeAnimatorController.animationClips.Single(c => c.name == "FastWalk");
                Assert.That(clip.isLooping, Is.True);
                var toes = rig.GetComponentsInChildren<Transform>().Where(b => b.name is "toe.L" or "toe.R").ToArray();
                Assert.That(toes.Length, Is.EqualTo(2));
                const int steps = 72;
                var previous = new Vector3[2];
                for (int i = 0; i <= steps; i++)
                {
                    float t = clip.length * i / steps;
                    clip.SampleAnimation(rig.gameObject, t);
                    Assert.That(Mathf.Min(toes[0].position.y, toes[1].position.y), Is.InRange(0.13f, 0.155f));
                    for (int k = 0; k < 2; k++)
                    {
                        var point = toes[k].position + Vector3.forward * (HunterAvatar.FastWalkSpeed * t);
                        if (i > 0 && point.y < 0.143f && previous[k].y < 0.143f)
                            Assert.That(Vector3.Distance(point, previous[k]), Is.LessThan(0.006f), $"Toe drift at {t}s");
                        previous[k] = point;
                    }
                }
            }
            finally { Object.DestroyImmediate(hunter); }
        }

        [Test] public void HunterProwlKeepsTheCrouchedPoseAcrossTheLoop()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLevelTools.Root + "/Prefabs/Hunter.prefab");
            var hunter = Object.Instantiate(prefab);
            try
            {
                var avatar = hunter.GetComponentInChildren<HunterAvatar>();
                var animator = avatar.animator;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                animator.SetFloat(HunterAvatar.CadenceId, 1);
                var bones = animator.GetComponentsInChildren<Transform>();
                var spine = bones.First(t => t.name == "spine");
                animator.Play(HunterAvatar.Locomotion, 0, 0);
                animator.Update(0);
                float standing = spine.position.y;
                foreach (float move in new[] { 0f, 0.5f, 1f })
                {
                    animator.SetFloat(HunterAvatar.MoveId, move);
                    animator.Play(HunterAvatar.Prowl, 0, 0);
                    animator.Update(0);
                    Assert.That(spine.position.y, Is.LessThan(standing - 0.1f));
                    var first = bones.Select(t => t.position).ToArray();
                    animator.Play(HunterAvatar.Prowl, 0, 0.9999f);
                    animator.Update(0);
                    float gap = bones.Select((t, i) => Vector3.Distance(first[i], t.position)).Max();
                    Assert.That(gap, Is.LessThan(0.01f), $"Move = {move}");
                }
                var walk = animator.runtimeAnimatorController.animationClips.Single(c => c.name == HunterAvatar.Prowl);
                float measured = CharacterModels.FootSpeed(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModels.HunterModelPath),
                    walk, animator.transform.localScale.x);
                Assert.That(avatar.prowlClipSpeed, Is.EqualTo(measured).Within(0.01f));
            }
            finally { Object.DestroyImmediate(hunter); }
        }

        [Test] public void CharacterPrefabsUseTheAuthoredFbxAndHunterAnimation()
        {
            var tayModel = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModels.TayRigPath);
            var hunterModel = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModels.HunterModelPath);
            Assert.That(tayModel, Is.Not.Null);
            Assert.That(hunterModel, Is.Not.Null);
            Assert.That(tayModel.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.GreaterThan(0));
            Assert.That(hunterModel.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.GreaterThan(0));
            var tay = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLevelTools.Root + "/Prefabs/TAY.prefab");
            var hunter = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeLevelTools.Root + "/Prefabs/Hunter.prefab");
            var tayDriver = tay.GetComponentInChildren<TayAnimator>(true);
            var hunterAvatar = hunter.GetComponentInChildren<HunterAvatar>(true);
            Assert.That(tayDriver, Is.Not.Null);
            Assert.That(tay.GetComponentInChildren<TayAvatar>(true), Is.Null, "The rigged model replaces the procedural fallback.");
            Assert.That(hunterAvatar, Is.Not.Null);
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(tayDriver.animator.gameObject), Is.EqualTo(tayModel));
            Assert.That(tayDriver.animator.avatar, Is.Not.Null);
            Assert.That(tayDriver.animator.avatar.isHuman, Is.True);
            Assert.That(tayDriver.animator.applyRootMotion, Is.False);
            var tayController = tayDriver.animator.runtimeAnimatorController as AnimatorController;
            Assert.That(tayController, Is.EqualTo(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterModels.TayControllerPath)));
            Assert.That(tayController.layers.Length, Is.EqualTo(3));
            foreach (var state in new[] { TayAnimator.Locomotion, TayAnimator.Crouch, TayAnimator.JumpAir, TayAnimator.Land, TayAnimator.StandUp })
                Assert.That(tayController.layers[0].stateMachine.states.Any(s => s.state.name == state), Is.True, state);
            foreach (var layer in new[] { TayAnimator.FullLayer, TayAnimator.UpperLayer })
                foreach (var state in new[] { TayAnimator.Empty, "PickLow", "PickHigh", "OpenDoor", "PushButton", "PlaceMine", TayAnimator.Unlock })
                    Assert.That(tayController.layers[layer].stateMachine.states.Any(s => s.state.name == state && (s.state.motion != null || state == TayAnimator.Empty)),
                        Is.True, $"layer {layer} {state}");
            Assert.That(tayController.layers[TayAnimator.UpperLayer].avatarMask, Is.Not.Null);
            foreach (var clip in tayController.animationClips)
                Assert.That(clip.humanMotion, Is.True, clip.name);
            var animator = hunterAvatar.animator;
            Assert.That(animator, Is.Not.Null);
            Assert.That(animator.applyRootMotion, Is.False);
            Assert.That(animator.avatar, Is.Not.Null);
            Assert.That(animator.runtimeAnimatorController, Is.EqualTo(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterModels.HunterControllerPath)));
            foreach (string name in new[] { "Idle", "Walk", "Run" })
            {
                var clip = animator.runtimeAnimatorController.animationClips.First(c => c.name == name);
                Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo(CharacterModels.HunterModelPath));
                Assert.That(clip.isLooping, Is.True);
            }
            foreach (string name in new[] { HunterAvatar.Prowl, HunterAvatar.LookLow, HunterAvatar.Expose, HunterAvatar.Smash, HunterAvatar.Stunned, HunterAvatar.Capture })
                Assert.That(animator.runtimeAnimatorController is AnimatorController c && c.layers[0].stateMachine.states.Any(s => s.state.name == name), Is.True, name);
            // Ở nhịp gốc, toe.L / toe.R của clip Run lùi khoảng 2,54 m/s khi chạm sàn.
            Assert.That(hunterAvatar.runClipSpeed, Is.EqualTo(2.54f).Within(0.10f));
        }

        [TestCase(OfficeLevelTools.ScenePath)] [TestCase(OfficeLevelTools.SandboxPath)]
        public void AuthoredScenesHaveRequiredReferencesAndReachableObjectives(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            // Cô lập NavMesh: chỉ dữ liệu của scene đang kiểm tra được truy vấn, không lẫn với scene khác đang mở.
            var others = Unity.AI.Navigation.NavMeshSurface.activeSurfaces.Where(s => s.gameObject.scene != scene).ToList();
            foreach (var surface in others) surface.RemoveData();
            try
            {
                var level = OfficeLevelTools.Components<LevelManager>(scene).Single();
                if (level.navigation.isActiveAndEnabled) level.navigation.AddData();
                Assert.That(level.game.level, Is.SameAs(level));
                Assert.That(level.player, Is.Not.Null);
                Assert.That(level.hunter.level, Is.SameAs(level));
                Assert.That(level.cameraView.player, Is.SameAs(level.player));
                Assert.That(level.navigation.navMeshData, Is.Not.Null);
                var devices = level.GetComponent<DeviceEffects>();
                Assert.That(devices, Is.Not.Null);
                Assert.That(devices.emp.model.transform.Find("Bay"), Is.Not.Null);
                Assert.That(devices.grenadeModel.Find("Body"), Is.Not.Null);
                Assert.That(devices.decoyDisc, Is.Not.Null);
                foreach (var effect in new[] { devices.emp, devices.stun, devices.smoke, devices.decoy })
                {
                    Assert.That(effect.model, Is.Not.Null);
                    Assert.That(effect.clip, Is.Not.Null);
                }
                var data = level.interactions.OfType<DataPickup>().ToArray();
                Assert.That(data.Length, Is.EqualTo(level.rules.requiredData));
                Assert.That(data.Select(item => item.dataId).Distinct().Count(), Is.EqualTo(data.Length));
                Assert.That(data.All(item => !string.IsNullOrWhiteSpace(item.dataId)), Is.True);
                Assert.That(level.interactions, Does.Contain(level.relay));
                Assert.That(level.interactions, Does.Contain(level.exit));
                Assert.That(level.exit.passage, Is.Not.Null);
                Assert.That(level.waypoints.Length, Is.GreaterThanOrEqualTo(2));
                Assert.That(NavMesh.SamplePosition(level.playerSpawn.position, out var start, 1.25f, NavMesh.AllAreas), Is.True);
                foreach (var target in data.Select(item => item.transform).Append(level.relay.transform).Append(level.exit.transform).Append(level.hunterSpawn))
                {
                    Assert.That(NavMesh.SamplePosition(target.position, out var end, 1.5f, NavMesh.AllAreas), Is.True, target.name);
                    var route = new NavMeshPath();
                    Assert.That(NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, route), Is.True, target.name);
                    Assert.That(route.status, Is.EqualTo(NavMeshPathStatus.PathComplete), target.name);
                }
                if (path == OfficeLevelTools.ScenePath)
                {
                    Assert.That(OfficeLevelTools.Components<Transform>(scene).Any(t =>
                        AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)) ==
                        "Assets/_ProjectECHO/Art/Environments/Office/Map office (Tong hop).fbx"), Is.True);
                    Assert.That(OfficeLevelTools.Components<MeshCollider>(scene).Count(), Is.GreaterThan(0));
                    Assert.That(OfficeLevelTools.Components<DataRelay>(scene).Count(), Is.EqualTo(1));
                    var lobby = OfficeLevelTools.Components<Transform>(scene).Single(t => t.name == OfficeProps.LobbyConsole);
                    var original = OfficeLevelTools.Components<Transform>(scene).Single(t => t.name == OfficeLook.RelaySource);
                    Assert.That(original.gameObject.activeInHierarchy, Is.False);
                    var center = original.GetComponent<Renderer>().bounds.center;
                    Assert.That(Vector3.ProjectOnPlane(lobby.position - center, Vector3.up).magnitude, Is.LessThan(0.01f));
                    Assert.That(lobby.GetComponentsInChildren<Interactable>(), Is.Empty);
                    Assert.That(lobby.GetComponent<BoxCollider>().enabled, Is.True);
                    var parts = lobby.GetComponentsInChildren<MeshFilter>();
                    Assert.That(parts.Length, Is.EqualTo(5));
                    foreach (var part in parts)
                    {
                        Assert.That(part.sharedMesh.name, Is.EqualTo("Relay " + part.name));
                        Assert.That(part.GetComponent<Renderer>().sharedMaterial, Is.Not.Null);
                    }
                    var panel = level.relay.transform;
                    var pose = OfficeLevelTools.Layout(OfficeLevelTools.Office).relay;
                    Assert.That(Vector3.Distance(panel.position, pose.position + Vector3.up * 0.02f), Is.LessThan(0.01f));
                    Assert.That(Quaternion.Angle(panel.rotation, pose.Rotation), Is.LessThan(0.1f));
                    Assert.That(level.rules.relayLocation, Does.Contain("phòng server"));
                    Assert.That(level.rules.exitLocation, Does.Contain("laser"));
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                foreach (var surface in others) if (surface != null && surface.isActiveAndEnabled) surface.AddData();
            }
        }

        // GDD 4.4.3, 4.5.4: ở Office, 3 trong 6 gói dữ liệu nằm trong Ngăn kéo / Hộp lưu trữ / Tủ đồ; vật chứa không chồng nội thất,
        // TAY đứng trên NavMesh trước vật chứa trong tầm tương tác và đi tới được từ điểm xuất phát.
        [Test] public void OfficeContainersHoldDataClearOfFurnitureAndReachable()
        {
            var scene = EditorSceneManager.OpenScene(OfficeLevelTools.ScenePath, OpenSceneMode.Additive);
            var others = Unity.AI.Navigation.NavMeshSurface.activeSurfaces.Where(s => s.gameObject.scene != scene).ToList();
            foreach (var surface in others) surface.RemoveData();
            try
            {
                var level = OfficeLevelTools.Components<LevelManager>(scene).Single();
                if (level.navigation.isActiveAndEnabled) level.navigation.AddData();
                Physics.SyncTransforms();
                var boxes = OfficeLevelTools.Components<ContainerInteractable>(scene).ToArray();
                Assert.That(boxes.Select(b => b.kind), Is.EquivalentTo(new[] { ContainerKind.Drawer, ContainerKind.Container, ContainerKind.Locker }));
                var map = OfficeLevelTools.Components<Transform>(scene).First(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                    AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)).EndsWith("Map office (Tong hop).fbx"));
                var furniture = map.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.bounds.max.y > 0.05f && r.bounds.size.y < 3.5f).ToArray();
                Assert.That(NavMesh.SamplePosition(level.playerSpawn.position, out var start, 1.25f, NavMesh.AllAreas), Is.True);
                foreach (var box in boxes)
                {
                    var pickup = box.GetComponentInChildren<DataPickup>(true);
                    Assert.That(pickup, Is.Not.Null, box.name);
                    Assert.That(pickup.Container, Is.SameAs(box), box.name);
                    Assert.That(level.interactions, Does.Contain(box), box.name);
                    Assert.That(level.interactions, Does.Contain(pickup), box.name);
                    var own = box.GetComponentsInChildren<Collider>(true);
                    var shell = own.Select(c => c.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    var blockers = Physics.OverlapBox(shell.center, shell.extents - Vector3.one * 0.01f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                        .Where(c => !own.Contains(c)).Select(c => c.name).ToArray();
                    Assert.That(blockers, Is.Empty, $"{box.name} chồng collider.");
                    var body = box.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    body.size -= Vector3.one * 0.04f;
                    Assert.That(furniture.Where(r => r.bounds.Intersects(body)).Select(r => r.name), Is.Empty, $"{box.name} chồng nội thất.");
                    Vector3 front = box.transform.position + box.transform.forward * 0.85f;
                    Assert.That(NavMesh.SamplePosition(front, out var stand, 0.6f, NavMesh.AllAreas), Is.True, $"{box.name}: trước vật chứa phải đi được.");
                    Assert.That(Vector3.Distance(stand.position + Vector3.up * 1.1f, box.Point), Is.LessThan(level.player.tuning.interactionRange), box.name);
                    var route = new NavMeshPath();
                    Assert.That(NavMesh.CalculatePath(start.position, stand.position, NavMesh.AllAreas, route) && route.status == NavMeshPathStatus.PathComplete,
                        Is.True, $"{box.name}: có đường từ điểm xuất phát.");
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                foreach (var surface in others) if (surface != null && surface.isActiveAndEnabled) surface.AddData();
            }
        }

        // GDD 2.2.2, 4.5.5: Office có một chỗ nấp kiểu Nằm sau sofa sảnh. Thân TAY nằm vừa khe, không điểm NavMesh nào trong tầm nhìn
        // xa nhất của Hunter (kể cả khi đèn pin bật) thấy được mắt TAY lúc nằm, lối vào đi được từ điểm xuất phát
        // và Hunter đứng ở lối vào vẫn kiểm tra được chỗ nấp (HunterBrain.CheckLongHide).
        [Test] public void OfficeProneHideSpotKeepsTayOutOfSightBehindTheLobbySofa()
        {
            var scene = EditorSceneManager.OpenScene(OfficeLevelTools.ScenePath, OpenSceneMode.Additive);
            var others = Unity.AI.Navigation.NavMeshSurface.activeSurfaces.Where(s => s.gameObject.scene != scene).ToList();
            foreach (var surface in others) surface.RemoveData();
            try
            {
                var level = OfficeLevelTools.Components<LevelManager>(scene).Single();
                if (level.navigation.isActiveAndEnabled) level.navigation.AddData();
                Physics.SyncTransforms();
                var spots = OfficeLevelTools.Components<HideSpot>(scene).Where(s => s.prone).ToArray();
                Assert.That(spots, Has.Length.EqualTo(1));
                var spot = spots[0];
                Assert.That(spot.absolute, Is.False);
                Assert.That(level.interactions, Does.Contain(spot));
                var tuning = level.player.tuning;
                var profile = level.hunter.profile;
                int mask = profile.obstructionMask & level.worldMask;
                Vector3 inside = spot.inside.position, along = spot.inside.forward;

                // Thân nằm dài ~1,5 m theo hướng inside, rộng ~0,4 m; capsule CharacterController lúc nằm cũng không chồng vật nào.
                var body = Physics.OverlapCapsule(inside - along * 0.55f + Vector3.up * 0.3f, inside + along * 0.55f + Vector3.up * 0.3f, 0.2f,
                    ~0, QueryTriggerInteraction.Ignore).Select(c => c.name).ToArray();
                Assert.That(body, Is.Empty, "Thân TAY lúc nằm chồng vật cản.");
                float radius = level.player.GetComponent<CharacterController>().radius;
                var motor = Physics.OverlapCapsule(inside + Vector3.up * (radius + 0.03f), inside + Vector3.up * (tuning.proneHeight - radius), radius,
                    ~0, QueryTriggerInteraction.Ignore).Select(c => c.name).ToArray();
                Assert.That(motor, Is.Empty, "Capsule TAY lúc nằm chồng vật cản.");
                Assert.That(Physics.Raycast(inside + Vector3.up * 0.5f, Vector3.down, out var floor, 1, ~0, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(inside.y - floor.point.y, Is.InRange(-0.01f, 0.02f), "Điểm nằm đặt sát mặt sàn.");

                Vector3 eye = inside + Vector3.up * (tuning.proneHeight - 0.22f); // PlayerController.Eye lúc nằm
                float range = Mathf.Max(profile.patrol.sight, profile.search.sight, profile.hunt.sight, profile.lockdown.sight) * profile.lightSightMultiplier;
                var seenFrom = new System.Collections.Generic.List<Vector3>();
                for (float x = -range; x <= range; x += 0.5f)
                    for (float z = -range; z <= range; z += 0.5f)
                    {
                        if (x * x + z * z > range * range) continue;
                        if (!NavMesh.SamplePosition(inside + new Vector3(x, 0, z), out var hit, 0.25f, NavMesh.AllAreas)) continue;
                        if (HunterPerception.IsClear(hit.position + Vector3.up * profile.eyeHeight, eye, mask)) seenFrom.Add(hit.position);
                    }
                Assert.That(seenFrom, Is.Empty, "Hunter thấy TAY đang nằm từ các điểm này.");

                Assert.That(NavMesh.SamplePosition(level.playerSpawn.position, out var start, 1.25f, NavMesh.AllAreas), Is.True);
                Assert.That(NavMesh.SamplePosition(spot.outside.position, out var entry, 0.3f, NavMesh.AllAreas), Is.True, "Lối vào chỗ nấp phải đi được.");
                var route = new NavMeshPath();
                Assert.That(NavMesh.CalculatePath(start.position, entry.position, NavMesh.AllAreas, route) && route.status == NavMeshPathStatus.PathComplete,
                    Is.True, "Có đường từ điểm xuất phát tới lối vào.");
                Assert.That(Vector3.Distance(entry.position, spot.outside.position), Is.LessThan(profile.captureRange), "Hunter tới được tầm kiểm tra chỗ nấp.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                foreach (var surface in others) if (surface != null && surface.isActiveAndEnabled) surface.AddData();
            }
        }

        // GDD 4.4.2: 5 nhóm vật phẩm nhiệm vụ. Lore tạm có cấu trúc cho tới khi có nội dung chính thức.
        [TestCase("Office_Level01_Layout")] [TestCase("Blockout_Sandbox_Layout")]
        public void LayoutMissionDataCoversAllFiveCategoriesWithLore(string asset)
        {
            var layout = AssetDatabase.LoadAssetAtPath<LevelLayout>(OfficeLevelTools.Root + "/Settings/" + asset + ".asset");
            Assert.That(layout, Is.Not.Null);
            Assert.That(layout.data.Length, Is.EqualTo(6));
            Assert.That(layout.data.Select(point => point.id).Distinct().Count(), Is.EqualTo(6));
            Assert.That(layout.data.Select(point => point.category).Distinct().Count(), Is.EqualTo(5));
            foreach (var point in layout.data)
            {
                Assert.That(Enum.IsDefined(typeof(MissionDataType), point.category), point.id);
                Assert.That(point.displayName, Is.EqualTo(DataPickup.CategoryName(point.category)), point.id);
                Assert.That(point.loreTitle, Does.StartWith(DataPickup.CategoryTitle(point.category)), point.id);
                Assert.That(point.logSnippet, Is.Not.Empty, point.id);
            }
        }

        [Test] public void PlaceholderLoreUsesTheGddPurposeOfEachCategory()
        {
            foreach (MissionDataType type in Enum.GetValues(typeof(MissionDataType)))
            {
                Assert.That(DataPickup.PlaceholderSnippet(type), Does.StartWith(DataPickup.PlaceholderTag));
                Assert.That(DataPickup.PlaceholderSnippet(type), Does.EndWith(DataPickup.CategoryPurpose(type)));
                Assert.That(DataPickup.PlaceholderTitle(type, 3), Is.EqualTo(DataPickup.CategoryTitle(type) + " #03"));
                // Người chơi không thấy nhãn nội bộ, chỉ thấy mô tả theo GDD 4.4.2.
                Assert.That(DataPickup.PlayerFacing(DataPickup.PlaceholderSnippet(type)), Is.EqualTo(DataPickup.CategoryPurpose(type)));
            }
            Assert.That(DataPickup.PlayerFacing("Nội dung chính thức"), Is.EqualTo("Nội dung chính thức"));
            Assert.That(DataPickup.PlayerFacing(null), Is.Null);
        }

        [Test] public void DoorRequiresActiveInteractionAndCannotOpenWhileLocked()
        {
            var node = new GameObject("Door test");
            try
            {
                var door = node.AddComponent<OfficeDoor>();
                door.startsOpen = false;
                door.ResetRun();
                door.RequestHunterOpen(1);
                Assert.That(door.IsOpen, Is.False);
                door.RequestHunterOpen(0); // Paused: wall-clock time is irrelevant.
                Assert.That(door.IsOpen, Is.False);
                door.CancelHunterOpen();
                door.RequestHunterOpen(2);
                Assert.That(door.IsOpen, Is.False);
                door.locked = true;
                Assert.That(door.RequestHunterOpen(10), Is.False);
                Assert.That(door.IsOpen, Is.False);
                door.locked = false;
                door.RequestHunterOpen(1);
                Assert.That(door.IsOpen, Is.True);
            }
            finally { Object.DestroyImmediate(node); }
        }

        [Test] public void SightRespectsFovAndSolidObstruction()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.position = new Vector3(0, 1, 2);
                Physics.SyncTransforms();
                Vector3 eye = Vector3.up;
                Assert.That(HunterPerception.HasSight(eye, Vector3.forward, eye + Vector3.forward * 4, 8, 90, 1), Is.False);
                Assert.That(HunterPerception.HasSight(eye, Vector3.forward, eye + Vector3.right * 4, 8, 90, 1), Is.False);
                Assert.That(HunterPerception.HasSight(eye, Vector3.forward, eye + Vector3.forward, 8, 90, 1), Is.True);
            }
            finally { Object.DestroyImmediate(wall); }
        }
    }
}
