using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectEcho
{
    /// <summary>
    /// Sơ đồ phòng/lối đi trên mini-map (UI Design Full tr. 9). Dựng một lần cho mỗi màn, từ chính level đang chơi:
    /// nền mờ là vùng NavMesh đi được, nét sáng là tường và đồ cao (collider của worldMask ở tầm 1,8–2,3 m trên sàn).
    /// Ở tầm này bàn, phần lớn ghế và vật nhặt không hiện; tủ rack phòng server vẫn hiện vì chúng tạo lối đi. Cửa (cánh chặn của <see cref="OfficeDoor"/>) bị bỏ qua nên lối
    /// qua cửa hiện thành khe, kể cả khi cửa đang đóng. Chỉ có hình học tĩnh: không có Hunter hay vật phẩm.
    /// Phần va chạm chia theo hàng qua <see cref="Step"/>, để không frame nào đứng lâu.
    /// </summary>
    public sealed class MinimapPlan
    {
        public const float Cell = 0.25f;
        private const float ProbeLow = 1.8f, ProbeHigh = 2.3f;
        private static readonly Color32 Floor = new(90, 220, 240, 16);
        private static readonly Color32 Wall = new(110, 235, 255, 170);

        public Texture2D Texture { get; }
        /// <summary>Vùng XZ mà texture phủ (x → u, z → v).</summary>
        public Rect Area { get; }
        public bool Done => row >= height;
        /// <summary>Tổng thời gian dựng (ms) và số frame đã dùng, để đo trong log.</summary>
        public double WorkMilliseconds { get; private set; }
        public int Frames { get; private set; }

        private readonly int width, height;
        private readonly Color32[] pixels;
        private readonly float floor;
        private readonly int mask;
        private readonly HashSet<Collider> doors = new();
        private readonly Collider[] hits = new Collider[8];
        private int row;

        public MinimapPlan(LevelManager level)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            floor = level.playerSpawn.position.y;
            mask = level.worldMask;
            var mesh = NavMesh.CalculateTriangulation();
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            foreach (var v in mesh.vertices)
            {
                if (v.y > floor + 0.6f) continue;
                min = Vector2.Min(min, new Vector2(v.x, v.z));
                max = Vector2.Max(max, new Vector2(v.x, v.z));
            }
            if (min.x > max.x) min = max = new Vector2(level.playerSpawn.position.x, level.playerSpawn.position.z);
            // Thêm lề để thấy tường bao ngoài vùng đi được.
            min -= Vector2.one * 1.5f;
            max += Vector2.one * 1.5f;
            width = Mathf.CeilToInt((max.x - min.x) / Cell);
            height = Mathf.CeilToInt((max.y - min.y) / Cell);
            Area = new Rect(min, new Vector2(width, height) * Cell);
            pixels = new Color32[width * height];

            for (int t = 0; t + 2 < mesh.indices.Length; t += 3)
            {
                Vector3 a = mesh.vertices[mesh.indices[t]], b = mesh.vertices[mesh.indices[t + 1]], c = mesh.vertices[mesh.indices[t + 2]];
                if (Mathf.Max(a.y, b.y, c.y) > floor + 0.6f) continue;
                Fill(new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z));
            }

            foreach (var door in Object.FindObjectsByType<OfficeDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (door.panel != null) doors.UnionWith(door.panel.GetComponentsInChildren<Collider>(true));

            Texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Minimap plan",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            WorkMilliseconds = clock.Elapsed.TotalMilliseconds;
        }

        /// <summary>Quét va chạm thêm <paramref name="rows"/> hàng; hàng cuối cùng thì nạp texture.</summary>
        public void Step(int rows)
        {
            if (Done) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Frames++;
            var half = new Vector3(Cell * 0.5f, (ProbeHigh - ProbeLow) * 0.5f, Cell * 0.5f);
            float y = floor + (ProbeLow + ProbeHigh) * 0.5f;
            int end = Mathf.Min(height, row + rows);
            for (; row < end; row++)
            for (int x = 0; x < width; x++)
            {
                var centre = new Vector3(Area.xMin + (x + 0.5f) * Cell, y, Area.yMin + (row + 0.5f) * Cell);
                if (Blocked(centre, half)) pixels[row * width + x] = Wall;
            }
            if (Done)
            {
                Texture.SetPixels32(pixels);
                Texture.Apply(false, true);
            }
            WorkMilliseconds += clock.Elapsed.TotalMilliseconds;
        }

        /// <summary>Vị trí chuẩn hóa (0–1) của một điểm thế giới trên texture.</summary>
        public Vector2 Normalized(Vector3 world) => new((world.x - Area.xMin) / Area.width, (world.z - Area.yMin) / Area.height);

        private bool Blocked(Vector3 centre, Vector3 half)
        {
            int count = Physics.OverlapBoxNonAlloc(centre, half, hits, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!doors.Contains(hits[i])) return true;
            return false;
        }

        private void Fill(Vector2 a, Vector2 b, Vector2 c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x, c.x) - Area.xMin) / Cell));
            int x1 = Mathf.Min(width - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x, c.x) - Area.xMin) / Cell));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y, c.y) - Area.yMin) / Cell));
            int y1 = Mathf.Min(height - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y, c.y) - Area.yMin) / Cell));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(Area.xMin + (x + 0.5f) * Cell, Area.yMin + (y + 0.5f) * Cell);
                float d1 = Side(p, a, b), d2 = Side(p, b, c), d3 = Side(p, c, a);
                bool negative = d1 < 0 || d2 < 0 || d3 < 0, positive = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(negative && positive)) pixels[y * width + x] = Floor;
            }
        }

        private static float Side(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

        public void Release()
        {
            if (Texture == null) return;
            if (Application.isPlaying) Object.Destroy(Texture);
            else Object.DestroyImmediate(Texture);
        }
    }
}
