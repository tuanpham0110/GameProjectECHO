using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectEcho
{
    /// <summary>
    /// Sảnh chính và các màn phụ theo mockup UI: Sảnh (tr. 13), Arc (tr. 11), Cửa hàng (tr. 24–26), Túi đồ (tr. 15–17), Cài đặt
    /// nhiều tab (tr. 18–23), Hướng dẫn chơi. Chức năng cần máy chủ (tài khoản, Diễn đàn, Hòm thư) hiện rõ là chưa cấu hình dịch vụ.
    /// </summary>
    public sealed partial class GameplayHud
    {
        private static readonly Overlay[] SettingsTabs = { Overlay.Audio, Overlay.Display, Overlay.Graphics, Overlay.Controls, Overlay.Account };
        private static Texture2D lobbyArt, settingsArt;
        private Overlay returnTo;
        private string serviceTitle;
        private int arcIndex;
        private MissionDataType loreCategory;
        private int shopTab = 1;
        private int shopSkill;
        private int bagTab = 1;

        private static Texture2D Art(ref Texture2D cache, string path) => cache != null ? cache : cache = Resources.Load<Texture2D>(path);

        /// <summary>Ảnh sảnh (tr. 13) phủ kín màn hình, giữ tỉ lệ; tối dần khi mở màn phụ. Không có ảnh thì dùng nền lưới.</summary>
        private void LobbyBackdrop(float dim, bool settings = false)
        {
            var texture = settings ? Art(ref settingsArt, "UI/SettingsBackground") : Art(ref lobbyArt, "UI/LobbyBackground");
            if (texture == null)
            {
                Backdrop();
                return;
            }
            Image(Stretched("Base", menu), Color.black);
            var art = Stretched("Lobby art", menu);
            var image = art.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = (float)texture.width / texture.height;
            if (dim > 0) Image(Stretched("Dim", menu), new Color(0.004f, 0.03f, 0.04f, dim));
        }

        private static string Money(int coins) => coins.ToString("#,0").Replace(',', '.');

        // ------------------------------------------------------------------------------------------------- Sảnh chính

        private void BuildLobby()
        {
            var rules = game.level.rules;
            var arc = Campaign.Current;
            // Góc trên trái: nút chính và Arc hiện tại (tr. 13).
            AddButton(menu, TopLeft, new Vector2(260, -82), new Vector2(420, 84), "BẮT ĐẦU CHƠI", "play", true, game.OpenBriefing);
            Shade(Label(menu, TopLeft, new Vector2(250, -186), new Vector2(400, 30), $"ARC {arc.number}", 22, cyan, TextAnchor.MiddleLeft, true));
            Shade(Label(menu, TopLeft, new Vector2(250, -224), new Vector2(400, 44), arc.name, 34, ink, TextAnchor.MiddleLeft, true));
            Shade(Label(menu, TopLeft, new Vector2(250, -264), new Vector2(400, 28),
                $"Level 1 · {rules.displayName}   {Stars(game.BestStars)}", 18, muted));
            AddButton(menu, TopLeft, new Vector2(180, -316), new Vector2(240, 54), "ĐỔI ARC", "chevron", false, () => OpenScreen(Overlay.Arc));

            // Góc trên phải: xu và hồ sơ (chưa có dịch vụ tài khoản nên là hồ sơ khách lưu trên máy).
            var coins = Panel(menu, Vector2.one, new Vector2(-650, -64), new Vector2(230, 60), new Color(0.02f, 0.08f, 0.1f, 0.75f), new Color(cyan.r, cyan.g, cyan.b, 0.5f), 3);
            Sprite(Rect("Icon", coins, new Vector2(0, 0.5f), new Vector2(36, 0), Vector2.one * 34), UiArt.Icon("coins"), gold);
            Label(coins, new Vector2(0, 0.5f), new Vector2(130, 0), new Vector2(150, 44), Money(game.Coins), 28, ink, TextAnchor.MiddleLeft, true);
            var profile = Panel(menu, Vector2.one, new Vector2(-300, -64), new Vector2(420, 60), new Color(0.02f, 0.08f, 0.1f, 0.75f), new Color(cyan.r, cyan.g, cyan.b, 0.5f), 3);
            Label(profile, Center, Vector2.zero, new Vector2(390, 44), "Điều tra viên · khách (chưa đăng nhập)", 20, ink, TextAnchor.MiddleCenter, true);

            AddTile(menu, new Vector2(-120, -230), "coins", "Cửa hàng", () => OpenScreen(Overlay.Shop));
            AddTile(menu, new Vector2(-120, -400), "layers", "Túi đồ", () => OpenScreen(Overlay.Bag));

            // Thanh điều hướng dưới (tr. 13).
            Image(Rect("Nav line", menu, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1100, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            (string text, string icon, System.Action action)[] nav =
            {
                ("Sảnh chính", "home", null),
                ("Diễn đàn", "signal", () => OpenService("DIỄN ĐÀN")),
                ("Hướng dẫn chơi", "file", () => OpenScreen(Overlay.Guide)),
                ("Hòm thư", "layers", () => OpenService("HÒM THƯ")),
                ("Cài đặt", "hex", () => OpenOverlay(Overlay.Audio))
            };
            for (int i = 0; i < nav.Length; i++)
            {
                var entry = nav[i];
                var button = AddButton(menu, new Vector2(0.5f, 0), new Vector2((i - 2) * 360, 74), new Vector2(330, 72), entry.text, entry.icon, false,
                    entry.action ?? (() => { }));
                if (entry.action == null)
                    Image(Rect("Current", (RectTransform)button.transform, new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(240, 4)), cyan);
            }
            if (game.SaveFailed) Label(menu, new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(900, 26), "Không lưu được hồ sơ.", 18, red, TextAnchor.MiddleCenter);
        }

        private void AddTile(RectTransform parent, Vector2 position, string icon, string text, System.Action action)
        {
            var rect = Rect(text, parent, Vector2.one, position, new Vector2(150, 150));
            var fill = Sprite(rect, UiArt.Panel, Color.white, 3);
            fill.raycastTarget = true;
            Sprite(Stretched("Edge", rect), UiArt.Frame, new Color(gold.r, gold.g, gold.b, 0.7f), 3);
            Sprite(Rect("Icon", rect, Center, new Vector2(0, 18), Vector2.one * 58), UiArt.Icon(icon), ink);
            Label(rect, Center, new Vector2(0, -46), new Vector2(150, 30), text, 20, ink, TextAnchor.MiddleCenter, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.colors = Colors(false);
            button.onClick.AddListener(() => action());
        }

        /// <summary>Chỉ <see cref="PerformanceProbe"/> dùng: mở một màn sảnh để chụp ảnh kiểm tra trong bản build.</summary>
        internal void OpenScreenForProbe(string name)
        {
            overlay = name switch
            {
                "arc" => Overlay.Arc, "shop" => Overlay.Shop, "bag" => Overlay.Bag, "audio" => Overlay.Audio, "graphics" => Overlay.Graphics,
                "account" => Overlay.Account, "guide" => Overlay.Guide, "quit" => Overlay.Quit, _ => Overlay.None
            };
            pending = GameSettings.Current;
            menuDirty = true;
        }

        private void OpenScreen(Overlay value)
        {
            overlay = value;
            menuDirty = true;
        }

        private void OpenService(string title)
        {
            returnTo = overlay;
            serviceTitle = title;
            OpenScreen(Overlay.Service);
        }

        /// <summary>Khung màn phụ (tr. 11, 24): thanh tiêu đề giữa, BACK bên phải.</summary>
        private RectTransform ScreenFrame(string title)
        {
            var root = Stretched(title, menu);
            Image(Rect("Bar", root, Top, new Vector2(0, -66), new Vector2(1920, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            Label(root, TopLeft, new Vector2(230, -40), new Vector2(400, 50), "PROJECT ECHO", 30, ink, TextAnchor.MiddleLeft, true);
            var tab = Panel(root, Top, new Vector2(0, -64), new Vector2(620, 92), new Color(0.03f, 0.15f, 0.18f, 0.95f), gold, 1.4f);
            Label(tab, Center, Vector2.zero, new Vector2(600, 70), title, 40, new Color(0.6f, 0.96f, 1), TextAnchor.MiddleCenter, true);
            AddButton(root, Vector2.one, new Vector2(-150, -50), new Vector2(200, 60), "BACK", "exit", false, () => CloseOverlay());
            return root;
        }

        // ------------------------------------------------------------------------------------------------- Arc

        private void BuildArc()
        {
            var root = ScreenFrame("ARC");
            arcIndex = Mathf.Clamp(arcIndex, 0, Campaign.Arcs.Length - 1);
            var arc = Campaign.Arcs[arcIndex];
            string locked = Campaign.Lock(arcIndex, game.StarsOf);
            int playable = Campaign.PlayableLevel(arc);
            var fill = new Color(0.02f, 0.08f, 0.1f, 0.88f);
            var edge = new Color(cyan.r, cyan.g, cyan.b, 0.35f);

            var list = Panel(root, Center, new Vector2(-770, -60), new Vector2(320, 860), fill, edge, 2);
            Label(list, Top, new Vector2(0, -44), new Vector2(280, 40), "DANH SÁCH ARC", 24, cyan, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < Campaign.Arcs.Length; i++)
            {
                int index = i;
                var item = Campaign.Arcs[i];
                var button = AddButton(list, Top, new Vector2(0, -130 - i * 150), new Vector2(270, 130), $"ARC {item.number}",
                    Campaign.Lock(i, game.StarsOf) != null ? "lock" : null, i == arcIndex, () =>
                    {
                        arcIndex = index;
                        menuDirty = true;
                    });
                Label((RectTransform)button.transform, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(250, 26), item.name, 17,
                    i == arcIndex ? new Color(0.16f, 0.07f, 0.01f) : muted, TextAnchor.MiddleCenter);
            }

            var body = Panel(root, Center, new Vector2(-150, -60), new Vector2(880, 860), fill, edge, 2);
            Label(body, TopLeft, new Vector2(440, -46), new Vector2(820, 44), Campaign.Title(arc), 30, ink, TextAnchor.MiddleLeft, true);
            Label(body, TopLeft, new Vector2(440, -82), new Vector2(820, 28), $"{arc.english}  ·  Thời lượng mỗi màn {arc.duration}", 18, cyan);
            var about = Label(body, TopLeft, new Vector2(440, -168), new Vector2(820, 130),
                $"Bối cảnh: {arc.setting}\nMục tiêu chính: {arc.goal}", 18, ink, TextAnchor.UpperLeft);
            about.horizontalOverflow = HorizontalWrapMode.Wrap;
            about.lineSpacing = 1.1f;

            // Điều kiện mở Arc (3/4 tổng sao Arc trước) và tiến độ sao của Arc này.
            int stars = Campaign.Stars(arc, game.StarsOf);
            string unlock = arcIndex == 0 ? "Arc đầu tiên, luôn mở." : locked ?? $"Đã mở (đạt {Campaign.StarsToAdvance(Campaign.Arcs[arcIndex - 1])} sao ở Arc {arc.number - 1}).";
            Label(body, TopLeft, new Vector2(440, -258), new Vector2(820, 26), unlock, 18, locked != null ? orange : cyan);
            Label(body, TopLeft, new Vector2(440, -288), new Vector2(820, 26),
                $"Sao của Arc: {stars}/{Campaign.MaxStars(arc)}  ·  cần {Campaign.StarsToAdvance(arc)} để mở Arc kế tiếp", 18, muted);

            for (int i = 0; i < arc.levels.Length; i++)
            {
                bool here = i == playable;
                var row = Panel(body, Top, new Vector2(0, -350 - i * 74), new Vector2(820, 64), new Color(0.01f, 0.05f, 0.06f, here ? 0.95f : 0.7f),
                    here ? cyan : new Color(0.5f, 0.6f, 0.65f, 0.3f), 3);
                Label(row, new Vector2(0, 0.5f), new Vector2(90, 0), new Vector2(150, 40), $"LEVEL {i + 1}", 22, here ? ink : muted, TextAnchor.MiddleLeft, true);
                Label(row, new Vector2(0, 0.5f), new Vector2(380, 0), new Vector2(420, 40), arc.levels[i], 19, here ? ink : muted);
                Label(row, new Vector2(1, 0.5f), new Vector2(-120, 0), new Vector2(220, 40),
                    here ? $"{Stars(game.StarsOf(arc.levelIds[i]))}  HIỆN TẠI" : "Chưa có trong bản dựng", here ? 18 : 15, here ? cyan : muted, TextAnchor.MiddleRight, here);
            }
            if (playable >= 0)
                Label(body, TopLeft, new Vector2(440, -350 - arc.levels.Length * 74 + 6), new Vector2(820, 26),
                    $"Level {playable + 1}: {Campaign.OfficeSummary}  ·  {MissionGuide.Clock(game.level.rules.timeLimit)}", 16, muted);
            if (locked == null && playable >= 0)
                AddButton(body, Vector2.right, new Vector2(-200, 60), new Vector2(330, 80), "VÀO LEVEL", "play", true, game.OpenBriefing);
            else
                Label(body, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(820, 50),
                    locked ?? "Arc này chưa có Level nào trong bản dựng.", 19, muted, TextAnchor.MiddleCenter);

            BuildLorePanel(root, arc, fill, edge);
        }

        private IEnumerable<DataPickup> LevelPickups()
        {
            foreach (var target in game.level.interactions)
                if (target is DataPickup pickup) yield return pickup;
        }

        private void BuildLorePanel(RectTransform root, Campaign.Arc arc, Color fill, Color edge)
        {
            var panel = Panel(root, Center, new Vector2(645, -60), new Vector2(560, 860), fill, edge, 2);
            Label(panel, TopLeft, new Vector2(270, -44), new Vector2(500, 40), "VẬT PHẨM CỐT TRUYỆN", 26, ink, TextAnchor.MiddleLeft, true);
            if (Campaign.PlayableLevel(arc) < 0)
            {
                Label(panel, Top, new Vector2(0, -140), new Vector2(500, 60), "Chưa có vật phẩm cốt truyện cho Arc này.", 20, muted, TextAnchor.MiddleCenter);
                return;
            }
            var counts = Campaign.Lore(LevelPickups(), game.HasLore);
            int found = 0, total = 0, row = 0;
            foreach (var pair in counts)
            {
                found += pair.Value.x;
                total += pair.Value.y;
                if (pair.Value.y == 0) continue;
                var type = pair.Key;
                var button = AddButton(panel, Top, new Vector2(0, -110 - row++ * 66), new Vector2(500, 56), "", null, type == loreCategory, () =>
                {
                    loreCategory = type;
                    menuDirty = true;
                });
                var color = type == loreCategory ? new Color(0.16f, 0.07f, 0.01f) : ink;
                Label((RectTransform)button.transform, new Vector2(0, 0.5f), new Vector2(170, 0), new Vector2(300, 40), DataPickup.CategoryName(type), 20, color);
                Label((RectTransform)button.transform, new Vector2(1, 0.5f), new Vector2(-60, 0), new Vector2(100, 40), $"{pair.Value.x}/{pair.Value.y}", 20, color, TextAnchor.MiddleRight, true);
            }
            float y = -110 - row * 66 - 10;
            Label(panel, TopLeft, new Vector2(270, y), new Vector2(500, 30), $"Đã thu thập: {found}/{total} vật phẩm của Arc {arc.number}", 19, cyan);
            Image(Rect("Line", panel, Top, new Vector2(0, y - 34), new Vector2(500, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            Label(panel, TopLeft, new Vector2(270, y - 70), new Vector2(500, 36), "CHI TIẾT VẬT PHẨM", 24, ink, TextAnchor.MiddleLeft, true);
            var detail = counts[loreCategory];
            var lines = new List<string> { $"{DataPickup.CategoryName(loreCategory)} · {DataPickup.CategoryTitle(loreCategory)}  (đã nhặt {detail.x}/{detail.y})" };
            foreach (var pickup in LevelPickups())
                if (pickup.category == loreCategory && game.HasLore(pickup.dataId)) lines.Add("• " + pickup.EvidenceTitle);
            if (detail.x == 0) lines.Add(detail.y == 0 ? "Màn này không có loại vật phẩm này." : "Chưa nhặt được vật phẩm nào loại này.");
            lines.Add(DataPickup.CategoryPurpose(loreCategory));
            var text = Label(panel, TopLeft, new Vector2(270, y - 230), new Vector2(500, 280), string.Join("\n", lines), 17, muted, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        // ------------------------------------------------------------------------------------------------- Cửa hàng

        private void BuildShop()
        {
            var root = ScreenFrame("CỬA HÀNG");
            var tuning = game.level.player.tuning;
            CoinChip(root);
            TabRow(root, new[] { "TRANG PHỤC", "NÂNG CẤP KỸ NĂNG" }, shopTab, i => shopTab = i);
            var panel = Panel(root, Center, new Vector2(120, -90), new Vector2(1300, 720), new Color(0.02f, 0.08f, 0.1f, 0.9f), new Color(cyan.r, cyan.g, cyan.b, 0.4f), 2);
            Investigator(root);
            if (shopTab == 0)
            {
                Costumes(panel);
                return;
            }
            shopSkill = (shopSkill + Available.Length) % Available.Length;
            var skill = Available[shopSkill];
            bool upgraded = game.IsUpgraded(skill);
            AddButton(panel, new Vector2(0, 0.5f), new Vector2(70, 120), new Vector2(80, 80), "<", null, false, () => StepSkill(-1));
            var next = AddButton(panel, new Vector2(1, 0.5f), new Vector2(-70, 120), new Vector2(80, 80), ">", null, false, () => StepSkill(1));
            Sprite(Rect("Icon", panel, Top, new Vector2(0, -90), Vector2.one * 90), UiArt.Icon(SkillIcon(skill)), upgraded ? gold : cyan);
            Label(panel, Top, new Vector2(0, -170), new Vector2(800, 50), SkillLabel(skill).ToUpperInvariant(), 36, ink, TextAnchor.MiddleCenter, true);
            Label(panel, Top, new Vector2(0, -218), new Vector2(800, 32), upgraded ? "CẤP 2 (TỐI ĐA)" : "CẤP 1  →  CẤP 2", 24, upgraded ? gold : cyan, TextAnchor.MiddleCenter, true);
            var stats = UpgradeStats(skill, tuning);
            for (int i = 0; i < stats.Length; i++)
            {
                var row = Panel(panel, Top, new Vector2(0, -290 - i * 78), new Vector2(900, 64), new Color(0.01f, 0.05f, 0.06f, 0.9f), new Color(cyan.r, cyan.g, cyan.b, 0.35f), 3);
                Label(row, new Vector2(0, 0.5f), new Vector2(230, 0), new Vector2(420, 44), stats[i].name, 22, ink);
                Label(row, new Vector2(1, 0.5f), new Vector2(-220, 0), new Vector2(400, 44), $"{stats[i].from}  →  {stats[i].to}", 24, upgraded ? gold : cyan, TextAnchor.MiddleRight, true);
            }
            string blocker = game.UpgradeBlocker(skill);
            var buy = AddButton(panel, new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(420, 84),
                upgraded ? "ĐÃ NÂNG CẤP" : $"NÂNG CẤP · {tuning.upgradePrice} xu", upgraded ? "check" : "coins", blocker == null, () =>
                {
                    if (game.BuyUpgrade(skill)) game.Notify($"Đã nâng cấp {SkillLabel(skill)}.");
                    menuDirty = true;
                });
            SetInteractable(buy, blocker == null);
            Label(panel, new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(1100, 30),
                blocker != null && !upgraded ? blocker : upgraded ? "Thông số cấp 2 đang được dùng trong màn chơi." : "Mua một lần, áp dụng ngay cho các lượt sau.",
                18, blocker != null && !upgraded ? orange : muted, TextAnchor.MiddleCenter);
            eventSystem.SetSelectedGameObject((blocker == null ? buy : next).gameObject);
            firstButton = null;
        }

        private void StepSkill(int step)
        {
            shopSkill = (shopSkill + step + Available.Length) % Available.Length;
            menuDirty = true;
        }

        /// <summary>Thông số thay đổi khi nâng cấp (GDD 4.1.7).</summary>
        private static (string name, string from, string to)[] UpgradeStats(Skill skill, PlayerTuning t) => skill switch
        {
            Skill.Dash => new[]
            {
                ("Khoảng cách lướt", $"{t.DashDistance(false):0.#} m", $"{t.DashDistance(true):0.#} m"),
                ("Hồi chiêu", $"{t.DashCooldown(false):0} s", $"{t.DashCooldown(true):0} s")
            },
            Skill.BurstSprint => new[]
            {
                ("Thời gian hiệu lực", $"{t.BurstDuration(false):0.#} s", $"{t.BurstDuration(true):0.#} s"),
                ("Hồi chiêu", $"{t.BurstCooldown(false):0} s", $"{t.BurstCooldown(true):0} s")
            },
            _ => new[]
            {
                ("Thời gian hiệu lực", $"{t.SensorDuration(false):0.#} s", $"{t.SensorDuration(true):0.#} s"),
                ("Hồi chiêu", $"{t.SensorCooldown(false):0} s", $"{t.SensorCooldown(true):0} s"),
                ("Phạm vi", $"{t.SensorRange(false):0} m", $"{t.SensorRange(true):0} m")
            }
        };

        private void CoinChip(RectTransform root)
        {
            var coins = Panel(root, Vector2.one, new Vector2(-420, -50), new Vector2(230, 56), new Color(0.02f, 0.08f, 0.1f, 0.85f), new Color(cyan.r, cyan.g, cyan.b, 0.5f), 3);
            Sprite(Rect("Icon", coins, new Vector2(0, 0.5f), new Vector2(34, 0), Vector2.one * 32), UiArt.Icon("coins"), gold);
            Label(coins, new Vector2(0, 0.5f), new Vector2(130, 0), new Vector2(150, 44), $"{Money(game.Coins)} xu", 24, ink, TextAnchor.MiddleLeft, true);
        }

        private void Investigator(RectTransform root)
        {
            var card = Panel(root, new Vector2(0, 0.5f), new Vector2(170, -90), new Vector2(260, 720), new Color(0.02f, 0.08f, 0.1f, 0.9f), new Color(cyan.r, cyan.g, cyan.b, 0.4f), 2);
            Label(card, Top, new Vector2(0, -50), new Vector2(240, 40), "TAY", 34, ink, TextAnchor.MiddleCenter, true);
            Label(card, Top, new Vector2(0, -90), new Vector2(240, 30), "Điều tra viên", 20, cyan, TextAnchor.MiddleCenter);
            Sprite(Rect("Icon", card, Center, new Vector2(0, 20), Vector2.one * 120), UiArt.Icon("hex"), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            var note = Label(card, new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(230, 150), "Bộ mặc định.\nChưa có xem trước 3D trong menu.", 16, muted, TextAnchor.MiddleCenter);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private void Costumes(RectTransform panel)
        {
            var owned = Panel(panel, Top, new Vector2(-300, -200), new Vector2(420, 260), new Color(0.01f, 0.05f, 0.06f, 0.92f), cyan, 3);
            Label(owned, Top, new Vector2(0, -50), new Vector2(380, 40), "Điều tra viên", 28, ink, TextAnchor.MiddleCenter, true);
            Label(owned, Top, new Vector2(0, -96), new Vector2(380, 30), "Bộ mặc định của TAY", 18, muted, TextAnchor.MiddleCenter);
            var badge = Panel(owned, new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(240, 50), new Color(0.01f, 0.03f, 0.04f, 1), cyan, 4);
            Label(badge, Center, Vector2.zero, new Vector2(230, 44), "ĐÃ SỞ HỮU · ĐANG MẶC", 18, cyan, TextAnchor.MiddleCenter, true);
            var note = Label(panel, Top, new Vector2(240, -200), new Vector2(560, 240),
                "Mua lẻ và mua theo bộ chưa mở: dự án chưa có model hay texture trang phục nào khác ngoài bộ mặc định, " +
                "nên cửa hàng không bán món nào để tránh nhận xu mà không đổi được ngoại hình.", 19, muted, TextAnchor.UpperLeft);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        /// <summary>Hàng tab dưới thanh tiêu đề; tab đang chọn tô vàng.</summary>
        private void TabRow(RectTransform root, string[] names, int selected, System.Action<int> pick)
        {
            float width = 330, start = 120 - (names.Length - 1) * (width + 20) * 0.5f;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                AddButton(root, Top, new Vector2(start + i * (width + 20), -160), new Vector2(width, 64), names[i], null, i == selected, () =>
                {
                    pick(index);
                    menuDirty = true;
                });
            }
        }

        // ------------------------------------------------------------------------------------------------- Túi đồ

        private void BuildBag()
        {
            var root = ScreenFrame("TÚI ĐỒ");
            var tuning = game.level.player.tuning;
            TabRow(root, new[] { "TRANG PHỤC", "KỸ NĂNG", "VẬT PHẨM" }, bagTab, i => bagTab = i);
            var panel = Panel(root, Center, new Vector2(120, -90), new Vector2(1300, 720), new Color(0.02f, 0.08f, 0.1f, 0.9f), new Color(cyan.r, cyan.g, cyan.b, 0.4f), 2);
            Investigator(root);
            switch (bagTab)
            {
                case 0:
                    Costumes(panel);
                    break;
                case 1:
                    Label(panel, TopLeft, new Vector2(330, -44), new Vector2(600, 36), "KỸ NĂNG", 26, ink, TextAnchor.MiddleLeft, true);
                    for (int i = 0; i < Available.Length; i++)
                    {
                        var skill = Available[i];
                        bool unlocked = game.IsUnlocked(skill), upgraded = game.IsUpgraded(skill);
                        var row = Panel(panel, Top, new Vector2(0, -150 - i * 196), new Vector2(1220, 180), new Color(0.01f, 0.05f, 0.06f, 0.92f),
                            unlocked ? new Color(cyan.r, cyan.g, cyan.b, 0.6f) : new Color(0.5f, 0.6f, 0.65f, 0.3f), 3);
                        Sprite(Rect("Icon", row, new Vector2(0, 0.5f), new Vector2(80, 0), Vector2.one * 80), UiArt.Icon(unlocked ? SkillIcon(skill) : "lock"), unlocked ? cyan : muted);
                        Label(row, TopLeft, new Vector2(370, -34), new Vector2(420, 40), SkillLabel(skill).ToUpperInvariant(), 26, unlocked ? ink : muted, TextAnchor.MiddleLeft, true);
                        Label(row, Vector2.one, new Vector2(-170, -34), new Vector2(300, 34),
                            !unlocked ? $"KHÓA · mở {UnlockCondition(skill)}" : upgraded ? "CẤP 2 (TỐI ĐA)" : "CẤP 1", 18, upgraded ? gold : unlocked ? cyan : muted, TextAnchor.MiddleRight, true);
                        Label(row, TopLeft, new Vector2(620, -76), new Vector2(920, 30), SkillDescription(skill, tuning, upgraded), 18, ink);
                        var stats = UpgradeStats(skill, tuning);
                        var path = new System.Text.StringBuilder("Hướng nâng cấp: ");
                        for (int s = 0; s < stats.Length; s++) path.Append(s > 0 ? "  ·  " : "").Append($"{stats[s].name} {stats[s].from} → {stats[s].to}");
                        var upgrade = Label(row, TopLeft, new Vector2(620, -126), new Vector2(920, 56), path.ToString(), 16, upgraded ? gold : muted, TextAnchor.UpperLeft);
                        upgrade.horizontalOverflow = HorizontalWrapMode.Wrap;
                    }
                    break;
                default:
                    Label(panel, TopLeft, new Vector2(330, -44), new Vector2(600, 36), "VẬT PHẨM HỖ TRỢ", 26, ink, TextAnchor.MiddleLeft, true);
                    Label(panel, TopLeft, new Vector2(860, -46), new Vector2(560, 30), "Nhặt trong màn, mất khi kết thúc lượt (GDD 4.2).", 17, muted);
                    SupportItem[] items = { SupportItem.Emp, SupportItem.Stun, SupportItem.Decoy, SupportItem.Smoke, SupportItem.Armor };
                    for (int i = 0; i < items.Length; i++)
                    {
                        var row = Panel(panel, Top, new Vector2(0, -130 - i * 112), new Vector2(1220, 100), new Color(0.01f, 0.05f, 0.06f, 0.92f), new Color(cyan.r, cyan.g, cyan.b, 0.45f), 3);
                        Sprite(Rect("Icon", row, new Vector2(0, 0.5f), new Vector2(60, 0), Vector2.one * 60), UiArt.Icon(ItemIcon(items[i])), cyan);
                        Label(row, new Vector2(0, 0.5f), new Vector2(260, 0), new Vector2(260, 40), PlayerEquipment.ItemName(items[i]), 22, ink, TextAnchor.MiddleLeft, true);
                        var info = Label(row, new Vector2(0, 0.5f), new Vector2(800, 0), new Vector2(780, 80), ItemEffect(items[i], tuning), 17, muted);
                        info.horizontalOverflow = HorizontalWrapMode.Wrap;
                    }
                    Label(panel, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1200, 28),
                        $"Đèn Scanner (phím T) luôn mang theo. Vật phẩm cốt truyện đã nhặt: {game.LoreCount} — xem ở màn Arc.", 17, cyan, TextAnchor.MiddleCenter);
                    break;
            }
        }

        /// <summary>Tác dụng vật phẩm lấy từ PlayerTuning để khớp thông số thật.</summary>
        private static string ItemEffect(SupportItem item, PlayerTuning t) => item switch
        {
            SupportItem.Emp => $"Đặt bẫy; Hunter dẫm phải bị làm chậm trong {t.empSeconds:0.#} s (bán kính {t.empRadius:0.#} m).",
            SupportItem.Stun => $"Ném; Hunter trong {t.stunRadius:0.#} m bị choáng {t.stunSeconds:0.#} s, sau đó nổi giận nhanh hơn trong {t.enrageSeconds:0.#} s.",
            SupportItem.Decoy => $"Ném mồi nhử; Hunter bị kéo tới và mất {t.decoySeconds:0.#} s để phá.",
            SupportItem.Smoke => $"Khói bán kính {t.smokeRadius:0.#} m trong {t.smokeSeconds:0.#} s; Hunter trong khói mất dấu {t.smokeConfuseSeconds:0.#} s.",
            _ => "Tự kích hoạt khi bị bắt: không mất dữ liệu và không tính một lần bị bắt."
        };

        // ------------------------------------------------------------------------------------------------- Hướng dẫn, dịch vụ, thoát

        private void BuildGuide()
        {
            var rules = game.level.rules;
            var card = Card(new Vector2(1440, 860), "HƯỚNG DẪN CHƠI", cyan, 520, 30);
            var steps = Panel(card, Top, new Vector2(0, -230), new Vector2(1290, 250), new Color(0.025f, 0.08f, 0.1f, 0.9f), new Color(cyan.r, cyan.g, cyan.b, 0.4f), 1.6f);
            var text = Label(steps, Center, Vector2.zero, new Vector2(1220, 220), MissionGuide.Briefing(rules), 20, ink, TextAnchor.MiddleLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.lineSpacing = 1.25f;
            var keys = Label(card, Top, new Vector2(0, -420), new Vector2(1290, 60), MissionGuide.Controls, 18, cyan, TextAnchor.MiddleCenter);
            keys.horizontalOverflow = HorizontalWrapMode.Wrap;
            var stars = Label(card, Top, new Vector2(0, -560), new Vector2(1290, 150),
                $"Đánh giá: 1 sao khi hoàn thành; 2 sao nếu còn ≥{LevelResult.TwoStarTime * 100:0}% thời gian và bị bắt tối đa {LevelResult.TwoStarCaptures} lần; " +
                $"3 sao nếu còn ≥{LevelResult.ThreeStarTime * 100:0}% thời gian và không bị bắt.\n" +
                $"Xu: +{LevelResult.BaseCoins} khi hoàn thành, cộng thêm theo thời gian còn lại. Dùng xu để nâng cấp kỹ năng ở Cửa hàng.\n" +
                "Hunter tăng cấp theo số dữ liệu bạn giữ (PATROL → SEARCH → HUNT → LOCKDOWN).", 18, muted, TextAnchor.UpperLeft);
            stars.horizontalOverflow = HorizontalWrapMode.Wrap;
            AddButton(card, Top, new Vector2(0, -770), ButtonSize, "ĐÃ HIỂU", "check", true, () => CloseOverlay());
        }

        /// <summary>Tính năng cần máy chủ: ghi rõ là chưa cấu hình, không giả lập.</summary>
        private void BuildService()
        {
            var card = Card(new Vector2(1000, 480), serviceTitle ?? "DỊCH VỤ", orange, 420, 30);
            Sprite(Rect("Warning", card, Top, new Vector2(0, -140), Vector2.one * 80), UiArt.Icon("warning"), orange);
            var text = Label(card, Top, new Vector2(0, -260), new Vector2(880, 120),
                "Chức năng này cần máy chủ trực tuyến (tài khoản, đồng bộ dữ liệu, bài viết hoặc thư) nhưng dự án chưa cấu hình dịch vụ nào. " +
                "Bản dựng hiện tại chơi ngoại tuyến, hồ sơ lưu trên máy.", 20, ink, TextAnchor.MiddleCenter);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            AddButton(card, Top, new Vector2(0, -400), ButtonSize, "ĐÓNG", "close", true, () => CloseOverlay());
        }

        private void BuildQuit()
        {
            var card = Card(new Vector2(1000, 440), "THOÁT GAME", red, 420, 30);
            var text = Label(card, Top, new Vector2(0, -180), new Vector2(880, 100), "Bạn có muốn thoát game và trở về màn hình máy tính không?", 24, ink, TextAnchor.MiddleCenter);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            AddButton(card, Top, new Vector2(-220, -340), ButtonSize, "Ở LẠI", "retry", true, () => CloseOverlay());
            AddButton(card, Top, new Vector2(220, -340), ButtonSize, "THOÁT GAME", "exit", false, game.Quit);
        }

        // ------------------------------------------------------------------------------------------------- Cài đặt

        private static string TabName(Overlay tab) => tab switch
        {
            Overlay.Audio => "ÂM THANH", Overlay.Display => "HIỂN THỊ", Overlay.Graphics => "ĐỒ HỌA", Overlay.Controls => "ĐIỀU KHIỂN", _ => "TÀI KHOẢN"
        };

        /// <summary>Cột tab bên trái bảng Cài đặt ở sảnh (tr. 18): đổi tab giữ thay đổi chưa áp dụng.</summary>
        private void SettingsTabColumn()
        {
            var column = Panel(menu, Center, new Vector2(-735, 0), new Vector2(300, 756), new Color(0.02f, 0.085f, 0.1f, 0.95f), new Color(cyan.r, cyan.g, cyan.b, 0.6f), 4);
            Label(column, Top, new Vector2(0, -50), new Vector2(260, 40), "CÀI ĐẶT", 28, ink, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < SettingsTabs.Length; i++)
            {
                var tab = SettingsTabs[i];
                var button = AddButton(column, Top, new Vector2(0, -130 - i * 92), new Vector2(250, 76), TabName(tab), null, tab == overlay, () =>
                {
                    overlay = tab;
                    menuDirty = true;
                });
                if (tab == overlay) firstButton = button;
            }
            AddButton(column, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(250, 76), "THOÁT", "exit", false, () =>
            {
                returnTo = overlay;
                OpenScreen(Overlay.Quit);
            });
        }

        private void SliderRow(RectTransform panel, float y, string name, float value, System.Action<float> changed, string note = null)
        {
            Label(panel, TopLeft, new Vector2(245, y), new Vector2(400, 40), name, 24, ink);
            if (note != null) Label(panel, TopLeft, new Vector2(245, y - 30), new Vector2(400, 24), note, 15, orange);
            var text = Label(panel, TopLeft, new Vector2(1090, y), new Vector2(90, 36), Percent(value), 22, ink);
            AddSlider(panel, new Vector2(717, y), 614, 0, 1, value, v =>
            {
                changed(v);
                text.text = Percent(v);
            });
            Separator(panel, y - 52, 45, 1140);
        }

        private void BuildAudio()
        {
            var panel = SettingsPanel("signal", "Âm Thanh");
            SliderRow(panel, -170, "Âm thanh tổng", pending.master, v => pending.master = v);
            SliderRow(panel, -270, "Nhạc nền", pending.music, v => pending.music = v, "Chưa có nhạc nền trong dự án");
            SliderRow(panel, -370, "Hiệu ứng", pending.effects, v => pending.effects = v);
            SliderRow(panel, -470, "Lời thoại", pending.voice, v => pending.voice = v, "Chưa có lời thoại trong dự án");
            Label(panel, TopLeft, new Vector2(245, -570), new Vector2(400, 40), "Tắt tiếng", 24, ink);
            AddCycler(panel, new Vector2(875, -570), () => pending.mute ? "BẬT" : "TẮT", () => pending.mute = !pending.mute);
            SettingsFooter(panel, () =>
            {
                var d = GameSettings.Defaults;
                pending.master = d.master;
                pending.music = d.music;
                pending.effects = d.effects;
                pending.voice = d.voice;
                pending.mute = d.mute;
            });
        }

        private void BuildGraphics()
        {
            var panel = SettingsPanel("monitor", "Đồ Họa");
            float[] rows = { -165, -265, -365, -465, -565 };
            string[] names = { "Chất lượng tổng thể", "Chất lượng bề mặt", "Chất lượng bóng đổ", "Khử răng cưa", "Làm mờ chuyển động" };
            for (int i = 0; i < rows.Length; i++)
            {
                Label(panel, TopLeft, new Vector2(245, rows[i]), new Vector2(400, 40), names[i], 24, ink);
                Separator(panel, rows[i] - 52, 45, 1140);
            }
            AddCycler(panel, new Vector2(875, rows[0]), () => GameSettings.QualityName(pending.quality), () =>
                pending.quality = (pending.quality + 1) % Mathf.Max(1, QualitySettings.names.Length));
            AddCycler(panel, new Vector2(875, rows[1]), () => GameSettings.Levels[pending.textures], () => pending.textures = (pending.textures + 1) % 2);
            AddCycler(panel, new Vector2(875, rows[2]), () => GameSettings.Levels[pending.shadows], () => pending.shadows = (pending.shadows + 1) % 3);
            AddCycler(panel, new Vector2(875, rows[3]), () => GameSettings.AntialiasingNames[pending.antialiasing], () => pending.antialiasing = (pending.antialiasing + 1) % 3);
            AddCycler(panel, new Vector2(875, rows[4]), () => pending.motionBlur ? "BẬT" : "TẮT", () => pending.motionBlur = !pending.motionBlur);
#if UNITY_EDITOR
            Label(panel, TopLeft, new Vector2(592, -615), new Vector2(1100, 24), "Trong Editor, Chất lượng tổng thể và bề mặt chỉ được lưu; áp dụng khi chạy bản build.", 15, muted, TextAnchor.MiddleCenter);
#endif
            SettingsFooter(panel, () =>
            {
                var d = GameSettings.Defaults;
                pending.quality = d.quality;
                pending.textures = d.textures;
                pending.shadows = d.shadows;
                pending.antialiasing = d.antialiasing;
                pending.motionBlur = d.motionBlur;
            });
        }

        private void BuildAccount()
        {
            var panel = SettingsPanel("hex", "Tài Khoản");
            Label(panel, TopLeft, new Vector2(345, -170), new Vector2(600, 40), "Điều tra viên (khách)", 28, ink, TextAnchor.MiddleLeft, true);
            Label(panel, TopLeft, new Vector2(345, -210), new Vector2(600, 30), "Hồ sơ lưu cục bộ trên máy này", 18, muted);
            Separator(panel, -250, 45, 1140);
            Label(panel, TopLeft, new Vector2(345, -300), new Vector2(600, 36), "Hồ sơ người chơi", 24, ink);
            Label(panel, TopLeft, new Vector2(845, -300), new Vector2(600, 36),
                $"{Money(game.Coins)} xu  ·  {game.CompletedLevels} màn đã qua  ·  {game.LoreCount} vật phẩm cốt truyện", 19, cyan);
            Separator(panel, -350, 45, 1140);
            var password = AddButton(panel, TopLeft, new Vector2(302, -420), new Vector2(520, 72), "ĐỔI MẬT KHẨU", "lock", false, () => { });
            var logout = AddButton(panel, TopLeft, new Vector2(855, -420), new Vector2(520, 72), "ĐĂNG XUẤT", "exit", false, () => { });
            SetInteractable(password, false);
            SetInteractable(logout, false);
            var note = Label(panel, TopLeft, new Vector2(592, -540), new Vector2(1060, 90),
                "Đăng nhập, đăng ký, đổi mật khẩu và đăng xuất cần máy chủ tài khoản. Dự án chưa cấu hình dịch vụ này nên các nút bị khóa; " +
                "tiến trình (xu, sao, nâng cấp, vật phẩm cốt truyện) vẫn được lưu trên máy.", 18, orange, TextAnchor.MiddleCenter);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private void SettingsFooter(RectTransform panel, System.Action reset)
        {
            AddButton(panel, TopLeft, new Vector2(302, -689), new Vector2(520, 82), "KHÔI PHỤC MẶC ĐỊNH", "retry", false, () =>
            {
                reset();
                menuDirty = true;
            });
            AddButton(panel, TopLeft, new Vector2(855, -689), new Vector2(520, 82), "ÁP DỤNG", "check", false, ApplyPending);
        }
    }
}
