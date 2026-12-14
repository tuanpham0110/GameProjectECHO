using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectEcho.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectEcho.Tests
{
    /// <summary>
    /// Test hồi quy cho các lỗi đã sửa, phần không cần Play Mode: hồ sơ hỏng/IO lỗi/migration, Reset theo tab,
    /// khung menu ở mọi tỉ lệ, mở khóa kỹ năng theo Arc, bảng nâng cấp trên asset, ngưỡng mở Arc, hình học cửa, chữ ký clip.
    /// </summary>
    public sealed class RegressionTests
    {
        private string directory;
        private string ProfilePath => Path.Combine(directory, "echo-profile.json");

        [SetUp] public void SetUp() => directory = Path.Combine(Application.temporaryCachePath, "echo-regression-" + Guid.NewGuid());

        [TearDown] public void TearDown()
        {
            if (File.Exists(directory)) File.Delete(directory);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        private static SaveProfile ProfileWith(int coins, params string[] lore)
        {
            var profile = new SaveProfile { coins = coins };
            profile.lore.AddRange(lore);
            return profile;
        }

        // ------------------------------------------------------------------ Hồ sơ hỏng, IO lỗi, migration

#if UNITY_EDITOR_WIN
        [Test] public void ReleaseReadsLegacyBackupWithoutModifyingItOrReplacingAnExistingProfile()
        {
            string oldRoot = Path.Combine(directory, "DefaultCompany", "ProjectECHO");
            string newRoot = Path.Combine(directory, "NCL TAY Studio", "ProjectECHO");
            var old = new SaveSystem(oldRoot);
            Assert.That(old.Save(ProfileWith(250, "a")), Is.True);
            File.Move(Path.Combine(oldRoot, "echo-profile.json"), Path.Combine(oldRoot, "echo-profile.json.bak"));
            var release = SaveSystem.ForPlayer(newRoot);
            var profile = release.Load();
            Assert.That(profile.coins, Is.EqualTo(250));
            Assert.That(profile.lore, Is.EquivalentTo(new[] { "a" }));
            Assert.That(Directory.Exists(newRoot), Is.False);
            Assert.That(release.Save(ProfileWith(400)), Is.True);
            Assert.That(old.Load().coins, Is.EqualTo(250));
            Assert.That(SaveSystem.ForPlayer(newRoot).Load().coins, Is.EqualTo(400));
            File.WriteAllText(Path.Combine(newRoot, "echo-profile.json"), "{}");
            Assert.That(release.Load().coins, Is.Zero);
        }
#endif

        [Test] public void CorruptProfileFallsBackToTheBackupAndIsKeptAsideOnNextSave()
        {
            var save = new SaveSystem(directory);
            Assert.That(save.Save(ProfileWith(100, "a")), Is.True);
            Assert.That(save.Save(ProfileWith(250, "a", "b")), Is.True);
            Assert.That(File.Exists(ProfilePath + ".bak"), Is.True);

            File.WriteAllText(ProfilePath, "{ \"version\": 3, \"coins\": ");
            var loaded = new SaveSystem(directory).Load();
            Assert.That(loaded.coins, Is.EqualTo(100), "Hồ sơ chính hỏng thì đọc bản .bak.");
            Assert.That(loaded.lore, Is.EqualTo(new[] { "a" }));

            loaded.coins = 300;
            Assert.That(save.Save(loaded), Is.True);
            Assert.That(File.Exists(ProfilePath + ".unreadable"), Is.True, "Bản hỏng được cất riêng, không ghi đè lên .bak tốt.");
            Assert.That(new SaveSystem(directory).Load().coins, Is.EqualTo(300));
            Assert.That(JsonUtility.FromJson<SaveProfile>(File.ReadAllText(ProfilePath + ".bak")).coins, Is.EqualTo(100));
        }

        [Test] public void BothProfileAndBackupCorruptStartsAFreshProfileThatCanBeSaved()
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(ProfilePath, "not json");
            File.WriteAllText(ProfilePath + ".bak", "{ broken");
            var loaded = new SaveSystem(directory).Load();
            Assert.That(loaded.version, Is.EqualTo(SaveSystem.CurrentVersion));
            Assert.That(loaded.coins, Is.Zero);
            Assert.That(loaded.completed, Is.Empty);
            Assert.That(loaded.unlocked, Is.Empty);
            Assert.That(loaded.upgrades, Is.Empty);
            Assert.That(loaded.lore, Is.Empty);
            loaded.coins = 5;
            Assert.That(new SaveSystem(directory).Save(loaded), Is.True);
            Assert.That(new SaveSystem(directory).Load().coins, Is.EqualTo(5));
        }

        [Test] public void NewerVersionProfileIsNotOverwritten()
        {
            Directory.CreateDirectory(directory);
            string future = "{\"version\":" + (SaveSystem.CurrentVersion + 1) + ",\"coins\":999}";
            File.WriteAllText(ProfilePath, future);
            Assert.That(new SaveSystem(directory).Load().coins, Is.Zero);
            Assert.That(new SaveSystem(directory).Save(ProfileWith(7)), Is.True);
            Assert.That(File.ReadAllText(ProfilePath + ".unreadable"), Is.EqualTo(future));
        }

        [Test] public void UnwritableLocationReportsFailureWithoutLeftoversAndRecovers()
        {
            File.WriteAllText(directory, "a file where the profile folder should be");
            var save = new SaveSystem(directory);
            Assert.That(save.Save(ProfileWith(10, "x")), Is.False);
            File.Delete(directory);
            Assert.That(save.Save(ProfileWith(10, "x")), Is.True);
            Assert.That(save.Load().lore, Is.EqualTo(new[] { "x" }));
            Assert.That(File.Exists(ProfilePath + ".tmp"), Is.False);

            string blocker = ProfilePath + ".tmp";
            Directory.CreateDirectory(blocker);
            Assert.That(save.Save(ProfileWith(20, "x", "y")), Is.False);
            Assert.That(save.Load().coins, Is.EqualTo(10), "Ghi lỗi không làm hỏng hồ sơ đang có.");
            Directory.Delete(blocker);
            Assert.That(save.Save(ProfileWith(20, "x", "y")), Is.True);
            Assert.That(save.Load().coins, Is.EqualTo(20));
        }

        [TestCase(1, "{\"version\":1,\"completed\":[{\"id\":\"office-01\",\"bestRemaining\":400.0}],\"unlocked\":[1],\"lastSkill\":1}", 1, 0)]
        [TestCase(2, "{\"version\":2,\"completed\":[{\"id\":\"office-01\",\"bestRemaining\":400.0,\"bestStars\":2}],\"unlocked\":[1],\"lastSkill\":1,\"coins\":650}", 2, 650)]
        [TestCase(3, "{\"version\":3,\"completed\":[{\"id\":\"office-01\",\"bestRemaining\":400.0,\"bestStars\":3}],\"unlocked\":[1],\"lastSkill\":1,\"coins\":90,\"upgrades\":[1],\"lore\":[\"a\"]}", 3, 90)]
        public void EveryProfileVersionLoadsAsCurrentAndSurvivesARoundTrip(int version, string json, int stars, int coins)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(ProfilePath, json);
            var save = new SaveSystem(directory);
            var loaded = save.Load();
            Assert.That(loaded.version, Is.EqualTo(SaveSystem.CurrentVersion));
            Assert.That(loaded.completed.Single().bestStars, Is.EqualTo(stars));
            Assert.That(loaded.coins, Is.EqualTo(coins));
            Assert.That(loaded.unlocked, Is.EqualTo(new[] { (Skill)1 }));
            Assert.That(loaded.upgrades, Is.EqualTo(version < 3 ? Array.Empty<Skill>() : new[] { (Skill)1 }));
            Assert.That(loaded.lore, Is.EqualTo(version < 3 ? Array.Empty<string>() : new[] { "a" }));

            Assert.That(save.Save(loaded), Is.True);
            var again = save.Load();
            Assert.That(JsonUtility.ToJson(again), Is.EqualTo(JsonUtility.ToJson(loaded)), "Ghi lại rồi đọc không đổi dữ liệu.");
            Assert.That(JsonUtility.FromJson<SaveProfile>(File.ReadAllText(ProfilePath)).version, Is.EqualTo(SaveSystem.CurrentVersion));
        }

        // ------------------------------------------------------------------ Reset theo tab (mockup UI tr. 18–23)

        [Test] public void DisplayAndGraphicsDefaultsMatchSettingsMockups()
        {
            var defaults = GameSettings.Defaults;
            Assert.That(defaults.mode, Is.EqualTo(GameSettings.DisplayMode.Fullscreen));
            Assert.That(GameSettings.ModeName(defaults.mode), Is.EqualTo("TOÀN MÀN HÌNH"));
            Assert.That(GameSettings.AntialiasingNames[defaults.antialiasing], Is.EqualTo("NONE"));
        }

        [Test] public void HalfScreenUsesTheDisplayAndPreservesLegacyScreenModes()
        {
            var v = GameSettings.Defaults;
            v.width = 1280;
            v.height = 720;
            var display = new Vector2Int(1920, 1080);
            v.mode = GameSettings.DisplayMode.HalfScreen;
            Assert.That(GameSettings.ResolveDisplay(v, display), Is.EqualTo((FullScreenMode.Windowed, 960, 540)));
            foreach (var mode in new[] { FullScreenMode.Windowed, FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow })
            {
                v.mode = (GameSettings.DisplayMode)(int)mode;
                Assert.That(GameSettings.Modes, Does.Contain(v.mode));
                Assert.That(GameSettings.ResolveDisplay(v, display), Is.EqualTo((mode, 1280, 720)));
            }
        }

        [Test] public void ResetSectionRestoresOnlyTheFieldsOfThatTab()
        {
            var d = GameSettings.Defaults;
            var changed = new GameSettings.Values
            {
                sensitivity = 1.7f, brightness = 0.6f, uiScale = d.uiScale == GameSettings.UiScales.Length - 1 ? 0 : GameSettings.UiScales.Length - 1,
                mode = d.mode == GameSettings.DisplayMode.Windowed ? GameSettings.DisplayMode.Fullscreen : GameSettings.DisplayMode.Windowed,
                width = d.width + 1, height = d.height + 1,
                master = 0.1f, music = 0.2f, effects = 0.3f, voice = 0.4f, mute = !d.mute,
                quality = d.quality + 1, textures = d.textures + 1, shadows = d.shadows + 1, antialiasing = d.antialiasing + 1, motionBlur = !d.motionBlur
            };
            var display = GameSettings.ResetSection(changed, GameSettings.Section.Display);
            Assert.That((display.mode, display.width, display.height, display.brightness, display.uiScale),
                Is.EqualTo((d.mode, d.width, d.height, d.brightness, d.uiScale)));
            Assert.That((display.sensitivity, display.master, display.mute, display.quality, display.motionBlur),
                Is.EqualTo((changed.sensitivity, changed.master, changed.mute, changed.quality, changed.motionBlur)));

            var audio = GameSettings.ResetSection(changed, GameSettings.Section.Audio);
            Assert.That((audio.master, audio.music, audio.effects, audio.voice, audio.mute), Is.EqualTo((d.master, d.music, d.effects, d.voice, d.mute)));
            Assert.That((audio.uiScale, audio.brightness, audio.sensitivity, audio.quality), Is.EqualTo((changed.uiScale, changed.brightness, changed.sensitivity, changed.quality)));

            var graphics = GameSettings.ResetSection(changed, GameSettings.Section.Graphics);
            Assert.That((graphics.quality, graphics.textures, graphics.shadows, graphics.antialiasing, graphics.motionBlur),
                Is.EqualTo((d.quality, d.textures, d.shadows, d.antialiasing, d.motionBlur)));
            Assert.That((graphics.uiScale, graphics.master, graphics.sensitivity), Is.EqualTo((changed.uiScale, changed.master, changed.sensitivity)));

            var controls = GameSettings.ResetSection(changed, GameSettings.Section.Controls);
            Assert.That(controls.sensitivity, Is.EqualTo(d.sensitivity));
            Assert.That((controls.uiScale, controls.brightness, controls.master, controls.quality), Is.EqualTo((changed.uiScale, changed.brightness, changed.master, changed.quality)));
        }

        // ------------------------------------------------------------------ Khung menu ở 16:9, 16:10, 21:9

        [TestCase(1920, 1080)] [TestCase(1280, 720)] [TestCase(3840, 2160)]
        [TestCase(1920, 1200)] [TestCase(1680, 1050)] [TestCase(1280, 800)]
        [TestCase(2560, 1080)] [TestCase(3440, 1440)] [TestCase(1024, 768)]
        public void MenuFrameFitsTheCanvasAtEveryUiScale(int width, int height)
        {
            foreach (float uiScale in GameSettings.UiScales)
            {
                // CanvasScaler ScaleWithScreenSize, match 0,5, reference 1920×1080 / UiScale (GameplayHud.ApplySettings).
                Vector2 reference = new Vector2(1920, 1080) / uiScale;
                float factor = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(width / reference.x, 2), Mathf.Log(height / reference.y, 2), 0.5f));
                Vector2 canvas = new Vector2(width, height) / factor;
                float fit = GameplayHud.MenuFit(canvas, uiScale);
                Assert.That(1920 * fit, Is.LessThanOrEqualTo(canvas.x + 0.01f), $"{width}×{height} @ {uiScale:P0}");
                Assert.That(1080 * fit, Is.LessThanOrEqualTo(canvas.y + 0.01f), $"{width}×{height} @ {uiScale:P0}");
                Assert.That(fit, Is.GreaterThan(0.6f), "Menu không bị thu nhỏ tới mức khó đọc.");
                Assert.That(fit, Is.EqualTo(Mathf.Min(canvas.x / 1920, canvas.y / 1080) * uiScale).Within(1e-4f), "Vừa canvas rồi nhân mức giao diện.");
            }
        }

        /// <summary>
        /// Review 2026-12-12: ở 5:4 dòng trạng thái/tài liệu đáy HUD (1000/900 px) đè lên ô vật phẩm, nhắc phím [F] đè chip GIÁP.
        /// Dòng đáy phải nằm gọn giữa hai cụm, nhắc phím luôn ở trên dòng tài liệu (đáy + 138…238), chip GIÁP và ô vật phẩm lớn (≤ 302).
        /// </summary>
        [TestCase(1920, 1080)] [TestCase(1280, 720)] [TestCase(1680, 1050)] [TestCase(1280, 1024)] [TestCase(1024, 768)] [TestCase(2560, 1080)]
        public void BottomHudTextAndPromptsKeepClearOfTheSideClusters(int width, int height)
        {
            float factor = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(width / 1920f, 2), Mathf.Log(height / 1080f, 2), 0.5f));
            Vector2 canvas = new Vector2(width, height) / factor;
            foreach (float design in new[] { 1000f, 900f })
            {
                float text = GameplayHud.BottomTextWidth(canvas.x, design);
                Assert.That(text * 0.5f, Is.LessThanOrEqualTo(canvas.x * 0.5f - GameplayHud.BottomSideReserve + 0.01f), $"{width}×{height}: dòng đáy lấn cụm hai bên.");
                Assert.That(text, Is.GreaterThanOrEqualTo(320).And.LessThanOrEqualTo(design));
            }
            Assert.That(GameplayHud.BottomTextWidth(1920, 1000), Is.GreaterThanOrEqualTo(960), "16:9 giữ gần đủ bề rộng thiết kế.");
            float chipBottom = GameplayHud.PromptFloor(canvas.y) - 29 + canvas.y * 0.5f, labelBottom = chipBottom + 29 - 16;
            Assert.That(chipBottom, Is.GreaterThan(138 + 100), "Nhắc phím ở trên dòng tài liệu.");
            Assert.That(labelBottom, Is.GreaterThan(302), "Nhãn nhắc phím ở trên chip GIÁP và ô vật phẩm lớn.");
        }

        /// <summary>Mỗi mức Kích thước giao diện (Full tr. 38) làm menu trên màn hình nhỏ lại đúng tỉ lệ, không mức nào bị triệt tiêu.</summary>
        [TestCase(1920, 1080)] [TestCase(1366, 768)] [TestCase(1440, 900)]
        public void EveryUiScaleChangesTheMenuSizeOnScreen(int width, int height)
        {
            Assert.That(GameSettings.UiScales, Is.EquivalentTo(new[] { 1f, 0.8f, 0.6f, 0.5f }), "Đúng các mức của mockup tr. 38.");
            float OnScreen(float uiScale)
            {
                Vector2 reference = new Vector2(1920, 1080) / uiScale;
                float factor = Mathf.Pow(2, Mathf.Lerp(Mathf.Log(width / reference.x, 2), Mathf.Log(height / reference.y, 2), 0.5f));
                return 1920 * GameplayHud.MenuFit(new Vector2(width, height) / factor, uiScale) * factor;
            }
            float full = OnScreen(1);
            foreach (float uiScale in GameSettings.UiScales)
                Assert.That(OnScreen(uiScale) / full, Is.EqualTo(uiScale).Within(0.01f), $"{width}×{height} @ {uiScale:P0}");
        }

        [Test] public void OldUiScaleChoicesMapToTheNearestNewLevel()
        {
            Assert.That(GameSettings.UiScales[GameSettings.NearestUiScale(1.2f)], Is.EqualTo(1f));
            Assert.That(GameSettings.UiScales[GameSettings.NearestUiScale(1.1f)], Is.EqualTo(1f));
            Assert.That(GameSettings.UiScales[GameSettings.NearestUiScale(0.9f)], Is.EqualTo(1f), "Cách đều thì giữ mức lớn hơn.");
            Assert.That(GameSettings.UiScales[GameSettings.NearestUiScale(0.8f)], Is.EqualTo(0.8f));
            Assert.That(GameSettings.UiScales[GameSettings.NearestUiScale(0.55f)], Is.EqualTo(0.6f));
        }

        // ------------------------------------------------------------------ Mở kỹ năng theo Arc (GDD 2.3.2, 6.6.2, 6.8.4)

        [Test] public void SkillUnlocksFollowTheArcProgressionFromOneSource()
        {
            Assert.That(Campaign.SkillArc(Skill.BurstSprint), Is.EqualTo(1));
            Assert.That(Campaign.SkillArc(Skill.Dash), Is.EqualTo(2));
            Assert.That(Campaign.SkillArc(Skill.HunterSensor), Is.EqualTo(3), "Hunter Sensor mở từ Arc 3.");
            Assert.That(Campaign.UnlockCondition(Skill.HunterSensor), Is.EqualTo("từ Arc 3"));
            Assert.That(Campaign.UnlockCondition(Skill.Dash), Is.EqualTo("từ Arc 2"));
            Assert.That(Campaign.UnlockCondition(Skill.BurstSprint), Does.Contain("Arc 1"));
            Assert.That(MenuPresenter.SkillState(false, false, Skill.HunterSensor), Is.EqualTo("KHÓA · mở từ Arc 3"));
            Assert.That(MenuPresenter.SkillState(true, false, Skill.HunterSensor), Is.EqualTo("CẤP 1"));
            Assert.That(MenuPresenter.SkillState(true, true, Skill.Dash), Is.EqualTo("CẤP 2 (TỐI ĐA)"));
            Assert.That(Campaign.Arcs.Length, Is.GreaterThanOrEqualTo(Campaign.SkillArc(Skill.HunterSensor)));
        }

        [Test] public void OfficeAsArcOneLevelThreeAlreadyHasBurstSprintButNotLaterSkills()
        {
            Assert.That(Campaign.Position(Campaign.OfficeId, out int arc, out int level), Is.True);
            Assert.That((arc, level), Is.EqualTo((0, 2)), "Office là Level 3 của Arc 1.");
            Assert.That(Campaign.EarnedBefore(Skill.BurstSprint, Campaign.OfficeId), Is.True, "Burst mở sau Level đầu Arc 1 (GDD 6.6.2).");
            Assert.That(Campaign.EarnedBefore(Skill.Dash, Campaign.OfficeId), Is.False);
            Assert.That(Campaign.EarnedBefore(Skill.HunterSensor, Campaign.OfficeId), Is.False);
            Assert.That(Campaign.EarnedBefore(Skill.BurstSprint, "not-in-campaign"), Is.False);
            var rules = AssetDatabase.LoadAssetAtPath<LevelRules>("Assets/_ProjectECHO/Settings/Office_Level01_Rules.asset");
            Assert.That(rules.levelId, Is.EqualTo(Campaign.OfficeId));
            Assert.That(rules.completionUnlock, Is.EqualTo(Skill.None), "Office không mở thêm kỹ năng: Burst đã có từ trước.");
        }

        // ------------------------------------------------------------------ Bảng nâng cấp trên asset dùng thật (GDD 4.1.7)

        [Test] public void ShippedTuningAssetHasTheUpgradeTableAndTheScreensShowIt()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/_ProjectECHO/Settings/TAY_Tuning.asset");
            Assert.That(tuning, Is.Not.Null);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ProjectECHO/Prefabs/TAY.prefab");
            Assert.That(prefab.GetComponent<PlayerController>().tuning, Is.SameAs(tuning), "TAY dùng đúng asset này.");
            Assert.That(tuning.upgradePrice, Is.EqualTo(400));
            Assert.That((tuning.BurstDuration(true), tuning.BurstCooldown(true)), Is.EqualTo((8f, 20f)));
            Assert.That((tuning.DashDistance(true), tuning.DashCooldown(true)), Is.EqualTo((5f, 30f)));
            Assert.That((tuning.SensorDuration(true), tuning.SensorCooldown(true), tuning.SensorRange(true)), Is.EqualTo((10f, 20f, 20f)));

            string Row(Skill skill) => string.Join(" | ", MenuPresenter.UpgradeStats(skill, tuning).Select(s => $"{s.name}: {s.from} → {s.to}"));
            Assert.That(Row(Skill.BurstSprint), Is.EqualTo("Thời gian hiệu lực: 4 s → 8 s | Hồi chiêu: 25 s → 20 s"));
            Assert.That(Row(Skill.Dash), Is.EqualTo("Khoảng cách lướt: 3 m → 5 m | Hồi chiêu: 40 s → 30 s"));
            Assert.That(Row(Skill.HunterSensor), Is.EqualTo("Thời gian hiệu lực: 5 s → 10 s | Hồi chiêu: 30 s → 20 s | Phạm vi: 15 m → 20 m"));
        }

        // ------------------------------------------------------------------ Mở Arc kế tiếp đúng ở 3/4 số sao

        [Test] public void NextArcOpensExactlyAtThreeQuartersOfTheRealArcOneStars()
        {
            var arc = Campaign.Arcs[0];
            var ids = arc.levelIds;
            try
            {
                // Giả lập đủ 5 Level cho Arc 1 (bản dựng mới có Office) rồi trả lại.
                arc.levelIds = Enumerable.Range(0, arc.levels.Length).Select(i => ids[i] ?? "arc1-level-" + i).ToArray();
                Assert.That(Campaign.StarsToAdvance(arc), Is.EqualTo(12));
                var best = arc.levelIds.ToDictionary(id => id, _ => 0);
                int Stars(string id) => best.TryGetValue(id, out int s) ? s : 0;
                foreach (var id in arc.levelIds.Take(3)) best[id] = 3;
                best[arc.levelIds[3]] = 2;
                Assert.That(Campaign.Stars(arc, Stars), Is.EqualTo(11));
                Assert.That(Campaign.Lock(1, Stars), Does.Contain("12/15").And.Contain("đang có 11"));
                best[arc.levelIds[4]] = 1;
                Assert.That(Campaign.Lock(1, Stars), Is.Null, "12/15 = đúng 3/4 thì mở Arc 2.");
                Assert.That(Campaign.Lock(2, Stars), Is.Not.Null, "Arc 3 vẫn tính theo sao của Arc 2.");
                best[arc.levelIds[0]] = 9;
                Assert.That(Campaign.Stars(arc, Stars), Is.EqualTo(12), "Mỗi Level tối đa 3 sao.");
            }
            finally { arc.levelIds = ids; }
        }

        // ------------------------------------------------------------------ Vùng cánh cửa theo hình học BoxCollider (GDD 4.5.3)

        [TestCase(0f)] [TestCase(37f)] [TestCase(90f)] [TestCase(145f)] [TestCase(270f)]
        public void DoorwayZoneFollowsTheRotatedPanelForEachBodyRadius(float yaw)
        {
            var node = new GameObject("Door geometry");
            try
            {
                node.transform.SetPositionAndRotation(new Vector3(3, 0, -2), Quaternion.Euler(0, yaw, 0));
                var door = node.AddComponent<OfficeDoor>();
                var panel = new GameObject("Panel");
                panel.transform.SetParent(node.transform, false);
                var box = panel.AddComponent<BoxCollider>();
                box.center = Vector3.up;
                box.size = new Vector3(1.6f, 2, 0.15f);
                door.panel = panel;
                panel.SetActive(false); // cửa đang mở: collider tắt, bounds rỗng

                Vector3 At(float x, float z) => node.transform.TransformPoint(new Vector3(x, 0, z));
                Assert.That(door.IsBlockedBy(At(0.6f, 0)), Is.True, "Đứng giữa khung cửa.");
                Assert.That(door.IsBlockedBy(At(0, 0.45f)), Is.True, "Sát mặt cánh cửa.");
                Assert.That(door.IsBlockedBy(At(0, 0.7f)), Is.False, "TAY (0,45 m) đã ra khỏi lối cửa.");
                Assert.That(door.IsBlockedBy(At(0, 0.7f), 0.7f), Is.True, "Thân to hơn (Hunter) vẫn chạm cánh cửa.");
                Assert.That(door.IsBlockedBy(At(1.4f, 0)), Is.False, "Ngoài mép cánh cửa.");
                Assert.That(door.IsBlockedBy(At(0, 0) + Vector3.up * 2.6f), Is.False, "Cao hơn khung cửa.");
            }
            finally { Object.DestroyImmediate(node); }
        }

        // ------------------------------------------------------------------ Chữ ký clip (CharacterModels.ClipSignature)

        private static ModelImporterClipAnimation Clip() => new()
        {
            name = "Walk", takeName = "walk", firstFrame = 0, lastFrame = 35, loopTime = true, loopPose = true,
            lockRootRotation = true, lockRootPositionXZ = true, lockRootHeightY = true,
            keepOriginalOrientation = false, keepOriginalPositionXZ = true, keepOriginalPositionY = true, heightFromFeet = false
        };

        [Test] public void ClipSignatureNoticesRootPositionAndFeetSettings()
        {
            string canonical = CharacterModels.ClipSignature(new[] { Clip() });
            Assert.That(CharacterModels.ClipSignature(new[] { Clip() }), Is.EqualTo(canonical));
            foreach (Action<ModelImporterClipAnimation> change in new Action<ModelImporterClipAnimation>[]
                     {
                         c => c.keepOriginalPositionXZ = false, c => c.keepOriginalPositionY = false, c => c.heightFromFeet = true,
                         c => c.heightOffset = CharacterModels.CrouchLift
                     })
            {
                var clip = Clip();
                change(clip);
                Assert.That(CharacterModels.ClipSignature(new[] { clip }), Is.Not.EqualTo(canonical));
            }
        }

        // ------------------------------------------------------------------ Sửa importer thật hai lần, GUID ổn định

        [Test] public void TayClipRepairRestoresRootSettingsAndASecondRunChangesNothing()
        {
            string path = CharacterModels.TayAnimationFolder + "/TAY_Walk.fbx";
            var metas = Directory.GetFiles(CharacterModels.TayAnimationFolder, "*.fbx.meta").ToDictionary(file => file, File.ReadAllText);
            string guid = AssetDatabase.AssetPathToGUID(path);
            ModelImporter Importer() => (ModelImporter)AssetImporter.GetAtPath(path);
            try
            {
                Assert.That(CharacterModels.ConfigureTayImport(), Is.True);
                string canonical = CharacterModels.ClipSignature(Importer().clipAnimations);

                var clips = Importer().clipAnimations;
                foreach (var clip in clips)
                {
                    clip.keepOriginalPositionXZ = false;
                    clip.keepOriginalPositionY = false;
                    clip.heightFromFeet = true;
                }
                var importer = Importer();
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                Assert.That(CharacterModels.ClipSignature(Importer().clipAnimations), Is.Not.EqualTo(canonical));

                Assert.That(CharacterModels.ConfigureTayImport(), Is.True);
                Assert.That(CharacterModels.ClipSignature(Importer().clipAnimations), Is.EqualTo(canonical), "Chạy sửa lần 1 đưa về thiết lập chuẩn.");
                Assert.That(Importer().clipAnimations.All(c => c.keepOriginalPositionXZ && c.keepOriginalPositionY && !c.heightFromFeet), Is.True);
                var hash = AssetDatabase.GetAssetDependencyHash(path);

                Assert.That(CharacterModels.ConfigureTayImport(), Is.True);
                Assert.That(AssetDatabase.GetAssetDependencyHash(path), Is.EqualTo(hash), "Chạy lần 2 không reimport.");
                Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid), "GUID giữ nguyên (prefab/controller không mất tham chiếu).");
                Assert.That(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Any(c => c.name == "Walk"), Is.True);
            }
            finally
            {
                // Trả .meta về đúng như trước test (kể cả khi bản dự án đang khác thiết lập chuẩn).
                foreach (var pair in metas)
                {
                    if (File.ReadAllText(pair.Key) == pair.Value) continue;
                    File.WriteAllText(pair.Key, pair.Value);
                    AssetDatabase.ImportAsset(pair.Key.Substring(0, pair.Key.Length - ".meta".Length).Replace('\\', '/'), ImportAssetOptions.ForceUpdate);
                }
            }
        }
    }
}
