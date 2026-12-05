using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProjectEcho.Tests
{
    /// <summary>Đi qua menu thật của scene Office bằng các nút uGUI: Sảnh → Arc → Cửa hàng → Túi đồ → Cài đặt → dịch vụ → vào chơi → tạm dừng → sảnh.</summary>
    public sealed class MenuFlowPlayTests
    {
        private const string Scene = "Office_Level01";
        private string saveDirectory;
        private GameManager game;

        [UnitySetUp] public IEnumerator SetUp()
        {
            yield return SceneManager.LoadSceneAsync(Scene, LoadSceneMode.Single);
            yield return null;
            game = Object.FindFirstObjectByType<GameManager>();
            Assert.That(game, Is.Not.Null);
            // Hồ sơ tạm để không đụng hồ sơ thật của máy.
            saveDirectory = Path.Combine(Application.temporaryCachePath, "echo-menu-" + Guid.NewGuid());
            game.LoadProfile(new SaveSystem(saveDirectory));
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            var empty = SceneManager.CreateScene("Menu flow cleanup " + Guid.NewGuid());
            SceneManager.SetActiveScene(empty);
            var office = SceneManager.GetSceneByName(Scene);
            if (office.isLoaded) yield return SceneManager.UnloadSceneAsync(office);
            if (Directory.Exists(saveDirectory)) Directory.Delete(saveDirectory, true);
        }

        private static Button Find(string name)
        {
            foreach (var button in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (button.name == name && button.isActiveAndEnabled) return button;
            return null;
        }

        private static IEnumerator Click(string name)
        {
            var button = Find(name);
            Assert.That(button, Is.Not.Null, $"Không thấy nút \"{name}\".");
            Assert.That(button.interactable, Is.True, $"Nút \"{name}\" đang khóa.");
            button.onClick.Invoke();
            yield return null;
            yield return null;
        }

        private static bool Has(string name) => Find(name) != null;

        private static bool HasNode(string name)
        {
            foreach (var rect in Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None))
                if (rect.name == name && rect.gameObject.activeInHierarchy) return true;
            return false;
        }

        [UnityTest] public IEnumerator LobbyScreensAreWiredToRealLogic()
        {
            yield return null;
            Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(HasNode("Lobby art"), Is.True, "Ảnh sảnh từ mockup được nạp từ Resources.");
            foreach (var name in new[] { "BẮT ĐẦU CHƠI", "ĐỔI ARC", "Cửa hàng", "Túi đồ", "Sảnh chính", "Diễn đàn", "Hướng dẫn chơi", "Hòm thư", "Cài đặt" })
                Assert.That(Has(name), Is.True, name);

            // Arc: Arc 1 vào được Level, Arc 2–5 khóa (chưa có nội dung).
            yield return Click("ĐỔI ARC");
            Assert.That(Has("VÀO LEVEL"), Is.True);
            yield return Click("ARC 3");
            Assert.That(Has("VÀO LEVEL"), Is.False, "Arc chưa có Level thì không có nút vào.");
            yield return Click("ARC 1");
            yield return Click("BACK");
            Assert.That(Has("BẮT ĐẦU CHƠI"), Is.True);

            // Cửa hàng: hồ sơ mới 0 xu nên nút nâng cấp khóa.
            yield return Click("Cửa hàng");
            yield return Click("NÂNG CẤP KỸ NĂNG");
            var buy = Find($"NÂNG CẤP · {game.level.player.tuning.upgradePrice} xu");
            Assert.That(buy, Is.Not.Null);
            Assert.That(buy.interactable, Is.False);
            yield return Click(">");
            yield return Click("TRANG PHỤC");
            yield return Click("BACK");

            yield return Click("Túi đồ");
            yield return Click("KỸ NĂNG");
            yield return Click("VẬT PHẨM");
            yield return Click("BACK");

            // Cài đặt: tab, hộp thoại Thoát quay lại đúng tab, ESC (BackOverride) về sảnh.
            yield return Click("Cài đặt");
            Assert.That(HasNode("Âm Thanh"), Is.True);
            yield return Click("ĐỒ HỌA");
            Assert.That(HasNode("Đồ Họa"), Is.True);
            yield return Click("TÀI KHOẢN");
            Assert.That(Find("ĐĂNG XUẤT").interactable, Is.False, "Chưa có dịch vụ tài khoản.");
            yield return Click("THOÁT");
            Assert.That(Has("THOÁT GAME"), Is.True);
            yield return Click("Ở LẠI");
            Assert.That(HasNode("Tài Khoản"), Is.True);
            Assert.That(game.BackOverride(), Is.True);
            yield return null;
            yield return null;
            Assert.That(Has("BẮT ĐẦU CHƠI"), Is.True);

            yield return Click("Diễn đàn");
            Assert.That(Has("ĐÓNG"), Is.True);
            yield return Click("ĐÓNG");
            yield return Click("Hướng dẫn chơi");
            yield return Click("ĐÃ HIỂU");

            // Vào chơi rồi tạm dừng, thoát về sảnh.
            yield return Click("BẮT ĐẦU CHƠI");
            Assert.That(game.State.Current, Is.EqualTo(GameState.Briefing));
            if (!game.CanStart)
            {
                // Scene có kỹ năng playtest đã mở: chọn và xác nhận như người chơi.
                foreach (var skill in new[] { Skill.BurstSprint, Skill.Dash, Skill.HunterSensor })
                    if (game.IsUnlocked(skill)) { game.Select(skill); break; }
                yield return null;
                yield return Click("XÁC NHẬN");
            }
            yield return Click("BẮT ĐẦU");
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            game.TogglePause();
            yield return null;
            yield return null;
            Assert.That(Has("TIẾP TỤC"), Is.True);
            yield return Click("THOÁT");
            Assert.That(game.State.Current, Is.EqualTo(GameState.MainMenu));
            Assert.That(Has("BẮT ĐẦU CHƠI"), Is.True);
        }
    }
}
