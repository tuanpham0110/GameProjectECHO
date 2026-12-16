using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectEcho.Editor
{
    /// <summary>
    /// Import map Office: chỉnh độ nhám/kim loại theo loại chất liệu (tên vật liệu Blender: "Thép sơn", "Kính", "Nỉ ghế"…) để
    /// kim loại, kính, vải, gỗ, tường và sàn phản ứng ánh sáng khác nhau (review map 2026-12-10, M02); đánh dấu mọi mesh
    /// Contribute GI + Reflection Probe Static và nhận GI từ probe (APV) để bake ánh sáng gián tiếp (M01). Giữ màu gốc của thiết kế.
    /// </summary>
    internal sealed class OfficeMapImport : AssetPostprocessor
    {
        public override uint GetVersion() => 8;

        private bool IsOffice => assetPath == OfficeLook.ModelPath;

        // Chỉnh vật liệu ở đây (sau khi bộ chuyển vật liệu của URP đã chạy) thay vì OnPostprocessMaterial: ở chế độ import
        // "Material Description" các giá trị đặt trong OnPostprocessMaterial bị ghi đè.
        private void OnPostprocessModel(GameObject root)
        {
            if (!IsOffice) return;
            var tuned = new HashSet<Material>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                // Loại vật ngoài sàn và các mesh đã chuyển sang prefab gameplay khỏi cảnh và bake.
                if (OfficeLook.ExcludedFromScene(renderer.transform))
                {
                    renderer.gameObject.SetActive(false);
                    continue;
                }
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                renderer.receiveGI = ReceiveGI.LightProbes;
                foreach (var material in renderer.sharedMaterials)
                    if (material != null && tuned.Add(material)) OfficeLook.Tune(material);
            }
        }
    }

    public static class OfficeLook
    {
        internal const string ModelPath = OfficeLevelTools.OfficeFolder + "/Map office (Tong hop).fbx";
        internal const string RelaySource = "Document text";
        internal static bool ExcludedFromScene(Transform node) =>
            node.name is "AETHER brand lettering" or RelaySource || OutsideOffice(node);

        internal static bool OutsideOffice(Transform node) =>
            node.localPosition.z > 10 && node.childCount == 0 && node.name is "Cube.006" or "Wall.046";
        private const string LightingFolder = OfficeLevelTools.AssetsFolder + "/Lighting";
        private const string ProbeRoot = "Reflection probes";
        private const string VolumeName = "Adaptive probe volume";

        // ───────────────────────────── Vật liệu ─────────────────────────────

        /// <summary>Loại chất liệu nhận ra từ tên vật liệu trong FBX (đã bỏ hậu tố .001…).</summary>
        internal enum Kind { Keep, Emissive, Screen, Floor, Wall, Acoustic, PaintedMetal, PowderCoat, BareMetal, Glass, Rubber, Fabric, Wood, Plant, Paper }

        internal static Kind Classify(Material material)
        {
            string name = material.name.ToLowerInvariant();
            var texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
            if (texture != null && texture.name.StartsWith("Screenshot", StringComparison.OrdinalIgnoreCase)) return Kind.Screen;
            if (material.IsKeywordEnabled("_EMISSION") && material.GetColor("_EmissionColor").maxColorComponent > 0.2f) return Kind.Emissive;
            bool Has(params string[] keys) => keys.Any(name.Contains);
            // "Plinth - dark edge.003" là vật liệu của mesh sàn "Sàn nhà"; các bản khác là chân tường tối.
            if (name == "plinth - dark edge.003") return Kind.Floor;
            if (Has("plinth - dark edge")) return Kind.Wall;
            if (Has("kính", "glass", "screens _")) return Kind.Glass;
            if (Has("tiêu âm")) return Kind.Acoustic;
            if (Has("wall", "concrete", "partition")) return Kind.Wall;
            // "Painted grey steel" là vật liệu của mesh tường bao "Wall" nên xếp vào tường, không phải kim loại.
            if (Has("painted grey steel")) return Kind.Wall;
            if (Has("cao su", "rubber", "cable", "black _ soft")) return Kind.Rubber;
            if (Has("nỉ", "upholstery", "cushion", "fabric", "chair")) return Kind.Fabric;
            if (Has("walnut", "mặt bàn", "table", "desk", "wood", "taupe")) return Kind.Wood;
            if (Has("leaf", "plant", "green", "soil", "pot", "terracotta")) return Kind.Plant;
            if (Has("paper", "binder", "cardboard", "tape")) return Kind.Paper;
            if (Has("sơn tĩnh điện")) return Kind.PowderCoat;
            if (Has("thép sơn", "locker", "co_panel", "co_black", "officemat_dark", "deep navy", "black.")) return Kind.PaintedMetal;
            if (Has("metal", "steel", "silver", "trim _", "aluminium", "алюмин", "сталь", "chrome")) return Kind.BareMetal;
            return Kind.Keep;
        }

        // Chỉ khôi phục các dải sáng đã biết bị mất emission khi xuất FBX. Giữ nguyên cả các bản có màu phát
        // khác với tên vật liệu (ví dụ Pink luminous.004 phát cyan), ảnh màn hình và màu nền do artist đặt.
        private static void RestoreEmission(Material material)
        {
            if (!material.HasProperty("_EmissionColor") || material.IsKeywordEnabled("_EMISSION") ||
                material.GetColor("_EmissionColor").maxColorComponent > 0 || material.GetTexture("_BaseMap") != null) return;
            string name = System.Text.RegularExpressions.Regex.Replace(material.name, @"\.\d{3}$", "");
            Color glow = name switch
            {
                "NeonPink" or "ScrPinkLines" => new Color(1.8f, 0.02f, 0.8f),
                "NeonCyan" or "ScrCyanLines" => new Color(0.02f, 1.2f, 1.8f),
                "Pink luminous" or "Cyan luminous" or "Blue laptop luminous" or "Exit sign" => material.GetColor("_BaseColor") * 1.5f,
                _ => Color.black
            };
            if (glow.maxColorComponent <= 0) return;
            material.SetColor("_EmissionColor", glow);
            material.EnableKeyword("_EMISSION");
        }

        /// <summary>Độ kim loại / độ bóng theo loại; màu gốc giữ nguyên (chỉ sàn được nâng nhẹ để phân biệt với chân tường tối).</summary>
        internal static void Tune(Material material)
        {
            if (!material.HasProperty("_Smoothness")) return;
            RestoreEmission(material);
            var kind = Classify(material);
            void Set(float metallic, float smoothness)
            {
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", smoothness);
            }
            switch (kind)
            {
                case Kind.Emissive:
                    // Neon/màn hình phát sáng góp ánh sáng gián tiếp khi bake (vệt cyan/magenta hắt lên tường, sàn).
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                    break;
                case Kind.Screen:
                    // Ảnh màn hình nhúng trong FBX: tự phát sáng như màn hình thật thay vì tấm ảnh xám bị chiếu sáng.
                    var screen = material.GetTexture("_BaseMap");
                    material.EnableKeyword("_EMISSION");
                    material.SetTexture("_EmissionMap", screen);
                    material.SetColor("_EmissionColor", Color.white * 0.9f);
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                    Set(0, 0.9f);
                    break;
                case Kind.Floor:
                    material.SetColor("_BaseColor", new Color(0.16f, 0.2f, 0.22f));
                    Set(0, 0.62f);
                    break;
                case Kind.Wall: Set(0, 0.18f); break;
                case Kind.Acoustic: Set(0, 0.06f); break;
                case Kind.PaintedMetal: Set(0.35f, 0.62f); break;
                case Kind.PowderCoat: Set(0.25f, 0.45f); break;
                case Kind.BareMetal: Set(0.85f, 0.66f); break;
                case Kind.Glass: Set(0, 0.95f); break;
                case Kind.Rubber: Set(0, 0.22f); break;
                case Kind.Fabric: Set(0, 0.06f); break;
                case Kind.Wood: Set(0, 0.42f); break;
                case Kind.Plant: Set(0, 0.3f); break;
                case Kind.Paper: Set(0, 0.12f); break;
            }
        }

        // ───────────────────────────── Ánh sáng gián tiếp ─────────────────────────────

        [MenuItem("Tools/Project ECHO/Bake Office Lighting", priority = 19)]
        public static void BakeFromMenu()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Project ECHO: Dừng Play trước khi bake ánh sáng.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != OfficeLevelTools.ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(OfficeLevelTools.ScenePath, OpenSceneMode.Single);
            }
            Bake(scene);
        }

        /// <summary>Dựng lại Office rồi bake. Dùng BakeBatch riêng nếu chỉ cần cập nhật ánh sáng.</summary>
        public static void RebuildAndBake()
        {
            OfficeLevelTools.BuildVerticalSlice();
            BakeBatch();
        }

        public static void BakeBatch()
        {
            var scene = EditorSceneManager.OpenScene(OfficeLevelTools.ScenePath, OpenSceneMode.Single);
            Bake(scene);
        }

        /// <summary>
        /// Ánh sáng trực tiếp vẫn realtime (đèn chính có bóng, đọc được TAY và Hunter khi di chuyển); phần gián tiếp (ánh sáng dội
        /// từ sàn/tường, neon hắt màu) bake vào Adaptive Probe Volume cho mọi bề mặt và nhân vật, cộng reflection probe hộp theo
        /// từng phòng cho kim loại, kính, sàn bóng. Số đèn realtime không đổi so với trước.
        /// </summary>
        internal static void Bake(Scene scene)
        {
            var environment = scene.GetRootGameObjects().Select(o => o.transform.Find(GeneratedGroups.Environment)).FirstOrDefault(t => t != null)
                ?? throw new InvalidOperationException("Project ECHO: Scene chưa có nhóm Environment (chạy Generate Level trước).");
            EnableProbeVolumes();
            int mixed = 0, baked = 0;
            var rig = environment.Find(OfficeLighting.RigName);
            if (rig != null)
                foreach (var light in rig.GetComponentsInChildren<Light>(true))
                {
                    bool fill = light.name.StartsWith("Fill", StringComparison.Ordinal);
                    // Mixed: phần trực tiếp vẫn realtime như trước, phần dội bake vào probe. Ánh sáng dội nhân lên để bù phần nền đều
                    // (ambient) không còn chiếu vào trong nhà kín khi dùng probe.
                    light.lightmapBakeType = LightmapBakeType.Mixed;
                    light.bounceIntensity = fill ? 1.1f : 1.5f;
                    if (fill) baked++; else mixed++;
                    EditorUtility.SetDirty(light);
                }
            // Đèn vùng (Rectangle/Disc) gốc của FBX là đèn thiết kế của phòng nhưng realtime URP bỏ qua; bật lại chỉ để bake (ánh
            // sáng mềm phủ phòng và dội lên tường/trần qua probe), không tốn gì lúc chơi. Đèn Spot/Point gốc vẫn tắt vì đã có bản realtime.
            int area = 0;
            foreach (var light in environment.GetComponentsInChildren<Light>(true))
            {
                if (rig != null && light.transform.IsChildOf(rig)) continue;
                if (light.type is not (LightType.Rectangle or LightType.Disc)) continue;
                light.enabled = true;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.intensity = Mathf.Clamp(0.4f * Mathf.Sqrt(Mathf.Max(0, Original(light))), 1f, 6.5f);
                light.bounceIntensity = 1.5f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(light);
                area++;
            }
            int bounce = AddBounceLights(environment);
            AddProbeVolume(environment);
            int probes = PlaceReflectionProbes(environment);
            AssignLightingSettings();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssignBakingSet(scene);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool ok = Lightmapping.Bake();
            if (!ok) throw new InvalidOperationException("Office lighting bake failed.");
            Debug.Log($"[map] Office lighting baked={ok} in {clock.Elapsed.TotalSeconds:0} s — {mixed} mixed, {baked} mixed fill, {area} baked area, {bounce} baked bounce, {probes} reflection probes");
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Cường độ gốc trong FBX (Watt Blender quy đổi khi import), đọc từ prefab model để bake lại nhiều lần vẫn như nhau.</summary>
        private static float Original(Light light)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(light);
            return source != null ? source.intensity : light.intensity;
        }

        private const string BounceRoot = "Baked bounce";

        /// <summary>
        /// Thay phần ánh sáng nền phẳng (ambient) cũ: lưới đèn Point mờ màu xám xanh sát trần, mỗi ô 5 m trong nhà (có sàn và trần),
        /// chỉ dùng để bake. Qua probe chúng thành ánh sáng dội mềm có che khuất và suy giảm theo khoảng cách: hành lang và phòng không
        /// có đèn vẫn đọc được sàn, tường, đồ vật, nhưng vẫn tối hơn hẳn các vùng có đèn thật (giữ không khí lén lút). Không tốn gì lúc chơi.
        /// </summary>
        private static int AddBounceLights(Transform environment)
        {
            var old = environment.Find(BounceRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(BounceRoot).transform;
            root.SetParent(environment, false);
            Physics.SyncTransforms();
            var layout = AssetDatabase.LoadAssetAtPath<LevelLayout>($"{OfficeLevelTools.Root}/Settings/Office_Level01_Layout.asset");
            var area = layout != null ? layout.walkBounds : Rect.MinMaxRect(-24.6f, -59f, 34.9f, 9.6f);
            const float Step = 5;
            int count = 0;
            for (float x = area.xMin + Step * 0.5f; x < area.xMax; x += Step)
            for (float z = area.yMin + Step * 0.5f; z < area.yMax; z += Step)
            {
                var p = new Vector3(x, 1.4f, z);
                if (Physics.CheckSphere(p, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p, Vector3.down, out var floor, 2, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p, Vector3.up, out var ceiling, 6, ~0, QueryTriggerInteraction.Ignore)) continue;
                // Đèn sát tường in thành đốm sáng trên tường: dời về giữa hai mặt tường gần nhất theo từng trục.
                var centre = new Vector3(Centre(p, Vector3.right), p.y, Centre(p, Vector3.forward));
                var light = new GameObject($"Bounce {count:000}").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.position = new Vector3(centre.x, Mathf.Max(floor.point.y + 1.8f, ceiling.point.y - 0.5f), centre.z);
                light.type = LightType.Point;
                light.color = new Color(0.55f, 0.66f, 0.86f);
                light.intensity = 1.05f;
                light.range = 8;
                light.shadows = LightShadows.Soft;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.bounceIntensity = 1;
                count++;
            }
            return count;
        }

        /// <summary>Toạ độ (x hoặc z) của p dời về giữa hai mặt chắn gần nhất dọc trục; một phía trống thì chỉ đẩy cách mặt kia ít nhất 1,6 m.</summary>
        private static float Centre(Vector3 p, Vector3 axis)
        {
            const float Reach = 2.5f, Clear = 1.6f;
            float along = Vector3.Dot(p, axis);
            bool hitPlus = Physics.Raycast(p, axis, out var plus, Reach, ~0, QueryTriggerInteraction.Ignore);
            bool hitMinus = Physics.Raycast(p, -axis, out var minus, Reach, ~0, QueryTriggerInteraction.Ignore);
            if (hitPlus && hitMinus) return along + (plus.distance - minus.distance) * 0.5f;
            if (hitPlus && plus.distance < Clear) return along - (Clear - plus.distance);
            if (hitMinus && minus.distance < Clear) return along + (Clear - minus.distance);
            return along;
        }

        /// <summary>Hệ probe của URP: Adaptive Probe Volumes (thay light probe cổ điển, nhận GI theo từng pixel cả mesh sàn/tường lớn).</summary>
        private static void EnableProbeVolumes()
        {
            foreach (var asset in GraphicsSettings.allConfiguredRenderPipelines.Concat(Enumerable.Range(0, QualitySettings.names.Length)
                         .Select(QualitySettings.GetRenderPipelineAssetAt)).OfType<UniversalRenderPipelineAsset>().Distinct())
            {
                var serialized = new SerializedObject(asset);
                var system = serialized.FindProperty("m_LightProbeSystem");
                if (system == null || system.intValue == 1) continue;
                system.intValue = 1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }

        private static void AddProbeVolume(Transform environment)
        {
            var old = environment.Find(VolumeName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var volume = new GameObject(VolumeName).AddComponent<ProbeVolume>();
            volume.transform.SetParent(environment, false);
            volume.mode = ProbeVolume.Mode.Global;
        }

        private static void AssignLightingSettings()
        {
            Directory.CreateDirectory(LightingFolder);
            string path = $"{LightingFolder}/Office_Lighting.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (settings == null)
            {
                settings = new LightingSettings { name = "Office_Lighting" };
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 512;
            settings.environmentSampleCount = 256;
            settings.maxBounces = 3;
            settings.indirectScale = 1.4f;
            // Unity 6 không còn tự bake (autoGenerate đã lỗi thời): chỉ bake khi chạy Bake Office Lighting.
            EditorUtility.SetDirty(settings);
            Lightmapping.lightingSettings = settings;
        }

        private static void AssignBakingSet(Scene scene)
        {
            string guid = AssetDatabase.AssetPathToGUID(scene.path);
            string path = $"{LightingFolder}/Office_Level01_ProbeVolumes.asset";
            var set = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ProbeVolumeBakingSet>();
                set.name = "Office_Level01_ProbeVolumes";
                AssetDatabase.CreateAsset(set, path);
            }
            set.minDistanceBetweenProbes = 1;
            set.simplificationLevels = 3;
            if (!set.sceneGUIDs.Contains(guid)) set.TryAddScene(guid);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Reflection probe dạng hộp theo từng phòng: dò lưới 4 m trong vùng đi lại, điểm nào trong nhà (có sàn và trần) và chưa nằm
        /// trong hộp probe khác thì đo tường bốn phía bằng tia để làm hộp chiếu (box projection), bake 128 px.
        /// </summary>
        private static int PlaceReflectionProbes(Transform environment)
        {
            var old = environment.Find(ProbeRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(ProbeRoot).transform;
            root.SetParent(environment, false);
            Physics.SyncTransforms();
            var layout = AssetDatabase.LoadAssetAtPath<LevelLayout>($"{OfficeLevelTools.Root}/Settings/Office_Level01_Layout.asset");
            var area = layout != null ? layout.walkBounds : Rect.MinMaxRect(-24.6f, -59f, 34.9f, 9.6f);
            var boxes = new List<Bounds>();
            const float Step = 4;
            for (float x = area.xMin + Step * 0.5f; x < area.xMax; x += Step)
            for (float z = area.yMin + Step * 0.5f; z < area.yMax; z += Step)
            {
                var p = new Vector3(x, 1.4f, z);
                if (boxes.Any(b => Inside(b, p, 0.6f))) continue;
                if (Physics.CheckSphere(p, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p, Vector3.down, out var floor, 2, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p, Vector3.up, out var ceiling, 6, ~0, QueryTriggerInteraction.Ignore)) continue;
                float Free(Vector3 direction) => Physics.Raycast(p, direction, out var hit, 14, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 14;
                float west = Free(Vector3.left), east = Free(Vector3.right), south = Free(Vector3.back), north = Free(Vector3.forward);
                if (west + east < 2 || south + north < 2) continue;
                var center = new Vector3(p.x + (east - west) * 0.5f, (floor.point.y + ceiling.point.y) * 0.5f, p.z + (north - south) * 0.5f);
                var size = new Vector3(west + east, ceiling.point.y - floor.point.y, south + north);
                var box = new Bounds(center, size);
                boxes.Add(box);
                var probe = new GameObject($"Probe {boxes.Count:00}").AddComponent<ReflectionProbe>();
                probe.transform.SetParent(root, false);
                probe.transform.position = new Vector3(center.x, floor.point.y + 1.5f, center.z);
                probe.mode = ReflectionProbeMode.Baked;
                probe.boxProjection = true;
                probe.size = size + new Vector3(0.3f, 0.1f, 0.3f);
                probe.center = center - probe.transform.position;
                probe.blendDistance = 0.8f;
                probe.resolution = 128;
                probe.hdr = true;
                probe.importance = 1;
            }
            return boxes.Count;
        }

        private static bool Inside(Bounds box, Vector3 point, float margin)
        {
            var b = box;
            b.Expand(new Vector3(-2 * margin, 0, -2 * margin));
            return point.x > b.min.x && point.x < b.max.x && point.z > b.min.z && point.z < b.max.z;
        }
    }
}
