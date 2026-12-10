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
        [Tooltip("GDD 4.3.9: âm cơ khí lặp khi Hunter hoạt động (3D, gắn trên Hunter).")] public AudioClip hunterMechanical;
        [Tooltip("GDD 4.3.9: nhiễu âm thanh lặp, to dần khi Hunter đến gần.")] public AudioClip staticNoise;
        [Range(0, 1)] public float staticVolume = 0.35f;
        [Tooltip("GDD 6.3.1 bước 1, 6.9.5: âm nền đô thị ở sảnh và lúc chuẩn bị; bắt đầu nhiệm vụ thì tắt dần (trạng thái ngưng đọng).")]
        public AudioClip cityAmbience;
        [Range(0, 1)] public float cityVolume = 0.3f;
        [Tooltip("Số giây âm nền đô thị tắt hẳn khi bắt đầu nhiệm vụ.")] [Min(0.05f)] public float freezeFade = 1.2f;
        /// <summary>0..1: mức âm nền đô thị hiện tại (1 ở sảnh/chuẩn bị, về 0 khi vào trạng thái ngưng đọng).</summary>
        public float CityLevel { get; private set; }
        /// <summary>0..1: Hunter gần tới đâu (đang đuổi tối thiểu 0,6).</summary>
        public float Closeness { get; private set; }
        /// <summary>0..1: cường độ nhịp tim theo khoảng cách và cấp Hunter.</summary>
        public float HeartbeatIntensity { get; private set; }
        /// <summary>0..1: cường độ nhiễu màn hình / nhiễu âm.</summary>
        public float StaticIntensity { get; private set; }
        private AudioSource staticVoice;
        private AudioSource cityVoice;
        private AudioSource mechanicalVoice;
        private AudioSource ui;
        private AudioSource hunterVoice;
        /// <summary>Âm lượng hiệu ứng theo Cài đặt › Âm thanh › Hiệu ứng (âm lượng tổng và tắt tiếng qua AudioListener).</summary>
        private float Level => volume * GameSettings.Effects;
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
            // Vòng lặp liền mạch: 2 s chứa số chu kỳ nguyên của mọi tần số.
            if (hunterMechanical == null) hunterMechanical = Synth("Hunter mechanical", 2, t =>
                (Saw(55, t) * 0.5f + Sine(110, t) * 0.3f + Square(220, t) * 0.06f) * (0.65f + 0.35f * Sine(1.5f, t)) * 0.5f);
            if (staticNoise == null) staticNoise = Synth("Static", 1, _ => Noise() * 0.5f);
            staticVoice = gameObject.AddComponent<AudioSource>();
            staticVoice.playOnAwake = false;
            staticVoice.spatialBlend = 0;
            staticVoice.loop = true;
            staticVoice.clip = staticNoise;
            staticVoice.volume = 0;
            if (cityAmbience == null) cityAmbience = CityPlaceholder(6);
            cityVoice = gameObject.AddComponent<AudioSource>();
            cityVoice.playOnAwake = false;
            cityVoice.spatialBlend = 0;
            cityVoice.loop = true;
            cityVoice.clip = cityAmbience;
            cityVoice.volume = 0;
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

        /// <summary>Clip placeholder do component này tự tổng hợp; clip gán từ asset không nằm ở đây nên không bị hủy.</summary>
        private readonly System.Collections.Generic.List<AudioClip> synthesized = new();
        internal int SynthesizedClipCount => synthesized.Count;

        private void OnDestroy()
        {
            foreach (var clip in synthesized) if (clip != null) Destroy(clip);
            synthesized.Clear();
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
            mechanicalVoice = hunter.gameObject.AddComponent<AudioSource>();
            mechanicalVoice.playOnAwake = false;
            mechanicalVoice.loop = true;
            mechanicalVoice.clip = hunterMechanical;
            mechanicalVoice.spatialBlend = 1;
            mechanicalVoice.rolloffMode = AudioRolloffMode.Linear;
            mechanicalVoice.minDistance = 2;
            mechanicalVoice.maxDistance = 22;
            lastState = game.State.Current;
        }

        private void Update()
        {
            var state = game.State.Current;
            UpdateCity(state);
            if (state != lastState)
            {
                if (state == GameState.Captured) Play(capture, 1);
                if (state == GameState.Playing && lastState is GameState.Briefing) ResetRun();
                lastState = state;
            }
            if (state != GameState.Playing)
            {
                Closeness = HeartbeatIntensity = StaticIntensity = 0;
                SetLoops(false);
                return;
            }
            Measure();
            SetLoops(true);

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
                hunterVoice.PlayOneShot(hunterStep, Level);
            }

            beatTimer -= delta;
            if (HeartbeatIntensity > 0 && beatTimer <= 0)
            {
                beatTimer = HunterFeedback.BeatInterval(HeartbeatIntensity);
                Play(heartbeat, Mathf.Lerp(0.25f, 0.9f, HeartbeatIntensity));
            }
        }

        /// <summary>GDD 4.3.9 / 6.9.5: đo mức tiếp cận của Hunter và cấp nguy hiểm hiện tại.</summary>
        public void Measure()
        {
            var hunter = game.level.hunter;
            float distance = Vector3.Distance(hunter.transform.position, game.level.player.transform.position);
            Closeness = HunterFeedback.Closeness(distance, heartbeatRange, hunter.Current == HunterState.Chase);
            HeartbeatIntensity = HunterFeedback.Heartbeat(Closeness, game.Mission.Threat);
            StaticIntensity = HunterFeedback.Static(Closeness);
        }

        private void SetLoops(bool playing)
        {
            if (staticVoice != null)
            {
                staticVoice.volume = Level * staticVolume * StaticIntensity;
                if (playing && StaticIntensity > 0 && !staticVoice.isPlaying) staticVoice.Play();
                else if ((!playing || StaticIntensity <= 0) && staticVoice.isPlaying) staticVoice.Stop();
            }
            if (mechanicalVoice == null) return;
            // Âm cơ khí khi Hunter hoạt động; choáng thì im. Cao độ tăng nhẹ theo cấp để nghe ra Hunter mạnh hơn.
            bool active = playing && game.level.hunter.Current != HunterState.Stunned;
            mechanicalVoice.volume = Level * 0.5f;
            mechanicalVoice.pitch = 1 + 0.06f * (game.Mission.Threat - 1);
            if (active && !mechanicalVoice.isPlaying) mechanicalVoice.Play();
            else if (!active && mechanicalVoice.isPlaying) mechanicalVoice.Stop();
        }

        /// <summary>
        /// GDD 6.9.5 "Trạng thái ngưng đọng: âm thanh nền đô thị bị giảm hoặc cắt": vang ở sảnh và màn chuẩn bị, tắt dần trong
        /// <see cref="freezeFade"/> giây khi nhiệm vụ bắt đầu và im suốt lượt. Dùng thời gian thực vì lúc tạm dừng GameClock đứng yên.
        /// </summary>
        private void UpdateCity(GameState state)
        {
            if (cityVoice == null) return;
            float target = state is GameState.MainMenu or GameState.Briefing ? 1 : 0;
            CityLevel = Mathf.MoveTowards(CityLevel, target, Time.unscaledDeltaTime / (target > CityLevel ? 0.6f : freezeFade));
            cityVoice.volume = Level * cityVolume * CityLevel;
            if (CityLevel > 0 && !cityVoice.isPlaying) cityVoice.Play();
            else if (CityLevel <= 0 && cityVoice.isPlaying) cityVoice.Stop();
        }

        /// <summary>Placeholder âm nền đô thị: tiếng ù xe cộ xa (nhiễu nâu lọc thấp) và còi xe thưa; nối vòng bằng crossfade đầu–cuối.</summary>
        private AudioClip CityPlaceholder(float seconds)
        {
            int count = Mathf.CeilToInt(seconds * Rate), blend = Rate / 2;
            var raw = new float[count + blend];
            float brown = 0, smooth = 0;
            var random = new System.Random(6905);
            for (int i = 0; i < raw.Length; i++)
            {
                float t = (float)i / Rate;
                brown = Mathf.Clamp(brown * 0.9995f + ((float)random.NextDouble() * 2 - 1) * 0.02f, -1, 1);
                smooth += (brown - smooth) * 0.05f;
                float horn = Sine(392, t) * Envelope(t - 2.1f, 0.05f, 0.5f) * 0.08f + Sine(330, t) * Envelope(t - 4.6f, 0.05f, 0.35f) * 0.06f;
                raw[i] = smooth * 0.9f + Sine(48, t) * 0.06f * (0.7f + 0.3f * Sine(0.25f, t)) + horn;
            }
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float mix = i < blend ? (float)i / blend : 1;
                samples[i] = Mathf.Clamp(raw[i] * mix + (i < blend ? raw[count + i] * (1 - mix) : 0), -1, 1);
            }
            var clip = AudioClip.Create("City ambience (placeholder)", count, 1, Rate, false);
            clip.SetData(samples, 0);
            synthesized.Add(clip);
            return clip;
        }

        private void ResetRun()
        {
            lastData = game.Mission.ValidData;
            stepTimer = beatTimer = beepTimer = 0;
        }

        private void Play(AudioClip clip, float scale)
        {
            if (clip != null) ui.PlayOneShot(clip, Level * scale);
        }

        private AudioClip Synth(string name, float seconds, System.Func<float, float> wave)
        {
            int count = Mathf.CeilToInt(seconds * Rate);
            var samples = new float[count];
            for (int i = 0; i < count; i++) samples[i] = Mathf.Clamp(wave((float)i / Rate), -1, 1);
            var clip = AudioClip.Create(name + " (placeholder)", count, 1, Rate, false);
            clip.SetData(samples, 0);
            synthesized.Add(clip);
            return clip;
        }

        private static float Sine(float frequency, float t) => Mathf.Sin(2 * Mathf.PI * frequency * t);
        private static float Square(float frequency, float t) => Mathf.Sign(Sine(frequency, t));
        private static float Saw(float frequency, float t) => 2 * (frequency * t - Mathf.Floor(frequency * t + 0.5f));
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
