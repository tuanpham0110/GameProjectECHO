using Unity.Cinemachine;
using UnityEngine;

namespace ProjectEcho
{
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        public PlayerController player;
        public CinemachineCamera cameraRig;
        [Tooltip("Điểm nhìn đặt ở tỉ lệ này của chiều cao model TAY (đo từ renderer khi bắt đầu). Mockup HUD (UI tr. 27) đặt camera " +
                 "ngang đầu TAY; điểm nhìn theo capsule 1.8 m cao hơn model chibi nên TAY rơi xuống đáy khung hình.")]
        [Range(0.4f, 1.2f)] public float pivotShare = 0.62f;
        private float yaw;
        private float pitch = 8;
        private float modelHeight = -1;
        public Quaternion Heading => Quaternion.Euler(0, yaw, 0);

        /// <summary>Chiều cao model TAY đo được (m); 0 nếu không có model rig.</summary>
        public float ModelHeight => modelHeight < 0 ? modelHeight = MeasureModel() : modelHeight;

        /// <summary>
        /// Điểm camera bám theo: ngang đầu model TAY, thấp hơn khi cúi (không vượt <see cref="PlayerController.Eye"/>).
        /// <see cref="PlayerController.Eye"/> vẫn là mắt dùng cho tầm nhìn của Hunter và tương tác, không đổi.
        /// </summary>
        public Vector3 Pivot
        {
            get
            {
                float eye = player.Eye.y - player.transform.position.y;
                float head = ModelHeight * pivotShare;
                return player.transform.position + Vector3.up * (head > 0.3f ? Mathf.Min(head, eye) : eye);
            }
        }

        private float MeasureModel()
        {
            float top = 0;
            foreach (var skin in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                top = Mathf.Max(top, skin.bounds.max.y - player.transform.position.y);
            return top;
        }

        private void Start()
        {
            // Đèn phụ chỉ chiếu nhân vật, đi theo camera chính.
            var view = Camera.main;
            if (view != null && player != null) CharacterLight.Attach(view.transform, player, player.Level != null ? player.Level.hunter : null);
        }

        private void Update()
        {
            if (!player.Level.game.CanAct) return;
            Vector2 look = player.input.Look.ReadValue<Vector2>() * (player.tuning.mouseSensitivity * GameSettings.Sensitivity);
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -42, 65);
        }

        private void LateUpdate()
        {
            transform.SetPositionAndRotation(Pivot, Quaternion.Euler(pitch, yaw, 0));
        }

        /// <summary>Đặt hướng camera trực tiếp (PerformanceProbe lái TAY khi đo).</summary>
        internal void SetYaw(float value) => yaw = value;

        public void ResetPose(Quaternion rotation)
        {
            Vector3 previous = transform.position;
            yaw = rotation.eulerAngles.y;
            pitch = 8;
            transform.SetPositionAndRotation(Pivot, Quaternion.Euler(pitch, yaw, 0));
            cameraRig.OnTargetObjectWarped(transform, transform.position - previous);
        }
    }
}
