using UnityEngine;

namespace ProjectEcho
{
    // Áp góc máy sau khi Cinemachine cập nhật. Camera thường vẫn bám pivot để trở về ngay khi hồi sinh.
    [DefaultExecutionOrder(1000)]
    public sealed class CaptureSequence : MonoBehaviour
    {
        public LevelManager level;
        public Camera output;
        public AnimatedModel hunter;
        public AnimatedModel tay;

        private Transform stage;
        private GameObject hunterRig, tayRig;
        private GameObject hunterVisual, tayVisual;
        private Vector3 cameraPosition;
        private float originalFov, progress;
        internal bool Showing => stage != null && stage.gameObject.activeSelf;

        private void LateUpdate()
        {
            var game = level.game;
            if (game.State.Current != GameState.Captured && !(Showing && game.State.Current == GameState.Paused))
            {
                End();
                return;
            }
            if (!Showing) Begin();
            if (game.State.Current == GameState.Captured)
            {
                progress = game.CaptureProgress;
                hunter.Sample(hunterRig, progress);
                tay.Sample(tayRig, progress);
            }
            // Theo nhịp nhấc lên và hạ xuống của cặp clip, giữ chân máy sát sàn.
            float lift = Mathf.SmoothStep(0, 1, progress * 4) * Mathf.SmoothStep(0, 1, (0.75f - progress) * 5);
            Vector3 focus = stage.TransformPoint(0, 1.22f + 0.46f * lift, 0.55f);
            output.fieldOfView = 64;
            output.transform.SetPositionAndRotation(cameraPosition, Quaternion.LookRotation(focus - cameraPosition));
        }

        private void Begin()
        {
            if (stage == null)
            {
                stage = new GameObject("Capture").transform;
                stage.SetParent(level.transform, false);
                hunterRig = hunter.Create(stage);
                tayRig = tay.Create(stage);
                foreach (var renderer in stage.GetComponentsInChildren<Renderer>())
                    renderer.renderingLayerMask |= CharacterLight.Layer;
                hunterVisual = level.hunter.GetComponentInChildren<HunterAvatar>(true).gameObject;
                tayVisual = level.player.GetComponentInChildren<TayAnimator>(true).gameObject;
            }
            originalFov = output.fieldOfView;
            stage.gameObject.SetActive(true);
            hunterVisual.SetActive(false);
            tayVisual.SetActive(false);
            // Hai rig xuất cùng gốc, TAY ở phía +Z của Hunter.
            Vector3 origin = level.hunter.transform.position;
            Vector3 direction = Vector3.ProjectOnPlane(level.player.transform.position - origin, Vector3.up);
            if (direction.sqrMagnitude < 0.01f) direction = level.hunter.transform.forward;
            stage.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            cameraPosition = FindView();
        }

        private Vector3 FindView()
        {
            Vector3 focus = stage.TransformPoint(0, 1.3f, 0.55f);
            Vector3 best = focus;
            float longest = 0;
            // Thử hai bên trước rồi mới đến chính diện khi sát tường hoặc trong hành lang.
            foreach (float angle in new[] { 68f, -68f, 105f, -105f, 35f, -35f, 0, 180 })
            {
                var offset = stage.rotation * Quaternion.Euler(0, angle, 0) * new Vector3(0, -1.04f, 3.05f);
                float distance = offset.magnitude;
                if (Physics.SphereCast(focus, 0.16f, offset.normalized, out var hit, distance,
                        level.worldMask, QueryTriggerInteraction.Ignore))
                    distance = Mathf.Max(0, hit.distance - 0.04f);
                if (distance <= longest) continue;
                best = focus + offset.normalized * distance;
                longest = distance;
                if (distance >= 3.1f) break;
            }
            return best;
        }

        private void OnDisable() => End();

        private void End()
        {
            if (!Showing) return;
            stage.gameObject.SetActive(false);
            if (hunterVisual != null) hunterVisual.SetActive(true);
            if (tayVisual != null) tayVisual.SetActive(true);
            if (output != null) output.fieldOfView = originalFov;
        }
    }
}
