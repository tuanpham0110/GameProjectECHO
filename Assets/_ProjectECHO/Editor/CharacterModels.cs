using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Echo.EditMode.Tests")]

namespace ProjectEcho.Editor
{
    /// <summary>
    /// Thiết lập import cho model nhân vật trong Art/Characters: TAY là mesh tĩnh xuất từ Blender (không xương, không clip),
    /// Hunter có rig Generic và clip; vật liệu URP Lit sinh từ material description. Chỉ áp ở lần import đầu để chỉnh tay trong Inspector không bị ghi đè.
    /// </summary>
    internal sealed class CharacterModelImport : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(CharacterModels.Folder + "/") || !assetImporter.importSettingsMissing) return;
            var importer = (ModelImporter)assetImporter;
            CharacterModels.ApplyBaseSettings(importer);
            if (assetPath.StartsWith(CharacterModels.HunterFolder + "/"))
            {
                // Hunter có xương và clip: rig Generic, clip được đặt tên và loop ở CharacterModels.ConfigureHunterImport.
                importer.importAnimation = true;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.optimizeGameObjects = false;
                return;
            }
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
        }
    }

    /// <summary>Gắn model TAY và Hunter vào prefab, thay capsule tạm của bản vertical slice.</summary>
    internal static class CharacterModels
    {
        internal const string Folder = OfficeLevelTools.Root + "/Art/Characters";
        internal const string TayModelPath = Folder + "/TAY/mainChar-finalModel.fbx";
        internal const string HunterFolder = Folder + "/Hunter";
        internal const string HunterModelPath = HunterFolder + "/Hunter.fbx";
        internal const string HunterControllerPath = OfficeLevelTools.AssetsFolder + "/Hunter.controller";
        internal const string Visual = "Visual";
        /// <summary>Model Blender cao ~1,14 m; Hunter cần cao hơn TAY và khớp agent (1,8 m) nên phóng lên khoảng này.</summary>
        internal const float HunterHeight = 2.05f;
        /// <summary>Tốc độ thân của clip Walk ở tỉ lệ gốc: bàn chân trụ lùi ~0,49 m trong ~0,9 s.</summary>
        private const float WalkClipSpeed = 0.55f;
        private const string IdleClip = "Idle", WalkClip = "Walk";

        internal static void ApplyBaseSettings(ModelImporter importer)
        {
            importer.useFileScale = true;
            importer.globalScale = 1;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importBlendShapes = false;
            importer.addCollider = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        /// <summary>
        /// FBX Hunter có 4 take: "metarig|Hunter - Idle", "metarig|Hunter - Idle.001" (gần như đứng im, bỏ),
        /// "metarig|Hunter -Walk" và bản trùng "Hunter -Walk". Giữ Idle + Walk, đổi tên, bật loop; vật liệu Blender
        /// (Material.001 xám, Red) được thay bằng vật liệu dự án để mắt đỏ phát sáng trong văn phòng tối.
        /// </summary>
        internal static bool ConfigureHunterImport()
        {
            var importer = AssetImporter.GetAtPath(HunterModelPath) as ModelImporter;
            if (importer == null) return false;
            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Generic || !importer.importAnimation)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.optimizeGameObjects = false;
                importer.SaveAndReimport();
            }
            if (importer.clipAnimations.Length == 0)
            {
                var takes = importer.defaultClipAnimations;
                ModelImporterClipAnimation Take(string key) =>
                    takes.Where(t => t.takeName.Contains(key) && !t.takeName.Contains(".001"))
                        .OrderByDescending(t => t.takeName.StartsWith("metarig")).FirstOrDefault();
                var idle = Take("Idle");
                var walk = Take("Walk");
                if (idle == null || walk == null)
                {
                    Debug.LogWarning($"Project ECHO: FBX Hunter thiếu take Idle/Walk ({string.Join(", ", takes.Select(t => t.takeName))}).");
                    return false;
                }
                idle.name = IdleClip;
                walk.name = WalkClip;
                idle.loopTime = walk.loopTime = true; // Walk chạy tại chỗ (hông đứng yên) nên không cần root motion
                importer.clipAnimations = new[] { idle, walk };
                dirty = true;
            }
            var armor = Paint("Hunter armor", new Color(0.36f, 0.38f, 0.4f), 0, 0.55f, 0.42f);
            var eye = Paint("Hunter visor", new Color(1, 0.19f, 0.11f), 1.8f, 0, 0.26f);
            var map = importer.GetExternalObjectMap();
            foreach (var (source, material) in new[] { ("Material.001", armor), ("Red", eye) })
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), source);
                if (map.TryGetValue(id, out var current) && current == material) continue;
                importer.AddRemap(id, material);
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();
            return true;
        }

        private static Material Paint(string name, Color color, float emission, float metallic, float smoothness)
        {
            string path = $"{OfficeLevelTools.AssetsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission > 0)
            {
                material.SetColor("_EmissionColor", color * emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                material.EnableKeyword("_EMISSION");
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Animator một trạng thái: blend tree Idle(0)↔Walk(1) theo Move, tốc độ phát theo Cadence.</summary>
        internal static RuntimeAnimatorController HunterController()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(HunterModelPath).OfType<AnimationClip>().ToArray();
            var idle = clips.FirstOrDefault(c => c.name == IdleClip);
            var walk = clips.FirstOrDefault(c => c.name == WalkClip);
            if (idle == null || walk == null) return null;
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(HunterControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(HunterControllerPath);
            ConfigureHunterController(controller, idle, walk);
            AssetDatabase.SaveAssets();
            return controller;
        }

        // Repair in place: prefabs and scenes must keep both the controller GUID and its existing state references.
        internal static void ConfigureHunterController(AnimatorController controller, AnimationClip idle, AnimationClip walk)
        {
            EnsureFloat("Move", 0);
            EnsureFloat("Cadence", 1);
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
            var machine = controller.layers[0].stateMachine;
            var state = machine.defaultState;
            if (state == null)
                state = machine.states.Select(child => child.state).FirstOrDefault(candidate => candidate.name == "Locomotion")
                    ?? machine.AddState("Locomotion");
            machine.defaultState = state;
            var tree = state.motion as BlendTree;
            if (tree == null)
            {
                tree = new BlendTree { name = "Locomotion", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(tree, controller);
                state.motion = tree;
            }
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Move";
            tree.useAutomaticThresholds = false;
            tree.children = new[]
            {
                new ChildMotion { motion = idle, threshold = 0, timeScale = 1 },
                new ChildMotion { motion = walk, threshold = 1, timeScale = 1 }
            };
            state.speedParameter = "Cadence";
            state.speedParameterActive = true;
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);

            void EnsureFloat(string name, float defaultValue)
            {
                var parameter = controller.parameters.FirstOrDefault(p => p.name == name);
                if (parameter != null && parameter.type == AnimatorControllerParameterType.Float) return;
                if (parameter != null) controller.RemoveParameter(parameter);
                controller.AddParameter(new AnimatorControllerParameter
                {
                    name = name, type = AnimatorControllerParameterType.Float, defaultFloat = defaultValue
                });
            }
        }

        /// <summary>Thay capsule "Chassis" + "Visor" bằng model có Animator. Trả về false khi chưa có FBX (giữ capsule).</summary>
        internal static bool AttachHunter(HunterBrain hunter)
        {
            if (!ConfigureHunterImport()) return false;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HunterModelPath);
            var controller = HunterController();
            if (model == null || controller == null) return false;
            var root = hunter.transform;
            foreach (var name in new[] { Visual, "Chassis", "Visor" })
            {
                var old = root.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var rig = new GameObject(Visual).transform;
            rig.SetParent(root, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, rig);
            float height = PosedHeight(model, controller.animationClips.First(c => c.name == IdleClip));
            float scale = height > 0.1f ? HunterHeight / height : 1;
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = Vector3.one * scale;
            if (!instance.TryGetComponent<Animator>(out var animator)) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skin.updateWhenOffscreen = false;
            var avatar = rig.gameObject.AddComponent<HunterAvatar>();
            avatar.hunter = hunter;
            avatar.animator = animator;
            avatar.clipSpeed = WalkClipSpeed * scale;
            Debug.Log($"Project ECHO: Gắn model Hunter {model.name} (cao {height:0.00} m → {HunterHeight:0.00} m, " +
                      $"Walk khớp chân ở {avatar.clipSpeed:0.00} m/s).");
            return true;
        }

        /// <summary>Nâng cấp prefab TAY/Hunter ngay, không cần dựng lại scene (scene dùng instance prefab nên tự cập nhật).</summary>
        [MenuItem("Tools/Project ECHO/Apply Character Models", priority = 16)]
        internal static void ApplyCharacterModels()
        {
            UpgradeTayPrefab(OfficeLevelTools.Root + "/Prefabs/TAY.prefab");
            UpgradeHunterPrefab(OfficeLevelTools.Root + "/Prefabs/Hunter.prefab");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Prefab Hunter đời trước dùng capsule: nâng cấp prefab gốc để mọi scene dùng chung model.</summary>
        internal static void UpgradeHunterPrefab(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || AssetDatabase.LoadAssetAtPath<GameObject>(HunterModelPath) == null) return;
            var existing = asset.transform.Find(Visual);
            if (existing != null && existing.TryGetComponent<HunterAvatar>(out var current) && current.animator != null &&
                current.animator.runtimeAnimatorController != null) return;
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (AttachHunter(contents.GetComponent<HunterBrain>())) PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>Chiều cao thật ở frame đầu clip Idle: bind pose của rig Blender khác tư thế đứng nên phải nướng mesh.</summary>
        private static float PosedHeight(GameObject model, AnimationClip clip)
        {
            var probe = Object.Instantiate(model);
            try
            {
                clip.SampleAnimation(probe, 0);
                float min = float.MaxValue, max = float.MinValue;
                foreach (var skin in probe.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = new Mesh();
                    skin.BakeMesh(mesh, true);
                    foreach (var vertex in mesh.vertices)
                    {
                        float y = skin.transform.TransformPoint(vertex).y;
                        min = Mathf.Min(min, y);
                        max = Mathf.Max(max, y);
                    }
                    Object.DestroyImmediate(mesh);
                }
                return max > min ? max - min : 0;
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }

        /// <summary>Thay capsule "Body" bằng model. Trả về false khi chưa có FBX (giữ capsule để game vẫn chạy).</summary>
        internal static bool AttachTay(PlayerController player)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(TayModelPath);
            if (model == null)
            {
                Debug.LogWarning($"Project ECHO: Chưa có model TAY tại {TayModelPath}, giữ capsule tạm.");
                return false;
            }
            var root = player.transform;
            var old = root.Find(Visual);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (player.body != null) Object.DestroyImmediate(player.body.gameObject);
            player.body = null;

            var rig = new GameObject(Visual).transform;
            rig.SetParent(root, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, rig);
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0, FacingYaw(instance), 0));
            var avatar = rig.gameObject.AddComponent<TayAvatar>();
            avatar.player = player;
            avatar.model = instance.transform;
            var scanner = root.Find("Scanner");
            if (scanner != null) scanner.SetAsLastSibling();
            Bounds bounds = ModelBounds(instance.transform, rig);
            Debug.Log($"Project ECHO: Gắn model TAY {model.name} ({instance.GetComponentsInChildren<MeshFilter>(true).Length} mesh, " +
                      $"cao {bounds.size.y:0.00} m, rộng {bounds.size.x:0.00} m).");
            return true;
        }

        /// <summary>Prefab TAY đời trước dùng capsule: nâng cấp prefab gốc để scene và mọi Level dùng chung model.</summary>
        internal static void UpgradeTayPrefab(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(TayModelPath);
            if (asset == null || model == null) return;
            var existing = asset.transform.Find(Visual);
            if (existing != null && existing.TryGetComponent<TayAvatar>(out var current) && current.model != null &&
                PrefabUtility.GetCorrespondingObjectFromSource(current.model.gameObject) == model) return;
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (AttachTay(contents.GetComponent<PlayerController>())) PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>
        /// Model Blender không quy ước hướng mặt; mặt, mắt, tóc mái nằm phía trước đầu. Lấy trọng tâm các mảnh ở vùng
        /// đầu so với tâm thân: nằm phía -Z thì xoay 180° để TAY nhìn theo +Z như CharacterController.
        /// </summary>
        private static float FacingYaw(GameObject instance)
        {
            var parts = instance.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .Select(f => Transform(f.sharedMesh.bounds, instance.transform.worldToLocalMatrix * f.transform.localToWorldMatrix)).ToArray();
            if (parts.Length == 0) return 0;
            Bounds all = parts[0];
            foreach (var b in parts) all.Encapsulate(b);
            float headLine = all.min.y + all.size.y * 0.72f;
            var head = parts.Where(b => b.min.y > headLine && b.size.x < all.size.x * 0.5f).ToArray();
            if (head.Length == 0) return 0;
            float front = head.Average(b => b.center.z) - all.center.z;
            return front < 0 ? 180 : 0;
        }

        private static Bounds ModelBounds(Transform model, Transform space)
        {
            var filters = model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            Bounds all = Transform(filters[0].sharedMesh.bounds, space.worldToLocalMatrix * filters[0].transform.localToWorldMatrix);
            foreach (var f in filters) all.Encapsulate(Transform(f.sharedMesh.bounds, space.worldToLocalMatrix * f.transform.localToWorldMatrix));
            return all;
        }

        private static Bounds Transform(Bounds local, Matrix4x4 matrix)
        {
            var result = new Bounds(matrix.MultiplyPoint3x4(local.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1);
                result.Encapsulate(matrix.MultiplyPoint3x4(local.min + Vector3.Scale(local.size, corner)));
            }
            return result;
        }
    }
}
