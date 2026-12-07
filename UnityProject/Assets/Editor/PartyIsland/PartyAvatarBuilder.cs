using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland.EditorTools
{
    /// <summary>
    /// 生成 12 套模块化 AvatarV4 角色 prefab。
    /// 源服装 FBX 都带同一套骨架子集；这里不依赖 auto_*.prefab 的外部骨骼引用，
    /// 而是按骨骼名把 SkinnedMeshRenderer 重绑到 AvatarV4Fbx 的完整骨架上。
    /// </summary>
    public static class PartyAvatarBuilder
    {
        const string Gms = "Assets/ThirdParty/GmsAssets/";
        const string OutDir = "Assets/AssetRaw/Actor/PartyAvatars/";
        const string AccDir = "Assets/AssetRaw/Actor/PartyAccessories/";
        const string MaterialDir = "Assets/AssetRaw/Materials/Avatar/";
        const string ControllerPath = OutDir + "PartyHumanoid.controller";
        const string CarryClipPath = OutDir + "PartyCarryOverhead.anim";
        const string SmoothWalkClipPath = OutDir + "PartyWalkSmooth.anim";
        const string UpperMaskPath = OutDir + "PartyUpperBody.mask";

        sealed class Preset
        {
            public string Name;
            public int Head, Hair;
            public string Top, Bottom, Shoes, Hat, Glasses, Back, Accessory;
            public Color Skin;
        }

        static readonly Color[] Skins =
        {
            new Color(1f, 0.80f, 0.64f), new Color(0.96f, 0.70f, 0.52f),
            new Color(0.72f, 0.48f, 0.34f), new Color(1f, 0.88f, 0.74f)
        };

        static readonly Color[] HairColors =
        {
            new Color(0.28f, 0.18f, 0.12f), new Color(0.90f, 0.70f, 0.26f),
            new Color(0.18f, 0.22f, 0.36f), new Color(0.94f, 0.44f, 0.68f),
            new Color(0.38f, 0.22f, 0.13f), new Color(0.20f, 0.24f, 0.30f),
            new Color(0.74f, 0.22f, 0.28f), new Color(0.16f, 0.17f, 0.22f),
            new Color(0.84f, 0.48f, 0.18f), new Color(0.45f, 0.28f, 0.16f),
            new Color(0.22f, 0.54f, 0.84f), new Color(0.55f, 0.32f, 0.20f)
        };

        static Preset P(string name, int head, int hair, string top, string bottom, string shoes, string hat = null, string glasses = null, string back = null, int skin = 0, string accessory = null)
        {
            return new Preset { Name = name, Head = head, Hair = hair, Top = top, Bottom = bottom, Shoes = shoes, Hat = hat, Glasses = glasses, Back = back, Accessory = accessory, Skin = Skins[skin % Skins.Length] };
        }

        public static readonly string[] ExpressionNames = { "default", "happy", "dizzy", "cry" };

        static readonly Preset[] Presets =
        {
            P("Overalls", 0, 0, "Top/Shirt_Striped_Overalls/Shirt_Striped_Overalls.fbx", "Bottom/Pants_Striped_Overalls/Pants_Striped_Overalls.fbx", "Shoes/Shoes_Hightop_Sneakers/Shoes_Hightop_Sneakers.fbx", "Hat/Hat_48_PartyViking/Hat_48_PartyViking.fbx", null, "Back/Bag_03/Bag_03.fbx", 0),
            P("WinterSweater", 1, 1, "Top/Shirt_07_UglyXmasSweater/Shirt_07_UglyXmasSweater.fbx", "Bottom/Pants_00/Pants_00.fbx", "Shoes/Shoes_Snow/Shoes_Snow.fbx", "Hat/Hat_Snowman/Hat_Snowman_Beanie.fbx", null, null, 3),
            P("Sailor", 2, 2, "Top/SailorUniform/SailorUniform_UP.fbx", "Bottom/SailorUniform/SailorUniform_Pants.fbx", "Shoes/SailorUniform/SailorUniform_Shoes.fbx", "Hat/SailorUniform/SailorUniform_Hat.fbx", null, null, 0),
            P("Unicorn", 3, 3, "Top/UnicornPrincess/Shirt_Unicorn_Princess.fbx", "Bottom/UnicornPrincess/Skirt_Unicorn_Princess.fbx", "Shoes/UnicornPrincess/Shoes_Unicorn_Princess.fbx", "Hat/UnicornPrincess/Hat_Unicorn_Princess.fbx", null, "Back/UnicornPrincess/Bag_Unicorn_Princess.fbx", 3),
            P("Bear", 0, 4, "Top/Bear_Costume/Shirt_Bear_Costume.fbx", "Bottom/Bear_Costume/Pants_Bear_Costume.fbx", "Shoes/Bear_Costume/Shoes_Bear_Costume.fbx", "Hat/Hat_Bear_Girl/Hat_Bear_Girl.fbx", null, "Back/Bag_Cat/Bag_Cat.fbx", 1),
            P("PenguinSnow", 1, 5, "Top/Shirt_Snowflake/Shirt_Snowflake.fbx", "Bottom/Pants_Snowflake/Pants_Snowflake.fbx", "Shoes/Shoes_Snow/Shoes_Snow.fbx", "Hat/Hat_Penguin/Hat_Penguin.fbx", "Glasses/Glasses_Ski/Glasses_Ski.fbx", "Back/Bag_Penguin/Bag_Penguin.fbx", 0),
            P("Rocker", 2, 1, "Top/Rocker_Girl/Shirt_Rocker_Girl_Costume.fbx", "Bottom/Rocker_Girl/Shorts_Rocker_Girl_Costume.fbx", "Shoes/Rocker_Girl/Shoes_Rocker_Girl_Costume.fbx", "Hat/Headphones_Apple/Headphones_Apple.fbx", "Glasses/Glasses_01/Glasses_01.fbx", null, 1),
            P("Ninja", 3, 0, "Top/Shirt_ninja/Shirt_ninja.fbx", "Bottom/Pants_ninja/Pants_ninja.fbx", "Shoes/Shoes_ninja/Shoes_ninja.fbx", "Hat/Hat_ninja/Hat_ninja.fbx", null, null, 2),
            P("Heroic", 0, 2, "Top/Heroic_Costume/Shirt_Heroic_Costume.fbx", "Bottom/Heroic_Costume/Pants_Heroic_Costume.fbx", "Shoes/Heroic_Costume/Shoes_Heroic_Costume.fbx", "Hat/Heroic_Costume/Hat_Heroic_Costume.fbx", null, "Back/Bag_TurtleShell/Bag_TurtleShell.fbx", 0),
            P("Chicken", 1, 3, "Top/Chicken_Suit/Shirt_ChickenSuit.fbx", "Bottom/Chicken_Suit/Pants_ChickenSuit.fbx", "Shoes/Chicken_Suit/Shoes_ChickenSuit.fbx", "Hat/Chicken_Suit/Hat_ChickenSuit.fbx", null, null, 3),
            P("Robot", 2, 4, "Top/Robot_Costume/Shirt_Robot_Costume.fbx", "Bottom/Robot_Costume/Pants_Robot_Costume.fbx", "Shoes/Robot_Costume/Shoes_Robot_Costume.fbx", "Hat/Robot_Costume/Hat_Robot_Costume.fbx", null, null, 2),
            P("CatScarf", 3, 5, "Top/Shirt_Striped_Overalls/Shirt_Striped_Overalls.fbx", "Bottom/Pants_00/Pants_00.fbx", "Shoes/Shoes_Hightop_Sneakers/Shoes_Hightop_Sneakers.fbx", "Hat/Hat_Cat/Hat_Cat.fbx", "Glasses/Glasses_16/Glasses_16.fbx", "Back/Bag_Cat/Bag_Cat.fbx", 1, "Accessory/Accessory_Striped/Accessory_Striped_Scarf.fbx"),
        };

        static readonly string[] ClipNames =
        {
            "IdleLoop", "WalkLoop", "RunLoop", "JumpLoop", "HighFall_loop", "SwimLoop",
            "ItemHold_loop", "ItemGrab_loop", "ItemThrow_loop", "Hurt_loop", "Dizzy_loop", "DefeatedLoop",
            "Cheer_loop", "Laugh_loop", "JubiSlide_loop", "GroundSitIdleLoop", "BenchSitIdleLoop", "Push_loop", "Peace"
        };

        public static int Count => Presets.Length;

        sealed class AccSpec
        {
            public string Key, RelPath, ExplicitMat;
            public int Seed;
            public AccSpec(string key, string relPath, int seed, string explicitMat = null)
            {
                Key = key; RelPath = relPath; Seed = seed; ExplicitMat = explicitMat;
            }
        }

        static readonly AccSpec[] AccessorySources =
        {
            new AccSpec("hat_viking", "Hat/Hat_48_PartyViking/Hat_48_PartyViking.fbx", 0),
            new AccSpec("hat_sun", "Hat/Hat_SunHat/Hat_SunHat.fbx", 1),
            new AccSpec("hat_bear", "Hat/Hat_Bear_Girl/Hat_Bear_Girl.fbx", 4),
            new AccSpec("hat_cat", "Hat/Hat_Cat/Hat_Cat.fbx", 11),
            new AccSpec("hat_penguin", "Hat/Hat_Penguin/Hat_Penguin.fbx", 5),
            new AccSpec("hat_headphones", "Hat/Headphones_Apple/Headphones_Apple.fbx", 6),
            new AccSpec("hat_tiara", "Hat/Hat_Tiara/Hat_Tiara.fbx", 3),
            new AccSpec("hat_peterpan", "Hat/Hat_49_PeterPan/Hat_49_PeterPan.fbx", 7),
            new AccSpec("hat_snowman", "Hat/Hat_Snowman/Hat_Snowman_Beanie.fbx", 1),
            new AccSpec("hat_sailor", "Hat/SailorUniform/SailorUniform_Hat.fbx", 2),
            new AccSpec("glasses_round", "Glasses/Glasses_16/Glasses_16.fbx", 0),
            new AccSpec("glasses_sport", "Glasses/Glasses_06/Glasses_06.fbx", 0),
            new AccSpec("glasses_ski", "Glasses/Glasses_Ski/Glasses_Ski.fbx", 5),
            new AccSpec("glasses_heart", "Glasses/Glasses_02/Glasses_02.fbx", 0),
            new AccSpec("glasses_butterfly", "Glasses/Glasses_05/Glasses_05.fbx", 0),
            new AccSpec("glasses_cat", "Glasses/Glasses_07/Glasses_07.fbx", 0),
            new AccSpec("back_bag", "Back/Bag_03/Bag_03.fbx", 1),
            new AccSpec("back_cat", "Back/Bag_Cat/Bag_Cat.fbx", 4),
            new AccSpec("back_penguin", "Back/Bag_Penguin/Bag_Penguin.fbx", 5),
            new AccSpec("back_shell", "Back/Bag_TurtleShell/Bag_TurtleShell.fbx", 8),
            new AccSpec("back_angel_white", "Back/Bag_AngelWing/Bag_AngelWing.fbx", 0, "mat_Bag_AngelWing_White_C.mat"),
            new AccSpec("back_angel_pink", "Back/Bag_AngelWing/Bag_AngelWing.fbx", 0, "mat_Bag_AngelWing_Purple_C.mat"),
            new AccSpec("back_butterfly", "Back/Bag_00/Bag_00.fbx", 0),
            new AccSpec("back_unicorn", "Back/UnicornPrincess/Bag_Unicorn_Princess.fbx", 3),
            new AccSpec("back_bunny", "Back/Bag_04/Bag_04.fbx", 0),
            new AccSpec("back_fox", "Back/Bag_01/Bag_01.fbx", 0),
            new AccSpec("scarf_striped", "Accessory/Accessory_Striped/Accessory_Striped_Scarf.fbx", 11),
            new AccSpec("hair_bob", "Hair/Hair_02/Hair_02.fbx", 0),
            new AccSpec("hair_pigtails", "Hair/Hair_03/Hair_03.fbx", 0),
            new AccSpec("hair_sidepony", "Hair/Hair_06/Hair_06.fbx", 0, "mat_Hair_06_C.mat"),
            new AccSpec("hair_highpony", "Hair/Hair_07/Hair_07.fbx", 0),
            new AccSpec("hair_bun", "Hair/Hair_08/Hair_08.fbx", 0),
            new AccSpec("hair_curtain", "Hair/Hair_10/Hair_10.fbx", 0),
            new AccSpec("hair_twinbuns", "Hair/Hair_21/Hair_21.fbx", 0),
            new AccSpec("hair_wavy", "Hair/Hair_22/Hair_22.fbx", 0),
            new AccSpec("hair_multibuns", "Hair/Hair_MultipleTopBuns/Hair_MultipleTopBuns.fbx", 0),
            new AccSpec("hair_braids", "Hair/Hair_LongBraids/Hair_LongBraids.fbx", 0),
            new AccSpec("hair_clipcurl", "Hair/Hair_SidePartFeminineStyle/Hair_SidePartFeminineStyle.fbx", 0)
        };

        /// <summary>生成已赋好贴图与变体材质的局内换装可挂载部件 Prefab。</summary>
        public static Dictionary<string, GameObject> BuildAccessories()
        {
            Directory.CreateDirectory(AccDir);
            var map = new Dictionary<string, GameObject>();
            Shader errorShader = Shader.Find("Hidden/InternalErrorShader");
            for (int i = 0; i < AccessorySources.Length; i++)
            {
                AccSpec spec = AccessorySources[i];
                string fbxPath = Gms + "Avatar/" + spec.RelPath;
                GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (src == null)
                {
                    Debug.LogWarning("[派对小岛] 缺少可换装部件 " + fbxPath);
                    continue;
                }
                GameObject instance = Object.Instantiate(src);
                instance.name = "acc_" + spec.Key;
                foreach (Collider c in instance.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

                string folder = Path.GetDirectoryName(fbxPath)?.Replace((char)92, '/') ?? "";
                Material explicitMat = !string.IsNullOrEmpty(spec.ExplicitMat)
                    ? AssetDatabase.LoadAssetAtPath<Material>(folder + "/" + spec.ExplicitMat)
                    : null;
                Material primary = explicitMat ?? FindHairPrimaryOrVariant(fbxPath, spec.Seed, spec.Key.StartsWith("hair_"));
                Material secondary = spec.Key.StartsWith("hair_") ? FindHairSecondaryMaterial(folder) : null;

                foreach (SkinnedMeshRenderer smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = true;
                    if (primary != null)
                    {
                        var mats = (Material[])smr.sharedMaterials.Clone();
                        for (int m = 0; m < mats.Length; m++)
                            mats[m] = (m > 0 && secondary != null) ? secondary : primary;
                        smr.sharedMaterials = mats;
                    }
                    foreach (Material m in smr.sharedMaterials)
                        if (m == null || (errorShader != null && m.shader == errorShader))
                            Debug.LogError("[派对小岛] 换装部件材质或着色器异常：" + spec.Key);
                }
                string outPath = AccDir + "acc_" + spec.Key + ".prefab";
                AssetDatabase.DeleteAsset(outPath);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, outPath);
                Object.DestroyImmediate(instance);
                if (saved != null) map[spec.Key] = saved;
            }
            AssetDatabase.SaveAssets();
            return map;
        }

        static Material FindHairPrimaryOrVariant(string assetPath, int seed, bool isHair)
        {
            if (!isHair) return FindVariantMaterial(assetPath, seed);
            string folder = Path.GetDirectoryName(assetPath)?.Replace((char)92, '/') ?? "";
            string[] guids = AssetDatabase.FindAssets("t:Material mat_", new[] { folder });
            if (guids == null || guids.Length == 0) return FindVariantMaterial(assetPath, seed);
            var candidates = new List<string>();
            foreach (string guid in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(p) && !p.EndsWith("_1.mat", System.StringComparison.OrdinalIgnoreCase))
                    candidates.Add(p);
            }
            if (candidates.Count == 0) return FindVariantMaterial(assetPath, seed);
            candidates.Sort(System.StringComparer.OrdinalIgnoreCase);
            return AssetDatabase.LoadAssetAtPath<Material>(candidates[0]);
        }

        static Material FindHairSecondaryMaterial(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            string[] guids = AssetDatabase.FindAssets("t:Material mat_", new[] { folder });
            if (guids == null) return null;
            foreach (string guid in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(p) && p.EndsWith("_1.mat", System.StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<Material>(p);
            }
            return null;
        }

        [MenuItem("LobbySync/派对小岛/重建模块化角色 Prefab")]
        public static void BuildMenu() => BuildAll();

        public static GameObject[] BuildAll()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(MaterialDir);
            AnimatorController controller = BuildController();
            var result = new List<GameObject>();
            for (int i = 0; i < Presets.Length; i++)
            {
                GameObject prefab = BuildPreset(Presets[i], i, controller);
                if (prefab != null) result.Add(prefab);
            }
            for (int i = 0; i < Presets.Length; i++)
                foreach (string expression in ExpressionNames)
                    BuildFaceMaterial(Presets[i], i, expression);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[派对小岛] 模块化角色生成完成：" + result.Count + "/" + Presets.Length);
            return result.ToArray();
        }

        static AnimationClip BuildCarryOverheadClip()
        {
            AssetDatabase.DeleteAsset(CarryClipPath);
            var clip = new AnimationClip { name = "PartyCarryOverhead", frameRate = 30f };
            void SetMuscle(string attr, float value)
            {
                clip.SetCurve("", typeof(Animator), attr, AnimationCurve.Constant(0f, 1f, value));
            }
            SetMuscle("Left Shoulder Down-Up", 0.85f);
            SetMuscle("Right Shoulder Down-Up", 0.85f);
            SetMuscle("Left Shoulder Front-Back", 0.25f);
            SetMuscle("Right Shoulder Front-Back", 0.25f);
            SetMuscle("Left Arm Down-Up", 1.0f);
            SetMuscle("Right Arm Down-Up", 1.0f);
            SetMuscle("Left Arm Front-Back", 0.30f);
            SetMuscle("Right Arm Front-Back", 0.30f);
            SetMuscle("Left Arm Twist In-Out", 0.40f);
            SetMuscle("Right Arm Twist In-Out", 0.40f);
            SetMuscle("Left Forearm Stretch", 0.45f);
            SetMuscle("Right Forearm Stretch", 0.45f);
            SetMuscle("Left Forearm Twist In-Out", 0.15f);
            SetMuscle("Right Forearm Twist In-Out", 0.15f);
            SetMuscle("Left Hand Down-Up", 0.55f);
            SetMuscle("Right Hand Down-Up", 0.55f);
            SetMuscle("Left Hand In-Out", -0.25f);
            SetMuscle("Right Hand In-Out", -0.25f);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, CarryClipPath);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(CarryClipPath);
        }

        /// <summary>基于奔跑循环生成自然柔和的 Q 版行走循环（消除原 WalkLoop 端手僵硬与左腿顿挫）。</summary>
        static AnimationClip BuildSmoothWalkClip(AnimationClip runClip)
        {
            if (runClip == null) return null;
            AssetDatabase.DeleteAsset(SmoothWalkClipPath);
            var clip = new AnimationClip { name = "PartyWalkSmooth", frameRate = runClip.frameRate > 0f ? runClip.frameRate : 30f };
            const float timeScale = 1.22f;

            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(runClip))
            {
                AnimationCurve src = AnimationUtility.GetEditorCurve(runClip, binding);
                if (src == null || src.keys == null || src.keys.Length == 0) continue;

                string prop = binding.propertyName ?? "";
                Keyframe[] srcKeys = src.keys;
                float sum = 0f;
                for (int i = 0; i < srcKeys.Length; i++) sum += srcKeys[i].value;
                float mean = sum / srcKeys.Length;

                var dstKeys = new Keyframe[srcKeys.Length];
                for (int i = 0; i < srcKeys.Length; i++)
                {
                    Keyframe k = srcKeys[i];
                    k.time *= timeScale;
                    float v = k.value;
                    float dv = v - mean;
                    float vScale = 1f;

                    if (prop == "Left Arm Down-Up" || prop == "Right Arm Down-Up")
                    {
                        v = Mathf.Clamp(-0.52f + dv * 0.45f, -0.85f, -0.20f);
                        vScale = 0.45f;
                    }
                    else if (prop == "Left Arm Front-Back" || prop == "Right Arm Front-Back")
                    {
                        v *= 0.58f;
                        vScale = 0.58f;
                    }
                    else if (prop == "Left Forearm Stretch" || prop == "Right Forearm Stretch")
                    {
                        v = Mathf.Clamp(0.38f + dv * 0.45f, -0.20f, 0.95f);
                        vScale = 0.45f;
                    }
                    else if (prop == "Spine Front-Back" || prop == "Chest Front-Back")
                    {
                        v *= 0.45f;
                        vScale = 0.45f;
                    }
                    else if (prop == "Left Upper Leg Front-Back" || prop == "Right Upper Leg Front-Back" ||
                             prop == "Left Lower Leg Stretch" || prop == "Right Lower Leg Stretch" ||
                             prop == "Left Foot Up-Down" || prop == "Right Foot Up-Down" ||
                             prop == "Left Toes Up-Down" || prop == "Right Toes Up-Down" ||
                             prop == "RootT.y")
                    {
                        v = mean + dv * 0.64f;
                        vScale = 0.64f;
                    }

                    k.value = v;
                    k.inTangent = k.inTangent * vScale / timeScale;
                    k.outTangent = k.outTangent * vScale / timeScale;
                    dstKeys[i] = k;
                }

                var dst = new AnimationCurve(dstKeys)
                {
                    preWrapMode = src.preWrapMode,
                    postWrapMode = src.postWrapMode
                };
                AnimationUtility.SetEditorCurve(clip, binding, dst);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, SmoothWalkClipPath);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(SmoothWalkClipPath);
        }

        static AvatarMask BuildUpperBodyMask()
        {
            AssetDatabase.DeleteAsset(UpperMaskPath);
            var mask = new AvatarMask();
            int partCount = (int)AvatarMaskBodyPart.LastBodyPart;
            for (int i = 0; i < partCount; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);
            AssetDatabase.CreateAsset(mask, UpperMaskPath);
            return AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperMaskPath);
        }

        static AnimatorController BuildController()
        {
            AnimationClip carryClip = BuildCarryOverheadClip();
            AnimationClip rawRunClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Gms + "Avatar/Clips/RunLoop.anim");
            AnimationClip smoothWalkClip = BuildSmoothWalkClip(rawRunClip);
            AvatarMask upperMask = BuildUpperBodyMask();
            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("MoveBlend", AnimatorControllerParameterType.Float);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            var states = new Dictionary<string, AnimatorState>();
            foreach (string clipName in ClipNames)
            {
                AnimationClip clip = (clipName == "WalkLoop" && smoothWalkClip != null)
                    ? smoothWalkClip
                    : AssetDatabase.LoadAssetAtPath<AnimationClip>(Gms + "Avatar/Clips/" + clipName + ".anim");
                if (clip == null)
                {
                    Debug.LogWarning("[派对小岛] 缺少动画 " + clipName);
                    continue;
                }
                AnimatorState state = sm.AddState(clipName);
                state.motion = clip;
                if (clipName == "IdleLoop" || clipName == "WalkLoop" || clipName == "RunLoop")
                    state.iKOnFeet = true;
                states[clipName] = state;
            }

            if (states.TryGetValue("IdleLoop", out AnimatorState idle) &&
                states.TryGetValue("WalkLoop", out AnimatorState walk) &&
                states.TryGetValue("RunLoop", out AnimatorState run))
            {
                var tree = new BlendTree
                {
                    name = "LocomotionBlend",
                    blendType = BlendTreeType.Simple1D,
                    blendParameter = "MoveBlend",
                    useAutomaticThresholds = false
                };
                AssetDatabase.AddObjectToAsset(tree, controller);
                tree.AddChild(idle.motion, 0.00f);
                tree.AddChild(walk.motion, 0.52f);
                tree.AddChild(run.motion, 1.00f);
                ChildMotion[] children = tree.children;
                if (children.Length >= 3)
                {
                    children[0].timeScale = 1.00f;
                    children[1].timeScale = 1.05f;
                    children[2].timeScale = 1.08f;
                    tree.children = children;
                }
                AnimatorState locoState = sm.AddState("Locomotion");
                locoState.motion = tree;
                locoState.iKOnFeet = true;
                sm.defaultState = locoState;
            }
            else if (states.TryGetValue("IdleLoop", out AnimatorState fallbackIdle))
            {
                sm.defaultState = fallbackIdle;
            }

            controller.AddLayer("UpperHold");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[1].avatarMask = upperMask;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            layers[1].defaultWeight = 0f;
            AnimatorStateMachine upperSm = layers[1].stateMachine;
            AnimatorState empty = upperSm.AddState("Empty");
            empty.writeDefaultValues = false;
            upperSm.defaultState = empty;
            AnimatorState carryState = upperSm.AddState("CarryOverhead");
            carryState.motion = carryClip;
            carryState.writeDefaultValues = false;
            if (states.TryGetValue("ItemHold_loop", out AnimatorState holdState))
            {
                AnimatorState upperHold = upperSm.AddState("ItemHold_loop");
                upperHold.motion = holdState.motion;
                upperHold.writeDefaultValues = false;
            }
            controller.layers = layers;

            AssetDatabase.SaveAssets();
            return controller;
        }

        static GameObject BuildPreset(Preset preset, int index, RuntimeAnimatorController controller)
        {
            string rigPath = Gms + "Avatar/Core/AvatarV4Fbx.fbx";
            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rigPath);
            if (rigPrefab == null)
            {
                Debug.LogError("[派对小岛] 缺少 AvatarV4Fbx");
                return null;
            }

            var root = new GameObject("PartyAvatar_" + index.ToString("00") + "_" + preset.Name);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localRotation = Quaternion.identity; // AvatarV4Skeleton 骨骼与 Humanoid 剪辑天然面向 +Z。

            GameObject rig = Object.Instantiate(rigPrefab, visual, false);
            rig.name = "AvatarV4Skeleton";
            rig.transform.localPosition = Vector3.zero;
            rig.transform.localRotation = Quaternion.identity;
            rig.transform.localScale = Vector3.one;
            StripVisualMeshes(rig.transform);
            foreach (Collider c in rig.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Animator animator = rig.GetComponent<Animator>();
            if (animator == null) animator = rig.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.stabilizeFeet = true;

            Transform skeleton = rig.transform;
            var skinned = new List<SkinnedMeshRenderer>();
            AddPiece(Gms + "Avatar/Body/Body/Body.fbx", skeleton, visual, skinned, "body", index);
            AddPiece(Gms + "Avatar/Head/Head_0" + preset.Head + "/Head_0" + preset.Head + ".fbx", skeleton, visual, skinned, "head", index);
            AddPiece(Gms + "Avatar/Hair/Hair_0" + preset.Hair + "/Hair_0" + preset.Hair + ".fbx", skeleton, visual, skinned, "hair", index);
            AddPiece(Gms + "Avatar/" + preset.Top, skeleton, visual, skinned, "top", index);
            if (!string.IsNullOrEmpty(preset.Bottom)) AddPiece(Gms + "Avatar/" + preset.Bottom, skeleton, visual, skinned, "bottom", index);
            if (!string.IsNullOrEmpty(preset.Shoes)) AddPiece(Gms + "Avatar/" + preset.Shoes, skeleton, visual, skinned, "shoes", index);
            if (!string.IsNullOrEmpty(preset.Hat)) AddPiece(Gms + "Avatar/" + preset.Hat, skeleton, visual, skinned, "hat", index);
            if (!string.IsNullOrEmpty(preset.Glasses)) AddPiece(Gms + "Avatar/" + preset.Glasses, skeleton, visual, skinned, "glasses", index);
            if (!string.IsNullOrEmpty(preset.Back)) AddPiece(Gms + "Avatar/" + preset.Back, skeleton, visual, skinned, "back", index);
            if (!string.IsNullOrEmpty(preset.Accessory)) AddPiece(Gms + "Avatar/" + preset.Accessory, skeleton, visual, skinned, "accessory", index);

            Material bodyMat = BuildTintMaterial(index, preset.Skin);
            Material faceMat = BuildFaceMaterial(preset, index, "default");
            Material hairMat = null;
            foreach (SkinnedMeshRenderer smr in skinned)
            {
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                string n = smr.gameObject.name;
                if (n.StartsWith("head_"))
                {
                    smr.sharedMaterial = faceMat;
                    smr.gameObject.name = "FaceHead";
                }
                else if (n.StartsWith("body_"))
                {
                    smr.sharedMaterial = bodyMat;
                }
                else if (n.StartsWith("hair_"))
                {
                    if (hairMat == null) hairMat = BuildHairMaterial(smr.sharedMaterial, index, HairColors[index % HairColors.Length]);
                    if (hairMat != null) smr.sharedMaterial = hairMat;
                }
            }

            NormalizeVisual(root.transform, visual, 1.26f);
            string path = OutDir + root.name + ".prefab";
            AssetDatabase.DeleteAsset(path);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (saved == null) Debug.LogError("[派对小岛] 角色 prefab 保存失败：" + path);
            return saved;
        }

        static void StripVisualMeshes(Transform root)
        {
            var victims = new List<GameObject>();
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) victims.Add(smr.gameObject);
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true)) victims.Add(renderer.gameObject);
            foreach (GameObject victim in victims)
                if (victim != null && victim.transform != root) Object.DestroyImmediate(victim);
        }

        static void AddPiece(string assetPath, Transform skeleton, Transform parent, List<SkinnedMeshRenderer> output, string pieceName, int variantSeed)
        {
            GameObject piecePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (piecePrefab == null)
            {
                Debug.LogWarning("[派对小岛] 缺少服装部件 " + assetPath);
                return;
            }
            GameObject instance = Object.Instantiate(piecePrefab, parent, false);
            instance.name = pieceName + "-source";
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer source in renderers)
            {
                var holder = new GameObject(pieceName + "_" + source.name);
                holder.transform.SetParent(parent, false);
                var target = holder.AddComponent<SkinnedMeshRenderer>();
                target.sharedMesh = source.sharedMesh;
                target.sharedMaterials = source.sharedMaterials;
                Material variant = FindVariantMaterial(assetPath, variantSeed);
                if (variant != null)
                {
                    var materials = (Material[])target.sharedMaterials.Clone();
                    for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++) materials[materialIndex] = variant;
                    target.sharedMaterials = materials;
                }
                Transform[] bones = source.bones;
                var rebound = new Transform[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    Transform found = bones[i] == null ? null : ResolveBone(skeleton, bones[i].name);
                    if (found == null && bones[i] != null)
                        Debug.LogWarning("[派对小岛] 骨骼绑定缺失：" + pieceName + " -> " + bones[i].name);
                    rebound[i] = found != null ? found : skeleton;
                }
                target.bones = rebound;
                target.rootBone = source.rootBone != null ? ResolveBone(skeleton, source.rootBone.name) ?? skeleton : skeleton;
                target.localBounds = source.localBounds;
                target.updateWhenOffscreen = true;
                output.Add(target);
            }
            Object.DestroyImmediate(instance);
        }

        static Material FindVariantMaterial(string assetPath, int variantSeed)
        {
            string folder = Path.GetDirectoryName(assetPath);
            if (string.IsNullOrEmpty(folder)) return null;
            folder = folder.Replace((char)92, '/');
            string[] guids = AssetDatabase.FindAssets("t:Material mat_", new[] { folder });
            if (guids == null || guids.Length == 0) return null;
            var paths = new List<string>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path) && path.IndexOf("/mat_", System.StringComparison.OrdinalIgnoreCase) >= 0) paths.Add(path);
            }
            if (paths.Count == 0) return null;
            paths.Sort(System.StringComparer.OrdinalIgnoreCase);
            string[] preferred = { "blue_yellow", "lightblue", "red", "blue", "pink", "green", "gold", "orange", "purple", "white_red" };
            foreach (string key in preferred)
                for (int i = 0; i < paths.Count; i++)
                    if (paths[i].ToLowerInvariant().Contains(key)) return AssetDatabase.LoadAssetAtPath<Material>(paths[i]);
            return AssetDatabase.LoadAssetAtPath<Material>(paths[Mathf.Abs(variantSeed) % paths.Count]);
        }

        static Transform ResolveBone(Transform skeleton, string boneName)
        {
            Transform exact = FindDeep(skeleton, boneName);
            if (exact != null) return exact;
            string stripped = System.Text.RegularExpressions.Regex.Replace(boneName, @"(_[MLR])\d+$", "$1");
            if (stripped != boneName) return FindDeep(skeleton, stripped);
            return null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static Material BuildHairMaterial(Material source, int index, Color hairColor)
        {
            if (source == null) return null;
            string path = MaterialDir + "avatar_hair_" + index + ".mat";
            var mat = new Material(source);
            mat.color = hairColor;
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Material BuildTintMaterial(int index, Color skin)
        {
            string path = MaterialDir + "avatar_skin_" + index + ".mat";
            Material source = AssetDatabase.LoadAssetAtPath<Material>(Gms + "Deps/AAResourcesExtends/Mats/Body/M_Body1.mat");
            Material mat = source != null ? new Material(source) : new Material(Shader.Find("Standard"));
            mat.color = skin;
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Material BuildFaceMaterial(Preset preset, int index, string expression)
        {
            string path = MaterialDir + "avatar_face_" + index + "_" + expression + ".mat";
            Material headSource = AssetDatabase.LoadAssetAtPath<Material>(Gms + "Deps/AAResourcesExtends/Mats/Head_0" + preset.Head + "/M_Head.mat");
            Texture headTex = headSource != null ? headSource.mainTexture : null;
            string faceName = expression == "default" ? "Default" : expression == "happy" ? "Happy" : expression == "dizzy" ? "Dizzy" : "Cry";
            Texture faceTex = AssetDatabase.LoadAssetAtPath<Texture>(Gms + "Avatar/Face/Face_" + faceName + "_color.png");
            Shader faceShader = Shader.Find("PartyIsland/AvatarFace");
            var mat = new Material(faceShader != null ? faceShader : Shader.Find("Standard"));
            mat.SetTexture("_MainTex", headTex);
            mat.SetTexture("_FaceTex", faceTex);
            mat.SetColor("_Color", preset.Skin);
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void NormalizeVisual(Transform root, Transform visual, float targetHeight)
        {
            if (!TryCoreBounds(root, out Bounds bounds) || bounds.size.y < 0.01f) return;
            float scale = targetHeight / bounds.size.y;
            visual.localScale = new Vector3(scale * 1.06f, scale, scale * 1.06f);
            if (!TryCoreBounds(root, out bounds)) return;
            Vector3 correction = root.position - bounds.center;
            correction.y = root.position.y - bounds.min.y;
            visual.position += correction;
        }

        static bool TryCoreBounds(Transform root, out Bounds bounds)
        {
            bounds = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = renderer.gameObject.name;
                if (!n.StartsWith("body_") && n != "FaceHead" && !n.StartsWith("shoes_")) continue;
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!any) return TryBounds(root, out bounds);
            return true;
        }

        static bool TryBounds(Transform root, out Bounds bounds)
        {
            bounds = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return any;
        }
    }
}
