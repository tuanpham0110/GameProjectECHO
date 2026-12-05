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
            player.Perform(TayGesture.Throw);
            Assert.That(driver.Action, Is.Null, "No ThrowItem clip exists; nothing may play.");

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

        [UnityTest] public IEnumerator HunterGaitFollowsSpeedAndStateClips()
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
            yield return Frames(1.2f, d => hunter.transform.position += Vector3.forward * (3 * d));
            Assert.That(avatar.animator.GetFloat(HunterAvatar.MoveId), Is.GreaterThan(1.5f), "Patrol speed 3 m/s is above the walk clip's foot speed.");
            float cadence = avatar.animator.GetFloat(HunterAvatar.CadenceId);
            Assert.That(cadence, Is.InRange(avatar.cadenceRange.x, avatar.cadenceRange.y));
        }
    }
}
#endif
