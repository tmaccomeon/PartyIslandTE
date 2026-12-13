using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland.EditorTools
{
    /// <summary>
    /// 生成 6 种萌宠预制体（带 Idle/Run/Happy 动画控制器、贴图材质与项圈装饰）及萌宠小屋预制体。
    /// 从 ThirdParty/GmsAssets/Pets 与 Props 构建到 AssetRaw/Actor/PartyPets/。
    /// </summary>
    public static class PartyPetBuilder
    {
        const string Gms = "Assets/ThirdParty/GmsAssets/";
        const string OutDir = "Assets/AssetRaw/Actor/PartyPets/";
        const string MatDir = "Assets/AssetRaw/Materials/Pets/";
        const string MobileDiffusePath = Gms + "Deps/AAResources/BuiltIn/Shader/Mobile-Diffuse.shader";

        sealed class PetSpec
        {
            public string Key;
            public string ModelPath;
            public string TexPath;
            public string IdleClipPath;
            public string RunClipPath;
            public string HappyClipPath;
            public float TargetHeight;
            public float YawOffset;
            public Vector3 CollarPos;
            public Vector3 CollarScale;
        }

        static readonly PetSpec[] Specs =
        {
            new PetSpec
            {
                Key = "pet_basepet",
                ModelPath = Gms + "Pets/BasePet/Base_Creature_00.fbx",
                TexPath = Gms + "Pets/BasePet/Base_Creature_01_C.png",
                IdleClipPath = Gms + "Pets/BasePet/Idle_loop.fbx",
                RunClipPath = Gms + "Pets/BasePet/Run_loop.fbx",
                HappyClipPath = Gms + "Pets/BasePet/Jump.fbx",
                TargetHeight = 0.58f,
                CollarPos = new Vector3(0f, 0.165f, 0.225f),
                CollarScale = new Vector3(0.105f, 0.085f, 0.075f)
            },
            new PetSpec
            {
                Key = "pet_pig",
                ModelPath = Gms + "Pets/HealthyPig/HealthyPig_00.fbx",
                TexPath = Gms + "Pets/HealthyPig/HealthyPig.png",
                IdleClipPath = Gms + "Pets/HealthyPig/Idle_loop.anim",
                RunClipPath = Gms + "Pets/HealthyPig/Run_loop.anim",
                HappyClipPath = Gms + "Pets/HealthyPig/Eat_loop.anim",
                TargetHeight = 0.52f,
                CollarPos = new Vector3(0f, 0.135f, 0.345f),
                CollarScale = new Vector3(0.125f, 0.095f, 0.09f)
            },
            new PetSpec
            {
                Key = "pet_rabbit",
                ModelPath = Gms + "Pets/Rabbit/Rabbit_00.fbx",
                TexPath = Gms + "Pets/Rabbit/Rabbit.png",
                IdleClipPath = Gms + "Pets/Rabbit/Idle_loop.anim",
                RunClipPath = Gms + "Pets/Rabbit/Move_loop.anim",
                HappyClipPath = Gms + "Pets/Rabbit/Idle_loop.anim",
                TargetHeight = 0.60f,
                CollarPos = new Vector3(0f, 0.185f, 0.102f),
                CollarScale = new Vector3(0.092f, 0.078f, 0.075f)
            },
            new PetSpec
            {
                Key = "pet_bird",
                ModelPath = Gms + "Pets/Bird/Bird_00.fbx",
                TexPath = Gms + "Pets/Bird/Bird.png",
                IdleClipPath = Gms + "Pets/Bird/Idle_loop.anim",
                RunClipPath = Gms + "Pets/Bird/Fly_loop.anim",
                HappyClipPath = Gms + "Pets/Bird/Hop_loop.anim",
                TargetHeight = 0.48f,
                CollarPos = new Vector3(0f, 0.155f, 0.152f),
                CollarScale = new Vector3(0.095f, 0.075f, 0.075f)
            },
            new PetSpec
            {
                Key = "pet_dog",
                ModelPath = Gms + "Pets/MiniDog/MiniPetDog.fbx",
                TexPath = Gms + "Pets/MiniDog/Image_0.jpg",
                IdleClipPath = Gms + "Pets/MiniDog/Dog_Idle.fbx",
                RunClipPath = Gms + "Pets/MiniDog/Dog_Run.fbx",
                HappyClipPath = Gms + "Pets/MiniDog/Dog_Idle.fbx",
                TargetHeight = 0.58f,
                CollarPos = new Vector3(0f, 0.17f, 0.24f),
                CollarScale = new Vector3(0.105f, 0.085f, 0.075f)
            },
            new PetSpec
            {
                Key = "pet_lion",
                ModelPath = Gms + "Pets/MiniLion/MiniLion.fbx",
                TexPath = Gms + "Pets/MiniLion/cartoonizedlionskin.png",
                IdleClipPath = Gms + "Pets/MiniLion/lionidle.fbx",
                RunClipPath = Gms + "Pets/MiniLion/lionRun.fbx",
                HappyClipPath = Gms + "Pets/MiniLion/idlelion.fbx",
                TargetHeight = 0.58f,
                CollarPos = new Vector3(0f, 0.165f, 0.23f),
                CollarScale = new Vector3(0.105f, 0.085f, 0.075f)
            },
            new PetSpec
            {
                Key = "pet_cat",
                ModelPath = Gms + "Pets/Cat/CatModel.FBX",
                TexPath = Gms + "Pets/Cat/cat_diffuse.png",
                IdleClipPath = Gms + "Pets/Cat/CatIdle.anim",
                RunClipPath = Gms + "Pets/Cat/CatRunning.anim",
                HappyClipPath = Gms + "Pets/Cat/CatJumping.anim",
                TargetHeight = 0.56f,
                CollarPos = new Vector3(0f, 0.18f, 0.21f),
                CollarScale = new Vector3(0.095f, 0.078f, 0.072f)
            },
            new PetSpec
            {
                Key = "pet_lizard",
                ModelPath = Gms + "Pets/Lizard/beaderdDragPet.fbx",
                TexPath = Gms + "Pets/Lizard/greenandorangeliz.png",
                IdleClipPath = Gms + "Pets/Lizard/LizIdle.fbx",
                RunClipPath = Gms + "Pets/Lizard/LizRun.fbx",
                HappyClipPath = Gms + "Pets/Lizard/LizIdle.fbx",
                TargetHeight = 0.44f,
                CollarPos = new Vector3(0f, 0.13f, 0.26f),
                CollarScale = new Vector3(0.092f, 0.072f, 0.072f)
            }
        };

        static readonly string[] BasePetSkinFiles =
        {
            "BasePet_Base_Red.png", "BasePet_Base_Yellow.png", "BasePet_Base_Green.png", "BasePet_Base_Blue.png",
            "BasePet_Base_Pruple.png", "BasePet_Base_Orange.png", "BasePet_Base_Brown.png", "BasePet_Base_White.png"
        };

        public static Dictionary<string, Material> BuildBasePetSkinMaterials()
        {
            Directory.CreateDirectory(MatDir);
            var map = new Dictionary<string, Material>();
            for (int i = 0; i < BasePetSkinFiles.Length; i++)
            {
                string texPath = Gms + "Pets/BasePet/Skins/" + BasePetSkinFiles[i];
                Material m = BuildTexturedMaterial("mat_pet_basepet_skin_" + i, texPath);
                if (m != null) map["pet_basepet_skin_" + i] = m;
            }
            AssetDatabase.SaveAssets();
            return map;
        }

        public static Dictionary<string, GameObject> BuildAll()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(MatDir);
            Material collarBaseMat = BuildCollarMaterial();
            var result = new Dictionary<string, GameObject>();
            for (int i = 0; i < Specs.Length; i++)
            {
                GameObject prefab = BuildPet(Specs[i], collarBaseMat);
                if (prefab != null) result[Specs[i].Key] = prefab;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[派对小岛] 萌宠 Prefab 生成完成：" + result.Count + "/" + Specs.Length);
            return result;
        }

        public static GameObject BuildPetHouse()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(MatDir);
            string fbxPath = Gms + "Props/Props_PetHouse.fbx";
            string texPath = Gms + "Props/Props_PetHouse.jpg";
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null)
            {
                Debug.LogError("[派对小岛] 缺少萌宠小屋模型 " + fbxPath);
                return null;
            }
            Material mat = BuildTexturedMaterial("mat_prop_pethouse", texPath);
            var root = new GameObject("PartyPetHouse");
            GameObject inst = UnityEngine.Object.Instantiate(src, root.transform, false);
            inst.name = "PetHouseModel";
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);
            AssignMaterial(inst.transform, mat);
            NormalizeTransform(root.transform, inst.transform, 1f, 0f, false);

            string outPath = OutDir + "PartyPetHouse.prefab";
            AssetDatabase.DeleteAsset(outPath);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return saved;
        }

        static GameObject BuildPet(PetSpec spec, Material collarMat)
        {
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath);
            if (src == null)
            {
                Debug.LogError("[派对小岛] 缺少萌宠模型 " + spec.ModelPath);
                return null;
            }

            Material mat = BuildTexturedMaterial("mat_" + spec.Key, spec.TexPath);
            RuntimeAnimatorController controller = BuildPetController(spec);

            var root = new GameObject("PartyPet_" + spec.Key);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localRotation = Quaternion.Euler(0f, spec.YawOffset, 0f);

            GameObject model = UnityEngine.Object.Instantiate(src, visual, false);
            model.name = "Model";
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            AssignMaterial(model.transform, mat);

            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            NormalizeTransform(root.transform, visual, spec.TargetHeight, spec.YawOffset, true);

            GameObject charm = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(charm.GetComponent<Collider>());
            charm.name = "CollarAccent";
            charm.transform.SetParent(root.transform, false);
            charm.transform.localPosition = spec.CollarPos;
            charm.transform.localScale = spec.CollarScale;
            charm.GetComponent<Renderer>().sharedMaterial = collarMat;

            string outPath = OutDir + "PartyPet_" + spec.Key + ".prefab";
            AssetDatabase.DeleteAsset(outPath);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        static Material BuildTexturedMaterial(string matName, string texPath)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(MobileDiffusePath) ?? Shader.Find("Standard");
            var mat = new Material(shader);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) Debug.LogWarning("[派对小岛] 萌宠贴图未找到：" + texPath);
            mat.mainTexture = tex;
            mat.color = Color.white;
            string path = MatDir + matName + ".mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        static Material BuildCollarMaterial()
        {
            var mat = new Material(Shader.Find("Standard")) { color = new Color(1f, 0.52f, 0.76f) };
            mat.SetFloat("_Glossiness", 0.55f);
            string path = MatDir + "mat_pet_collar.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        static RuntimeAnimatorController BuildPetController(PetSpec spec)
        {
            string path = OutDir + "Ctrl_" + spec.Key + ".controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimationClip idle = LoadClip(spec.IdleClipPath, "idle") ?? LoadClip(spec.ModelPath, "idle");
            AnimationClip run = LoadClip(spec.RunClipPath, "run") ?? LoadClip(spec.RunClipPath, "move") ?? LoadClip(spec.RunClipPath, "fly") ?? idle;
            AnimationClip happy = LoadClip(spec.HappyClipPath, "jump") ?? LoadClip(spec.HappyClipPath, "hop") ?? LoadClip(spec.HappyClipPath, "eat") ?? run ?? idle;

            AnimatorState idleState = sm.AddState("Idle");
            idleState.motion = idle;
            sm.defaultState = idleState;

            AnimatorState runState = sm.AddState("Run");
            runState.motion = run;

            AnimatorState happyState = sm.AddState("Happy");
            happyState.motion = happy;

            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
        }

        static AnimationClip LoadClip(string path, string hint)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);

            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            AnimationClip first = null;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (!(all[i] is AnimationClip clip)) continue;
                    if (clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                    if (first == null) first = clip;
                    if (!string.IsNullOrEmpty(hint) && clip.name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                        return clip;
                }
            }
            return first;
        }

        static void AssignMaterial(Transform t, Material mat)
        {
            if (mat == null) return;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        static void NormalizeTransform(Transform root, Transform visual, float targetHeight, float yawOffset, bool scaleToHeight)
        {
            if (!TryModelBounds(root, out Bounds bounds)) return;
            if (scaleToHeight && bounds.size.y > 0.001f)
            {
                float s = targetHeight / bounds.size.y;
                visual.localScale *= s;
                TryModelBounds(root, out bounds);
            }
            Vector3 correction = root.position - bounds.center;
            correction.y = root.position.y - bounds.min.y;
            visual.position += correction;
            Debug.Log("[派对小岛] 归一化模型 " + root.name + " yaw=" + yawOffset + " bounds=" + bounds.size.ToString("0.00"));
        }

        static bool TryModelBounds(Transform root, out Bounds bounds)
        {
            bounds = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f && r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    Bounds local = smr.sharedMesh.bounds;
                    Vector3 center = smr.transform.TransformPoint(local.center);
                    Vector3 size = Vector3.Scale(local.size, smr.transform.lossyScale);
                    b = new Bounds(center, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
                }
                if (!any) { bounds = b; any = true; }
                else bounds.Encapsulate(b);
            }
            return any;
        }
    }
}
