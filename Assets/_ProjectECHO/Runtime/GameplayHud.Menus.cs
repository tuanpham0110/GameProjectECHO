using UnityEngine;
using UnityEngine.UI;

namespace ProjectEcho
{
    public sealed partial class GameplayHud
    {
        private enum Overlay { None, Display, Controls, Audio, Graphics, Account, Quit, Arc, Shop, Bag, Guide, Service }

        private static readonly Skill[] Available = MenuPresenter.Skills;
        /// <summary>Kích thước thiết kế của mọi màn menu (mockup 1920×1080).</summary>
        internal static readonly Vector2 DesignSize = new(1920, 1080);
        private static readonly Vector2 Top = new(0.5f, 1);
        private static readonly Vector2 TopLeft = new(0, 1);
        private static readonly Vector2 ButtonSize = new(360, 82);

        private Overlay overlay;
        private bool menuDirty;
        private GameSettings.Values pending;
        private Button firstButton;
        private Button startButton;
        private Button confirmButton;
        private Text briefingSelection;
        private readonly Button[] skillButtons = new Button[3];
        private readonly Image[] skillFrames = new Image[3];
        private readonly Image[] skillIcons = new Image[3];
        private readonly RawImage[] skillArts = new RawImage[3];
        private readonly Text[] skillNames = new Text[3];
        private readonly Text[] skillStatus = new Text[3];
        private Text briefingUpgrade;
        private Skill briefingFocus = (Skill)(-1);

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
            if (overHud) Image(Stretched("Shade", menuRoot), new Color(0.004f, 0.02f, 0.028f, 0.62f));
            else if (lobby || visibleState == GameState.Briefing)
            {
                bool panelScreen = lobby && (overlay == Overlay.Arc || overlay == Overlay.Shop || overlay == Overlay.Bag);
                LobbyBackdrop(lobby && overlay == Overlay.None ? 0 : visibleState == GameState.Briefing && overlay == Overlay.None ? 0.22f : panelScreen ? 0.45f : 0.72f,
                    lobby && IsSettings(overlay), panelScreen);
            }
            else Backdrop();
            // Nền phủ kín màn hình; nội dung dựng trong khung 1920×1080 co đều theo canvas (FitMenu).
            menu = Rect("Menu content", menuRoot, Center, Vector2.zero, DesignSize);
            FitMenu();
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
        /// Hệ số co khung thiết kế để vừa canvas: UI Scale lớn (120% → canvas 1600×900 ở 16:9) hoặc màn 16:10 / 21:9 làm canvas nhỏ
        /// hơn 1920×1080 ở một chiều, khi đó menu thu nhỏ đều để không panel/nút nào ra ngoài màn hình. Không phóng to quá 100%.
        /// </summary>
        internal static float MenuFit(Vector2 canvas) =>
            canvas.x <= 0 || canvas.y <= 0 ? 1 : Mathf.Min(1, canvas.x / DesignSize.x, canvas.y / DesignSize.y);

        private void FitMenu()
        {
            if (menu == null) return;
            float fit = MenuFit(menuRoot.rect.size);
            if (!Mathf.Approximately(menu.localScale.x, fit)) menu.localScale = new Vector3(fit, fit, 1);
        }

        private void OpenOverlay(Overlay value)
        {
            overlay = value;
            pending = GameSettings.Current;
            menuDirty = true;
        }

        private static bool IsSettings(Overlay value) => value is Overlay.Audio or Overlay.Display or Overlay.Graphics or Overlay.Controls or Overlay.Account;

        /// <summary>ESC hoặc nút đóng/BACK: hộp thoại (Thoát, dịch vụ) về màn đã mở nó; các màn khác về menu gốc.</summary>
        private bool CloseOverlay()
        {
            if (overlay == Overlay.None) return false;
            overlay = overlay is Overlay.Quit or Overlay.Service ? returnTo : Overlay.None;
            returnTo = Overlay.None;
            menuDirty = true;
            return true;
        }

        // ------------------------------------------------------------------------------------------------- Màn hình

        /// <summary>
        /// Chuẩn bị nhiệm vụ theo mockup (Full tr. 8/46/73): chọn kỹ năng bên trái, khu vực nhân vật ở giữa (không xoay 3D, đã chốt),
        /// cốt truyện và nhiệm vụ màn bên phải, VÀO GAME góc dưới phải. Vẫn giữ bước XÁC NHẬN kỹ năng (Spec EC-01…EC-05).
        /// </summary>
        private void BuildBriefing()
        {
            var rules = game.level.rules;
            // Tiêu đề theo mockup ("MÀN 02"): số thứ tự Level trong Arc; Level ngoài chiến dịch thì giữ tên hiển thị.
            var root = ScreenFrame(Campaign.Position(rules.levelId, out _, out int levelIndex)
                ? $"MÀN {levelIndex + 1:00}" : rules.displayName.ToUpperInvariant(), game.OpenMainMenu);
            var fill = new Color(0.02f, 0.08f, 0.1f, 0.9f);
            var edge = new Color(cyan.r, cyan.g, cyan.b, 0.55f);

            // Trái: chọn kỹ năng + thông tin nâng cấp của kỹ năng đang chọn.
            var skills = Panel(root, Center, new Vector2(-620, -10), new Vector2(580, 760), fill, edge, 2);
            PanelTab(skills, "CHỌN KỸ NĂNG");
            Label(skills, TopLeft, new Vector2(290, -84), new Vector2(520, 28), "Chọn 1 trong 3 kỹ năng để trang bị cho TAY", 18, ink);
            for (int i = 0; i < Available.Length; i++)
            {
                Skill choice = Available[i];
                var rect = Rect(MenuPresenter.SkillLabel(choice), skills, Top, new Vector2((i - 1) * 178, -205), new Vector2(166, 170));
                var tile = Sprite(rect, UiArt.Panel, Color.white, 1.4f);
                tile.raycastTarget = true;
                skillFrames[i] = Sprite(Stretched("Edge", rect), UiArt.Frame, cyan, 1.4f);
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = tile;
                button.colors = Colors(false);
                button.onClick.AddListener(() => game.Select(choice));
                skillButtons[i] = button;
                // Tranh kỹ năng theo mockup (Full tr. 24); không có tranh thì dùng icon vẽ sẵn. Icon còn lại làm dấu khóa đè lên tranh.
                skillArts[i] = ArtImage(rect, SkillArt(choice), Top, new Vector2(0, -50), new Vector2(156, 78), Color.white);
                skillIcons[i] = Sprite(Rect("Icon", rect, Top, new Vector2(0, -50), Vector2.one * (skillArts[i] != null ? 40 : 58)), UiArt.Icon(SkillIcon(choice)), ink);
                skillNames[i] = Label(rect, Top, new Vector2(0, -106), new Vector2(160, 28), MenuPresenter.SkillLabel(choice).ToUpperInvariant(), 17, ink, TextAnchor.MiddleCenter, true);
                skillStatus[i] = Label(rect, Top, new Vector2(0, -142), new Vector2(158, 40), "", 13, cyan, TextAnchor.MiddleCenter, true);
                skillStatus[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            Image(Rect("Line", skills, Top, new Vector2(0, -312), new Vector2(520, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            briefingUpgrade = Label(skills, TopLeft, new Vector2(290, -432), new Vector2(520, 220), "", 17, ink, TextAnchor.UpperLeft);
            briefingUpgrade.horizontalOverflow = HorizontalWrapMode.Wrap;
            briefingUpgrade.lineSpacing = 1.2f;
            briefingFocus = (Skill)(-1);
            briefingSelection = Label(skills, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(530, 52), "", 17, muted, TextAnchor.MiddleCenter);
            briefingSelection.horizontalOverflow = HorizontalWrapMode.Wrap;
            confirmButton = AddButton(skills, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(340, 76), "XÁC NHẬN", "check", false, game.Confirm);

            // Giữa: để trống cho ảnh TAY đứng trên bệ ở nền sảnh (Full tr. 24); không vẽ thêm gì đè lên nhân vật.

            // Phải: cốt truyện màn và nhiệm vụ.
            var mission = Panel(root, Center, new Vector2(620, -10), new Vector2(580, 760), fill, edge, 2);
            PanelTab(mission, "NHIỆM VỤ MÀN");
            var story = Panel(mission, Top, new Vector2(0, -190), new Vector2(530, 190), new Color(0.01f, 0.05f, 0.06f, 0.92f), edge, 3);
            Sprite(Rect("Icon", story, TopLeft, new Vector2(34, -34), Vector2.one * 30), UiArt.Icon("file"), ink);
            Label(story, TopLeft, new Vector2(260, -34), new Vector2(420, 32), "Cốt truyện màn", 22, ink, TextAnchor.MiddleLeft, true);
            var storyText = Label(story, TopLeft, new Vector2(265, -112), new Vector2(490, 120),
                $"{Campaign.OfficeSummary} {Campaign.Current.goal}", 16, muted, TextAnchor.UpperLeft);
            storyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var task = Panel(mission, Top, new Vector2(0, -470), new Vector2(530, 340), new Color(0.06f, 0.05f, 0.01f, 0.9f), gold, 3);
            Sprite(Rect("Icon", task, TopLeft, new Vector2(34, -34), Vector2.one * 30), UiArt.Icon("diamond"), gold);
            Label(task, TopLeft, new Vector2(260, -34), new Vector2(420, 32), "Nhiệm vụ của bạn", 22, gold, TextAnchor.MiddleLeft, true);
            Label(task, TopLeft, new Vector2(265, -74), new Vector2(490, 26),
                $"Thời gian {MissionGuide.Clock(rules.timeLimit)}  ·  {rules.requiredData} gói dữ liệu  ·  Relay {rules.relaySeconds:0} s", 16, cyan);
            var steps = Label(task, TopLeft, new Vector2(265, -200), new Vector2(490, 220), MissionGuide.Briefing(rules), 15, ink, TextAnchor.UpperLeft);
            steps.horizontalOverflow = HorizontalWrapMode.Wrap;
            steps.lineSpacing = 1.15f;

            startButton = AddButton(root, Vector2.right, new Vector2(-250, 90), new Vector2(400, 92), "VÀO GAME", "play", true, game.StartRun);
            // Enter/A ở màn này: vào game nếu đã sẵn sàng, không thì chọn kỹ năng đã mở đầu tiên (không mặc định BACK).
            Button firstSkill = null;
            for (int i = 0; i < Available.Length && firstSkill == null; i++)
                if (game.IsUnlocked(Available[i])) firstSkill = skillButtons[i];
            firstButton = game.CanStart ? startButton : firstSkill ?? startButton;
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
            fitter.aspectRatio = (float)texture.width / texture.height;
            return image;
        }

        /// <summary>Nhãn tiêu đề gắn trên mép trên của panel (mockup "CHỌN KỸ NĂNG", "NHIỆM VỤ MÀN").</summary>
        private void PanelTab(RectTransform panel, string title)
        {
            var tab = Panel(panel, TopLeft, new Vector2(170, 0), new Vector2(280, 54), new Color(0.03f, 0.15f, 0.18f, 1), cyan, 1.4f);
            Title(Label(tab, Center, Vector2.zero, new Vector2(266, 44), title, 22, ink, TextAnchor.MiddleCenter, true));
        }

        private void UpdateBriefing()
        {
            if (startButton == null) return;
            var tuning = game.level.player.tuning;
            for (int i = 0; i < Available.Length; i++)
            {
                Skill value = Available[i];
                bool unlocked = game.IsUnlocked(value);
                bool choosing = unlocked && game.Selected == value && game.NeedsSkillConfirmation;
                bool equipped = unlocked && game.Confirmed == value;
                skillButtons[i].interactable = unlocked;
                // Spec mục 6: kỹ năng khóa vẫn hiện tác dụng kèm biểu tượng khóa và điều kiện mở; đang chọn có dấu, đã xác nhận có ✓.
                skillIcons[i].sprite = UiArt.Icon(unlocked ? SkillIcon(value) : "lock");
                skillIcons[i].color = unlocked ? choosing ? orange : equipped ? cyan : ink : muted;
                if (skillArts[i] != null)
                {
                    skillArts[i].color = unlocked ? Color.white : new Color(0.28f, 0.33f, 0.36f, 1);
                    skillIcons[i].enabled = !unlocked;
                    skillIcons[i].color = ink;
                }
                skillNames[i].color = unlocked ? ink : muted;
                skillFrames[i].color = choosing ? orange : equipped ? cyan : unlocked ? new Color(cyan.r, cyan.g, cyan.b, 0.45f) : new Color(0.5f, 0.6f, 0.65f, 0.3f);
                skillStatus[i].text = !unlocked ? $"KHÓA · mở {Campaign.UnlockCondition(value)}" : choosing ? "ĐANG CHỌN" : equipped ? "✓ ĐÃ TRANG BỊ" : "BẤM ĐỂ CHỌN";
                if (unlocked && game.IsUpgraded(value)) skillStatus[i].text += " · CẤP 2";
                skillStatus[i].color = !unlocked ? muted : choosing ? orange : equipped ? cyan : muted;
            }
            // Khung dưới: tác dụng và hướng nâng cấp của kỹ năng đang chọn (hoặc đã trang bị).
            Skill focus = game.Selected != Skill.None ? game.Selected : game.Confirmed;
            if (focus != briefingFocus)
            {
                briefingFocus = focus;
                briefingUpgrade.text = BriefingSkillInfo(focus, tuning);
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
            SetInteractable(confirmButton, game.IsUnlocked(game.Selected) && game.NeedsSkillConfirmation);
            SetInteractable(startButton, game.CanStart);
            var current = eventSystem.currentSelectedGameObject;
            if (current == null || (current.TryGetComponent<Button>(out var selected) && !selected.interactable))
            {
                Button available = System.Array.Find(skillButtons, button => button.interactable);
                eventSystem.SetSelectedGameObject((game.CanStart ? startButton : available ?? confirmButton).gameObject);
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
            var rating = Panel(card, Top, new Vector2(0, -292), new Vector2(1290, 220), new Color(0.04f, 0.1f, 0.1f, 0.92f), gold, 1.5f);
            Sprite(Rect("Glow", rating, Center, Vector2.zero, new Vector2(1338, 268)), UiArt.Glow, new Color(gold.r, gold.g, gold.b, 0.35f));
            Brackets(rating, 20, 30, new Color(1, 1, 1, 0.75f));
            var tab = Panel(rating, Top, Vector2.zero, new Vector2(380, 54), new Color(0.07f, 0.09f, 0.06f, 1), gold, 1.4f);
            Label(tab, Center, Vector2.zero, new Vector2(360, 44), "ĐÁNH GIÁ", 24, gold, TextAnchor.MiddleCenter, true);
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
                if (lit) Sprite(Rect("Star glow", rating, Center, position, Vector2.one * 150), UiArt.Disc, new Color(gold.r, gold.g, gold.b, 0.12f));
                Sprite(Rect("Star", rating, Center, position, Vector2.one * 108), UiArt.Icon(lit ? "star" : "star-outline"), lit ? gold : new Color(1, 1, 1, 0.85f));
                Label(rating, Center, new Vector2((i - 1) * 380, -76), new Vector2(380, 52), criteria[i], 19, lit ? cyan : muted, TextAnchor.MiddleCenter);
            }

            StatCard(card, new Vector2(-435, -486), "timer", "THỜI GIAN CÒN LẠI", MissionGuide.Clock(result.Remaining));
            StatCard(card, new Vector2(0, -486), "layers", "DỮ LIỆU THU THẬP", $"{mission.ValidData}/{mission.RequiredData}");
            StatCard(card, new Vector2(435, -486), "skull", "SỐ LẦN BỊ BẮT", result.Captures.ToString());

            var rewards = Panel(card, Top, new Vector2(0, -652), new Vector2(1290, 166), new Color(0.03f, 0.1f, 0.12f, 0.9f), cyan, 1.6f);
            Image(Rect("Divider", rewards, Center, Vector2.zero, new Vector2(2, 120)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            Sprite(Rect("File", rewards, new Vector2(0, 0.5f), new Vector2(110, 0), Vector2.one * 112), UiArt.Icon("file"), cyan);
            var evidence = mission.Evidence;
            string file = evidence.Count > 0 ? DataPickup.CategoryTitle(evidence[evidence.Count - 1].Category).ToUpperInvariant() : "KHÔNG CÓ";
            Label(rewards, new Vector2(0, 0.5f), new Vector2(390, 34), new Vector2(380, 24), "TỆP ĐÃ GIẢI MÃ", 16, ink, TextAnchor.MiddleLeft, true);
            var fileName = Label(rewards, new Vector2(0, 0.5f), new Vector2(390, -4), new Vector2(380, 48), file, 32, cyan, TextAnchor.MiddleLeft, true);
            fileName.resizeTextForBestFit = true;
            fileName.resizeTextMinSize = 18;
            fileName.resizeTextMaxSize = 32;
            Label(rewards, new Vector2(0, 0.5f), new Vector2(390, -42), new Vector2(380, 24), $"{evidence.Count} tệp đã thu thập", 16, muted);
            if (ArtImage(rewards, "coin", Center, new Vector2(100, 0), Vector2.one * 104, Color.white) == null)
                Sprite(Rect("Coins", rewards, Center, new Vector2(100, 0), Vector2.one * 112), UiArt.Icon("coins"), gold);
            Label(rewards, Center, new Vector2(290, 30), new Vector2(200, 24), "XU NHẬN ĐƯỢC", 16, ink, TextAnchor.MiddleLeft, true);
            Label(rewards, Center, new Vector2(290, -14), new Vector2(200, 60), $"+{result.Coins}", 48, ink, TextAnchor.MiddleLeft, true);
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

            var warn = Panel(card, Top, new Vector2(0, -358), new Vector2(1290, 224), new Color(0.03f, 0.09f, 0.11f, 0.9f), cyan, 1.6f);
            Brackets(warn, 20, 30, new Color(1, 1, 1, 0.75f));
            Sprite(Rect("Warning", warn, Center, new Vector2(0, 36), Vector2.one * 100), UiArt.Icon("warning"), red);
            Label(warn, Center, new Vector2(0, -38), new Vector2(1200, 40), "HÃY CẨN THẬN VỚI CÁC MỐI NGUY HIỂM", 30, red, TextAnchor.MiddleCenter, true);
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
            var panel = SettingsPanel("keyboard", "Điều Khiển");
            Label(panel, TopLeft, new Vector2(215, -129), new Vector2(340, 40), "Độ nhạy chuột", 24, ink);
            var value = Label(panel, TopLeft, new Vector2(1070, -129), new Vector2(110, 36), Percent(pending.sensitivity), 22, ink);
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
                ("Cúi", new[] { "CTRL" }), ("Nằm / Ngồi", new[] { "C" }), ("Đèn Scanner", new[] { "T" }),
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
            var panel = SettingsPanel("monitor", "Hiển Thị");
            float[] rows = { -185, -306, -426, -545 };
            string[] names = { "Chế độ màn hình", "Độ phân giải", "Độ sáng", "Kích thước giao diện" };
            for (int i = 0; i < rows.Length; i++)
            {
                Label(panel, TopLeft, new Vector2(245, rows[i]), new Vector2(400, 40), names[i], 24, ink);
                Separator(panel, rows[i] - 56, 45, 1140);
            }
            AddCycler(panel, new Vector2(875, rows[0]), () => GameSettings.ModeName(pending.mode), () =>
            {
                int index = System.Array.IndexOf(GameSettings.Modes, pending.mode);
                pending.mode = GameSettings.Modes[(index + 1) % GameSettings.Modes.Length];
            });
            AddCycler(panel, new Vector2(875, rows[1]), () => $"{pending.width} × {pending.height}", () =>
            {
                var sizes = GameSettings.Resolutions(new Vector2Int(pending.width, pending.height));
                var next = sizes[(sizes.IndexOf(new Vector2Int(pending.width, pending.height)) + 1) % sizes.Count];
                pending.width = next.x;
                pending.height = next.y;
            });
            var value = Label(panel, TopLeft, new Vector2(1090, rows[2]), new Vector2(90, 36), Percent(pending.brightness), 22, ink);
            AddSlider(panel, new Vector2(717, rows[2]), 614, 0, 1, pending.brightness, v =>
            {
                pending.brightness = v;
                value.text = Percent(v);
            });
            AddCycler(panel, new Vector2(875, rows[3]), () => Percent(GameSettings.UiScales[pending.uiScale]), () =>
                pending.uiScale = (pending.uiScale + 1) % GameSettings.UiScales.Length);
            // Chỉ khôi phục chế độ màn hình, độ phân giải, độ sáng, kích thước giao diện; không đụng Âm thanh/Đồ họa/Điều khiển.
            SettingsFooter(panel, GameSettings.Section.Display);
        }

        private void ApplyPending()
        {
            GameSettings.Apply(pending);
            CloseOverlay();
        }

        private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100)}%";

        private RectTransform SettingsPanel(string icon, string title)
        {
            bool tabs = visibleState == GameState.MainMenu;
            if (tabs) SettingsTabColumn();
            var panel = Rect(title, menu, Center, new Vector2(tabs ? 150 : 0, 0), new Vector2(1184, 756));
            Sprite(panel, UiArt.Panel, new Color(0.02f, 0.085f, 0.1f, 1), 4);
            Sprite(Stretched("Edge", panel), UiArt.Frame, new Color(cyan.r, cyan.g, cyan.b, 0.85f), 4);
            Sprite(Rect("Icon", panel, TopLeft, new Vector2(72, -62), Vector2.one * 48), UiArt.Icon(icon), ink);
            Label(panel, TopLeft, new Vector2(320, -62), new Vector2(400, 40), title, 26, ink, TextAnchor.MiddleLeft, true);
            var close = Rect("Close", panel, Vector2.one, new Vector2(-48, -48), Vector2.one * 44);
            var fill = Sprite(close, UiArt.Panel, Color.white, 4);
            fill.raycastTarget = true;
            Sprite(Stretched("Edge", close), UiArt.Frame, new Color(cyan.r, cyan.g, cyan.b, 0.7f), 4);
            Sprite(Rect("Icon", close, Center, Vector2.zero, Vector2.one * 26), UiArt.Icon("close"), ink);
            var button = close.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.colors = Colors(false);
            button.onClick.AddListener(() => CloseOverlay());
            return panel;
        }

        private void KeyRow(RectTransform panel, float left, float right, float y, string name, string[] keys)
        {
            Label(panel, TopLeft, new Vector2(left + 160, y), new Vector2(320, 40), name, 23, ink);
            float x = right;
            for (int i = keys.Length - 1; i >= 0; i--)
            {
                float width = Mathf.Max(46, 22 + keys[i].Length * 19);
                var cap = Panel(panel, TopLeft, new Vector2(x - width * 0.5f, y), new Vector2(width, 48), new Color(0.02f, 0.06f, 0.07f, 0.9f), cyan, 4);
                Label(cap, Center, Vector2.zero, new Vector2(width, 44), keys[i], 26, cyan, TextAnchor.MiddleCenter, true);
                x -= width + 12;
            }
        }

        private void Separator(RectTransform parent, float y, float from, float to) =>
            Image(Rect("Separator", parent, TopLeft, new Vector2((from + to) * 0.5f, y), new Vector2(to - from, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));

        private void AddCycler(RectTransform parent, Vector2 position, System.Func<string> label, System.Action next)
        {
            var rect = Rect("Option", parent, TopLeft, position, new Vector2(503, 50));
            var fill = Sprite(rect, UiArt.Panel, Color.white, 4);
            fill.raycastTarget = true;
            Sprite(Stretched("Edge", rect), UiArt.Frame, cyan, 4);
            var text = Label(rect, new Vector2(0, 0.5f), new Vector2(226, 0), new Vector2(420, 46), label(), 23, ink, TextAnchor.MiddleLeft, true);
            Sprite(Rect("Chevron", rect, new Vector2(1, 0.5f), new Vector2(-30, 0), Vector2.one * 30), UiArt.Icon("chevron-down"), ink);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.colors = Colors(false);
            button.onClick.AddListener(() =>
            {
                next();
                text.text = label();
            });
        }

        /// <summary>Công tắc bật/tắt (mockup Cài đặt tr. 18, 20): nút gạt căn phải hàng, chữ TẮT/BẬT bên phải; Enter/Space hoặc bấm chuột để đổi.</summary>
        private void AddSwitch(RectTransform parent, float y, System.Func<bool> get, System.Action flip)
        {
            var rect = Rect("Switch", parent, TopLeft, new Vector2(1010, y), new Vector2(84, 40));
            var track = Sprite(rect, UiArt.Panel, Color.white, 6);
            track.raycastTarget = true;
            var edge = Sprite(Stretched("Edge", rect), UiArt.Frame, cyan, 6);
            var knob = Rect("Knob", rect, new Vector2(0, 0.5f), Vector2.zero, Vector2.one * 30);
            var knobImage = Sprite(knob, UiArt.Disc, ink);
            var text = Label(parent, TopLeft, new Vector2(1105, y), new Vector2(80, 36), "", 22, ink, TextAnchor.MiddleLeft, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = track;
            button.colors = Colors(false);
            void Show()
            {
                bool on = get();
                knob.anchoredPosition = new Vector2(on ? 63 : 21, 0);
                knobImage.color = on ? gold : ink;
                edge.color = on ? gold : cyan;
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
            var handleArea = Stretched("Handle Area", rect);
            handleArea.offsetMin = new Vector2(16, 0);
            handleArea.offsetMax = new Vector2(-16, 0);
            var handle = Rect("Handle", handleArea, Center, Vector2.zero, new Vector2(34, -6));
            var knob = Sprite(handle, UiArt.Disc, Color.white);
            knob.raycastTarget = true;
            Sprite(Stretched("Edge", handle), UiArt.Ring, ink);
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
                normalColor = new Color(0.3f, 0.52f, 0.58f), highlightedColor = new Color(0.45f, 0.78f, 0.85f),
                selectedColor = new Color(0.45f, 0.78f, 0.85f), pressedColor = cyan, disabledColor = Color.gray,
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

        /// <summary>Thẻ chính: nền vát góc, viền phát sáng, khung trong và nhãn tiêu đề trên đỉnh.</summary>
        private RectTransform Card(Vector2 size, string tab, Color edge, float tabWidth, int tabFont)
        {
            var card = Rect("Card", menu, Center, Vector2.zero, size);
            Sprite(Rect("Glow", card, Center, Vector2.zero, size + Vector2.one * 48), UiArt.Glow, new Color(edge.r, edge.g, edge.b, 0.6f));
            Sprite(card, UiArt.Panel, panelFill);
            Sprite(Stretched("Edge", card), UiArt.Frame, edge);
            var inner = Stretched("Inner", card);
            inner.offsetMin = Vector2.one * 14;
            inner.offsetMax = -Vector2.one * 14;
            Sprite(inner, UiArt.Frame, new Color(cyan.r, cyan.g, cyan.b, 0.25f), 1.5f);
            Image(Rect("Accent", card, TopLeft, new Vector2(70, -14), new Vector2(80, 3)), orange);
            Image(Rect("Accent", card, TopLeft, new Vector2(14, -54), new Vector2(3, 80)), orange);
            Image(Rect("Accent", card, Vector2.right, new Vector2(-70, 14), new Vector2(80, 3)), orange);
            var title = Panel(card, Top, Vector2.zero, new Vector2(tabWidth, 62), new Color(0.03f, 0.15f, 0.18f, 1), cyan, 1.2f);
            Image(Rect("Accent", title, Center, new Vector2(-tabWidth * 0.5f + 36, -27), new Vector2(40, 3)), orange);
            Title(Label(title, Center, Vector2.zero, new Vector2(tabWidth - 24, 52), tab, tabFont, new Color(0.6f, 0.96f, 1), TextAnchor.MiddleCenter, true));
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
            var card = Panel(parent, Top, position, new Vector2(420, 120), new Color(0.03f, 0.1f, 0.12f, 0.9f), cyan, 1.6f);
            Sprite(Rect("Icon", card, new Vector2(0, 0.5f), new Vector2(68, 0), Vector2.one * 72), UiArt.Icon(icon), cyan);
            Image(Rect("Divider", card, new Vector2(0, 0.5f), new Vector2(126, 0), new Vector2(2, 70)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            Label(card, new Vector2(0, 0.5f), new Vector2(276, 22), new Vector2(260, 24), title, 15, ink, TextAnchor.MiddleLeft, true);
            Label(card, new Vector2(0, 0.5f), new Vector2(276, -16), new Vector2(260, 50), value, 38, cyan, TextAnchor.MiddleLeft, true);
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

        private Button AddButton(RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size, string text, string icon, bool primary, System.Action action)
        {
            var rect = Rect(text, parent, anchor, position, size);
            var fill = Sprite(rect, UiArt.Panel, Color.white, 2);
            fill.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.colors = Colors(primary);
            Sprite(Stretched("Edge", rect), UiArt.Frame, primary ? new Color(1, 0.85f, 0.4f) : new Color(cyan.r, cyan.g, cyan.b, 0.85f), 2);
            Sprite(Rect("Corner", rect, TopLeft, new Vector2(10, -10), Vector2.one * 20), UiArt.Icon("corner"), primary ? gold : cyan);
            Color color = primary ? new Color(0.16f, 0.07f, 0.01f) : ink;
            var label = Label(rect, Center, new Vector2(icon != null ? 20 : 0, 0), new Vector2(size.x - 60, size.y), text, 24, color, TextAnchor.MiddleCenter, true);
            if (icon != null)
            {
                float x = 20 - label.preferredWidth * 0.5f - 30;
                Sprite(Rect("Icon", rect, Center, new Vector2(x, 0), Vector2.one * 30), UiArt.Icon(icon), color);
            }
            button.onClick.AddListener(() => action());
            if (firstButton == null) firstButton = button;
            return button;
        }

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
