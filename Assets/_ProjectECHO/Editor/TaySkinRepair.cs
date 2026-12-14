using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace ProjectEcho.Editor
{
    /// <summary>Chỉ bù các điểm trống trên đúng bản Idle bị lỗi. Khi Art thay FBX, giữ nguyên skin mới.</summary>
    internal static class TaySkinRepair
    {
        internal const string Table = OfficeLevelTools.Root + "/Editor/TAY_Cube012_Walk_weights.csv";
        private const string Source = "A776B92B6B4CD7788928FB95ABBD8A571F5911E519D09FF34A43028561EC5C1E";

        internal static bool IsOriginal(string path)
        {
            using var hash = SHA256.Create();
            using var stream = File.OpenRead(path);
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") == Source;
        }

        // Import FBX: cm sang m, đảo trục X. Cùng một điểm có thể tách thành nhiều đỉnh ở biên UV.
        internal static Vector3Int Key(Vector3 point) => Vector3Int.RoundToInt(point * 10000000);

        internal static Dictionary<Vector3Int, BoneWeight> Read(Transform[] bones)
        {
            using var file = File.OpenText(Table);
            int[] indices = file.ReadLine().Split(',').Skip(4).Select(name => Array.FindIndex(bones, b => b.name == name)).ToArray();
            if (indices.Length != 4 || indices.Any(i => i < 0)) throw new InvalidDataException("TAY: thiếu xương Cube.012.");
            var result = new Dictionary<Vector3Int, BoneWeight>();
            while (file.ReadLine() is string line)
            {
                var fields = line.Split(',');
                float Value(int i) => float.Parse(fields[i], CultureInfo.InvariantCulture);
                var point = new Vector3(-Value(1), Value(2), Value(3)) * 0.01f;
                var order = Enumerable.Range(0, 4).OrderByDescending(i => Value(i + 4)).ToArray();
                var weights = order.Select(i => Value(i + 4)).ToArray();
                if (weights.Any(w => !(w >= 0 && w <= 1)) || Mathf.Abs(weights.Sum() - 1) > 0.00001f)
                    throw new InvalidDataException("TAY: sai trọng số tại điểm " + fields[0]);
                result.Add(Key(point), new BoneWeight
                {
                    boneIndex0 = indices[order[0]], weight0 = weights[0],
                    boneIndex1 = indices[order[1]], weight1 = weights[1],
                    boneIndex2 = indices[order[2]], weight2 = weights[2],
                    boneIndex3 = indices[order[3]], weight3 = weights[3]
                });
            }
            return result;
        }

        internal static void Apply(GameObject root)
        {
            var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "Cube.012");
            var mesh = skin.sharedMesh;
            var points = mesh.vertices;
            var weights = mesh.boneWeights;
            var bones = skin.bones;
            var repair = Read(bones);
            var matched = new HashSet<Vector3Int>();
            for (int i = 0; i < points.Length; i++)
            {
                var key = Key(points[i]);
                if (!repair.TryGetValue(key, out var restored)) continue;
                if (bones[weights[i].boneIndex0].name != "mixamorig:Hips" || weights[i].weight0 != 1)
                    throw new InvalidDataException("TAY: điểm cần bù đã có trọng số riêng.");
                weights[i] = restored;
                matched.Add(key);
            }
            if (matched.Count != 446 || repair.Count != 446) throw new InvalidDataException("TAY: cần khớp đúng 446 điểm Cube.012.");
            mesh.boneWeights = weights;
        }
    }
}
