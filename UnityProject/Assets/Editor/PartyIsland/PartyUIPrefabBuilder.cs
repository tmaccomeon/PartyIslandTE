using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland.EditorTools
{
    /// <summary>
    /// 界面窗口 Prefab 生成器：把 PartyUIBuilder 里写的布局代码跑一遍，生成带 m_ 前缀命名的层级，
    /// 存成 Prefab 到 AssetRaw/UI/。运行时 UIWindow 按同样的节点名绑定。
    /// 视觉和存档版一致：同一套界面图片、同样的布局、1600×900 基准 Expand 缩放。
    /// </summary>
    public static class PartyUIPrefabBuilder
    {
        const string OutDir = "Assets/AssetRaw/UI/";

        [MenuItem("LobbySync/派对小岛/生成界面 Prefab")]
        public static void BuildAllMenu()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PartyCatalog>(PartyIslandBuilder.CatalogPathPublic);
            BuildAll(catalog);
        }

        /// <summary>由 PartyIslandBuilder.Build 在生成资源目录后调用。</summary>
        public static void BuildAll(PartyCatalog catalog)
        {
            if (catalog == null)
            {
                Debug.LogError("[派对小岛] 生成界面 Prefab 失败：PartyCatalog 为空");
                return;
            }
            Font font = LoadOrCreateFont();
            Directory.CreateDirectory(OutDir);

            BuildWindow("PartyLoadingUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildLoading(root, a, f), true);
            BuildWindow("LoginUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildLogin(root, a, f), true);
            BuildWindow("IslandHudUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildHud(root, a, f), true);
            BuildWindow("MiniGameUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildMiniGame(root, a, f), false);
            BuildWindow("ResultUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildResult(root, a, f), false);
            BuildWindow("SettingsUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildSettings(root, a, f), true);
            BuildWindow("MenuUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildPause(root, a, f), true);
            BuildWindow("WardrobeUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildWardrobe(root, a, f), true);
            BuildWindow("PetUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildPetUI(root, a, f), true);
            BuildWindow("ShopUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildShopUI(root, a, f), true);
            BuildWindow("HomeUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildHomeUI(root, a, f), true);
            BuildWindow("ArcadeUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildArcadeUI(root, a, f), true);
            BuildWindow("MailboxUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildMailboxUI(root, a, f), true);
            BuildWindow("PhotoUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildPhotoUI(root, a, f), true);
            BuildWindow("ToastUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildToast(root, a, f), false);
            BuildWindow("OverlayUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildOverlay(root, a, f), true);
            BuildWindow("NameplateLayer", catalog, font, (root, a, f) => PartyUIBuilder.BuildNameplates(root), false);
            BuildWindow("MinimapUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildMinimap(root, a, f), true);
            BuildWindow("TouchControlsUI", catalog, font, (root, a, f) => PartyUIBuilder.BuildTouchControls(root, a, f), true);

            AssetDatabase.SaveAssets();
            Debug.Log("[派对小岛] 界面 Prefab 已生成到 " + OutDir);
        }

        /// <summary>界面字体：绑 Unity 内置 LegacyRuntime（builtin-extra，不走 YooAsset）。
        /// 自己烘的动态 OS 字体资产经 YooAsset 加载会丢字体纹理，运行时再统一换成平台字体（PartyUIBuilder.ApplyRuntimeFont）。</summary>
        static Font LoadOrCreateFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return font;
        }

        static void BuildWindow(string name, PartyCatalog catalog, Font font, System.Action<Transform, PartyCatalog, Font> build, bool interactive)
        {
            // batchmode 下 Screen 是 0×0：给窗口根挂 Canvas 的瞬间，根 RectTransform 会被驱动成全 0 且无法改回。
            // 先把窗口挂在一张临时根 Canvas 下，让窗口自己的 Canvas 变成嵌套 Canvas 不参与驱动，
            // 保存时只有窗口子树进 Prefab，根的锚点/缩放保持我们设的值。
            var env = new GameObject("TmpCanvasEnv", typeof(RectTransform), typeof(Canvas));
            var root = new GameObject(name, typeof(RectTransform));
            try
            {
                root.transform.SetParent(env.transform, false);
                var rt = (RectTransform)root.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
                rt.localScale = Vector3.one;

                // 挂 Canvas（UIWindow 需要）+ 可交互窗口必须挂 GraphicRaycaster（父 Canvas 的射线检测不会穿透子 Canvas）。
                // 参考分辨率在 UIRoot.prefab 上统一设成 1600×900 Expand。
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.overrideSorting = true;
                if (interactive) root.AddComponent<GraphicRaycaster>();

                build(root.transform, catalog, font);

                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0) SetLayerRecursively(root, uiLayer);

                string path = OutDir + name + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(env);
            }
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
        }
    }
}
