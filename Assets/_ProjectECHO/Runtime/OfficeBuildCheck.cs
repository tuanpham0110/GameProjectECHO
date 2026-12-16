using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace ProjectEcho
{
    /// <summary>Kiểm tra clip trong bản Windows bằng ProjectECHO.exe -echoVerify. Chỉ dùng hồ sơ tạm.</summary>
    public sealed class OfficeBuildCheck : MonoBehaviour
    {
        private bool failed;
        private float deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SkipSplash()
        {
            if (!Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-echoVerify") >= 0)
                GameplayHud.SplashOverride = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-echoVerify") < 0) return;
            Application.runInBackground = true;
            new GameObject("Office build check").AddComponent<OfficeBuildCheck>();
        }

        private void OnEnable()
        {
            deadline = Time.realtimeSinceStartup + 45;
            Application.logMessageReceived += CheckLog;
        }

        private void OnDisable() => Application.logMessageReceived -= CheckLog;

        private void CheckLog(string message, string trace, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert) failed = true;
        }

        private void Update()
        {
            if (!failed && Time.realtimeSinceStartup < deadline) return;
            Debug.LogError("[verify] FAILED or timed out");
            Application.Quit(1);
        }

        private static void Require(bool success, string description)
        {
            if (!success) throw new InvalidOperationException("[verify] " + description);
            Debug.Log("[verify] OK " + description);
        }

        // Xét chuyển động bên trong FBX, bỏ qua di chuyển của node cha và vật lý đường ném.
        private static int Pose(Transform root)
        {
            var hash = new HashCode();
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
            {
                hash.Add(bone.localPosition);
                hash.Add(bone.localRotation);
                hash.Add(bone.localScale);
                if (!bone.TryGetComponent<SkinnedMeshRenderer>(out var skin) || !skin.sharedMesh) continue;
                for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                    hash.Add(skin.GetBlendShapeWeight(i));
            }
            return hash.ToHashCode();
        }

        // Cửa sổ ẩn có thể không có back buffer. Đọc từ camera để kiểm tra được cả khi chạy nền.
        private static void Snapshot(Camera camera, string file)
        {
            const int width = 1280, height = 720;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = target };
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                File.WriteAllBytes(Path.GetFullPath(file), image.EncodeToPNG());
                Require(Array.Exists(image.GetPixels32(), c => c.r > 40 || c.g > 40 || c.b > 40), file);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
        }

        private static void SnapshotAt(Camera camera, Vector3 eye, Vector3 aim, string file)
        {
            var view = camera.transform;
            view.GetPositionAndRotation(out var position, out var rotation);
            try
            {
                view.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                Snapshot(camera, file);
            }
            finally { view.SetPositionAndRotation(position, rotation); }
        }

        private IEnumerator Start()
        {
            yield return null;
            var game = FindFirstObjectByType<GameManager>();
            game.LoadProfile(new SaveSystem(Path.Combine(Application.temporaryCachePath, "echo-check-" + Guid.NewGuid())));
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            var level = game.level;
            level.hunter.enabled = false;
            var agent = level.hunter.GetComponent<NavMeshAgent>();
            Vector3 origin = level.playerSpawn.position + Vector3.right * 3;
            yield return new WaitForSeconds(2f);
            Require(game.State.Current == GameState.Playing, "Office started");
            var camera = level.GetComponent<CaptureSequence>().output;
            Snapshot(camera, "verify-office.png");
            var panel = level.relay.transform;
            level.player.Teleport(panel.position - panel.forward * 1.6f, panel.rotation);
            yield return new WaitForSeconds(0.6f);
            Snapshot(camera, "verify-server.png");
            level.player.Teleport(level.playerSpawn.position, level.playerSpawn.rotation);
            yield return new WaitForSeconds(0.6f);
            SnapshotAt(camera, panel.position - panel.forward * 2.5f + Vector3.up * 1.45f,
                panel.position + Vector3.up, "verify-relay.png");
            SnapshotAt(camera, level.exit.transform.position + new Vector3(3.5f, 2.5f, -2.8f),
                level.exit.transform.position + new Vector3(0, 1.3f, -2), "verify-lobby.png");
            var lobby = GameObject.Find("Lobby console");
            Require(lobby && !lobby.GetComponentInChildren<Interactable>() &&
                FindObjectsByType<DataRelay>(FindObjectsSortMode.None).Length == 1, "single server relay and separate lobby console");
            var console = lobby.transform.position;
            SnapshotAt(camera, console + new Vector3(3.2f, 1.65f, 0.65f), console + Vector3.up, "verify-console.png");

            var door = Array.Find(FindObjectsByType<OfficeDoor>(FindObjectsSortMode.None), d => d.name == "Server Room South Door");
            Require(door && door.IsOpen, "open server doorway");
            var opening = door.transform.position;
            level.player.Teleport(opening + new Vector3(0, 0.04f, -1), Quaternion.identity);
            Physics.SyncTransforms();
            game.Inventory.Add(SupportItem.Emp);
            level.player.equipment.UseItem();
            var mine = FindFirstObjectByType<SupportDevice>();
            Require(mine && mine.Item == SupportItem.Emp && Vector3.Distance(mine.transform.position, opening) < 0.12f,
                "EMP placed in the doorway");
            level.player.Teleport(level.playerSpawn.position, level.playerSpawn.rotation);
            yield return new WaitForSeconds(0.2f);
            SnapshotAt(camera, opening + new Vector3(0, 1.4f, 2.45f), opening + Vector3.up * 0.7f, "verify-door-emp.png");
            Destroy(mine.gameObject);
            yield return null;

            var eye = origin + new Vector3(-4.8f, 2.65f, 0);
            var aim = origin + Vector3.up * 1.35f;
            var tuning = level.player.tuning;
            Require(level.player.equipment.TryPlaceEmp(Vector3.right, out _), "EMP fits near Office spawn");
            Require(agent.Warp(origin), "Hunter at walk marker");
            agent.transform.rotation = Quaternion.identity;
            var animator = level.hunter.GetComponentInChildren<HunterAvatar>().animator;
            var culling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.SetFloat(HunterAvatar.MoveId, HunterAvatar.FastWalkMove);
            animator.Play(HunterAvatar.Locomotion, 0, 0.25f);
            animator.Update(0);
            Require(Array.Exists(animator.GetCurrentAnimatorClipInfo(0),
                info => info.clip.name == "FastWalk" && info.clip.isLooping && info.weight > 0.99f), "FastWalk in build");
            SnapshotAt(camera, origin + new Vector3(-2.5f, 1.25f, -0.9f), origin + Vector3.up * 1.15f, "verify-walk.png");
            animator.SetFloat(HunterAvatar.MoveId, 0);
            animator.Play(HunterAvatar.Locomotion, 0, 0);
            animator.Update(0);
            animator.cullingMode = culling;
            Require(agent.Warp(origin + Vector3.forward * 1.55f), "Hunter beside trap");
            // Chờ từng hiệu ứng kết thúc để khói, choáng và EMP không che nhau trong ảnh.
            foreach (var item in new[] { SupportItem.Emp, SupportItem.Stun, SupportItem.Smoke, SupportItem.Decoy })
            {
                bool trap = item == SupportItem.Emp;
                var position = origin + Vector3.up * (trap ? DeviceEffects.EmpGroundOffset : 1);
                SupportDevice.Spawn(level, tuning, item, position, Vector3.zero);
                if (trap) SnapshotAt(camera, eye, aim, "verify-placed.png");
                yield return new WaitForSeconds(trap ? 0.35f : 1.05f);
                var effect = FindFirstObjectByType<DeviceAnimation>();
                Require(effect && effect.name == item + " effect", item + " active");
                int pose = Pose(effect.transform);
                yield return new WaitForSeconds(0.18f);
                Require(effect && Pose(effect.transform) != pose, item + " animated");
                if (item == SupportItem.Smoke) yield return new WaitForSeconds(0.8f);
                SnapshotAt(camera, eye, aim, "verify-" + item + ".png");
                if (item == SupportItem.Smoke)
                {
                    yield return new WaitForSeconds(tuning.smokeSeconds - 1.7f);
                    Require(effect && SupportDevice.SmokeBlocks(origin, aim), "smoke still blocks while fading");
                    SnapshotAt(camera, eye, aim, "verify-smoke-end.png");
                }
                if (item != SupportItem.Decoy) yield return new WaitUntil(() => !effect);
                if (item == SupportItem.Smoke) Require(!SupportDevice.SmokeBlocks(origin, aim), "smoke cleared");
            }
            game.Step(level.rules.spawnProtection);
            Require(game.TryCapture(), "capture started");
            yield return null;
            var stage = level.transform.Find("Capture");
            var hip = stage.Find("Tay(Clone)/Main character/mixamorig:Hips");
            float start = hip.position.y;
            int hunter = Pose(stage.Find("Hunter(Clone)"));
            game.Step(1.2f);
            yield return null;
            Require(hip.position.y > start + 0.6f && Pose(stage.Find("Hunter(Clone)")) != hunter, "both capture rigs animated");
            Require(camera.transform.position.y < 0.6f && camera.transform.forward.y > 0.1f, "low camera");
            Snapshot(camera, "verify-capture.png");
            yield return new WaitForSeconds(0.5f);
            game.Step(level.rules.captureSeconds);
            yield return null;
            Require(!stage.gameObject.activeSelf && game.State.Current == GameState.Playing, "respawn");
            if (failed) yield break;
            Debug.Log("[verify] PASS");
            Application.Quit(0);
        }
    }
}
