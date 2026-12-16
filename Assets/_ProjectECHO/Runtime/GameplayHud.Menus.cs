using UnityEngine;
using UnityEngine.UI;

namespace ProjectEcho
{
    public sealed partial class GameplayHud
    {
        private enum Overlay { None, Display, Controls, Audio, Graphics, Account, Quit, Arc, Shop, Bag, Guide, Service, SkillInfo }

        private static readonly Skill[] Available = MenuPresenter.Skills;
        /// <summary>Kích thước thiết kế của mọi màn menu (mockup 1920×1080).</summary>
        internal static readonly Vector2 DesignSize = new(1920, 1080);
        private static readonly Vector2 Top = new(0.5f, 1);
        private static readonly Vector2 TopLeft = new(0, 1);
        private static readonly Vector2 ButtonSize = new(360, 82);
        /// <summary>Cỡ chữ tab điều hướng lớn (Âm thanh/Đồ họa/Điều khiển, tab Túi đồ/Cửa hàng) theo UI Design Full tr. 22.</summary>
        private const int TabFontSize = 32;

        private Overlay overlay;
        private bool menuDirty;
        private GameSettings.Values pending;
        private Button firstButton;
        private Button startButton;
        private Text briefingSelection;
        private readonly Button[] skillButtons = new Button[3];
        private readonly Image[] skillFrames = new Image[3];
        private readonly Image[] skillIcons = new Image[3];
        private readonly RawImage[] skillArts = new RawImage[3];
        private readonly Text[] skillNames = new Text[3];
        private readonly Text[] skillStatus = new Text[3];
        private Text briefingUpgrade;
        private RectTransform briefingRows;
        private readonly GameObject[] skillBadges = new GameObject[3];
        private readonly Text[] skillLevels = new Text[3];
        private Skill briefingFocus = (Skill)(-1);
        /// <summary>Kỹ năng đang xem trong hộp Thông tin kỹ năng.</summary>
        private Skill infoSkill = Skill.Dash;

        private void RebuildMenu()
        {
            bool playing = game.IsRunning;
            bool overHud = playing || visibleState == GameState.Paused;
            hud.gameObject.SetActive(overHud);
            menuRoot.gameObject.SetActive(!playing);
            foreach (Transform child in menuRoot)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            menu = null;
            if (playing) return;

            // Tạm dừng: HUD vẫn hiện mờ phía sau, nhưng ẩn banner tạm thời để không lộ qua lớp phủ.
            missionBanner.gameObject.SetActive(false);
            captureBanner.gameObject.SetActive(false);
            firstButton = null;
            bool lobby = visibleState == GameState.MainMenu;
            // Hộp THOÁT GAME mở từ cột tab Cài đặt nằm trên chính màn Cài đặt đó làm mờ (UI tr. 23).
            bool settingsBehind = lobby && overlay == Overlay.Quit && IsSettings(returnTo);
            if (overHud) Image(Stretched("Shade", menuRoot), new Color(0.004f, 0.02f, 0.028f, 0.62f));
            else if (lobby || visibleState == GameState.Briefing)
            {
                bool panelScreen = lobby && (overlay == Overlay.Arc || overlay == Overlay.Shop || overlay == Overlay.Bag);
                LobbyBackdrop(lobby && overlay == Overlay.None ? 0 : visibleState == GameState.Briefing && overlay == Overlay.None ? 0.22f : panelScreen ? 0.45f : 0.72f,
                    lobby && (IsSettings(overlay) || settingsBehind), panelScreen);
            }
            else Backdrop();
            // Nền phủ kín màn hình; nội dung dựng trong khung 1920×1080 co đều theo canvas (FitMenu).
            menu = Rect("Menu content", menuRoot, Center, Vector2.zero, DesignSize);
            FitMenu();
            if (settingsBehind) BuildSettingsBehind();
            switch (overlay)
            {
                case Overlay.Display: BuildDisplay(); break;
                case Overlay.Controls: BuildControls(); break;
                case Overlay.Audio: BuildAudio(); break;
                case Overlay.Graphics: BuildGraphics(); break;
                case Overlay.Account: BuildAccount(); break;
                case Overlay.Quit: BuildQuit(); break;
                case Overlay.Arc: BuildArc(); break;
                case Overlay.Shop: BuildShop(); break;
                case Overlay.Bag: BuildBag(); break;
                case Overlay.Guide: BuildGuide(); break;
                case Overlay.Service: BuildService(); break;
                case Overlay.SkillInfo: BuildSkillInfo(); break;
                default:
                    switch (visibleState)
                    {
                        case GameState.MainMenu: BuildLobby(); break;
                        case GameState.Briefing: BuildBriefing(); break;
                        case GameState.Paused: BuildPause(); break;
                        case GameState.Complete: BuildComplete(); break;
                        case GameState.Failed: BuildGameOver(); break;
                    }
                    break;
            }
            if (firstButton != null) eventSystem.SetSelectedGameObject(firstButton.gameObject);
        }

        /// <summary>
        /// Hệ số co khung thiết kế: trước hết vừa khít canvas (màn 16:10 / 21:9 làm canvas hẹp hơn 1920×1080 ở một chiều, menu thu
        /// nhỏ đều để không panel/nút nào ra ngoài), rồi nhân với Kích thước giao diện (Full tr. 38, các mức ≤ 100%) để menu trên
        /// màn hình nhỏ đúng theo mức đã chọn ở mọi tỉ lệ màn hình. Ở 100% không bao giờ lớn hơn cỡ vừa màn hình.
        /// </summary>
        internal static float MenuFit(Vector2 canvas, float uiScale) =>
            canvas.x <= 0 || canvas.y <= 0 ? 1 : Mathf.Min(canvas.x / DesignSize.x, canvas.y / DesignSize.y) * Mathf.Clamp01(uiScale);

        private void FitMenu()
        {
            if (menu == null) return;
            float fit = MenuFit(menuRoot.rect.size, GameSettings.UiScale);
            if (!Mathf.Approximately(menu.localScale.x, fit)) menu.localScale = new Vector3(fit, fit, 1);
        }

        private void OpenOverlay(Overlay value)
        {
            overlay = value;
            pending = GameSettings.Current;
            menuDirty = true;
        }

        /// <summary>
        /// Dựng lại tab Cài đặt đã mở hộp Thoát làm lớp nền: không nhận chuột/bàn phím (CanvasGroup) và phủ tối, để focus chỉ
        /// nằm trong hộp thoại.
        /// </summary>
        private void BuildSettingsBehind()
        {
            var content = menu;
            var shown = overlay;
            menu = Rect("Settings behind", content, Center, Vector2.zero, DesignSize);
            var group = menu.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            overlay = returnTo;
            switch (overlay)
            {
                case Overlay.Display: BuildDisplay(); break;
                case Overlay.Controls: BuildControls(); break;
                case Overlay.Audio: BuildAudio(); break;
                case Overlay.Graphics: BuildGraphics(); break;
                case Overlay.Account: BuildAccount(); break;
            }
            overlay = shown;
            menu = content;
            firstButton = null;
            var shade = Image(Rect("Shade", menu, Center, Vector2.zero, DesignSize * 2), new Color(0.004f, 0.02f, 0.028f, 0.6f));
            shade.raycastTarget = true;
        }

        private static bool IsSettings(Overlay value) => value is Overlay.Audio or Overlay.Display or Overlay.Graphics or Overlay.Controls or Overlay.Account;

        /// <summary>ESC hoặc nút đóng/BACK: hộp thoại (Thoát, dịch vụ) về màn đã mở nó; các màn khác về menu gốc.</summary>
        private bool CloseOverlay()
        {
            // Esc khi đang mở danh sách dropdown chỉ đóng danh sách, không đóng màn Cài đặt.
            if (CloseDropdown()) return true;
            if (overlay == Overlay.None) return false;
            overlay = overlay is Overlay.Quit or Overlay.Service or Overlay.SkillInfo ? returnTo : Overlay.None;
            returnTo = Overlay.None;
            menuDirty = true;
            return true;
        }

        // ------------------------------------------------------------------------------------------------- Màn hình

        /// <summary>
        /// Chuẩn bị nhiệm vụ theo Full tr. 24: bảng CHỌN KỸ NĂNG bên trái (3 thẻ tranh, dòng nâng cấp có radio và giá trị trước → sau),
        /// TAY trên bệ ở giữa (ảnh nền tĩnh), bảng NHIỆM VỤ MÀN thấp và lệch xuống bên phải, VÀO GAME góc dưới phải. Chọn kỹ năng
        /// là trang bị luôn (mockup UI tr. 14 không có bước xác nhận); dòng trạng thái nằm ngay dưới bảng trái.
        /// </summary>
        private void BuildBriefing()
        {
            var rules = game.level.rules;
            // Tiêu đề theo mockup ("MÀN 02"): số thứ tự Level trong Arc; Level ngoài chiến dịch thì giữ tên hiển thị.
            var root = ScreenFrame(Campaign.Position(rules.levelId, out _, out int levelIndex)
                ? $"MÀN {levelIndex + 1:00}" : rules.displayName.ToUpperInvariant(), game.OpenMainMenu);

            var skills = Rect("Skills", root, Center, new Vector2(-559, 21), new Vector2(660, 602));
            Plate(skills, UiKit.Plate);
            PanelTab(skills, "CHỌN KỸ NĂNG", 324);
            Label(skills, TopLeft, new Vector2(300, -78), new Vector2(520, 30), "Chọn một kỹ năng đã mở để trang bị cho TAY", 21, ink);
            // ⓘ mở hộp Thông tin kỹ năng (UI tr. 37–39) cho kỹ năng đang chọn, hoặc Tốc biến nếu chưa chọn.
            var info = Rect("Info", skills, Vector2.one, new Vector2(-42, -78), Vector2.one * 44);
            var infoHit = Image(info, new Color(0, 0, 0, 0));
            infoHit.raycastTarget = true;
            var infoIcon = Sprite(Rect("Icon", info, Center, Vector2.zero, Vector2.one * 24), UiArt.Icon("info"), ink);
            var infoButton = MenuButton(info);
            infoButton.targetGraphic = infoIcon;
            infoButton.colors = new ColorBlock
            {
                normalColor = Color.white, highlightedColor = new Color(1, 0.75f, 0.35f), selectedColor = new Color(1, 0.75f, 0.35f),
                pressedColor = new Color(0.85f, 0.55f, 0.2f), disabledColor = Color.gray, colorMultiplier = 1, fadeDuration = 0.1f
            };
            infoButton.onClick.AddListener(() => OpenSkillInfo(game.Selected));
            for (int i = 0; i < Available.Length; i++)
            {
                Skill choice = Available[i];
                var size = new Vector2(186, 152);
                var rect = Rect(MenuPresenter.SkillLabel(choice), skills, Top, new Vector2((i - 1) * 196, -199), size);
                var fill = Image(rect, new Color(0.02f, 0.1f, 0.13f, 1));
                fill.raycastTarget = true;
                skillArts[i] = ArtImage(rect, SkillArt(choice), Center, Vector2.zero, size - Vector2.one * 6, Color.white, true);
                Image(Rect("Shade", rect, new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(size.x - 6, 40)), new Color(0, 0.02f, 0.03f, 0.55f));
                skillNames[i] = Shade(Label(rect, new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(180, 34), MenuPresenter.SkillLabel(choice), 21, ink, TextAnchor.MiddleCenter, true));
                skillIcons[i] = Sprite(Rect("Lock", rect, Center, new Vector2(0, 26), Vector2.one * 40), UiArt.Icon("lock"), ink);
                skillStatus[i] = Shade(Label(rect, Center, new Vector2(0, -12), new Vector2(178, 26), "", 15, ink, TextAnchor.MiddleCenter, true));
                var frame = Image(Rect("Frame", rect, Center, Vector2.zero, size), Color.white);
                frame.raycastTarget = true;
                skillFrames[i] = frame;
                var button = MenuButton(rect);
                Skin(button, frame, UiKit.Style.Frame, size);
                button.onClick.AddListener(() => game.Select(choice));
                skillButtons[i] = button;
                var badge = Rect("Badge", rect, Vector2.one, new Vector2(-18, -18), Vector2.one * 30);
                Sprite(badge, UiArt.Disc, orange);
                Sprite(Rect("Check", badge, Center, Vector2.zero, Vector2.one * 20), UiArt.Icon("check"), UiKit.OrangeInk);
                skillBadges[i] = badge.gameObject;
                skillLevels[i] = Mono(Label(rect, TopLeft, new Vector2(46, -16), new Vector2(80, 22), "CẤP 2", 14, gold, TextAnchor.MiddleLeft, true));
            }
            Image(Rect("Line", skills, Top, new Vector2(0, -312), new Vector2(560, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            briefingUpgrade = Label(skills, TopLeft, new Vector2(300, -366), new Vector2(560, 32), "", 22, ink);
            briefingRows = Rect("Upgrade rows", skills, Top, new Vector2(0, -512), new Vector2(560, 200));
            briefingFocus = (Skill)(-2);

            briefingSelection = Label(root, Center, new Vector2(-559, -326), new Vector2(640, 40), "", 18, muted, TextAnchor.MiddleLeft);
            briefingSelection.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Giữa: để trống cho ảnh TAY đứng trên bệ ở nền sảnh (Full tr. 24); không vẽ thêm gì đè lên nhân vật.

            var mission = Rect("Mission", root, Center, new Vector2(642, -99), new Vector2(530, 518));
            Plate(mission, UiKit.Plate);
            PanelTab(mission, "NHIỆM VỤ MÀN", 320);
            var story = Rect("Story", mission, Top, new Vector2(0, -170), new Vector2(446, 212));
            Plate(story, UiKit.Inset);
            Sprite(Rect("Icon", story, TopLeft, new Vector2(34, -38), Vector2.one * 30), UiArt.Icon("book"), ink);
            Mono(Label(story, TopLeft, new Vector2(244, -38), new Vector2(360, 34), "Cốt truyện màn", 25, cyan, TextAnchor.MiddleLeft, true));
            var storyText = Label(story, TopLeft, new Vector2(239, -122), new Vector2(370, 130), $"{Campaign.OfficeSummary} {Campaign.Current.goal}", 19, ink, TextAnchor.UpperLeft);
            storyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            storyText.lineSpacing = 1.05f;
            var task = Rect("Task", mission, Top, new Vector2(0, -378), new Vector2(446, 172));
            Plate(task, UiKit.InsetGold);
            Sprite(Rect("Icon disc", task, TopLeft, new Vector2(36, -38), Vector2.one * 34), UiArt.Disc, orange);
            Sprite(Rect("Icon", task, TopLeft, new Vector2(36, -38), Vector2.one * 24), UiArt.Icon("crosshair"), UiKit.OrangeInk);
            Mono(Label(task, TopLeft, new Vector2(248, -38), new Vector2(360, 34), "Nhiệm vụ của bạn", 25, gold, TextAnchor.MiddleLeft, true));
            var goal = Label(task, TopLeft, new Vector2(239, -88), new Vector2(370, 56),
                $"Thu thập {rules.requiredData} gói dữ liệu, kích hoạt Data Relay rồi thoát ra trước khi hết giờ.", 19, ink, TextAnchor.UpperLeft);
            goal.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fit(Mono(Label(task, TopLeft, new Vector2(223, -144), new Vector2(420, 24),
                $"{MissionGuide.Clock(rules.timeLimit)} · Relay {rules.relaySeconds:0}s · Không Giáp, mất tối đa {rules.captureLoss} gói", 16, cyan)), 13);

            startButton = AddButton(root, Center, new Vector2(683, -450), new Vector2(447, 91), "VÀO GAME", "play", true, game.StartRun);
            // Enter/A ở màn này: vào game nếu đã sẵn sàng, không thì chọn kỹ năng đã mở đầu tiên (không mặc định BACK).
            Button firstSkill = null;
            for (int i = 0; i < Available.Length && firstSkill == null; i++)
                if (game.IsUnlocked(Available[i])) firstSkill = skillButtons[i];
            firstButton = game.CanStart ? startButton : firstSkill ?? startButton;
        }

        /// <summary>Dòng nâng cấp của kỹ năng đang chọn (Full tr. 24): radio (đặc = đã mua cấp 2), tên chỉ số, giá trị trước → sau.</summary>
        private void BuildUpgradeRows(Skill skill, PlayerTuning tuning)
        {
            foreach (Transform child in briefingRows) Destroy(child.gameObject);
            if (skill == Skill.None)
            {
                briefingUpgrade.text = "Nâng cấp kỹ năng";
                Label(briefingRows, Top, new Vector2(0, -30), new Vector2(540, 60), "Chọn một kỹ năng đã mở để xem chỉ số nâng cấp.", 19, muted, TextAnchor.MiddleLeft)
                    .horizontalOverflow = HorizontalWrapMode.Wrap;
                return;
            }
            bool upgraded = game.IsUpgraded(skill);
            briefingUpgrade.text = $"Nâng cấp {SkillLabel(skill)}" + (upgraded ? "  ·  đã mua" : $"  ·  {tuning.upgradePrice} xu ở Cửa hàng");
            var stats = MenuPresenter.UpgradeStats(skill, tuning);
            for (int i = 0; i < stats.Length; i++)
            {
                float spacing = stats.Length > 2 ? 62 : 72;
                var row = Rect(stats[i].name, briefingRows, Top, new Vector2(0, -26 - i * spacing), new Vector2(552, stats.Length > 2 ? 50 : 52));
                Kit(row, UiKit.Style.Field);
                Sprite(Rect("Radio", row, new Vector2(0, 0.5f), new Vector2(30, 0), Vector2.one * 24), UiArt.Icon(upgraded ? "radio-on" : "radio-off"), upgraded ? orange : ink);
                Label(row, new Vector2(0, 0.5f), new Vector2(214, 0), new Vector2(320, 40), stats[i].name, 20, ink);
                var value = Label(row, new Vector2(1, 0.5f), new Vector2(-110, 0), new Vector2(200, 40), $"{stats[i].from} → <color=#4FE3F2>{stats[i].to}</color>", 20, ink, TextAnchor.MiddleRight, true);
                value.supportRichText = true;
            }
        }

        private void OpenSkillInfo(Skill skill)
        {
            infoSkill = System.Array.IndexOf(Available, skill) >= 0 ? skill : Available[0];
            returnTo = overlay;
            overlay = Overlay.SkillInfo;
            menuDirty = true;
        }

        /// <summary>
        /// Hộp THÔNG TIN KỸ NĂNG (UI tr. 37–39): cột chọn kỹ năng bên trái, tranh kỹ năng, khung Mô tả/Công dụng, dải chỉ số ở bậc
        /// hiện tại và HƯỚNG NÂNG CẤP (trước → sau). Số lấy từ <see cref="PlayerTuning"/> theo GDD 4.1.7, không dùng số minh họa
        /// của mockup. Kỹ năng chưa mở vẫn xem được, kèm điều kiện mở.
        /// </summary>
        private void BuildSkillInfo()
        {
            var tuning = game.level.player.tuning;
            Skill skill = infoSkill;
            bool unlocked = game.IsUnlocked(skill);
            bool upgraded = unlocked && game.IsUpgraded(skill);
            var card = Card(new Vector2(1440, 860), "THÔNG TIN KỸ NĂNG", cyan, 480, 30);
            AddChip(card, Vector2.one, new Vector2(-74, -74), new Vector2(72, 72), "", "close", () => CloseOverlay(), 30);

            var list = Rect("Skills", card, TopLeft, new Vector2(200, -455), new Vector2(290, 690));
            Plate(list, UiKit.Inset);
            Mono(Label(list, Top, new Vector2(0, -44), new Vector2(250, 36), "KỸ NĂNG", 26, ink, TextAnchor.MiddleCenter, true));
            for (int i = 0; i < Available.Length; i++)
            {
                Skill choice = Available[i];
                var tab = AddTab(list, Top, new Vector2(0, -122 - i * 96), new Vector2(240, 72), MenuPresenter.SkillLabel(choice).ToUpperInvariant(), null,
                    choice == skill, () =>
                    {
                        infoSkill = choice;
                        menuDirty = true;
                    }, 24);
                if (choice == skill) firstButton = tab;
            }

            var art = Rect("Art", card, TopLeft, new Vector2(560, -255), new Vector2(330, 290));
            Plate(art, UiKit.Inset);
            ArtImage(art, SkillArt(skill), Center, Vector2.zero, new Vector2(318, 278), unlocked ? Color.white : new Color(0.3f, 0.34f, 0.37f, 1), true);
            if (!unlocked)
            {
                Sprite(Rect("Lock", art, Center, new Vector2(0, 22), Vector2.one * 48), UiArt.Icon("lock"), ink);
                Shade(Label(art, Center, new Vector2(0, -30), new Vector2(300, 30), $"Mở {Campaign.UnlockCondition(skill)}", 19, ink, TextAnchor.MiddleCenter, true));
            }

            var about = Rect("About", card, TopLeft, new Vector2(1060, -255), new Vector2(620, 290));
            Plate(about, UiKit.Inset);
            Sprite(Rect("Icon", about, TopLeft, new Vector2(40, -40), Vector2.one * 28), UiArt.Icon("book"), ink);
            Mono(Label(about, TopLeft, new Vector2(220, -36), new Vector2(320, 36), "Mô tả", 28, cyan, TextAnchor.MiddleLeft, true));
            Label(about, TopLeft, new Vector2(330, -100), new Vector2(560, 96), MenuPresenter.SkillSummary(skill), 22, ink, TextAnchor.UpperLeft)
                .horizontalOverflow = HorizontalWrapMode.Wrap;
            Sprite(Rect("Icon disc", about, TopLeft, new Vector2(40, -170), Vector2.one * 32), UiArt.Disc, orange);
            Sprite(Rect("Icon", about, TopLeft, new Vector2(40, -170), Vector2.one * 22), UiArt.Icon("crosshair"), UiKit.OrangeInk);
            Mono(Label(about, TopLeft, new Vector2(220, -170), new Vector2(320, 36), "Công dụng", 28, gold, TextAnchor.MiddleLeft, true));
            Label(about, TopLeft, new Vector2(330, -234), new Vector2(560, 96), MenuPresenter.SkillUse(skill), 22, ink, TextAnchor.UpperLeft)
                .horizontalOverflow = HorizontalWrapMode.Wrap;

            // Dải chỉ số ở bậc hiện tại (mockup: Hồi chiêu | Phạm vi | Thời gian hiệu ứng), canh theo tranh và khung Mô tả, không đè cột trái.
            var stats = MenuPresenter.SkillInfoStats(skill, tuning, upgraded);
            var bar = Rect("Stats", card, TopLeft, new Vector2(882, -465), new Vector2(975, 70));
            Kit(bar, UiKit.Style.Field);
            float cell = bar.sizeDelta.x / stats.Length;
            for (int i = 0; i < stats.Length; i++)
            {
                float x = -bar.sizeDelta.x * 0.5f + cell * (i + 0.5f);
                if (i > 0) Image(Rect("Divider", bar, Center, new Vector2(x - cell * 0.5f, 0), new Vector2(2, 38)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
                var text = Label(bar, Center, new Vector2(x + 16, 0), new Vector2(cell - 44, 50), $"{stats[i].name}: <color=#4FE3F2>{stats[i].value}</color>", 21, ink, TextAnchor.MiddleCenter);
                text.supportRichText = true;
                float width = Mathf.Min(text.preferredWidth, cell - 44);
                Sprite(Rect("Icon", bar, Center, new Vector2(x + 16 - width * 0.5f - 20, 0), Vector2.one * 24), UiArt.Icon(stats[i].icon), cyan);
            }
            Image(Rect("Line", card, TopLeft, new Vector2(882, -537), new Vector2(975, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.45f));

            Mono(Label(card, TopLeft, new Vector2(560, -594), new Vector2(330, 44), "HƯỚNG NÂNG CẤP", 32, ink, TextAnchor.MiddleLeft, true));
            string status = !unlocked ? $"Khóa · mở {Campaign.UnlockCondition(skill)}"
                : upgraded ? "Đã nâng cấp lên CẤP 2 (tối đa)." : $"Đang ở CẤP 1. Nâng cấp {tuning.upgradePrice} xu ở Cửa hàng.";
            Label(card, TopLeft, new Vector2(560, -668), new Vector2(330, 90), status, 20, !unlocked ? muted : upgraded ? gold : cyan, TextAnchor.UpperLeft)
                .horizontalOverflow = HorizontalWrapMode.Wrap;
            var upgrades = MenuPresenter.UpgradeStats(skill, tuning);
            for (int i = 0; i < upgrades.Length; i++)
            {
                var row = Rect(upgrades[i].name, card, TopLeft, new Vector2(1060, -594 - i * 68), new Vector2(620, 56));
                Kit(row, UiKit.Style.Field);
                Label(row, new Vector2(0, 0.5f), new Vector2(200, 0), new Vector2(340, 40), upgrades[i].name, 22, ink);
                var value = Label(row, new Vector2(1, 0.5f), new Vector2(-120, 0), new Vector2(210, 40),
                    $"{upgrades[i].from} → <color=#4FE3F2>{upgrades[i].to}</color>", 22, ink, TextAnchor.MiddleRight, true);
                value.supportRichText = true;
            }
        }

        /// <summary>Tên tranh kỹ năng trong Resources/UI/Art (cắt từ mockup).</summary>
        private static string SkillArt(Skill skill) => skill switch
        {
            Skill.Dash => "skill_dash", Skill.BurstSprint => "skill_burst", Skill.HunterSensor => "skill_sensor", _ => null
        };

        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> artCache = new();

        private static Texture2D ArtTexture(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!artCache.TryGetValue(name, out var texture) || texture == null) artCache[name] = texture = Resources.Load<Texture2D>("UI/Art/" + name);
            return texture;
        }

        // Bỏ viền trong suốt rộng của ảnh mồi nhử, giữ tỉ lệ và lề nhỏ cho cả HUD và Túi đồ.
        private static void FitArt(RawImage image, string key, AspectRatioFitter fitter)
        {
            var uv = key == "item_decoy" ? new Rect(0.20f, 0.20f, 0.60f, 0.54f) : new Rect(0, 0, 1, 1);
            image.uvRect = uv;
            fitter.aspectRatio = image.texture.width * uv.width / (image.texture.height * uv.height);
        }

        /// <summary>
        /// Ảnh minh họa (Resources/UI/Art) giữ đúng tỉ lệ trong khung: <paramref name="cover"/> lấp kín khung và cắt phần thừa,
        /// không thì vừa khít trong khung. Trả về null nếu thiếu ảnh để nơi gọi dùng icon thay thế.
        /// </summary>
        private RawImage ArtImage(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color tint, bool cover = false)
        {
            var texture = ArtTexture(name);
            if (texture == null) return null;
            var frame = Rect("Art " + name, parent, anchor, position, size);
            if (cover) frame.gameObject.AddComponent<RectMask2D>();
            var holder = Stretched("Image", frame);
            var image = holder.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = tint;
            image.raycastTarget = false;
            var fitter = holder.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = cover ? AspectRatioFitter.AspectMode.EnvelopeParent : AspectRatioFitter.AspectMode.FitInParent;
            FitArt(image, name, fitter);
            return image;
        }

        /// <summary>Nhãn tiêu đề dạng banner lục giác gắn trên mép trên trái của bảng (Full tr. 24 "CHỌN KỸ NĂNG", "NHIỆM VỤ MÀN").</summary>
        private void PanelTab(RectTransform panel, string title, float width = 300)
        {
            var tab = Rect("Tab", panel, TopLeft, new Vector2(width * 0.5f + 28, 0), new Vector2(width, 64));
            Kit(tab, UiKit.Style.Banner);
            Mono(Label(tab, Center, new Vector2(0, 1), new Vector2(width - 40, 44), title, 25, new Color(0.55f, 0.94f, 1f), TextAnchor.MiddleCenter, true));
        }

        private void UpdateBriefing()
        {
            if (startButton == null) return;
            var tuning = game.level.player.tuning;
            for (int i = 0; i < Available.Length; i++)
            {
                Skill value = Available[i];
                bool unlocked = game.IsUnlocked(value);
                bool equipped = unlocked && game.Selected == value;
                skillButtons[i].interactable = unlocked;
                // Mockup UI tr. 14, 37–39: kỹ năng khóa vẫn hiện tranh mờ kèm khóa và điều kiện mở; kỹ năng đã chọn (= trang bị) viền vàng có dấu ✓.
                if (skillArts[i] != null) skillArts[i].color = unlocked ? Color.white : new Color(0.3f, 0.34f, 0.37f, 1);
                skillIcons[i].enabled = !unlocked;
                skillStatus[i].enabled = !unlocked;
                if (!unlocked) skillStatus[i].text = $"Mở {Campaign.UnlockCondition(value)}";
                skillNames[i].color = unlocked ? ink : muted;
                var style = equipped ? UiKit.Style.FrameActive : UiKit.Style.Frame;
                var sprite = UiKit.Get(style, skillFrames[i].rectTransform.sizeDelta);
                if (skillFrames[i].sprite != sprite)
                {
                    skillFrames[i].sprite = sprite;
                    var swap = skillButtons[i].spriteState;
                    swap.highlightedSprite = swap.selectedSprite = equipped ? sprite : UiKit.Get(style, skillFrames[i].rectTransform.sizeDelta, UiKit.State.Hover);
                    skillButtons[i].spriteState = swap;
                }
                skillBadges[i].SetActive(equipped);
                skillLevels[i].enabled = unlocked && game.IsUpgraded(value);
            }
            // Dòng nâng cấp: kỹ năng đã chọn; chỉ dựng lại khi đổi kỹ năng.
            Skill focus = game.Selected;
            if (focus != briefingFocus)
            {
                briefingFocus = focus;
                BuildUpgradeRows(game.IsUnlocked(focus) ? focus : Skill.None, tuning);
            }
            bool ready = game.Selected != Skill.None && game.IsUnlocked(game.Selected);
            briefingSelection.text = ready ? $"Đã trang bị {SkillLabel(game.Selected)}."
                : game.Selected != Skill.None ? "Kỹ năng đã chọn không còn hợp lệ. Hãy chọn lại."
                : game.IsUnlocked(Skill.BurstSprint) || game.IsUnlocked(Skill.Dash) || game.IsUnlocked(Skill.HunterSensor)
                    ? "Chưa trang bị kỹ năng. Chọn một kỹ năng để vào game."
                    : "Chưa mở kỹ năng nào. Có thể vào game với thao tác cơ bản.";
            briefingSelection.color = ready ? cyan : game.Selected != Skill.None ? orange : muted;
            SetInteractable(startButton, game.CanStart);
            var current = eventSystem.currentSelectedGameObject;
            if (current == null || (current.TryGetComponent<Button>(out var selected) && !selected.interactable))
            {
                Button available = System.Array.Find(skillButtons, button => button.interactable);
                eventSystem.SetSelectedGameObject((game.CanStart ? startButton : available ?? startButton).gameObject);
            }
        }

        private string BriefingSkillInfo(Skill skill, PlayerTuning tuning)
        {
            if (skill == Skill.None) return "Chọn một kỹ năng đã mở để xem tác dụng và hướng nâng cấp.";
            bool upgraded = game.IsUpgraded(skill);
            var text = new System.Text.StringBuilder();
            text.Append(upgraded ? "Nâng cấp " : "Hướng nâng cấp ").Append(SkillLabel(skill)).Append(upgraded ? " (đã mua, cấp 2)" : $" ({tuning.upgradePrice} xu ở Cửa hàng)").Append('\n');
            text.Append(MenuPresenter.SkillDescription(skill, tuning, upgraded)).Append('\n');
            foreach (var stat in MenuPresenter.UpgradeStats(skill, tuning))
                text.Append(upgraded ? "● " : "○ ").Append(stat.name).Append(":  ").Append(stat.from).Append("  →  ").Append(stat.to).Append('\n');
            return text.ToString().TrimEnd();
        }

        private void BuildPause()
        {
            var card = Card(new Vector2(640, 660), "TẠM DỪNG", cyan, 440, 40);
            AddButton(card, Top, new Vector2(0, -140), ButtonSize, "TIẾP TỤC", "play", true, game.TogglePause);
            AddButton(card, Top, new Vector2(0, -248), ButtonSize, "CHƠI LẠI", "retry", false, game.Restart);
            AddButton(card, Top, new Vector2(0, -356), ButtonSize, "HIỂN THỊ", "monitor", false, () => OpenOverlay(Overlay.Display));
            AddButton(card, Top, new Vector2(0, -464), ButtonSize, "ĐIỀU KHIỂN", "keyboard", false, () => OpenOverlay(Overlay.Controls));
            AddButton(card, Top, new Vector2(0, -572), ButtonSize, "THOÁT", "exit", false, game.OpenMainMenu);
        }

        private void BuildComplete()
        {
            var result = game.LastResult;
            var mission = game.Mission;
            var rules = game.level.rules;
            var card = Card(new Vector2(1440, 910), "LEVEL COMPLETE", cyan, 440, 30);
            Title(card, -106, "TRÍCH XUẤT DỮ LIỆU THÀNH CÔNG");

            // GDD 6.8.7: 1 sao hoàn thành; 2 sao còn ≥30% thời gian và bị bắt ≤2; 3 sao còn ≥50% và không bị bắt.
            var rating = Rect("Rating", card, Top, new Vector2(0, -292), new Vector2(1290, 220));
            Plate(rating, UiKit.InsetGold);
            Sprite(Rect("Glow", rating, Center, Vector2.zero, new Vector2(1338, 268)), UiArt.Glow, new Color(gold.r, gold.g, gold.b, 0.35f));
            Brackets(rating, 20, 30, new Color(1, 1, 1, 0.75f));
            var tab = Rect("Tab", rating, Top, Vector2.zero, new Vector2(380, 60));
            Kit(tab, UiKit.Style.BannerGold);
            Mono(Label(tab, Center, Vector2.zero, new Vector2(340, 44), "ĐÁNH GIÁ", 25, gold, TextAnchor.MiddleCenter, true));
            string[] criteria =
            {
                "Hoàn thành màn chơi",
                $"Còn ≥{LevelResult.TwoStarTime * 100:0}% thời gian\nbị bắt tối đa {LevelResult.TwoStarCaptures} lần",
                $"Còn ≥{LevelResult.ThreeStarTime * 100:0}% thời gian\nkhông bị bắt"
            };
            for (int i = 0; i < 3; i++)
            {
                bool lit = result.Stars > i;
                var position = new Vector2((i - 1) * 380, 20);
                // Sao theo mockup (Full tr. 27): sao vàng có quầng sáng khi đạt, sao viền trắng khi chưa đạt.
                if (lit) ArtImage(rating, "star_glow", Center, position, Vector2.one * 170, new Color(1, 1, 1, 0.75f));
                Sprite(Rect("Star", rating, Center, position, Vector2.one * 112), UiArt.Icon(lit ? "star" : "star-outline"), lit ? new Color(1f, 0.8f, 0.2f) : new Color(1, 1, 1, 0.85f));
                Label(rating, Center, new Vector2((i - 1) * 380, -76), new Vector2(380, 52), criteria[i], 19, lit ? cyan : muted, TextAnchor.MiddleCenter);
            }

            // Khi chốt điểm chỉ hiển thị số giây trọn vẹn như tiền thưởng. HUD khi chơi vẫn đếm ngược lên giây.
            StatCard(card, new Vector2(-435, -486), "timer", "THỜI GIAN CÒN LẠI", MissionGuide.Clock(Mathf.Floor(result.Remaining)));
            StatCard(card, new Vector2(0, -486), "layers", "DỮ LIỆU THU THẬP", $"{mission.ValidData}/{mission.RequiredData}");
            StatCard(card, new Vector2(435, -486), "skull", "SỐ LẦN BỊ BẮT", result.Captures.ToString());

            var rewards = Rect("Rewards", card, Top, new Vector2(0, -652), new Vector2(1290, 166));
            Kit(rewards, UiKit.Style.Card);
            Image(Rect("Divider", rewards, Center, Vector2.zero, new Vector2(2, 120)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            var evidence = mission.Evidence;
            if (evidence.Count == 0 || ArtImage(rewards, LoreArt(evidence[evidence.Count - 1].Category), new Vector2(0, 0.5f), new Vector2(110, 0), Vector2.one * 120, Color.white) == null)
                Sprite(Rect("File", rewards, new Vector2(0, 0.5f), new Vector2(110, 0), Vector2.one * 112), UiArt.Icon("file"), cyan);
            string file = evidence.Count > 0 ? DataPickup.CategoryTitle(evidence[evidence.Count - 1].Category).ToUpperInvariant() : "KHÔNG CÓ";
            Label(rewards, new Vector2(0, 0.5f), new Vector2(390, 34), new Vector2(380, 24), "TỆP ĐÃ GIẢI MÃ", 16, ink, TextAnchor.MiddleLeft, true);
            var fileName = Mono(Label(rewards, new Vector2(0, 0.5f), new Vector2(390, -4), new Vector2(380, 48), file, 32, cyan, TextAnchor.MiddleLeft, true));
            fileName.resizeTextForBestFit = true;
            fileName.resizeTextMinSize = 18;
            fileName.resizeTextMaxSize = 32;
            Label(rewards, new Vector2(0, 0.5f), new Vector2(390, -42), new Vector2(380, 24), $"{evidence.Count} tệp đã thu thập", 16, muted);
            if (ArtImage(rewards, "coin", Center, new Vector2(100, 0), Vector2.one * 104, Color.white) == null)
                Sprite(Rect("Coins", rewards, Center, new Vector2(100, 0), Vector2.one * 112), UiArt.Icon("coins"), gold);
            Label(rewards, Center, new Vector2(290, 30), new Vector2(200, 24), "XU NHẬN ĐƯỢC", 16, ink, TextAnchor.MiddleLeft, true);
            Mono(Label(rewards, Center, new Vector2(290, -14), new Vector2(200, 60), $"+{result.Coins}", 48, ink, TextAnchor.MiddleLeft, true));
            Label(rewards, new Vector2(1, 0.5f), new Vector2(-150, 0), new Vector2(260, 60),
                $"Thưởng hoàn thành: +{LevelResult.BaseCoins}\nThưởng thời gian: +{result.Coins - LevelResult.BaseCoins}", 17, cyan, TextAnchor.MiddleRight);

            AddButton(card, Top, new Vector2(-405, -800), ButtonSize, "TIẾP TỤC", "play", true, game.OpenBriefing);
            AddButton(card, Top, new Vector2(0, -800), ButtonSize, "CHƠI LẠI", "retry", false, game.Restart);
            AddButton(card, Top, new Vector2(405, -800), ButtonSize, "SẢNH CHÍNH", "home", false, game.OpenMainMenu);
            string footer = $"Tốt nhất {Stars(game.BestStars)}   ·   Tổng {game.Coins} xu" +
                (rules.completionUnlock != Skill.None && game.IsUnlocked(rules.completionUnlock) ? $"   ·   Đã mở {SkillLabel(rules.completionUnlock)}" : "");
            if (game.SaveFailed) footer += "   ·   Không lưu được hồ sơ";
            Label(card, Top, new Vector2(0, -872), new Vector2(1300, 26), footer, 16, game.SaveFailed ? red : muted, TextAnchor.MiddleCenter);
        }

        private void BuildGameOver()
        {
            var mission = game.Mission;
            var result = game.LastResult;
            var card = Card(new Vector2(1440, 880), "GAME OVER", red, 440, 30);
            Title(card, -132, "HẾT THỜI GIAN");
            Label(card, Top, new Vector2(0, -174), new Vector2(800, 30), "Nhiệm vụ thất bại", 21, cyan, TextAnchor.MiddleCenter);

            var warn = Rect("Warning", card, Top, new Vector2(0, -358), new Vector2(1290, 224));
            Kit(warn, UiKit.Style.Card);
            Brackets(warn, 20, 30, new Color(1, 1, 1, 0.75f));
            Sprite(Rect("Warning", warn, Center, new Vector2(0, 36), Vector2.one * 100), UiArt.Icon("warning"), red);
            Mono(Label(warn, Center, new Vector2(0, -38), new Vector2(1200, 40), "HÃY CẨN THẬN VỚI CÁC MỐI NGUY HIỂM", 30, red, TextAnchor.MiddleCenter, true));
            Label(warn, Center, new Vector2(0, -80), new Vector2(1200, 28), FailureDetail(mission), 17, muted, TextAnchor.MiddleCenter);

            int progress = mission.Relay == RelayState.Complete ? 100
                : Mathf.Clamp(Mathf.FloorToInt(100f * mission.ValidData / Mathf.Max(1, mission.RequiredData)), 0, 100);
            StatCard(card, new Vector2(-435, -586), "signal", "TIẾN ĐỘ DỮ LIỆU", $"{progress}%");
            StatCard(card, new Vector2(0, -586), "layers", "DỮ LIỆU THU THẬP", $"{mission.ValidData}/{mission.RequiredData}");
            StatCard(card, new Vector2(435, -586), "skull", "SỐ LẦN BỊ BẮT", result.Captures.ToString());

            AddButton(card, Top, new Vector2(-405, -746), ButtonSize, "CHƠI LẠI", "retry", true, game.Restart);
            AddButton(card, Top, new Vector2(0, -746), ButtonSize, "ĐỔI KỸ NĂNG", "hex", false, game.OpenBriefing);
            AddButton(card, Top, new Vector2(405, -746), ButtonSize, "SẢNH CHÍNH", "home", false, game.OpenMainMenu);
            if (game.SaveFailed) Label(card, Top, new Vector2(0, -838), new Vector2(1200, 26), "Không lưu được hồ sơ.", 16, red, TextAnchor.MiddleCenter);
        }

        private static string FailureDetail(MissionManager mission) =>
            $"Hết giờ với {mission.ValidData}/{mission.RequiredData} dữ liệu" + (mission.Relay switch
            {
                RelayState.Complete => ", đã truyền xong nhưng chưa tới cổng thoát.",
                RelayState.Transmitting => $", Data Relay mới truyền {Mathf.FloorToInt(mission.RelayProgress * 100)}%.",
                _ => "."
            });

        // ------------------------------------------------------------------------------------------------- Cài đặt

        private void BuildControls()
        {
            var panel = SettingsPanel("keyboard", "Điều khiển");
            Mono(Label(panel, TopLeft, new Vector2(215, -129), new Vector2(340, 40), "Độ nhạy chuột", 24, ink));
            var value = Mono(Label(panel, TopLeft, new Vector2(1070, -129), new Vector2(110, 36), Percent(pending.sensitivity), 22, ink));
            AddSlider(panel, new Vector2(668, -129), 612, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, pending.sensitivity, v =>
            {
                pending.sensitivity = v;
                value.text = Percent(v);
            });
            Separator(panel, -183, 45, 1140);
            // Phím cố định trong PlayerInput (chưa hỗ trợ đổi phím).
            (string, string[])[] left =
            {
                ("Di chuyển", new[] { "W", "A", "S", "D" }), ("Chạy", new[] { "SHIFT" }), ("Nhảy", new[] { "SPACE" }),
                ("Kỹ năng", new[] { "E" }), ("Vật phẩm tự thân", new[] { "Q" })
            };
            (string, string[])[] right =
            {
                ("Cúi", new[] { "CTRL" }), ("Nằm / Ngồi", new[] { "C" }), ("Đèn pin / Quét", new[] { "T", "R" }),
                ("Tương tác", new[] { "F" }), ("Chọn vật phẩm", new[] { "1", "2", "3", "4" })
            };
            float[] rows = { -226, -309, -390, -471, -553 };
            for (int i = 0; i < rows.Length; i++)
            {
                KeyRow(panel, 45, 548, rows[i], left[i].Item1, left[i].Item2);
                KeyRow(panel, 612, 1126, rows[i], right[i].Item1, right[i].Item2);
                if (i < rows.Length - 1)
                {
                    Separator(panel, rows[i] - 42, 45, 560);
                    Separator(panel, rows[i] - 42, 610, 1140);
                }
            }
            Image(Rect("Divider", panel, TopLeft, new Vector2(585, -390), new Vector2(2, 400)), new Color(cyan.r, cyan.g, cyan.b, 0.55f));
            Separator(panel, -612, 45, 1140);
            SettingsFooter(panel, GameSettings.Section.Controls);
        }

        private void BuildDisplay()
        {
            var panel = SettingsPanel("monitor", "Hiển thị");
            float[] rows = { -150, -262, -374, -486 };
            string[] names = { "Chế độ màn hình", "Độ phân giải", "Độ sáng", "Kích thước giao diện" };
            for (int i = 0; i < rows.Length; i++)
            {
                Mono(Label(panel, TopLeft, new Vector2(243, rows[i]), new Vector2(400, 40), names[i], 24, ink));
                Separator(panel, rows[i] - 56, 43, 1137);
            }
            Button resolution = null;
            void RefreshResolution()
            {
                var target = GameSettings.ResolveDisplay(pending, GameSettings.DisplaySize);
                resolution.interactable = pending.mode != GameSettings.DisplayMode.HalfScreen;
                resolution.GetComponentInChildren<Text>().text = $"{target.width} × {target.height}";
            }
            var modes = System.Array.ConvertAll(GameSettings.Modes, GameSettings.ModeName);
            AddDropdown(panel, new Vector2(875, rows[0]), "Chế độ màn hình", modes, () => System.Array.IndexOf(GameSettings.Modes, pending.mode),
                i =>
                {
                    pending.mode = GameSettings.Modes[i];
                    RefreshResolution();
                });
            var sizes = GameSettings.Resolutions(new Vector2Int(pending.width, pending.height));
            resolution = AddDropdown(panel, new Vector2(875, rows[1]), "Độ phân giải", sizes.ConvertAll(size => $"{size.x} × {size.y}").ToArray(),
                () => sizes.IndexOf(new Vector2Int(pending.width, pending.height)), i =>
                {
                    pending.width = sizes[i].x;
                    pending.height = sizes[i].y;
                });
            RefreshResolution();
            var value = Mono(Label(panel, TopLeft, new Vector2(1047, rows[2]), new Vector2(90, 36), Percent(pending.brightness), 22, ink));
            AddSlider(panel, new Vector2(670, rows[2]), 616, 0, 1, pending.brightness, v =>
            {
                pending.brightness = v;
                value.text = Percent(v);
            });
            AddDropdown(panel, new Vector2(875, rows[3]), "Kích thước giao diện", System.Array.ConvertAll(GameSettings.UiScales, Percent),
                () => pending.uiScale, i => pending.uiScale = i);
            // Chỉ khôi phục chế độ màn hình, độ phân giải, độ sáng, kích thước giao diện; không đụng Âm thanh/Đồ họa/Điều khiển.
            SettingsFooter(panel, GameSettings.Section.Display);
        }

        private void ApplyPending()
        {
            GameSettings.Apply(pending);
            CloseOverlay();
        }

        private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100)}%";

        /// <summary>
        /// Bảng nội dung Cài đặt (Full tr. 13, 31): khung góc vuông viền cyan, biểu tượng và tên tab ở đầu. Ở sảnh có cột tab bên
        /// trái và thanh nav dưới (đóng bằng nav/Esc như mockup); mở từ Tạm dừng thì không có cột tab nên có nút ✕ để đóng.
        /// </summary>
        private RectTransform SettingsPanel(string icon, string title)
        {
            bool tabs = visibleState == GameState.MainMenu;
            if (tabs) SettingsTabColumn();
            var panel = Rect(title, menu, Center, new Vector2(tabs ? 268 : 0, tabs ? 13 : 0), new Vector2(1180, 756));
            if (!tabs) Image(Rect("Backing", panel, Center, Vector2.zero, new Vector2(1180, 756)), new Color(0.01f, 0.05f, 0.07f, 0.6f));
            Plate(panel, UiKit.Plate);
            Sprite(Rect("Icon", panel, TopLeft, new Vector2(68, -63), Vector2.one * 46), UiArt.Icon(icon), ink);
            Mono(Label(panel, TopLeft, new Vector2(320, -63), new Vector2(400, 44), title, 28, ink, TextAnchor.MiddleLeft, true));
            if (!tabs)
            {
                var close = Rect("Close", panel, Vector2.one, new Vector2(-48, -48), Vector2.one * 48);
                var fill = Image(close, Color.white);
                fill.raycastTarget = true;
                var button = MenuButton(close);
                Skin(button, fill, UiKit.Style.Chip, close.sizeDelta);
                Sprite(Rect("Icon", close, Center, Vector2.zero, Vector2.one * 24), UiArt.Icon("close"), ink);
                button.onClick.AddListener(() => CloseOverlay());
            }
            return panel;
        }

        private void KeyRow(RectTransform panel, float left, float right, float y, string name, string[] keys)
        {
            Mono(Label(panel, TopLeft, new Vector2(left + 160, y), new Vector2(320, 40), name, 22, ink));
            float x = right;
            for (int i = keys.Length - 1; i >= 0; i--)
            {
                float width = Mathf.Max(46, 22 + keys[i].Length * 19);
                var cap = Rect("Key", panel, TopLeft, new Vector2(x - width * 0.5f, y), new Vector2(width, 48));
                Kit(cap, UiKit.Style.Chip);
                Mono(Label(cap, Center, Vector2.zero, new Vector2(width, 44), keys[i], 24, cyan, TextAnchor.MiddleCenter, true));
                x -= width + 12;
            }
        }

        private void Separator(RectTransform parent, float y, float from, float to) =>
            Image(Rect("Separator", parent, TopLeft, new Vector2((from + to) * 0.5f, y), new Vector2(to - from, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));

        /// <summary>Công tắc bật/tắt (mockup Cài đặt tr. 18, 20): nút gạt căn phải hàng, chữ TẮT/BẬT bên phải; Enter/Space hoặc bấm chuột để đổi.</summary>
        private void AddSwitch(RectTransform parent, float y, System.Func<bool> get, System.Action flip)
        {
            var rect = Rect("Switch", parent, TopLeft, new Vector2(1010, y), new Vector2(84, 40));
            var track = Sprite(rect, UiArt.Disc, Color.white);
            track.sprite = UiKit.Get(UiKit.Style.Option, rect.sizeDelta);
            track.raycastTarget = true;
            var edge = Image(Stretched("Edge", rect), Color.clear);
            var knob = Rect("Knob", rect, new Vector2(0, 0.5f), Vector2.zero, Vector2.one * 30);
            var knobImage = Sprite(knob, UiArt.Disc, ink);
            var text = Mono(Label(parent, TopLeft, new Vector2(1105, y), new Vector2(80, 36), "", 22, ink, TextAnchor.MiddleLeft, true));
            var button = MenuButton(rect);
            button.targetGraphic = track;
            button.colors = new ColorBlock
            {
                normalColor = Color.white, highlightedColor = new Color(1.25f, 1.25f, 1.25f), selectedColor = new Color(1.25f, 1.25f, 1.25f),
                pressedColor = new Color(0.85f, 0.85f, 0.85f), disabledColor = new Color(0.5f, 0.5f, 0.5f), colorMultiplier = 1.25f, fadeDuration = 0.08f
            };
            void Show()
            {
                bool on = get();
                knob.anchoredPosition = new Vector2(on ? 63 : 21, 0);
                knobImage.color = on ? gold : new Color(0.75f, 0.85f, 0.88f);
                track.color = on ? new Color(1f, 0.85f, 0.5f) : Color.white;
                text.text = on ? "BẬT" : "TẮT";
                text.color = on ? gold : ink;
            }
            button.onClick.AddListener(() =>
            {
                flip();
                Show();
            });
            Show();
        }

        private void AddSlider(RectTransform parent, Vector2 position, float width, float min, float max, float value, System.Action<float> changed)
        {
            var rect = Rect("Slider", parent, TopLeft, position, new Vector2(width, 40));
            var track = Rect("Track", rect, Center, Vector2.zero, Vector2.zero);
            track.anchorMin = new Vector2(0, 0.5f);
            track.anchorMax = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(0, 12);
            Sprite(track, UiArt.Panel, new Color(0.06f, 0.15f, 0.17f), 6).raycastTarget = true;
            var fillArea = Stretched("Fill Area", rect);
            fillArea.offsetMin = new Vector2(16, 14);
            fillArea.offsetMax = new Vector2(-16, -14);
            var fill = Stretched("Fill", fillArea);
            fill.offsetMin = new Vector2(-16, 0);
            Sprite(fill, UiArt.Gradient, Color.white);
            var glow = fill.gameObject.AddComponent<Shadow>();
            glow.effectColor = new Color(1, 0.6f, 0.1f, 0.35f);
            glow.effectDistance = new Vector2(0, -2);
            var handleArea = Stretched("Handle Area", rect);
            handleArea.offsetMin = new Vector2(16, 0);
            handleArea.offsetMax = new Vector2(-16, 0);
            var handle = Rect("Handle", handleArea, Center, Vector2.zero, new Vector2(34, -6));
            var knob = Sprite(handle, UiArt.Disc, Color.white);
            knob.raycastTarget = true;
            Sprite(Stretched("Edge", handle), UiArt.ThickRing, new Color(0.75f, 0.97f, 1f));
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.colors = new ColorBlock
            {
                normalColor = new Color(0.06f, 0.42f, 0.48f), highlightedColor = new Color(0.12f, 0.62f, 0.7f),
                selectedColor = new Color(0.12f, 0.62f, 0.7f), pressedColor = cyan, disabledColor = Color.gray,
                colorMultiplier = 1, fadeDuration = 0.1f
            };
            slider.onValueChanged.AddListener(v => changed(v));
        }

        // ------------------------------------------------------------------------------------------------- Khối dựng chung

        /// <summary>
        /// Nền tối có lưới và góc khung như mockup màn kết quả, phủ kín màn hình. Gắn vào <see cref="menuRoot"/>: lúc gọi, <see cref="menu"/> vẫn là khung của lần dựng trước
        /// (đã chờ hủy) nên nền gắn vào đó sẽ biến mất cùng nó và cảnh 3D lộ ra sau bảng kết quả.
        /// </summary>
        private void Backdrop()
        {
            Image(Stretched("Backdrop", menuRoot), new Color(0.01f, 0.032f, 0.042f, 1));
            var grid = Sprite(Stretched("Grid", menuRoot), UiArt.Grid, new Color(cyan.r, cyan.g, cyan.b, 0.05f));
            grid.type = UnityEngine.UI.Image.Type.Tiled;
            var frame = Stretched("Frame", menuRoot);
            frame.offsetMin = new Vector2(24, 24);
            frame.offsetMax = new Vector2(-24, -24);
            Sprite(frame, UiArt.Frame, new Color(1, 1, 1, 0.2f), 3);
            var inner = Stretched("Inner", menuRoot);
            inner.offsetMin = new Vector2(60, 50);
            inner.offsetMax = new Vector2(-60, -50);
            Brackets(inner, 0, 64, new Color(1, 1, 1, 0.8f));
        }

        /// <summary>
        /// Thẻ chính của popup/kết quả (Full tr. 27, 48): nền tối vát góc có quầng màu, khung trong mảnh, vạch cam ở góc và banner
        /// lục giác cyan mang tiêu đề trên mép trên. Khung ngoài theo <paramref name="edge"/> (đỏ cho Game Over).
        /// </summary>
        private RectTransform Card(Vector2 size, string tab, Color edge, float tabWidth, int tabFont)
        {
            var card = Rect("Card", menu, Center, Vector2.zero, size);
            Sprite(Rect("Glow", card, Center, Vector2.zero, size + Vector2.one * 48), UiArt.Glow, new Color(edge.r, edge.g, edge.b, 0.55f));
            Sprite(card, UiArt.Panel, new Color(0.012f, 0.063f, 0.086f, 0.96f));
            // Lớp nền thứ hai: nền hộp thoại trong mockup (UI tr. 23, 31, 34, 35) đặc, không để lộ sảnh/màn Cài đặt phía sau.
            Sprite(Stretched("Fill", card), UiArt.Panel, new Color(0.012f, 0.063f, 0.086f, 1f));
            Sprite(Stretched("Edge", card), UiArt.Frame, edge);
            var inner = Stretched("Inner", card);
            inner.offsetMin = Vector2.one * 14;
            inner.offsetMax = -Vector2.one * 14;
            Sprite(inner, UiArt.Frame, new Color(cyan.r, cyan.g, cyan.b, 0.25f), 1.5f);
            Image(Rect("Accent", card, TopLeft, new Vector2(70, -14), new Vector2(80, 3)), orange);
            Image(Rect("Accent", card, TopLeft, new Vector2(14, -54), new Vector2(3, 80)), orange);
            Image(Rect("Accent", card, Vector2.right, new Vector2(-70, 14), new Vector2(80, 3)), orange);
            // Banner tiêu đề luôn cyan, kể cả GAME OVER (mockup UI tr. 35: chỉ khung ngoài đỏ).
            var title = Rect("Tab", card, Top, Vector2.zero, new Vector2(tabWidth, 70));
            Kit(title, UiKit.Style.Banner);
            Mono(Label(title, Center, new Vector2(0, 1), new Vector2(tabWidth - 50, 52), tab, Mathf.Max(tabFont, 28), new Color(0.55f, 0.94f, 1f), TextAnchor.MiddleCenter, true));
            return card;
        }

        /// <summary>Tiêu đề giữa thẻ, có hai vạch hai bên.</summary>
        private void Title(RectTransform card, float y, string text, int size = 34, Color? color = null)
        {
            var label = Label(card, Top, new Vector2(0, y), new Vector2(1200, 48), text, size, color ?? ink, TextAnchor.MiddleCenter, true);
            float half = label.preferredWidth * 0.5f + 30;
            Image(Rect("Line", card, Top, new Vector2(-half - 120, y), new Vector2(240, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.7f));
            Image(Rect("Line", card, Top, new Vector2(half + 120, y), new Vector2(240, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.7f));
        }

        private void StatCard(RectTransform parent, Vector2 position, string icon, string title, string value)
        {
            var card = Rect(title, parent, Top, position, new Vector2(420, 120));
            Kit(card, UiKit.Style.Card);
            Sprite(Rect("Icon", card, new Vector2(0, 0.5f), new Vector2(68, 0), Vector2.one * 66), UiArt.Icon(icon), cyan);
            Image(Rect("Divider", card, new Vector2(0, 0.5f), new Vector2(126, 0), new Vector2(2, 70)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            Label(card, new Vector2(0, 0.5f), new Vector2(276, 24), new Vector2(260, 24), title, 15, ink, TextAnchor.MiddleLeft, true);
            Mono(Label(card, new Vector2(0, 0.5f), new Vector2(276, -14), new Vector2(260, 50), value, 38, cyan, TextAnchor.MiddleLeft, true));
        }

        /// <summary>Bốn góc khung chữ L bên trong một khối.</summary>
        private void Brackets(RectTransform parent, float inset, float length, Color color)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                var anchor = new Vector2(corner % 2, corner / 2);
                var sign = new Vector2(anchor.x == 0 ? 1 : -1, anchor.y == 0 ? 1 : -1);
                Vector2 origin = sign * inset;
                Image(Rect("Bracket", parent, anchor, origin + new Vector2(sign.x * length * 0.5f, 0), new Vector2(length, 3)), color);
                Image(Rect("Bracket", parent, anchor, origin + new Vector2(0, sign.y * length * 0.5f), new Vector2(3, length)), color);
            }
        }

        // onClick dùng chung cho chuột và bàn phím, không phát âm khi chỉ đổi tiêu điểm.
        private Button MenuButton(RectTransform rect)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(ConfirmSelection);
            return button;
        }

        private void ConfirmSelection()
        {
            if (feedback == null && game != null) feedback = game.GetComponent<AudioFeedback>();
            if (feedback != null && feedback.isActiveAndEnabled) feedback.ConfirmSelection();
        }

        /// <summary>
        /// Nút theo bộ component (UI-01): nút chính cam (Full tr. 6/24) hoặc nút phụ viền cyan; sprite đổi theo trạng thái
        /// normal/hover(focus)/pressed/disabled. Nhãn SUSE Mono Bold như mockup; nút chính có biểu tượng trong đĩa nâu.
        /// </summary>
        private Button AddButton(RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size, string text, string icon, bool primary, System.Action action)
        {
            var rect = Rect(text, parent, anchor, position, size);
            var fill = Image(rect, Color.white);
            fill.raycastTarget = true;
            var button = MenuButton(rect);
            Skin(button, fill, primary ? UiKit.Style.Primary : UiKit.Style.Secondary, size);
            Color color = primary ? UiKit.OrangeInk : ink;
            // Chữ trên nút 28 px (UI Design Full tr. 22); nút thấp hơn 78 px thì thu nhỏ theo chiều cao.
            int fontSize = Mathf.Clamp(Mathf.RoundToInt(size.y * 0.36f), 16, 28);
            float iconSize = primary ? Mathf.Round(size.y * 0.36f) : Mathf.Round(fontSize * 1.15f);
            float shift = icon != null ? (iconSize + 12) * 0.5f : 0;
            // Nút chính: vùng chữ lệch trái vì góc dưới phải là phần vát có sọc.
            float bias = primary ? -Mathf.Min(size.y, 110) * 0.12f : 0;
            var label = Mono(Label(rect, Center, new Vector2(shift + bias, 0), new Vector2(size.x - 40, size.y), text, fontSize, color, TextAnchor.MiddleCenter, true));
            if (icon != null)
            {
                float x = shift + bias - Mathf.Min(label.preferredWidth, size.x - 40) * 0.5f - 12 - iconSize * 0.5f;
                if (primary)
                {
                    Sprite(Rect("Icon disc", rect, Center, new Vector2(x, 0), Vector2.one * iconSize), UiArt.Disc, UiKit.OrangeInk);
                    Sprite(Rect("Icon", rect, Center, new Vector2(x + iconSize * 0.04f, 0), Vector2.one * iconSize * 0.62f), UiArt.Icon(icon), new Color(1, 0.62f, 0.1f));
                }
                else Sprite(Rect("Icon", rect, Center, new Vector2(x, 0), Vector2.one * iconSize), UiArt.Icon(icon), color);
            }
            button.onClick.AddListener(() => action());
            if (firstButton == null) firstButton = button;
            return button;
        }

        /// <summary>Gắn sprite UiKit theo trạng thái cho nút (SpriteSwap); hover và focus bàn phím dùng cùng sprite sáng.</summary>
        private static void Skin(Selectable button, Image target, UiKit.Style style, Vector2 size)
        {
            // Bốn trạng thái lấy một lần: hình gốc chỉ vẽ một lần, trạng thái khác suy ra (UiKit.GetStates).
            var states = UiKit.GetStates(style, size);
            target.sprite = states.normal;
            target.type = UnityEngine.UI.Image.Type.Simple;
            target.color = Color.white;
            button.targetGraphic = target;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = states.hover, selectedSprite = states.hover,
                pressedSprite = states.pressed,
                disabledSprite = states.disabled
            };
        }

        /// <summary>Khung tĩnh (không bấm) dùng sprite UiKit.</summary>
        private static Image Kit(RectTransform rect, UiKit.Style style)
        {
            var image = Image(rect, Color.white);
            image.sprite = UiKit.Get(style, rect.sizeDelta);
            return image;
        }

        /// <summary>Khung lớn 9-slice của UiKit (Plate/Inset/InsetGold).</summary>
        private static Image Plate(RectTransform rect, Sprite sprite)
        {
            var image = Image(rect, Color.white);
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            return image;
        }

        private Text Mono(Text text)
        {
            text.font = fontMono;
            text.fontStyle = FontStyle.Normal;
            return text;
        }

        /// <summary>Nút dạng chip (BACK ✕, Đổi Arc ›): bát giác vát nhỏ, chữ mono, biểu tượng bên phải chữ như mockup.</summary>
        private Button AddChip(RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size, string text, string icon, System.Action action, int fontSize = 22)
        {
            var rect = Rect(text, parent, anchor, position, size);
            var fill = Image(rect, Color.white);
            fill.raycastTarget = true;
            var button = MenuButton(rect);
            Skin(button, fill, UiKit.Style.Chip, size);
            float iconSize = fontSize * 0.95f;
            var label = Mono(Label(rect, Center, new Vector2(icon != null ? -iconSize * 0.5f - 4 : 0, 0), new Vector2(size.x - 16, size.y), text, fontSize, ink, TextAnchor.MiddleCenter, true));
            if (icon != null)
                Sprite(Rect("Icon", rect, Center, new Vector2(label.preferredWidth * 0.5f + 4, 0), Vector2.one * iconSize), UiArt.Icon(icon), ink);
            button.onClick.AddListener(() => action());
            return button;
        }

        /// <summary>Tab (Full tr. 12/13/29): vát góc trên trái, tab đang chọn tô cam chữ nâu.</summary>
        /// <summary>Tab vát góc; tab điều hướng lớn dùng chữ 32 px (UI Design Full tr. 22), danh sách nhỏ truyền cỡ riêng.</summary>
        private Button AddTab(RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size, string text, string icon, bool active, System.Action action, int fontSize = TabFontSize)
        {
            var rect = Rect(text, parent, anchor, position, size);
            var fill = Image(rect, Color.white);
            fill.raycastTarget = true;
            var button = MenuButton(rect);
            Skin(button, fill, active ? UiKit.Style.TabActive : UiKit.Style.Tab, size);
            Color color = active ? UiKit.OrangeInk : ink;
            float iconSize = fontSize * 1.25f;
            var label = Mono(Label(rect, Center, new Vector2(icon != null ? iconSize * 0.5f + 8 : 0, 0), new Vector2(size.x - 30, size.y), text, fontSize, color, TextAnchor.MiddleCenter, true));
            if (icon != null)
                Sprite(Rect("Icon", rect, Center, new Vector2(iconSize * 0.5f + 8 - Mathf.Min(label.preferredWidth, size.x - 30) * 0.5f - 14 - iconSize * 0.5f, 0), Vector2.one * iconSize), UiArt.Icon(icon), color);
            button.onClick.AddListener(() => action());
            return button;
        }

        /// <summary>Tô màu kiểu cũ cho ô tranh/ô chọn còn dùng sprite trắng (UiArt.Panel) làm nền.</summary>
        private static ColorBlock Colors(bool primary) => primary
            ? new ColorBlock
            {
                normalColor = new Color(0.95f, 0.56f, 0.08f), highlightedColor = new Color(1, 0.7f, 0.26f), selectedColor = new Color(1, 0.66f, 0.2f),
                pressedColor = new Color(0.8f, 0.44f, 0.05f), disabledColor = new Color(0.32f, 0.24f, 0.13f), colorMultiplier = 1, fadeDuration = 0.1f
            }
            : new ColorBlock
            {
                normalColor = new Color(0.04f, 0.14f, 0.17f), highlightedColor = new Color(0.08f, 0.28f, 0.32f), selectedColor = new Color(0.07f, 0.25f, 0.29f),
                pressedColor = new Color(0.1f, 0.34f, 0.38f), disabledColor = new Color(0.03f, 0.07f, 0.08f), colorMultiplier = 1, fadeDuration = 0.1f
            };

        /// <summary>Chip thông tin (xu, hồ sơ): không bấm được, cùng khung với <see cref="AddChip"/>.</summary>
        private RectTransform InfoChip(RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = Rect("Chip", parent, anchor, position, size);
            Kit(rect, UiKit.Style.Chip);
            return rect;
        }

        private static readonly System.Collections.Generic.List<Graphic> GraphicBuffer = new();

        /// <summary>Khóa/mở nút và làm mờ chữ, biểu tượng. Chỉ quét con khi trạng thái thật sự đổi (UpdateBriefing gọi mỗi frame).</summary>
        private static void SetInteractable(Button button, bool value)
        {
            if (button.interactable == value) return;
            button.interactable = value;
            button.GetComponentsInChildren(GraphicBuffer);
            foreach (var graphic in GraphicBuffer)
            {
                if (graphic == button.targetGraphic) continue;
                var c = graphic.color;
                c.a = value ? 1 : 0.35f;
                graphic.color = c;
            }
            GraphicBuffer.Clear();
        }

        private RectTransform Panel(RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size, Color fill, Color edge, float corner = 1)
        {
            var rect = Rect("Panel", parent, anchor, position, size);
            Sprite(rect, UiArt.Panel, fill, corner);
            Sprite(Stretched("Edge", rect), UiArt.Frame, edge, corner);
            return rect;
        }

        private Text Label(RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size, string value,
            int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
        {
            var text = Rect("Label", parent, anchor, position, size).gameObject.AddComponent<Text>();
            text.font = bold ? fontBold : font;
            text.text = value;
            text.fontSize = fontSize;
            // Có bản Inter Bold thật thì không làm đậm giả (chữ bị nhòe, rộng ra).
            text.fontStyle = bold && fontBold == font ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = alignment;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Tiêu đề màn hình/nhãn tab: SUSE Bold (UI Design Full tr. 22). SUSE không có ★ ☆ ✓ nên chỉ dùng cho chữ thường.</summary>
        private Text Title(Text text)
        {
            text.font = fontTitle;
            text.fontStyle = FontStyle.Normal;
            return text;
        }

        /// <summary>Bóng chữ để đọc được trên nền game sáng.</summary>
        private static Text Shade(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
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

        private static RectTransform Stretched(string name, RectTransform parent)
        {
            var rect = Rect(name, parent, Center, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Image dùng sprite của <see cref="UiArt"/>; sprite có viền 9-slice thì kéo giãn theo kiểu Sliced.</summary>
        private static Image Sprite(RectTransform rect, Sprite sprite, Color color, float corner = 1)
        {
            var image = Image(rect, color);
            image.sprite = sprite;
            if (sprite.border != Vector4.zero)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = corner;
            }
            return image;
        }

        public static string Stars(int stars) => new string('★', Mathf.Clamp(stars, 0, 3)) + new string('☆', 3 - Mathf.Clamp(stars, 0, 3));

        public static string ResultDetails(LevelResult result, int bestStars, int totalCoins) => result.Completed
            ? $"{result.Stars} sao  ·  +{result.Coins} xu (100 + {Mathf.FloorToInt(result.Remaining)} giây còn lại)\n" +
                $"Bị bắt {result.Captures} lần  ·  Tốt nhất {bestStars} sao  ·  Tổng {totalCoins} xu"
            : $"0 sao  ·  Hết giờ nên không nhận sao và xu.\nBị bắt {result.Captures} lần  ·  Tổng {totalCoins} xu";

        private static string SkillDescription(Skill value, PlayerTuning tuning, bool upgraded = false) =>
            MenuPresenter.SkillDescription(value, tuning, upgraded);
    }
}
