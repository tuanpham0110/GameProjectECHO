using System.Collections.Generic;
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

        private readonly List<Renderer> hiddenDecoys = new();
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
            Vector3 focus = stage.TransformPoint(0, 1.22f + 0.22f * lift, 0.55f);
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
            PlaceStage(origin, Quaternion.LookRotation(direction));
            cameraPosition = FindView();
            // Hologram có thể nằm ngay giữa hai rig. Chỉ ẩn hình trong cảnh bắt, giữ nguyên tín hiệu mồi.
            var center = stage.TransformPoint(0, 1, 0.55f);
            foreach (var device in FindObjectsByType<SupportDevice>(FindObjectsSortMode.None))
            {
                if (device.Item != SupportItem.Decoy) continue;
                foreach (var mesh in device.GetComponentsInChildren<Renderer>())
                {
                    if (mesh.forceRenderingOff || mesh.bounds.SqrDistance(center) > 1.5f) continue;
                    mesh.forceRenderingOff = true;
                    hiddenDecoys.Add(mesh);
                }
            }
        }

        // Khoảng trống cho cả hai rig, kể cả khi Hunter nhấc TAY lên. Chỉ dời
        // hình ảnh trong cảnh bắt, không dịch chuyển agent hay CharacterController.
        private void PlaceStage(Vector3 origin, Quaternion facing)
        {
            const QueryTriggerInteraction ignore = QueryTriggerInteraction.Ignore;
            var mask = level.worldMask;
            foreach (float scale in new[] { 1f, 0.85f })
            {
                for (int ring = 0; ring <= 3; ring++)
                {
                    for (int side = 0; side < (ring == 0 ? 1 : 8); side++)
                    {
                        var offset = facing * Quaternion.Euler(0, side * 45, 0) * Vector3.back * (ring * 0.45f);
                        var feet = origin + offset;
                        if (ring > 0 && (Physics.Linecast(origin + Vector3.up, feet + Vector3.up, mask, ignore) ||
                            !Physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, 0.6f, mask, ignore))) continue;
                        for (int turn = 0; turn < 12; turn++)
                        {
                            int angle = (turn % 2 == 0 ? -1 : 1) * ((turn + 1) / 2) * 30;
                            var rotation = facing * Quaternion.Euler(0, angle, 0);
                            var center = feet + rotation * new Vector3(0, 1.48f, 0.55f) * scale;
                            if (Physics.CheckBox(center, new Vector3(0.74f, 1.42f, 1.32f) * scale,
                                    rotation, mask, ignore)) continue;
                            stage.localScale = Vector3.one * scale;
                            stage.SetPositionAndRotation(feet, rotation);
                            return;
                        }
                    }
                }
            }
            // Góc quá hẹp: giữ cặp rig trên đoạn nối hai vị trí nhân vật.
            stage.localScale = Vector3.one * 0.85f;
            stage.SetPositionAndRotation(origin + Vector3.ProjectOnPlane(
                level.player.transform.position - origin - facing * Vector3.forward, Vector3.up) * 0.5f, facing);
        }

        private Vector3 FindView()
        {
            Vector3 focus = stage.TransformPoint(0, 1.3f, 0.55f);
            Vector3 best = focus;
            float longest = 0;
            // Thử hai bên trước rồi mới đến chính diện khi sát tường hoặc trong hành lang.
            foreach (float angle in new[] { 68f, -68f, 105f, -105f, 35f, -35f, 0, 180 })
            {
                var offset = stage.TransformVector(Quaternion.Euler(0, angle, 0) * new Vector3(0, -1.04f, 3.05f));
                float distance = offset.magnitude;
                if (Physics.SphereCast(focus, 0.16f, offset.normalized, out var hit, distance,
                        level.worldMask, QueryTriggerInteraction.Ignore))
                    distance = Mathf.Max(0, hit.distance - 0.04f);
                if (distance <= longest) continue;
                best = focus + offset.normalized * distance;
                longest = distance;
                if (distance >= 3.1f * stage.localScale.x) break;
            }
            return best;
        }

        private void OnDisable() => End();

        private void End()
        {
            if (!Showing) return;
            foreach (var mesh in hiddenDecoys)
                if (mesh != null) mesh.forceRenderingOff = false;
            hiddenDecoys.Clear();
            stage.gameObject.SetActive(false);
            if (hunterVisual != null) hunterVisual.SetActive(true);
            if (tayVisual != null) tayVisual.SetActive(true);
            if (output != null) output.fieldOfView = originalFov;
        }
    }
}
