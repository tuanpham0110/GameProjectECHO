using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectEcho
{
    [Serializable]
    public sealed class LevelRecord
    {
        public string id;
        public float bestRemaining;
        /// <summary>Số sao tốt nhất (GDD 6.8.7: chơi lại đạt kết quả tốt hơn thì cập nhật). Có từ phiên bản 2.</summary>
        public int bestStars;
    }

    [Serializable]
    public sealed class SaveProfile
    {
        public int version = SaveSystem.CurrentVersion;
        public List<LevelRecord> completed = new();
        public List<Skill> unlocked = new();
        public Skill lastSkill;
        /// <summary>Tổng xu tích lũy (GDD 4.4.5, 2.9.1 Resources). Có từ phiên bản 2.</summary>
        public int coins;
    }

    public sealed class SaveSystem
    {
        /// <summary>Phiên bản định dạng hồ sơ hiện tại. Hồ sơ cũ hơn vẫn đọc được; hồ sơ mới hơn (bản game sau) không bị ghi đè.</summary>
        public const int CurrentVersion = 2;
        private readonly string path;
        public SaveSystem(string directory) => path = Path.Combine(directory, "echo-profile.json");

        public SaveProfile Load() => Read(path) ?? Read(path + ".bak") ?? new SaveProfile();

        public static bool IsValidSkill(Skill skill) => skill is Skill.BurstSprint or Skill.Dash or Skill.HunterSensor;

        public bool Save(SaveProfile profile)
        {
            string temporary = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temporary, JsonUtility.ToJson(profile, true));
                if (File.Exists(path))
                {
                    // Hồ sơ hiện tại đọc được thì giữ làm .bak; không đọc được (hỏng hoặc của phiên bản mới hơn) thì cất sang
                    // .unreadable thay vì xóa, để còn khôi phục tay.
                    if (Read(path) != null) File.Replace(temporary, path, path + ".bak");
                    else File.Replace(temporary, path, path + ".unreadable");
                }
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Project ECHO: Không ghi được hồ sơ. {exception.Message}");
                return false;
            }
        }

        private static SaveProfile Read(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                var profile = JsonUtility.FromJson<SaveProfile>(File.ReadAllText(file));
                if (profile == null || profile.version < 1 || profile.version > CurrentVersion) return null;
                profile.completed ??= new List<LevelRecord>();
                profile.completed.RemoveAll(record => record == null || string.IsNullOrWhiteSpace(record.id));
                // v1 → v2: hồ sơ cũ không ghi sao và số lần bị bắt. Level đã hoàn thành chắc chắn đạt ít nhất 1 sao
                // (GDD 6.8.7); xu chưa từng được cộng nên bắt đầu từ 0.
                if (profile.version < 2)
                {
                    foreach (var record in profile.completed) record.bestStars = 1;
                    profile.coins = 0;
                }
                foreach (var record in profile.completed) record.bestStars = Mathf.Clamp(record.bestStars, 1, 3);
                profile.coins = Mathf.Max(0, profile.coins);
                profile.version = CurrentVersion;
                profile.unlocked ??= new List<Skill>();
                profile.unlocked.RemoveAll(skill => !IsValidSkill(skill));
                if (!IsValidSkill(profile.lastSkill)) profile.lastSkill = Skill.None;
                return profile;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return null;
            }
        }
    }
}
