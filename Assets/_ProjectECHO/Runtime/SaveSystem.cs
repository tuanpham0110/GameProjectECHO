using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        /// <summary>Kỹ năng đã mua nâng cấp (GDD 4.1.7: một bậc "cơ chế nâng cấp" mỗi kỹ năng). Có từ phiên bản 3.</summary>
        public List<Skill> upgrades = new();
        /// <summary>
        /// ID dữ liệu cốt truyện TAY từng nhặt (GDD 6.8.2 phần thưởng cốt truyện; màn Arc "Vật phẩm cốt truyện"). Giữ lại cả khi
        /// lượt chơi thất bại hoặc bị bắt mất gói dữ liệu, vì thông tin đã đọc. Có từ phiên bản 3.
        /// </summary>
        public List<string> lore = new();
    }

    public sealed class SaveSystem
    {
        /// <summary>Phiên bản định dạng hồ sơ hiện tại. Hồ sơ cũ hơn vẫn đọc được; hồ sơ mới hơn (bản game sau) không bị ghi đè.</summary>
        public const int CurrentVersion = 3;
        private readonly string path;
        public SaveSystem(string directory) => path = Path.Combine(directory, "echo-profile.json");

        // Windows 0.1 lưu dưới LocalLow/DefaultCompany/ProjectECHO. Chỉ đọc hồ sơ cũ
        // khi chưa có hồ sơ 1.0. Lần lưu tiếp theo luôn ghi vào thư mục mới.
        private string legacyPath;
        internal static SaveSystem ForPlayer(string directory)
        {
            var save = new SaveSystem(directory);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var product = new DirectoryInfo(directory);
            if (product.Name == "ProjectECHO" && product.Parent?.Name == Application.companyName &&
                product.Parent.Parent is DirectoryInfo root)
                save.legacyPath = Path.Combine(root.FullName, "DefaultCompany", product.Name, Path.GetFileName(save.path));
#endif
            return save;
        }

        public SaveProfile Load()
        {
            string source = legacyPath != null && !File.Exists(path) && !File.Exists(path + ".bak") ? legacyPath : path;
            return Read(source) ?? Read(source + ".bak") ?? new SaveProfile();
        }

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
                // v2 → v3: chưa có nâng cấp và dữ liệu cốt truyện. Chỉ lọc kỹ năng không hợp lệ và trùng lặp; không đối chiếu với
                // danh sách đã mở vì Burst Sprint ở Office được mở theo tiến trình (Campaign.EarnedBefore), không nằm trong unlocked.
                profile.upgrades ??= new List<Skill>();
                profile.upgrades.RemoveAll(skill => !IsValidSkill(skill));
                profile.upgrades = profile.upgrades.Distinct().ToList();
                profile.lore ??= new List<string>();
                profile.lore.RemoveAll(string.IsNullOrWhiteSpace);
                profile.lore = profile.lore.Distinct().ToList();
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
