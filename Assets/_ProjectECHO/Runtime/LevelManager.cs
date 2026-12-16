using System;
using Unity.AI.Navigation;
using UnityEngine;

namespace ProjectEcho
{
    public sealed class LevelManager : MonoBehaviour
    {
        public GameManager game;
        public LevelRules rules;
        public PlayerController player;
        public HunterBrain hunter;
        public ThirdPersonCamera cameraView;
        public DataRelay relay;
        public ExitGate exit;
        public Transform playerSpawn;
        public Transform hunterSpawn;
        public Transform[] waypoints;
        public NavMeshSurface navigation;
        public LayerMask worldMask = 1;
        public Interactable[] interactions;

        public event Action<Vector3, float> Noise;
        public bool IsInRelayRange
        {
            get
            {
                var offset = player.transform.position - relay.transform.position;
                // Vùng truyền ở sàn quanh máy, kể cả khi nhảy từ sàn, không tính nóc máy.
                return offset.y <= player.tuning.jumpHeight + 0.1f && offset.sqrMagnitude <= rules.relayRadius * rules.relayRadius;
            }
        }
        /// <summary>TAY đã vào lối thoát của cổng (điều kiện Extraction duy nhất, dùng chung cho tự thoát và F).</summary>
        public bool IsAtExit => exit.HasEntered(player.transform.position);

        private void Awake() => player.Bind(this, cameraView);

        // CharacterController và NavMesh có thể giữ gốc nhân vật cao hơn sàn vài cm.
        // Chỉ bù cho model, giới hạn quanh chân để không bám vào bàn hay tầng dưới.
        internal float FloorOffset(Vector3 feet)
        {
            const float tolerance = 0.12f;
            return Physics.Raycast(feet + Vector3.up * tolerance, Vector3.down, out var hit,
                tolerance * 2, worldMask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f
                ? hit.point.y - feet.y : 0;
        }

        public void ResetRun()
        {
            foreach (var target in interactions) if (target != null) target.ResetRun();
            foreach (var device in FindObjectsByType<SupportDevice>(FindObjectsSortMode.None))
                if (device.gameObject.scene == gameObject.scene) Destroy(device.gameObject);
            foreach (var effect in GetComponentsInChildren<DeviceAnimation>()) Destroy(effect.gameObject);
            RespawnPlayer();
            player.ResetRun();
            hunter.ResetRun(hunterSpawn);
            SyncWorld();
        }

        public void RespawnPlayer() => player.Teleport(playerSpawn.position, playerSpawn.rotation);
        public void EmitNoise(Vector3 position, float radius) => Noise?.Invoke(position, radius);

        public void SyncWorld()
        {
            foreach (var target in interactions)
                if (target is DataPickup data) data.SetCollected(game.Mission.HasData(data.dataId));
            exit.SetOpen(game.Mission.CanExit);
            relay.SetStage(MissionGuide.StageOf(game.Mission));
        }
    }
}
