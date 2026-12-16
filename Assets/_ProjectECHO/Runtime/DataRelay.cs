using UnityEngine;

namespace ProjectEcho
{
    public sealed class DataRelay : Interactable
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Waiting = new(1f, 0.32f, 0.12f);
        private static readonly Color Ready = new(0.13f, 1, 0.88f);
        private static readonly Color Done = new(0.18f, 1, 0.44f);
        [Tooltip("Màn hình đổi màu theo trạng thái; để trống sẽ dùng con tên \"Screen\".")] public Renderer screen;
        [Tooltip("Chỉ đổi màu phần giao diện, giữ nguyên vỏ máy và đèn viền.")] public int screenIndex;
        private MaterialPropertyBlock block;
        private MissionStage stage;
        private bool missionKnown;
        private float pulseTime;

        // Sau khi bắt đầu, chỉ cần ở trong vùng. Không chiếm phím F của các vật khác gần máy.
        public override bool Available => !missionKnown || stage is MissionStage.Collect or MissionStage.Relay;

        public override string Prompt => !missionKnown ? "Data Relay" : stage switch
        {
            MissionStage.Collect => "Data Relay · cần đủ dữ liệu",
            MissionStage.Relay => "Bắt đầu truyền dữ liệu",
            MissionStage.Transmit => "Data Relay · đang truyền",
            _ => "Data Relay · đã truyền xong"
        };

        public override void Interact(PlayerController player) => player.Level.game.BeginRelay();
        public override TayGesture GestureFor(PlayerController player) => TayGesture.PushButton;

        public void SetStage(MissionStage value)
        {
            if (!missionKnown || stage != value) pulseTime = 0;
            missionKnown = true;
            stage = value;
            Apply(1);
        }

        private void Awake()
        {
            if (screen == null) screen = transform.Find("Screen")?.GetComponent<Renderer>();
        }

        private void Update()
        {
            if (!missionKnown || stage != MissionStage.Transmit || GameClock.Paused) return;
            pulseTime += GameClock.Delta;
            Apply(0.45f + 0.55f * Mathf.Abs(Mathf.Cos(pulseTime * 3.2f)));
        }

        private void Apply(float pulse)
        {
            if (screen == null) return;
            block ??= new MaterialPropertyBlock();
            Color color = stage switch
            {
                MissionStage.Collect => Waiting,
                MissionStage.Exit => Done,
                _ => Ready
            };
            float glow = stage == MissionStage.Collect ? 1.15f : stage == MissionStage.Relay ? 1.6f : 1.4f * pulse;
            block.SetColor(BaseColor, color * pulse);
            block.SetColor(EmissionColor, color * glow);
            screen.SetPropertyBlock(block, screenIndex);
        }
    }
}
