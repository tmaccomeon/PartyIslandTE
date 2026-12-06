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
        const string MaterialDir = "Assets/AssetRaw/Materials/Avatar/";
        const string ControllerPath = OutDir + "PartyHumanoid.controller";

        sealed class Preset
        {
            public string Name;
            public int Head, Hair;
            public string Top, Bottom, Shoes, Hat, Glasses, Back;
            public Color Skin;
        }

        static readonly Color[] Skins =
        {
            new Color(1f, 0.80f, 0.64f), new Color(0.96f, 0.70f, 0.52f),
            new Color(0.72f, 0.48f, 0.34f), new Color(1f, 0.88f, 0.74f)
        };

        static Preset P(string name, int head, int hair, string top, string bottom, string shoes, string hat = null, string glasses = null, string back = null, int skin = 0)
        {
            return new Preset { Name = name, Head = head, Hair = hair, Top = top, Bottom = bottom, Shoes = shoes, Hat = hat, Glasses = glasses, Back = back, Skin = Skins[skin % Skins.Length] };
        }

        public static readonly string[] ExpressionNames = { "default", "happy", "dizzy", "cry" };

        static readonly Preset[] Presets =
        {
            P("Overalls", 0, 0, "Top/Shirt_Striped_Overalls/Shirt_Striped_Overalls.fbx", "Bottom/Pants_Striped_Overalls/Pants_Striped_Overalls.fbx", "Shoes/Shoes_Hightop_Sneakers/Shoes_Hightop_Sneakers.fbx", "Hat/Hat_48_PartyViking/Hat_48_PartyViking.fbx", null, "Back/Bag_00/Bag_00.fbx", 0),
            P("WinterSweater", 1, 1, "Top/Shirt_07_UglyXmasSweater/Shirt_07_UglyXmasSweater.fbx", "Bottom/Pants_00/Pants_00.fbx", "Shoes/Shoes_Snow/Shoes_Snow.fbx", "Hat/Hat_Snowman/Hat_Snowman_Beanie.fbx", null, null, 3),
            P("Sailor", 2, 2, "Top/SailorUniform/SailorUniform_UP.fbx", "Bottom/SailorUniform/SailorUniform_Pants.fbx", "Shoes/SailorUniform/SailorUniform_Shoes.fbx", "Hat/SailorUniform/SailorUniform_Hat.fbx", null, null, 0),
            P("Unicorn", 3, 3, "Top/UnicornPrincess/Shirt_Unicorn_Princess.fbx", "Bottom/UnicornPrincess/Skirt_Unicorn_Princess.fbx", "Shoes/UnicornPrincess/Shoes_Unicorn_Princess.fbx", "Hat/UnicornPrincess/Hat_Unicorn_Princess.fbx", null, null, 3),
            P("Bear", 0, 4, "Top/Bear_Costume/Shirt_Bear_Costume.fbx", "Bottom/Bear_Costume/Pants_Bear_Costume.fbx", "Shoes/Bear_Costume/Shoes_Bear_Costume.fbx", "Hat/Hat_Bear_Girl/Hat_Bear_Girl.fbx", null, "Back/Bag_Cat/Bag_Cat.fbx", 1),
            P("PenguinSnow", 1, 5, "Top/Shirt_Snowflake/Shirt_Snowflake.fbx", "Bottom/Pants_Snowflake/Pants_Snowflake.fbx", "Shoes/Shoes_Snow/Shoes_Snow.fbx", "Hat/Hat_Penguin/Hat_Penguin.fbx", "Glasses/Glasses_Ski/Glasses_Ski.fbx", "Back/Bag_Penguin/Bag_Penguin.fbx", 0),
            P("Rocker", 2, 1, "Top/Rocker_Girl/Shirt_Rocker_Girl_Costume.fbx", "Bottom/Rocker_Girl/Shorts_Rocker_Girl_Costume.fbx", "Shoes/Rocker_Girl/Shoes_Rocker_Girl_Costume.fbx", "Hat/Headphones_Apple/Headphones_Apple.fbx", "Glasses/Glasses_01/Glasses_01.fbx", null, 1),
            P("Ninja", 3, 0, "Top/Shirt_ninja/Shirt_ninja.fbx", "Bottom/Pants_ninja/Pants_ninja.fbx", "Shoes/Shoes_ninja/Shoes_ninja.fbx", "Hat/Hat_ninja/Hat_ninja.fbx", null, null, 2),
            P("Heroic", 0, 2, "Top/Heroic_Costume/Shirt_Heroic_Costume.fbx", "Bottom/Heroic_Costume/Pants_Heroic_Costume.fbx", "Shoes/Heroic_Costume/Shoes_Heroic_Costume.fbx", "Hat/Heroic_Costume/Hat_Heroic_Costume.fbx", null, "Back/Bag_TurtleShell/Bag_TurtleShell.fbx", 0),
            P("Chicken", 1, 3, "Top/Chicken_Suit/Shirt_ChickenSuit.fbx", "Bottom/Chicken_Suit/Pants_ChickenSuit.fbx", "Shoes/Chicken_Suit/Shoes_ChickenSuit.fbx", "Hat/Chicken_Suit/Hat_ChickenSuit.fbx", null, null, 3),
            P("Robot", 2, 4, "Top/Robot_Costume/Shirt_Robot_Costume.fbx", "Bottom/Robot_Costume/Pants_Robot_Costume.fbx", "Shoes/Robot_Costume/Shoes_Robot_Costume.fbx", "Hat/Robot_Costume/Hat_Robot_Costume.fbx", null, null, 2),
            P("CatScarf", 3, 5, "Top/Shirt_Striped_Overalls/Shirt_Striped_Overalls.fbx", "Bottom/Pants_00/Pants_00.fbx", "Shoes/Shoes_Hightop_Sneakers/Shoes_Hightop_Sneakers.fbx", "Hat/Hat_Cat/Hat_Cat.fbx", "Glasses/Glasses_00/Glasses_00.fbx", "Back/Bag_Cat/Bag_Cat.fbx", 1),
        };

        static readonly string[] ClipNames =
        {
            "IdleLoop", "WalkLoop", "RunLoop", "Sprint_loop", "Jump", "JumpLoop", "HighFall_loop", "Dash", "SwimLoop",
            "ItemHold_loop", "ItemGrab_loop", "ItemThrow_loop", "Hurt_loop", "Dizzy_loop", "Defeated", "DefeatedLoop",
            "Cheer_loop", "Laugh_loop", "JubiSlide_loop", "GroundSitIdleLoop", "BenchSitIdleLoop", "Push_loop", "Pull_loop", "Peace", "MartialArtsBow"
        };

        public static int Count => Presets.Length;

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

        static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            var states = new Dictionary<string, AnimatorState>();
            foreach (string clipName in ClipNames)
            {
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Gms + "Avatar/Clips/" + clipName + ".anim");
                if (clip == null)
                {
                    Debug.LogWarning("[派对小岛] 缺少动画 " + clipName);
                    continue;
                }
                AnimatorState state = sm.AddState(clipName);
                state.motion = clip;
                states[clipName] = state;
            }
            if (states.TryGetValue("IdleLoop", out AnimatorState idle)) sm.defaultState = idle;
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
            visual.localRotation = Quaternion.Euler(0f, 90f, 0f); // Avatar 源前方约 -X；游戏逻辑前方是 +Z。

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

            Material bodyMat = BuildTintMaterial(index, preset.Skin);
            Material faceMat = BuildFaceMaterial(preset, index, "default");
            foreach (SkinnedMeshRenderer smr in skinned)
            {
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                string n = smr.name.ToLowerInvariant();
                if (n.Contains("head"))
                {
                    smr.sharedMaterial = faceMat;
                    smr.gameObject.name = "FaceHead";
                }
                else if (n.Contains("body"))
                {
                    smr.sharedMaterial = bodyMat;
                }
            }

            NormalizeVisual(root.transform, visual, 1.06f);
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
                    rebound[i] = bones[i] == null ? null : FindDeep(skeleton, bones[i].name);
                    if (rebound[i] == null) rebound[i] = skeleton;
                }
                target.bones = rebound;
                target.rootBone = source.rootBone != null ? FindDeep(skeleton, source.rootBone.name) ?? skeleton : skeleton;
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
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Material headSource = AssetDatabase.LoadAssetAtPath<Material>(Gms + "Deps/AAResourcesExtends/Mats/Head_0" + preset.Head + "/M_Head.mat");
            Texture headTex = headSource != null ? headSource.mainTexture : null;
            string faceName = expression == "default" ? "Default" : expression == "happy" ? "Happy" : expression == "dizzy" ? "Dizzy" : "Cry";
            Texture faceTex = AssetDatabase.LoadAssetAtPath<Texture>(Gms + "Avatar/Face/Face_" + faceName + "_color.png");
            Shader faceShader = Shader.Find("PartyIsland/AvatarFace");
            var mat = new Material(faceShader != null ? faceShader : Shader.Find("Standard"));
            mat.SetTexture("_MainTex", headTex);
            mat.SetTexture("_FaceTex", faceTex);
            mat.SetColor("_Color", preset.Skin);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void NormalizeVisual(Transform root, Transform visual, float targetHeight)
        {
            if (!TryBounds(root, out Bounds bounds) || bounds.size.y < 0.01f) return;
            float scale = targetHeight / bounds.size.y;
            visual.localScale = Vector3.one * scale;
            if (!TryBounds(root, out bounds)) return;
            Vector3 correction = root.position - bounds.center;
            correction.y = root.position.y - bounds.min.y;
            visual.position += correction;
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
