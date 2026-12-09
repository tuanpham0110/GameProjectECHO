using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectEcho
{
    /// <summary>
    /// HUD và menu dựng bằng code theo mockup UI (Docs/pdf24_merged.pdf): HUD trong màn chơi, Hunter Lv.1–4, bị bắt,
    /// Level Complete, Game Over, Tạm dừng, Điều khiển, Hiển thị. Phần menu ở GameplayHud.Menus.cs.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
    public sealed partial class GameplayHud : MonoBehaviour
    {
        public GameManager game;
        public EventSystem eventSystem;

        private static readonly SupportItem[] Slots = { SupportItem.Emp, SupportItem.Stun, SupportItem.Decoy, SupportItem.Smoke };
        private const float MinimapRadius = 86;
        private const float MinimapRange = 22;

        private Font font, fontBold, fontTitle, fontMono;
        private CanvasScaler scaler;
        private Image brightness;
        private RectTransform hud;
        /// <summary>Lớp menu phủ kín canvas: nền, ảnh sảnh, lớp tối.</summary>
        private RectTransform menuRoot;
        /// <summary>Khung thiết kế 1920×1080 của lần dựng menu hiện tại, con của <see cref="menuRoot"/>; mọi màn dựng vào đây.</summary>
        private RectTransform menu;
        private Camera viewCamera;
        private AudioFeedback feedback;
        private GameState visibleState = (GameState)(-1);
        private System.Func<bool> back;

        // Góc trên trái: dữ liệu và cấp Hunter.
        private Text dataCount;
        private Text hunterLevel;
        private readonly Image[] threatSegments = new Image[4];
        private Text objective;
        private Text warning;
        // Đồng hồ.
        private Image timerWing;
        private Image timerWingEdge;
        private Image timerBoxEdge;
        private Text time;
        private Text missionBanner;
        private MissionManager observedMission;
        private float missionCueRemaining;
        private RectTransform relayPanel;
        private RectTransform relayFill;
        private Text relayLabel;
        // Minimap.
        private RectTransform objectiveMarker;
        private RectTransform signalMarker;
        private RectTransform hunterMarker;
        private Image hunterPing;
        private Text minimapLabel;
        // Kỹ năng và Scanner.
        private Image skillIcon;
        private RawImage skillArt;
        private Image skillRing;
        private Text skillTime;
        private Text skillName;
        private Skill shownSkill = (Skill)(-1);
        private RectTransform scannerFill;
        private Image scannerIcon;
        private Text scannerLabel;
        // Vật phẩm.
        private Image bigIcon;
        private Text bigCount;
        private Text bigName;
        private readonly Image[] slotFrames = new Image[4];
        private readonly Image[] slotIcons = new Image[4];
        private readonly Text[] slotCounts = new Text[4];
        private RectTransform armorChip;
        private Text armorText;
        // Tương tác.
        private RectTransform interactChip;
        private Image interactHold;
        private Text interactLabel;
        private RectTransform hideChip;
        private Text hideLabel;
        private RectTransform hidePromptChip;
        private Text hidePromptText;
        // Phản hồi.
        private Image captureFade;
        private RawImage screenNoise;
        private Image dangerEdge;
        private readonly RawImage[] glitch = new RawImage[7];
        private float glitchNext;
        private RectTransform captureBanner;
        private Text captureDetail;
        private float captureBannerRemaining;
        private Text toast;
        private Text evidenceToast;
        // Chỉ đường.
        private float routeRefresh;
        private string route;
        private NavMeshPath routePath;
        private Vector3[] routeCorners = new Vector3[32];
        private MissionStage routeStage = (MissionStage)(-1);
        // Giá trị đang hiển thị: chỉ dựng lại chữ khi số hiển thị đổi (tránh cấp phát chuỗi và dựng lại mesh chữ mỗi frame).
        private int shownSeconds = -1, shownData = -1, shownRequired = -1, shownThreat = -1;
        private bool shownAlarm;

        private static readonly Color ink = new(0.9f, 0.96f, 0.98f);
        private static readonly Color muted = new(0.58f, 0.71f, 0.76f);
        private static readonly Color cyan = new(0.31f, 0.89f, 0.95f);
        private static readonly Color teal = new(0.08f, 0.89f, 0.82f);
        private static readonly Color orange = new(1f, 0.6f, 0.12f);
        private static readonly Color gold = new(1f, 0.76f, 0.22f);
        private static readonly Color red = new(1f, 0.27f, 0.24f);
        private static readonly Color dark = new(0.02f, 0.07f, 0.085f, 0.88f);
        private static readonly Color panelFill = new(0.03f, 0.1f, 0.12f, 0.97f);
        private static readonly Vector2 Center = Vector2.one * 0.5f;

        private void Awake()
        {
            // Kiểu chữ theo UI Design Full tr. 22: tiêu đề SUSE Bold, nội dung Inter Medium, nhãn đậm Inter Bold, nút/tab SUSE Mono Bold.
            // Thiếu file font thì quay về font dựng sẵn của Unity (đậm giả bằng FontStyle.Bold).
            var builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font = Resources.Load<Font>("Fonts/Inter-Medium");
            fontBold = Resources.Load<Font>("Fonts/Inter-Bold");
            fontTitle = Resources.Load<Font>("Fonts/SUSE-Bold");
            if (font == null) font = builtin;
            if (fontBold == null) fontBold = font;
            if (fontTitle == null) fontTitle = fontBold;
            // Nhãn nút, tab, nav và số liệu HUD dùng SUSE Mono Bold như mockup (Full tr. 6, 12, 13, 24).
            fontMono = Resources.Load<Font>("Fonts/SUSEMono-Bold");
            if (fontMono == null) fontMono = fontBold;
            scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.matchWidthOrHeight = 0.5f;
            GameSettings.ApplyStoredScreen();
            var root = (RectTransform)transform;
            brightness = Image(Stretched("Brightness", root), Color.clear);
            hud = Stretched("HUD", root);
            BuildHud();
            menuRoot = Stretched("Menu", root);
            ApplySettings();
        }

        private void OnEnable()
        {
            GameSettings.Changed += ApplySettings;
            if (game == null) return;
            game.Feedback += OnFeedback;
            back ??= CloseOverlay;
            game.BackOverride = back;
        }

        /// <summary>Texture nhiễu do HUD tự tạo; hủy cùng HUD. Bản sao VolumeProfile lúc chạy do GraphicsOptions giữ, cũng trả lại.</summary>
        private Texture2D noiseTexture;
        internal Texture2D NoiseTextureForTests => noiseTexture;

        private void OnDestroy()
        {
            if (noiseTexture != null) Destroy(noiseTexture);
            noiseTexture = null;
            GraphicsOptions.Release();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= ApplySettings;
            if (game == null) return;
            game.Feedback -= OnFeedback;
            if (game.BackOverride == back) game.BackOverride = null;
        }

        private void ApplySettings()
        {
            scaler.referenceResolution = new Vector2(1920, 1080) / GameSettings.UiScale;
            float alpha = (1 - GameSettings.Current.brightness) * 0.7f;
            brightness.color = new Color(0, 0, 0, alpha);
            brightness.enabled = alpha > 0.001f;
            GraphicsOptions.Apply(GameSettings.Current);
        }

        private void Update()
        {
            if (visibleState != game.State.Current)
            {
                visibleState = game.State.Current;
                overlay = Overlay.None;
                menuDirty = true;
            }
            if (menuDirty)
            {
                menuDirty = false;
                RebuildMenu();
            }
            FitMenu();
            if (visibleState == GameState.Briefing) UpdateBriefing();
            if (game.IsRunning) UpdateHud();
        }

        private void UpdateHud()
        {
            var mission = game.Mission;
            var level = game.level;
            var player = level.player;
            var equipment = player.equipment;
            if (observedMission != mission)
            {
                observedMission = mission;
                missionCueRemaining = 0;
                captureBannerRemaining = 0;
            }

            // Banner tăng cấp cũ không còn đúng sau khi bị bắt (mất dữ liệu làm cấp Hunter giảm).
            if (visibleState == GameState.Captured) missionCueRemaining = 0;
            // Phản hồi toàn màn hình: tối khi bị bắt, nhiễu khi Hunter tới gần, viền đỏ và glitch ở Lv.4.
            missionCueRemaining = Mathf.Max(0, missionCueRemaining - Time.deltaTime);
            missionBanner.gameObject.SetActive(missionCueRemaining > 0);
            captureFade.color = new Color(0, 0, 0, Mathf.SmoothStep(0, 0.8f, game.CaptureFade));
            if (feedback == null) feedback = game.GetComponent<AudioFeedback>();
            float noiseLevel = feedback != null ? feedback.StaticIntensity : 0;
            screenNoise.color = new Color(0.75f, 0.92f, 1, NoiseAlpha(noiseLevel));
            if (noiseLevel > 0) screenNoise.uvRect = new Rect(Random.value, Random.value, 4, 2.25f);
            bool danger = mission.Threat >= 4;
            dangerEdge.enabled = danger;
            if (danger) dangerEdge.color = new Color(red.r, red.g, red.b, 0.6f + 0.25f * Mathf.Sin(Time.unscaledTime * 4));
            UpdateGlitch(danger ? Mathf.Max(0.45f, noiseLevel) : noiseLevel);

            // Đồng hồ: đỏ ở Lv.4 hoặc còn 30 giây.
            int seconds = Mathf.CeilToInt(game.Timer.Remaining);
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                time.text = MissionGuide.Clock(seconds);
            }
            bool alarm = danger || seconds <= 30;
            if (alarm != shownAlarm || shownThreat < 0)
            {
                shownAlarm = alarm;
                time.color = alarm ? red : ink;
                timerBoxEdge.color = timerWingEdge.color = alarm ? red : cyan;
                timerWing.color = alarm ? new Color(0.2f, 0.02f, 0.02f, 0.85f) : dark;
            }

            // Dữ liệu và cấp Hunter.
            if (mission.ValidData != shownData || mission.RequiredData != shownRequired)
            {
                shownData = mission.ValidData;
                shownRequired = mission.RequiredData;
                dataCount.text = $"{shownData}/{shownRequired}";
            }
            if (mission.Threat != shownThreat)
            {
                shownThreat = mission.Threat;
                hunterLevel.text = $"HUNTER <color=#{ColorUtility.ToHtmlStringRGB(ThreatColor(shownThreat))}>LV.{shownThreat}</color>";
                for (int i = 0; i < threatSegments.Length; i++)
                    threatSegments[i].color = i < shownThreat ? ThreatColor(i + 1) : new Color(0.1f, 0.2f, 0.23f, 0.9f);
            }
            var stage = MissionGuide.StageOf(mission);
            RefreshRoute(stage);
            var signal = equipment.ScannerOn ? NearestData() : null;
            objective.text = MissionGuide.Objective(mission, level.rules, level.IsInRelayRange, route, signal != null ? SignalText(signal) : null);
            warning.text = HunterStatus(mission.Threat);
            warning.color = level.hunter.EnrageRemaining > 0 || level.hunter.Current == HunterState.Chase ? red : ThreatColor(mission.Threat);

            UpdateMinimap(stage, signal);
            UpdateSkill();
            UpdateItems();
            UpdatePrompts();

            // Bị bắt: banner "BẠN ĐÃ BỊ BẮT" giữ thêm một lúc sau khi hồi sinh.
            if (visibleState == GameState.Captured) captureBannerRemaining = 1.6f;
            else captureBannerRemaining = Mathf.Max(0, captureBannerRemaining - Time.deltaTime);
            captureBanner.gameObject.SetActive(captureBannerRemaining > 0);
            captureDetail.text = game.LastCaptureArmored ? "Giáp đã bảo vệ dữ liệu"
                : game.LastCaptureLost > 0 ? $"Mất {game.LastCaptureLost} Data" : "Không mất Data";

            toast.text = visibleState == GameState.Captured ? "" : game.Status ?? "";
            string readout = game.EvidenceReadout ?? "";
            evidenceToast.text = readout.Length > 180 ? readout.Substring(0, 177) + "…" : readout;

            relayPanel.gameObject.SetActive(stage != MissionStage.Collect);
            relayLabel.text = stage switch
            {
                MissionStage.Exit => "CỔNG THOÁT ĐÃ MỞ" + (route != null ? $"  ·  {route}" : ""),
                MissionStage.Relay => "ĐẾN DATA RELAY" + (route != null ? $"  ·  {route}" : ""),
                _ => $"LOCKDOWN · DATA RELAY  {Mathf.FloorToInt(mission.RelayProgress * 100)}%" + (level.IsInRelayRange ? "" : "   ·   TẠM DỪNG")
            };
            relayLabel.color = stage == MissionStage.Transmit ? ThreatColor(4) : stage == MissionStage.Exit ? new Color(0.3f, 1, 0.55f) : ink;
            relayFill.anchorMax = new Vector2(mission.RelayProgress, 1);
        }

        private string HunterStatus(int threat)
        {
            var hunter = game.level.hunter;
            string text = TierLabel(threat);
            if (hunter.Current == HunterState.Chase) text = "⚠ BỊ PHÁT HIỆN  ·  " + text;
            else if (hunter.Current is HunterState.Stunned or HunterState.Recovery)
                text = $"HUNTER BỊ CHOÁNG {Mathf.CeilToInt(hunter.StunRemaining)}s  ·  " + text;
            if (hunter.LuredBy != null) text = "HUNTER BỊ DECOY DỤ  ·  " + text;
            if (hunter.SmokeRemaining > 0) text = $"HUNTER MẤT PHƯƠNG HƯỚNG {Mathf.CeilToInt(hunter.SmokeRemaining)}s  ·  " + text;
            if (hunter.EmpRemaining > 0) text = $"EMP: HUNTER CHẬM {Mathf.CeilToInt(hunter.EmpRemaining)}s  ·  " + text;
            if (hunter.EnrageRemaining > 0) text = $"HUNTER NỔI GIẬN {Mathf.CeilToInt(hunter.EnrageRemaining)}s  ·  " + text;
            return text;
        }

        private void UpdateGlitch(float level)
        {
            bool on = level > 0.3f;
            if (!on)
            {
                foreach (var stripe in glitch) stripe.enabled = false;
                return;
            }
            glitchNext -= Time.unscaledDeltaTime;
            if (glitchNext > 0) return;
            glitchNext = Random.Range(0.05f, 0.12f);
            foreach (var stripe in glitch)
            {
                stripe.enabled = Random.value < 0.15f + level * 0.35f;
                if (!stripe.enabled) continue;
                var rect = stripe.rectTransform;
                float y = Random.value;
                float x = Random.Range(0, 0.55f);
                rect.anchorMin = new Vector2(x, y);
                rect.anchorMax = new Vector2(Mathf.Min(1, x + Random.Range(0.2f, 0.6f)), y);
                rect.sizeDelta = new Vector2(0, Random.Range(3f, 14f));
                stripe.uvRect = new Rect(Random.value, Random.value, Random.Range(2f, 6f), 0.05f);
                stripe.color = Random.value < 0.5f ? new Color(0.3f, 1, 1, 0.25f * level) : new Color(1, 0.2f, 0.5f, 0.2f * level);
            }
        }

        private void UpdateMinimap(MissionStage stage, DataPickup signal)
        {
            var level = game.level;
            var player = level.player;
            Transform target = stage switch
            {
                MissionStage.Exit => level.exit.passage != null ? level.exit.passage : level.exit.transform,
                MissionStage.Collect => null,
                _ => level.relay.transform
            };
            Place(objectiveMarker, target != null ? target.position : null);
            Place(signalMarker, signal != null ? signal.transform.position : null);
            var equipment = player.equipment;
            bool sensing = equipment.SkillActive && game.Equipped == Skill.HunterSensor;
            hunterMarker.gameObject.SetActive(sensing && equipment.SensorLocalOffset.HasValue);
            if (sensing && equipment.SensorLocalOffset is Vector3 local)
            {
                hunterMarker.anchoredPosition = Vector2.ClampMagnitude(new Vector2(local.x, local.z) * (MinimapRadius / player.tuning.SensorRange(player.Upgraded(Skill.HunterSensor))), MinimapRadius);
                hunterPing.color = new Color(1, 0.28f, 0.19f, Mathf.Lerp(1, 0.35f, equipment.SensorPulseAge / player.tuning.sensorInterval));
                minimapLabel.text = $"HUNTER {local.magnitude:0.0} m · {MissionGuide.Direction(local)}";
                minimapLabel.color = red;
            }
            else
            {
                minimapLabel.text = sensing ? $"Không có Hunter trong {player.tuning.SensorRange(player.Upgraded(Skill.HunterSensor)):0} m"
                    : target != null && route != null ? $"{(stage == MissionStage.Exit ? "CỔNG" : "RELAY")} · {route}" : "";
                minimapLabel.color = sensing ? muted : ink;
            }
        }

        /// <summary>Đặt điểm đánh dấu theo hướng nhìn camera, kẹp ở mép minimap khi ở xa.</summary>
        private void Place(RectTransform marker, Vector3? world)
        {
            marker.gameObject.SetActive(world.HasValue);
            if (world is not Vector3 position) return;
            var player = game.level.player;
            Vector3 offset = position - player.transform.position;
            offset.y = 0;
            Vector3 local = Quaternion.Inverse(player.view.Heading) * offset;
            marker.anchoredPosition = Vector2.ClampMagnitude(new Vector2(local.x, local.z) * (MinimapRadius / MinimapRange), MinimapRadius);
        }

        private void UpdateSkill()
        {
            var player = game.level.player;
            var equipment = player.equipment;
            var tuning = player.tuning;
            Skill equipped = game.Equipped;
            if (shownSkill != equipped)
            {
                shownSkill = equipped;
                skillIcon.sprite = UiArt.Icon(SkillIcon(equipped));
                skillName.text = equipped == Skill.None ? "KHÔNG CÓ KỸ NĂNG" : SkillLabel(equipped).ToUpperInvariant();
                var texture = ArtTexture(SkillArt(equipped));
                skillArt.texture = texture;
                skillArt.enabled = texture != null;
                if (texture != null) skillArt.GetComponent<AspectRatioFitter>().aspectRatio = (float)texture.width / texture.height;
                skillIcon.enabled = texture == null;
            }
            // Tranh sáng khi sẵn sàng, tối khi đang hồi; đếm giây hiện trên tranh.
            if (skillArt.enabled)
                skillArt.color = equipment.SkillSeconds > 0 && !equipment.SkillActive ? new Color(0.3f, 0.34f, 0.38f, 1) : Color.white;
            bool upgraded = player.Upgraded(equipped);
            float active = tuning.Duration(equipped, upgraded);
            float cooldown = tuning.Cooldown(equipped, upgraded);
            if (equipped == Skill.None)
            {
                skillRing.fillAmount = 0;
                skillIcon.color = muted;
                skillTime.text = "";
            }
            else if (equipment.SkillActive)
            {
                skillRing.color = orange;
                skillRing.fillAmount = active > 0 ? equipment.SkillSeconds / active : 1;
                skillIcon.color = orange;
                skillTime.text = "";
            }
            else if (equipment.SkillSeconds > 0)
            {
                skillRing.color = muted;
                skillRing.fillAmount = cooldown > 0 ? 1 - equipment.SkillSeconds / cooldown : 0;
                skillIcon.color = new Color(1, 1, 1, 0.2f);
                skillTime.text = Mathf.CeilToInt(equipment.SkillSeconds).ToString();
            }
            else
            {
                skillRing.color = cyan;
                skillRing.fillAmount = 1;
                skillIcon.color = ink;
                skillTime.text = "";
            }

            float exposure = equipment.ScannerExposure / Mathf.Max(0.01f, tuning.scannerExposure);
            scannerFill.anchorMax = new Vector2(Mathf.Clamp01(exposure), 1);
            scannerFill.GetComponent<Image>().color = exposure > 0.75f ? red : equipment.ScannerOn ? cyan : muted;
            scannerIcon.color = equipment.ScannerOn ? cyan : muted;
            scannerLabel.text = equipment.ScannerCooldown > 0 ? $"SCANNER · HỒI {Mathf.CeilToInt(equipment.ScannerCooldown)}s"
                : equipment.ScannerSignalled ? "SCANNER · ĐÃ PHÁT SÓNG" : equipment.ScannerOn ? "SCANNER · BẬT" : "SCANNER · TẮT";
            scannerLabel.color = equipment.ScannerSignalled ? red : equipment.ScannerOn ? ink : muted;
        }

        private void UpdateItems()
        {
            var inventory = game.Inventory;
            var selected = game.level.player.equipment.SelectedItem;
            int selectedCount = inventory.Count(selected);
            bigIcon.sprite = UiArt.Icon(ItemIcon(selected));
            bigIcon.color = selectedCount > 0 ? ink : new Color(1, 1, 1, 0.3f);
            bigCount.text = selectedCount.ToString();
            bigName.text = PlayerEquipment.ItemName(selected).ToUpperInvariant();
            for (int i = 0; i < Slots.Length; i++)
            {
                int count = inventory.Count(Slots[i]);
                slotCounts[i].text = count.ToString();
                slotIcons[i].color = count > 0 ? ink : new Color(1, 1, 1, 0.28f);
                slotFrames[i].color = Slots[i] == selected ? orange : new Color(cyan.r, cyan.g, cyan.b, 0.55f);
            }
            int armor = inventory.Count(SupportItem.Armor);
            armorChip.gameObject.SetActive(armor > 0);
            armorText.text = $"GIÁP ×{armor}";
        }

        private void UpdatePrompts()
        {
            var player = game.level.player;
            bool free = visibleState == GameState.Playing && player.HidePrompt == null;
            var target = player.interaction.Target;
            bool interact = free && target != null && target.isActiveAndEnabled;
            interactChip.gameObject.SetActive(interact);
            if (interact)
            {
                interactChip.anchoredPosition = Project(target.Point + Vector3.up * 0.3f, new Vector2(0, -90));
                interactLabel.text = target.Prompt;
                interactHold.fillAmount = player.interaction.HoldProgress;
            }
            var hide = player.interaction.NearbyHide;
            bool showHide = free && hide != null && hide.isActiveAndEnabled;
            hideChip.gameObject.SetActive(showHide);
            if (showHide)
            {
                hideChip.anchoredPosition = interact ? interactChip.anchoredPosition + new Vector2(0, -72) : Project(hide.Point + Vector3.up * 0.3f, new Vector2(0, -90));
                hideLabel.text = hide.Prompt;
            }
            hidePromptChip.gameObject.SetActive(player.HidePrompt != null && visibleState == GameState.Playing);
            hidePromptText.text = player.HidePrompt ?? "";
        }

        /// <summary>Toạ độ trên HUD (gốc ở giữa) của một điểm trong thế giới, kẹp trong màn hình.</summary>
        private Vector2 Project(Vector3 world, Vector2 fallback)
        {
            if (viewCamera == null || !viewCamera.isActiveAndEnabled) viewCamera = Camera.main;
            if (viewCamera == null) return fallback;
            Vector3 screen = viewCamera.WorldToScreenPoint(world);
            if (screen.z <= 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, screen, null, out var local)) return fallback;
            Vector2 half = hud.rect.size * 0.5f - new Vector2(320, 90);
            return new Vector2(Mathf.Clamp(local.x, -half.x - 200, half.x), Mathf.Clamp(local.y, -half.y, half.y));
        }

        private void OnFeedback(MissionCue cue)
        {
            if (cue is not (MissionCue.ThreatEscalated or MissionCue.RelayLockdown or MissionCue.ExitOpened)) return;
            observedMission = game.Mission;
            missionCueRemaining = game.level.rules.missionCueSeconds;
            missionBanner.text = cue switch
            {
                MissionCue.RelayLockdown => "LOCKDOWN · ĐANG TRUYỀN DỮ LIỆU",
                MissionCue.ExitOpened => "CỔNG ĐÃ MỞ · ĐẾN ĐIỂM THOÁT",
                _ => $"HUNTER TĂNG CẤP {game.Mission.Threat} · {TierLabel(game.Mission.Threat)}"
            };
            missionBanner.color = cue == MissionCue.ExitOpened ? new Color(0.3f, 1, 0.55f) : ThreatColor(game.Mission.Threat);
        }

        internal static Color ThreatColor(int threat) => threat switch
        {
            4 => new Color(1, 0.25f, 0.25f),
            3 => new Color(1, 0.56f, 0.2f),
            2 => new Color(1, 0.85f, 0.3f),
            _ => new Color(0.08f, 0.89f, 0.82f)
        };

        /// <summary>Đường NavMesh tới Relay/cổng (độ dài và hướng góc rẽ đầu tiên), làm mới 2,5 lần/giây.</summary>
        private void RefreshRoute(MissionStage stage)
        {
            routeRefresh -= Time.unscaledDeltaTime;
            if (routeRefresh > 0 && stage == routeStage) return;
            routeStage = stage;
            routeRefresh = 0.4f;
            var level = game.level;
            Transform target = stage switch
            {
                MissionStage.Exit => level.exit.passage != null ? level.exit.passage : level.exit.transform,
                MissionStage.Collect => null,
                _ => level.relay.transform
            };
            if (target == null)
            {
                route = null;
                return;
            }
            Vector3 from = level.player.transform.position, to = target.position;
            Vector3 heading = to - from;
            float length = heading.magnitude;
            routePath ??= new NavMeshPath();
            int count = 0;
            if (NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(to, out var b, 2, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, routePath))
            {
                // Đọc góc đường một lần vào bộ đệm có sẵn (routePath.corners cấp phát mảng mới mỗi lần đọc).
                count = routePath.GetCornersNonAlloc(routeCorners);
                if (count == routeCorners.Length)
                {
                    routeCorners = routePath.corners;
                    count = routeCorners.Length;
                }
            }
            if (count > 1)
            {
                length = 0;
                for (int i = 1; i < count; i++) length += Vector3.Distance(routeCorners[i - 1], routeCorners[i]);
                heading = routeCorners[count - 1] - from;
                for (int i = 1; i < count; i++)
                {
                    if ((routeCorners[i] - from).sqrMagnitude < 1.44f) continue;
                    heading = routeCorners[i] - from;
                    break;
                }
            }
            heading.y = 0;
            route = $"{length:0} m · {MissionGuide.Direction(Quaternion.Inverse(level.player.view.Heading) * heading)}";
        }

        /// <summary>Scanner dò gói dữ liệu gần nhất theo đường thẳng (không chỉ lối đi).</summary>
        private DataPickup NearestData()
        {
            var player = game.level.player;
            DataPickup nearest = null;
            float best = float.PositiveInfinity;
            foreach (var target in game.level.interactions)
            {
                if (target is not DataPickup data || !data.isActiveAndEnabled) continue;
                float distance = (data.transform.position - player.transform.position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = data;
            }
            return nearest;
        }

        private string SignalText(DataPickup data)
        {
            var player = game.level.player;
            Vector3 offset = data.transform.position - player.transform.position;
            offset.y = 0;
            return $"~{offset.magnitude:0} m · {MissionGuide.Direction(Quaternion.Inverse(player.view.Heading) * offset)}";
        }

        // ------------------------------------------------------------------------------------------------- Dựng HUD

        private void BuildHud()
        {
            // GDD 4.3.9 / 6.9.5: nhiễu màn hình khi Hunter tiếp cận. Tạo trước lớp tối để bị lớp tối phủ khi bị bắt.
            screenNoise = Stretched("Screen noise", hud).gameObject.AddComponent<RawImage>();
            screenNoise.texture = noiseTexture = NoiseTexture();
            screenNoise.color = Color.clear;
            screenNoise.raycastTarget = false;
            for (int i = 0; i < glitch.Length; i++)
            {
                glitch[i] = Rect("Glitch", hud, Center, Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
                glitch[i].texture = screenNoise.texture;
                glitch[i].raycastTarget = false;
                glitch[i].enabled = false;
            }
            dangerEdge = Sprite(Stretched("Danger edge", hud), UiArt.EdgeGlow, red);
            dangerEdge.enabled = false;
            // Tạo trước chữ của HUD để chữ và banner "BỊ BẮT" vẫn đọc được khi màn hình tối.
            captureFade = Image(Stretched("Capture fade", hud), Color.clear);

            BuildStatus();
            BuildTimer();
            BuildMinimap();
            BuildSkill();
            BuildItems();
            BuildPrompts();

            Image(Rect("Aim", hud, Center, Vector2.zero, Vector2.one * 5), new Color(0.8f, 0.99f, 1, 0.88f));
            var bottom = new Vector2(0.5f, 0);
            toast = Shade(Label(hud, bottom, new Vector2(0, 92), new Vector2(1000, 40), "", 24, ink, TextAnchor.MiddleCenter));
            evidenceToast = Shade(Label(hud, bottom, new Vector2(0, 168), new Vector2(900, 70), "", 20, cyan, TextAnchor.MiddleCenter));
            evidenceToast.supportRichText = false;
            evidenceToast.verticalOverflow = VerticalWrapMode.Truncate;

            captureBanner = Rect("Captured", hud, Center, new Vector2(0, 40), new Vector2(500, 110));
            var head = Panel(captureBanner, new Vector2(0.5f, 1), new Vector2(0, -33), new Vector2(500, 66), new Color(0.17f, 0.03f, 0.03f, 0.96f), new Color(1, 0.38f, 0.22f), 2);
            Image(Rect("Line L", head, Center, new Vector2(-185, -20), new Vector2(90, 2)), orange);
            Image(Rect("Line R", head, Center, new Vector2(185, -20), new Vector2(90, 2)), orange);
            Label(head, Center, Vector2.zero, new Vector2(480, 50), "BẠN ĐÃ BỊ BẮT", 28, ink, TextAnchor.MiddleCenter, true);
            var sub = Panel(captureBanner, new Vector2(0.5f, 1), new Vector2(0, -86), new Vector2(470, 36), panelFill, cyan, 4);
            captureDetail = Label(sub, Center, Vector2.zero, new Vector2(460, 30), "", 19, ink, TextAnchor.MiddleCenter);
            captureBanner.gameObject.SetActive(false);
        }

        private void BuildStatus()
        {
            var tl = new Vector2(0, 1);
            var badge = Rect("Data", hud, tl, new Vector2(92, -76), Vector2.one * 94);
            Sprite(Rect("Halo", badge, Center, Vector2.zero, Vector2.one * 114), UiArt.Ring, new Color(cyan.r, cyan.g, cyan.b, 0.35f));
            Sprite(Stretched("Disc", badge), UiArt.Disc, dark);
            Sprite(Stretched("Ring", badge), UiArt.ThickRing, new Color(cyan.r, cyan.g, cyan.b, 0.25f));
            Sprite(Stretched("Edge", badge), UiArt.Ring, cyan);
            dataCount = Label(badge, Center, Vector2.zero, new Vector2(90, 40), "", 28, ink, TextAnchor.MiddleCenter, true);

            var tag = Panel(hud, tl, new Vector2(214, -44), new Vector2(136, 26), dark, new Color(cyan.r, cyan.g, cyan.b, 0.7f), 3);
            hunterLevel = Label(tag, Center, Vector2.zero, new Vector2(132, 24), "", 16, ink, TextAnchor.MiddleCenter, true);
            Image(Rect("Line", hud, tl, new Vector2(372, -50), new Vector2(150, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            var bar = Panel(hud, tl, new Vector2(300, -84), new Vector2(298, 36), dark, cyan, 3);
            for (int i = 0; i < threatSegments.Length; i++)
                threatSegments[i] = Sprite(Rect($"Lv {i + 1}", bar, new Vector2(0, 0.5f), new Vector2(46 + i * 68, 0), new Vector2(62, 16)), UiArt.Panel, Color.gray, 6);
            Sprite(Rect("Chevron", hud, tl, new Vector2(466, -84), Vector2.one * 30), UiArt.Icon("chevron"), cyan);
            Sprite(Rect("Chevron", hud, tl, new Vector2(486, -84), Vector2.one * 30), UiArt.Icon("chevron"), new Color(cyan.r, cyan.g, cyan.b, 0.55f));
            objective = Shade(Label(hud, tl, new Vector2(368, -136), new Vector2(640, 30), "", 18, teal));
            warning = Shade(Label(hud, tl, new Vector2(368, -163), new Vector2(640, 28), "", 17, teal, TextAnchor.MiddleLeft, true));
        }

        private void BuildTimer()
        {
            var top = new Vector2(0.5f, 1);
            var wing = Rect("Timer wing", hud, top, new Vector2(0, -78), new Vector2(620, 48));
            timerWing = Sprite(wing, UiArt.Panel, dark, 2.5f);
            timerWingEdge = Sprite(Stretched("Edge", wing), UiArt.Frame, cyan, 2.5f);
            Image(Rect("Accent L", wing, Center, new Vector2(-200, -20), new Vector2(170, 3)), orange);
            Image(Rect("Accent R", wing, Center, new Vector2(200, -20), new Vector2(170, 3)), orange);
            var box = Panel(hud, top, new Vector2(0, -118), new Vector2(206, 70), new Color(0.02f, 0.07f, 0.085f, 0.97f), cyan, 1.6f);
            timerBoxEdge = box.Find("Edge").GetComponent<Image>();
            time = Label(box, Center, Vector2.zero, new Vector2(200, 64), "", 46, ink, TextAnchor.MiddleCenter, true);
            missionBanner = Shade(Label(hud, top, new Vector2(0, -186), new Vector2(900, 40), "", 24, teal, TextAnchor.MiddleCenter, true));

            relayPanel = Panel(hud, top, new Vector2(0, -246), new Vector2(600, 58), dark, new Color(cyan.r, cyan.g, cyan.b, 0.6f), 2.5f);
            relayLabel = Label(relayPanel, Center, new Vector2(0, 10), new Vector2(580, 28), "", 18, ink, TextAnchor.MiddleCenter, true);
            var track = Rect("Track", relayPanel, Center, new Vector2(0, -14), new Vector2(556, 8));
            Image(track, new Color(0.15f, 0.26f, 0.29f));
            relayFill = Stretched("Fill", track);
            Image(relayFill, teal);
        }

        private void BuildMinimap()
        {
            var minimap = Rect("Minimap", hud, Vector2.one, new Vector2(-146, -132), Vector2.one * 204);
            Sprite(Rect("Halo", minimap, Center, Vector2.zero, Vector2.one * 220), UiArt.Ring, new Color(cyan.r, cyan.g, cyan.b, 0.3f));
            Sprite(Stretched("Disc", minimap), UiArt.Disc, new Color(0.03f, 0.1f, 0.12f, 0.85f));
            Sprite(Rect("Inner", minimap, Center, Vector2.zero, Vector2.one * 112), UiArt.Ring, new Color(cyan.r, cyan.g, cyan.b, 0.2f));
            Image(Rect("Cross H", minimap, Center, Vector2.zero, new Vector2(184, 1)), new Color(cyan.r, cyan.g, cyan.b, 0.12f));
            Image(Rect("Cross V", minimap, Center, Vector2.zero, new Vector2(1, 184)), new Color(cyan.r, cyan.g, cyan.b, 0.12f));
            Sprite(Rect("View", minimap, Center, Vector2.zero, Vector2.one * 196), UiArt.Cone, new Color(0, 0.01f, 0.02f, 0.6f));
            Sprite(Stretched("Edge", minimap), UiArt.Ring, cyan);
            objectiveMarker = Rect("Objective", minimap, Center, Vector2.zero, Vector2.one * 18);
            Sprite(objectiveMarker, UiArt.Icon("diamond"), new Color(0.3f, 1, 0.55f));
            signalMarker = Rect("Data signal", minimap, Center, Vector2.zero, Vector2.one * 12);
            Sprite(signalMarker, UiArt.Disc, teal);
            hunterMarker = Rect("Hunter", minimap, Center, Vector2.zero, Vector2.one * 16);
            hunterPing = Sprite(hunterMarker, UiArt.Disc, red);
            Sprite(Rect("TAY", minimap, Center, Vector2.zero, Vector2.one * 16), UiArt.Disc, cyan);
            minimapLabel = Shade(Label(hud, Vector2.one, new Vector2(-146, -256), new Vector2(300, 26), "", 15, ink, TextAnchor.MiddleCenter, true));
        }

        private void BuildSkill()
        {
            var skill = Rect("Skill", hud, Vector2.zero, new Vector2(132, 178), Vector2.one * 188);
            Sprite(Stretched("Halo", skill), UiArt.Ring, new Color(cyan.r, cyan.g, cyan.b, 0.45f));
            Sprite(Rect("Track", skill, Center, Vector2.zero, Vector2.one * 164), UiArt.ThickRing, new Color(0.08f, 0.22f, 0.26f, 0.9f));
            skillRing = Sprite(Rect("Cooldown", skill, Center, Vector2.zero, Vector2.one * 164), UiArt.ThickRing, cyan);
            skillRing.type = UnityEngine.UI.Image.Type.Filled;
            skillRing.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            skillRing.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            skillRing.fillClockwise = true;
            var core = Sprite(Rect("Core", skill, Center, Vector2.zero, Vector2.one * 128), UiArt.Disc, new Color(0.04f, 0.19f, 0.23f, 0.92f));
            // Tranh kỹ năng trong vòng tròn như mockup HUD (UI tr. 27); cắt tròn bằng Mask theo đĩa nền.
            core.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var art = Stretched("Art", core.rectTransform);
            skillArt = art.gameObject.AddComponent<RawImage>();
            skillArt.raycastTarget = false;
            skillArt.enabled = false;
            art.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            skillIcon = Sprite(Rect("Icon", skill, Center, Vector2.zero, Vector2.one * 68), UiArt.Icon("none"), ink);
            skillTime = Shade(Label(skill, Center, Vector2.zero, new Vector2(120, 50), "", 36, ink, TextAnchor.MiddleCenter, true));
            KeyBadge(skill, new Vector2(64, 64), "E", 38);
            skillName = Shade(Label(hud, Vector2.zero, new Vector2(132, 62), new Vector2(260, 24), "", 15, muted, TextAnchor.MiddleCenter, true));

            var scanner = Panel(hud, Vector2.zero, new Vector2(352, 104), new Vector2(230, 54), dark, new Color(cyan.r, cyan.g, cyan.b, 0.55f), 3);
            scannerIcon = Sprite(Rect("Icon", scanner, new Vector2(0, 0.5f), new Vector2(40, 0), Vector2.one * 30), UiArt.Icon("scanner"), muted);
            scannerLabel = Label(scanner, new Vector2(0, 0.5f), new Vector2(140, 10), new Vector2(160, 22), "", 13, ink, TextAnchor.MiddleLeft, true);
            var track = Rect("Track", scanner, new Vector2(0, 0.5f), new Vector2(140, -11), new Vector2(160, 6));
            Image(track, new Color(0.15f, 0.26f, 0.29f));
            scannerFill = Stretched("Fill", track);
            Image(scannerFill, cyan);
            KeyBadge(scanner, new Vector2(-112, 24), "T", 28);
        }

        private void BuildItems()
        {
            var br = new Vector2(1, 0);
            var big = Rect("Selected item", hud, br, new Vector2(-104, 240), Vector2.one * 112);
            Sprite(big, UiArt.Panel, dark, 1.4f);
            Sprite(Stretched("Edge", big), UiArt.Frame, orange, 1.4f);
            Sprite(Rect("Glow", big, Center, Vector2.zero, Vector2.one * 160), UiArt.Glow, new Color(orange.r, orange.g, orange.b, 0.45f), 1.4f);
            bigIcon = Sprite(Rect("Icon", big, Center, Vector2.zero, Vector2.one * 62), UiArt.Icon("emp"), ink);
            bigCount = CountBadge(big, new Vector2(50, 50), 34);
            KeyBadge(big, new Vector2(-52, -52), "Q", 34);
            bigName = Shade(Label(hud, br, new Vector2(-104, 165), new Vector2(240, 22), "", 14, ink, TextAnchor.MiddleCenter, true));
            for (int i = 0; i < Slots.Length; i++)
            {
                var slot = Rect(PlayerEquipment.ItemName(Slots[i]), hud, br, new Vector2(-104 - (Slots.Length - 1 - i) * 96, 100), Vector2.one * 84);
                Sprite(slot, UiArt.Panel, dark, 2);
                slotFrames[i] = Sprite(Stretched("Edge", slot), UiArt.Frame, cyan, 2);
                slotIcons[i] = Sprite(Rect("Icon", slot, Center, new Vector2(0, 2), Vector2.one * 44), UiArt.Icon(ItemIcon(Slots[i])), ink);
                slotCounts[i] = CountBadge(slot, new Vector2(38, 38), 28);
                Label(slot, Center, new Vector2(-30, -29), new Vector2(20, 20), (i + 1).ToString(), 15, muted, TextAnchor.MiddleCenter, true);
            }
            armorChip = Panel(hud, br, new Vector2(-268, 240), new Vector2(150, 42), dark, new Color(cyan.r, cyan.g, cyan.b, 0.6f), 3);
            Sprite(Rect("Icon", armorChip, new Vector2(0, 0.5f), new Vector2(28, 0), Vector2.one * 26), UiArt.Icon("armor"), cyan);
            armorText = Label(armorChip, Center, new Vector2(14, 0), new Vector2(110, 30), "", 17, ink, TextAnchor.MiddleCenter, true);
        }

        private void BuildPrompts()
        {
            interactChip = PromptChip("Interact", "F", true, out interactLabel);
            interactHold = interactChip.Find("Hold").GetComponent<Image>();
            hideChip = PromptChip("Hide", "C", false, out hideLabel);
            hidePromptChip = Panel(hud, Center, new Vector2(0, -150), new Vector2(760, 48), dark, new Color(cyan.r, cyan.g, cyan.b, 0.6f), 2.5f);
            hidePromptText = Label(hidePromptChip, Center, Vector2.zero, new Vector2(740, 40), "", 20, ink, TextAnchor.MiddleCenter);
        }

        private RectTransform PromptChip(string name, string key, bool hold, out Text label)
        {
            var chip = Rect(name, hud, Center, new Vector2(0, -90), Vector2.one * 58);
            Sprite(chip, UiArt.Disc, dark);
            Sprite(Stretched("Edge", chip), UiArt.Ring, cyan);
            var ring = Sprite(Rect("Hold", chip, Center, Vector2.zero, Vector2.one * 74), UiArt.ThickRing, orange);
            ring.type = UnityEngine.UI.Image.Type.Filled;
            ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            ring.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            ring.fillAmount = 0;
            ring.enabled = hold;
            Label(chip, Center, Vector2.zero, new Vector2(58, 40), $"[{key}]", 19, ink, TextAnchor.MiddleCenter, true);
            label = Shade(Label(chip, new Vector2(1, 0.5f), new Vector2(232, 0), new Vector2(430, 32), "", 20, ink));
            chip.gameObject.SetActive(false);
            return chip;
        }

        private void KeyBadge(RectTransform parent, Vector2 position, string key, float size)
        {
            var badge = Rect("Key " + key, parent, Center, position, Vector2.one * size);
            Sprite(badge, UiArt.Disc, new Color(0.02f, 0.06f, 0.07f, 0.95f));
            Sprite(Stretched("Edge", badge), UiArt.Ring, cyan);
            Label(badge, Center, Vector2.zero, Vector2.one * size, $"[{key}]", Mathf.RoundToInt(size * 0.4f), ink, TextAnchor.MiddleCenter, true);
        }

        private Text CountBadge(RectTransform parent, Vector2 position, float size)
        {
            var badge = Panel(parent, Center, position, Vector2.one * size, new Color(0.02f, 0.06f, 0.07f, 0.97f), cyan, 4);
            return Label(badge, Center, Vector2.zero, Vector2.one * size, "0", Mathf.RoundToInt(size * 0.5f), ink, TextAnchor.MiddleCenter, true);
        }

        /// <summary>Độ đậm lớp nhiễu màn hình: tối đa 0,3 để không che khuất tầm nhìn.</summary>
        /// <summary>
        /// Độ đậm lớp nhiễu hình khi Hunter tới gần. GDD chỉ yêu cầu nhiễu âm thanh; lớp hình giữ nhẹ (tối đa 0.16) để vẫn đọc được
        /// địa hình khi đang bị đuổi (review: 0.3 cộng sọc glitch che gần hết khung hình khi Hunter cách khoảng 4.5 m).
        /// </summary>
        public static float NoiseAlpha(float staticIntensity) => 0.16f * Mathf.Clamp01(staticIntensity);

        private static Texture2D NoiseTexture()
        {
            var texture = new Texture2D(128, 128, TextureFormat.RGBA32, false) { name = "Screen noise (placeholder)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[128 * 128];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = (byte)Random.Range(0, 256);
                pixels[i] = new Color32(value, value, value, (byte)Random.Range(60, 256));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static string TierLabel(int tier) => tier switch { 4 => "LOCKDOWN", 3 => "HUNT", 2 => "SEARCH", _ => "PATROL" };

        private static string SkillLabel(Skill value) => MenuPresenter.SkillLabel(value);

        private static string SkillIcon(Skill value) => value switch
        {
            Skill.BurstSprint => "burst", Skill.Dash => "dash", Skill.HunterSensor => "sensor", _ => "none"
        };

        private static string ItemIcon(SupportItem item) => MenuPresenter.ItemIcon(item);
    }
}
