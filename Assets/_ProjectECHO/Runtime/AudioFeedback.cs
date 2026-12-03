using UnityEngine;

namespace ProjectEcho
{
    /// <summary>
    /// Phản hồi âm thanh (GDD Draft 12, báo cáo giữa kỳ 2.4.3, 2.4.5): bước chân và âm cơ khí của Hunter (3D), nhịp tim khi Hunter
    /// ở gần hoặc đang đuổi, còi khi Hunter tăng cấp, "tít tít" khi Data Relay đang truyền, âm xác nhận khi nhặt dữ liệu, truyền
    /// xong, bị bắt. Project chưa có file âm thanh nên clip để trống sẽ được tổng hợp placeholder lúc chạy; gán clip thật vào
    /// Inspector để thay. <see cref="GameManager"/> tự thêm component này nếu scene chưa có.
    /// </summary>
    public sealed class AudioFeedback : MonoBehaviour
    {
        private const int Rate = 44100;
        public GameManager game;
        [Range(0, 1)] public float volume = 0.7f;
        [Tooltip("Hunter bắt đầu được nghe thấy nhịp tim khi ở trong khoảng này (m).")] [Min(1)] public float heartbeatRange = 12;
        public AudioClip hunterStep, heartbeat, alarm, relayBeep, relayDone, collect, capture;
        public AudioClip lockdown;
        [Tooltip("GDD 4.5.3: âm thanh mở khóa cửa thành công / hủy thao tác.")] public AudioClip doorUnlock, doorCancel;
        private AudioSource ui;
        private AudioSource hunterVoice;
        private int lastData;
        private GameState lastState;
        private float stepTimer, beatTimer, beepTimer;

        private void Awake()
        {
            if (game == null) game = GetComponent<GameManager>();
            ui = gameObject.AddComponent<AudioSource>();
            ui.playOnAwake = false;
            ui.spatialBlend = 0;
            if (lockdown == null) lockdown = Synth("Relay Lockdown", 0.9f, t =>
                Square(t < 0.3f ? 440 : t < 0.6f ? 660 : 880, t) * 0.3f * Envelope(t, 0.02f, 0.88f));
            if (doorUnlock == null) doorUnlock = Synth("Door unlock", 0.32f, t =>
                (Noise() * Envelope(t, 0.002f, 0.03f) + Sine(t < 0.12f ? 740 : 1110, t) * Envelope(t, 0.005f, 0.3f)) * 0.45f);
            if (doorCancel == null) doorCancel = Synth("Door cancel", 0.28f, t => Square(t < 0.14f ? 220 : 165, t) * 0.25f * Envelope(t, 0.01f, 0.27f));
            if (hunterStep == null) hunterStep = Synth("Hunter step", 0.16f, t => Noise() * Envelope(t, 0.004f, 0.12f) * 0.8f + Sine(62, t) * Envelope(t, 0.002f, 0.09f));
            if (heartbeat == null) heartbeat = Synth("Heartbeat", 0.42f, t => Sine(52, t) * (Envelope(t, 0.01f, 0.1f) + 0.7f * Envelope(t - 0.2f, 0.01f, 0.12f)));
            if (alarm == null) alarm = Synth("Alarm", 0.9f, t => Square(t < 0.45f ? Mathf.Lerp(620, 900, t / 0.45f) : Mathf.Lerp(900, 620, (t - 0.45f) / 0.45f), t) * 0.35f * Envelope(t, 0.02f, 0.85f));
            if (relayBeep == null) relayBeep = Synth("Relay beep", 0.26f, t => Sine(1320, t) * 0.5f * (Gate(t, 0, 0.07f) + Gate(t, 0.14f, 0.21f)));
            if (relayDone == null) relayDone = Synth("Relay done", 0.6f, t => Sine(t < 0.2f ? 660 : t < 0.4f ? 880 : 1100, t) * 0.5f * Envelope(t, 0.01f, 0.58f));
            if (collect == null) collect = Synth("Collect", 0.3f, t => Sine(t < 0.12f ? 990 : 1480, t) * 0.45f * Envelope(t, 0.005f, 0.28f));
            if (capture == null) capture = Synth("Capture", 0.8f, t => (Sine(Mathf.Lerp(180, 55, t / 0.8f), t) + Noise() * 0.3f) * 0.6f * Envelope(t, 0.01f, 0.75f));
        }

        private void OnEnable()
        {
            if (game != null) game.Feedback += OnFeedback;
        }

        private void OnDisable()
        {
            if (game != null) game.Feedback -= OnFeedback;
        }

        private void OnFeedback(MissionCue cue)
        {
            switch (cue)
            {
                case MissionCue.ThreatEscalated: Play(alarm, 0.55f); break;
                case MissionCue.RelayLockdown: Play(lockdown, 0.7f); break;
                case MissionCue.ExitOpened: Play(relayDone, 0.7f); break;
                case MissionCue.DoorUnlocked: Play(doorUnlock, 0.6f); break;
                case MissionCue.DoorUnlockCancelled: Play(doorCancel, 0.5f); break;
            }
        }

        private void Start()
        {
            var hunter = game.level.hunter;
            hunterVoice = hunter.gameObject.AddComponent<AudioSource>();
            hunterVoice.playOnAwake = false;
            hunterVoice.spatialBlend = 1;
            hunterVoice.rolloffMode = AudioRolloffMode.Linear;
            hunterVoice.minDistance = 2;
            hunterVoice.maxDistance = 26;
            lastState = game.State.Current;
        }

        private void Update()
        {
            var state = game.State.Current;
            if (state != lastState)
            {
                if (state == GameState.Captured) Play(capture, 1);
                if (state == GameState.Playing && lastState is GameState.Briefing) ResetRun();
                lastState = state;
            }
            if (state != GameState.Playing) return;

            float delta = Time.deltaTime;
            var mission = game.Mission;
            if (mission.ValidData > lastData) Play(collect, 0.6f);
            lastData = mission.ValidData;

            beepTimer -= delta;
            if (mission.Relay == RelayState.Transmitting && game.level.IsInRelayRange && beepTimer <= 0)
            {
                beepTimer = 1;
                Play(relayBeep, 0.35f);
            }

            var hunter = game.level.hunter;
            var agent = hunter.GetComponent<UnityEngine.AI.NavMeshAgent>();
            float hunterSpeed = agent != null && agent.enabled ? agent.velocity.magnitude : 0;
            stepTimer -= delta;
            if (hunterSpeed > 0.3f && stepTimer <= 0)
            {
                stepTimer = Mathf.Clamp(1.7f / hunterSpeed, 0.24f, 0.7f);
                hunterVoice.pitch = Random.Range(0.9f, 1.08f);
                hunterVoice.PlayOneShot(hunterStep, volume);
            }

            float distance = Vector3.Distance(hunter.transform.position, game.level.player.transform.position);
            float closeness = Mathf.Clamp01(1 - distance / heartbeatRange);
            if (hunter.Current == HunterState.Chase) closeness = Mathf.Max(closeness, 0.6f);
            beatTimer -= delta;
            if (closeness > 0 && beatTimer <= 0)
            {
                beatTimer = Mathf.Lerp(1.15f, 0.42f, closeness);
                Play(heartbeat, Mathf.Lerp(0.25f, 0.9f, closeness));
            }
        }

        private void ResetRun()
        {
            lastData = game.Mission.ValidData;
            stepTimer = beatTimer = beepTimer = 0;
        }

        private void Play(AudioClip clip, float scale)
        {
            if (clip != null) ui.PlayOneShot(clip, volume * scale);
        }

        private static AudioClip Synth(string name, float seconds, System.Func<float, float> wave)
        {
            int count = Mathf.CeilToInt(seconds * Rate);
            var samples = new float[count];
            for (int i = 0; i < count; i++) samples[i] = Mathf.Clamp(wave((float)i / Rate), -1, 1);
            var clip = AudioClip.Create(name + " (placeholder)", count, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float Sine(float frequency, float t) => Mathf.Sin(2 * Mathf.PI * frequency * t);
        private static float Square(float frequency, float t) => Mathf.Sign(Sine(frequency, t));
        private static float Noise() => Random.value * 2 - 1;
        private static float Gate(float t, float from, float to) => t >= from && t < to ? 1 : 0;

        /// <summary>Đường bao lên nhanh, tắt dần: 0 trước khi bắt đầu, đạt 1 sau <paramref name="attack"/>, về 0 ở <paramref name="length"/>.</summary>
        private static float Envelope(float t, float attack, float length)
        {
            if (t < 0 || t > length) return 0;
            return t < attack ? t / attack : Mathf.Pow(1 - (t - attack) / Mathf.Max(0.0001f, length - attack), 2);
        }
    }
}
