using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace ProjectEcho.Tests
{
    public sealed partial class MenuFlowPlayTests
    {
        // Tách kiểm tra tương tác khỏi tìm đường. Chỉ nhấn F sau khi TAY đã chọn đúng mục tiêu.
        private IEnumerator Approach(Interactable target)
        {
            var player = game.level.player;
            foreach (float distance in new[] { 1.15f, 0.8f, 0.5f, 1.5f })
            for (int angle = 0; angle < 360; angle += 30)
            {
                var direction = Quaternion.AngleAxis(angle, Vector3.up) * target.transform.forward;
                var point = target.Point - direction * distance;
                point.y = 0;
                if (!NavMesh.SamplePosition(point, out var near, 0.35f, NavMesh.AllAreas)) continue;
                var facing = Vector3.ProjectOnPlane(target.Point - near.position, Vector3.up);
                if (facing.sqrMagnitude < 0.01f) continue;
                player.Teleport(near.position + Vector3.up * 0.03f, Quaternion.LookRotation(facing));
                yield return null;
                yield return null;
                if (player.interaction.Target == target) yield break;
            }
            Assert.Fail($"Không tìm được chỗ đứng để nhấn F với {target.name} tại {target.Point}.");
        }

        private IEnumerator CollectPacket(DataPickup data)
        {
            var container = data.Container;
            if (container != null && !container.IsOpen)
            {
                yield return Approach(container);
                yield return PressInteract(container);
                yield return new WaitForSeconds(container.animationSeconds);
                Assert.That(container.IsOpen, Is.True, container.name);
            }
            Assert.That(data.gameObject.activeInHierarchy && data.Available, Is.True, data.dataId);
            yield return Approach(data);
            yield return PressInteract(data);
            Assert.That(game.Mission.HasData(data.dataId), Is.True, data.dataId);
        }

        [UnityTest] public IEnumerator OfficeRecoversLostPacketsAndExtractsAfterOneCaptureDuringUpload()
        {
            game.OpenBriefing();
            game.Select(Skill.BurstSprint);
            game.StartRun();
            var level = game.level;
            var player = level.player;
            var hunter = level.hunter;
            // Chỉ bật Hunter khi cần bắt TAY để lần truyền lại không bị gián đoạn.
            hunter.enabled = false;
            var packets = new List<DataPickup>();
            foreach (var target in level.interactions)
                if (target is DataPickup data) packets.Add(data);
            Assert.That(packets.Count, Is.EqualTo(6));
            foreach (var packet in packets) yield return CollectPacket(packet);
            Assert.That(game.Mission.ValidData, Is.EqualTo(6));

            var panel = level.relay.transform;
            player.Teleport(panel.position - panel.forward * 1.1f, panel.rotation);
            yield return new WaitForSeconds(level.rules.spawnProtection + 0.1f);
            Assert.That(game.CanBeCaptured, Is.True);
            Assert.That(game.Inventory.Count(SupportItem.Armor), Is.Zero);
            yield return PressInteract(level.relay);
            yield return new WaitForSeconds(2);
            Assert.That(game.Mission.RelayProgress, Is.GreaterThan(0));

            var agent = hunter.GetComponent<NavMeshAgent>();
            Assert.That(agent.Warp(player.transform.position - panel.forward * 1.1f), Is.True);
            hunter.enabled = true;
            float deadline = Time.realtimeSinceStartup + 3;
            while (game.State.Current == GameState.Playing && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(game.State.Current, Is.EqualTo(GameState.Captured));
            Assert.That(game.Captures, Is.EqualTo(1));
            Assert.That(game.LastCaptureLost, Is.EqualTo(2));
            Assert.That(game.Mission.ValidData, Is.EqualTo(4));
            Assert.That(game.LastCaptureCancelledRelay, Is.True);
            Assert.That(game.Mission.RelayProgress, Is.Zero);
            float remaining = game.Timer.Remaining;
            deadline = Time.realtimeSinceStartup + level.rules.captureSeconds + 5;
            while (game.State.Current == GameState.Captured && Time.realtimeSinceStartup < deadline) yield return null;
            hunter.enabled = false;
            Assert.That(game.State.Current, Is.EqualTo(GameState.Playing));
            Assert.That(Vector3.Distance(player.transform.position, level.playerSpawn.position), Is.LessThan(0.2f));
            Assert.That(game.Timer.Remaining, Is.LessThan(remaining));

            var lost = packets.FindAll(packet => !game.Mission.HasData(packet.dataId));
            Assert.That(lost.Count, Is.EqualTo(2));
            foreach (var packet in lost) yield return CollectPacket(packet);
            Assert.That(game.Mission.ValidData, Is.EqualTo(6));

            var cues = new List<MissionCue>();
            game.Feedback += cues.Add;
            try
            {
                player.Teleport(panel.position - panel.forward, panel.rotation);
                yield return null;
                yield return null;
                yield return PressInteract(level.relay);
                Assert.That(game.Mission.Relay, Is.EqualTo(RelayState.Transmitting));
                Assert.That(level.exit.State, Is.EqualTo(ExitGateState.Locked));
                yield return new WaitForSeconds(level.rules.relaySeconds + level.exit.openSeconds + 0.3f);
                Assert.That(game.Mission.Relay, Is.EqualTo(RelayState.Complete));
                Assert.That(cues, Does.Contain(MissionCue.RelayCompleted));
                Assert.That(cues, Does.Contain(MissionCue.ExitOpened));
                Assert.That(level.exit.IsOpen, Is.True);
            }
            finally { game.Feedback -= cues.Add; }

            var gate = level.exit.transform;
            WalkThroughLobbyGate(gate.position - gate.forward * 1.75f - gate.right * 0.22f);
            Assert.That(game.Captures, Is.EqualTo(1));
        }
    }
}
