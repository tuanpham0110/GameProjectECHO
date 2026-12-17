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
        private readonly List<Vector3> poseExtremes = new();
        private static readonly Vector3 BodyCenter = new(0, 1.48f, 0.55f);
        private static readonly Vector3 BodyHalfSize = new(0.74f, 1.42f, 1.32f);
        private static readonly Vector3 TightHalfSize = new(0.38f, 1.27f, 0.92f);
        private const float FocusZ = 0.35f;
        private const float CameraDistance = 2.55f;
        private Transform stage;
        private Light hunterLight;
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
            Vector3 focus = stage.TransformPoint(0, 1.22f + 0.15f * lift, FocusZ);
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
                CacheReach(hunter, hunterRig);
                CacheReach(tay, tayRig);
                // Giáp sáng hơn áo TAY, dùng đèn riêng khi quay cận cảnh.
                hunterLight = CharacterLight.AttachCaptureHunter(output.transform, hunterRig.transform);
                foreach (var renderer in tayRig.GetComponentsInChildren<Renderer>())
                    renderer.renderingLayerMask |= CharacterLight.Layer;
                hunterVisual = level.hunter.GetComponentInChildren<HunterAvatar>(true).gameObject;
                tayVisual = level.player.GetComponentInChildren<TayAnimator>(true).gameObject;
            }
            originalFov = output.fieldOfView;
            stage.gameObject.SetActive(true);
            hunterLight.enabled = true;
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

        // Khi vung tay hoặc thả TAY, một số khớp đi ra ngoài hộp thân chính.
        // Đo một lần theo clip, chỉ lưu những điểm cần kiểm tra thêm.
        private void CacheReach(AnimatedModel model, GameObject rig)
        {
            var body = new Bounds(BodyCenter, TightHalfSize * 2);
            var joints = new List<Transform>();
            foreach (var t in rig.GetComponentsInChildren<Transform>())
            {
                string n = t.name;
                if (n.StartsWith("spine") || n.StartsWith("hand") || n.StartsWith("forearm") ||
                    n.EndsWith("Hips") || n.EndsWith("Spine2") || n.EndsWith("Head")) joints.Add(t);
            }
            for (int i = 0; i <= 20; i++)
            {
                model.Sample(rig, i / 20f);
                foreach (var joint in joints)
                {
                    Vector3 p = stage.InverseTransformPoint(joint.position);
                    if (!body.Contains(p)) poseExtremes.Add(p);
                }
            }
            model.Sample(rig, 0);
        }

        private bool Fits(Vector3 feet, Quaternion rotation, float scale)
        {
            var center = feet + rotation * BodyCenter * scale;
            var halfSize = scale < 0.8f ? TightHalfSize : BodyHalfSize;
            if (Physics.CheckBox(center, halfSize * scale, rotation, level.worldMask, QueryTriggerInteraction.Ignore))
                return false;
            Vector3 chest = feet + Vector3.up * (1.3f * scale);
            foreach (var point in poseExtremes)
                if (Physics.Linecast(chest, feet + rotation * point * scale, level.worldMask, QueryTriggerInteraction.Ignore))
                    return false;
            return true;
        }

        // Hai đế chân của Hunter trong clip Capture giữ nguyên chỗ, thấp hơn gốc rig
        // khoảng 3–12 mm. Đặt cả cặp theo sàn một lần để tay Hunter luôn khớp với TAY.
        private bool TryGroundStage(ref Vector3 feet, Quaternion rotation, float scale)
        {
            Vector3 start = feet + Vector3.up * 0.3f + rotation * Vector3.back * (0.33f * scale);
            Vector3 side = rotation * Vector3.right * (0.13f * scale);
            if (!FloorAt(start - side, out var left) || !FloorAt(start + side, out var right) ||
                Mathf.Abs(left.point.y - right.point.y) > 0.006f * scale) return false;

            feet.y = Mathf.Min(left.point.y, right.point.y) + 0.003f * scale;
            return true;

            bool FloorAt(Vector3 point, out RaycastHit hit) =>
                Physics.Raycast(point, Vector3.down, out hit, 0.6f, level.worldMask,
                    QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f;
        }

        // Khoảng trống cho cả hai rig, kể cả khi Hunter nhấc TAY lên. Chỉ dời
        // hình ảnh trong cảnh bắt, không dịch chuyển agent hay CharacterController.
        private void PlaceStage(Vector3 origin, Quaternion facing)
        {
            const QueryTriggerInteraction ignore = QueryTriggerInteraction.Ignore;
            var mask = level.worldMask;
            foreach (float scale in new[] { 1f, 0.85f, 0.75f })
            {
                // Ở góc hẹp thử thêm các điểm xen giữa mà không dịch chuyển xuyên tường.
                bool tight = scale < 0.8f;
                int rings = tight ? 10 : 3;
                int sides = tight ? 16 : 8;
                for (int ring = 0; ring <= rings; ring++)
                {
                    for (int side = 0; side < (ring == 0 ? 1 : sides); side++)
                    {
                        var offset = facing * Quaternion.Euler(0, side * (360f / sides), 0) * Vector3.back * (ring * (tight ? 0.225f : 0.45f));
                        var candidate = origin + offset;
                        if (ring > 0 && Physics.Linecast(origin + Vector3.up, candidate + Vector3.up, mask, ignore)) continue;
                        for (int turn = 0; turn < 12; turn++)
                        {
                            int angle = (turn % 2 == 0 ? -1 : 1) * ((turn + 1) / 2) * 30;
                            var rotation = facing * Quaternion.Euler(0, angle, 0);
                            var feet = candidate;
                            if (!TryGroundStage(ref feet, rotation, scale) || !Fits(feet, rotation, scale)) continue;
                            stage.localScale = Vector3.one * scale;
                            stage.SetPositionAndRotation(feet, rotation);
                            return;
                        }
                    }
                }
            }
            // Góc quá hẹp: giữ cặp rig trên đoạn nối hai vị trí nhân vật.
            const float fallbackScale = 0.85f;
            var fallback = origin + Vector3.ProjectOnPlane(
                level.player.transform.position - origin - facing * Vector3.forward, Vector3.up) * 0.5f;
            if (!TryGroundStage(ref fallback, facing, fallbackScale))
                fallback.y += level.FloorOffset(fallback);
            stage.localScale = Vector3.one * fallbackScale;
            stage.SetPositionAndRotation(fallback, facing);
        }

        private Vector3 FindView()
        {
            Vector3 focus = stage.TransformPoint(0, 1.3f, FocusZ);
            Vector3 best = focus;
            float longest = 0;
            // Thử hai bên trước rồi mới đến chính diện khi sát tường hoặc trong hành lang.
            foreach (float angle in new[] { 68f, -68f, 105f, -105f, 35f, -35f, 0, 180 })
            {
                var offset = stage.TransformVector(Quaternion.Euler(0, angle, 0) * new Vector3(0, -1.04f, CameraDistance));
                if (!Physics.SphereCast(focus, 0.16f, offset.normalized, out var hit, offset.magnitude,
                        level.worldMask, QueryTriggerInteraction.Ignore))
                    return focus + offset;
                float distance = Mathf.Max(0, hit.distance - 0.04f);
                if (distance <= longest) continue;
                best = focus + offset.normalized * distance;
                longest = distance;
            }
            return best;
        }

        private void OnDisable() => End();

        private void End()
        {
            if (hunterLight != null) hunterLight.enabled = false;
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
