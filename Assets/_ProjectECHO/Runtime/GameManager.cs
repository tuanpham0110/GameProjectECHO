using UnityEngine;

namespace ProjectEcho
{
    public enum MissionCue { ThreatEscalated, RelayLockdown, ExitOpened, DoorUnlocked, DoorUnlockCancelled, RelayCompleted }

    public sealed class GameManager : MonoBehaviour
    {
        public LevelManager level;
        public GameStateMachine State { get; } = new();
        public MissionManager Mission { get; private set; }
        public InventorySystem Inventory { get; private set; }
        public TimerSystem Timer { get; } = new();
        /// <summary>Kỹ năng đang chọn ở màn chuẩn bị; chọn là trang bị luôn (GDD 6.6.3, mockup UI tr. 14 không có bước xác nhận).</summary>
        public Skill Selected { get; private set; }
        public Skill Equipped { get; private set; }
        public bool IsRunning => State.Current is GameState.Playing or GameState.Captured;
        public bool CanAct => State.Current == GameState.Playing;
        public bool CanStart => State.Current == GameState.Briefing &&
            (Selected != Skill.None ? IsUnlocked(Selected) : !HasUnlockedSkill());
        public bool CanBeCaptured => CanAct && !captureSuppressed && spawnProtection <= 0 && !level.player.IsSafelyHidden;
        /// <summary>Chỉ <see cref="PerformanceProbe"/> dùng: Hunter vẫn đuổi nhưng không bắt, để đo hết tuyến ở Lockdown.</summary>
        internal bool captureSuppressed;
        public string Status { get; private set; }
        public string EvidenceReadout { get; private set; }
        public event System.Action<MissionCue> Feedback;
        private float evidenceReadoutRemaining;
        /// <summary>
        /// 0..1: màn hình tối dần khi bị bắt rồi sáng lại ở điểm xuất phát (GDD 6.9.5: hiệu ứng bắt giữ;
        /// fade tối rồi sáng lại).
        /// </summary>
        public float CaptureProgress => 1 - Mathf.Clamp01(captureRemaining / Mathf.Max(0.01f, level.rules.captureSeconds));
        public float CaptureFade => State.Current == GameState.Captured
            ? Mathf.InverseLerp(0.8f, 1, CaptureProgress)
            : spawnProtection > 0 && Captures + armorSaves > 0 ? spawnProtection / Mathf.Max(0.01f, level.rules.spawnProtection) : 0;
        private int armorSaves;
        public int Captures { get; private set; }
        /// <summary>Số gói dữ liệu mất ở lần bị bắt gần nhất (banner "Bạn đã bị bắt").</summary>
        public int LastCaptureLost { get; private set; }
        /// <summary>Lần bị bắt gần nhất được Giáp bảo vệ.</summary>
        public bool LastCaptureArmored { get; private set; }
        public bool LastCaptureCancelledRelay { get; private set; }
        /// <summary>ESC: UI đóng cửa sổ con (Hiển thị, Điều khiển) trước; trả về true nếu đã xử lý.</summary>
        public System.Func<bool> BackOverride;
        /// <summary>Kết quả lượt vừa kết thúc (Complete hoặc Failed), dùng cho màn kết quả.</summary>
        public LevelResult LastResult { get; private set; }
        /// <summary>Sao tốt nhất đã lưu của Level hiện tại (0 nếu chưa hoàn thành).</summary>
        public int BestStars => profile.completed.Find(entry => entry != null && entry.id == level.rules.levelId)?.bestStars ?? 0;
        /// <summary>Sao tốt nhất đã lưu của một Level bất kỳ (0 nếu chưa hoàn thành).</summary>
        public int StarsOf(string levelId) => profile.completed.Find(entry => entry != null && entry.id == levelId)?.bestStars ?? 0;
        /// <summary>Tổng xu trong hồ sơ.</summary>
        public int Coins => profile.coins;
        /// <summary>Số Level đã hoàn thành ít nhất một lần.</summary>
        public int CompletedLevels => profile.completed.FindAll(entry => entry != null && entry.bestStars > 0).Count;
        /// <summary>Số vật phẩm cốt truyện đã từng nhặt.</summary>
        public int LoreCount => profile.lore.Count;
        private SaveSystem save;
        private SaveProfile profile;
        private float captureRemaining;
        private float spawnProtection;
        private float statusRemaining;
        private bool wasInRelay;

        private void Awake()
        {
            LoadProfile(SaveSystem.ForPlayer(Application.persistentDataPath));
            Mission = new MissionManager(level.rules);
            Inventory = new InventorySystem();
            // GDD 4.3.9, 6.9.5: phản hồi âm thanh. Scene dựng trước khi có component này nên tự thêm nếu thiếu.
            if (!TryGetComponent<AudioFeedback>(out _)) gameObject.AddComponent<AudioFeedback>().game = this;
            // Cửa, tủ và Animator nhân vật đọc Pause từ đây (GameClock) để đứng yên cùng logic gameplay.
            GameClock.Attach(this);
            SyncCursor();
        }

        private void OnDestroy() => GameClock.Detach(this);

        internal void LoadProfile(SaveSystem persistence)
        {
            save = persistence;
            profile = save.Load();
            profileDirty = false;
        }

        /// <summary>
        /// Chuyển sang hồ sơ tạm trong <paramref name="directory"/> (chụp lại hồ sơ hiện có để giao diện giữ nguyên). Từ đó mọi lần
        /// ghi (nhặt lore, mua, thắng, thoát game) chỉ đụng thư mục tạm, không đụng hồ sơ người chơi. Dùng cho đo hiệu năng.
        /// </summary>
        internal void IsolateProfile(string directory)
        {
            var isolated = new SaveSystem(directory);
            isolated.Save(profile);
            LoadProfile(isolated);
        }

        private void Update()
        {
            if (level.player.input.Pause.WasPressedThisFrame() && !(BackOverride?.Invoke() ?? false))
            {
                // GDD 2.2.3.1: ESC mở Pause hoặc đóng cửa sổ hiện tại (màn chuẩn bị nhiệm vụ quay về menu chính).
                if (State.Current == GameState.Briefing) OpenMainMenu();
                else TogglePause();
            }
            if (!IsRunning) return;
            Step(Time.deltaTime);
        }

        public void Step(float delta)
        {
            if (!IsRunning || delta <= 0) return;
            evidenceReadoutRemaining = Mathf.Max(0, evidenceReadoutRemaining - delta);
            if (evidenceReadoutRemaining <= 0) EvidenceReadout = null;
            Timer.Tick(delta);
            if (Timer.Expired)
            {
                LastResult = LevelResult.Evaluate(false, 0, level.rules.timeLimit, Captures);
                State.MoveTo(GameState.Failed);
                if (profileDirty) Persist();
                SyncCursor();
                return;
            }
            statusRemaining -= delta;
            if (statusRemaining <= 0) Status = null;
            spawnProtection = Mathf.Max(0, spawnProtection - delta);
            // GDD 4.5.7: hoạt ảnh mở cổng chạy theo thời gian game (dừng khi Pause).
            bool opening = level.exit.State == ExitGateState.Opening;
            level.exit.Tick(delta);
            if (opening && level.exit.IsOpen) Feedback?.Invoke(MissionCue.ExitOpened);
            if (State.Current == GameState.Captured)
            {
                captureRemaining -= delta;
                if (captureRemaining <= 0)
                {
                    level.RespawnPlayer();
                    State.MoveTo(GameState.Playing);
                    spawnProtection = level.rules.spawnProtection;
                }
                return;
            }
            bool inRelay = level.IsInRelayRange;
            if (Mission.Relay == RelayState.Transmitting && inRelay != wasInRelay)
                Notify(inRelay ? "Tiếp tục truyền." : "Ra khỏi vùng Relay. Tiến độ được giữ, quay lại để truyền tiếp.");
            wasInRelay = inRelay;
            if (Mission.TickRelay(delta, inRelay))
            {
                level.SyncWorld();
                Feedback?.Invoke(MissionCue.RelayCompleted);
                if (level.exit.IsOpen) Feedback?.Invoke(MissionCue.ExitOpened); // Cổng không có thời gian mở.
                Notify($"Truyền hoàn tất. Đi đến cổng thoát ({level.rules.exitLocation}).", 5);
            }
            // GDD 4.5.7: Extraction chỉ xảy ra khi TAY đi vào lối thoát (passage) của cổng đang Open.
            if (Mission.CanExit && level.exit.IsOpen && level.IsAtExit) TryExit();
        }

        public void OpenBriefing()
        {
            if (!State.MoveTo(GameState.Briefing)) return;
            // Rời sảnh rồi quay lại vẫn giữ kỹ năng đã chọn nếu còn hợp lệ (EC-12). Chưa có thì chọn sẵn kỹ năng dùng gần nhất.
            if (!IsUnlocked(Selected)) Selected = IsUnlocked(profile.lastSkill) ? profile.lastSkill : Skill.None;
            SyncCursor();
        }

        public void OpenMainMenu()
        {
            if (!State.MoveTo(GameState.MainMenu)) return;
            if (profileDirty) Persist(); // ghi lại phần chưa lưu được (ví dụ lore khi đĩa lỗi tạm thời)
            if (!IsUnlocked(Selected)) Selected = Skill.None;
            SyncCursor();
        }

        /// <summary>Kỹ năng đã mua nâng cấp (GDD 4.1.7).</summary>
        public bool IsUpgraded(Skill skill) => SaveSystem.IsValidSkill(skill) && profile.upgrades.Contains(skill);

        /// <summary>Lý do chưa mua được nâng cấp, null nếu mua được. Chỉ mua ở sảnh/chuẩn bị, không mua giữa lượt.</summary>
        public string UpgradeBlocker(Skill skill) =>
            !SaveSystem.IsValidSkill(skill) ? "Kỹ năng không hợp lệ."
            : IsUpgraded(skill) ? "Đã nâng cấp tối đa."
            : !IsUnlocked(skill) ? "Kỹ năng chưa mở khóa."
            : IsRunning || State.Current == GameState.Paused ? "Không nâng cấp trong lúc chơi."
            : profile.coins < level.player.tuning.upgradePrice ? $"Cần {level.player.tuning.upgradePrice} xu, đang có {profile.coins} xu."
            : null;

        /// <summary>Mua bậc nâng cấp bằng xu (GDD 4.1.7) và lưu hồ sơ ngay.</summary>
        public bool BuyUpgrade(Skill skill) => BuyUpgrade(skill, out _);

        /// <summary>
        /// Mua bậc nâng cấp và ghi hồ sơ ngay. Không ghi được thì hoàn lại giao dịch (xu và bậc nâng cấp) để người chơi không
        /// thấy "đã nâng cấp" mà lần sau mở game lại mất; <paramref name="error"/> nêu lý do cho UI.
        /// </summary>
        public bool BuyUpgrade(Skill skill, out string error)
        {
            error = UpgradeBlocker(skill);
            if (error != null) return false;
            int price = level.player.tuning.upgradePrice;
            profile.coins -= price;
            profile.upgrades.Add(skill);
            if (Persist()) return true;
            profile.coins += price;
            profile.upgrades.Remove(skill);
            error = "Không lưu được hồ sơ nên chưa nâng cấp. Xu được giữ nguyên, hãy thử lại.";
            return false;
        }

        /// <summary>Dữ liệu cốt truyện đã từng nhặt (theo ID), giữ qua các lượt.</summary>
        public bool HasLore(string id) => !string.IsNullOrWhiteSpace(id) && profile.lore.Contains(id);

        public bool IsUnlocked(Skill skill) => SaveSystem.IsValidSkill(skill) &&
            (profile.unlocked.Contains(skill) || Campaign.EarnedBefore(skill, level.rules.levelId) || (level.rules.playtestSkills != null && System.Array.IndexOf(level.rules.playtestSkills, skill) >= 0));

        private bool HasUnlockedSkill() =>
            IsUnlocked(Skill.BurstSprint) || IsUnlocked(Skill.Dash) || IsUnlocked(Skill.HunterSensor);

        public void Select(Skill skill)
        {
            if (State.Current != GameState.Briefing || !IsUnlocked(skill)) return;
            Selected = skill;
        }

        public void StartRun()
        {
            if (!CanStart || !State.MoveTo(GameState.Playing)) return;
            Equipped = Selected;
            Status = null;
            EvidenceReadout = null;
            evidenceReadoutRemaining = 0;
            // Nhớ kỹ năng dùng gần nhất làm mặc định ở sảnh, kể cả khi lượt này thất bại.
            if (profile.lastSkill != Equipped)
            {
                profile.lastSkill = Equipped;
                Persist();
            }
            Mission = new MissionManager(level.rules);
            Inventory = new InventorySystem();
            Timer.Start(level.rules.timeLimit);
            Captures = 0;
            armorSaves = 0;
            LastCaptureLost = 0;
            LastCaptureArmored = false;
            LastCaptureCancelledRelay = false;
            wasInRelay = false;
            spawnProtection = level.rules.spawnProtection;
            level.ResetRun();
            SyncCursor();
        }

        /// <summary>Chơi lại ngay với kỹ năng đã chọn; nếu cần chọn lại kỹ năng thì dừng ở màn chuẩn bị.</summary>
        public void Restart()
        {
            if (State.Current is not (GameState.Paused or GameState.Complete or GameState.Failed)) return;
            if (profileDirty) Persist();
            OpenBriefing();
            if (CanStart) StartRun();
        }

        public void TogglePause()
        {
            if (State.Current == GameState.Paused) State.Resume();
            else if (IsRunning) State.MoveTo(GameState.Paused);
            SyncCursor();
        }

        public bool Collect(string id, string label = null, MissionDataType category = MissionDataType.ResearchFile, string snippet = null)
        {
            int previousThreat = Mission.Threat;
            if (!CanAct || !Mission.Collect(id, category, label, snippet)) return false;
            bool newLore = !string.IsNullOrWhiteSpace(id) && !profile.lore.Contains(id);
            if (newLore) profile.lore.Add(id);
            string categoryName = DataPickup.CategoryName(category);
            // Nhãn trùng tên loại (vd "Access Key · Access Key") chỉ hiện một lần.
            EvidenceReadout = string.IsNullOrWhiteSpace(label) || label == categoryName ? categoryName : $"{categoryName} · {label}";
            if (!string.IsNullOrWhiteSpace(snippet)) EvidenceReadout += "\n" + snippet;
            evidenceReadoutRemaining = level.rules.evidenceReadoutSeconds;
            level.SyncWorld();
            if (Mission.Threat > previousThreat) Feedback?.Invoke(MissionCue.ThreatEscalated);
            if (Mission.ValidData >= Mission.RequiredData)
                Notify($"Đủ dữ liệu. Hunter chuyển LOCKDOWN. Đến Data Relay ({level.rules.relayLocation}).", 5);
            else Notify($"Đã nhặt {label ?? "gói dữ liệu"} ({Mission.ValidData}/{Mission.RequiredData}).");
            // Lore lưu bền ngay khi nhặt (thoát đột ngột vẫn giữ). Ghi lỗi thì cờ dirty giữ lại để ghi lại ở lần lưu sau.
            if (newLore) Persist();
            return true;
        }

        public void BeginRelay()
        {
            if (!CanAct || !level.IsInRelayRange) return;
            if (Mission.BeginRelay())
            {
                wasInRelay = true;
                level.SyncWorld();
                Feedback?.Invoke(MissionCue.RelayLockdown);
                level.EmitNoise(level.relay.transform.position, level.rules.relayNoiseRadius);
                Notify("Đang truyền, Relay phát tiếng ồn. Hunter tới thì rời vùng, tiến độ được giữ.", 4);
            }
            else if (Mission.Relay == RelayState.Idle)
                Notify($"Cần thêm {Mission.RequiredData - Mission.ValidData} gói dữ liệu.");
        }

        public bool TryCapture()
        {
            if (!CanBeCaptured || !State.MoveTo(GameState.Captured)) return false;
            bool armored = Inventory.Use(SupportItem.Armor);
            bool transmitting = Mission.Relay == RelayState.Transmitting;
            bool delivered = Mission.Relay == RelayState.Complete;
            int lost = Mission.ApplyCapture(armored, count => Random.Range(0, count)).Count;
            LastCaptureLost = lost;
            LastCaptureArmored = armored;
            LastCaptureCancelledRelay = transmitting && Mission.Relay == RelayState.Idle;
            // GDD 2.5.5 trường hợp 1: có Giáp thì không tính là bị Hunter bắt.
            if (!armored) Captures++;
            else armorSaves++;
            captureRemaining = level.rules.captureSeconds;
            level.player.OnCaptured();
            level.SyncWorld();
            // GDD 6.9.5: thông báo mất 2 dữ liệu và số vật phẩm còn lại.
            string message = armored ? "Giáp đã bảo vệ dữ liệu." : lost > 0
                ? $"Bị bắt. Mất {lost} dữ liệu, còn {Mission.ValidData}/{Mission.RequiredData}. Gói bị mất trở về chỗ cũ."
                : "Bị bắt.";
            if (LastCaptureCancelledRelay) message += armored ? " Nhấn F tại Relay để truyền lại từ đầu." : " Truyền bị hủy.";
            else if (delivered && Mission.Relay != RelayState.Complete) message += " Dữ liệu đã truyền bị lỗi, cổng đóng lại.";
            // GDD 6.9.5: thông báo bị bắt nêu rõ đồng hồ tiếp tục chạy.
            message += " Đồng hồ vẫn chạy.";
            Notify(message, captureRemaining + 4);
            return true;
        }

        /// <summary>
        /// Hoàn thành màn (Extraction, GDD 4.5.7). Mọi đường thắng đều phải thỏa cùng điều kiện: Relay đã truyền xong, cổng
        /// Open và TAY đã vào vùng lối thoát (<see cref="LevelManager.IsAtExit"/>). Đứng trước cổng bấm F thì chỉ được nhắc.
        /// </summary>
        public bool TryExit()
        {
            if (!CanAct || Timer.Expired || !Mission.CanExit || !level.exit.IsOpen || !level.IsAtExit)
            {
                if (CanAct && !Mission.CanExit) Notify("Cổng khóa. Hoàn tất truyền dữ liệu trước.");
                else if (CanAct && level.exit.State == ExitGateState.Opening) Notify("Cổng đang mở.", 1.5f);
                else if (CanAct && level.exit.IsOpen) Notify("Cổng đã mở. Đi qua cổng để thoát.", 2);
                return false;
            }
            State.MoveTo(GameState.Complete);
            // GDD 4.5.7: Extraction — hệ thống xác nhận TAY đã thoát khỏi Level.
            level.exit.Extract();
            LastResult = LevelResult.Evaluate(true, Timer.Remaining, level.rules.timeLimit, Captures);
            var record = profile.completed.Find(entry => entry != null && entry.id == level.rules.levelId);
            if (record == null)
            {
                record = new LevelRecord { id = level.rules.levelId };
                profile.completed.Add(record);
            }
            record.bestRemaining = Mathf.Max(record.bestRemaining, Timer.Remaining);
            record.bestStars = Mathf.Max(record.bestStars, LastResult.Stars);
            profile.coins += LastResult.Coins;
            var unlock = level.rules.completionUnlock;
            if (unlock != Skill.None && !profile.unlocked.Contains(unlock)) profile.unlocked.Add(unlock);
            Persist();
            SyncCursor();
            return true;
        }

        /// <summary>Lần ghi hồ sơ gần nhất thất bại (đĩa đầy, không có quyền ghi…). Màn kết quả báo cho người chơi.</summary>
        public bool SaveFailed { get; private set; }
        /// <summary>Hồ sơ trong bộ nhớ có thay đổi chưa ghi được xuống đĩa; lần lưu kế tiếp (hoặc khi thoát game) ghi lại.</summary>
        public bool HasUnsavedChanges => profileDirty;
        private bool profileDirty;

        /// <summary>Ghi toàn bộ hồ sơ. Chỉ xóa cờ dirty khi ghi thành công; trả về kết quả ghi thật.</summary>
        private bool Persist()
        {
            profileDirty = true;
            bool saved = save.Save(profile);
            SaveFailed = !saved;
            if (saved) profileDirty = false;
            else Notify("Không lưu được hồ sơ. Sẽ thử ghi lại ở lần lưu sau.", 6);
            return saved;
        }

        /// <summary>Phát tín hiệu phản hồi (âm thanh) từ thiết bị trong Level, ví dụ cửa khóa.</summary>
        public void Raise(MissionCue cue) => Feedback?.Invoke(cue);

        public void Notify(string message, float seconds = 3)
        {
            Status = message;
            statusRemaining = seconds;
        }

        private void SyncCursor()
        {
            Cursor.lockState = IsRunning ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !IsRunning;
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnApplicationQuit()
        {
            if (profileDirty) Persist();
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
