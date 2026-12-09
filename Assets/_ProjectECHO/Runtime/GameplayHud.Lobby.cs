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
        /// <summary>Mốc Level đang xem trên lộ trình Arc; -1 = tự chọn Level chơi được.</summary>
        private int arcLevel = -1;
        private int bagItem;
        private string shopNotice;
        private bool shopNoticeError;
        private MissionDataType loreCategory;
        private int shopTab = 1;
        // Mở Cửa hàng ở kỹ năng đã có sẵn (Bứt Tốc) như mockup Cửa hàng (UI tr. 24).
        private int shopSkill = System.Array.IndexOf(MenuPresenter.Skills, Skill.BurstSprint);
        private int bagTab = 1;

        private static Texture2D Art(ref Texture2D cache, string path) => cache != null ? cache : cache = Resources.Load<Texture2D>(path);

        /// <summary>Ảnh sảnh (tr. 13) phủ kín màn hình, giữ tỉ lệ; tối dần khi mở màn phụ. Không có ảnh thì dùng nền lưới.</summary>
        private void LobbyBackdrop(float dim, bool settings = false, bool empty = false)
        {
            // Màn phụ có bảng lớn ở giữa (Arc, Cửa hàng, Túi đồ) dùng ảnh sảnh trống (mockup Full tr. 11) để TAY ở nền không bị bảng che
            // nửa người; TAY hiện riêng ở khung nhân vật bên trái như mockup Cửa hàng/Túi đồ.
            var texture = settings ? Art(ref settingsArt, "UI/SettingsBackground")
                : empty && ArtTexture("lobby_empty") != null ? ArtTexture("lobby_empty") : Art(ref lobbyArt, "UI/LobbyBackground");
            if (texture == null)
            {
                Backdrop();
                return;
            }
            Image(Stretched("Base", menuRoot), Color.black);
            var art = Stretched("Lobby art", menuRoot);
            var image = art.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = (float)texture.width / texture.height;
            if (dim > 0) Image(Stretched("Dim", menuRoot), new Color(0.004f, 0.03f, 0.04f, dim));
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
                $"{rules.displayName}   {Stars(game.BestStars)}", 18, muted));
            AddButton(menu, TopLeft, new Vector2(180, -316), new Vector2(240, 54), "ĐỔI ARC", "chevron", false, () => OpenScreen(Overlay.Arc));

            // Góc trên phải: xu và hồ sơ (chưa có dịch vụ tài khoản nên là hồ sơ khách lưu trên máy).
            var coins = Panel(menu, Vector2.one, new Vector2(-650, -64), new Vector2(230, 60), new Color(0.02f, 0.08f, 0.1f, 0.75f), new Color(cyan.r, cyan.g, cyan.b, 0.5f), 3);
            if (ArtImage(coins, "coin", new Vector2(0, 0.5f), new Vector2(36, 0), Vector2.one * 38, Color.white) == null)
                Sprite(Rect("Icon", coins, new Vector2(0, 0.5f), new Vector2(36, 0), Vector2.one * 34), UiArt.Icon("coins"), gold);
            Label(coins, new Vector2(0, 0.5f), new Vector2(130, 0), new Vector2(150, 44), Money(game.Coins), 28, ink, TextAnchor.MiddleLeft, true);
            var profile = Panel(menu, Vector2.one, new Vector2(-300, -64), new Vector2(420, 60), new Color(0.02f, 0.08f, 0.1f, 0.75f), new Color(cyan.r, cyan.g, cyan.b, 0.5f), 3);
            Label(profile, Center, Vector2.zero, new Vector2(390, 44), "Điều tra viên · khách (chưa đăng nhập)", 20, ink, TextAnchor.MiddleCenter, true);

            AddTile(menu, new Vector2(-120, -230), "coins", "Cửa hàng", () => OpenScreen(Overlay.Shop));
            AddTile(menu, new Vector2(-120, -400), "layers", "Túi đồ", () => OpenScreen(Overlay.Bag));

            LobbyNav(false);
            if (game.SaveFailed) Label(menu, new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(900, 26), "Không lưu được hồ sơ.", 18, red, TextAnchor.MiddleCenter);
        }

        /// <summary>Thanh điều hướng dưới (tr. 13), dùng ở sảnh và ở Cài đặt (tr. 18–23); mục đang mở có vạch sáng, bấm lại không làm gì.</summary>
        private void LobbyNav(bool settings)
        {
            Image(Rect("Nav line", menu, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1100, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            (string text, string icon, System.Action action, bool current)[] nav =
            {
                ("Sảnh chính", "home", () => CloseOverlay(), !settings),
                ("Diễn đàn", "signal", () => OpenService("DIỄN ĐÀN"), false),
                ("Hướng dẫn chơi", "file", () => OpenScreen(Overlay.Guide), false),
                ("Hòm thư", "layers", () => OpenService("HÒM THƯ"), false),
                ("Cài đặt", "hex", () => OpenOverlay(Overlay.Audio), settings)
            };
            for (int i = 0; i < nav.Length; i++)
            {
                var entry = nav[i];
                var button = AddButton(menu, new Vector2(0.5f, 0), new Vector2((i - 2) * 360, 74), new Vector2(330, 72), entry.text, entry.icon, false,
                    entry.current ? () => { } : entry.action);
                if (entry.current)
                    Image(Rect("Current", (RectTransform)button.transform, new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(240, 4)), cyan);
            }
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
            shopNotice = null;
            menuDirty = true;
        }

        private void OpenService(string title)
        {
            returnTo = overlay;
            serviceTitle = title;
            OpenScreen(Overlay.Service);
        }

        /// <summary>Khung màn phụ (tr. 11, 24): thanh tiêu đề giữa, BACK bên phải (mặc định đóng màn phụ).</summary>
        private RectTransform ScreenFrame(string title, System.Action back = null, bool withBack = true)
        {
            var root = Stretched(title, menu);
            Image(Rect("Bar", root, Top, new Vector2(0, -66), new Vector2(1920, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            Title(Label(root, TopLeft, new Vector2(230, -40), new Vector2(400, 50), "PROJECT ECHO", 30, ink, TextAnchor.MiddleLeft, true));
            var tab = Panel(root, Top, new Vector2(0, -64), new Vector2(620, 92), new Color(0.03f, 0.15f, 0.18f, 0.95f), gold, 1.4f);
            Title(Label(tab, Center, Vector2.zero, new Vector2(600, 70), title, 40, new Color(0.6f, 0.96f, 1), TextAnchor.MiddleCenter, true));
            if (!withBack) return root;
            var backButton = AddButton(root, Vector2.one, new Vector2(-150, -50), new Vector2(200, 60), "BACK", "exit", false, back ?? (() => CloseOverlay()));
            // BACK không phải nút mặc định: Enter ở màn phụ phải đi tiếp, không quay lại (nút đầu tiên dựng sau đó được chọn).
            if (firstButton == backButton) firstButton = null;
            return root;
        }

        // ------------------------------------------------------------------------------------------------- Arc

        /// <summary>
        /// Màn Arc (UI tr. 11, Full tr. 20): danh sách Arc bên trái; giữa là lộ trình các mốc Level nối nhau (sao tốt nhất dưới mỗi
        /// mốc) và khung chi tiết Level đang chọn có nút VÀO LEVEL; phải là vật phẩm cốt truyện.
        /// </summary>
        private void BuildArc()
        {
            var root = ScreenFrame("ARC");
            arcIndex = Mathf.Clamp(arcIndex, 0, Campaign.Arcs.Length - 1);
            var arc = Campaign.Arcs[arcIndex];
            string locked = Campaign.Lock(arcIndex, game.StarsOf);
            int playable = Campaign.PlayableLevel(arc);
            var nodes = MenuPresenter.ArcLevels(arc, game.StarsOf);
            if (arcLevel < 0 || arcLevel >= nodes.Count) arcLevel = Mathf.Max(0, playable);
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
                        arcLevel = -1;
                        menuDirty = true;
                    });
                var buttonRect = (RectTransform)button.transform;
                bool arcLocked = Campaign.Lock(i, game.StarsOf) != null;
                // Ảnh thu nhỏ của Arc theo mockup (Full tr. 20); nhãn ARC n ở góc trên trái như mockup, tên Arc ở đáy.
                var thumb = ArtImage(buttonRect, ArcArt(i), Center, Vector2.zero, new Vector2(256, 116),
                    arcLocked ? new Color(0.38f, 0.42f, 0.45f, 1) : Color.white, true);
                if (thumb != null)
                {
                    thumb.transform.parent.SetAsFirstSibling();
                    var caption = buttonRect.Find("Label")?.GetComponent<Text>();
                    if (caption != null)
                    {
                        var tag = (RectTransform)caption.transform;
                        tag.anchorMin = tag.anchorMax = TopLeft;
                        tag.sizeDelta = new Vector2(120, 30);
                        tag.anchoredPosition = new Vector2(78, -24);
                        caption.fontSize = 18;
                        caption.color = ink;
                        Shade(caption);
                    }
                }
                Shade(Label(buttonRect, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(250, 26), item.name, 17,
                    thumb != null ? ink : i == arcIndex ? new Color(0.16f, 0.07f, 0.01f) : muted, TextAnchor.MiddleCenter));
            }

            var body = Panel(root, Center, new Vector2(-150, -60), new Vector2(880, 860), fill, edge, 2);
            Label(body, TopLeft, new Vector2(440, -40), new Vector2(820, 40), Campaign.Title(arc), 28, ink, TextAnchor.MiddleLeft, true);
            Label(body, TopLeft, new Vector2(440, -74), new Vector2(820, 26), $"{arc.english}  ·  Thời lượng mỗi màn {arc.duration}", 17, cyan);
            ArcRoute(body, nodes, playable);

            // Điều kiện mở Arc (3/4 tổng sao Arc trước) và tiến độ sao của Arc này.
            int stars = Campaign.Stars(arc, game.StarsOf);
            string unlock = arcIndex == 0 ? "Arc đầu tiên, luôn mở." : locked ?? $"Đã mở (đạt {Campaign.StarsToAdvance(Campaign.Arcs[arcIndex - 1])} sao ở Arc {arc.number - 1}).";
            Label(body, TopLeft, new Vector2(440, -478), new Vector2(820, 26), unlock, 17, locked != null ? orange : cyan);
            Label(body, TopLeft, new Vector2(440, -506), new Vector2(820, 26),
                $"Sao của Arc: {stars}/{Campaign.MaxStars(arc)}  ·  cần {Campaign.StarsToAdvance(arc)} để mở Arc kế tiếp", 17, muted);

            // Khung chi tiết Level đang chọn.
            var node = nodes[arcLevel];
            var detail = Panel(body, new Vector2(0.5f, 0), new Vector2(0, 160), new Vector2(820, 280), new Color(0.01f, 0.05f, 0.06f, 0.95f), cyan, 3);
            Label(detail, TopLeft, new Vector2(300, -36), new Vector2(560, 40), $"LEVEL {node.index + 1} · {node.name.ToUpperInvariant()}", 24, ink, TextAnchor.MiddleLeft, true);
            if (node.Playable)
            {
                var badge = Panel(detail, Vector2.one, new Vector2(-100, -36), new Vector2(160, 44), new Color(0.01f, 0.03f, 0.04f, 1), cyan, 4);
                Label(badge, Center, Vector2.zero, new Vector2(150, 40), "HIỆN TẠI", 18, cyan, TextAnchor.MiddleCenter, true);
            }
            string about = node.Playable
                ? $"Mô tả ngắn: {Campaign.OfficeSummary}\nThời gian {MissionGuide.Clock(game.level.rules.timeLimit)}  ·  Sao tốt nhất {Stars(node.stars)}"
                : "Level theo GDD 6.1.1, chưa có trong bản dựng.";
            var text = Label(detail, TopLeft, new Vector2(410, -100), new Vector2(780, 64), about, 17, muted, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            Image(Rect("Line", detail, Top, new Vector2(0, -140), new Vector2(780, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            if (locked == null && node.Playable)
                firstButton = AddButton(detail, new Vector2(0.5f, 0), new Vector2(150, 64), new Vector2(330, 80), "VÀO LEVEL", "play", true, game.OpenBriefing);
            else
                Label(detail, new Vector2(0.5f, 0), new Vector2(0, 64), new Vector2(780, 50),
                    locked ?? (playable < 0 ? "Arc này chưa có Level nào trong bản dựng." : "Chọn Level đang có trên lộ trình để vào chơi."), 18, muted, TextAnchor.MiddleCenter);

            BuildLorePanel(root, arc, fill, edge);
        }

        /// <summary>Lộ trình Level: các mốc tròn nối bằng đường, đi lên dần như mockup; mốc chọn được để xem chi tiết.</summary>
        private void ArcRoute(RectTransform body, List<MenuPresenter.LevelNode> nodes, int playable)
        {
            var map = Panel(body, Top, new Vector2(0, -270), new Vector2(820, 330), new Color(0.01f, 0.06f, 0.08f, 0.9f), new Color(cyan.r, cyan.g, cyan.b, 0.25f), 3);
            int count = nodes.Count;
            var points = new Vector2[count];
            for (int i = 0; i < count; i++)
                points[i] = new Vector2(count > 1 ? -320 + 640f * i / (count - 1) : 0, -40 + (count > 1 ? 100f * i / (count - 1) : 0));
            for (int i = 1; i < count; i++)
            {
                Vector2 from = points[i - 1], to = points[i], mid = (from + to) * 0.5f;
                var line = Rect("Route", map, Center, mid, new Vector2((to - from).magnitude, 4));
                line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
                Image(line, new Color(cyan.r, cyan.g, cyan.b, nodes[i].Playable || nodes[i - 1].Playable ? 0.9f : 0.45f));
            }
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var info = nodes[i];
                bool chosen = i == arcLevel, here = i == playable;
                var dot = Rect($"Level {i + 1}", map, Center, points[i], Vector2.one * 74);
                if (here) Sprite(Rect("Glow", dot, Center, Vector2.zero, Vector2.one * 120), UiArt.Glow, new Color(cyan.r, cyan.g, cyan.b, 0.5f));
                var disc = Sprite(dot, UiArt.Disc, here ? new Color(0.03f, 0.25f, 0.3f, 1) : new Color(0.02f, 0.08f, 0.1f, 1));
                disc.raycastTarget = true;
                Sprite(Stretched("Ring", dot), UiArt.Ring, chosen ? gold : here ? cyan : new Color(0.5f, 0.6f, 0.65f, 0.6f));
                Label(dot, Center, Vector2.zero, Vector2.one * 70, (i + 1).ToString(), 28, here ? ink : muted, TextAnchor.MiddleCenter, true);
                var button = dot.gameObject.AddComponent<Button>();
                button.targetGraphic = disc;
                button.colors = Colors(false);
                button.onClick.AddListener(() =>
                {
                    arcLevel = index;
                    menuDirty = true;
                });
                var tag = Panel(map, Center, points[i] + new Vector2(0, 70), new Vector2(156, 40), new Color(0.02f, 0.08f, 0.1f, 0.95f),
                    here ? cyan : new Color(0.5f, 0.6f, 0.65f, 0.4f), 4);
                // Inter cao dòng hơn font dựng sẵn: ô đủ cho hai dòng chữ 12–13 px.
                var name = Label(tag, Center, Vector2.zero, new Vector2(148, 38), info.name, 13, here ? ink : muted, TextAnchor.MiddleCenter);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.lineSpacing = 0.9f;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 9;
                name.resizeTextMaxSize = 13;
                Label(map, Center, points[i] + new Vector2(0, -56), new Vector2(150, 24), $"LEVEL {i + 1}", 14, here ? cyan : muted, TextAnchor.MiddleCenter, true);
                Label(map, Center, points[i] + new Vector2(0, -78), new Vector2(150, 24), info.Playable ? Stars(info.stars) : "—", 16, info.Playable ? gold : muted, TextAnchor.MiddleCenter);
            }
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
                bool hasIcon = ArtImage((RectTransform)button.transform, LoreArt(type), new Vector2(0, 0.5f), new Vector2(46, 0), Vector2.one * 46, Color.white) != null;
                Label((RectTransform)button.transform, new Vector2(0, 0.5f), new Vector2(hasIcon ? 210 : 170, 0), new Vector2(hasIcon ? 260 : 300, 40), DataPickup.CategoryName(type), 20, color);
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
            bool detailIcon = ArtImage(panel, LoreArt(loreCategory), TopLeft, new Vector2(470, y - 160), Vector2.one * 120, Color.white) != null;
            var text = Label(panel, TopLeft, new Vector2(detailIcon ? 215 : 270, y - 230), new Vector2(detailIcon ? 390 : 500, 280), string.Join("\n", lines), 17, muted, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        /// <summary>Ảnh Arc (cắt từ mockup Arc); Arc 5 chưa có ảnh trong tài liệu.</summary>
        private static string ArcArt(int index) => index >= 0 && index < 4 ? $"arc_{index + 1}" : null;

        /// <summary>Ảnh vật phẩm cốt truyện theo mockup Arc; Access Key chưa có ảnh trong tài liệu.</summary>
        private static string LoreArt(MissionDataType type) => type switch
        {
            MissionDataType.ResearchFile => "lore_research", MissionDataType.MemoryFragment => "lore_memory",
            MissionDataType.CloneId => "lore_clone", MissionDataType.DnaSample => "lore_dna", _ => null
        };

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
            if (ArtImage(panel, SkillArt(skill), Top, new Vector2(0, -84), new Vector2(260, 123), game.IsUnlocked(skill) ? Color.white : new Color(0.28f, 0.33f, 0.36f, 1)) == null)
                Sprite(Rect("Icon", panel, Top, new Vector2(0, -90), Vector2.one * 90), UiArt.Icon(SkillIcon(skill)), upgraded ? gold : cyan);
            Label(panel, Top, new Vector2(0, -170), new Vector2(800, 50), SkillLabel(skill).ToUpperInvariant(), 36, ink, TextAnchor.MiddleCenter, true);
            Label(panel, Top, new Vector2(0, -218), new Vector2(800, 32), upgraded ? "CẤP 2 (TỐI ĐA)" : "CẤP 1  →  CẤP 2", 24, upgraded ? gold : cyan, TextAnchor.MiddleCenter, true);
            var stats = MenuPresenter.UpgradeStats(skill, tuning);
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
                    // Chỉ báo "đã nâng cấp" khi hồ sơ đã ghi xuống đĩa; ghi lỗi thì giao dịch được hoàn lại và báo lỗi.
                    bool bought = game.BuyUpgrade(skill, out var error);
                    shopNotice = bought ? $"Đã nâng cấp {SkillLabel(skill)} và lưu hồ sơ." : error;
                    shopNoticeError = !bought;
                    menuDirty = true;
                });
            SetInteractable(buy, blocker == null);
            string note = shopNotice ?? (blocker != null && !upgraded ? blocker
                : upgraded ? "Thông số cấp 2 đang được dùng trong màn chơi." : "Mua một lần, áp dụng ngay cho các lượt sau.");
            bool warn = shopNotice != null ? shopNoticeError : blocker != null && !upgraded;
            Label(panel, new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(1100, 30), note, 18, warn ? orange : shopNotice != null ? gold : muted, TextAnchor.MiddleCenter);
            eventSystem.SetSelectedGameObject((blocker == null ? buy : next).gameObject);
            firstButton = null;
        }

        private void StepSkill(int step)
        {
            shopSkill = (shopSkill + step + Available.Length) % Available.Length;
            shopNotice = null;
            menuDirty = true;
        }

        private void CoinChip(RectTransform root)
        {
            var coins = Panel(root, Vector2.one, new Vector2(-420, -50), new Vector2(230, 56), new Color(0.02f, 0.08f, 0.1f, 0.85f), new Color(cyan.r, cyan.g, cyan.b, 0.5f), 3);
            if (ArtImage(coins, "coin", new Vector2(0, 0.5f), new Vector2(34, 0), Vector2.one * 36, Color.white) == null)
                Sprite(Rect("Icon", coins, new Vector2(0, 0.5f), new Vector2(34, 0), Vector2.one * 32), UiArt.Icon("coins"), gold);
            Label(coins, new Vector2(0, 0.5f), new Vector2(130, 0), new Vector2(150, 44), $"{Money(game.Coins)} xu", 24, ink, TextAnchor.MiddleLeft, true);
        }

        private void Investigator(RectTransform root)
        {
            var card = Panel(root, new Vector2(0, 0.5f), new Vector2(170, -90), new Vector2(260, 720), new Color(0.02f, 0.08f, 0.1f, 0.9f), new Color(cyan.r, cyan.g, cyan.b, 0.4f), 2);
            Label(card, Top, new Vector2(0, -50), new Vector2(240, 40), "TAY", 34, ink, TextAnchor.MiddleCenter, true);
            Label(card, Top, new Vector2(0, -90), new Vector2(240, 30), "Điều tra viên", 20, cyan, TextAnchor.MiddleCenter);
            // TAY trang phục mặc định đứng trên bệ (cắt từ ảnh sảnh) thay cho biểu tượng; thiếu ảnh thì giữ biểu tượng cũ.
            if (ArtImage(card, "tay_stage", Center, new Vector2(0, -10), new Vector2(236, 440), Color.white, true) == null)
                Sprite(Rect("Icon", card, Center, new Vector2(0, 20), Vector2.one * 120), UiArt.Icon("hex"), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            var note = Label(card, new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(230, 150), "Bộ trang phục mặc định.", 16, muted, TextAnchor.MiddleCenter);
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
                "TAY dùng bộ trang phục mặc định. Trang phục không ảnh hưởng gameplay và không nằm trong phạm vi bản này, " +
                "nên cửa hàng chỉ bán nâng cấp kỹ năng.", 19, muted, TextAnchor.UpperLeft);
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

        /// <summary>
        /// Túi đồ (UI tr. 15–16, Full tr. 29, 50): tab Kỹ năng tách vùng "Kỹ năng đã mở khóa" và cột "Thẻ nâng cấp"; tab Vật phẩm
        /// là lưới ô vật phẩm, chọn ô để xem tác dụng. Trang phục giữ bộ mặc định (ngoài phạm vi).
        /// </summary>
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
                    BagSkills(panel, tuning);
                    break;
                default:
                    BagItems(panel, tuning);
                    break;
            }
        }

        private void BagSkills(RectTransform panel, PlayerTuning tuning)
        {
            var dim = new Color(0.5f, 0.6f, 0.65f, 0.3f);
            Label(panel, TopLeft, new Vector2(330, -44), new Vector2(600, 36), "KỸ NĂNG", 26, ink, TextAnchor.MiddleLeft, true);
            Image(Rect("Line", panel, TopLeft, new Vector2(445, -76), new Vector2(810, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            for (int i = 0; i < Available.Length; i++)
            {
                var skill = Available[i];
                bool unlocked = game.IsUnlocked(skill), upgraded = game.IsUpgraded(skill);
                var row = Panel(panel, TopLeft, new Vector2(445, -170 - i * 196), new Vector2(810, 176), new Color(0.01f, 0.05f, 0.06f, 0.92f),
                    unlocked ? new Color(cyan.r, cyan.g, cyan.b, 0.6f) : dim, 3);
                // Tranh kỹ năng như mockup Túi đồ (UI tr. 15); kỹ năng khóa thì tranh tối kèm dấu khóa.
                if (ArtImage(row, SkillArt(skill), new Vector2(0, 0.5f), new Vector2(84, 0), new Vector2(144, 68), unlocked ? Color.white : new Color(0.28f, 0.33f, 0.36f, 1)) == null || !unlocked)
                    Sprite(Rect("Icon", row, new Vector2(0, 0.5f), new Vector2(84, 0), Vector2.one * (unlocked ? 84 : 40)), UiArt.Icon(unlocked ? SkillIcon(skill) : "lock"), unlocked ? cyan : ink);
                Label(row, TopLeft, new Vector2(370, -34), new Vector2(420, 40), SkillLabel(skill).ToUpperInvariant(), 26, unlocked ? ink : muted, TextAnchor.MiddleLeft, true);
                Label(row, Vector2.one, new Vector2(-160, -34), new Vector2(290, 34), MenuPresenter.SkillState(unlocked, upgraded, skill), 16,
                    upgraded ? gold : unlocked ? cyan : muted, TextAnchor.MiddleRight, true);
                Label(row, TopLeft, new Vector2(470, -76), new Vector2(620, 28), MenuPresenter.SkillBlurb(skill), 17, muted);
                var effect = Label(row, TopLeft, new Vector2(470, -124), new Vector2(620, 56), MenuPresenter.SkillDescription(skill, tuning, upgraded), 17, ink, TextAnchor.UpperLeft);
                effect.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            // Cột thẻ nâng cấp riêng (một thẻ mỗi kỹ năng: một bậc, mua cả bậc ở Cửa hàng).
            var cards = Panel(panel, Vector2.one, new Vector2(-210, -360), new Vector2(380, 680), new Color(0.01f, 0.05f, 0.06f, 0.95f), cyan, 3);
            Label(cards, Top, new Vector2(0, -36), new Vector2(360, 36), "THẺ NÂNG CẤP", 22, ink, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < Available.Length; i++)
            {
                var skill = Available[i];
                bool unlocked = game.IsUnlocked(skill), upgraded = game.IsUpgraded(skill);
                var card = Panel(cards, Top, new Vector2(0, -150 - i * 196), new Vector2(340, 180), new Color(0.02f, 0.08f, 0.1f, 0.95f),
                    upgraded ? gold : unlocked ? new Color(cyan.r, cyan.g, cyan.b, 0.6f) : dim, 3);
                Sprite(Rect("Icon", card, TopLeft, new Vector2(40, -36), Vector2.one * 44), UiArt.Icon(SkillIcon(skill)), upgraded ? gold : unlocked ? cyan : muted);
                Label(card, TopLeft, new Vector2(195, -36), new Vector2(240, 30), $"Thẻ {SkillLabel(skill)}", 18, unlocked ? ink : muted, TextAnchor.MiddleLeft, true);
                var lines = new System.Text.StringBuilder();
                foreach (var stat in MenuPresenter.UpgradeStats(skill, tuning)) lines.Append(stat.name).Append(": ").Append(stat.to).Append('\n');
                var stats = Label(card, TopLeft, new Vector2(175, -104), new Vector2(310, 76), lines.ToString().TrimEnd(), 14, upgraded ? gold : muted, TextAnchor.UpperLeft);
                stats.horizontalOverflow = HorizontalWrapMode.Wrap;
                Label(card, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(320, 26),
                    upgraded ? "ĐÃ SỞ HỮU · ĐANG DÙNG" : !unlocked ? "Mở kỹ năng trước" : $"Mua ở Cửa hàng · {tuning.upgradePrice} xu", 14,
                    upgraded ? gold : unlocked ? cyan : muted, TextAnchor.MiddleCenter, true);
            }
        }

        private void BagItems(RectTransform panel, PlayerTuning tuning)
        {
            Label(panel, TopLeft, new Vector2(330, -44), new Vector2(600, 36), "VẬT PHẨM TỰ THÂN", 26, ink, TextAnchor.MiddleLeft, true);
            Label(panel, TopLeft, new Vector2(860, -46), new Vector2(560, 30), "Nhặt trong màn, mất khi kết thúc lượt (GDD 4.2).", 17, muted);
            Image(Rect("Line", panel, Top, new Vector2(0, -76), new Vector2(1220, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            var items = MenuPresenter.BagItems(tuning);
            bagItem = Mathf.Clamp(bagItem, 0, items.Count - 1);
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                var entry = items[i];
                bool chosen = i == bagItem;
                var tile = Rect(entry.name, panel, Top, new Vector2((i % 3 - 1) * 410, -180 - i / 3 * 200), new Vector2(380, 180));
                var fill = Sprite(tile, UiArt.Panel, Color.white, 2);
                fill.raycastTarget = true;
                Sprite(Stretched("Edge", tile), UiArt.Frame, chosen ? gold : new Color(cyan.r, cyan.g, cyan.b, 0.7f), 2);
                Sprite(Rect("Icon", tile, Center, new Vector2(0, 22), Vector2.one * 84), UiArt.Icon(entry.icon), ink);
                var caption = Panel(tile, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(300, 34), new Color(0.01f, 0.03f, 0.04f, 0.95f), cyan, 4);
                Label(caption, Center, Vector2.zero, new Vector2(290, 30), entry.name, 17, ink, TextAnchor.MiddleCenter, true);
                var button = tile.gameObject.AddComponent<Button>();
                button.targetGraphic = fill;
                button.colors = Colors(false);
                button.onClick.AddListener(() =>
                {
                    bagItem = index;
                    menuDirty = true;
                });
                if (chosen) firstButton = button;
            }
            var detail = Panel(panel, new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(1220, 130), new Color(0.01f, 0.05f, 0.06f, 0.92f), gold, 3);
            Label(detail, TopLeft, new Vector2(230, -30), new Vector2(420, 32), items[bagItem].name.ToUpperInvariant(), 20, gold, TextAnchor.MiddleLeft, true);
            var info = Label(detail, TopLeft, new Vector2(610, -78), new Vector2(1180, 60), items[bagItem].effect, 17, ink, TextAnchor.UpperLeft);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            Label(panel, new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(1200, 20),
                $"Vật phẩm cốt truyện đã nhặt: {game.LoreCount} — xem ở màn Arc.", 15, cyan, TextAnchor.MiddleCenter);
        }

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
                "Tính năng trực tuyến (tài khoản, diễn đàn, hòm thư) không nằm trong phạm vi dự án. " +
                "Game chơi ngoại tuyến, hồ sơ lưu trên máy.", 20, ink, TextAnchor.MiddleCenter);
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

        private static string TabIcon(Overlay tab) => tab switch
        {
            Overlay.Audio => "signal", Overlay.Display => "monitor", Overlay.Graphics => "layers", Overlay.Controls => "keyboard", _ => "hex"
        };

        private static string TabName(Overlay tab) => tab switch
        {
            Overlay.Audio => "ÂM THANH", Overlay.Display => "HIỂN THỊ", Overlay.Graphics => "ĐỒ HỌA", Overlay.Controls => "ĐIỀU KHIỂN", _ => "TÀI KHOẢN"
        };

        /// <summary>Cột tab bên trái bảng Cài đặt ở sảnh (tr. 18): đổi tab giữ thay đổi chưa áp dụng.</summary>
        private void SettingsTabColumn()
        {
            // Khung tiêu đề "CÀI ĐẶT" và thanh điều hướng dưới như mockup (UI tr. 18, 20).
            ScreenFrame("CÀI ĐẶT", withBack: false);
            LobbyNav(true);
            var column = Panel(menu, Center, new Vector2(-735, 0), new Vector2(300, 756), new Color(0.02f, 0.085f, 0.1f, 0.95f), new Color(cyan.r, cyan.g, cyan.b, 0.6f), 4);
            for (int i = 0; i < SettingsTabs.Length; i++)
            {
                var tab = SettingsTabs[i];
                var button = AddButton(column, Top, new Vector2(0, -80 - i * 92), new Vector2(250, 76), TabName(tab), TabIcon(tab), tab == overlay, () =>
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
            SliderRow(panel, -270, "Nhạc nền", pending.music, v => pending.music = v, "Bổ sung ở khâu hậu kỳ");
            SliderRow(panel, -370, "Hiệu ứng", pending.effects, v => pending.effects = v);
            SliderRow(panel, -470, "Lời thoại", pending.voice, v => pending.voice = v, "Bổ sung ở khâu hậu kỳ (ít lời thoại)");
            Label(panel, TopLeft, new Vector2(245, -570), new Vector2(400, 40), "Tắt tiếng", 24, ink);
            AddSwitch(panel, -570, () => pending.mute, () => pending.mute = !pending.mute);
            SettingsFooter(panel, GameSettings.Section.Audio);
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
            AddSwitch(panel, rows[4], () => pending.motionBlur, () => pending.motionBlur = !pending.motionBlur);
#if UNITY_EDITOR
            Label(panel, TopLeft, new Vector2(592, -615), new Vector2(1100, 24), "Trong Editor, Chất lượng tổng thể và bề mặt chỉ được lưu; áp dụng khi chạy bản build.", 15, muted, TextAnchor.MiddleCenter);
#endif
            SettingsFooter(panel, GameSettings.Section.Graphics);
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
                "Tài khoản trực tuyến không nằm trong phạm vi dự án nên các nút này bị khóa. " +
                "Tiến trình (xu, sao, nâng cấp, vật phẩm cốt truyện) được lưu trên máy.", 18, orange, TextAnchor.MiddleCenter);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        /// <summary>Khôi phục mặc định riêng tab này (<see cref="GameSettings.ResetSection"/>) và Áp dụng.</summary>
        private void SettingsFooter(RectTransform panel, GameSettings.Section section)
        {
            AddButton(panel, TopLeft, new Vector2(302, -689), new Vector2(520, 82), "KHÔI PHỤC MẶC ĐỊNH", "retry", false, () =>
            {
                pending = GameSettings.ResetSection(pending, section);
                menuDirty = true;
            });
            AddButton(panel, TopLeft, new Vector2(855, -689), new Vector2(520, 82), "ÁP DỤNG", "check", false, ApplyPending);
        }
    }
}
