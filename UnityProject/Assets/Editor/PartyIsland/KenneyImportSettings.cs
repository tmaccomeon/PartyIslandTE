using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LobbySync.DevTools
{
    /// <summary>工程自用：统一第三方素材的导入设置，并能在批处理模式下打印导入结果。</summary>
    public class KenneyImportSettings : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (assetPath.Contains("ThirdParty/GmsAssets/Vehicles/") || assetPath.Contains("ThirdParty/GmsAssets/Props/Track/") || assetPath.Contains("ThirdParty/GmsAssets/Deps/"))
            {
                var safeImporter = (ModelImporter)assetImporter;
                safeImporter.generateSecondaryUV = false;
                if (assetPath.Contains("ThirdParty/GmsAssets/Props/Track/")) safeImporter.importAnimation = false;
            }
            if (assetPath.Contains("ThirdParty/GmsAssets/Pets/") || assetPath.Contains("ThirdParty/GmsAssets/Props/Props_PetHouse"))
            {
                var gmsImporter = (ModelImporter)assetImporter;
                gmsImporter.generateSecondaryUV = false;
                if (assetPath.Contains("ThirdParty/GmsAssets/Pets/"))
                {
                    gmsImporter.animationType = ModelImporterAnimationType.Generic;
                    gmsImporter.importAnimation = true;
                    gmsImporter.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    ModelImporterClipAnimation[] clips = gmsImporter.clipAnimations;
                    if (clips == null || clips.Length == 0) clips = gmsImporter.defaultClipAnimations;
                    if (clips != null && clips.Length > 0)
                    {
                        for (int i = 0; i < clips.Length; i++)
                        {
                            string n = clips[i].name ?? "";
                            if (n.IndexOf("jump", System.StringComparison.OrdinalIgnoreCase) < 0)
                                clips[i].loopTime = true;
                        }
                        gmsImporter.clipAnimations = clips;
                    }
                }
                else
                {
                    gmsImporter.importAnimation = false;
                }
                return;
            }
            if (!assetPath.Contains("ThirdParty/Kenney")) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            if (assetPath.Contains("/character-"))
            {
                importer.animationType = ModelImporterAnimationType.Legacy;
                importer.importAnimation = true;
            }
            else importer.importAnimation = false;
        }

        void OnPostprocessModel(GameObject model)
        {
            if (assetPath.Contains("ThirdParty/GmsAssets/Pets/"))
            {
                var importer = assetImporter as ModelImporter;
                if (importer == null) return;
                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if ((clips == null || clips.Length == 0) && importer.defaultClipAnimations != null && importer.defaultClipAnimations.Length > 0)
                {
                    clips = importer.defaultClipAnimations;
                    bool dirty = false;
                    for (int i = 0; i < clips.Length; i++)
                    {
                        string n = clips[i].name ?? "";
                        if (n.IndexOf("jump", System.StringComparison.OrdinalIgnoreCase) < 0 && !clips[i].loopTime)
                        {
                            clips[i].loopTime = true;
                            dirty = true;
                        }
                    }
                    if (dirty) importer.clipAnimations = clips;
                }
            }
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("ThirdParty/Kenney/UI") && !assetPath.Contains("ThirdParty/Kenney/Particles")) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath.Contains("/UI/")) { importer.textureType = TextureImporterType.Sprite; importer.mipmapEnabled = false; }
            importer.alphaIsTransparency = true;
        }

        public static void ProbeParty()
        {
            foreach (string n in new[] { "character-oobi", "character-oodi", "character-ooli", "character-oopi", "character-oozi" })
            {
                string path = "Assets/ThirdParty/Kenney/Platformer/" + n + ".fbx";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToArray();
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var rs = go.GetComponentsInChildren<Renderer>(); Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                Debug.Log("[素材探测] " + n + " 尺寸 " + b.size + " 中心 " + b.center + " 动画 " + clips.Length + "：" + string.Join(",", clips.Select(c => c.name + (c.legacy ? "" : "!")).OrderBy(x => x)) + " Animation组件 " + (go.GetComponent<Animation>() != null));
            }
            foreach (string n in new[] { "block-grass-large", "block-grass", "block-grass-low-large", "fence-straight", "fence-corner", "fence-low-straight", "flowers", "flowers-tall", "grass", "tree-pine", "tree-pine-small", "rocks", "stones", "sign", "barrel", "crate-strong", "chest", "star", "heart", "mushrooms", "hedge", "plant", "poles", "arrow", "block-moving-large", "block-moving-blue", "platform-fortified", "brick", "bomb", "jewel", "pipe", "ladder" })
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/Platformer/" + n + ".fbx");
                if (m == null) { Debug.Log("[素材探测] 缺少 " + n); continue; }
                var rs = m.GetComponentsInChildren<Renderer>(); Bounds mb = rs[0].bounds; foreach (var r in rs) mb.Encapsulate(r.bounds);
                Debug.Log("[素材探测] " + n + " 尺寸 " + mb.size.ToString("0.00") + " 中心 " + mb.center.ToString("0.00"));
            }
            var mat = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/Platformer/crate.fbx").GetComponentInChildren<Renderer>().sharedMaterial;
            Debug.Log("[素材探测] 材质着色器 " + mat.shader.name + " 贴图 " + (mat.mainTexture != null ? mat.mainTexture.name + " " + mat.mainTexture.width : "无"));
            Debug.Log("[素材探测] UI 蓝色精灵：" + string.Join(" ", System.IO.Directory.GetFiles("Assets/ThirdParty/Kenney/UI/Blue/Default", "*.png").Select(System.IO.Path.GetFileNameWithoutExtension)));
            Debug.Log("[素材探测] UI Extra：" + string.Join(" ", System.IO.Directory.GetFiles("Assets/ThirdParty/Kenney/UI/Extra/Default", "*.png").Select(System.IO.Path.GetFileNameWithoutExtension)));
        }

        public static void Probe()
        {
            string path = "Assets/ThirdParty/Kenney/Characters/character-female-a.fbx";
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToArray();
            Debug.Log("[素材探测] 角色动画片段 " + clips.Length + " 个：" + string.Join(", ", clips.Select(c => c.name + "(" + c.length.ToString("0.0") + "s" + (c.legacy ? "" : ",非legacy") + ")")));
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var renderers = go.GetComponentsInChildren<Renderer>();
            Bounds b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
            Debug.Log("[素材探测] 角色尺寸 " + b.size + "，蒙皮网格 " + go.GetComponentsInChildren<SkinnedMeshRenderer>().Length + "，材质贴图 " + (renderers[0].sharedMaterial.mainTexture != null ? renderers[0].sharedMaterial.mainTexture.name : "无"));
            foreach (string n in new[] { "spring", "conveyor-belt", "coin-gold", "crate", "block-moving", "flag", "platform", "tree" })
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/Platformer/" + n + ".fbx");
                if (m == null) { Debug.Log("[素材探测] 缺少 " + n); continue; }
                var rs = m.GetComponentsInChildren<Renderer>(); Bounds mb = rs[0].bounds; foreach (var r in rs) mb.Encapsulate(r.bounds);
                Debug.Log("[素材探测] " + n + " 尺寸 " + mb.size + " 中心 " + mb.center);
            }
            Debug.Log("[素材探测] UI 精灵 " + AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/ThirdParty/Kenney/UI" }).Length + "，音效 " + AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/ThirdParty/Kenney/Audio" }).Length + "，字体 " + AssetDatabase.FindAssets("t:Font", new[] { "Assets/ThirdParty/Kenney/Fonts" }).Length);
        }
    }
}
