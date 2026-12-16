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
            Require(agent.Warp(origin), "Hunter on NavMesh");
            var tuning = level.player.tuning;
            foreach (var item in new[] { SupportItem.Emp, SupportItem.Stun, SupportItem.Smoke, SupportItem.Decoy })
            {
                var position = item == SupportItem.Emp ? agent.transform.position + Vector3.up * 0.08f : origin + Vector3.up;
                SupportDevice.Spawn(level, tuning, item, position, Vector3.zero);
            }
            yield return new WaitForSeconds(1.05f);
            var effects = FindObjectsByType<DeviceAnimation>(FindObjectsSortMode.None);
            Require(effects.Length == 4, "four device effects active");
            var poses = Array.ConvertAll(effects, effect => Pose(effect.transform));
            yield return new WaitForSeconds(0.18f);
            for (int i = 0; i < effects.Length; i++)
                Require(effects[i] && Pose(effects[i].transform) != poses[i], effects[i].name + " animated");
            yield return new WaitForSeconds(tuning.smokeSeconds);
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
