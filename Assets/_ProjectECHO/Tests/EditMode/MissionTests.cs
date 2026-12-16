using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ProjectEcho.Tests
{
    public sealed class MissionTests
    {
        private LevelRules rules;

        [SetUp] public void SetUp() => rules = ScriptableObject.CreateInstance<LevelRules>();
        [TearDown] public void TearDown() => UnityEngine.Object.DestroyImmediate(rules);

        [TestCase(0, 1)] [TestCase(30, 1)] [TestCase(31, 2)] [TestCase(70, 2)]
        [TestCase(71, 3)] [TestCase(99, 3)] [TestCase(100, 4)]
        public void ThreatUsesExactBoundaries(int count, int expected)
        {
            rules.requiredData = 100;
            Assert.That(rules.GetThreat(count), Is.EqualTo(expected));
        }

        [TestCase(1, 1.5f, 1.85f, 90, 0)] [TestCase(2, 1.8f, 2.1f, 110, 0)]
        [TestCase(3, 3.2f, 5.2f, 130, 15)] [TestCase(4, 3.8f, 5.8f, 150, 15)]
        public void HunterTierMatchesSpecification(int level, float patrol, float chase, float fov, float hearing)
        {
            var profile = ScriptableObject.CreateInstance<HunterProfile>();
            try
            {
                var tier = profile.ForLevel(level);
                Assert.That(tier.patrolSpeed, Is.EqualTo(patrol));
                Assert.That(tier.chaseSpeed, Is.EqualTo(chase));
                Assert.That(tier.angle, Is.EqualTo(fov));
                Assert.That(tier.hearing, Is.EqualTo(hearing));
                Assert.That(tier.sight, Is.EqualTo(8));
                Assert.That(profile.captureRange, Is.EqualTo(1.5f));
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }

        [Test] public void GuideDistinguishesLeavingRelayRangeFromCaptureWithArmor()
        {
            rules.captureLoss = 3;
            string guide = MissionGuide.Briefing(rules);
            Assert.That(guide, Does.Contain("tạm dừng truyền"));
            Assert.That(guide, Does.Contain("truyền lại từ đầu"));
            Assert.That(guide, Does.Contain("Không có Giáp, TAY mất tối đa 3 gói"));
            Assert.That(MenuPresenter.ItemEffect(SupportItem.Armor, null), Does.Contain("bắt đầu lại ở Relay"));
        }

        [TestCase(false, 4, 2)] [TestCase(true, 6, 4)]
        public void CaptureCancelsTransmissionAndRecalculatesThreat(bool armor, int remaining, int threat)
        {
            var mission = FullMission();
            Assert.That(mission.BeginRelay(), Is.True);
            mission.TickRelay(rules.relaySeconds / 2, true);
            float progress = mission.RelayProgress;
            mission.TickRelay(100, false);
            Assert.That(mission.RelayProgress, Is.EqualTo(progress));
            Assert.That(mission.Threat, Is.EqualTo(4));
            var lost = mission.ApplyCapture(armor, _ => 0);
            Assert.That(lost.Count, Is.EqualTo(armor ? 0 : 2));
            foreach (string id in lost) Assert.That(mission.HasData(id), Is.False);
            Assert.That(mission.ValidData, Is.EqualTo(remaining));
            Assert.That(mission.Threat, Is.EqualTo(threat));
            Assert.That(mission.Relay, Is.EqualTo(RelayState.Idle));
            Assert.That(mission.RelayProgress, Is.Zero);
            Assert.That(mission.CanExit, Is.False);
        }

        [TestCase(false, true, false)] [TestCase(true, true, true)] [TestCase(false, false, true)]
        public void CompletedDeliveryHonorsArmorAndConfiguredPolicy(bool armor, bool invalidate, bool staysOpen)
        {
            rules.invalidateCompletedRelay = invalidate;
            var mission = FullMission();
            mission.BeginRelay();
            mission.TickRelay(rules.relaySeconds, true);
            mission.ApplyCapture(armor, _ => 0);
            Assert.That(mission.CanExit, Is.EqualTo(staysOpen));
            Assert.That(mission.ValidData, Is.EqualTo(staysOpen ? 6 : 4));
        }

        [TestCase(0, 0)] [TestCase(1, 0)] [TestCase(3, 1)]
        public void CaptureNeverLosesMoreThanOwned(int collected, int remaining)
        {
            var mission = new MissionManager(rules);
            for (int i = 0; i < collected; i++) mission.Collect(i.ToString());
            mission.ApplyCapture(false, _ => 0);
            Assert.That(mission.ValidData, Is.EqualTo(remaining));
        }

        [Test] public void HighestReachedPolicyRemainsAvailableForConflictingSpec()
        {
            rules.escalation = EscalationPolicy.HighestReached;
            var mission = FullMission();
            mission.ApplyCapture(false, _ => 0);
            Assert.That(mission.Threat, Is.EqualTo(4));
        }

        [Test] public void SavedInvalidSkillIdsAreDiscarded()
        {
            string directory = Path.Combine(Application.temporaryCachePath, "echo-audit-" + Guid.NewGuid());
            var save = new SaveSystem(directory);
            try
            {
                var profile = new SaveProfile { lastSkill = (Skill)999 };
                profile.unlocked.AddRange(new[] { Skill.None, (Skill)999, Skill.Dash });
                Assert.That(save.Save(profile), Is.True);
                var loaded = save.Load();
                Assert.That(loaded.unlocked, Is.EqualTo(new[] { Skill.Dash }));
                Assert.That(loaded.lastSkill, Is.EqualTo(Skill.None));
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        // GDD 6.8.7 (Ngưỡng tính ≥). Tổng thời gian 720 s: 0,3 × 720 = 216 s, 0,5 × 720 = 360 s.
        [TestCase(360f, 0, 3)]
        [TestCase(359.9f, 0, 2)]
        [TestCase(360f, 1, 2)]
        [TestCase(216f, 2, 2)]
        [TestCase(215.9f, 0, 1)]
        [TestCase(700f, 3, 1)]
        [TestCase(0f, 0, 1)]
        public void StarsFollowRemainingTimeAndCaptureThresholds(float remaining, int captures, int stars)
        {
            var result = LevelResult.Evaluate(true, remaining, 720, captures);
            Assert.That(result.Completed, Is.True);
            Assert.That(result.Stars, Is.EqualTo(stars));
        }

        [TestCase(359.99f, 459)]
        [TestCase(0.4f, 100)]
        [TestCase(720f, 820)]
        public void CoinsAreBasePlusRemainingSecondsRoundedDown(float remaining, int coins) =>
            Assert.That(LevelResult.Evaluate(true, remaining, 720, 0).Coins, Is.EqualTo(coins));

        [Test] public void FailedRunEarnsNoStarsOrCoins()
        {
            var result = LevelResult.Evaluate(false, 500, 720, 0);
            Assert.That(result.Completed, Is.False);
            Assert.That(result.Stars, Is.Zero);
            Assert.That(result.Coins, Is.Zero);
        }

        [Test] public void VersionOneProfileMigratesToVersionTwo()
        {
            string directory = Path.Combine(Application.temporaryCachePath, "echo-audit-" + Guid.NewGuid());
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "echo-profile.json"),
                    "{\"version\":1,\"completed\":[{\"id\":\"office-01\",\"bestRemaining\":400.0},null],\"unlocked\":[1],\"lastSkill\":1}");
                var loaded = new SaveSystem(directory).Load();
                Assert.That(loaded.version, Is.EqualTo(SaveSystem.CurrentVersion));
                Assert.That(loaded.completed.Count, Is.EqualTo(1));
                Assert.That(loaded.completed[0].id, Is.EqualTo("office-01"));
                Assert.That(loaded.completed[0].bestRemaining, Is.EqualTo(400f));
                Assert.That(loaded.completed[0].bestStars, Is.EqualTo(1), "Level đã hoàn thành ở v1 có ít nhất 1 sao.");
                Assert.That(loaded.coins, Is.Zero);
                Assert.That(loaded.unlocked, Is.EqualTo(new[] { (Skill)1 }));
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        [Test] public void CurrentProfileKeepsStarsAndCoins()
        {
            string directory = Path.Combine(Application.temporaryCachePath, "echo-audit-" + Guid.NewGuid());
            var save = new SaveSystem(directory);
            try
            {
                var profile = new SaveProfile { coins = 1234 };
                profile.completed.Add(new LevelRecord { id = "office-01", bestRemaining = 300, bestStars = 3 });
                Assert.That(save.Save(profile), Is.True);
                var loaded = save.Load();
                Assert.That(loaded.version, Is.EqualTo(SaveSystem.CurrentVersion));
                Assert.That(loaded.coins, Is.EqualTo(1234));
                Assert.That(loaded.completed[0].bestStars, Is.EqualTo(3));
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        /// <summary>v2 → v3: hồ sơ cũ chưa có nâng cấp/cốt truyện; danh sách bẩn được làm sạch, giữ thứ tự.</summary>
        [Test] public void VersionTwoProfileMigratesToVersionThreeAndCleansLists()
        {
            string directory = Path.Combine(Application.temporaryCachePath, "echo-audit-" + Guid.NewGuid());
            try
            {
                Directory.CreateDirectory(directory);
                string file = Path.Combine(directory, "echo-profile.json");
                File.WriteAllText(file, "{\"version\":2,\"completed\":[{\"id\":\"office-01\",\"bestRemaining\":300.0,\"bestStars\":2}],\"unlocked\":[1],\"lastSkill\":1,\"coins\":650}");
                var loaded = new SaveSystem(directory).Load();
                Assert.That(loaded.version, Is.EqualTo(3));
                Assert.That(loaded.coins, Is.EqualTo(650));
                Assert.That(loaded.upgrades, Is.Empty);
                Assert.That(loaded.lore, Is.Empty);

                File.WriteAllText(file, "{\"version\":3,\"upgrades\":[0,2,2,9,3],\"lore\":[\"b\",\"\",\"a\",\"b\"]}");
                loaded = new SaveSystem(directory).Load();
                Assert.That(loaded.upgrades, Is.EqualTo(new[] { Skill.Dash, Skill.HunterSensor }));
                Assert.That(loaded.lore, Is.EqualTo(new[] { "b", "a" }));
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        [Test] public void UpgradedTuningFollowsGddTable()
        {
            var tuning = ScriptableObject.CreateInstance<PlayerTuning>();
            try
            {
                Assert.That((tuning.DashCooldown(false), tuning.DashCooldown(true)), Is.EqualTo((40f, 30f)));
                Assert.That((tuning.DashDistance(false), tuning.DashDistance(true)), Is.EqualTo((3f, 5f)));
                Assert.That((tuning.BurstDuration(false), tuning.BurstDuration(true)), Is.EqualTo((4f, 8f)));
                Assert.That((tuning.BurstCooldown(false), tuning.BurstCooldown(true)), Is.EqualTo((25f, 20f)));
                Assert.That((tuning.SensorDuration(false), tuning.SensorDuration(true)), Is.EqualTo((5f, 10f)));
                Assert.That((tuning.SensorCooldown(false), tuning.SensorCooldown(true)), Is.EqualTo((30f, 20f)));
                Assert.That((tuning.SensorRange(false), tuning.SensorRange(true)), Is.EqualTo((15f, 20f)));
            }
            finally { UnityEngine.Object.DestroyImmediate(tuning); }
        }

        [Test] public void CampaignHasFiveGddArcsWithOfficeAsArcOneLevelThree()
        {
            Assert.That(Campaign.Arcs.Length, Is.EqualTo(5));
            Assert.That(Campaign.Arcs[0].name, Is.EqualTo("Khu đô thị"));
            Assert.That(Campaign.Arcs[4].name, Is.EqualTo("Cơ sở nguồn"), "GDD 6.1.1: Arc 5 – Origin Facility (Cơ sở nguồn).");
            Assert.That(Campaign.Arcs[0].levels.Length, Is.EqualTo(5));
            Assert.That(Campaign.PlayableLevel(Campaign.Arcs[0]), Is.EqualTo(2), "Office là Level 3.");
            Assert.That(Campaign.Arcs[0].levelIds[2], Is.EqualTo("office-01"));
            for (int i = 1; i < 5; i++) Assert.That(Campaign.PlayableLevel(Campaign.Arcs[i]), Is.EqualTo(-1));
        }

        /// <summary>Mở Arc kế tiếp khi đạt ít nhất 3/4 tổng số sao của Arc trước (làm tròn lên).</summary>
        [Test] public void NextArcNeedsThreeQuartersOfThePreviousArcStars()
        {
            Assert.That(Campaign.StarsToAdvance(Campaign.Arcs[0]), Is.EqualTo(12), "5 Level × 3 sao = 15, 3/4 = 11,25 → 12.");
            Assert.That(Campaign.StarsToAdvance(Campaign.Arcs[1]), Is.EqualTo(9), "4 Level × 3 sao = 12, 3/4 = 9.");
            Assert.That(Campaign.Lock(0, _ => 0), Is.Null, "Arc 1 luôn mở.");
            Assert.That(Campaign.Lock(1, _ => 3), Does.Contain("12/15").And.Contain("đang có 3"), "Bản dựng chỉ có Office nên tối đa 3 sao.");

            var arc = new Campaign.Arc { levels = new string[4], levelIds = new[] { "a", "b", "c", "d" } };
            var best = new System.Collections.Generic.Dictionary<string, int> { ["a"] = 3, ["b"] = 3, ["c"] = 2, ["d"] = 0 };
            Assert.That(Campaign.Stars(arc, id => best[id]), Is.EqualTo(8));
            Assert.That(Campaign.Stars(arc, id => best[id]), Is.LessThan(Campaign.StarsToAdvance(arc)));
            best["d"] = 1;
            Assert.That(Campaign.Stars(arc, id => best[id]), Is.GreaterThanOrEqualTo(Campaign.StarsToAdvance(arc)));
        }

        // GDD 4.3.9 / 6.9.5: nhịp tim tăng theo cả khoảng cách và cấp Hunter; nhiễu tăng khi Hunter tiếp cận.
        [Test] public void HeartbeatRisesWithProximityAndThreatLevel()
        {
            Assert.That(HunterFeedback.Heartbeat(0, 1), Is.Zero, "Cấp 1 và Hunter ở xa: không có nhịp tim.");
            Assert.That(HunterFeedback.Heartbeat(1, 4), Is.EqualTo(1));
            for (int threat = 1; threat < HunterFeedback.MaxThreat; threat++)
                Assert.That(HunterFeedback.Heartbeat(0.5f, threat + 1), Is.GreaterThan(HunterFeedback.Heartbeat(0.5f, threat)));
            Assert.That(HunterFeedback.Heartbeat(0.8f, 2), Is.GreaterThan(HunterFeedback.Heartbeat(0.3f, 2)));
            Assert.That(HunterFeedback.Heartbeat(0, 4), Is.GreaterThan(0), "Cấp cao nhất thì tim đập nhanh hơn kể cả khi Hunter ở xa.");
            Assert.That(HunterFeedback.BeatInterval(1), Is.LessThan(HunterFeedback.BeatInterval(0.2f)));
        }

        [Test] public void ClosenessAndStaticGrowAsHunterApproaches()
        {
            Assert.That(HunterFeedback.Closeness(12, 12, false), Is.Zero);
            Assert.That(HunterFeedback.Closeness(30, 12, false), Is.Zero);
            Assert.That(HunterFeedback.Closeness(0, 12, false), Is.EqualTo(1));
            Assert.That(HunterFeedback.Closeness(30, 12, true), Is.EqualTo(HunterFeedback.ChaseCloseness));
            Assert.That(HunterFeedback.Static(0), Is.Zero);
            Assert.That(HunterFeedback.Static(0.9f), Is.GreaterThan(HunterFeedback.Static(0.5f)));
            Assert.That(HunterFeedback.Static(1), Is.EqualTo(1));
            Assert.That(GameplayHud.NoiseAlpha(1), Is.EqualTo(0.16f).Within(0.0001f), "Nhiễu hình tối đa vẫn để lộ địa hình.");
            Assert.That(GameplayHud.NoiseAlpha(0.5f), Is.LessThan(0.06f), "Hunter còn xa thì giữ rõ lối đi.");
            Assert.That(GameplayHud.NoiseAlpha(0), Is.Zero);
        }

        [TestCase(MissionDataType.ResearchFile, "Research File")]
        [TestCase(MissionDataType.MemoryFragment, "Memory Fragment")]
        [TestCase(MissionDataType.CloneId, "Clone ID")]
        [TestCase(MissionDataType.DnaSample, "DNA Sample")]
        [TestCase(MissionDataType.AccessKey, "Access Key")]
        public void EvidenceCategoriesCarryLoreWithoutChangingMissionCount(MissionDataType category, string label)
        {
            var mission = new MissionManager(rules);
            Assert.That(DataPickup.CategoryName(category), Is.EqualTo(label));
            Assert.That(mission.Collect("evidence", category, "Subject log", "Recovered text."), Is.True);
            Assert.That(mission.ValidData, Is.EqualTo(1));
            Assert.That(mission.Evidence.Count, Is.EqualTo(1));
            var entry = mission.Evidence[0];
            Assert.That(entry.Id, Is.EqualTo("evidence"));
            Assert.That(entry.Category, Is.EqualTo(category));
            Assert.That(entry.Title, Is.EqualTo("Subject log"));
            Assert.That(entry.Snippet, Is.EqualTo("Recovered text."));
            Assert.That(mission.Collect("evidence", category, "Duplicate", "Changed text"), Is.False);
            Assert.That(mission.Collect(" ", category), Is.False);
            Assert.That(mission.Evidence.Count, Is.EqualTo(1));
            Assert.That(entry.Title, Is.EqualTo("Subject log"));
        }

        [Test] public void EvidencePersistsThroughLossWithoutDuplicatingOnRecollection()
        {
            var mission = new MissionManager(rules);
            mission.Collect("a", MissionDataType.AccessKey, "Key", "Door record");
            mission.ApplyCapture(false, _ => 0);
            Assert.That(mission.HasData("a"), Is.False);
            Assert.That(mission.Evidence.Count, Is.EqualTo(1));
            Assert.That(mission.Collect("a"), Is.True);
            Assert.That(mission.Evidence.Count, Is.EqualTo(1));
            Assert.That(mission.Evidence[0].Snippet, Is.EqualTo("Door record"));
            Assert.That(new MissionManager(rules).Evidence, Is.Empty);
        }

        [Test] public void LegacyDataPickupDefaultsRemainUsable()
        {
            var node = new GameObject("Legacy data");
            try
            {
                var pickup = node.AddComponent<DataPickup>();
                pickup.dataId = "legacy";
                pickup.displayName = "Existing scene label";
                Assert.That(pickup.category, Is.EqualTo(MissionDataType.ResearchFile));
                Assert.That(pickup.EvidenceTitle, Is.EqualTo(pickup.displayName));
                Assert.That(pickup.Prompt, Is.EqualTo(pickup.displayName));
                pickup.loreTitle = "New lore title";
                Assert.That(pickup.Prompt, Is.EqualTo("New lore title"));
                pickup.loreTitle = pickup.displayName = "";
                Assert.That(pickup.Prompt, Is.EqualTo("Research File"));
                var mission = new MissionManager(rules);
                mission.Collect("legacy");
                Assert.That(mission.Evidence[0].Title, Is.EqualTo("Research File"));
                Assert.That(mission.Evidence[0].Snippet, Is.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(node); }
        }

        [Test] public void EveryHunterLevelHasADistinctHudColor()
        {
            var colors = new System.Collections.Generic.HashSet<Color>();
            for (int threat = 1; threat <= 4; threat++) colors.Add(GameplayHud.ThreatColor(threat));
            Assert.That(colors.Count, Is.EqualTo(4));
        }

        private MissionManager FullMission()
        {
            var mission = new MissionManager(rules);
            for (int i = 0; i < rules.requiredData; i++) mission.Collect(i.ToString());
            return mission;
        }
    }
}
