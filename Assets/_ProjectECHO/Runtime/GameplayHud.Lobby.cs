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
            // Cửa hàng/Túi đồ dùng nền sảnh làm mờ như mockup (Full tr. 12, 29); Arc dùng ảnh sảnh trống.
            string emptyArt = overlay is Overlay.Shop or Overlay.Bag && ArtTexture("shop_bg") != null ? "shop_bg" : "lobby_empty";
            var texture = settings ? Art(ref settingsArt, "UI/SettingsBackground")
                : empty && ArtTexture(emptyArt) != null ? ArtTexture(emptyArt) : Art(ref lobbyArt, "UI/LobbyBackground");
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

        /// <summary>
        /// Sảnh chính theo Full tr. 6: nút BẮT ĐẦU CHƠI, thẻ Arc có ảnh thành phố và nút Đổi Arc, chip xu và hồ sơ khách, hai ô
        /// Cửa hàng/Túi đồ, thanh nav liền dưới đáy. TAY đứng trên bệ là ảnh nền tĩnh (đã chốt: không kéo xoay 3D).
        /// </summary>
        private void BuildLobby()
        {
            var arc = Campaign.Current;
            AddButton(menu, TopLeft, new Vector2(284, -86), new Vector2(448, 94), "BẮT ĐẦU CHƠI", "play", true, game.OpenBriefing);

            var card = Rect("Arc card", menu, TopLeft, new Vector2(348, -292), new Vector2(556, 236));
            Kit(card, UiKit.Style.Card);
            var city = ArtImage(card, ArcArt(System.Array.IndexOf(Campaign.Arcs, arc)), new Vector2(1, 0.5f), new Vector2(-160, 0), new Vector2(312, 226), Color.white, true);
            if (city != null)
            {
                city.uvRect = new Rect(0.05f, 0.06f, 0.9f, 0.88f);
                Sprite(Rect("Fade", card, new Vector2(1, 0.5f), new Vector2(-262, 0), new Vector2(110, 226)), UiArt.Fade, new Color(0.02f, 0.12f, 0.15f, 1));
            }
            Shade(Mono(Label(card, TopLeft, new Vector2(190, -50), new Vector2(300, 30), $"ARC {arc.number}", 22, cyan, TextAnchor.MiddleLeft, true)));
            Shade(Label(card, TopLeft, new Vector2(190, -92), new Vector2(300, 46), arc.name, 32, ink, TextAnchor.MiddleLeft, true));
            AddChip(card, TopLeft, new Vector2(122, -180), new Vector2(200, 52), "Đổi Arc", "chevron", () => OpenScreen(Overlay.Arc), 21);

            var coins = InfoChip(menu, Vector2.one, new Vector2(-546, -84), new Vector2(214, 74));
            if (ArtImage(coins, "coin", new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(56, 46), Color.white) == null)
                Sprite(Rect("Icon", coins, new Vector2(0, 0.5f), new Vector2(46, 0), Vector2.one * 40), UiArt.Icon("coins"), gold);
            Label(coins, new Vector2(0, 0.5f), new Vector2(138, 0), new Vector2(120, 50), Money(game.Coins), 30, ink, TextAnchor.MiddleLeft, true);
            var profile = InfoChip(menu, Vector2.one, new Vector2(-237, -84), new Vector2(368, 74));
            Avatar(profile, new Vector2(0, 0.5f), new Vector2(44, 0), 56);
            Mono(Label(profile, new Vector2(0, 0.5f), new Vector2(214, 10), new Vector2(270, 34), "@khach", 26, ink, TextAnchor.MiddleLeft, true));
            Label(profile, new Vector2(0, 0.5f), new Vector2(214, -20), new Vector2(270, 24), "Hồ sơ trên máy", 16, muted);

            AddTile(menu, new Vector2(-130, -235), "store", "Cửa hàng", () => OpenScreen(Overlay.Shop));
            AddTile(menu, new Vector2(-130, -384), "bag", "Túi đồ", () => OpenScreen(Overlay.Bag));

            LobbyNav(false);
            if (game.SaveFailed) Label(menu, new Vector2(0.5f, 0), new Vector2(0, 140), new Vector2(900, 26), "Không lưu được hồ sơ.", 18, red, TextAnchor.MiddleCenter);
        }

        /// <summary>Ảnh đại diện tròn có viền cyan (hồ sơ khách dùng tranh mockup Full tr. 11).</summary>
        private void Avatar(RectTransform parent, Vector2 anchor, Vector2 position, float size)
        {
            var holder = Rect("Avatar", parent, anchor, position, Vector2.one * size);
            var mask = Sprite(holder, UiArt.Disc, Color.white);
            holder.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            mask.color = new Color(0.9f, 0.95f, 0.9f, 1);
            if (ArtImage(holder, "avatar_guest", Center, Vector2.zero, Vector2.one * size, Color.white, true) == null)
                Sprite(Rect("Icon", holder, Center, Vector2.zero, Vector2.one * size * 0.6f), UiArt.Icon("decoy"), muted);
            Sprite(Rect("Ring", parent, anchor, position, Vector2.one * (size + 4)), UiArt.Ring, cyan);
        }

        /// <summary>
        /// Thanh điều hướng dưới (Full tr. 6/13): một dải liền hai đầu vát, vạch chia dọc giữa các mục, mục đang mở có vạch sáng
        /// dưới chữ (bấm lại không làm gì). Dùng ở sảnh và ở Cài đặt.
        /// </summary>
        private void LobbyNav(bool settings)
        {
            var bar = Rect("Nav", menu, new Vector2(0.5f, 0), new Vector2(0, 58), new Vector2(1880, 96));
            Kit(bar, UiKit.Style.Nav);
            (string text, string icon, System.Action action, bool current, float width)[] nav =
            {
                ("Sảnh chính", "home", () => CloseOverlay(), !settings, 360),
                ("Diễn đàn", "forum", () => OpenService("DIỄN ĐÀN"), false, 360),
                ("Hướng dẫn chơi", "book", () => OpenScreen(Overlay.Guide), false, 420),
                ("Hòm thư", "mail", () => OpenService("HÒM THƯ"), false, 360),
                ("Cài đặt", "gear", () => OpenOverlay(Overlay.Audio), settings, 360)
            };
            float x = -940;
            for (int i = 0; i < nav.Length; i++)
            {
                var entry = nav[i];
                var rect = Rect(entry.text, bar, Center, new Vector2(x + entry.width * 0.5f, 0), new Vector2(entry.width, 92));
                x += entry.width;
                var hit = Image(rect, Color.white);
                hit.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                button.colors = new ColorBlock
                {
                    normalColor = new Color(1, 1, 1, 0), highlightedColor = new Color(0.25f, 0.88f, 0.93f, 0.16f), selectedColor = new Color(0.25f, 0.88f, 0.93f, 0.16f),
                    pressedColor = new Color(0.25f, 0.88f, 0.93f, 0.3f), disabledColor = new Color(1, 1, 1, 0), colorMultiplier = 1, fadeDuration = 0.08f
                };
                var label = Mono(Label(rect, Center, new Vector2(20, 2), new Vector2(entry.width - 40, 50), entry.text, 26, ink, TextAnchor.MiddleCenter, true));
                Sprite(Rect("Icon", rect, Center, new Vector2(20 - label.preferredWidth * 0.5f - 26, 2), Vector2.one * 32), UiArt.Icon(entry.icon), ink);
                if (i > 0) Image(Rect("Divider", rect, new Vector2(0, 0.5f), Vector2.zero, new Vector2(2, 40)), new Color(cyan.r, cyan.g, cyan.b, 0.45f));
                if (entry.current) Image(Rect("Current", rect, new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(label.preferredWidth + 70, 4)), cyan);
                var action = entry.current ? () => { } : entry.action;
                button.onClick.AddListener(() => action());
            }
        }

        /// <summary>Ô Cửa hàng / Túi đồ ở mép phải sảnh (Full tr. 6): khung vát, biểu tượng nét mảnh, nhãn dưới.</summary>
        private void AddTile(RectTransform parent, Vector2 position, string icon, string text, System.Action action)
        {
            var size = new Vector2(158, 128);
            var rect = Rect(text, parent, Vector2.one, position, size);
            var fill = Image(rect, Color.white);
            fill.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            Skin(button, fill, UiKit.Style.Card, size);
            Sprite(Rect("Icon", rect, Center, new Vector2(0, 16), Vector2.one * 52), UiArt.Icon(icon), cyan);
            Label(rect, Center, new Vector2(0, -38), new Vector2(150, 30), text, 20, ink, TextAnchor.MiddleCenter, true);
            button.onClick.AddListener(() => action());
        }

        /// <summary>Dựng menu ngay (không đợi frame sau) để đo riêng thời gian dựng.</summary>
        internal void RebuildForProbe()
        {
            menuDirty = false;
            RebuildMenu();
        }

        /// <summary>Các màn dựng thử lúc khởi động: (màn phụ, tab Cửa hàng, tab Túi đồ, trạng thái game).</summary>
        private static readonly (Overlay overlay, int shopTab, int bagTab, GameState state)[] WarmPlan =
        {
            (Overlay.Arc, -1, -1, GameState.MainMenu), (Overlay.Shop, 1, -1, GameState.MainMenu), (Overlay.Shop, 0, -1, GameState.MainMenu),
            (Overlay.Bag, -1, 1, GameState.MainMenu), (Overlay.Bag, -1, 0, GameState.MainMenu), (Overlay.Bag, -1, 2, GameState.MainMenu),
            (Overlay.Audio, -1, -1, GameState.MainMenu), (Overlay.Display, -1, -1, GameState.MainMenu), (Overlay.Graphics, -1, -1, GameState.MainMenu),
            (Overlay.Controls, -1, -1, GameState.MainMenu), (Overlay.Account, -1, -1, GameState.MainMenu), (Overlay.Quit, -1, -1, GameState.MainMenu),
            (Overlay.Guide, -1, -1, GameState.MainMenu), (Overlay.Service, -1, -1, GameState.MainMenu),
            // Briefing và Tạm dừng chỉ đọc luật Level và kỹ năng; màn kết quả cần kết quả thật nên không dựng thử.
            (Overlay.None, -1, -1, GameState.Briefing), (Overlay.None, -1, -1, GameState.Paused)
        };
        /// <summary>-1: chưa bắt đầu; bằng độ dài WarmPlan: đã xong.</summary>
        private int warmStep = -1;
        private float warmStarted;
        private RectTransform loadingScreen;
        private RectTransform loadingFill;
        internal static double WarmMilliseconds { get; private set; }
        internal static float WarmSeconds { get; private set; }
        internal bool MenusWarm => warmStep >= WarmPlan.Length;

        /// <summary>
        /// Lần đầu ở sảnh, dựng thử từng màn phụ rồi bỏ đi (mỗi frame một màn, có màn tải với thanh tiến độ): vẽ sẵn sprite UiKit,
        /// nạp ảnh, dựng glyph font và chạy lần đầu các hàm dựng. Nhờ vậy lần mở đầu tiên Arc/Cửa hàng/Túi đồ/Cài đặt không khựng
        /// hàng trăm ms (review 2026-12-10, R01) và lúc khởi động không có một frame đứng hình dài (review U01). Mỗi bước tự trả
        /// lại đúng màn đang xem trong cùng frame; người chơi rời sảnh (vào chơi, mở màn phụ, mở dropdown) thì tạm dừng.
        /// </summary>
        private void WarmMenusStep()
        {
            if (MenusWarm) return;
            bool idle = visibleState == GameState.MainMenu && overlay == Overlay.None && !DropdownOpen;
            if (warmStep < 0)
            {
                if (!idle) return;
                // Frame đầu chỉ hiện màn tải để người chơi thấy game đang chuẩn bị, không phải một khung hình đứng yên.
                warmStep = 0;
                warmStarted = Time.realtimeSinceStartup;
                ShowLoading(true);
                return;
            }
            if (!idle)
            {
                ShowLoading(false);
                return;
            }
            ShowLoading(true);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var step = WarmPlan[warmStep++];
            var keep = (overlay, returnTo, arcIndex, arcLevel, bagItem, shopTab, shopSkill, bagTab, loreCategory, serviceTitle, visibleState);
            serviceTitle ??= "";
            if (step.state == GameState.MainMenu || game.level != null)
            {
                overlay = step.overlay;
                visibleState = step.state;
                if (step.shopTab >= 0) shopTab = step.shopTab;
                if (step.bagTab >= 0) bagTab = step.bagTab;
                RebuildMenu();
                Canvas.ForceUpdateCanvases();
                (overlay, returnTo, arcIndex, arcLevel, bagItem, shopTab, shopSkill, bagTab, loreCategory, serviceTitle, visibleState) = keep;
                RebuildMenu();
            }
            WarmMilliseconds += clock.Elapsed.TotalMilliseconds;
            loadingFill.anchorMax = new Vector2((float)warmStep / WarmPlan.Length, 1);
            if (!MenusWarm) return;
            WarmSeconds = Time.realtimeSinceStartup - warmStarted;
            // Chuỗi logo khởi động còn chạy thì để UpdateSplash tắt màn tải khi tới lượt.
            if (SplashHeld) ShowLoading(false);
        }

        // ------------------------------------------------------------------------------------------------- Khởi động

        /// <summary>Thời lượng mỗi màn logo khởi động và thời gian mờ dần vào/ra (giây, thời gian thực).</summary>
        internal const float StudioSeconds = 2f, LogoSeconds = 2f, SplashFade = 0.4f, KeyArtHold = 1.2f;
        /// <summary>Chuỗi logo chỉ chạy lần mở game đầu tiên; test bật/tắt bằng <see cref="SplashOverride"/>.</summary>
        private static bool splashPlayed;
        internal static bool? SplashOverride;
        private float splashStarted = -1;
        private bool splashSkipped;
        private CanvasGroup[] splashLayers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetSplash() => splashPlayed = false;

        /// <summary>
        /// Màn đang hiện của chuỗi khởi động: 0 logo studio (UI tr. 10), 1 logo game (UI tr. 9), 2 key art (UI tr. 1) kèm thanh
        /// chuẩn bị giao diện, 3 đã xong (màn tải tắt).
        /// </summary>
        internal int SplashPhase
        {
            get
            {
                if (loadingScreen == null || !loadingScreen.gameObject.activeSelf) return MenusWarm ? 3 : 2;
                if (splashStarted < 0 || splashSkipped) return 2;
                float t = Time.realtimeSinceStartup - splashStarted;
                return t < StudioSeconds ? 0 : t < StudioSeconds + LogoSeconds ? 1 : 2;
            }
        }

        /// <summary>Key art đã hiện đủ lâu (hoặc người chơi đã bỏ qua) để tắt màn tải ngay khi menu dựng xong.</summary>
        private bool SplashHeld => splashStarted < 0 || splashSkipped
                                   || Time.realtimeSinceStartup - splashStarted >= StudioSeconds + LogoSeconds + KeyArtHold;

        /// <summary>Đã qua màn khởi động: menu dựng xong và màn tải/logo đã tắt.</summary>
        internal bool BootDone => MenusWarm && (loadingScreen == null || !loadingScreen.gameObject.activeSelf);

        private void StartSplash()
        {
            bool enabled = SplashOverride ?? !Application.isBatchMode;
            if (!enabled || splashPlayed) return;
            splashPlayed = true;
            splashStarted = Time.realtimeSinceStartup;
        }

        /// <summary>Mỗi frame khi màn tải đang hiện: đổi độ mờ các lớp logo, bắt phím/chuột để bỏ qua, tắt khi đủ điều kiện.</summary>
        private void UpdateSplash()
        {
            if (loadingScreen == null || !loadingScreen.gameObject.activeSelf || splashLayers == null) return;
            float t = splashStarted < 0 ? float.MaxValue : Time.realtimeSinceStartup - splashStarted;
            if (!splashSkipped && splashStarted >= 0 && t > 0.15f && SkipPressed()) splashSkipped = true;
            bool logos = splashStarted >= 0 && !splashSkipped;
            float keyStart = StudioSeconds + LogoSeconds;
            splashLayers[0].alpha = logos ? Window(t, 0, StudioSeconds) : 0;
            splashLayers[1].alpha = logos ? Window(t, StudioSeconds, keyStart) : 0;
            splashLayers[2].alpha = logos ? Mathf.Clamp01((t - keyStart) / SplashFade) : 1;
            if (MenusWarm && SplashHeld) ShowLoading(false);
        }

        private static float Window(float t, float from, float to) => Mathf.Clamp01(Mathf.Min((t - from) / SplashFade, (to - t) / SplashFade));

        private static bool SkipPressed()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            return keyboard != null && keyboard.anyKey.wasPressedThisFrame || mouse != null && mouse.leftButton.wasPressedThisFrame
                   || pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
        }

        /// <summary>Một lớp ảnh toàn màn hình (lấp kín, cắt phần thừa ở màn khác 16:9) trong màn tải.</summary>
        private CanvasGroup SplashLayer(string name, string art)
        {
            var layer = Stretched(name, loadingScreen);
            var group = layer.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var texture = ArtTexture(art);
            if (texture == null) return group;
            var holder = Stretched("Image", layer);
            var image = holder.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var fitter = holder.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = (float)texture.width / texture.height;
            return group;
        }

        /// <summary>
        /// Màn tải phủ toàn màn hình (chặn chuột), nằm trên menu. Lần mở game đầu: logo studio → logo game → key art như
        /// mockup UI tr. 10, 9, 1 (bấm phím/chuột để bỏ qua tới key art); thanh tiến độ cyan "ĐANG CHUẨN BỊ GIAO DIỆN" ở đáy key art.
        /// Thiếu ảnh thì vẫn còn nền tối, tên game và thanh tiến độ.
        /// </summary>
        private void ShowLoading(bool visible)
        {
            if (loadingScreen == null)
            {
                if (!visible) return;
                loadingScreen = Stretched("Loading", (RectTransform)transform);
                Image(loadingScreen, new Color(0.004f, 0.066f, 0.094f, 1)).raycastTarget = true;
                splashLayers = new[] { SplashLayer("Studio logo", "boot_studio"), SplashLayer("Game logo", "boot_logo"), SplashLayer("Key art", "boot_keyart") };
                var frame = Rect("Frame", (RectTransform)splashLayers[2].transform, Center, Vector2.zero, DesignSize);
                if (ArtTexture("boot_keyart") == null)
                    Title(Label(frame, Center, new Vector2(0, 70), new Vector2(1200, 110), "PROJECT ECHO", 84, ink, TextAnchor.MiddleCenter));
                var band = Rect("Band", frame, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(1920, 140));
                Image(band, new Color(0.004f, 0.03f, 0.04f, 0.55f));
                Shade(Mono(Label(frame, new Vector2(0.5f, 0), new Vector2(0, 94), new Vector2(900, 40), "ĐANG CHUẨN BỊ GIAO DIỆN…", 24, ink, TextAnchor.MiddleCenter)));
                var track = Rect("Progress", frame, new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(620, 8));
                Image(track, new Color(0.25f, 0.85f, 0.9f, 0.18f));
                loadingFill = Stretched("Fill", track);
                loadingFill.anchorMax = new Vector2(0, 1);
                Image(loadingFill, cyan);
                StartSplash();
                UpdateSplash();
            }
            loadingScreen.SetAsLastSibling();
            loadingScreen.gameObject.SetActive(visible);
            // Chuột đã bị nền chặn; Enter (submit) và phím mũi tên thì EventSystem vẫn gửi cho nút đang chọn phía sau
            // (BẮT ĐẦU CHƠI), nên tắt sự kiện điều hướng trong lúc màn tải hiện.
            if (eventSystem != null) eventSystem.sendNavigationEvents = !visible;
            if (visible) FitLoading();
        }

        private void FitLoading()
        {
            if (loadingScreen == null) return;
            var frame = (RectTransform)loadingScreen.Find("Key art/Frame");
            float fit = MenuFit(loadingScreen.rect.size, 1);
            frame.localScale = new Vector3(fit, fit, 1);
        }

        /// <summary>Chỉ <see cref="PerformanceProbe"/> dùng: chọn loại dữ liệu để chụp màn Arc trong bản build.</summary>
        internal void SelectArcForProbe(int index, MissionDataType category)
        {
            arcIndex = index;
            arcLevel = -1;
            loreCategory = category;
            menuDirty = true;
        }

        internal void OpenScreenForProbe(string name)
        {
            // Hộp Thoát luôn mở từ cột tab Cài đặt: giữ tab đang mở làm màn phía sau như khi bấm THOÁT thật.
            if (name == "quit") returnTo = overlay;
            overlay = name switch
            {
                "arc" => Overlay.Arc, "shop" => Overlay.Shop, "bag" => Overlay.Bag, "audio" => Overlay.Audio, "graphics" => Overlay.Graphics, "display" => Overlay.Display,
                "controls" => Overlay.Controls,
                "account" => Overlay.Account, "guide" => Overlay.Guide, "quit" => Overlay.Quit, _ => Overlay.None
            };
            pending = GameSettings.Current;
            menuDirty = true;
        }

        /// <summary>Chỉ <see cref="PerformanceProbe"/> dùng: mở hộp Thông tin kỹ năng của <paramref name="skill"/> ở màn chuẩn bị.</summary>
        internal void OpenSkillInfoForProbe(Skill skill) => OpenSkillInfo(skill);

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

        /// <summary>
        /// Khung màn phụ (Full tr. 12, 24): dải tối trên cùng có vạch cyan, tên game và vạch nghiêng bên trái, banner lục giác tiêu
        /// đề ở giữa có hàng chấm bên dưới, chip BACK ✕ bên phải (mặc định đóng màn phụ).
        /// </summary>
        private RectTransform ScreenFrame(string title, System.Action back = null, bool withBack = true)
        {
            var root = Stretched(title, menu);
            Image(Rect("Top band", root, Top, new Vector2(0, -46), new Vector2(1920, 92)), new Color(0.004f, 0.03f, 0.04f, 0.5f));
            Image(Rect("Bar", root, Top, new Vector2(0, -92), new Vector2(1920, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.55f));
            var brand = Title(Label(root, TopLeft, new Vector2(214, -48), new Vector2(320, 50), "PROJECT ECHO", 34, ink, TextAnchor.MiddleLeft, true));
            Mono(Label(root, TopLeft, new Vector2(54 + brand.preferredWidth + 70, -48), new Vector2(120, 50), "///", 34, new Color(0.35f, 0.55f, 1f), TextAnchor.MiddleLeft, true));
            var tab = Rect("Title", root, Top, new Vector2(0, -66), new Vector2(680, 116));
            Kit(tab, UiKit.Style.Banner);
            var heading = Title(Label(tab, Center, new Vector2(0, 2), new Vector2(560, 84), title, 50, new Color(0.55f, 0.94f, 1f), TextAnchor.MiddleCenter, true));
            var glow = heading.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(cyan.r, cyan.g, cyan.b, 0.25f);
            glow.effectDistance = new Vector2(1.5f, 1.5f);
            for (int i = 0; i < 24; i++)
                Image(Rect("Dot", root, Top, new Vector2(-138 + i * 12, -134), new Vector2(6, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            if (!withBack) return root;
            var backButton = AddChip(root, Vector2.one, new Vector2(-128, -50), new Vector2(180, 56), "BACK", "close", back ?? (() => CloseOverlay()), 24);
            // BACK không phải nút mặc định: Enter ở màn phụ phải đi tiếp, không quay lại (nút đầu tiên dựng sau đó được chọn).
            if (firstButton == backButton) firstButton = null;
            return root;
        }

        // ------------------------------------------------------------------------------------------------- Arc

        /// <summary>
        /// Màn Arc (Full tr. 20): cột DANH SÁCH ARC (thẻ tranh, nhãn ARC n, khóa ở góc), bảng giữa có lộ trình Level trên nền thành phố
        /// (mốc tròn, nhãn địa điểm có biểu tượng, LEVEL n và sao) cùng khung chi tiết Level có nút VÀO LEVEL, bảng phải là vật phẩm
        /// cốt truyện. Level chưa có trong bản dựng hiện khóa rõ ràng.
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

            var list = At("Arc list", root, 35, 184, 348, 1032);
            Plate(list, UiKit.Plate);
            Mono(Label(list, Top, new Vector2(0, -42), new Vector2(290, 40), "DANH SÁCH ARC", 25, cyan, TextAnchor.MiddleCenter, true));
            Button chosenArc = null;
            for (int i = 0; i < Campaign.Arcs.Length; i++)
            {
                int index = i;
                var item = Campaign.Arcs[i];
                bool arcLocked = Campaign.Lock(i, game.StarsOf) != null, chosen = i == arcIndex;
                var size = new Vector2(266, 132);
                var rect = Rect($"ARC {item.number}", list, Top, new Vector2(0, -(84 + i * 152) - size.y * 0.5f), size);
                Image(rect, new Color(0.02f, 0.1f, 0.13f, 1)).raycastTarget = false;
                var thumb = ArtImage(rect, ArcArt(i), Center, Vector2.zero, size - Vector2.one * 6, arcLocked ? new Color(0.36f, 0.4f, 0.43f, 1) : Color.white, true);
                if (thumb != null) thumb.uvRect = new Rect(0.04f, 0.05f, 0.92f, 0.9f);
                else
                {
                    // Arc 5 chưa có tranh trong mockup. Dùng ký hiệu khoá cùng bộ icon của sảnh.
                    var seal = Rect("Arc seal", rect, Center, new Vector2(0, 6), new Vector2(246, 76));
                    Sprite(Stretched("Grid", seal), UiArt.Grid, new Color(0.1f, 0.75f, 0.86f, 0.18f));
                    Sprite(Rect("Halo", seal, Center, Vector2.zero, Vector2.one * 74), UiArt.Ring, new Color(0.12f, 0.46f, 0.52f));
                    Sprite(Rect("Core", seal, Center, Vector2.zero, Vector2.one * 56), UiArt.ThickRing, new Color(0.1f, 0.32f, 0.4f));
                    Sprite(Rect("Symbol", seal, Center, Vector2.zero, Vector2.one * 32), UiArt.Icon(arcLocked ? "lock" : "hex"), muted);
                }
                var frame = Image(Rect("Frame", rect, Center, Vector2.zero, size), Color.white);
                frame.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                Skin(button, frame, chosen ? UiKit.Style.FrameActive : UiKit.Style.Frame, size);
                if (chosen) chosenArc = button;
                button.onClick.AddListener(() =>
                {
                    arcIndex = index;
                    arcLevel = -1;
                    menuDirty = true;
                });
                var tag = Rect("Tag", rect, TopLeft, new Vector2(52, -22), new Vector2(84, 28));
                Kit(tag, UiKit.Style.Chip);
                Mono(Label(tag, Center, Vector2.zero, new Vector2(84, 26), $"ARC {item.number}", 16, ink, TextAnchor.MiddleCenter, true));
                if (arcLocked)
                {
                    var lockBadge = Rect("Lock", rect, Vector2.one, new Vector2(-22, -22), Vector2.one * 30);
                    Sprite(lockBadge, UiArt.Disc, new Color(0.02f, 0.08f, 0.1f, 0.9f));
                    Sprite(Stretched("Ring", lockBadge), UiArt.Ring, muted);
                    Sprite(Rect("Icon", lockBadge, Center, Vector2.zero, Vector2.one * 16), UiArt.Icon("lock"), ink);
                }
                Image(Rect("Shade", rect, new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(size.x - 6, 30)), new Color(0, 0.02f, 0.03f, 0.55f));
                Shade(Label(rect, new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(250, 28), item.name, 17, arcLocked ? muted : ink, TextAnchor.MiddleCenter, true));
            }

            var body = At("Arc body", root, 368, 184, 1271, 1032);
            Plate(body, UiKit.Plate);
            Mono(Label(body, TopLeft, new Vector2(440, -40), new Vector2(820, 40), $"ARC {arc.number} - {arc.name.ToUpperInvariant()}", 27, cyan, TextAnchor.MiddleLeft, true));
            Label(body, TopLeft, new Vector2(440, -70), new Vector2(820, 22), $"{arc.english}  ·  Thời lượng mỗi màn {arc.duration}", 16, muted);
            ArcRoute(body, nodes, playable);

            // Điều kiện mở Arc (3/4 tổng sao Arc trước) và tiến độ sao của Arc này.
            int stars = Campaign.Stars(arc, game.StarsOf);
            string unlock = arcIndex == 0 ? "Arc đầu tiên, luôn mở." : locked ?? $"Đã mở (đạt {Campaign.StarsToAdvance(Campaign.Arcs[arcIndex - 1])} sao ở Arc {arc.number - 1}).";
            Label(body, TopLeft, new Vector2(451, -496), new Vector2(862, 24), unlock, 17, locked != null ? orange : cyan);
            string progress = $"Sao của Arc: {stars}/{Campaign.MaxStars(arc)}";
            if (arcIndex < Campaign.Arcs.Length - 1) progress += $"  ·  cần {Campaign.StarsToAdvance(arc)} để mở Arc kế tiếp";
            Label(body, TopLeft, new Vector2(451, -522), new Vector2(862, 24), progress, 17, muted);

            // Khung chi tiết Level đang chọn.
            var node = nodes[arcLevel];
            var detail = At("Level detail", body, 20, 548, 882, 828);
            Plate(detail, UiKit.Inset);
            Fit(Mono(Label(detail, TopLeft, new Vector2(330, -40), new Vector2(620, 40), $"LEVEL {node.index + 1} · {node.name.ToUpperInvariant()}", 24, ink, TextAnchor.MiddleLeft, true)), 14);
            if (node.Playable)
            {
                var badge = Rect("Current", detail, Vector2.one, new Vector2(-96, -40), new Vector2(150, 40));
                Kit(badge, UiKit.Style.Field);
                Mono(Label(badge, Center, Vector2.zero, new Vector2(146, 36), "HIỆN TẠI", 19, cyan, TextAnchor.MiddleCenter, true));
            }
            // Lý do không vào được chỉ ghi một lần ở đây (điều kiện mở Arc đã nằm dưới lộ trình).
            bool canEnter = locked == null && node.Playable;
            string about = node.Playable && locked == null
                ? $"Mô tả ngắn: {Campaign.OfficeSummary}\nThời gian {MissionGuide.Clock(game.level.rules.timeLimit)}  ·  Sao tốt nhất {Stars(node.stars)}"
                : locked != null ? $"Arc {arc.number} đang khóa: mở Arc bằng sao của Arc trước (xem điều kiện phía trên)."
                : playable < 0 ? "Arc này chưa có màn chơi trong bản Office."
                : "Bản Office chỉ có màn 03. Chọn Văn phòng AETHER trên lộ trình để vào chơi.";
            var text = Label(detail, TopLeft, new Vector2(431, -104), new Vector2(822, 60), about, 18, canEnter ? muted : orange, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            Image(Rect("Line", detail, Top, new Vector2(0, -150), new Vector2(822, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            // Nút VÀO LEVEL luôn có như mockup tr. 20; khóa (không bấm được) khi Arc/Level chưa mở.
            var enter = AddButton(detail, new Vector2(0.5f, 0), new Vector2(150, 66), new Vector2(380, 84), "VÀO LEVEL", canEnter ? "play" : "lock", true, game.OpenBriefing);
            enter.interactable = canEnter;
            if (!canEnter && firstButton == enter) firstButton = null;

            BuildLorePanel(root, arc);
            // Arc khóa và không có tài liệu để bấm: focus thẻ Arc đang chọn để phím mũi tên vẫn chuyển được sang Arc khác.
            if (firstButton == null) firstButton = chosenArc;
        }

        /// <summary>Lộ trình Level (Full tr. 20): nền thành phố mờ, mốc tròn nối bằng đường đi lên dần, nhãn địa điểm có biểu tượng phía trên, LEVEL n và sao phía dưới.</summary>
        private void ArcRoute(RectTransform body, List<MenuPresenter.LevelNode> nodes, int playable)
        {
            var map = At("Route", body, 20, 92, 882, 476);
            Plate(map, UiKit.Inset);
            // Nền thành phố: các khối nhà mờ ở đáy (trang trí, không chứa chữ).
            var random = new System.Random(7 + arcIndex);
            for (float x = 10; x < 850; x += 22 + random.Next(0, 26))
            {
                float w = Mathf.Min(16 + random.Next(0, 30), 860 - x), h = 30 + random.Next(0, 110);
                var building = Rect("Building", map, new Vector2(0, 0), new Vector2(x + w * 0.5f, h * 0.5f + 2), new Vector2(w, h));
                Image(building, new Color(cyan.r, cyan.g, cyan.b, 0.07f));
                Image(Rect("Roof", building, new Vector2(0.5f, 1), Vector2.zero, new Vector2(w, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.3f));
                for (float wy = h - 12; wy > 10; wy -= 16)
                    if (random.Next(0, 3) == 0) Image(Rect("Window", building, new Vector2(0.5f, 0), new Vector2(0, wy), new Vector2(4, 4)), new Color(cyan.r, cyan.g, cyan.b, 0.35f));
            }
            int count = nodes.Count;
            var points = new Vector2[count];
            for (int i = 0; i < count; i++)
                points[i] = new Vector2(count > 1 ? -340 + 680f * i / (count - 1) : 0, -62 + (count > 1 ? 120f * i / (count - 1) : 0));
            for (int i = 1; i < count; i++)
            {
                Vector2 from = points[i - 1], to = points[i], mid = (from + to) * 0.5f;
                var line = Rect("Route", map, Center, mid, new Vector2((to - from).magnitude, 4));
                line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
                Image(line, new Color(cyan.r, cyan.g, cyan.b, nodes[i].Playable || nodes[i - 1].Playable ? 0.95f : 0.45f));
            }
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var info = nodes[i];
                bool chosen = i == arcLevel, here = i == playable;
                var dot = Rect($"Level {i + 1}", map, Center, points[i], Vector2.one * 70);
                if (here || chosen) Sprite(Rect("Glow", dot, Center, Vector2.zero, Vector2.one * 112), UiArt.Glow, new Color(cyan.r, cyan.g, cyan.b, 0.5f));
                var disc = Sprite(dot, UiArt.Disc, here ? new Color(0.03f, 0.25f, 0.3f, 1) : new Color(0.02f, 0.08f, 0.1f, 1));
                disc.raycastTarget = true;
                Sprite(Stretched("Ring", dot), UiArt.ThickRing, chosen ? gold : here ? cyan : new Color(0.5f, 0.6f, 0.65f, 0.6f));
                Mono(Label(dot, Center, Vector2.zero, Vector2.one * 66, info.Playable ? (i + 1).ToString() : "", 28, here ? ink : muted, TextAnchor.MiddleCenter, true));
                if (!info.Playable) Sprite(Rect("Lock", dot, Center, Vector2.zero, Vector2.one * 26), UiArt.Icon("lock"), muted);
                var button = dot.gameObject.AddComponent<Button>();
                button.targetGraphic = disc;
                button.colors = Colors(false);
                button.onClick.AddListener(() =>
                {
                    arcLevel = index;
                    menuDirty = true;
                });
                // Tên dài nhất ở Arc 5 cần ba dòng. Giữ đáy nhãn cách mép mốc tròn 10 px.
                float tagHeight = info.name.Length > 32 ? 58 : 48;
                var tag = Rect("Place", map, Center, points[i] + new Vector2(0, 45 + tagHeight * 0.5f), new Vector2(162, tagHeight));
                Kit(tag, UiKit.Style.Chip);
                Sprite(Rect("Pin", tag, new Vector2(0, 0.5f), new Vector2(17, 0), Vector2.one * 18), UiArt.Icon("pin"), here ? cyan : muted);
                var name = Label(tag, Center, new Vector2(10, 0), new Vector2(128, tagHeight - 8), info.name, 13, here ? ink : muted, TextAnchor.MiddleCenter);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.lineSpacing = 0.85f;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 9;
                name.resizeTextMaxSize = 13;
                var level = Rect("Level tag", map, Center, points[i] + new Vector2(0, -54), new Vector2(84, 22));
                Kit(level, UiKit.Style.Field);
                Mono(Label(level, Center, Vector2.zero, new Vector2(84, 20), $"LEVEL {i + 1}", 12, here ? cyan : muted, TextAnchor.MiddleCenter, true));
                Label(map, Center, points[i] + new Vector2(0, -78), new Vector2(150, 24), info.Playable ? Stars(info.stars) : "", 16, info.stars > 0 ? gold : muted, TextAnchor.MiddleCenter);
            }
        }

        private IEnumerable<DataPickup> LevelPickups()
        {
            foreach (var target in game.level.interactions)
                if (target is DataPickup pickup) yield return pickup;
        }

        private void BuildLorePanel(RectTransform root, Campaign.Arc arc)
        {
            var panel = At("Lore", root, 1291, 184, 1859, 1032);
            Plate(panel, UiKit.Plate);
            Mono(Label(panel, TopLeft, new Vector2(270, -42), new Vector2(500, 40), "VẬT PHẨM CỐT TRUYỆN", 25, cyan, TextAnchor.MiddleLeft, true));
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
                bool chosen = type == loreCategory;
                var size = new Vector2(532, 64);
                var rect = Rect(DataPickup.CategoryName(type), panel, Top, new Vector2(0, -114 - row++ * 76), size);
                var fill = Image(rect, Color.white);
                fill.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                Skin(button, fill, chosen ? UiKit.Style.OptionActive : UiKit.Style.Option, size);
                button.onClick.AddListener(() =>
                {
                    loreCategory = type;
                    menuDirty = true;
                });
                bool hasIcon = ArtImage(rect, LoreArt(type), new Vector2(0, 0.5f), new Vector2(40, 0), Vector2.one * 46, Color.white) != null;
                Mono(Label(rect, new Vector2(0, 0.5f), new Vector2(hasIcon ? 220 : 170, 0), new Vector2(hasIcon ? 290 : 310, 40), DataPickup.CategoryName(type), 21, chosen ? gold : ink));
                Mono(Label(rect, new Vector2(1, 0.5f), new Vector2(-60, 0), new Vector2(100, 40), $"{pair.Value.x}/{pair.Value.y}", 21, chosen ? gold : ink, TextAnchor.MiddleRight, true));
            }
            float y = -114 - row * 76 + 10;
            Mono(Label(panel, TopLeft, new Vector2(284, y), new Vector2(530, 30), $"Đã thu thập: {found}/{total} vật phẩm của Arc {arc.number}", 19, cyan));
            Image(Rect("Line", panel, Top, new Vector2(0, y - 30), new Vector2(530, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.6f));
            Mono(Label(panel, TopLeft, new Vector2(284, y - 64), new Vector2(530, 36), "CHI TIẾT VẬT PHẨM", 24, cyan, TextAnchor.MiddleLeft, true));
            var box = Rect("Detail", panel, Top, new Vector2(0, y - 204), new Vector2(532, 230));
            Plate(box, UiKit.Inset);
            var detail = counts[loreCategory];
            var lines = new List<string> { $"Đã nhặt {detail.x}/{detail.y}" };
            foreach (var pickup in LevelPickups())
                if (pickup.category == loreCategory && game.HasLore(pickup.dataId)) lines.Add("• " + pickup.EvidenceTitle);
            if (detail.x == 0) lines.Add(detail.y == 0 ? "Màn này không có loại vật phẩm này." : "Chưa nhặt được vật phẩm nào loại này.");
            lines.Add(DataPickup.CategoryPurpose(loreCategory));
            bool detailIcon = ArtImage(box, LoreArt(loreCategory), TopLeft, new Vector2(80, -80), Vector2.one * 120, Color.white) != null;
            Fit(Mono(Label(box, TopLeft, new Vector2(detailIcon ? 340 : 266, -34), new Vector2(detailIcon ? 360 : 500, 34), DataPickup.CategoryTitle(loreCategory), 22, ink, TextAnchor.MiddleLeft, true)), 14);
            var text = Label(box, TopLeft, new Vector2(detailIcon ? 340 : 266, -130), new Vector2(detailIcon ? 360 : 500, 150), string.Join("\n", lines), 16, muted, TextAnchor.UpperLeft);
            Fit(text, 14);
        }

        /// <summary>Chữ dài tự thu nhỏ (tối đa cỡ gốc, tối thiểu <paramref name="min"/>) để không tràn khung.</summary>
        private static Text Fit(Text text, int min)
        {
            text.resizeTextForBestFit = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = text.fontSize;
            return text;
        }

        /// <summary>Ảnh Arc (cắt từ mockup Arc); Arc 5 chưa có ảnh trong tài liệu.</summary>
        private static string ArcArt(int index) => index >= 0 && index < 4 ? $"arc_{index + 1}" : null;

        /// <summary>Ảnh theo mockup Arc và thẻ Access Key trong GDD 4.4.2, trang 48.</summary>
        private static string LoreArt(MissionDataType type) => type switch
        {
            MissionDataType.ResearchFile => "lore_research", MissionDataType.MemoryFragment => "lore_memory",
            MissionDataType.CloneId => "lore_clone", MissionDataType.DnaSample => "lore_dna",
            MissionDataType.AccessKey => "lore_access", _ => null
        };

        // ------------------------------------------------------------------------------------------------- Cửa hàng

        /// <summary>Vị trí theo mockup 1920×1080 (gốc trên trái, y hướng xuống) → khung thiết kế.</summary>
        private static RectTransform At(string name, RectTransform parent, float x0, float y0, float x1, float y1) =>
            Rect(name, parent, TopLeft, MockPosition(x0, y0, x1, y1), new Vector2(x1 - x0, y1 - y0));

        private static Vector2 MockPosition(float x0, float y0, float x1, float y1) => new((x0 + x1) * 0.5f, -(y0 + y1) * 0.5f);

        /// <summary>
        /// Cửa hàng · Nâng cấp kỹ năng (Full tr. 12): thẻ hồ sơ và TAY trên bệ bên trái, hai tab, bảng có ô tên kỹ năng với nhãn
        /// CẤP 1 → CẤP 2 và nút trước/sau, các dòng chỉ số (tên | giá trị trước ▶ sau) và nút NÂNG CẤP 400 xu. Đã chốt mua cả bậc
        /// bằng một nút nên nút mua gộp chiều cao các dòng thay vì một nút mỗi dòng.
        /// </summary>
        private void BuildShop()
        {
            var root = ScreenFrame("CỬA HÀNG");
            var tuning = game.level.player.tuning;
            CoinChip(root);
            Investigator(root);
            TabRow(root, new[] { "TRANG PHỤC", "NÂNG CẤP KỸ NĂNG" }, new[] { "shirt", "emp" }, shopTab, i => shopTab = i, 768, 452, 32, 152, 232);
            var panel = At("Panel", root, 594, 254, 1846, 951);
            Plate(panel, UiKit.Plate);
            if (shopTab == 0)
            {
                Costumes(panel);
                return;
            }
            shopSkill = (shopSkill + Available.Length) % Available.Length;
            var skill = Available[shopSkill];
            bool upgraded = game.IsUpgraded(skill), unlocked = game.IsUnlocked(skill);
            ArrowButton(At("<", panel, 107, 41, 204, 182), -1);
            var next = ArrowButton(At(">", panel, 1050, 41, 1147, 182), 1);
            var nameBox = At("Skill name", panel, 244, 34, 1012, 190);
            Kit(nameBox, UiKit.Style.Card);
            Mono(Label(nameBox, Top, new Vector2(0, -42), new Vector2(700, 44), SkillLabel(skill).ToUpperInvariant(), 32, unlocked ? ink : muted, TextAnchor.MiddleCenter, true));
            var pill = Rect("Level", nameBox, Top, new Vector2(0, -105), new Vector2(372, 58));
            Kit(pill, UiKit.Style.Field);
            Mono(Label(pill, Center, Vector2.zero, new Vector2(360, 48), upgraded ? "CẤP 2 · TỐI ĐA" : !unlocked ? "CHƯA MỞ KHÓA" : "CẤP 1 → CẤP 2", 26,
                upgraded ? gold : unlocked ? cyan : muted, TextAnchor.MiddleCenter, true));

            var stats = MenuPresenter.UpgradeStats(skill, tuning);
            float top = 277, rowHeight = stats.Length > 2 ? 96 : 112, gap = stats.Length > 2 ? 16 : 40;
            for (int i = 0; i < stats.Length; i++)
            {
                float y = top + i * (rowHeight + gap);
                var nameCell = At(stats[i].name, panel, 97, y, 412, y + rowHeight);
                Plate(nameCell, UiKit.Inset);
                Sprite(Rect("Icon", nameCell, new Vector2(0, 0.5f), new Vector2(40, 0), Vector2.one * 32), UiArt.Icon(StatIcon(stats[i].name)), ink);
                var statName = Mono(Label(nameCell, new Vector2(0, 0.5f), new Vector2(190, 0), new Vector2(236, rowHeight - 10), stats[i].name.ToUpperInvariant(), 21, ink, TextAnchor.MiddleLeft, true));
                statName.horizontalOverflow = HorizontalWrapMode.Wrap;
                var valueCell = At("Values", panel, 412, y, 859, y + rowHeight);
                Plate(valueCell, UiKit.Inset);
                Mono(Label(valueCell, Center, new Vector2(-112, 0), new Vector2(190, 50), stats[i].from, 27, upgraded ? muted : cyan, TextAnchor.MiddleRight, true));
                Sprite(Rect("Arrow", valueCell, Center, Vector2.zero, Vector2.one * 20), UiArt.Icon("play"), cyan);
                Mono(Label(valueCell, Center, new Vector2(112, 0), new Vector2(190, 50), stats[i].to, 27, upgraded ? gold : cyan, TextAnchor.MiddleLeft, true));
            }
            float bottom = top + stats.Length * rowHeight + (stats.Length - 1) * gap;
            string blocker = game.UpgradeBlocker(skill);
            var buy = AddButton(panel, TopLeft, MockPosition(871, top, 1158, bottom), new Vector2(287, bottom - top),
                upgraded ? "ĐÃ NÂNG CẤP" : $"NÂNG CẤP · {tuning.upgradePrice} xu", null, !upgraded, () =>
                {
                    // Chỉ báo "đã nâng cấp" khi hồ sơ đã ghi xuống đĩa; ghi lỗi thì giao dịch được hoàn lại và báo lỗi.
                    bool bought = game.BuyUpgrade(skill, out var error);
                    shopNotice = bought ? $"Đã nâng cấp {SkillLabel(skill)} và lưu hồ sơ." : error;
                    shopNoticeError = !bought;
                    menuDirty = true;
                });
            var buyLabel = buy.GetComponentInChildren<Text>();
            buyLabel.supportRichText = true;
            buyLabel.text = upgraded ? "ĐÃ NÂNG CẤP\n<size=20>CẤP TỐI ĐA</size>" : $"NÂNG CẤP\n<size=22>{tuning.upgradePrice} xu</size>";
            buyLabel.lineSpacing = 1.1f;
            SetInteractable(buy, blocker == null);
            // Nền nút khóa đã chuyển sang xám. Giữ giá và trạng thái nâng cấp đủ sáng để đọc.
            if (blocker != null) buyLabel.color = ink;
            string note = shopNotice ?? (blocker != null && !upgraded ? blocker
                : upgraded ? "Thông số cấp 2 đang được dùng trong màn chơi." : "Mua một lần, nâng cả bậc và áp dụng ngay cho các lượt sau.");
            bool warn = shopNotice != null ? shopNoticeError : blocker != null && !upgraded;
            Label(panel, Top, new Vector2(0, -(bottom + 44)), new Vector2(1100, 30), note, 20, warn ? orange : shopNotice != null ? gold : muted, TextAnchor.MiddleCenter);
            eventSystem.SetSelectedGameObject((blocker == null ? buy : next).gameObject);
            firstButton = null;
        }

        private static string StatIcon(string stat) =>
            stat.StartsWith("Hồi") ? "retry" : stat.StartsWith("Thời gian") ? "timer" : stat.StartsWith("Phạm vi") ? "sensor" : stat.StartsWith("Khoảng") ? "dash" : "run";

        /// <summary>Nút trước/sau (Full tr. 12): khung vát cao, mũi tên lớn.</summary>
        private Button ArrowButton(RectTransform rect, int step)
        {
            var fill = Image(rect, Color.white);
            fill.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            Skin(button, fill, UiKit.Style.Card, rect.sizeDelta);
            var icon = Rect("Icon", rect, Center, Vector2.zero, Vector2.one * 46);
            Sprite(icon, UiArt.Icon("chevron-down"), ink);
            icon.localRotation = Quaternion.Euler(0, 0, step < 0 ? -90 : 90);
            button.onClick.AddListener(() => StepSkill(step));
            return button;
        }

        private void StepSkill(int step)
        {
            shopSkill = (shopSkill + step + Available.Length) % Available.Length;
            shopNotice = null;
            menuDirty = true;
        }

        private void CoinChip(RectTransform root)
        {
            var coins = InfoChip(root, TopLeft, new Vector2(1559, -54), new Vector2(194, 54));
            if (ArtImage(coins, "coin_star", new Vector2(0, 0.5f), new Vector2(30, 0), Vector2.one * 34, Color.white) == null)
                Sprite(Rect("Icon", coins, new Vector2(0, 0.5f), new Vector2(30, 0), Vector2.one * 30), UiArt.Icon("coins"), gold);
            Label(coins, new Vector2(0, 0.5f), new Vector2(116, 0), new Vector2(130, 40), $"{Money(game.Coins)} xu", 24, ink, TextAnchor.MiddleLeft, true);
        }

        /// <summary>Thẻ hồ sơ và TAY trên bệ (ảnh tách nền, không có khung chữ nhật) ở bên trái Cửa hàng/Túi đồ (Full tr. 12, 29).</summary>
        private void Investigator(RectTransform root)
        {
            var card = At("Profile", root, 61, 121, 394, 228);
            Kit(card, UiKit.Style.Card);
            var picture = Rect("Picture", card, new Vector2(0, 0.5f), new Vector2(60, 0), Vector2.one * 84);
            Image(picture, new Color(0.92f, 0.95f, 0.9f, 1));
            if (ArtImage(picture, "avatar_guest", Center, Vector2.zero, Vector2.one * 80, Color.white, true) == null)
                Sprite(Rect("Icon", picture, Center, Vector2.zero, Vector2.one * 50), UiArt.Icon("decoy"), muted);
            Mono(Label(card, new Vector2(0, 0.5f), new Vector2(222, 16), new Vector2(200, 46), "Khách", 36, new Color(0.55f, 0.94f, 1f), TextAnchor.MiddleLeft, true));
            Mono(Label(card, new Vector2(0, 0.5f), new Vector2(222, -24), new Vector2(200, 28), "Điều tra viên", 19, cyan, TextAnchor.MiddleLeft, true));
            var stage = At("TAY", root, 72, 236, 580, 971);
            if (ArtImage(stage, "tay_pedestal", Center, Vector2.zero, stage.sizeDelta, Color.white) == null)
                ArtImage(stage, "tay_stage", Center, Vector2.zero, stage.sizeDelta, Color.white);
        }

        /// <summary>Trang phục (Full tr. 11–12): bộ mặc định đang mặc; các bộ khác hiện khóa (đã chốt: chưa bán trang phục).</summary>
        private void Costumes(RectTransform panel)
        {
            Mono(Label(panel, TopLeft, new Vector2(330, -58), new Vector2(600, 40), "TRANG PHỤC", 30, cyan, TextAnchor.MiddleLeft, true));
            Image(Rect("Line", panel, TopLeft, new Vector2(470, -103), new Vector2(870, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            string[] names = { "Điều tra viên", "Bóng đêm", "Kỹ thuật viên" };
            for (int i = 0; i < names.Length; i++)
            {
                bool owned = i == 0;
                var tile = At(names[i], panel, 60 + i * 390, 150, 420 + i * 390, 560);
                Kit(tile, owned ? UiKit.Style.CardActive : UiKit.Style.Card);
                if (owned) ArtImage(tile, "tay_pedestal", Top, new Vector2(0, -150), new Vector2(240, 250), Color.white);
                else
                {
                    Sprite(Rect("Lock", tile, Top, new Vector2(0, -140), Vector2.one * 64), UiArt.Icon("lock"), muted);
                    Mono(Label(tile, Top, new Vector2(0, -200), new Vector2(320, 30), "SẮP CÓ", 22, muted, TextAnchor.MiddleCenter, true));
                }
                Mono(Label(tile, new Vector2(0.5f, 0), new Vector2(0, 98), new Vector2(330, 40), names[i], 25, owned ? ink : muted, TextAnchor.MiddleCenter, true));
                var badge = Rect("State", tile, new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(250, 46));
                Kit(badge, UiKit.Style.Field);
                Mono(Label(badge, Center, Vector2.zero, new Vector2(240, 40), owned ? "ĐANG MẶC" : "CHƯA MỞ", 20, owned ? gold : muted, TextAnchor.MiddleCenter, true));
            }
            Label(panel, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(1100, 30), "Trang phục chỉ thay đổi ngoại hình, không ảnh hưởng chỉ số.", 20, muted, TextAnchor.MiddleCenter);
        }

        /// <summary>
        /// Hàng tab (Full tr. 12/29) theo tọa độ mockup; tab đang chọn tô cam và nhận focus bàn phím nếu nội dung tab không có nút
        /// nào (Trang phục, Kỹ năng ở Túi đồ), để phím mũi tên luôn đi được.
        /// </summary>
        private void TabRow(RectTransform root, string[] names, string[] icons, int selected, System.Action<int> pick, float x0, float width, float gap, float y0, float y1)
        {
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                float left = x0 + i * (width + gap);
                var tab = AddTab(root, TopLeft, MockPosition(left, y0, left + width, y1), new Vector2(width, y1 - y0), names[i], icons[i], i == selected, () =>
                {
                    pick(index);
                    menuDirty = true;
                });
                if (i == selected && firstButton == null) firstButton = tab;
            }
        }

        // ------------------------------------------------------------------------------------------------- Túi đồ

        /// <summary>
        /// Túi đồ (Full tr. 29): ba tab; tab Kỹ năng là danh sách "Kỹ năng đã mở khóa" (tranh xiên, tên, mô tả) và cột "Thẻ nâng cấp"
        /// (tranh thẻ, chỉ số cấp 2, huy hiệu số thẻ đang có); tab Vật phẩm là lưới ô vật phẩm, chọn ô để xem tác dụng.
        /// </summary>
        private void BuildBag()
        {
            var root = ScreenFrame("TÚI ĐỒ");
            var tuning = game.level.player.tuning;
            Investigator(root);
            TabRow(root, new[] { "TRANG PHỤC", "KỸ NĂNG", "VẬT PHẨM" }, new[] { "shirt", "emp", "bag" }, bagTab, i => bagTab = i, 614, 358, 36, 174, 255);
            var panel = At("Panel", root, 614, 271, 1867, 972);
            Plate(panel, UiKit.Plate);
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
            Mono(Label(panel, TopLeft, new Vector2(336, -58), new Vector2(600, 40), "KỸ NĂNG ĐÃ MỞ KHÓA", 30, cyan, TextAnchor.MiddleLeft, true));
            Image(Rect("Line", panel, TopLeft, new Vector2(471, -103), new Vector2(870, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            for (int i = 0; i < Available.Length; i++)
            {
                var skill = Available[i];
                bool unlocked = game.IsUnlocked(skill), upgraded = game.IsUpgraded(skill);
                var row = At(SkillLabel(skill), panel, 36, 143 + i * 188, 867, 295 + i * 188);
                Image(row, new Color(0.01f, 0.06f, 0.08f, 0.85f));
                var art = ArtImage(row, SkillArt(skill), new Vector2(0, 0.5f), new Vector2(158, 0), new Vector2(304, 144), unlocked ? Color.white : new Color(0.28f, 0.33f, 0.36f, 1));
                if (art == null || !unlocked)
                    Sprite(Rect("Icon", row, new Vector2(0, 0.5f), new Vector2(150, 0), Vector2.one * (unlocked ? 84 : 44)), UiArt.Icon(unlocked ? SkillIcon(skill) : "lock"), unlocked ? cyan : ink);
                Image(Stretched("Frame", row), Color.white).sprite = UiKit.Get(upgraded ? UiKit.Style.FrameActive : UiKit.Style.Frame, row.sizeDelta);
                Mono(Label(row, TopLeft, new Vector2(560, -42), new Vector2(400, 40), SkillLabel(skill).ToUpperInvariant(), 30, unlocked ? new Color(0.55f, 0.94f, 1f) : muted, TextAnchor.MiddleLeft, true));
                Mono(Label(row, Vector2.one, new Vector2(-110, -26), new Vector2(200, 26), MenuPresenter.SkillState(unlocked, upgraded, skill), 15,
                    upgraded ? gold : unlocked ? cyan : muted, TextAnchor.MiddleRight, true)).horizontalOverflow = HorizontalWrapMode.Wrap;
                Mono(Label(row, TopLeft, new Vector2(600, -84), new Vector2(480, 26), MenuPresenter.SkillBlurb(skill), 17, muted));
                var effect = Label(row, TopLeft, new Vector2(600, -122), new Vector2(480, 44), MenuPresenter.SkillDescription(skill, tuning, upgraded), 16, ink, TextAnchor.UpperLeft);
                effect.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            // Cột thẻ nâng cấp: một thẻ mỗi kỹ năng (mua cả bậc ở Cửa hàng); huy hiệu là số thẻ đang có.
            var cards = At("Cards", panel, 921, 26, 1222, 672);
            Plate(cards, UiKit.Inset);
            Mono(Label(cards, Top, new Vector2(0, -38), new Vector2(280, 34), "THẺ NÂNG CẤP", 22, ink, TextAnchor.MiddleCenter, true));
            Image(Rect("Line", cards, Top, new Vector2(0, -66), new Vector2(250, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            for (int i = 0; i < Available.Length; i++)
            {
                var skill = Available[i];
                bool unlocked = game.IsUnlocked(skill), upgraded = game.IsUpgraded(skill);
                var card = At("Card " + SkillLabel(skill), cards, 18, 97 + i * 125, 275, 200 + i * 125);
                Kit(card, upgraded ? UiKit.Style.CardActive : UiKit.Style.Card);
                var picture = ArtImage(card, "card_" + SkillArt(skill)?.Substring(6), new Vector2(0, 0.5f), new Vector2(52, 0), new Vector2(84, 90), unlocked ? Color.white : new Color(0.3f, 0.34f, 0.37f, 1));
                if (picture == null) Sprite(Rect("Icon", card, new Vector2(0, 0.5f), new Vector2(52, 0), Vector2.one * 50), UiArt.Icon(SkillIcon(skill)), cyan);
                Mono(Label(card, TopLeft, new Vector2(176, -30), new Vector2(150, 28), $"Thẻ {SkillLabel(skill).ToLowerInvariant()}", 16, unlocked ? ink : muted, TextAnchor.MiddleLeft, true));
                var stat = MenuPresenter.UpgradeStats(skill, tuning)[0];
                Sprite(Rect("Stat icon", card, TopLeft, new Vector2(116, -64), Vector2.one * 20), UiArt.Icon(StatIcon(stat.name)), ink);
                Mono(Label(card, TopLeft, new Vector2(198, -64), new Vector2(120, 26), stat.to, 18, upgraded ? gold : cyan, TextAnchor.MiddleLeft, true));
                var badge = Rect("Count", card, new Vector2(1, 0), new Vector2(-6, 6), Vector2.one * 34);
                Sprite(badge, UiArt.Disc, new Color(0.02f, 0.1f, 0.13f, 1));
                Sprite(Stretched("Ring", badge), UiArt.Ring, upgraded ? gold : new Color(cyan.r, cyan.g, cyan.b, 0.7f));
                Mono(Label(badge, Center, Vector2.zero, Vector2.one * 34, upgraded ? "x1" : "x0", 15, upgraded ? gold : muted, TextAnchor.MiddleCenter, true));
            }
            Label(cards, new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(270, 40), $"Mua thẻ ở Cửa hàng · {tuning.upgradePrice} xu", 15, muted, TextAnchor.MiddleCenter);
        }

        /// <summary>
        /// Tranh vật phẩm theo Túi đồ mockup (UI tr. 16): đèn pin, bom khói, bom choáng, bẫy EMP, giáp. Mồi nhử không có
        /// tranh trong mockup nên dùng biểu tượng vẽ sẵn.
        /// </summary>
        private static string ItemArt(string icon) => icon switch
        {
            "emp" => "item_emp", "stun" => "item_stun", "smoke" => "item_smoke", "armor" => "item_armor", "scanner" => "item_flash", _ => null
        };

        private void BagItems(RectTransform panel, PlayerTuning tuning)
        {
            Mono(Label(panel, TopLeft, new Vector2(336, -58), new Vector2(600, 40), "VẬT PHẨM TỰ THÂN", 30, cyan, TextAnchor.MiddleLeft, true));
            Label(panel, TopLeft, new Vector2(920, -60), new Vector2(560, 30), "Nhặt trong màn, mất khi kết thúc lượt.", 19, muted);
            Image(Rect("Line", panel, TopLeft, new Vector2(626, -103), new Vector2(1180, 2)), new Color(cyan.r, cyan.g, cyan.b, 0.5f));
            var items = MenuPresenter.BagItems(tuning);
            bagItem = Mathf.Clamp(bagItem, 0, items.Count - 1);
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                var entry = items[i];
                bool chosen = i == bagItem;
                var size = new Vector2(380, 170);
                var tile = Rect(entry.name, panel, Top, new Vector2((i % 3 - 1) * 400, -220 - i / 3 * 190), size);
                var fill = Image(tile, Color.white);
                fill.raycastTarget = true;
                var button = tile.gameObject.AddComponent<Button>();
                Skin(button, fill, chosen ? UiKit.Style.CardActive : UiKit.Style.Card, size);
                if (ArtImage(tile, ItemArt(entry.icon), Center, new Vector2(0, 22), new Vector2(240, 104), Color.white) == null)
                    Sprite(Rect("Icon", tile, Center, new Vector2(0, 22), Vector2.one * 76), UiArt.Icon(entry.icon), ItemColor(entry.icon));
                // Tên nằm trong nhãn viền như ô vật phẩm của mockup (UI tr. 16).
                var tag = Rect("Name tag", tile, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(300, 34));
                Plate(tag, chosen ? UiKit.InsetGold : UiKit.InsetSolid);
                Mono(Label(tag, Center, Vector2.zero, new Vector2(290, 32), entry.name, 20, chosen ? gold : ink, TextAnchor.MiddleCenter, true));
                button.onClick.AddListener(() =>
                {
                    bagItem = index;
                    menuDirty = true;
                });
                if (chosen) firstButton = button;
            }
            var detail = Rect("Detail", panel, new Vector2(0.5f, 0), new Vector2(0, 96), new Vector2(1180, 130));
            Plate(detail, UiKit.InsetGold);
            Mono(Label(detail, TopLeft, new Vector2(250, -32), new Vector2(460, 32), items[bagItem].name.ToUpperInvariant(), 22, gold, TextAnchor.MiddleLeft, true));
            var info = Label(detail, TopLeft, new Vector2(590, -84), new Vector2(1140, 60), items[bagItem].effect, 18, ink, TextAnchor.UpperLeft);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            Label(panel, new Vector2(0.5f, 0), new Vector2(0, 17), new Vector2(1200, 20),
                $"Vật phẩm cốt truyện đã nhặt: {game.LoreCount} — xem ở màn Arc.", 15, cyan, TextAnchor.MiddleCenter);
        }

        /// <summary>Màu biểu tượng vật phẩm (Full tr. 9: vật phẩm có màu riêng thay vì trắng).</summary>
        private static Color ItemColor(string icon) => icon switch
        {
            "emp" => new Color(0.35f, 0.85f, 1f), "stun" => new Color(1f, 0.85f, 0.3f), "decoy" => new Color(0.75f, 0.55f, 1f),
            "smoke" => new Color(0.7f, 0.82f, 0.88f), "armor" => new Color(0.4f, 1f, 0.6f), "scanner" => new Color(0.3f, 0.95f, 0.95f), _ => Color.white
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

        /// <summary>Tính năng cần máy chủ (Diễn đàn, Hòm thư): báo ngắn gọn là chưa khả dụng, không giả lập dữ liệu.</summary>
        private void BuildService()
        {
            var card = Card(new Vector2(1000, 480), serviceTitle ?? "DỊCH VỤ", orange, 420, 30);
            Sprite(Rect("Warning", card, Top, new Vector2(0, -140), Vector2.one * 80), UiArt.Icon("warning"), orange);
            var text = Label(card, Top, new Vector2(0, -260), new Vector2(880, 120),
                "Tính năng này cần kết nối trực tuyến và chưa khả dụng. Bạn vẫn chơi bình thường; tiến trình được lưu trên máy này.", 22, ink, TextAnchor.MiddleCenter);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            AddButton(card, Top, new Vector2(0, -400), ButtonSize, "ĐÓNG", "close", true, () => CloseOverlay());
        }

        private void BuildQuit()
        {
            // Khung cyan như mockup (UI tr. 23); khung đỏ chỉ dành cho Game Over.
            var card = Card(new Vector2(1000, 440), "THOÁT GAME", cyan, 420, 30);
            var text = Label(card, Top, new Vector2(0, -180), new Vector2(880, 100), "Bạn có muốn thoát game và trở về màn hình máy tính không?", 24, ink, TextAnchor.MiddleCenter);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            AddButton(card, Top, new Vector2(-220, -340), ButtonSize, "Ở LẠI", "retry", true, () => CloseOverlay());
            AddButton(card, Top, new Vector2(220, -340), ButtonSize, "THOÁT GAME", "exit", false, game.Quit);
        }

        // ------------------------------------------------------------------------------------------------- Cài đặt

        private static string TabIcon(Overlay tab) => tab switch
        {
            Overlay.Audio => "volume", Overlay.Display => "monitor", Overlay.Graphics => "gear", Overlay.Controls => "keyboard", _ => "decoy"
        };

        private static string TabName(Overlay tab) => tab switch
        {
            Overlay.Audio => "ÂM THANH", Overlay.Display => "HIỂN THỊ", Overlay.Graphics => "ĐỒ HỌA", Overlay.Controls => "ĐIỀU KHIỂN", _ => "TÀI KHOẢN"
        };

        /// <summary>Cột tab bên trái Cài đặt ở sảnh (Full tr. 13): tab vát góc có vạch nghiêng, tab đang mở tô cam; đổi tab giữ thay đổi chưa áp dụng.</summary>
        private void SettingsTabColumn()
        {
            // Khung tiêu đề "CÀI ĐẶT" và thanh điều hướng dưới như mockup (Full tr. 13).
            ScreenFrame("CÀI ĐẶT", withBack: false);
            LobbyNav(true);
            var column = Rect("Tabs", menu, Center, new Vector2(-591, 13), new Vector2(495, 756));
            Plate(column, UiKit.Plate);
            for (int i = 0; i < SettingsTabs.Length; i++)
            {
                var tab = SettingsTabs[i];
                var button = AddTab(column, Top, new Vector2(0, -114 - i * 105), new Vector2(357, 81), TabName(tab), TabIcon(tab), tab == overlay, () =>
                {
                    overlay = tab;
                    menuDirty = true;
                });
                if (tab == overlay) firstButton = button;
            }
            AddTab(column, Top, new Vector2(0, -114 - SettingsTabs.Length * 105), new Vector2(357, 81), "THOÁT", "exit", false, () =>
            {
                returnTo = overlay;
                OpenScreen(Overlay.Quit);
            });
        }

        private void SliderRow(RectTransform panel, float y, string name, float value, System.Action<float> changed)
        {
            Mono(Label(panel, TopLeft, new Vector2(243, y), new Vector2(400, 40), name, 26, ink));
            var text = Mono(Label(panel, TopLeft, new Vector2(1047, y), new Vector2(90, 36), Percent(value), 22, ink));
            AddSlider(panel, new Vector2(670, y), 616, 0, 1, value, v =>
            {
                changed(v);
                text.text = Percent(v);
            });
            Separator(panel, y - 52, 43, 1137);
        }

        private void BuildAudio()
        {
            var panel = SettingsPanel("volume", "Âm thanh");
            SliderRow(panel, -140, "Âm thanh tổng", pending.master, v => pending.master = v);
            SliderRow(panel, -243, "Nhạc nền", pending.music, v => pending.music = v);
            SliderRow(panel, -348, "Hiệu ứng", pending.effects, v => pending.effects = v);
            SliderRow(panel, -445, "Lời thoại", pending.voice, v => pending.voice = v);
            Sprite(Rect("Mute icon", panel, TopLeft, new Vector2(62, -556), Vector2.one * 34), UiArt.Icon("mute"), ink);
            Mono(Label(panel, TopLeft, new Vector2(290, -556), new Vector2(400, 40), "Tắt tiếng", 26, ink));
            AddSwitch(panel, -556, () => pending.mute, () => pending.mute = !pending.mute);
            Separator(panel, -612, 43, 1137);
            SettingsFooter(panel, GameSettings.Section.Audio);
        }

        private void BuildGraphics()
        {
            var panel = SettingsPanel("gear", "Đồ họa");
            float[] rows = { -140, -243, -348, -445, -556 };
            string[] names = { "Chất lượng tổng thể", "Chất lượng bề mặt", "Chất lượng bóng đổ", "Khử răng cưa", "Làm mờ chuyển động" };
            for (int i = 0; i < rows.Length; i++)
            {
                Mono(Label(panel, TopLeft, new Vector2(243, rows[i]), new Vector2(400, 40), names[i], 24, ink));
                Separator(panel, rows[i] - 52, 43, 1137);
            }
            // Các dòng chất lượng dùng chung danh sách Cao / Trung bình / Thấp (UI Design Full tr. 53).
            AddDropdown(panel, new Vector2(875, rows[0]), "Chất lượng tổng thể", GameSettings.Levels, () => pending.quality, i => pending.quality = i);
            AddDropdown(panel, new Vector2(875, rows[1]), "Chất lượng bề mặt", GameSettings.Levels, () => pending.textures, i => pending.textures = i);
            AddDropdown(panel, new Vector2(875, rows[2]), "Chất lượng bóng đổ", GameSettings.Levels, () => pending.shadows, i => pending.shadows = i);
            AddDropdown(panel, new Vector2(875, rows[3]), "Khử răng cưa", GameSettings.AntialiasingNames, () => pending.antialiasing, i => pending.antialiasing = i);
            AddSwitch(panel, rows[4], () => pending.motionBlur, () => pending.motionBlur = !pending.motionBlur);
#if UNITY_EDITOR
            Label(panel, TopLeft, new Vector2(592, -628), new Vector2(1100, 24), "Trong Editor, Chất lượng tổng thể và bề mặt chỉ được lưu; áp dụng khi chạy bản build.", 15, muted, TextAnchor.MiddleCenter);
#endif
            SettingsFooter(panel, GameSettings.Section.Graphics);
        }

        private void BuildAccount()
        {
            var panel = SettingsPanel("decoy", "Tài khoản");
            Avatar(panel, TopLeft, new Vector2(110, -190), 92);
            Mono(Label(panel, TopLeft, new Vector2(420, -168), new Vector2(500, 40), "Khách", 30, ink, TextAnchor.MiddleLeft, true));
            Label(panel, TopLeft, new Vector2(420, -208), new Vector2(500, 30), "Hồ sơ lưu trên máy này", 19, muted);
            Separator(panel, -262, 43, 1137);
            Mono(Label(panel, TopLeft, new Vector2(243, -312), new Vector2(400, 36), "Tiến trình", 24, ink));
            Label(panel, TopLeft, new Vector2(825, -312), new Vector2(620, 36),
                $"{Money(game.Coins)} xu  ·  {game.CompletedLevels} màn đã qua  ·  {game.LoreCount} vật phẩm cốt truyện", 20, cyan);
            Separator(panel, -362, 43, 1137);
            var password = AddButton(panel, TopLeft, new Vector2(300, -440), new Vector2(515, 81), "ĐỔI MẬT KHẨU", "lock", false, () => { });
            var logout = AddButton(panel, TopLeft, new Vector2(852, -440), new Vector2(517, 81), "ĐĂNG XUẤT", "exit", false, () => { });
            SetInteractable(password, false);
            SetInteractable(logout, false);
            var note = Label(panel, TopLeft, new Vector2(590, -548), new Vector2(1060, 60),
                "Đăng nhập trực tuyến chưa khả dụng. Xu, sao, nâng cấp và vật phẩm cốt truyện được lưu trên máy này.", 19, muted, TextAnchor.MiddleCenter);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        /// <summary>Khôi phục mặc định riêng tab này (<see cref="GameSettings.ResetSection"/>) và Áp dụng.</summary>
        private void SettingsFooter(RectTransform panel, GameSettings.Section section)
        {
            AddButton(panel, TopLeft, new Vector2(300, -688), new Vector2(515, 81), "KHÔI PHỤC MẶC ĐỊNH", "retry", false, () =>
            {
                pending = GameSettings.ResetSection(pending, section);
                menuDirty = true;
            });
            AddButton(panel, TopLeft, new Vector2(852, -688), new Vector2(517, 81), "ÁP DỤNG", "check", false, ApplyPending);
        }
    }
}
