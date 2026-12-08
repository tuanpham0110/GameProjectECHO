using UnityEngine;

namespace ProjectEcho
{
    /// <summary>GDD 4.5.7: trạng thái Cổng thoát.</summary>
    public enum ExitGateState { Locked, Opening, Open, Extraction }

    public sealed class ExitGate : Interactable
    {
        [Tooltip("Không còn là điều kiện thắng (giữ để không mất giá trị đã lưu trong prefab): thoát chỉ khi TAY vào vùng passage (HasEntered).")]
        [Min(0.1f)] public float activationRadius = 1.75f;
        [Tooltip("Bán kính vùng lối thoát quanh passage; TAY vào vùng này khi cổng Open là Extraction.")]
        [Min(0.1f)] public float passageRadius = 0.7f;
        public GameObject barrier;
        public GameObject openIndicator;
        public Transform passage;
        [Tooltip("Thời lượng hoạt ảnh mở cổng (Opening). GDD 4.5.7 chưa quy định số; placeholder cho tới khi có animation.")]
        [Min(0)] public float openSeconds = 1.5f;
        public ExitGateState State { get; private set; }
        /// <summary>Chỉ thoát được khi cổng ở trạng thái Open.</summary>
        public bool IsOpen => State == ExitGateState.Open;
        /// <summary>0..1: tiến độ hoạt ảnh mở.</summary>
        public float OpenProgress { get; private set; }
        public override string Prompt => State switch
        {
            ExitGateState.Open => "Thoát khỏi khu vực",
            ExitGateState.Opening => "Cổng đang mở…",
            ExitGateState.Extraction => "Đã thoát",
            _ => "Cổng thoát khóa · cần truyền Relay xong"
        };
        private Vector3 barrierClosed;
        private bool barrierCached;

        /// <summary>TAY đã vào lối thoát. Cổng chưa có passage (dựng tay, test) thì lấy tâm cổng làm lối thoát.</summary>
        public bool HasEntered(Vector3 feet)
        {
            Vector3 gateway = passage != null ? passage.position : transform.position;
            return (feet - gateway).sqrMagnitude < passageRadius * passageRadius;
        }

        /// <summary>F ở cổng: nếu đã đứng trong lối thoát thì thoát, còn lại GameManager chỉ nhắc trạng thái cổng.</summary>
        public override void Interact(PlayerController player) => player.Level.game.TryExit();
        public override TayGesture GestureFor(PlayerController player) => TayGesture.PushButton;

        /// <summary>
        /// Đủ điều kiện (Relay truyền xong) thì chuyển Locked → Opening; mất điều kiện (bị bắt làm hỏng dữ liệu đã truyền,
        /// lượt mới) thì về Locked ngay.
        /// </summary>
        public void SetOpen(bool open)
        {
            if (!open)
            {
                State = ExitGateState.Locked;
                OpenProgress = 0;
            }
            else if (State == ExitGateState.Locked)
            {
                State = openSeconds > 0 ? ExitGateState.Opening : ExitGateState.Open;
                OpenProgress = openSeconds > 0 ? 0 : 1;
            }
            Apply();
        }

        /// <summary>Tiến hoạt ảnh mở theo thời gian game (GameManager.Step).</summary>
        public void Tick(float delta)
        {
            if (State != ExitGateState.Opening || delta <= 0) return;
            OpenProgress = Mathf.Min(1, OpenProgress + delta / openSeconds);
            if (OpenProgress >= 1) State = ExitGateState.Open;
            Apply();
        }

        public void Extract()
        {
            if (State != ExitGateState.Open) return;
            State = ExitGateState.Extraction;
            Apply();
        }

        private void Apply()
        {
            bool passable = State is ExitGateState.Open or ExitGateState.Extraction;
            if (barrier != null)
            {
                if (!barrierCached)
                {
                    barrierCached = true;
                    barrierClosed = barrier.transform.localPosition;
                }
                // Placeholder hoạt ảnh: tấm cổng hạ xuống sàn trong lúc Opening, vẫn chặn cho tới khi Open.
                float height = barrier.transform.localScale.y;
                barrier.transform.localPosition = barrierClosed + Vector3.down * height * Mathf.SmoothStep(0, 1, OpenProgress);
                barrier.SetActive(!passable);
            }
            if (openIndicator != null) openIndicator.SetActive(passable);
        }
    }
}
