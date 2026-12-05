using UnityEngine;

namespace ProjectEcho
{
    public sealed class InteractionSystem : MonoBehaviour
    {
        public PlayerController player;
        public Interactable Target { get; private set; }
        public HideSpot NearbyHide { get; private set; }
        /// <summary>0..1: tiến độ tương tác có thời gian đang giữ F (cửa khóa); 0 khi không giữ.</summary>
        public float HoldProgress => holdTarget != null && holdTarget.HoldSeconds > 0 ? Mathf.Clamp01(held / holdTarget.HoldSeconds) : 0;
        private Interactable holdTarget;
        private float held;
        private DataPickup glowing;

        public void Refresh()
        {
            Target = FindTarget(false);
            NearbyHide = FindTarget(true) as HideSpot;
            Glow(Target as DataPickup);
            if (Target != null && Target.HoldSeconds > 0) TickHold(Time.deltaTime);
            else
            {
                ResetHold();
                if (player.input.Interact.WasPressedThisFrame() && Target != null) Use(Target);
            }
            if (player.input.Hide.WasPressedThisFrame()) NearbyHide?.Interact(player);
        }

        /// <summary>
        /// Gameplay Specification tr. 20, 49 và báo cáo giữa kỳ 2.2.3: giữ F, nhân vật đứng yên (vẫn xoay camera được); nhả phím,
        /// di chuyển hoặc đổi mục tiêu thì hủy, phải làm lại.
        /// </summary>
        private void TickHold(float delta)
        {
            bool moving = player.input.Move.ReadValue<Vector2>().sqrMagnitude > 0.01f ||
                !player.Grounded || player.IsDashing || player.IsHiding;
            if (holdTarget != Target || !player.input.Interact.IsPressed() || moving)
            {
                ResetHold();
                if (!player.input.Interact.IsPressed() || moving) return;
            }
            if (holdTarget == null)
            {
                holdTarget = Target;
                player.SetWorking(true);
                holdTarget.HoldChanged(player, true, false);
            }
            held += delta;
            if (held < Target.HoldSeconds) return;
            var finished = Target;
            EndHold(false);
            Use(finished);
        }

        private void Use(Interactable target)
        {
            target.Interact(player);
            player.Perform(target.GestureFor(player));
        }

        /// <summary>Hủy lượt giữ đang dở (GDD 4.5.3: hủy thì phải mở khóa lại từ đầu).</summary>
        private void ResetHold() => EndHold(holdTarget != null);

        private void EndHold(bool cancelled)
        {
            var target = holdTarget;
            holdTarget = null;
            held = 0;
            if (target == null) return;
            player.SetWorking(false);
            target.HoldChanged(player, false, cancelled);
        }

        /// <summary>GDD 4.4.3: vật phẩm nhiệm vụ trong phạm vi tương tác (nhấn F nhặt được) hiện viền sáng.</summary>
        private void Glow(DataPickup pickup)
        {
            // Không thoát sớm khi trùng mục tiêu: SetCollected tắt sáng, vật phẩm bị mất rồi xuất hiện lại phải sáng lại.
            if (glowing != null && glowing != pickup) glowing.SetNearby(false);
            glowing = pickup;
            if (glowing != null) glowing.SetNearby(true);
        }

        public void Clear()
        {
            Glow(null);
            Target = null;
            NearbyHide = null;
            ResetHold();
        }

        private Interactable FindTarget(bool hideOnly)
        {
            Interactable best = null;
            float bestScore = float.PositiveInfinity;
            Vector3 eye = player.Eye;
            Vector3 facing = player.view.Heading * Vector3.forward;
            foreach (var target in player.Level.interactions)
            {
                // Tủ kín dùng F như mọi tương tác (Spec cơ chế ẩn nấp); chỗ nằm/ngồi nấp dùng C (GDD 2.2.3).
                if (target == null || !target.isActiveAndEnabled || !target.Available || (target is HideSpot { absolute: false }) != hideOnly) continue;
                if (target is HideSpot spot && (spot.outside == null ||
                    (player.transform.position - spot.outside.position).sqrMagnitude > player.tuning.hideInteractionRange * player.tuning.hideInteractionRange)) continue;
                Vector3 offset = target.Point - eye;
                float distance = offset.magnitude;
                if (distance > player.tuning.interactionRange || distance < 0.01f) continue;
                if (Physics.Raycast(eye, offset / distance, out var hit, distance,
                        player.Level.worldMask, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(target.transform)) continue;
                float score = distance + (1 - Vector3.Dot(facing, offset.normalized)) * 0.45f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = target;
            }
            return best;
        }
    }
}
