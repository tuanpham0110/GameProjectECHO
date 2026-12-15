using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProjectEcho.Editor
{
    /// <summary>
    /// Hình dáng các đối tượng gameplay của Office (review map 2026-12-10, M03): gói dữ liệu, vật phẩm hỗ trợ, Data Relay và cổng
    /// thoát. Thay khối hộp/trụ tạm bằng mesh nhiều cạnh vát góc cùng phong cách icon HUD (UI Resources/item_*.png, card_*.png):
    /// riêng gói dữ liệu dùng tím và cam theo GDD, đạo cụ khác dùng thân kim loại xám xanh đậm, dải phát sáng cyan, điểm nhấn magenta. Giữ nguyên kích thước tương tác, collider và
    /// các tham chiếu gameplay (màn năng lượng Relay, máy chắn lối và đèn mở của cổng).
    /// </summary>
    internal static class OfficeProps
    {
        internal const string Folder = OfficeLevelTools.AssetsFolder + "/Props";
        /// <summary>Con chứa phần hình mới; tăng số khi đổi hình để prefab cũ được dựng lại.</summary>
        internal const string LookName = "Look v3";
        private const string RelayLook = "Relay field v1";
        private const string ExitLook = "Exit console v1";
        /// <summary>Renderer có tên bắt đầu bằng chữ này đổi màu theo loại vật phẩm (Decoy, Khói, Giáp dùng chung prefab).</summary>
        internal const string AccentPrefix = "Accent";

        [MenuItem("Tools/Project ECHO/Upgrade Gameplay Props", priority = 18)]
        public static void UpgradeFromMenu() => UpgradePrefabs();

        /// <summary>Dựng lại phần hình của các prefab đã có (prefab chưa có thì OfficeSceneFactory tạo mới bằng các hàm Build bên dưới).</summary>
        internal static void UpgradePrefabs()
        {
            Upgrade("Mission Data", BuildData, "Data v5");
            Upgrade("EMP Mine Pickup", root => BuildSupport(root, SupportItem.Emp));
            Upgrade("Stun Grenade Pickup", root => BuildSupport(root, SupportItem.Stun));
            Upgrade("Data Relay", BuildRelay, RelayLook);
            Upgrade("Exit Gate", BuildExit, ExitLook);
            AssetDatabase.SaveAssets();
        }

        private static void Upgrade(string prefab, Action<Transform> build, string version = LookName)
        {
            string path = $"{OfficeLevelTools.Root}/Prefabs/{prefab}.prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.transform.Find(version) != null) return;
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                build(contents.transform);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>Gỡ phần hình cũ (con có renderer/collider hoặc nhóm hình cũ), giữ lại các con gameplay được giữ tên.</summary>
        private static Transform Reset(Transform root, params string[] keep)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                if (Array.IndexOf(keep, child.name) >= 0) continue;
                Object.DestroyImmediate(child.gameObject);
            }
            foreach (var collider in root.GetComponents<Collider>()) Object.DestroyImmediate(collider);
            var look = new GameObject(LookName).transform;
            look.SetParent(root, false);
            return look;
        }

        // ───────────────────────────── Gói dữ liệu ─────────────────────────────

        /// <summary>
        /// Thẻ dữ liệu 0,40 × 0,12 × 0,28 m (vừa ngăn kéo 0,52 m): thân tím vát góc, mặt kính và viền cam; vòng hologram
        /// mảnh phía trên và cột sáng mờ dần lên trên (thay cột trụ đặc) để thấy từ xa sau bàn ghế, không đổ bóng.
        /// </summary>
        internal static void BuildData(Transform root)
        {
            var look = Reset(root);
            look.name = "Data v5";
            var models = new GameObject[Enum.GetValues(typeof(MissionDataType)).Length];
            foreach (MissionDataType type in Enum.GetValues(typeof(MissionDataType)))
            {
                var group = models[(int)type] = new GameObject(type.ToString());
                group.transform.SetParent(look, false);
                group.SetActive(type == MissionDataType.ResearchFile);
                if (type == MissionDataType.ResearchFile) BuildFile(group.transform);
                else BuildEvidence(group.transform, type);
            }
            root.GetComponent<DataPickup>().models = models;
            var ring = new MeshBuild();
            ring.Torus(0.17f, 0.006f, 40, 6, Matrix4x4.Translate(Vector3.up * 0.2f));
            Part(look, "Holo ring", ring, "Data", Additive("Prop holo cyan", new Color(0.2f, 0.95f, 1f, 1), null), false);
            Beam(look, "Beacon", 0.26f, 1.9f, 0.1f, "Data", new Color(0.25f, 1f, 0.95f, 1));
        }

        // GDD 4.4.2, tr. 48. Tách khỏi vật liệu của Relay, cổng thoát và vật phẩm hỗ trợ.
        private static Material DataBody() => Lit("Data violet", new Color(0.32f, 0.22f, 0.52f), 0.35f, 0.58f);
        private static Material DataAccent() => Lit("Data amber", new Color(1, 0.36f, 0.08f), 0, 0.6f, new Color(1.4f, 0.24f, 0.025f));

        private static void BuildFile(Transform look)
        {
            var body = new MeshBuild();
            body.Bevel(Chamfered(0.40f, 0.28f, 0.05f), -0.06f, 0.12f, 0.016f);
            body.Bevel(Chamfered(0.12f, 0.05f, 0.012f), -0.03f, 0.05f, 0.008f, Matrix4x4.Translate(new Vector3(0.21f, 0, 0)));
            Part(look, "Body", body, "Data", DataBody());
            var glass = new MeshBuild();
            glass.Bevel(Chamfered(0.27f, 0.17f, 0.03f), 0.058f, 0.012f, 0.004f, Matrix4x4.Translate(new Vector3(-0.02f, 0, 0)));
            Part(look, "Glass", glass, "Data", Lit("Prop dark glass", new Color(0.02f, 0.05f, 0.07f), 0.1f, 0.92f));
            var strip = new MeshBuild();
            strip.Bevel(Chamfered(0.30f, 0.022f, 0.008f), 0.05f, 0.016f, 0.004f, Matrix4x4.Translate(new Vector3(-0.02f, 0, 0.115f)));
            strip.Bevel(Chamfered(0.30f, 0.022f, 0.008f), 0.05f, 0.016f, 0.004f, Matrix4x4.Translate(new Vector3(-0.02f, 0, -0.115f)));
            strip.Bevel(Chamfered(0.012f, 0.2f, 0.004f), -0.02f, 0.04f, 0.003f, Matrix4x4.Translate(new Vector3(0.201f, 0, 0)));
            Part(look, "Glow", strip, "Data", DataAccent());
            var tab = new MeshBuild();
            tab.Bevel(Chamfered(0.05f, 0.03f, 0.008f), 0.05f, 0.018f, 0.004f, Matrix4x4.Translate(new Vector3(-0.155f, 0, 0.115f)));
            Part(look, "Tab", tab, "Data", DataAccent());
        }

        // GDD tr. 48. Đáy ở y = -0,06 m, vừa ngăn kéo. Các nhóm dùng chung vòng hologram và cột sáng.
        private static void BuildEvidence(Transform parent, MissionDataType type)
        {
            var shell = new MeshBuild();
            var signal = new MeshBuild();
            var trim = new MeshBuild();
            static Matrix4x4 At(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));
            static void Mark(MeshBuild mesh, float x, float z, float width, float depth) =>
                mesh.Bevel(Chamfered(width, depth, 0.004f), -0.022f, 0.005f, 0.001f, At(x, 0, z));

            if (type == MissionDataType.MemoryFragment)
            {
                shell.Bevel(Regular(8, 0.136f, 22.5f), -0.06f, 0.058f, 0.012f);
                trim.Torus(0.089f, 0.007f, 24, 6, Matrix4x4.identity);
                signal.Bevel(Chamfered(0.104f, 0.104f, 0.01f), -0.052f, 0.104f, 0.006f,
                    Matrix4x4.TRS(Vector3.up * 0.095f, Quaternion.Euler(20, 30, 12), Vector3.one));
                for (int i = 0; i < 6; i++)
                {
                    var rotation = Quaternion.Euler(0, i * 60, 0);
                    var p = rotation * new Vector3(0.108f, 0.05f + i % 3 * 0.033f, 0);
                    trim.Bevel(Chamfered(0.012f, 0.04f, 0.003f), 0, 0.028f, 0.002f, Matrix4x4.TRS(p, rotation, Vector3.one));
                }
            }
            else if (type == MissionDataType.DnaSample)
            {
                // Ống ngang với nắp, hai ray bảo vệ và lõi xoắn kép.
                var axis = Matrix4x4.Rotate(Quaternion.Euler(0, 0, -90));
                foreach (int side in new[] { -1, 1 })
                {
                    shell.Bevel(Regular(12, 0.06f, 0), side * 0.149f - 0.032f, 0.064f, 0.008f, axis);
                    trim.Bevel(Regular(12, 0.061f, 0), side * 0.139f - 0.006f, 0.012f, 0.002f, axis);
                    shell.Bevel(Chamfered(0.25f, 0.014f, 0.003f), -0.009f, 0.018f, 0.003f, At(0, 0, side * 0.048f));
                    for (int i = 0; i < 24; i++)
                    {
                        float angle = i * Mathf.PI / 6;
                        var point = At((i - 11.5f) * 0.01f, side * 0.023f * Mathf.Sin(angle), side * 0.023f * Mathf.Cos(angle));
                        signal.Bevel(Regular(6, 0.01f, 0), -0.009f, 0.018f, 0.003f, point);
                    }
                }
            }
            else
            {
                shell.Bevel(Chamfered(0.36f, 0.218f, 0.026f), -0.06f, 0.04f, 0.006f);
                Mark(trim, 0, 0.087f, 0.31f, 0.012f);
                if (type == MissionDataType.CloneId)
                {
                    signal.Bevel(Regular(16, 0.034f, 0), -0.022f, 0.006f, 0.001f, At(-0.102f, 0, 0.029f));
                    Mark(signal, -0.102f, -0.035f, 0.096f, 0.04f);
                    for (int i = 0; i < 10; i++) Mark(signal, -0.018f + i * 0.018f, -0.03f, i % 3 == 0 ? 0.012f : 0.006f, 0.068f);
                    Mark(trim, 0.06f, 0.036f, 0.165f, 0.016f);
                }
                else
                {
                    signal.Torus(0.037f, 0.009f, 20, 6, At(-0.09f, -0.018f, 0.005f));
                    Mark(signal, 0.006f, 0.005f, 0.13f, 0.018f);
                    foreach (float x in new[] { 0.032f, 0.062f }) Mark(signal, x, -0.014f, 0.016f, 0.04f);
                    for (int i = 0; i < 6; i++) Mark(trim, 0.111f + i % 2 * 0.026f, 0.024f - i / 2 * 0.026f, 0.021f, 0.021f);
                }
            }
            string group = "Data " + type;
            Part(parent, "Body", shell, group, DataBody());
            Part(parent, "Core", signal, group, DataAccent());
            Part(parent, "Trim", trim, group, DataAccent());
        }

        // ───────────────────────────── Vật phẩm hỗ trợ ─────────────────────────────

        /// <summary>
        /// Vật phẩm nổi 0,65 m trên đế chiếu hologram lục giác dưới sàn (dấu hiệu có chủ đích thay trụ trơn lơ lửng). Mìn EMP: đế bát
        /// giác, lõi phát sáng và bốn chấu như icon item_emp; lựu đạn: thân bát giác, ống năng lượng, chốt vòng như icon item_stun.
        /// </summary>
        internal static void BuildSupport(Transform root, SupportItem item)
        {
            var look = Reset(root);
            var metal = Lit("Prop gunmetal", new Color(0.13f, 0.16f, 0.2f), 0.75f, 0.58f);
            var dark = Lit("Prop graphite", new Color(0.07f, 0.08f, 0.1f), 0.5f, 0.45f);
            var cyanGlow = Lit("Prop cyan glow", new Color(0.1f, 0.85f, 0.92f), 0, 0.6f, new Color(0.1f, 1.6f, 1.6f));
            var magenta = Lit("Prop magenta glow", new Color(0.85f, 0.05f, 0.55f), 0, 0.6f, new Color(1.5f, 0.05f, 0.9f));
            string kind = item == SupportItem.Emp ? "Emp" : "Grenade";
            if (item == SupportItem.Emp)
            {
                var body = new MeshBuild();
                body.Bevel(Regular(8, 0.19f, 22.5f), -0.075f, 0.06f, 0.014f);
                for (int i = 0; i < 4; i++)
                {
                    float angle = 45 + 90 * i;
                    var place = Matrix4x4.TRS(Quaternion.Euler(0, angle, 0) * new Vector3(0, -0.03f, 0.165f), Quaternion.Euler(-18, angle, 0), Vector3.one);
                    body.Bevel(Chamfered(0.06f, 0.045f, 0.012f), 0, 0.1f, 0.01f, place);
                }
                Part(look, "Body", body, kind, metal);
                var core = new MeshBuild();
                core.Bevel(Regular(8, 0.115f, 22.5f), -0.02f, 0.055f, 0.012f);
                Part(look, "Core", core, kind, dark);
                var glow = new MeshBuild();
                glow.Bevel(Regular(8, 0.075f, 22.5f), 0.034f, 0.008f, 0.003f);
                for (int i = 0; i < 4; i++)
                {
                    float angle = 45 + 90 * i;
                    var place = Matrix4x4.TRS(Quaternion.Euler(0, angle, 0) * new Vector3(0, -0.02f, 0.142f), Quaternion.Euler(-18, angle, 0), Vector3.one);
                    glow.Bevel(Chamfered(0.016f, 0.012f, 0.004f), 0.01f, 0.07f, 0.003f, place);
                }
                Part(look, AccentPrefix + " glow", glow, kind, cyanGlow);
                var tabs = new MeshBuild();
                for (int i = 0; i < 4; i++)
                    tabs.Bevel(Chamfered(0.05f, 0.02f, 0.006f), -0.05f, 0.02f, 0.004f,
                        Matrix4x4.TRS(Quaternion.Euler(0, 90 * i, 0) * new Vector3(0, 0, 0.18f), Quaternion.Euler(0, 90 * i, 0), Vector3.one));
                Part(look, "Tabs", tabs, kind, magenta);
            }
            else
            {
                var body = new MeshBuild();
                body.Bevel(Regular(8, 0.058f, 22.5f), -0.14f, 0.065f, 0.014f);
                body.Bevel(Regular(8, 0.058f, 22.5f), 0.045f, 0.055f, 0.014f);
                body.Bevel(Regular(8, 0.03f, 22.5f), 0.098f, 0.03f, 0.006f);
                body.Bevel(Chamfered(0.024f, 0.018f, 0.005f), 0, 0.17f, 0.004f, Matrix4x4.TRS(new Vector3(0.066f, -0.08f, 0), Quaternion.Euler(0, 0, 4), Vector3.one));
                body.Torus(0.026f, 0.0045f, 20, 6, Matrix4x4.TRS(new Vector3(-0.035f, 0.13f, 0), Quaternion.Euler(0, 0, 70), Vector3.one));
                Part(look, "Body", body, kind, metal);
                var cell = new MeshBuild();
                cell.Bevel(Regular(8, 0.05f, 22.5f), -0.077f, 0.124f, 0.004f);
                cell.Bevel(Regular(8, 0.06f, 22.5f), -0.112f, 0.008f, 0.002f);
                Part(look, AccentPrefix + " cell", cell, kind, Lit("Prop energy cell", new Color(0.1f, 0.8f, 0.95f), 0, 0.85f, new Color(0.08f, 1.1f, 1.3f)));
                var tab = new MeshBuild();
                tab.Bevel(Chamfered(0.012f, 0.03f, 0.004f), -0.13f, 0.03f, 0.003f, Matrix4x4.TRS(new Vector3(0, 0, 0.057f), Quaternion.Euler(0, 90, 0), Vector3.one));
                Part(look, "Tab", tab, kind, magenta);
            }
            // Đế chiếu dưới sàn (vật phẩm đặt cao 0,65 m) và cột sáng mờ nối đế với vật phẩm.
            var pad = new MeshBuild();
            pad.Bevel(Regular(6, 0.27f, 30), -0.65f, 0.035f, 0.01f);
            Part(look, "Pad", pad, "Pad", dark);
            var rim = new MeshBuild();
            rim.Bevel(Regular(6, 0.285f, 30), -0.625f, 0.008f, 0.002f);
            rim.Bevel(Regular(6, 0.2f, 30), -0.612f, 0.004f, 0.001f);
            Part(look, AccentPrefix + " pad", rim, "Pad", cyanGlow);
            var beam = Beam(look, "Projection", 0.42f, 0.56f, -0.61f, "Pad", new Color(0.25f, 0.9f, 1f, 1));
            beam.name = AccentPrefix + " projection";
        }

        // ───────────────────────────── Data Relay ─────────────────────────────

        // Tên nhóm mesh "Exit" và "Relay" bên dưới giữ nguyên để dùng lại các asset hình của hai prefab.
        internal static void BuildRelay(Transform root)
        {
            // Chừa khoảng trống cho máy phát điện ở mép đông phòng server.
            const float scale = 0.8f;
            var look = Reset(root);
            look.name = RelayLook;
            look.localScale = Vector3.one * scale;
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.up * (1.315f * scale);
            box.size = new Vector3(3.2f, 2.63f, 0.6f) * scale;
            var frame = new MeshBuild();
            foreach (float x in new[] { -1.45f, 1.45f })
            {
                frame.Bevel(Chamfered(0.42f, 0.74f, 0.08f), 0, 0.14f, 0.03f, Matrix4x4.Translate(new Vector3(x, 0, 0)));
                frame.Bevel(Chamfered(0.3f, 0.6f, 0.06f), 0.14f, 2.3f, 0.03f, Matrix4x4.Translate(new Vector3(x, 0, 0)));
            }
            frame.Bevel(Chamfered(3.3f, 0.66f, 0.07f), 2.33f, 0.3f, 0.035f);
            frame.Bevel(Chamfered(2.62f, 0.62f, 0.04f), 0, 0.035f, 0.012f);
            Part(look, "Frame", frame, "Exit", Lit("Prop gunmetal", new Color(0.13f, 0.16f, 0.2f), 0.75f, 0.58f));
            var glow = new MeshBuild();
            foreach (float x in new[] { -1.29f, 1.29f })
            foreach (float z in new[] { -0.22f, 0.22f })
                glow.Bevel(Chamfered(0.02f, 0.03f, 0.006f), 0.25f, 2.0f, 0.006f, Matrix4x4.Translate(new Vector3(x, 0, z)));
            // Chevron "▼ ▼" trên hai mặt xà của trạm truyền.
            foreach (float z in new[] { -0.335f, 0.335f })
            foreach (float x in new[] { -0.22f, 0.22f })
            foreach (float side in new[] { -1f, 1f })
                glow.Bevel(Chamfered(0.17f, 0.012f, 0.004f), -0.016f, 0.032f, 0.003f,
                    Matrix4x4.TRS(new Vector3(x + side * 0.065f, 2.48f, z), Quaternion.Euler(0, 0, side * 35) * Quaternion.Euler(-90, 0, 0), Vector3.one));
            Part(look, "Guide lights", glow, "Exit", Lit("Prop cyan glow", new Color(0.1f, 0.85f, 0.92f), 0, 0.6f, new Color(0.1f, 1.6f, 1.6f)));

            // Màn năng lượng nhận trạng thái truyền của DataRelay. Chỉ collider trên root chặn di chuyển.
            var field = GameObject.CreatePrimitive(PrimitiveType.Cube);
            field.name = "Screen";
            Object.DestroyImmediate(field.GetComponent<Collider>());
            field.transform.SetParent(root, false);
            field.transform.localPosition = Vector3.up * (1.14f * scale);
            field.transform.localScale = new Vector3(2.6f, 2.28f, 0.21f) * scale;
            var screen = field.GetComponent<Renderer>();
            screen.sharedMaterial = Additive("Prop energy field", new Color(1f, 0.32f, 0.12f, 1), FieldTexture(), new Vector2(3, 3));
            screen.sharedMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            screen.shadowCastingMode = ShadowCastingMode.Off;
            root.GetComponent<DataRelay>().screen = screen;
        }

        // ───────────────────────────── Cổng thoát ─────────────────────────────

        internal static void BuildExit(Transform root)
        {
            var exit = root.GetComponent<ExitGate>();
            var look = Reset(root, "Exit passage");
            look.name = ExitLook;
            look.localScale = new Vector3(1.65f, 1.5f, 1.5f);
            BuildConsole(look);
            var box = look.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.up * 0.62f;
            box.size = new Vector3(1.27f, 1.24f, 0.65f);
            OfficeSceneFactory.ConfigureGateNavigation(look.gameObject);
            exit.barrier = look.gameObject;
            // Hạ cả ăng-ten xuống dưới sàn trước khi ẩn máy.
            exit.retractDistance = 1.69f * look.localScale.y + 0.04f;

            var open = new MeshBuild();
            foreach (float z in new[] { -0.335f, 0.335f })
                open.Bevel(Chamfered(1.7f, 0.016f, 0.006f), 2.38f, 0.035f, 0.006f, Matrix4x4.Translate(new Vector3(0, 0, z)));
            var indicator = Part(root, "Gate open indicator", open, "Exit", Lit("Prop green glow", new Color(0.15f, 0.95f, 0.45f), 0, 0.6f, new Color(0.25f, 2.2f, 0.7f)), false);
            // Đặt hai dải đèn xanh dọc lối đi, độc lập với phần máy hạ xuống.
            indicator.transform.SetLocalPositionAndRotation(Vector3.down * 2.37f, Quaternion.Euler(0, 90, 0));
            indicator.transform.localScale = new Vector3(1, 1, 2);
            indicator.SetActive(false);
            exit.openIndicator = indicator;
        }

        private static void BuildConsole(Transform look)
        {
            var metal = new MeshBuild();
            metal.Bevel(Chamfered(1.36f, 0.74f, 0.06f), 0, 0.1f, 0.025f);
            metal.Bevel(Chamfered(1.27f, 0.64f, 0.08f), 1.1f, 0.08f, 0.025f);
            metal.Bevel(Regular(6, 0.018f, 0), 1.18f, 0.5f, 0.004f, Matrix4x4.Translate(new Vector3(0.45f, 0, 0.12f)));
            metal.Bevel(Regular(6, 0.014f, 0), 1.18f, 0.34f, 0.004f, Matrix4x4.Translate(new Vector3(0.36f, 0, 0.18f)));
            metal.Bevel(Regular(10, 0.13f, 0), -0.012f, 0.024f, 0.008f, Matrix4x4.TRS(new Vector3(-0.38f, 1.32f, 0.1f), Quaternion.Euler(-35, 0, 0), Vector3.one));
            metal.Bevel(Regular(6, 0.02f, 0), 1.18f, 0.12f, 0.004f, Matrix4x4.Translate(new Vector3(-0.38f, 0, 0.12f)));
            Part(look, "Frame", metal, "Relay", Lit("Prop gunmetal", new Color(0.13f, 0.16f, 0.2f), 0.75f, 0.58f));
            var casing = new MeshBuild();
            casing.Bevel(Chamfered(1.2f, 0.56f, 0.09f), 0.1f, 1.0f, 0.03f, Matrix4x4.Translate(new Vector3(0, 0, 0.03f)));
            // Mặt điều khiển ngả 25° nhìn ra phía trước (−Z), màn hình đặt trên đó.
            casing.Bevel(Chamfered(1.0f, 0.09f, 0.02f), -0.26f, 0.52f, 0.02f, Console(0));
            Part(look, "Casing", casing, "Relay", Lit("Prop navy steel", new Color(0.09f, 0.17f, 0.25f), 0.6f, 0.5f));
            var glow = new MeshBuild();
            foreach (float x in new[] { -0.61f, 0.61f })
                for (int i = 0; i < 4; i++)
                    glow.Bevel(Chamfered(0.02f, 0.3f, 0.006f), 0.28f + i * 0.17f, 0.05f, 0.005f, Matrix4x4.Translate(new Vector3(x, 0, 0.03f)));
            glow.Bevel(Chamfered(1.02f, 0.014f, 0.004f), 1.08f, 0.018f, 0.004f, Matrix4x4.Translate(new Vector3(0, 0, -0.27f)));
            Part(look, "Vents", glow, "Relay", Lit("Prop cyan glow", new Color(0.1f, 0.85f, 0.92f), 0, 0.6f, new Color(0.1f, 1.6f, 1.6f)));
            var lights = new MeshBuild();
            for (int i = 0; i < 5; i++)
                lights.Bevel(Chamfered(0.05f, 0.016f, 0.005f), 0.3f, 0.02f, 0.004f, Matrix4x4.Translate(new Vector3(-0.3f + i * 0.15f, 0, -0.256f)));
            lights.Bevel(Regular(6, 0.012f, 0), 1.66f, 0.03f, 0.004f, Matrix4x4.Translate(new Vector3(0.45f, 0, 0.12f)));
            Part(look, "Indicators", lights, "Relay", Lit("Prop magenta glow", new Color(0.85f, 0.05f, 0.55f), 0, 0.6f, new Color(1.5f, 0.05f, 0.9f)));
            var screen = new MeshBuild();
            screen.Quad(new Vector3(-0.42f, -0.2f, 0), new Vector3(0.42f, -0.2f, 0), new Vector3(0.42f, 0.2f, 0), new Vector3(-0.42f, 0.2f, 0));
            var screenObject = Part(look, "Screen", screen, "Relay", ScreenMaterial(), false);
            var place = Console(0.048f);
            screenObject.transform.SetLocalPositionAndRotation(place.GetColumn(3), place.rotation);
        }

        /// <summary>
        /// Khung của mặt điều khiển: tâm (0; 0,86; −0,28), ngả ra sau 25° so với phương đứng, mặt nhìn về phía người đứng trước (−Z).
        /// Trục Y cục bộ chạy dọc mặt nghiêng (tấm vát được đùn theo trục này), −Z cục bộ là pháp tuyến mặt; quad màn hình (mặt trước
        /// hướng −Z) đặt thẳng theo khung này. <paramref name="lift"/> đẩy ra ngoài mặt.
        /// </summary>
        private static Matrix4x4 Console(float lift)
        {
            var rotation = Quaternion.Euler(25, 0, 0);
            return Matrix4x4.TRS(new Vector3(0, 0.86f, -0.28f) + rotation * Vector3.back * lift, rotation, Vector3.one);
        }

        // ───────────────────────────── Mesh, vật liệu, texture ─────────────────────────────

        private static GameObject Part(Transform parent, string name, MeshBuild build, string group, Material material, bool shadows = true)
        {
            var mesh = build.Save($"{group} {name}");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Cột sáng: hai mặt phẳng chéo nhau, texture mờ dần lên trên, cộng màu, không đổ bóng.</summary>
        private static GameObject Beam(Transform parent, string name, float width, float height, float bottom, string group, Color color)
        {
            var beam = new MeshBuild();
            for (int i = 0; i < 2; i++)
            {
                var r = Quaternion.Euler(0, 45 + 90 * i, 0);
                Vector3 a = r * new Vector3(-width * 0.5f, 0, 0), b = r * new Vector3(width * 0.5f, 0, 0);
                beam.Quad(a + Vector3.up * bottom, b + Vector3.up * bottom, b + Vector3.up * (bottom + height), a + Vector3.up * (bottom + height), true);
            }
            return Part(parent, name, beam, group, Additive($"Prop beam {group}", color, BeamTexture()), false);
        }

        private static Material Lit(string name, Color color, float metallic, float smoothness, Color? emission = null)
        {
            var material = Asset(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Unlit trong suốt cộng màu (hologram, cột sáng, màn năng lượng).</summary>
        private static Material Additive(string name, Color color, Texture2D texture, Vector2? tiling = null)
        {
            var material = Asset(name, "Universal Render Pipeline/Unlit");
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", 2);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ScreenMaterial()
        {
            var material = Lit("Prop relay screen", Color.white, 0, 0.9f, Color.white);
            var texture = ScreenTexture();
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_EmissionMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Asset(string name, string shaderName)
        {
            EnsureFolder();
            string path = $"{OfficeProps.Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(shaderName) ?? throw new InvalidOperationException($"Không tìm được shader {shaderName}.");
            if (material != null)
            {
                if (material.shader != shader) material.shader = shader;
                return material;
            }
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(OfficeLevelTools.AssetsFolder, "Props");
        }

        /// <summary>Cột sáng: sáng ở chân, mờ dần lên đỉnh, mờ hai mép.</summary>
        private static Texture2D BeamTexture() => Texture("Beam gradient", 32, 128, (u, v) =>
        {
            float edge = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.5f);
            float fade = Mathf.Pow(1 - v, 1.8f) * Mathf.SmoothStep(0, 1, v * 12);
            float lines = 0.85f + 0.15f * Mathf.Sin(v * 90);
            float a = edge * fade * lines * 0.9f;
            return new Color(a, a, a, a);
        }, TextureWrapMode.Clamp);

        /// <summary>Màn năng lượng: vạch ngang dày mỏng, viền sáng trên/dưới mỗi ô.</summary>
        private static Texture2D FieldTexture() => Texture("Energy field", 64, 64, (u, v) =>
        {
            float line = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(v * Mathf.PI * 2 * 8), 6);
            float grid = Mathf.Max(Mathf.Pow(Mathf.Abs(Mathf.Cos(v * Mathf.PI)), 40), Mathf.Pow(Mathf.Abs(Mathf.Cos(u * Mathf.PI)), 60));
            float a = 0.16f + 0.4f * line + 0.5f * grid;
            return new Color(a, a, a, a);
        }, TextureWrapMode.Repeat);

        /// <summary>Màn hình máy ở lối thoát với khung, cột biểu đồ và đường tín hiệu.</summary>
        private static Texture2D ScreenTexture() => Texture("Relay screen", 256, 128, (u, v) =>
        {
            float x = u * 256, y = v * 128;
            float value = 0.07f;
            if (x < 3 || x > 253 || y < 3 || y > 125) value = 0.9f;
            if (Mathf.Abs(y - 104) < 1.2f && x > 12 && x < 244) value = 0.6f;
            if (x > 14 && x < 120 && y > 14 && y < 92)
            {
                int bar = Mathf.FloorToInt((x - 14) / 13);
                float height = 18 + 60 * Mathf.Abs(Mathf.Sin(bar * 1.7f + 0.6f));
                if ((x - 14) % 13 < 9 && y - 14 < height) value = 0.75f;
            }
            if (x > 136 && x < 242 && y > 14 && y < 92)
            {
                float wave = 53 + 26 * Mathf.Sin((x - 136) * 0.11f) * Mathf.Cos((x - 136) * 0.031f);
                if (Mathf.Abs(y - wave) < 2.2f) value = 1;
                if (Mathf.Abs((x - 136) % 21) < 0.8f || Mathf.Abs((y - 14) % 13) < 0.8f) value = Mathf.Max(value, 0.22f);
            }
            if (y > 110 && y < 118 && x > 14 && x < 14 + 120 && ((int)(x - 14) / 8) % 3 != 2) value = Mathf.Max(value, 0.5f);
            return new Color(value, value, value, 1);
        }, TextureWrapMode.Clamp);

        private static Texture2D Texture(string name, int width, int height, Func<float, float, Color> pixel, TextureWrapMode wrap)
        {
            EnsureFolder();
            string path = $"{OfficeProps.Folder}/{name}.png";
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = pixel((x + 0.5f) / width, (y + 0.5f) / height);
            image.SetPixels(pixels);
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = wrap;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Hình chữ nhật vát 4 góc (8 đỉnh, ngược chiều kim đồng hồ nhìn từ trên), thu vào <paramref name="inset"/>.</summary>
        private static Func<float, Vector2[]> Chamfered(float width, float depth, float corner) => inset =>
        {
            float w = width * 0.5f - inset, d = depth * 0.5f - inset, c = Mathf.Min(corner, Mathf.Min(w, d) * 0.9f);
            return new[]
            {
                new Vector2(w, -d + c), new Vector2(w, d - c), new Vector2(w - c, d), new Vector2(-w + c, d),
                new Vector2(-w, d - c), new Vector2(-w, -d + c), new Vector2(-w + c, -d), new Vector2(w - c, -d)
            };
        };

        /// <summary>Đa giác đều <paramref name="sides"/> cạnh bán kính <paramref name="radius"/> (đỉnh), xoay <paramref name="phase"/> độ.</summary>
        private static Func<float, Vector2[]> Regular(int sides, float radius, float phase) => inset =>
        {
            float r = radius - inset / Mathf.Cos(Mathf.PI / sides);
            var points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (phase + 360f * i / sides) * Mathf.Deg2Rad;
                points[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return points;
        };

        /// <summary>Dựng mesh mặt phẳng (mỗi mặt đỉnh riêng nên pháp tuyến phẳng, cạnh vát bắt sáng rõ như icon).</summary>
        private sealed class MeshBuild
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Vector2> uvs = new();
            private readonly List<int> triangles = new();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool stretchUv = false)
            {
                int i = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                triangles.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            private void Cap(IReadOnlyList<Vector3> ring, bool up)
            {
                int start = vertices.Count;
                foreach (var p in ring)
                {
                    vertices.Add(p);
                    uvs.Add(new Vector2(p.x, p.z));
                }
                for (int i = 1; i < ring.Count - 1; i++)
                    if (up) triangles.AddRange(new[] { start, start + i + 1, start + i });
                    else triangles.AddRange(new[] { start, start + i, start + i + 1 });
            }

            /// <summary>Khối đùn từ <paramref name="profile"/> (cao <paramref name="height"/> từ <paramref name="bottom"/>), vát cạnh trên và dưới.</summary>
            public void Bevel(Func<float, Vector2[]> profile, float bottom, float height, float bevel, Matrix4x4? place = null)
            {
                var m = place ?? Matrix4x4.identity;
                bevel = Mathf.Min(bevel, height * 0.45f);
                var levels = new[] { (bottom, bevel), (bottom + bevel, 0f), (bottom + height - bevel, 0f), (bottom + height, bevel) };
                var rings = new Vector3[levels.Length][];
                for (int l = 0; l < levels.Length; l++)
                {
                    var points = profile(levels[l].Item2);
                    rings[l] = new Vector3[points.Length];
                    for (int i = 0; i < points.Length; i++) rings[l][i] = m.MultiplyPoint3x4(new Vector3(points[i].x, levels[l].Item1, points[i].y));
                }
                for (int l = 0; l < rings.Length - 1; l++)
                {
                    var low = rings[l];
                    var high = rings[l + 1];
                    for (int i = 0; i < low.Length; i++)
                    {
                        int j = (i + 1) % low.Length;
                        Quad(low[i], low[j], high[j], high[i]);
                    }
                }
                Cap(rings[0], false);
                Cap(rings[^1], true);
            }

            /// <summary>Vòng xuyến nằm ngang (trục Y) bán kính <paramref name="radius"/>, ống <paramref name="tube"/>.</summary>
            public void Torus(float radius, float tube, int segments, int sides, Matrix4x4 place)
            {
                for (int s = 0; s < segments; s++)
                for (int t = 0; t < sides; t++)
                {
                    Vector3 P(int si, int ti)
                    {
                        float a = 2 * Mathf.PI * si / segments, b = 2 * Mathf.PI * ti / sides;
                        var center = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        return place.MultiplyPoint3x4(center * (radius + tube * Mathf.Cos(b)) + Vector3.up * tube * Mathf.Sin(b));
                    }
                    Quad(P(s, t), P(s, t + 1), P(s + 1, t + 1), P(s + 1, t));
                }
            }

            public Mesh Save(string name)
            {
                EnsureFolder();
                string path = $"{OfficeProps.Folder}/{name}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool created = mesh == null;
                if (created) mesh = new Mesh();
                mesh.Clear();
                mesh.name = name;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                if (created) AssetDatabase.CreateAsset(mesh, path);
                else EditorUtility.SetDirty(mesh);
                return mesh;
            }
        }
    }
}
