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
    }

    [Serializable]
    public sealed class SaveProfile
    {
        public int version = SaveSystem.CurrentVersion;
        public List<LevelRecord> completed = new();
        public List<Skill> unlocked = new();
        public Skill lastSkill;
    }

    public sealed class SaveSystem
    {
        /// <summary>Phiên bản định dạng hồ sơ hiện tại. Hồ sơ cũ hơn vẫn đọc được; hồ sơ mới hơn (bản game sau) không bị ghi đè.</summary>
        public const int CurrentVersion = 1;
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
                profile.version = CurrentVersion;
                profile.completed ??= new List<LevelRecord>();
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
