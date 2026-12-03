using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectEcho
{
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
    public sealed class GameplayHud : MonoBehaviour
    {
        public GameManager game;
        public EventSystem eventSystem;
        private Font font;
        private RectTransform hud;
        private RectTransform menu;
        private RectTransform relayFill;
        private Image captureFade;
        private RawImage screenNoise;
        private AudioFeedback feedback;
        private Text time;
        private Text progress;
        private Text objective;
        private Text warning;
        private Text items;
        private Text skill;
        private Text prompt;
        private Text toast;
        private Text evidenceToast;
        private Text missionBanner;
        private MissionManager observedMission;
        private float missionCueRemaining;
        private Text relayLabel;
        private Text heading;
        private Text subheading;
        private Text briefingSelection;
        private RectTransform radar;
        private RectTransform radarBlip;
        private Image radarPing;
        private Text radarLabel;
        private Button firstButton;
        private Button startButton;
        private Button confirmButton;
        private readonly Button[] skillButtons = new Button[3];
        private GameState visibleState = (GameState)(-1);
        private float routeRefresh;
        private string route;
        private NavMeshPath routePath;
        private MissionStage routeStage = (MissionStage)(-1);
        private readonly Color ink = new(0.89f, 0.94f, 0.97f);
        private readonly Color muted = new(0.58f, 0.71f, 0.76f);
        private readonly Color teal = new(0.08f, 0.89f, 0.82f);
        private readonly Color panel = new(0.034f, 0.066f, 0.085f, 0.97f);
        private static readonly Skill[] Available = { Skill.BurstSprint, Skill.Dash, Skill.HunterSensor };

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            hud = Rect("HUD", transform as RectTransform, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            Stretch(hud);
            BuildHud();
            menu = Rect("Menu", transform as RectTransform, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            Stretch(menu);
        }

        private void Update()
        {
            if (visibleState != game.State.Current)
            {
                visibleState = game.State.Current;
                RebuildMenu();
            }
            if (visibleState == GameState.Briefing) UpdateBriefing();
            if (!game.IsRunning) return;

            var mission = game.Mission;
            if (observedMission != mission)
            {
                observedMission = mission;
                missionCueRemaining = 0;
            }
            missionCueRemaining = Mathf.Max(0, missionCueRemaining - Time.deltaTime);
            missionBanner.gameObject.SetActive(missionCueRemaining > 0);
            captureFade.color = new Color(0, 0, 0, Mathf.SmoothStep(0, 0.92f, game.CaptureFade));
            if (feedback == null) feedback = game.GetComponent<AudioFeedback>();
            float noiseLevel = feedback != null ? feedback.StaticIntensity : 0;
            screenNoise.color = new Color(0.75f, 0.92f, 1, NoiseAlpha(noiseLevel));
            if (noiseLevel > 0) screenNoise.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, 4, 2.25f);
            int seconds = Mathf.CeilToInt(game.Timer.Remaining);
            time.text = $"{seconds / 60:00}:{seconds % 60:00}";
            time.color = seconds <= 30 ? new Color(1, 0.48f, 0.4f) : ink;
            progress.text = $"DỮ LIỆU   {mission.ValidData}/{mission.RequiredData}";
            var stage = MissionGuide.StageOf(mission);
            RefreshRoute(stage);
            objective.text = MissionGuide.Objective(mission, game.level.rules, game.level.IsInRelayRange, route,
                game.level.player.equipment.ScannerOn ? NearestSignal() : null);
            warning.color = ThreatColor(mission.Threat);
            warning.text = $"HUNTER {mission.Threat} · {TierLabel(mission.Threat)}";
            var hunter = game.level.hunter;
            if (hunter.Current == HunterState.Chase)
            {
                warning.text = "⚠ BỊ PHÁT HIỆN  ·  " + warning.text;
            }
            else if (hunter.Current is HunterState.Stunned or HunterState.Recovery)
                warning.text = $"HUNTER BỊ CHOÁNG {Mathf.CeilToInt(hunter.StunRemaining)}s  ·  " + warning.text;
            if (hunter.LuredBy != null) warning.text = "HUNTER BỊ DECOY DỤ  ·  " + warning.text;
            if (hunter.SmokeRemaining > 0) warning.text = $"HUNTER MẤT PHƯƠNG HƯỚNG {Mathf.CeilToInt(hunter.SmokeRemaining)}s  ·  " + warning.text;
            if (hunter.EmpRemaining > 0) warning.text = $"EMP: HUNTER CHẬM {Mathf.CeilToInt(hunter.EmpRemaining)}s  ·  " + warning.text;
            if (hunter.EnrageRemaining > 0)
            {
                warning.text = $"HUNTER NỔI GIẬN {Mathf.CeilToInt(hunter.EnrageRemaining)}s  ·  " + warning.text;
                warning.color = new Color(1, 0.3f, 0.24f);
            }
            var player = game.level.player;
            var equipment = player.equipment;
            items.text = $"{Tool(1, SupportItem.Emp, "EMP")}    {Tool(2, SupportItem.Stun, "Stun")}    {Tool(3, SupportItem.Decoy, "Decoy")}    " +
                $"{Tool(4, SupportItem.Smoke, "Khói")}    Q  Dùng";
            if (game.Inventory.Count(SupportItem.Armor) > 0) items.text += $"    Giáp ×{game.Inventory.Count(SupportItem.Armor)}";
            string activity = equipment.SkillSeconds > 0
                ? $"  ·  {(equipment.SkillActive ? "Hiệu lực" : "Hồi chiêu")} {Mathf.CeilToInt(equipment.SkillSeconds)}s" : "";
            string scanner = $"{(equipment.ScannerOn ? "bật" : "tắt")} · tín hiệu {equipment.ScannerExposure:0.0}/{player.tuning.scannerExposure:0}s";
            if (!equipment.ScannerOn && equipment.ScannerExposure > 0) scanner += " ↓";
            if (equipment.ScannerCooldown > 0) scanner += $" · hồi {Mathf.CeilToInt(equipment.ScannerCooldown)}s";
            if (equipment.ScannerSignalled) scanner += " · đã phát sóng";
            skill.text = $"E  {SkillLabel(game.Equipped)}{activity}      T  Scanner {scanner}";
            skill.color = equipment.SkillActive ? teal : muted;
            radar.gameObject.SetActive(equipment.SkillActive && game.Equipped == Skill.HunterSensor);
            radarBlip.gameObject.SetActive(equipment.SensorLocalOffset.HasValue);
            radarLabel.text = $"Không có tín hiệu\ntrong {player.tuning.sensorRange:0} m";
            if (equipment.SensorLocalOffset is Vector3 local)
            {
                radarBlip.anchoredPosition = Vector2.ClampMagnitude(new Vector2(local.x, local.z) * (58 / player.tuning.sensorRange), 58);
                radarPing.color = new Color(1, 0.28f, 0.19f, Mathf.Lerp(1, 0.35f, equipment.SensorPulseAge / player.tuning.sensorInterval));
                radarLabel.text = $"{local.magnitude:0.0} m · {MissionGuide.Direction(local)}\nnhịp {player.tuning.sensorInterval:0.#} s";
            }
            var target = player.interaction.Target;
            string interaction = target != null && target.isActiveAndEnabled ? $"F  {target.Prompt}" : "";
            if (player.interaction.HoldProgress > 0) interaction += $"  {Mathf.FloorToInt(player.interaction.HoldProgress * 100)}%";
            if (player.interaction.NearbyHide != null)
                interaction += (interaction.Length > 0 ? "     " : "") + $"C  {player.interaction.NearbyHide.Prompt}";
            prompt.text = visibleState == GameState.Captured ? "BỊ BẮT" : player.HidePrompt ?? interaction;
            toast.text = game.Status ?? "";
            string readout = game.EvidenceReadout ?? "";
            evidenceToast.text = readout.Length > 180 ? readout.Substring(0, 177) + "…" : readout;
            relayLabel.transform.parent.gameObject.SetActive(stage != MissionStage.Collect);
            relayLabel.text = stage switch
            {
                MissionStage.Exit => "CỔNG THOÁT ĐÃ MỞ" + (route != null ? $"  ·  {route}" : ""),
                MissionStage.Relay => "ĐẾN DATA RELAY" + (route != null ? $"  ·  {route}" : ""),
                _ => $"LOCKDOWN · DATA RELAY  {Mathf.FloorToInt(mission.RelayProgress * 100)}%" + (game.level.IsInRelayRange ? "" : "   ·   TẠM DỪNG")
            };
            relayLabel.color = stage == MissionStage.Transmit ? ThreatColor(4) : stage == MissionStage.Exit ? new Color(0.3f, 1, 0.55f) : ink;
            relayFill.anchorMax = new Vector2(mission.RelayProgress, 1);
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
            if (NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(to, out var b, 2, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, routePath) && routePath.corners.Length > 1)
            {
                length = 0;
                var corners = routePath.corners;
                for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
                heading = corners[^1] - from;
                for (int i = 1; i < corners.Length; i++)
                {
                    if ((corners[i] - from).sqrMagnitude < 1.44f) continue;
                    heading = corners[i] - from;
                    break;
                }
            }
            heading.y = 0;
            route = $"{length:0} m · {MissionGuide.Direction(Quaternion.Inverse(level.player.view.Heading) * heading)}";
        }

        /// <summary>Scanner dò tín hiệu gói dữ liệu gần nhất theo đường thẳng (không chỉ lối đi).</summary>
        private string NearestSignal()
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
            if (nearest == null) return null;
            Vector3 offset = nearest.transform.position - player.transform.position;
            offset.y = 0;
            return $"~{offset.magnitude:0} m · {MissionGuide.Direction(Quaternion.Inverse(player.view.Heading) * offset)}";
        }

        private void BuildHud()
        {
            // GDD 4.3.9 / 6.9.5: nhiễu màn hình khi Hunter tiếp cận. Tạo trước lớp tối để bị lớp tối phủ khi bị bắt.
            var noise = Rect("Screen noise", hud, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            Stretch(noise);
            screenNoise = noise.gameObject.AddComponent<RawImage>();
            screenNoise.texture = NoiseTexture();
            screenNoise.color = Color.clear;
            screenNoise.raycastTarget = false;
            // Tạo đầu tiên để nằm dưới mọi chữ của HUD (chữ "BỊ BẮT" và thông báo vẫn đọc được khi màn hình tối).
            var fade = Rect("Capture fade", hud, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            Stretch(fade);
            captureFade = Image(fade, Color.clear);
            Vector2 topLeft = new(0, 1);
            var stats = Rect("Status", hud, topLeft, new Vector2(345, -122), new Vector2(620, 184));
            Image(stats, panel);
            time = Label(stats, topLeft, new Vector2(100, -42), new Vector2(150, 52), "", 42, ink);
            progress = Label(stats, topLeft, new Vector2(190, -93), new Vector2(330, 36), "", 22, ink);
            objective = Label(stats, topLeft, new Vector2(310, -146), new Vector2(580, 56), "", 19, teal);
            warning = Label(hud, Vector2.up + Vector2.right, new Vector2(-244, -67), new Vector2(450, 50), "", 26, teal, TextAnchor.MiddleRight);
            missionBanner = Label(hud, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(580, 66), "", 24, teal, TextAnchor.MiddleCenter);
            var tools = Rect("Equipment", hud, Vector2.zero, new Vector2(485, 71), new Vector2(900, 85));
            Image(tools, panel);
            items = Label(tools, topLeft, new Vector2(448, -23), new Vector2(865, 32), "", 19, ink);
            skill = Label(tools, topLeft, new Vector2(448, -58), new Vector2(865, 30), "", 19, muted);
            var center = new Vector2(0.5f, 0.5f);
            var bottom = new Vector2(0.5f, 0);
            RectTransform dot = Rect("Aim", hud, center, Vector2.zero, Vector2.one * 5);
            Image(dot, new Color(0.8f, 0.99f, 1, 0.88f));
            prompt = Label(hud, center, new Vector2(0, -85), new Vector2(720, 54), "", 28, ink, TextAnchor.MiddleCenter);
            toast = Label(hud, bottom, new Vector2(0, 184), new Vector2(980, 40), "", 26, muted, TextAnchor.MiddleCenter);
            evidenceToast = Label(hud, bottom, new Vector2(0, 356), new Vector2(900, 70), "", 20, ink, TextAnchor.MiddleCenter);
            evidenceToast.supportRichText = false;
            evidenceToast.verticalOverflow = VerticalWrapMode.Truncate;
            var relay = Rect("Relay", hud, bottom, new Vector2(0, 260), new Vector2(620, 60));
            Image(relay, panel);
            relayLabel = Label(relay, center, new Vector2(0, 10), new Vector2(600, 30), "", 20, ink, TextAnchor.MiddleCenter);
            var track = Rect("Track", relay, center, new Vector2(0, -15), new Vector2(574, 7));
            Image(track, new Color(0.18f, 0.28f, 0.31f));
            relayFill = Rect("Fill", track, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(relayFill);
            Image(relayFill, teal);
            radar = Rect("Hunter Sensor", hud, Vector2.one, new Vector2(-124, -224), new Vector2(180, 210));
            Image(radar, panel);
            Label(radar, center, new Vector2(0, 88), new Vector2(174, 24), "HUNTER SENSOR", 16, muted, TextAnchor.MiddleCenter);
            radarLabel = Label(radar, center, new Vector2(0, -78), new Vector2(174, 44), "", 15, ink, TextAnchor.MiddleCenter);
            Image(Rect("East-west", radar, center, Vector2.zero, new Vector2(116, 1)), muted);
            Image(Rect("North-south", radar, center, Vector2.zero, new Vector2(1, 116)), muted);
            Image(Rect("TAY", radar, center, Vector2.zero, Vector2.one * 7), teal);
            radarBlip = Rect("Hunter", radar, center, Vector2.zero, Vector2.one * 9);
            radarPing = Image(radarBlip, new Color(1, 0.28f, 0.19f));
        }

        private void RebuildMenu()
        {
            bool playing = game.IsRunning;
            hud.gameObject.SetActive(playing);
            menu.gameObject.SetActive(!playing);
            if (playing) return;

            foreach (Transform child in menu)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            var center = Vector2.one * 0.5f;
            var shade = Rect("Shade", menu, center, Vector2.zero, Vector2.zero);
            Stretch(shade);
            Image(shade, new Color(0.014f, 0.035f, 0.048f, 0.73f));
            float height = visibleState is GameState.Briefing or GameState.Paused ? 840
                : visibleState is GameState.Complete or GameState.Failed ? 520 : 405;
            float width = visibleState is GameState.Briefing or GameState.Paused ? 980 : 780;
            var card = Rect("Card", menu, center, Vector2.zero, new Vector2(width, height));
            Image(card, panel);
            Image(Rect("Accent", card, new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(width, 4)), teal);
            var top = new Vector2(0.5f, 1);
            heading = Label(card, top, new Vector2(0, -62), new Vector2(width - 100, 60), "", 42, ink);
            subheading = Label(card, top, new Vector2(0, -109), new Vector2(width - 100, 42), "", 21, muted);
            firstButton = null;
            switch (visibleState)
            {
                case GameState.MainMenu:
                    heading.text = "PROJECT ECHO";
                    subheading.text = game.level.rules.displayName;
                    AddButton(card, -190, "Chuẩn bị nhiệm vụ", game.OpenBriefing);
                    AddButton(card, -254, "Thoát", game.Quit);
                    break;
                case GameState.Briefing:
                    heading.text = "Chuẩn bị nhiệm vụ";
                    subheading.text = $"{game.level.rules.displayName}  ·  {MissionGuide.Clock(game.level.rules.timeLimit)}  ·  {game.level.rules.requiredData} gói dữ liệu";
                    var steps = Label(card, top, new Vector2(0, -206), new Vector2(880, 150), MissionGuide.Briefing(game.level.rules), 19, ink, TextAnchor.UpperLeft);
                    steps.lineSpacing = 1.15f;
                    Label(card, top, new Vector2(0, -306), new Vector2(880, 44), MissionGuide.Controls, 16, muted, TextAnchor.MiddleCenter);
                    for (int i = 0; i < Available.Length; i++)
                    {
                        Skill choice = Available[i];
                        skillButtons[i] = AddButton(card, -381 - i * 62, SkillLabel(choice), () => game.Select(choice));
                        // Mỗi ô hiện tên, tác dụng và giới hạn (Spec mục 6), cần cỡ chữ nhỏ hơn nút thường để vừa một dòng.
                        skillButtons[i].GetComponentInChildren<Text>().fontSize = 19;
                    }
                    briefingSelection = Label(card, top, new Vector2(0, -565), new Vector2(680, 52), "", 21, muted);
                    confirmButton = AddButton(card, -629, "Xác nhận kỹ năng", game.Confirm);
                    startButton = AddButton(card, -691, "Bắt đầu nhiệm vụ", game.StartRun);
                    AddButton(card, -753, "Quay lại", game.OpenMainMenu);
                    break;
                case GameState.Paused:
                    heading.text = "Tạm dừng";
                    subheading.text = MissionGuide.Objective(game.Mission, game.level.rules, game.level.IsInRelayRange, route, null);
                    AddButton(card, -180, "Tiếp tục", game.TogglePause);
                    AddButton(card, -244, "Chuẩn bị lượt mới", game.OpenBriefing);
                    AddButton(card, -308, "Về menu chính", game.OpenMainMenu);
                    Label(card, top, new Vector2(0, -400), new Vector2(740, 60), MissionGuide.Controls, 16, muted, TextAnchor.MiddleCenter);
                    BuildEvidenceLog(card);
                    break;
                case GameState.Complete:
                case GameState.Failed:
                    bool won = visibleState == GameState.Complete;
                    heading.text = won ? "Nhiệm vụ hoàn tất" : "Nhiệm vụ thất bại";
                    var result = game.Mission;
                    subheading.text = won
                        ? $"Đã thoát, còn {MissionGuide.Clock(game.Timer.Remaining)}  ·  bị bắt {game.Captures} lần."
                        : $"Hết giờ với {result.ValidData}/{result.RequiredData} dữ liệu" +
                            (result.Relay == RelayState.Complete ? ", đã truyền xong nhưng chưa tới cổng." : result.Relay == RelayState.Transmitting
                                ? $", Relay {Mathf.FloorToInt(result.RelayProgress * 100)}%." : ".") + $"  Bị bắt {game.Captures} lần.";
                    if (game.SaveFailed) subheading.text += "  Không lưu được hồ sơ.";
                    var outcome = game.LastResult;
                    // GDD 6.8.7: sao theo thời gian còn lại và số lần bị bắt; hết giờ thì 0 sao. GDD 4.4.5: xu = 100 + giây còn lại.
                    Label(card, top, new Vector2(0, -170), new Vector2(680, 56), Stars(outcome.Stars), 44, outcome.Stars > 0 ? teal : muted, TextAnchor.MiddleCenter);
                    Label(card, top, new Vector2(0, -228), new Vector2(680, 60), ResultDetails(outcome, game.BestStars, game.Coins), 19, ink, TextAnchor.MiddleCenter);
                    AddButton(card, -310, "Chuẩn bị lượt mới", game.OpenBriefing);
                    AddButton(card, -374, "Về menu chính", game.OpenMainMenu);
                    break;
            }
            if (firstButton != null) eventSystem.SetSelectedGameObject(firstButton.gameObject);
        }

        /// <summary>Độ đậm lớp nhiễu màn hình: tối đa 0,3 để không che khuất tầm nhìn.</summary>
        public static float NoiseAlpha(float staticIntensity) => 0.3f * Mathf.Clamp01(staticIntensity);

        private static Texture2D NoiseTexture()
        {
            var texture = new Texture2D(128, 128, TextureFormat.RGBA32, false) { name = "Screen noise (placeholder)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[128 * 128];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = (byte)UnityEngine.Random.Range(0, 256);
                pixels[i] = new Color32(value, value, value, (byte)UnityEngine.Random.Range(60, 256));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        public static string Stars(int stars) => new string('★', Mathf.Clamp(stars, 0, 3)) + new string('☆', 3 - Mathf.Clamp(stars, 0, 3));

        public static string ResultDetails(LevelResult result, int bestStars, int totalCoins) => result.Completed
            ? $"{result.Stars} sao  ·  +{result.Coins} xu (100 + {Mathf.FloorToInt(result.Remaining)} giây còn lại)\n" +
                $"Bị bắt {result.Captures} lần  ·  Tốt nhất {bestStars} sao  ·  Tổng {totalCoins} xu"
            : $"0 sao  ·  Hết giờ nên không nhận sao và xu.\nBị bắt {result.Captures} lần  ·  Tổng {totalCoins} xu";

        private void BuildEvidenceLog(RectTransform card)
        {
            var top = new Vector2(0.5f, 1);
            Label(card, top, new Vector2(0, -458), new Vector2(880, 34), "BẰNG CHỨNG ĐÃ KHÁM PHÁ", 21, teal);
            var viewport = Rect("Evidence log", card, top, new Vector2(0, -632), new Vector2(880, 284));
            Image(viewport, new Color(0.02f, 0.04f, 0.05f)).raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Entries", viewport, top, Vector2.zero, Vector2.zero);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = top;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 12, 12);
            layout.spacing = 16;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28;
            if (game.Mission.Evidence.Count == 0)
                Label(content, top, Vector2.zero, Vector2.zero, "Chưa tìm thấy bằng chứng.", 19, muted);
            foreach (var entry in game.Mission.Evidence)
            {
                string state = game.Mission.HasData(entry.Id) ? "Đang giữ" : "Thiếu / bị lỗi · cần tìm lại";
                string text = $"{DataPickup.CategoryName(entry.Category)} · {entry.Title}\n{state}";
                if (!string.IsNullOrWhiteSpace(entry.Snippet)) text += "\n" + entry.Snippet;
                var label = Label(content, top, Vector2.zero, Vector2.zero, text, 19, ink, TextAnchor.UpperLeft);
                label.supportRichText = false;
            }
        }

        private void UpdateBriefing()
        {
            for (int i = 0; i < Available.Length; i++)
            {
                Skill value = Available[i];
                bool unlocked = game.IsUnlocked(value);
                skillButtons[i].interactable = unlocked;
                var text = skillButtons[i].GetComponentInChildren<Text>();
                // Spec mục 6: kỹ năng khóa vẫn hiện tác dụng kèm biểu tượng khóa và điều kiện mở; đang chọn có dấu, đã xác nhận có ✓.
                text.text = (unlocked ? "" : "[Khóa] ") + SkillLabel(value) + "  ·  " + SkillDescription(value, game.level.player.tuning)
                    + (unlocked ? (game.Selected == value && game.NeedsSkillConfirmation ? "   ›" : game.Confirmed == value ? "   ✓" : "") : $"  ·  mở {UnlockCondition(value)}");
                text.color = unlocked ? ink : muted;
            }
            briefingSelection.text = game.Confirmed == Skill.None
                ? game.IsUnlocked(Skill.BurstSprint) || game.IsUnlocked(Skill.Dash) || game.IsUnlocked(Skill.HunterSensor)
                    ? "Chưa trang bị kỹ năng. Chọn một kỹ năng rồi xác nhận."
                    : "Chưa mở kỹ năng nào. Có thể bắt đầu với các thao tác cơ bản."
                : $"Trang bị kỹ năng thành công: {SkillLabel(game.Confirmed)}.";
            if (game.NeedsSkillConfirmation && game.IsUnlocked(game.Selected))
                briefingSelection.text = $"Đang chọn {SkillLabel(game.Selected)}. Xác nhận để trang bị.";
            if (game.Confirmed != Skill.None && !game.IsUnlocked(game.Confirmed))
                briefingSelection.text = "Kỹ năng đã xác nhận không còn hợp lệ. Chọn và xác nhận lại.";
            confirmButton.interactable = game.IsUnlocked(game.Selected) && game.NeedsSkillConfirmation;
            startButton.interactable = game.CanStart;
            if (eventSystem.currentSelectedGameObject == null ||
                (eventSystem.currentSelectedGameObject.TryGetComponent<Button>(out var selected) && !selected.interactable))
            {
                Button available = Array.Find(skillButtons, button => button.interactable);
                eventSystem.SetSelectedGameObject((game.CanStart ? startButton : available ?? confirmButton).gameObject);
            }
        }

        private Button AddButton(RectTransform card, float y, string text, Action action)
        {
            var rect = Rect(text, card, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(680, 50));
            var image = Image(rect, Color.white);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = new ColorBlock
            {
                normalColor = new Color(0.077f, 0.17f, 0.20f),
                highlightedColor = new Color(0.13f, 0.32f, 0.35f),
                selectedColor = new Color(0.10f, 0.28f, 0.32f),
                pressedColor = new Color(0.14f, 0.36f, 0.37f),
                disabledColor = new Color(0.065f, 0.092f, 0.11f),
                colorMultiplier = 1,
                fadeDuration = 0.12f
            };
            Label(rect, Vector2.one * 0.5f, Vector2.zero, new Vector2(634, 46), text, 23, ink);
            button.onClick.AddListener(() => action());
            if (firstButton == null) firstButton = button;
            return button;
        }

        private Text Label(RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size, string value,
            int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = Rect("Label", parent, anchor, position, size).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform Rect(string name, RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private string Tool(int key, SupportItem item, string label) =>
            $"{key}  {(game.level.player.equipment.SelectedItem == item ? "› " : "")}{label} ×{game.Inventory.Count(item)}";

        private static string TierLabel(int tier) => tier switch { 4 => "LOCKDOWN", 3 => "HUNT", 2 => "SEARCH", _ => "PATROL" };
        private static string SkillLabel(Skill value) => value switch
        {
            Skill.BurstSprint => "Burst Sprint", Skill.Dash => "Dash", Skill.HunterSensor => "Hunter Sensor", _ => "Không có kỹ năng"
        };

        /// <summary>Tác dụng và giới hạn lấy từ PlayerTuning để chữ luôn khớp thông số thật.</summary>
        private static string SkillDescription(Skill value, PlayerTuning tuning) => value switch
        {
            Skill.BurstSprint => $"tăng tốc ×{tuning.burstMultiplier:0.##} trong {tuning.burstDuration:0.#} s, hồi {tuning.burstCooldown:0} s",
            Skill.Dash => $"lướt {tuning.dashDistance:0.#} m qua vật cản thấp, hồi {tuning.dashCooldown:0} s",
            _ => $"định vị Hunter trong {tuning.sensorRange:0} m, {tuning.sensorDuration:0.#} s, hồi {tuning.sensorCooldown:0} s"
        };

        /// <summary>Mốc mở khóa đề xuất (Gameplay Specification mục 2, GDD Draft 8).</summary>
        private static string UnlockCondition(Skill value) => value switch
        {
            Skill.BurstSprint => "sau Level đầu Arc 1",
            Skill.Dash => "từ đầu Arc 2",
            _ => "từ giữa Arc 2"
        };
    }
}
