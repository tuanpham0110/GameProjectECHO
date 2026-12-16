using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace ProjectEcho.Editor
{
    /// <summary>
    /// Ánh sáng map Office theo thiết kế. Đèn Rectangle (Area) trong FBX chỉ có tác dụng khi bake lightmap trong URP, ở chế độ
    /// Realtime chúng bị bỏ qua nên map bị phẳng. Công cụ này tắt đèn FBX và dựng đèn Spot/Point realtime cùng màu, vị trí và
    /// hướng (cường độ quy đổi từ Watt của Blender), tách texture nhúng trong FBX ra ngoài và thêm post-processing (Bloom
    /// cho các vật liệu neon, tonemapping ACES, vignette). Chạy lại được nhiều lần.
    /// </summary>
    public static class OfficeLighting
    {
        private const string ScenePath = "Assets/_ProjectECHO/Scenes/Office_Level01.unity";
        private const string ModelPath = "Assets/_ProjectECHO/Art/Environments/Office/Map office (Tong hop).fbx";
        private const string TextureFolder = "Assets/_ProjectECHO/Art/Environments/Office/Textures";
        private const string ProfilePath = "Assets/_ProjectECHO/Settings/Office_PostProcess.asset";
        internal const string RigName = "Office lighting";
        internal const string VolumeName = "Post processing";
        /// <summary>Ánh sáng nền ba tầng (trần xanh lạnh, ngang, sàn tối) thay cho nền phẳng để vật có khối.</summary>
        internal static readonly Color Ambient = new(0.28f, 0.34f, 0.43f);
        private static readonly Color AmbientEquator = new(0.22f, 0.26f, 0.34f);
        private static readonly Color AmbientGround = new(0.12f, 0.13f, 0.16f);
        private const int MaxShadowedLights = 6;
        private static readonly Color FillColor = new(0.62f, 0.72f, 0.9f);

        [MenuItem("Tools/Project ECHO/Apply Office Lighting", priority = 17)]
        public static void ApplyFromMenu()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Project ECHO: Dừng Play trước khi chỉnh ánh sáng.");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            var model = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                                     AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)) == ModelPath);
            if (model == null) throw new InvalidOperationException("Project ECHO: Scene chưa có map Office (chạy Generate Level trước).");
            Apply(model.parent, model);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Gọi từ Generate Level và từ menu.</summary>
        internal static void Apply(Transform environment, Transform model)
        {
            ExtractTextures();
            int converted = BuildLights(environment, model, out int shadowed);
            AddVolume(environment);
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (camera.CompareTag("MainCamera")) ConfigureCamera(camera);
            ApplyAmbient();
            Debug.Log($"Project ECHO: ánh sáng Office — {converted} đèn realtime ({shadowed} có bóng), post-processing {ProfilePath}.");
        }

        internal static void ApplyAmbient()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Ambient;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
        }

        /// <summary>Camera chính bật Bloom và tonemapping. Khử răng cưa theo cài đặt người chơi.</summary>
        internal static void ConfigureCamera(Camera camera)
        {
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            EditorUtility.SetDirty(data);
        }

        /// <summary>FBX nhúng 7 texture (ảnh màn hình, nhôm, thép…) nhưng Unity không tự tách nên material không có texture.</summary>
        private static void ExtractTextures()
        {
            if (AssetDatabase.IsValidFolder(TextureFolder) && AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }).Length > 0) return;
            if (!AssetDatabase.IsValidFolder(TextureFolder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(TextureFolder)!.Replace('\\', '/'), Path.GetFileName(TextureFolder));
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (!importer.ExtractTextures(TextureFolder)) Debug.LogWarning("Project ECHO: không tách được texture nhúng của map Office.");
            AssetDatabase.Refresh();
            importer.SaveAndReimport();
        }

        private static int BuildLights(Transform environment, Transform model, out int shadowed)
        {
            var old = environment.Find(RigName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var rig = new GameObject(RigName).transform;
            rig.SetParent(environment, false);
            Physics.SyncTransforms();
            shadowed = 0;
            var sources = model.GetComponentsInChildren<Light>(true).OrderByDescending(l => l.intensity).ToArray();
            int converted = 0;
            foreach (var source in sources)
            {
                source.enabled = false;
                if (source.type is LightType.Rectangle or LightType.Disc)
                    source.lightmapBakeType = LightmapBakeType.Baked;
                PrefabUtility.RecordPrefabInstancePropertyModifications(source);
                // Các đèn trần của Office đã chiếu sáng qua APV. Không nhân đôi
                // chúng thành hàng chục Spot góc 150° chồng lấn ở mỗi điểm ảnh.
                if (source.type is LightType.Rectangle or LightType.Disc &&
                    source.name.StartsWith("Trần ", StringComparison.Ordinal)) continue;
                converted++;
                float watts = Mathf.Max(0, source.intensity);
                var light = new GameObject(source.name).AddComponent<Light>();
                light.transform.SetParent(rig, false);
                light.color = source.color;
                light.intensity = Mathf.Clamp(0.9f * Mathf.Sqrt(watts), 2f, 16f);
                light.range = Mathf.Clamp(4 + 0.6f * Mathf.Sqrt(watts), 7f, 18f);
                light.lightmapBakeType = LightmapBakeType.Realtime;
                Vector3 position = IndoorPosition(source.transform.position, out bool moved);
                switch (source.type)
                {
                    case LightType.Point:
                        light.type = LightType.Point;
                        light.transform.position = position;
                        break;
                    case LightType.Spot:
                        light.type = LightType.Spot;
                        light.spotAngle = Mathf.Clamp(source.spotAngle, 30, 170);
                        light.innerSpotAngle = light.spotAngle * 0.5f;
                        // Spot hướng lên trời hoặc bị dời từ trên mái xuống: chiếu xuống sàn.
                        var rotation = moved || source.transform.forward.y > 0.5f ? Quaternion.LookRotation(Vector3.down) : source.transform.rotation;
                        light.transform.SetPositionAndRotation(position, rotation);
                        break;
                    default:
                        // Đèn vùng phát nửa không gian về một phía: Spot góc rộng, quay về phía còn trống (không bị vật che sát).
                        Vector3 direction = moved || source.name.IndexOf("overhead", StringComparison.OrdinalIgnoreCase) >= 0
                            ? Vector3.down : EmitDirection(source.transform, position);
                        light.type = LightType.Spot;
                        light.spotAngle = 150;
                        light.innerSpotAngle = 70;
                        light.transform.SetPositionAndRotation(position + direction * 0.12f, Quaternion.LookRotation(direction));
                        break;
                }
                // Hai đèn viền của máy tím trong FBX đi cùng Relay tới phòng máy chủ.
                if (source.name is "HUNTER_Pink_2.001" or "Cyan screen spill.011")
                {
                    var relay = OfficeLevelTools.Layout(OfficeLevelTools.Office).relay;
                    bool display = source.name == "Cyan screen spill.011";
                    // Đèn ở sát vỏ máy, chỉ hắt nhẹ để giữ chữ DATA RELAY rõ nét.
                    light.intensity = display ? 0.7f : 0.16f;
                    var offset = display ? new Vector3(0, 1.6f, -0.68f) : new Vector3(0, 0.55f, -0.72f);
                    light.transform.position = relay.position + relay.Rotation * offset;
                    if (display) light.transform.rotation = relay.Rotation * Quaternion.Euler(14, 180, 0);
                }
                bool shadows = shadowed < MaxShadowedLights && watts >= 100;
                light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                if (shadows)
                {
                    // Các mặt đèn điểm cùng chia atlas 2048 với đèn rọi.
                    var data = new SerializedObject(light.GetUniversalAdditionalLightData());
                    data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue =
                        UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    shadowed++;
                }
            }
            return converted + AddFillLights(rig);
        }

        /// <summary>
        /// Một số đèn trong FBX nằm trên mái (không có trần phía trên, sát mặt mái bên dưới) nên không chiếu được vào phòng: dời
        /// xuống dưới trần của phòng bên dưới.
        /// </summary>
        private static Vector3 IndoorPosition(Vector3 position, out bool moved)
        {
            moved = false;
            if (Physics.Raycast(position, Vector3.up, 30, ~0, QueryTriggerInteraction.Ignore)) return position;
            if (!Physics.Raycast(position, Vector3.down, out var roof, 3, ~0, QueryTriggerInteraction.Ignore)) return position;
            if (!Physics.Raycast(roof.point + Vector3.down * 0.05f, Vector3.down, out var floor, 10, ~0, QueryTriggerInteraction.Ignore)) return position;
            moved = true;
            float height = Mathf.Min(3.2f, roof.point.y - floor.point.y - 0.35f);
            return new Vector3(position.x, floor.point.y + Mathf.Max(1.5f, height), position.z);
        }

        private static Vector3 EmitDirection(Transform source, Vector3 position)
        {
            float forward = FreeDistance(position, source.forward);
            float back = FreeDistance(position, -source.forward);
            Vector3 direction = back > forward + 0.25f ? -source.forward : source.forward;
            // Đèn trần bị xoay ngang trong FBX (chiếu thẳng vào vật cách vài tấc): chiếu xuống.
            if (Mathf.Abs(direction.y) < 0.5f && Mathf.Max(forward, back) < 1f) direction = Vector3.down;
            return direction;
        }

        /// <summary>
        /// Thiết kế dựa vào lightmap để phủ sáng các khu không có đèn. Realtime thì các khu đó tối đen, nên thêm đèn Point mờ màu
        /// lạnh sát trần ở những ô trong nhà (có sàn và trần cao ≥ 2.4m) cách mọi đèn khác hơn 7m. Không đổ bóng.
        /// </summary>
        private static int AddFillLights(Transform rig)
        {
            const float Spacing = 7f;
            var lights = rig.GetComponentsInChildren<Light>().Select(l => l.transform.position).ToList();
            var bounds = new Bounds();
            bool first = true;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (first) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                first = false;
            }
            int added = 0;
            for (float x = bounds.min.x + Spacing * 0.5f; x < bounds.max.x; x += Spacing)
            for (float z = bounds.min.z + Spacing * 0.5f; z < bounds.max.z; z += Spacing)
            {
                var probe = new Vector3(x, 1.2f, z);
                if (Physics.CheckSphere(probe, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(probe, Vector3.down, out var floor, 2, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(probe, Vector3.up, out var ceiling, 8, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (ceiling.point.y - floor.point.y < 2.4f) continue;
                var position = new Vector3(x, ceiling.point.y - 0.4f, z);
                if (lights.Any(l => Vector2.Distance(new Vector2(l.x, l.z), new Vector2(x, z)) < Spacing)) continue;
                var light = new GameObject($"Fill {added:00}").AddComponent<Light>();
                light.transform.SetParent(rig, false);
                light.transform.position = position;
                light.type = LightType.Point;
                light.color = FillColor;
                light.intensity = 3f;
                light.range = 8.5f;
                light.shadows = LightShadows.None;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                lights.Add(position);
                added++;
            }
            return added;
        }

        private static float FreeDistance(Vector3 from, Vector3 direction) =>
            Physics.Raycast(from + direction * 0.05f, direction, out var hit, 30, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 30;

        private static void AddVolume(Transform environment)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            Set<Bloom>(profile, b =>
            {
                b.threshold.Override(0.95f);
                b.intensity.Override(0.73f);
                b.scatter.Override(0.63f);
            });
            Set<Tonemapping>(profile, t => t.mode.Override(TonemappingMode.ACES));
            Set<ColorAdjustments>(profile, c =>
            {
                c.postExposure.Override(-0.15f);
                c.contrast.Override(6);
                c.saturation.Override(9);
            });
            Set<Vignette>(profile, v =>
            {
                v.intensity.Override(0.22f);
                v.smoothness.Override(0.45f);
            });
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var old = environment.Find(VolumeName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var volume = new GameObject(VolumeName).AddComponent<Volume>();
            volume.transform.SetParent(environment, false);
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static void Set<T>(VolumeProfile profile, Action<T> configure) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var component))
            {
                component = profile.Add<T>();
                component.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            component.active = true;
            configure(component);
            EditorUtility.SetDirty(component);
        }
    }
}
