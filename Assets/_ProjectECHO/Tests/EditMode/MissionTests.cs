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

        [TestCase(1, 0.8f, 90, 0)] [TestCase(2, 1, 110, 0)]
        [TestCase(3, 1.1f, 130, 15)] [TestCase(4, 1.2f, 150, 15)]
        public void HunterTierMatchesSpecification(int level, float speed, float fov, float hearing)
        {
            var profile = ScriptableObject.CreateInstance<HunterProfile>();
            try
            {
                var tier = profile.ForLevel(level);
                Assert.That(tier.speedRatio, Is.EqualTo(speed));
                Assert.That(tier.angle, Is.EqualTo(fov));
                Assert.That(tier.hearing, Is.EqualTo(hearing));
                Assert.That(tier.sight, Is.EqualTo(8));
                Assert.That(profile.captureRange, Is.EqualTo(1.5f));
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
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

        private MissionManager FullMission()
        {
            var mission = new MissionManager(rules);
            for (int i = 0; i < rules.requiredData; i++) mission.Collect(i.ToString());
            return mission;
        }
    }
}
