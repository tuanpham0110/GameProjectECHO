using UnityEngine;

namespace ProjectEcho
{
    public sealed class PlayerEquipment : MonoBehaviour
    {
        public PlayerController player;
        public Light scannerLight;
        public GameObject sensorMarker;
        private float active;
        private float cooldown;
        private float sensorNext;
        private float scannerTime;
        private float scannerRest;
        private bool scannerAlert;
        private enum LightMode { Off, Normal, Scan }
        private LightMode mode;
        /// <summary>Số giây còn lại trước khi bật lại được Scanner sau khi người chơi tắt.</summary>
        public float ScannerCooldown => scannerRest;
        /// <summary>Thời gian quét liên tục từ lần bật hoặc phát tín hiệu gần nhất.</summary>
        public float ScannerExposure => scannerTime;
        public float SkillSeconds => active > 0 ? active : cooldown;
        public bool SkillActive => active > 0;
        public bool FlashlightOn => scannerLight != null && scannerLight.enabled;
        public bool ScannerOn => mode == LightMode.Scan && FlashlightOn;
        /// <summary>Số giây tới lần phát tín hiệu điện từ kế tiếp khi Scanner đang bật (lặp lại mỗi <see cref="PlayerTuning.scannerExposure"/> giây).</summary>
        public float ScannerSignalIn => ScannerOn ? Mathf.Max(0, player.tuning.scannerExposure - scannerTime) : 0;
        /// <summary>Scanner đã phát tín hiệu ít nhất một lần kể từ khi bật.</summary>
        public bool ScannerSignalled => ScannerOn && scannerAlert;
        public SupportItem SelectedItem { get; private set; }
        // Burst Sprint chỉ tăng tốc khi đứng chạy; cúi trong lúc kỹ năng còn hiệu lực thì đi chậm như thường.
        public float SpeedMultiplier => active > 0 && player.Level.game.Equipped == Skill.BurstSprint && !player.IsCrouched
            ? player.tuning.burstMultiplier : 1;
        public Vector3? SensorPosition { get; private set; }
        /// <summary>Direction and distance sampled with the pulse, relative to the camera at that instant.</summary>
        public Vector3? SensorLocalOffset { get; private set; }
        public float SensorPulseAge => SkillActive ? Mathf.Max(0, player.tuning.sensorInterval - sensorNext) : 0;

        public void Tick(float delta, bool canUse)
        {
            if (!player.Level.game.CanAct || delta <= 0) return;
            if (active > 0)
            {
                float elapsed = Mathf.Min(delta, active);
                active = Mathf.Max(0, active - delta);
                if (active <= 0)
                {
                    EndActive();
                    cooldown = Mathf.Max(0, cooldown - (delta - elapsed));
                }
                else if (player.Level.game.Equipped == Skill.HunterSensor)
                {
                    sensorNext -= delta;
                    if (sensorNext <= 0)
                    {
                        // Keep pulse phase across uneven frames; sample current position once after a long frame.
                        float interval = player.tuning.sensorInterval;
                        sensorNext += (Mathf.Floor(-sensorNext / interval) + 1) * interval;
                        ReadSensor();
                    }
                }
            }
            else cooldown = Mathf.Max(0, cooldown - delta);
            if (!canUse && FlashlightOn) SetLight(LightMode.Off);
            if (!ScannerOn) scannerRest = Mathf.Max(0, scannerRest - delta);
            if (!canUse) return;

            var input = player.input;
            if (input.Ability.WasPressedThisFrame()) Activate();
            if (input.SelectEmp.WasPressedThisFrame()) Select(SupportItem.Emp);
            if (input.SelectStun.WasPressedThisFrame()) Select(SupportItem.Stun);
            if (input.SelectDecoy.WasPressedThisFrame()) Select(SupportItem.Decoy);
            if (input.SelectSmoke.WasPressedThisFrame()) Select(SupportItem.Smoke);
            if (input.UseItem.WasPressedThisFrame()) UseItem();
            if (input.Flashlight.WasPressedThisFrame()) ToggleFlashlight();
            else if (input.Scanner.WasPressedThisFrame()) ToggleScanner();
            if (FlashlightOn) scannerLight.transform.rotation = player.view.transform.rotation;
            if (ScannerOn)
            {
                RefreshScanner(true);
                scannerTime += delta;
                // GDD 4.4.4 yêu cầu quét liên tục. Giữ đèn bật thì tín hiệu lặp lại sau mỗi chu kỳ.
                if (scannerTime >= player.tuning.scannerExposure)
                {
                    scannerTime %= player.tuning.scannerExposure;
                    player.Level.hunter.ReceiveScannerSignal(player.transform.position, player.tuning.scannerSignalRadius);
                    player.Level.game.Notify(scannerAlert ? "Máy quét tiếp tục phát tín hiệu điện từ." : "Máy quét đã phát tín hiệu điện từ.");
                    scannerAlert = true;
                }
            }
        }

        private void Activate()
        {
            var game = player.Level.game;
            string name = SkillName(game.Equipped);
            if (game.Equipped == Skill.None) return;
            if (active > 0)
            {
                game.Notify($"{name} đang hiệu lực, còn {Mathf.CeilToInt(active)} s.");
                return;
            }
            if (cooldown > 0)
            {
                game.Notify($"{name} đang hồi, dùng lại sau {Mathf.CeilToInt(cooldown)} s.");
                return;
            }
            var tuning = player.tuning;
            switch (game.Equipped)
            {
                case Skill.BurstSprint when player.Grounded && !player.IsCrouched:
                    active = tuning.BurstDuration(player.Upgraded(Skill.BurstSprint));
                    game.Notify($"{SkillName(Skill.BurstSprint)}: tăng tốc {active:0} s.", 1.5f);
                    break;
                case Skill.BurstSprint:
                    game.Notify($"Không dùng {SkillName(Skill.BurstSprint)} khi đang cúi hoặc trên không.");
                    break;
                case Skill.Dash:
                    if (player.TryDash(out string blocked)) cooldown = tuning.DashCooldown(player.Upgraded(Skill.Dash));
                    else game.Notify($"Không lướt được: {blocked}.");
                    break;
                case Skill.HunterSensor:
                    active = tuning.SensorDuration(player.Upgraded(Skill.HunterSensor));
                    sensorNext = tuning.sensorInterval;
                    ReadSensor();
                    game.Notify(SensorPosition.HasValue ? $"{SkillName(Skill.HunterSensor)}: đã định vị Hunter." : $"{SkillName(Skill.HunterSensor)}: không có Hunter trong {tuning.SensorRange(player.Upgraded(Skill.HunterSensor)):0} m.", 2);
                    break;
            }
        }

        public static string SkillName(Skill skill) => skill == Skill.None ? "Kỹ năng" : MenuPresenter.SkillLabel(skill);

        /// <summary>Tên hiển thị tiếng Việt theo GDD 4.4.4 và mockup Túi đồ (UI tr. 16): Bẫy EMP, Bom choáng, Bom khói, Giáp.</summary>
        public static string ItemName(SupportItem item) => item switch
        {
            SupportItem.Emp => "Bẫy EMP", SupportItem.Stun => "Bom choáng", SupportItem.Decoy => "Mồi nhử",
            SupportItem.Smoke => "Bom khói", _ => "Giáp"
        };

        private void Select(SupportItem item)
        {
            SelectedItem = item;
            player.Level.game.Notify($"Chọn {ItemName(item)} (còn {player.Level.game.Inventory.Count(item)}). Q để dùng.", 2);
        }

        private void ReadSensor()
        {
            Vector3 position = player.Level.hunter.transform.position;
            Vector3 relative = position - player.transform.position;
            SensorPosition = relative.sqrMagnitude <= Mathf.Pow(player.tuning.SensorRange(player.Upgraded(Skill.HunterSensor)), 2) ? position : null;
            SensorLocalOffset = SensorPosition.HasValue ? Quaternion.Inverse(player.view.Heading) * relative : null;
            if (sensorMarker == null) return;
            sensorMarker.SetActive(SensorPosition.HasValue);
            if (SensorPosition.HasValue) sensorMarker.transform.position = position + Vector3.up * 2.25f;
        }

        private void EndActive()
        {
            active = 0;
            SensorPosition = null;
            SensorLocalOffset = null;
            sensorNext = 0;
            if (sensorMarker != null) sensorMarker.SetActive(false);
            cooldown = player.Level.game.Equipped switch
            {
                Skill.BurstSprint => player.tuning.BurstCooldown(player.Upgraded(Skill.BurstSprint)),
                Skill.HunterSensor => player.tuning.SensorCooldown(player.Upgraded(Skill.HunterSensor)),
                _ => cooldown
            };
        }

        private void ToggleFlashlight() =>
            SetLight(mode == LightMode.Normal ? LightMode.Off : LightMode.Normal);

        private void ToggleScanner()
        {
            if (scannerRest > 0)
            {
                player.Level.game.Notify($"Máy quét đang hồi, bật lại sau {Mathf.CeilToInt(scannerRest)} s.");
                return;
            }
            SetLight(ScannerOn ? LightMode.Off : LightMode.Scan);
        }

        private void SetLight(LightMode next)
        {
            if (mode == LightMode.Scan)
            {
                scannerRest = player.tuning.scannerCooldown;
                RefreshScanner(false);
            }
            mode = next;
            scannerTime = 0;
            scannerAlert = false;
            if (scannerLight != null)
            {
                scannerLight.range = player.tuning.scannerRange;
                scannerLight.spotAngle = player.tuning.scannerAngle;
                scannerLight.innerSpotAngle = scannerLight.spotAngle * 0.6f;
                scannerLight.intensity = next == LightMode.Scan ? player.tuning.scannerIntensity : player.tuning.flashlightIntensity;
                scannerLight.color = next == LightMode.Scan ? new Color(0.3f, 0.92f, 1) : new Color(1, 0.96f, 0.87f);
                scannerLight.enabled = next != LightMode.Off;
            }
        }

        private void RefreshScanner(bool enabled)
        {
            foreach (var interactable in player.Level.interactions)
            {
                if (interactable is not (DataPickup or SupportPickup)) continue;
                bool scanned = enabled && interactable.isActiveAndEnabled && InBeam(interactable.Point);
                if (interactable is DataPickup data) data.SetScanned(scanned);
                else if (interactable is SupportPickup pickup) pickup.SetScanned(scanned);
            }
        }

        private bool InBeam(Vector3 target)
        {
            var source = scannerLight.transform;
            var offset = target - source.position;
            return offset.sqrMagnitude <= scannerLight.range * scannerLight.range &&
                Vector3.Angle(source.forward, offset) <= scannerLight.spotAngle * 0.5f &&
                HunterPerception.IsClear(source.position, target, player.Level.worldMask) &&
                !SupportDevice.SmokeBlocks(source.position, target);
        }

        internal bool TryPlaceEmp(Vector3 direction, out Vector3 position)
        {
            position = default;
            const QueryTriggerInteraction ignore = QueryTriggerInteraction.Ignore;
            var mask = player.Level.worldMask;
            Vector3 half = DeviceEffects.EmpHalfSize;
            float reach = Mathf.Abs(direction.x) * half.x + Mathf.Abs(direction.z) * half.z + 0.4f;
            Vector3 start = player.Eye + direction * reach;
            if (Physics.Linecast(player.Eye, start, mask, ignore) ||
                !Physics.Raycast(start, Vector3.down, out var ground, 2.5f, mask, ignore) ||
                ground.normal.y < 0.6f) return false;

            // Chừa 2 cm dưới đáy để không tính mặt sàn là vật cản. Kiểm tra cả hai mép cửa.
            var center = ground.point + Vector3.up * (half.y + 0.02f);
            if (Physics.CheckBox(center, half, Quaternion.identity, mask, ignore)) return false;
            // Đo cao độ cả bốn góc. Vạch nổi trên sàn có pháp tuyến nghiêng dù sàn phẳng.
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = ground.point + new Vector3(x * half.x, 0.02f, z * half.z);
                if (!Physics.Raycast(corner, Vector3.down, 0.04f, mask, ignore)) return false;
            }
            position = ground.point + Vector3.up * DeviceEffects.EmpGroundOffset;
            return true;
        }

        internal void UseItem()
        {
            var level = player.Level;
            var inventory = level.game.Inventory;
            if (inventory.Count(SelectedItem) == 0)
            {
                level.game.Notify($"Không còn {ItemName(SelectedItem)}. Tìm thêm trên map.");
                return;
            }
            Vector3 direction = player.view.Heading * Vector3.forward;
            if (SelectedItem == SupportItem.Emp)
            {
                if (!TryPlaceEmp(direction, out var position))
                {
                    level.game.Notify("Cần mặt sàn phẳng và đủ chỗ để đặt bẫy EMP.");
                    return;
                }
                SupportDevice.Spawn(level, player.tuning, SelectedItem, position, Vector3.zero);
            }
            else
            {
                SupportDevice.Spawn(level, player.tuning, SelectedItem, player.Eye, direction * player.tuning.throwSpeed + Vector3.up * player.tuning.throwLift);
            }
            inventory.Use(SelectedItem);
            player.Perform(SelectedItem == SupportItem.Emp ? TayGesture.PlaceMine : TayGesture.Throw);
            level.game.Notify(SelectedItem == SupportItem.Emp
                ? $"Đã đặt Bẫy EMP. Hunter đi qua trong {player.tuning.empRadius:0} m sẽ chậm {(1 - player.tuning.empSlow) * 100:0}% trong {player.tuning.empSeconds:0} s."
                : $"Đã ném {ItemName(SelectedItem)}.", 2.5f);
        }

        public void OnCaptured()
        {
            if (active > 0) EndActive();
            SetLight(LightMode.Off);
        }

        public void ResetRun()
        {
            EndActive();
            cooldown = 0;
            SetLight(LightMode.Off);
            scannerRest = 0;
            SelectedItem = SupportItem.Emp;
        }
    }
}
