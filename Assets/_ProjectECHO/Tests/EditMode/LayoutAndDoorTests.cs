using NUnit.Framework;
using UnityEngine;

namespace ProjectEcho.Tests
{
    public sealed class LayoutAndDoorTests
    {
        [Test] public void DoorRequiresActiveInteractionAndCannotOpenWhileLocked()
        {
            var node = new GameObject("Door test");
            try
            {
                var door = node.AddComponent<OfficeDoor>();
                door.startsOpen = false;
                door.ResetRun();
                door.RequestHunterOpen(1);
                Assert.That(door.IsOpen, Is.False);
                door.RequestHunterOpen(0); // Paused: wall-clock time is irrelevant.
                Assert.That(door.IsOpen, Is.False);
                door.CancelHunterOpen();
                door.RequestHunterOpen(2);
                Assert.That(door.IsOpen, Is.False);
                door.locked = true;
                Assert.That(door.RequestHunterOpen(10), Is.False);
                Assert.That(door.IsOpen, Is.False);
                door.locked = false;
                door.RequestHunterOpen(1);
                Assert.That(door.IsOpen, Is.True);
            }
            finally { Object.DestroyImmediate(node); }
        }

        [Test] public void SightRespectsFovAndSolidObstruction()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.position = new Vector3(0, 1, 2);
                Physics.SyncTransforms();
                Vector3 eye = Vector3.up;
                Assert.That(HunterPerception.HasSight(eye, Vector3.forward, eye + Vector3.forward * 4, 8, 90, 1), Is.False);
                Assert.That(HunterPerception.HasSight(eye, Vector3.forward, eye + Vector3.right * 4, 8, 90, 1), Is.False);
                Assert.That(HunterPerception.HasSight(eye, Vector3.forward, eye + Vector3.forward, 8, 90, 1), Is.True);
            }
            finally { Object.DestroyImmediate(wall); }
        }
    }
}
