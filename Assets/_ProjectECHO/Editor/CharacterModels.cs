using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Echo.EditMode.Tests")]

namespace ProjectEcho.Editor
{
    /// <summary>
    /// Thiết lập import cho model nhân vật trong Art/Characters (chỉ ở lần import đầu để chỉnh tay trong Inspector không bị ghi đè):
    /// TAY/Animations: rig Mixamo, Humanoid, mỗi file tự tạo avatar; Hunter: rig Generic (Rigify metarig); mainChar-finalModel: mesh tĩnh.
    /// Định nghĩa clip (khung hình, loop, root) được áp lại mỗi lần chạy Apply Character Models ở <see cref="CharacterModels"/>.
    /// </summary>
    internal sealed class CharacterModelImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        private void OnPostprocessModel(GameObject root)
        {
            if (assetPath != CharacterModels.TayRigPath || !TaySkinRepair.IsOriginal(assetPath)) return;
            context.DependsOnSourceAsset(TaySkinRepair.Table);
            TaySkinRepair.Apply(root);
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(CharacterModels.Folder + "/") || !assetImporter.importSettingsMissing) return;
            var importer = (ModelImporter)assetImporter;
            CharacterModels.ApplyBaseSettings(importer);
            if (assetPath.StartsWith(CharacterModels.TayAnimationFolder + "/"))
            {
                CharacterModels.ApplyTayRig(importer, assetPath == CharacterModels.TayRigPath);
                return;
            }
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
        /// <summary>Mesh tĩnh không xương (bản trước khi có rig). Chỉ dùng khi chưa có <see cref="TayRigPath"/>.</summary>
        internal const string TayModelPath = Folder + "/TAY/mainChar-finalModel.fbx";
        internal const string TayAnimationFolder = Folder + "/TAY/Animations";
        /// <summary>Model TAY có rig Mixamo (xuất cùng clip đứng yên) dùng làm hình hiển thị; các file clip khác chỉ cấp hoạt ảnh.</summary>
        internal const string TayRigPath = TayAnimationFolder + "/TAY_Rig_Idle.fbx";
        internal const string TayControllerPath = OfficeLevelTools.AssetsFolder + "/TAY.controller";
        internal const string TayUpperMaskPath = OfficeLevelTools.AssetsFolder + "/TAY_UpperBody.mask";
        internal const string HunterFolder = Folder + "/Hunter";
        /// <summary>Hunter_Locomotion.fbx (bản "7 action"): mesh + Idle/Walk/Run. Hunter.fbx cũ chỉ còn để tham khảo.</summary>
        internal const string HunterModelPath = HunterFolder + "/Hunter_Locomotion.fbx";
        /// <summary>Hunter_Actions.fbx (bản "11 action"): clip trạng thái, cùng hệ xương metarig (thiếu đường dẫn ngón chân).</summary>
        internal const string HunterActionsPath = HunterFolder + "/Hunter_Actions.fbx";
        internal const string HunterControllerPath = OfficeLevelTools.AssetsFolder + "/Hunter.controller";
        internal const string HunterUpperMaskPath = OfficeLevelTools.AssetsFolder + "/Hunter_UpperBody.mask";
        internal const string Visual = "Visual";
        /// <summary>Chiều cao hiển thị của Hunter, độc lập với agent đi qua cửa.</summary>
        internal const float HunterHeight = 2.35f;
        private const string IdleClip = "Idle", WalkClip = "Walk", RunClip = "Run";

        /// <summary>
        /// Một clip cắt từ một take: khung hình theo fps của file, bakeY = giữ độ cao hông trong tư thế, feet = độ cao gốc tính theo
        /// bàn chân (Root Transform Position Y "Based Upon: Feet") thay vì giữ độ cao gốc của file, lift = Root Transform Position Y
        /// "Offset" (đơn vị chuẩn hóa của Humanoid; số âm nâng nhân vật lên).
        /// </summary>
        internal readonly struct ClipSpec
        {
            public readonly string file, name, take;
            public readonly float first, last;
            public readonly bool loop, bakeY, feet;
            public readonly float lift;

            public ClipSpec(string file, string name, string take, float first, float last, bool loop, bool bakeY = true, bool feet = false,
                float lift = 0)
            {
                this.file = file;
                this.name = name;
                this.take = take;
                this.first = first;
                this.last = last;
                this.loop = loop;
                this.bakeY = bakeY;
                this.feet = feet;
                this.lift = lift;
            }
        }

        /// <summary>
        /// Độ bù gốc chung cho 5 clip của blend Crouch: −0,1125 nâng TAY khoảng 8 cm (đo bằng mesh bake: CrouchIdle lún 8,3 → 0,3 cm).
        /// Không dùng "Based Upon Feet" ở đây vì Unity tính độ bù riêng từng clip (CrouchBack chỉ được nâng 0,7 cm, các hướng khác
        /// 6–7 cm), trộn hướng sẽ làm TAY tụt khi đi lùi. Cùng một độ bù thì đổi hướng không làm chân nhấp nhô.
        /// </summary>
        internal const float CrouchLift = -0.1125f;

        // JumpAir để CharacterController quyết định độ cao. Bù riêng phần lún còn lại khi đứng dậy, nhặt thấp và đặt bẫy
        // theo mesh đã biến dạng trên prefab có Animator, giữ nguyên độ cao của cả nhóm Crouch.
        internal static readonly ClipSpec[] TayClips =
        {
            new("TAY_Rig_Idle", "Idle", "dung yen", 0, 250, true),
            new("TAY_Walk", "Walk", "walk", 0, 35, true),
            new("TAY_Run", "Run", "mixamo", 0, 22, true),
            new("TAY_Jump", "JumpAir", "jumpp", 14, 33, false, false),
            new("TAY_Jump", "Land", "jumpp", 33, 51, false, feet: true),
            new("TAY_CrouchIdle", "CrouchIdle", "crouch idle", 0, 81, true, lift: CrouchLift),
            new("TAY_CrouchForward", "CrouchWalk", "crouch forward", 0, 85, true, lift: CrouchLift),
            new("TAY_CrouchForward", "StandUp", "crouch idle to stand", 0, 29, false, feet: true, lift: -0.023f),
            // Docs/Design "Tay - di ngoi lui.fbx" và "TAY - crouch (walk left +right…)": đi lùi và đi ngang khi cúi, tại chỗ, lặp.
            new("TAY_CrouchBack", "CrouchBack", "mixamo", 0, 46, true, lift: CrouchLift),
            new("TAY_CrouchStrafe", "CrouchLeft", "crouch walk left", 0, 86, true, lift: CrouchLift),
            new("TAY_CrouchStrafe", "CrouchRight", "crouch walk right", 0, 94, true, lift: CrouchLift),
            new("TAY_PickGround", "PickLow", "pick duoi dat", 24, 156, false, feet: true, lift: -0.017f),
            new("TAY_PickWaist", "PickHigh", "pick ngang", 12, 70, false, feet: true),
            new("TAY_DoorRelay", "OpenDoor", "open the door", 15, 75, false),
            new("TAY_DoorRelay", "PushButton", "button relay", 15, 75, false),
            new("TAY_DoorRelay", "Unlock", "open the door", 15, 75, true),
            new("TAY_PlaceTrap", "PlaceMine", "datbay", 3, 57, false, lift: -0.045f),
        };

        internal static readonly ClipSpec[] HunterClips =
        {
            new("Hunter_Locomotion", IdleClip, "hunter - idle", -1, -1, true),
            new("Hunter_Locomotion", WalkClip, "walk - 2", -1, -1, true),
            new("Hunter_Locomotion", RunClip, "run - 2", -1, -1, true),
            // "Cúi" là chuyển động từ đứng sang cúi. Chỉ giữ cuối tư thế, đi rình dùng một chu kỳ bước khép kín.
            // Unity bỏ tư thế cuối nếu first == last. Giữ 0,05 khung cuối và kéo dài thành 2 s trong blend tree.
            new("Hunter_Actions", "ProwlIdle", "di chuyen cui | cui", 13.95f, 14, true),
            new("Hunter_Actions", "Prowl", "di chuyen cui | di chuyen", 31, 67, true),
            new("Hunter_Actions", "LookLow", "cui tim 2", -1, -1, true),
            new("Hunter_Actions", "Expose", "hit duoi ban", -1, -1, false),
            new("Hunter_Actions", "Smash", "hit duoi ban", -1, -1, true),
            new("Hunter_Actions", "Stunned", "hit2", -1, -1, false),
            new("Hunter_Actions", "Capture", "jump_scary", -1, -1, false),
            new("Hunter_Actions", "Roar", "gam gu", -1, -1, false),
            new("Hunter_Actions", "Jolt", "effect trap", -1, -1, false),
        };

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

        /// <summary>Mỗi file có số xương khác nhau (41–54) nên tự tạo avatar; chỉ file rig cần vật liệu.</summary>
        internal static void ApplyTayRig(ModelImporter importer, bool visual)
        {
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.materialImportMode = visual ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None;
        }

        /// <summary>So khớp tên take bỏ dấu tiếng Việt và chữ hoa (Blender xuất "Gầm gừ" có thể ở dạng tổ hợp NFD).</summary>
        internal static string Fold(string text)
        {
            var builder = new StringBuilder();
            foreach (char c in text.Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
            return builder.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant().Replace('đ', 'd').Replace("  ", " ");
        }

        /// <summary>Áp danh sách clip cho mọi file trong <paramref name="specs"/>. Trả về false nếu thiếu file hoặc take.</summary>
        private static bool ConfigureClips(string folder, IEnumerable<ClipSpec> specs, bool humanoid)
        {
            bool ok = true;
            foreach (var group in specs.GroupBy(s => s.file))
            {
                string path = $"{folder}/{group.Key}.fbx";
                if (AssetImporter.GetAtPath(path) is not ModelImporter importer)
                {
                    Debug.LogWarning($"Project ECHO: Thiếu {path}.");
                    ok = false;
                    continue;
                }
                bool settings = humanoid
                    ? importer.animationType != ModelImporterAnimationType.Human || !importer.importAnimation || importer.importLights || importer.importCameras
                    : importer.animationType != ModelImporterAnimationType.Generic || !importer.importAnimation;
                if (settings)
                {
                    if (humanoid)
                    {
                        importer.importLights = importer.importCameras = false;
                        ApplyTayRig(importer, path == TayRigPath);
                    }
                    else
                    {
                        importer.animationType = ModelImporterAnimationType.Generic;
                        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                        importer.importAnimation = true;
                        importer.optimizeGameObjects = false;
                    }
                    importer.SaveAndReimport();
                }
                var clips = new List<ModelImporterClipAnimation>();
                foreach (var spec in group)
                {
                    // defaultClipAnimations trả mảng mới mỗi lần gọi: hai clip cắt từ cùng một take không được dùng chung object.
                    var takes = importer.defaultClipAnimations;
                    var take = takes.Where(t => Fold(t.takeName).Contains(spec.take)).OrderBy(t => t.takeName.Length).FirstOrDefault();
                    if (take == null)
                    {
                        Debug.LogWarning($"Project ECHO: {path} không có take '{spec.take}' ({string.Join(", ", takes.Select(t => t.takeName))}).");
                        ok = false;
                        continue;
                    }
                    take.name = spec.name;
                    if (spec.first >= 0)
                    {
                        take.firstFrame = Mathf.Max(take.firstFrame, spec.first);
                        take.lastFrame = Mathf.Min(take.lastFrame, spec.last);
                    }
                    take.loopTime = spec.loop;
                    take.loopPose = spec.loop && humanoid;
                    // Clip tại chỗ (hông gần như không dịch): nướng hướng, XZ vào tư thế; hướng gốc theo thân (Body Orientation) để mọi
                    // clip cùng nhìn +Z như CharacterController, kể cả take mà người dựng đã xoay nhân vật trong Blender.
                    take.lockRootRotation = true;
                    take.keepOriginalOrientation = !humanoid;
                    take.lockRootPositionXZ = true;
                    take.keepOriginalPositionXZ = true;
                    take.lockRootHeightY = spec.bakeY;
                    // feet: chân bám sàn suốt clip. Land, PickLow, PickHigh, StandUp (khuỵu gối) làm chân xuyên sàn 1,7–9,5 cm khi giữ
                    // độ cao gốc của file. Blend Crouch dùng lift (CrouchLift) thay cho feet.
                    take.keepOriginalPositionY = !spec.feet;
                    take.heightFromFeet = spec.feet;
                    take.heightOffset = spec.lift;
                    clips.Add(take);
                }
                if (ClipSignature(importer.clipAnimations) == ClipSignature(clips)) continue;
                importer.clipAnimations = clips.ToArray();
                importer.SaveAndReimport();
            }
            return ok;
        }

        /// <summary>
        /// Chữ ký mọi thiết lập clip mà <see cref="ConfigureClips"/> đặt; khác chữ ký thì mới ghi và reimport (sửa tay một trường bất kỳ,
        /// kể cả giữ vị trí gốc XZ/Y hay Height From Feet, đều được sửa lại; chạy lại khi đã đúng thì không reimport).
        /// </summary>
        internal static string ClipSignature(IEnumerable<ModelImporterClipAnimation> list) => string.Join(";", list.Select(c =>
            $"{c.name}|{c.takeName}|{c.firstFrame}|{c.lastFrame}|{c.loopTime}|{c.loopPose}|{c.lockRootHeightY}|{c.lockRootRotation}|" +
            $"{c.lockRootPositionXZ}|{c.keepOriginalOrientation}|{c.keepOriginalPositionXZ}|{c.keepOriginalPositionY}|{c.heightFromFeet}|" +
            c.heightOffset.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));

        internal static bool ConfigureTayImport() => ConfigureClips(TayAnimationFolder, TayClips, true);

        /// <summary>
        /// Hunter_Locomotion có Idle/Walk/Run (các take "Walk-1/3", "run-1/3" chỉ 4–6 khung, bỏ); Hunter_Actions cấp clip trạng thái.
        /// Vật liệu Blender (Material.001 xám, Red) được thay bằng vật liệu dự án để mắt đỏ phát sáng trong văn phòng tối.
        /// </summary>
        internal static bool ConfigureHunterImport()
        {
            if (AssetImporter.GetAtPath(HunterModelPath) is not ModelImporter importer) return false;
            if (!ConfigureClips(HunterFolder, HunterClips.Where(c => c.file == "Hunter_Locomotion"), false)) return false;
            ConfigureClips(HunterFolder, HunterClips.Where(c => c.file == "Hunter_Actions"), false);
            if (AssetImporter.GetAtPath(HunterActionsPath) is ModelImporter actions && actions.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                actions.materialImportMode = ModelImporterMaterialImportMode.None;
                actions.SaveAndReimport();
            }
            var armor = Paint("Hunter armor", new Color(0.36f, 0.38f, 0.4f), 0, 0.55f, 0.42f);
            var eye = Paint("Hunter visor", new Color(1, 0.19f, 0.11f), 1.8f, 0, 0.26f);
            var map = importer.GetExternalObjectMap();
            bool dirty = false;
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

        private static Dictionary<string, AnimationClip> Clips(params string[] paths) =>
            paths.SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                .Where(c => !c.name.StartsWith("__preview__"))
                .GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());

        private static Dictionary<string, AnimationClip> TayClipAssets() =>
            Clips(TayClips.Select(s => $"{TayAnimationFolder}/{s.file}.fbx").Distinct().ToArray());

        // ---------------------------------------------------------------- Hunter controller

        /// <summary>Lớp 0: Locomotion (Idle/Walk/Run theo Move) + trạng thái AI; lớp 1 nửa trên: Roar, Jolt.</summary>
        internal static RuntimeAnimatorController HunterController()
        {
            var clips = Clips(HunterModelPath, HunterActionsPath);
            if (!clips.TryGetValue(IdleClip, out var idle) || !clips.TryGetValue(WalkClip, out var walk)) return null;
            clips.TryGetValue(RunClip, out var run);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(HunterControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(HunterControllerPath);
            clips["FastWalk"] = AssetDatabase.LoadAssetAtPath<AnimationClip>(HunterFolder + "/FastWalk.anim")
                ?? throw new System.InvalidOperationException("Thiếu FastWalk.anim của Hunter.");
            ConfigureHunterController(controller, idle, walk, run, clips, UpperMask(HunterUpperMaskPath, null));
            AssetDatabase.SaveAssets();
            return controller;
        }

        // Repair in place: prefabs and scenes must keep both the controller GUID and its existing state references.
        internal static void ConfigureHunterController(AnimatorController controller, AnimationClip idle, AnimationClip walk,
            AnimationClip run = null, IReadOnlyDictionary<string, AnimationClip> extras = null, AvatarMask upperMask = null)
        {
            EnsureFloat(controller, "Move", 0);
            EnsureFloat(controller, "Cadence", 1);
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
            var machine = controller.layers[0].stateMachine;
            var state = machine.defaultState;
            if (state == null)
                state = machine.states.Select(child => child.state).FirstOrDefault(candidate => candidate.name == "Locomotion")
                    ?? machine.AddState("Locomotion");
            machine.defaultState = state;
            var children = new List<ChildMotion>
            {
                new() { motion = idle, threshold = 0, timeScale = 1 },
                new() { motion = walk, threshold = 1, timeScale = 1 }
            };
            if (extras != null && extras.TryGetValue("FastWalk", out var fastWalk))
                children.Add(new ChildMotion { motion = fastWalk, threshold = HunterAvatar.FastWalkMove, timeScale = 1 });
            if (run != null) children.Add(new ChildMotion { motion = run, threshold = 2, timeScale = 1 });
            Tree(controller, state, "Move", children.ToArray());
            state.speedParameter = "Cadence";
            state.speedParameterActive = true;
            EditorUtility.SetDirty(state);
            if (extras != null)
            {
                AnimationClip Get(string name) => extras.TryGetValue(name, out var clip) ? clip : null;
                if (Get("Prowl") != null)
                {
                    var prowl = State(machine, HunterAvatar.Prowl, null);
                    var resting = Get("ProwlIdle");
                    Tree(controller, prowl, "Move", new ChildMotion { motion = resting ?? idle, threshold = 0, timeScale = resting != null ? resting.length / 2 : 1 },
                        new ChildMotion { motion = Get("Prowl"), threshold = 1, timeScale = 1 });
                    prowl.speedParameter = "Cadence";
                    prowl.speedParameterActive = true;
                }
                foreach (var name in new[] { HunterAvatar.LookLow, HunterAvatar.Expose, HunterAvatar.Smash, HunterAvatar.Stunned, HunterAvatar.Capture })
                    if (Get(name) != null) State(machine, name, Get(name));
                if (Get(HunterAvatar.Roar) != null || Get(HunterAvatar.Jolt) != null)
                {
                    var upper = Layer(controller, HunterAvatar.UpperLayer, "Upper", upperMask);
                    upper.defaultState = State(upper, HunterAvatar.Empty, null);
                    foreach (var name in new[] { HunterAvatar.Roar, HunterAvatar.Jolt })
                        if (Get(name) != null) State(upper, name, Get(name));
                }
            }
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
        }

        // ---------------------------------------------------------------- TAY controller

        /// <summary>Tốc độ bàn chân tự nhiên (m/s) của clip di chuyển TAY, đo trên rig khi dựng controller.</summary>
        internal struct TayGait
        {
            public float walk, run, crouch;
        }

        internal static RuntimeAnimatorController TayController(PlayerTuning tuning, out TayGait gait)
        {
            gait = default;
            var clips = TayClipAssets();
            string[] required = TayClips.Select(s => s.name).ToArray();
            var missing = required.Where(n => !clips.ContainsKey(n)).ToArray();
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(TayRigPath);
            if (missing.Length > 0 || rig == null)
            {
                Debug.LogWarning($"Project ECHO: TAY thiếu clip {string.Join(", ", missing)}; giữ hoạt ảnh thủ tục.");
                return null;
            }
            gait.walk = FootSpeed(rig, clips["Walk"]);
            gait.run = FootSpeed(rig, clips["Run"]);
            gait.crouch = FootSpeed(rig, clips["CrouchWalk"]);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(TayControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(TayControllerPath);
            ConfigureTayController(controller, clips, tuning, gait, UpperMask(TayUpperMaskPath, rig), rig);
            AssetDatabase.SaveAssets();
            Debug.Log($"Project ECHO: TAY.controller — bàn chân Walk {gait.walk:0.00} m/s, Run {gait.run:0.00} m/s, Crouch {gait.crouch:0.00} m/s " +
                      $"(gameplay {tuning.forwardSpeed}/{tuning.sprintSpeed}/{tuning.crouchSpeed} m/s).");
            return controller;
        }

        /// <summary>
        /// Lớp 0: Locomotion (Idle 0 → Walk → Run theo Speed m/s), Crouch (trộn 2D CrouchIdle/Walk/Back/Left/Right theo MoveX, MoveZ), JumpAir, Land, StandUp.
        /// Ngưỡng blend = tốc độ bàn chân đo được của clip nên chân không trượt; nhanh hơn Run/CrouchWalk thì <see cref="TayAnimator"/>
        /// tăng Cadence. Clip TAY đo được Walk ~0,9 m/s, Run ~2,6 m/s trong khi GDD 4.1.2 cho đi 3,5 m/s, chạy nhanh 5 m/s: ở tốc độ
        /// gameplay TAY chạy nhẹ (Run ×1,3) và chạy nhanh (Run ×1,9), Walk chỉ hiện lúc tăng/giảm tốc. Lớp 1 toàn thân và lớp 2
        /// nửa trên chứa cùng các cử chỉ.
        /// </summary>
        internal static void ConfigureTayController(AnimatorController controller, IReadOnlyDictionary<string, AnimationClip> clips,
            PlayerTuning tuning, TayGait gait, AvatarMask upperMask, GameObject rig = null)
        {
            EnsureFloat(controller, "Speed", 0);
            EnsureFloat(controller, "Cadence", 1);
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
            var machine = controller.layers[0].stateMachine;
            float walk = gait.walk > 0.1f ? gait.walk : tuning.forwardSpeed * 0.5f;
            float run = gait.run > walk ? gait.run : Mathf.Max(walk * 2, tuning.forwardSpeed);

            var locomotion = State(machine, TayAnimator.Locomotion, null, ik: true);
            Tree(controller, locomotion, "Speed",
                new ChildMotion { motion = clips["Idle"], threshold = 0, timeScale = clips["Idle"].length / 3f },
                new ChildMotion { motion = clips["Walk"], threshold = walk, timeScale = 1 },
                new ChildMotion { motion = clips["Run"], threshold = run, timeScale = 1 });
            locomotion.speedParameter = "Cadence";
            locomotion.speedParameterActive = true;
            machine.defaultState = locomotion;
            // Cúi: giữ mặt theo camera, trộn 2D theo hướng đi (MoveX, MoveZ đã chia cho tốc độ bàn chân, nên 1 = đúng nhịp clip).
            EnsureFloat(controller, "MoveX", 0);
            EnsureFloat(controller, "MoveZ", 0);
            // Clip lùi/ngang có nhịp bàn chân khác clip tới (đo: lùi ~0,62, ngang ~0,8 m/s): timeScale đưa mọi hướng về nhịp CrouchWalk.
            var crouch = State(machine, TayAnimator.Crouch, null, ik: true);
            float Pace(string name)
            {
                float measured = rig != null && gait.crouch > 0.1f ? FootSpeed(rig, clips[name]) : 0;
                return measured > 0.1f ? Mathf.Clamp(gait.crouch / measured, 0.5f, 2.5f) : 1;
            }
            Tree2D(controller, crouch, "MoveX", "MoveZ",
                (clips["CrouchIdle"], Vector2.zero, clips["CrouchIdle"].length / 2f),
                (clips["CrouchWalk"], Vector2.up, 1),
                (clips["CrouchBack"], Vector2.down, Pace("CrouchBack")),
                (clips["CrouchLeft"], Vector2.left, Pace("CrouchLeft")),
                (clips["CrouchRight"], Vector2.right, Pace("CrouchRight")));
            crouch.speedParameter = "Cadence";
            crouch.speedParameterActive = true;
            // Nhảy: pha bay (0,45–1,1 s gốc) kéo theo thời gian bay thật ~0,8 s; đáp 0,6 s.
            State(machine, TayAnimator.JumpAir, clips["JumpAir"], 0.8f);
            State(machine, TayAnimator.Land, clips["Land"], 1.2f, true);
            State(machine, TayAnimator.StandUp, clips["StandUp"], clips["StandUp"].length / 0.6f, true);

            // GDD 4.1.9 (giây). Hai lớp phát cùng nhịp dù clip nguồn có độ dài và tốc độ khung hình khác nhau.
            var gestures = new (string name, float seconds)[]
            {
                ("PickLow", 0.8f), ("PickHigh", 0.8f), ("OpenDoor", 0.8f), ("PushButton", 1.5f), ("PlaceMine", 0.8f), (TayAnimator.Unlock, 1)
            };
            foreach (var (index, name, mask) in new[] { (TayAnimator.FullLayer, "Action Full", (AvatarMask)null), (TayAnimator.UpperLayer, "Action Upper", upperMask) })
            {
                var layer = Layer(controller, index, name, mask);
                layer.defaultState = State(layer, TayAnimator.Empty, null);
                foreach (var (gesture, seconds) in gestures)
                    State(layer, gesture, clips[gesture], clips[gesture].length / seconds);
                EditorUtility.SetDirty(layer);
            }
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
        }

        /// <summary>
        /// Tốc độ trung bình của bàn chân trụ (bàn chân thấp, sát sàn) khi clip chạy tại chỗ: đúng bằng tốc độ thân cần có để chân
        /// không trượt. Dùng được cho cả Humanoid (retarget lên rig) lẫn Generic.
        /// </summary>
        internal static float FootSpeed(GameObject model, AnimationClip clip, float scale = 1)
        {
            var instance = Object.Instantiate(model);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.localScale = Vector3.one * scale;
            try
            {
                var animator = instance.GetComponent<Animator>();
                Transform left, right;
                if (animator != null && animator.isHuman)
                {
                    left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                }
                else
                {
                    var all = instance.GetComponentsInChildren<Transform>(true);
                    if (clip.name is WalkClip or RunClip)
                    {
                        left = all.FirstOrDefault(t => t.name == "toe.L");
                        right = all.FirstOrDefault(t => t.name == "toe.R");
                    }
                    else
                    {
                        left = all.FirstOrDefault(t => t.name == "foot.L" && t.parent != null && t.parent.name.StartsWith("shin"));
                        right = all.FirstOrDefault(t => t.name == "foot.R" && t.parent != null && t.parent.name.StartsWith("shin"));
                    }
                }
                if (left == null || right == null) return 0;
                // SampleAnimation áp đúng pose cả Humanoid; PlayableGraph đánh giá thủ công ở Editor trả pose trễ một nhịp.
                const int steps = 120;
                float dt = clip.length / steps;
                var samples = new Vector3[2, steps + 1];
                for (int i = 0; i <= steps; i++)
                {
                    clip.SampleAnimation(instance, i * dt);
                    samples[0, i] = left.position;
                    samples[1, i] = right.position;
                }
                // Ở Hunter, foot là khớp cao hơn sàn nửa mét. Đo một chu kỳ Walk
                // bằng tổng quãng đường hai ngón chân lùi trong hệ tọa độ của rig.
                if (clip.name == WalkClip && animator != null && !animator.isHuman)
                {
                    float distance = 0;
                    for (int foot = 0; foot < 2; foot++)
                        for (int i = 1; i <= steps; i++)
                            distance += Mathf.Max(0, samples[foot, i - 1].z - samples[foot, i].z);
                    return distance / clip.length;
                }
                // Clip Run có pha bay. Chỉ đo vận tốc dọc lúc mũi chân chạm đất,
                // dùng trung vị để bỏ qua gia tốc lúc tiếp đất và nhấc chân.
                bool run = clip.name == RunClip && animator != null && !animator.isHuman;
                var stance = run ? new List<float>() : null;
                float total = 0;
                int count = 0;
                for (int foot = 0; foot < 2; foot++)
                {
                    float floor = float.MaxValue;
                    for (int i = 0; i <= steps; i++) floor = Mathf.Min(floor, samples[foot, i].y);
                    for (int i = 1; i <= steps; i++)
                    {
                        float cutoff = floor + (run ? 0.03f : 0.035f * scale);
                        if (samples[foot, i].y > cutoff || samples[foot, i - 1].y > cutoff) continue;
                        var step = samples[foot, i] - samples[foot, i - 1];
                        if (run) stance.Add(-step.z / dt);
                        total += new Vector2(step.x, step.z).magnitude / dt;
                        count++;
                    }
                }
                if (run && stance.Count > 0)
                {
                    stance.Sort();
                    return stance[stance.Count / 2];
                }
                return count > 0 ? total / count : 0;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        // ---------------------------------------------------------------- controller helpers

        private static void EnsureFloat(AnimatorController controller, string name, float defaultValue)
        {
            var parameter = controller.parameters.FirstOrDefault(p => p.name == name);
            if (parameter != null && parameter.type == AnimatorControllerParameterType.Float) return;
            if (parameter != null) controller.RemoveParameter(parameter);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = name, type = AnimatorControllerParameterType.Float, defaultFloat = defaultValue
            });
        }

        private static AnimatorState State(AnimatorStateMachine machine, string name, Motion motion, float speed = 1, bool ik = false)
        {
            var state = machine.states.Select(child => child.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
            if (motion != null || state.motion is not BlendTree) state.motion = motion;
            state.speed = speed;
            state.iKOnFeet = ik;
            state.writeDefaultValues = true;
            EditorUtility.SetDirty(state);
            return state;
        }

        private static BlendTree Tree(AnimatorController controller, AnimatorState state, string parameter, params ChildMotion[] children)
        {
            var tree = state.motion as BlendTree;
            if (tree == null)
            {
                tree = new BlendTree { name = state.name, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(tree, controller);
                state.motion = tree;
            }
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = parameter;
            tree.useAutomaticThresholds = false;
            tree.children = children;
            EditorUtility.SetDirty(tree);
            return tree;
        }

        private static BlendTree Tree2D(AnimatorController controller, AnimatorState state, string x, string y, params (Motion motion, Vector2 position, float timeScale)[] children)
        {
            var tree = state.motion as BlendTree;
            if (tree == null)
            {
                tree = new BlendTree { name = state.name, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(tree, controller);
                state.motion = tree;
            }
            tree.blendType = BlendTreeType.FreeformDirectional2D;
            tree.blendParameter = x;
            tree.blendParameterY = y;
            tree.useAutomaticThresholds = false;
            tree.children = children.Select(c => new ChildMotion { motion = c.motion, position = c.position, timeScale = c.timeScale }).ToArray();
            EditorUtility.SetDirty(tree);
            return tree;
        }

        private static AnimatorStateMachine Layer(AnimatorController controller, int index, string name, AvatarMask mask)
        {
            while (controller.layers.Length <= index) controller.AddLayer(name);
            var layers = controller.layers;
            layers[index].avatarMask = mask;
            layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
            layers[index].defaultWeight = 0;
            controller.layers = layers;
            return controller.layers[index].stateMachine;
        }

        /// <summary>
        /// Mask nửa trên. Humanoid: thân, đầu, tay. Generic (Hunter, <paramref name="rig"/> = null): mọi xương dưới
        /// metarig/spine/spine.001 (lưng trở lên: vai, tay, cổ, đầu), không có hông và chân.
        /// </summary>
        private static AvatarMask UpperMask(string path, GameObject rig)
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            bool created = mask == null;
            if (created) mask = new AvatarMask();
            if (rig != null)
            {
                for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                    mask.SetHumanoidBodyPartActive(part, part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or AvatarMaskBodyPart.LeftArm
                        or AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers);
            }
            else
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(HunterModelPath);
                if (model != null)
                {
                    var paths = model.GetComponentsInChildren<Transform>(true).Select(t => AnimationUtility.CalculateTransformPath(t, model.transform)).ToArray();
                    mask.transformCount = paths.Length;
                    for (int i = 0; i < paths.Length; i++)
                    {
                        mask.SetTransformPath(i, paths[i]);
                        mask.SetTransformActive(i, paths[i].StartsWith("metarig/spine/spine.001"));
                    }
                }
            }
            if (created) AssetDatabase.CreateAsset(mask, path);
            else EditorUtility.SetDirty(mask);
            return mask;
        }

        // ---------------------------------------------------------------- prefabs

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
            var clips = controller.animationClips;
            float height = PosedHeight(model, clips.First(c => c.name == IdleClip));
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
            (avatar.clipSpeed, avatar.runClipSpeed, avatar.prowlClipSpeed) = HunterGait(model, controller, scale);
            Debug.Log($"Project ECHO: Gắn model Hunter {model.name} (cao {height:0.00} m → {HunterHeight:0.00} m, bàn chân Walk " +
                      $"{avatar.clipSpeed:0.00} m/s, Run {avatar.runClipSpeed:0.00} m/s, Prowl {avatar.prowlClipSpeed:0.00} m/s; " +
                      $"{clips.Length} clip: {string.Join(", ", clips.Select(c => c.name).Distinct())}).");
            return true;
        }

        /// <summary>Tốc độ bàn chân (m/s, đã nhân tỉ lệ) của Walk, Run, Prowl; thiếu clip thì suy từ Walk.</summary>
        private static (float walk, float run, float prowl) HunterGait(GameObject model, RuntimeAnimatorController controller, float scale)
        {
            float Speed(string name, float fallback)
            {
                var clip = controller.animationClips.FirstOrDefault(c => c.name == name);
                float measured = clip != null ? FootSpeed(model, clip, scale) : 0;
                return measured > 0.1f ? measured : fallback;
            }
            float walk = Speed(WalkClip, 0.55f * scale);
            return (walk, Speed(RunClip, walk * 2), Speed("Prowl", walk * 0.8f));
        }

        /// <summary>Nâng cấp prefab TAY/Hunter ngay, không cần dựng lại scene (scene dùng instance prefab nên tự cập nhật).</summary>
        [MenuItem("Tools/Project ECHO/Apply Character Models", priority = 16)]
        internal static void ApplyCharacterModels()
        {
            UpgradeTayPrefab(OfficeLevelTools.Root + "/Prefabs/TAY.prefab");
            UpgradeHunterPrefab(OfficeLevelTools.Root + "/Prefabs/Hunter.prefab");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Prefab Hunter đời trước dùng capsule hoặc model cũ: nâng cấp prefab gốc để mọi scene dùng chung model.</summary>
        internal static void UpgradeHunterPrefab(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HunterModelPath);
            if (asset == null || model == null || !ConfigureHunterImport()) return;
            var controller = HunterController(); // sửa tại chỗ: định nghĩa clip có thể vừa đổi
            var existing = asset.transform.Find(Visual);
            if (existing != null && existing.TryGetComponent<HunterAvatar>(out var current) && current.animator != null &&
                current.animator.runtimeAnimatorController == controller &&
                PrefabUtility.GetCorrespondingObjectFromSource(current.animator.gameObject) == model)
            {
                float scale = current.animator.transform.localScale.x;
                float height = PosedHeight(model, controller.animationClips.First(c => c.name == IdleClip)) * scale;
                var gait = HunterGait(model, controller, scale);
                if (Mathf.Abs(height - HunterHeight) < 0.01f &&
                    Mathf.Abs(gait.walk - current.clipSpeed) < 0.01f && Mathf.Abs(gait.run - current.runClipSpeed) < 0.01f &&
                    Mathf.Abs(gait.prowl - current.prowlClipSpeed) < 0.01f) return;
            }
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

        /// <summary>
        /// Gắn model TAY: ưu tiên rig Humanoid + <see cref="TayAnimator"/>; chưa có rig/clip thì dùng mesh tĩnh + <see cref="TayAvatar"/>.
        /// Trả về false khi không có model nào (giữ capsule để game vẫn chạy).
        /// </summary>
        internal static bool AttachTay(PlayerController player)
        {
            var root = player.transform;
            RuntimeAnimatorController controller = null;
            TayGait gait = default;
            var rigModel = AssetDatabase.LoadAssetAtPath<GameObject>(TayRigPath);
            if (rigModel != null && player.tuning != null && ConfigureTayImport())
            {
                rigModel = AssetDatabase.LoadAssetAtPath<GameObject>(TayRigPath);
                controller = TayController(player.tuning, out gait);
            }
            var model = controller != null ? rigModel : AssetDatabase.LoadAssetAtPath<GameObject>(TayModelPath);
            if (model == null)
            {
                Debug.LogWarning($"Project ECHO: Chưa có model TAY tại {TayRigPath} hoặc {TayModelPath}, giữ capsule tạm.");
                return false;
            }
            var old = root.Find(Visual);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (player.body != null) Object.DestroyImmediate(player.body.gameObject);
            player.body = null;

            var rig = new GameObject(Visual).transform;
            rig.SetParent(root, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, rig);
            var scanner = root.Find("Scanner");
            if (scanner != null) scanner.SetAsLastSibling();
            if (controller != null)
            {
                instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (!instance.TryGetComponent<Animator>(out var animator)) animator = instance.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (!instance.TryGetComponent<RootMotionSink>(out _)) instance.AddComponent<RootMotionSink>();
                var driver = rig.gameObject.AddComponent<TayAnimator>();
                driver.player = player;
                driver.animator = animator;
                driver.runSpeed = gait.run > 0.1f ? gait.run : player.tuning.forwardSpeed;
                driver.crouchSpeed = gait.crouch > 0.1f ? gait.crouch : player.tuning.crouchSpeed;
                Debug.Log($"Project ECHO: Gắn rig TAY {model.name} (Humanoid {animator.avatar != null && animator.avatar.isHuman}, " +
                          $"{instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length} skinned mesh).");
                return true;
            }
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0, FacingYaw(instance), 0));
            var avatar = rig.gameObject.AddComponent<TayAvatar>();
            avatar.player = player;
            avatar.model = instance.transform;
            Bounds bounds = ModelBounds(instance.transform, rig);
            Debug.Log($"Project ECHO: Gắn model tĩnh TAY {model.name} ({instance.GetComponentsInChildren<MeshFilter>(true).Length} mesh, " +
                      $"cao {bounds.size.y:0.00} m, rộng {bounds.size.x:0.00} m).");
            return true;
        }

        /// <summary>Prefab TAY đời trước dùng capsule/mesh tĩnh: nâng cấp prefab gốc để scene và mọi Level dùng chung model.</summary>
        internal static void UpgradeTayPrefab(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) return;
            var rigModel = AssetDatabase.LoadAssetAtPath<GameObject>(TayRigPath);
            var tuning = asset.GetComponent<PlayerController>()?.tuning;
            var existing = asset.transform.Find(Visual);
            if (rigModel != null && tuning != null && existing != null && existing.TryGetComponent<TayAnimator>(out var current) &&
                current.animator != null && PrefabUtility.GetCorrespondingObjectFromSource(current.animator.gameObject) == rigModel &&
                current.animator.GetComponent<RootMotionSink>() != null &&
                ConfigureTayImport() && TayController(tuning, out var gait) == current.animator.runtimeAnimatorController &&
                Mathf.Abs(current.runSpeed - gait.run) < 0.01f && Mathf.Abs(current.crouchSpeed - gait.crouch) < 0.01f) return;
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
