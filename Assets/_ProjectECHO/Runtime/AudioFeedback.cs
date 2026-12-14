using UnityEngine;
using static ProjectEcho.OfficeAudio;

namespace ProjectEcho
{
    /// <summary>
    /// Phản hồi âm thanh (GDD 2.7.4, 4.3.9, 6.9.5): bước chân và âm cơ khí của Hunter (3D), nhịp tim khi Hunter
    /// ở gần hoặc đang đuổi, còi khi Hunter tăng cấp, "tít tít" khi Data Relay đang truyền, âm xác nhận khi nhặt dữ liệu, truyền
    /// xong, bị bắt. Âm thanh mặc định được tổng hợp theo từng tín hiệu.
    /// Có thể thay từng clip trong Inspector. <see cref="GameManager"/> tự thêm component này nếu scene chưa có.
    /// </summary>
    public sealed class AudioFeedback : MonoBehaviour
    {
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
        public AudioClip lobbyTheme, success, timeout, menuClick;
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
        private AudioSource musicVoice;
        private readonly System.Random footsteps = new(439);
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
            void Use(ref AudioClip target, string name, float seconds, System.Func<float, float> wave, bool loop = false)
            {
                if (target != null) return;
                target = Render(name, seconds, wave, loop);
                synthesized.Add(target);
            }

            var city = Noise(6905, 0.04f);
            var impact = Noise(43, 0.55f);
            var latch = Noise(453, 0.7f);
            Use(ref cityAmbience, "Office skyline", 12, t => City(t, city(t)), true);
            Use(ref lobbyTheme, "Echoes of Aether", 24, Theme, true);
            Use(ref staticNoise, "Interference", 2, Noise(41, 0.32f), true);
            Use(ref hunterMechanical, "Hunter servo", 2, t =>
                (0.18f * Sin(55, t) + 0.14f * Sin(110, t) + 0.07f * Sin(221, t) + 0.03f * Sin(660, t)) *
                (0.65f + 0.35f * Sin(1.5f, t)), true);
            Use(ref hunterStep, "Hunter step", 0.24f, t => Impact(t, impact(t)));
            Use(ref heartbeat, "Heartbeat", 0.42f, t => Sweep(t, 83, 39, 0.17f) + 0.73f * Sweep(t - 0.18f, 96, 48, 0.19f));
            Use(ref lockdown, "Relay lockdown", 1, t => Bell(t, 440) + Bell(t - 0.25f, 660) + Bell(t - 0.5f, 880));
            Use(ref alarm, "Alert", 1, t => Sweep(t, 460, 900, 0.52f) + Sweep(t - 0.4f, 620, 1000, 0.6f));
            Use(ref doorUnlock, "Door unlock", 0.46f, t => 0.6f * Impact(t, latch(t)) + Bell(t - 0.1f, 880, 0.35f));
            Use(ref doorCancel, "Door cancel", 0.36f, t => Bell(t, 330, 0.2f) + Bell(t - 0.11f, 220, 0.24f));
            Use(ref relayBeep, "Relay pulse", 0.28f, t => Bell(t, 988, 0.11f) + Bell(t - 0.14f, 1175, 0.13f));
            Use(ref relayDone, "Relay online", 1, t => Bell(t, 440) + Bell(t - 0.16f, 659) + Bell(t - 0.32f, 880, 0.68f));
            Use(ref menuClick, "Interface", 0.12f, t => Bell(t, 880, 0.07f) + 0.45f * Bell(t - 0.025f, 1320, 0.09f));
            Use(ref collect, "Data packet", 0.5f, t => Bell(t, 659, 0.27f) + Bell(t - 0.1f, 988, 0.4f));
            Use(ref capture, "Capture", 0.85f, t => Sweep(t, 180, 50, 0.84f) + 0.3f * Sweep(t, 355, 95, 0.48f));
            Use(ref success, "Extraction", 2, t => Bell(t, 294, 1.5f) + Bell(t - 0.18f, 440, 1.2f) +
                Bell(t - 0.36f, 587, 1.2f) + Bell(t - 0.72f, 880, 1.28f));
            Use(ref timeout, "Signal lost", 1.6f, t => Bell(t, 330, 0.8f) + Bell(t - 0.35f, 220, 1.2f) +
                Sweep(t - 0.35f, 110, 73, 1.2f) * 0.5f);
            staticVoice = Loop(staticNoise);
            cityVoice = Loop(cityAmbience);
            musicVoice = Loop(lobbyTheme);
        }

        private AudioSource Loop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = 0;
            source.clip = clip;
            source.loop = true;
            return source;
        }

        private void OnEnable()
        {
            if (game != null) game.Feedback += OnFeedback;
        }

        private void OnDisable()
        {
            if (game != null) game.Feedback -= OnFeedback;
            foreach (var source in Sources()) if (source != null) source.Stop();
        }

        private System.Collections.Generic.IEnumerable<AudioSource> Sources()
        {
            yield return ui;
            yield return cityVoice;
            yield return musicVoice;
            yield return staticVoice;
            yield return hunterVoice;
            yield return mechanicalVoice;
        }

        /// <summary>Clip do component này tự tổng hợp; clip gán từ asset không nằm ở đây nên không bị hủy.</summary>
        private readonly System.Collections.Generic.List<AudioClip> synthesized = new();
        internal int SynthesizedClipCount => synthesized.Count;

        private void OnDestroy()
        {
            foreach (var source in Sources()) if (source != null) Destroy(source);
            foreach (var clip in synthesized) if (clip != null) Destroy(clip);
            synthesized.Clear();
        }

        private void OnFeedback(MissionCue cue)
        {
            switch (cue)
            {
                case MissionCue.ThreatEscalated: Play(alarm, 0.55f); break;
                case MissionCue.RelayLockdown: Play(lockdown, 0.7f); break;
                case MissionCue.RelayCompleted: Play(relayDone, 0.7f); break;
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
                if (state == GameState.Captured && lastState != GameState.Paused) Play(capture, 1);
                if (state == GameState.Complete) Play(success, 0.75f);
                if (state == GameState.Failed) Play(timeout, 0.75f);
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
                hunterVoice.pitch = 0.92f + 0.14f * (float)footsteps.NextDouble();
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
                SetPlaying(staticVoice, playing && StaticIntensity > 0);
            }
            if (mechanicalVoice == null) return;
            // Âm cơ khí khi Hunter hoạt động; choáng thì im. Cao độ tăng nhẹ theo cấp để nghe ra Hunter mạnh hơn.
            bool active = playing && game.level.hunter.Current != HunterState.Stunned;
            mechanicalVoice.volume = Level * 0.5f;
            mechanicalVoice.pitch = 1 + 0.06f * (game.Mission.Threat - 1);
            SetPlaying(mechanicalVoice, active);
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
            musicVoice.volume = GameSettings.Current.music * 0.48f * CityLevel;
            SetPlaying(cityVoice, CityLevel > 0);
            SetPlaying(musicVoice, CityLevel > 0);
        }

        private static void SetPlaying(AudioSource source, bool active)
        {
            if (active && !source.isPlaying) source.Play();
            else if (!active && source.isPlaying) source.Stop();
        }

        private void ResetRun()
        {
            lastData = game.Mission.ValidData;
            stepTimer = beatTimer = beepTimer = 0;
        }

        internal void ConfirmSelection() => Play(menuClick, 0.4f);

        private void Play(AudioClip clip, float scale)
        {
            if (clip != null) ui.PlayOneShot(clip, Level * scale);
        }
    }
}
