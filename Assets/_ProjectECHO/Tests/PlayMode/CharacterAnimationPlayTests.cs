#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectEcho.Tests
{
    /// <summary>Animator của prefab TAY/Hunter thật khi chạy: trạng thái, lớp cử chỉ, chân không xuyên sàn, nhảy không cộng độ cao clip.</summary>
    public sealed class CharacterAnimationPlayTests
    {
        private const string TayPrefab = "Assets/_ProjectECHO/Prefabs/TAY.prefab", HunterPrefab = "Assets/_ProjectECHO/Prefabs/Hunter.prefab";
        private GameObject holder, floor;

        [SetUp] public void SetUp()
        {
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -0.5f, 0);
            floor.transform.localScale = new Vector3(60, 1, 60);
            holder = new GameObject("Animation fixture");
            holder.SetActive(false);
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(holder);
            Object.DestroyImmediate(floor);
        }

        private PlayerController SpawnTay()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(TayPrefab);
            var tay = Object.Instantiate(prefab, holder.transform);
            tay.transform.position = Vector3.zero;
            holder.SetActive(true);
            Physics.SyncTransforms();
            return tay.GetComponent<PlayerController>();
        }

        private static IEnumerator Frames(float seconds, System.Action<float> step = null)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                step?.Invoke(Time.deltaTime);
                yield return null;
            }
        }

        private static float HipsAboveFeet(TayAnimator driver) =>
            driver.animator.GetBoneTransform(HumanBodyBones.Hips).position.y - driver.player.transform.position.y;

        [UnityTest] public IEnumerator TayLocomotionCrouchAndJumpUseRigWithoutDoublingJumpHeight()
        {
            var player = SpawnTay();
            var driver = player.GetComponentInChildren<TayAnimator>();
            Assert.That(driver, Is.Not.Null);
            Assert.That(driver.animator.isHuman, Is.True);
            yield return Frames(0.3f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(player.Grounded, Is.True);
            float standing = HipsAboveFeet(driver);
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.Locomotion));
            Assert.That(standing, Is.InRange(0.45f, 0.9f), "Hip height of the 1.5 m rig while idle.");

            yield return Frames(1f, d => player.ApplyMovement(new Vector3(0, -1, 3.5f) * d));
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.Locomotion));
            Assert.That(driver.animator.GetFloat(TayAnimator.SpeedId), Is.InRange(3f, 4f));
            Assert.That(driver.animator.GetFloat(TayAnimator.CadenceId), Is.InRange(1.2f, 1.5f), "Run clip sped up to match 3.5 m/s.");

            var motor = player.GetComponent<CharacterController>();
            float stand = motor.height;
            motor.height = player.tuning.crouchHeight;
            yield return Frames(0.6f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.Crouch));
            Assert.That(HipsAboveFeet(driver), Is.LessThan(standing - 0.1f), "Crouch clip lowers the hips.");
            motor.height = stand;
            yield return Frames(0.2f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.StandUp));
            yield return Frames(1.2f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.Locomotion));

            // Bay lên 0,6 s: clip JumpAir tự nâng hông ~1 m; RootMotionSink phải bỏ phần đó, hông chỉ còn trong tầm thân người.
            float highest = 0;
            yield return Frames(0.6f, d =>
            {
                player.ApplyMovement(Vector3.up * (2.5f * d));
                highest = Mathf.Max(highest, HipsAboveFeet(driver));
            });
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.JumpAir));
            Assert.That(highest, Is.LessThan(standing + 0.35f), "Jump clip height must not stack on the physical jump.");
            yield return Frames(1.5f, d => player.ApplyMovement(Vector3.down * (6 * d)));
            Assert.That(player.Grounded, Is.True);
            Assert.That(new[] { TayAnimator.Land, TayAnimator.Locomotion }, Does.Contain(driver.BaseState));
        }

        [UnityTest] public IEnumerator TayGesturesPlayOnceAndUnlockLoopsWhileHolding()
        {
            var player = SpawnTay();
            var driver = player.GetComponentInChildren<TayAnimator>();
            yield return Frames(0.3f, d => player.ApplyMovement(Vector3.down * d));
            foreach (var gesture in new[] { TayGesture.PickLow, TayGesture.PickHigh, TayGesture.OpenDoor, TayGesture.PushButton, TayGesture.PlaceMine })
            {
                player.Perform(gesture);
                Assert.That(driver.Action, Is.Not.Null, gesture.ToString());
                yield return Frames(0.3f, d => player.ApplyMovement(Vector3.down * d));
                Assert.That(driver.animator.GetLayerWeight(TayAnimator.FullLayer), Is.GreaterThan(0.5f), $"{gesture}: standing still uses the full-body layer.");
                yield return Frames(2.2f, d => player.ApplyMovement(Vector3.down * d));
                Assert.That(driver.Action, Is.Null, $"{gesture} must end on its own.");
            }
            var hand = driver.animator.GetBoneTransform(HumanBodyBones.RightHand);
            var shoulder = driver.animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rest = player.transform.InverseTransformPoint(hand.position);
            player.Perform(TayGesture.Throw);
            yield return Frames(0.27f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(Vector3.Dot(hand.position - shoulder.position, player.transform.forward), Is.GreaterThan(0.25f));
            Assert.That(driver.Action, Is.Null, "Throw must leave the full-body action layer free.");
            yield return Frames(0.5f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(Vector3.Distance(player.transform.InverseTransformPoint(hand.position), rest), Is.LessThan(0.15f));

            player.SetWorking(true);
            yield return Frames(2.5f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(driver.Action, Is.EqualTo(TayAnimator.Unlock));
            player.SetWorking(false);
            yield return Frames(0.5f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(driver.Action, Is.Null);

            player.Perform(TayGesture.PickHigh);
            yield return Frames(0.4f, d => player.ApplyMovement(new Vector3(0, -1, 3.5f) * d));
            Assert.That(driver.animator.GetLayerWeight(TayAnimator.UpperLayer), Is.GreaterThan(driver.animator.GetLayerWeight(TayAnimator.FullLayer)),
                "While moving only the upper body plays the gesture.");
        }

        [UnityTest] public IEnumerator HunterWalkCadenceMatchesEarlyChaseSpeedsWithoutSwitchingToRun()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(HunterPrefab);
            var hunter = Object.Instantiate(prefab, holder.transform);
            hunter.GetComponent<HunterBrain>().enabled = false;
            hunter.GetComponent<NavMeshAgent>().enabled = false;
            var avatar = hunter.GetComponentInChildren<HunterAvatar>();
            holder.SetActive(true);
            yield return Frames(0.4f);
            Assert.That(avatar.BaseState, Is.EqualTo(HunterAvatar.Locomotion));
            Assert.That(avatar.animator.GetFloat(HunterAvatar.MoveId), Is.LessThan(0.2f));
            var profile = hunter.GetComponent<HunterBrain>().profile;
            var tuning = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/_ProjectECHO/Settings/TAY_Tuning.asset");
            foreach (float speed in new[] { profile.patrol.ChaseSpeed(tuning, false), profile.search.ChaseSpeed(tuning, false) })
            {
                yield return Frames(1.2f, d => hunter.transform.position += Vector3.forward * (speed * d));
                Assert.That(avatar.animator.GetFloat(HunterAvatar.MoveId), Is.EqualTo(HunterAvatar.FastWalkMove).Within(0.05f));
                float cadence = avatar.animator.GetFloat(HunterAvatar.CadenceId);
                Assert.That(cadence, Is.InRange(0.95f, 1.3f));
                Assert.That(avatar.animator.GetCurrentAnimatorClipInfo(0), Has.Some.Matches<AnimatorClipInfo>(c => c.clip.name == "FastWalk" && c.weight > 0.95f));
                Assert.That(cadence * HunterAvatar.FastWalkSpeed, Is.EqualTo(speed).Within(0.1f));
            }
        }

        private static void SetHunterState(HunterBrain brain, HunterState state) =>
            typeof(HunterBrain).GetProperty(nameof(HunterBrain.Current)).SetValue(brain, state);

        [UnityTest] public IEnumerator HunterActionStatesUseTheirClipsAndFallBackToProceduralPoseWithoutClips()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(HunterPrefab);
            var hunter = Object.Instantiate(prefab, holder.transform);
            var brain = hunter.GetComponent<HunterBrain>();
            brain.enabled = false;
            hunter.GetComponent<NavMeshAgent>().enabled = false;
            var avatar = hunter.GetComponentInChildren<HunterAvatar>();
            holder.SetActive(true);
            yield return Frames(0.3f);
            foreach (var (state, clip) in new[]
                     {
                         (HunterState.Stunned, HunterAvatar.Stunned), (HunterState.Capture, HunterAvatar.Capture),
                         (HunterState.Search, HunterAvatar.LookLow), (HunterState.Ambush, HunterAvatar.Prowl),
                         (HunterState.Patrol, HunterAvatar.Locomotion)
                     })
            {
                SetHunterState(brain, state);
                yield return Frames(0.5f);
                Assert.That(avatar.BaseState, Is.EqualTo(clip), state.ToString());
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(0, avatar.transform.localEulerAngles.x)), Is.LessThan(1),
                    $"{state}: có clip thì không chồng thêm tư thế thủ tục.");
            }

            // Controller không có clip hành động: giữ Locomotion, dùng tư thế thủ tục (gục khi choáng, lao tới khi bắt).
            avatar.animator.runtimeAnimatorController = null;
            SetHunterState(brain, HunterState.Stunned);
            yield return Frames(0.6f);
            Assert.That(avatar.BaseState, Is.EqualTo(HunterAvatar.Locomotion));
            Assert.That(Mathf.DeltaAngle(0, avatar.transform.localEulerAngles.x), Is.GreaterThan(10), "Thiếu clip choáng: gục người.");
            SetHunterState(brain, HunterState.Capture);
            yield return Frames(0.6f);
            Assert.That(avatar.transform.localPosition.z, Is.GreaterThan(0.1f), "Thiếu clip bắt giữ: lao người tới.");
        }

        [UnityTest] public IEnumerator TayWithoutGestureClipsKeepsLocomotionInsteadOfHanging()
        {
            var player = SpawnTay();
            var driver = player.GetComponentInChildren<TayAnimator>();
            // Rig chỉ có dáng di chuyển, chưa có clip cử chỉ.
            var controller = new UnityEditor.Animations.AnimatorController { name = "Locomotion only" };
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Cadence", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            foreach (var layer in new[] { "Base", "Full body", "Upper body" }) controller.AddLayer(layer);
            var layers = controller.layers;
            foreach (var name in new[] { TayAnimator.Locomotion, TayAnimator.Crouch, TayAnimator.JumpAir, TayAnimator.Land, TayAnimator.StandUp })
                layers[0].stateMachine.AddState(name);
            layers[TayAnimator.FullLayer].stateMachine.AddState(TayAnimator.Empty);
            layers[TayAnimator.UpperLayer].stateMachine.AddState(TayAnimator.Empty);
            try
            {
                driver.animator.runtimeAnimatorController = controller;
                yield return Frames(0.3f, d => player.ApplyMovement(Vector3.down * d));
                player.Perform(TayGesture.PickLow);
                Assert.That(driver.Action, Is.Null, "Không có clip PickLow thì không phát.");
                player.SetWorking(true);
                yield return Frames(0.4f, d => player.ApplyMovement(Vector3.down * d));
                Assert.That(driver.Action, Is.Null, "Không có clip Unlock thì không treo lớp toàn thân.");
                Assert.That(driver.animator.GetLayerWeight(TayAnimator.FullLayer), Is.LessThan(0.01f));
                Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.Locomotion));
                player.SetWorking(false);
            }
            finally { Object.Destroy(controller); }
        }

        /// <summary>Điểm thấp nhất của mesh TAY (nướng từ SkinnedMeshRenderer) so với gốc nhân vật.</summary>
        private static float LowestVertex(GameObject tay)
        {
            float min = float.MaxValue;
            foreach (var skin in tay.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                foreach (var vertex in mesh.vertices) min = Mathf.Min(min, skin.transform.TransformPoint(vertex).y);
                Object.Destroy(mesh);
            }
            return min - tay.transform.position.y;
        }

        /// <summary>Khung bao mesh TAY (nướng từ SkinnedMeshRenderer) trong hệ trục của gốc nhân vật.</summary>
        internal static Bounds LocalMeshBounds(GameObject tay)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var skin in tay.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                foreach (var vertex in mesh.vertices)
                {
                    var local = tay.transform.InverseTransformPoint(skin.transform.TransformPoint(vertex));
                    if (first) bounds = new Bounds(local, Vector3.zero);
                    else bounds.Encapsulate(local);
                    first = false;
                }
                Object.Destroy(mesh);
            }
            return bounds;
        }

        private static void SetHideState(PlayerController player, HideSpot spot, float remaining, bool exiting)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(PlayerController).GetField("hiding", flags).SetValue(player, spot);
            typeof(PlayerController).GetField("hideRemaining", flags).SetValue(player, remaining);
            typeof(PlayerController).GetField("exitingHide", flags).SetValue(player, exiting);
        }

        // GDD 2.2.2, 4.1.9: chưa có clip Prone nên khi đã vào chỗ nấp kiểu Nằm, TAY nằm sấp bằng tư thế thủ tục: sát sàn, không cao hơn
        // capsule lúc nằm (0,7 m), thân gọn trong khe 0,89 m sau sofa Office. Lúc ra thì về dáng cúi rồi đứng lên.
        [UnityTest] public IEnumerator TayLiesFlatInAProneHideSpotAndGetsUpToLeave()
        {
            var player = SpawnTay();
            var driver = player.GetComponentInChildren<TayAnimator>();
            yield return Frames(0.3f, d => player.ApplyMovement(Vector3.down * d));
            var spot = new GameObject("Prone spot").AddComponent<HideSpot>();
            spot.transform.SetParent(holder.transform);
            spot.prone = true;

            SetHideState(player, spot, 0.5f, false);
            Assert.That(player.IsLyingHidden, Is.False, "Đang vào chỗ nấp: chưa nằm.");
            yield return Frames(0.3f);
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.Crouch));

            SetHideState(player, spot, 0, false);
            Assert.That(player.IsLyingHidden, Is.True);
            yield return Frames(1.2f);
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.Locomotion), "Nằm dùng dáng đứng yên ngả ra, không dùng clip cúi.");
            Assert.That(Vector3.Angle(driver.transform.up, player.transform.forward), Is.LessThan(3), "Thân nằm dọc hướng chỗ nấp.");
            Assert.That(driver.animator.GetFloat(TayAnimator.CadenceId), Is.EqualTo(1.5f).Within(0.01f));
            Vector3 Bone(HumanBodyBones bone) => player.transform.InverseTransformPoint(driver.animator.GetBoneTransform(bone).position);
            Assert.That(Bone(HumanBodyBones.LeftHand).z, Is.GreaterThan(Bone(HumanBodyBones.LeftLowerArm).z + 0.1f));
            Assert.That(Bone(HumanBodyBones.RightHand).z, Is.GreaterThan(Bone(HumanBodyBones.RightLowerArm).z + 0.1f));
            var lying = LocalMeshBounds(player.gameObject);
            Assert.That(lying.min.y, Is.GreaterThan(-0.03f), "Không xuyên sàn.");
            Assert.That(lying.max.y, Is.LessThan(player.tuning.proneHeight), "Không cao hơn capsule TAY lúc nằm.");
            Assert.That(Mathf.Max(-lying.min.x, lying.max.x), Is.LessThan(0.44f), "Bề ngang vừa khe sau sofa.");
            Assert.That(Mathf.Max(-lying.min.z, lying.max.z), Is.LessThan(0.9f), "Thân nằm giữa điểm nấp.");

            SetHideState(player, spot, 0.8f, true);
            for (int i = 0; i < 7; i++)
            {
                yield return Frames(0.09f);
                var bounds = LocalMeshBounds(player.gameObject);
                Assert.That(bounds.min.y, Is.GreaterThan(-0.03f), $"Rời chỗ nấp, mẫu {i}: {bounds}");
                Assert.That(Mathf.Max(-bounds.min.x, bounds.max.x), Is.LessThan(0.44f), $"Rời chỗ nấp, mẫu {i}: {bounds}");
            }
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.Crouch));
            Assert.That(Vector3.Angle(driver.transform.up, player.transform.up), Is.LessThan(8), "Đang ra: ngồi dậy.");
            SetHideState(player, null, 0, false);
            yield return Frames(0.4f, d => player.ApplyMovement(Vector3.down * d));
            Assert.That(driver.BaseState, Is.EqualTo(TayAnimator.StandUp));
            Assert.That(driver.transform.localPosition.magnitude, Is.LessThan(0.03f));
        }

        // Land, PickLow, PickHigh, StandUp tính độ cao gốc theo bàn chân ("Based Upon: Feet"); 5 clip của blend Crouch dùng chung độ bù
        // CharacterModels.CrouchLift. Trước đây chân xuyên sàn: Land 1,7, PickLow 8,4, PickHigh 8,0, StandUp 9,5, Crouch 7,2–9,0 cm.
        // Mọi hướng của Crouch đều được kiểm, để một clip lệch độ bù (TAY tụt khi đổi hướng) cũng bị bắt.
        [UnityTest] public IEnumerator TayGroundedClipsKeepFeetOnTheFloor()
        {
            var player = SpawnTay();
            var driver = player.GetComponentInChildren<TayAnimator>();
            yield return Frames(0.3f, d => player.ApplyMovement(Vector3.down * d));
            driver.enabled = false;
            var animator = driver.animator;
            animator.speed = 0;
            animator.SetFloat(TayAnimator.SpeedId, 0);
            animator.SetLayerWeight(TayAnimator.FullLayer, 0);
            animator.SetLayerWeight(TayAnimator.UpperLayer, 0);
            animator.Play(TayAnimator.Locomotion, 0, 0);
            animator.Update(0);
            yield return null;
            float standing = LowestVertex(player.gameObject);
            var cases = new (string label, string state, int layer, float x, float z, float limit)[]
            {
                (TayAnimator.Land, TayAnimator.Land, 0, 0, 0, 0.03f),
                ("PickLow", "PickLow", TayAnimator.FullLayer, 0, 0, 0.01f),
                ("PlaceMine", "PlaceMine", TayAnimator.FullLayer, 0, 0, 0.01f),
                ("PickHigh", "PickHigh", TayAnimator.FullLayer, 0, 0, 0.03f),
                (TayAnimator.StandUp, TayAnimator.StandUp, 0, 0, 0, 0.02f),
                ("Crouch idle", TayAnimator.Crouch, 0, 0, 0, 0.03f),
                ("Crouch tiến", TayAnimator.Crouch, 0, 0, 1, 0.03f),
                ("Crouch lùi", TayAnimator.Crouch, 0, 0, -1, 0.03f),
                ("Crouch trái", TayAnimator.Crouch, 0, -1, 0, 0.03f),
                ("Crouch phải", TayAnimator.Crouch, 0, 1, 0, 0.03f),
            };
            foreach (var (label, state, layer, x, z, limit) in cases)
            {
                animator.SetLayerWeight(TayAnimator.FullLayer, layer == TayAnimator.FullLayer ? 1 : 0);
                animator.SetFloat(TayAnimator.MoveXId, x);
                animator.SetFloat(TayAnimator.MoveZId, z);
                float lowest = float.MaxValue;
                for (int frame = 0; frame <= 20; frame++)
                {
                    animator.Play(state, layer, frame / 20f);
                    animator.Update(0);
                    yield return null;
                    lowest = Mathf.Min(lowest, LowestVertex(player.gameObject));
                }
                Assert.That(standing - lowest, Is.LessThan(limit), $"{label}: chân không xuyên sàn quá {limit * 100:0} cm so với lúc đứng.");
                Assert.That(lowest - standing, Is.LessThan(0.025f), $"{label}: phải có lúc chân chạm sàn.");
            }
        }
    }
}
#endif
