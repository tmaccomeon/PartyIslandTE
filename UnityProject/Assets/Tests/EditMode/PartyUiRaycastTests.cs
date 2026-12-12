using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.DemoEditTests
{
    /// <summary>
    /// 校验由 PartyUIPrefabBuilder 生成的 12 个界面 Prefab 的交互射线（GraphicRaycaster）与 UI 层级设置。
    /// </summary>
    public class PartyUiRaycastTests
    {
        static readonly string[] InteractiveWindows =
        {
            "PartyLoadingUI", "LoginUI", "IslandHudUI", "SettingsUI",
            "MenuUI", "WardrobeUI", "PetUI", "ShopUI", "HomeUI", "ArcadeUI", "MailboxUI", "PhotoUI",
            "OverlayUI", "MinimapUI", "TouchControlsUI"
        };

        static readonly string[] DisplayOnlyWindows =
        {
            "MiniGameUI", "ResultUI", "ToastUI", "NameplateLayer"
        };

        [Test]
        public void 生成的界面Prefab具备正确的Canvas射线检测与UI层()
        {
            int uiLayer = LayerMask.NameToLayer("UI");
            Assert.GreaterOrEqual(uiLayer, 0, "工程里必须存在 UI 层");

            foreach (string name in InteractiveWindows)
            {
                GameObject prefab = LoadWindowPrefab(name);
                Assert.IsNotNull(prefab.GetComponent<Canvas>(), name + " 必须带 Canvas");
                Assert.IsNotNull(prefab.GetComponent<GraphicRaycaster>(), name + " 作为可交互窗口必须带 GraphicRaycaster");
                AssertAllLayers(prefab.transform, uiLayer, name);
            }

            foreach (string name in DisplayOnlyWindows)
            {
                GameObject prefab = LoadWindowPrefab(name);
                Assert.IsNotNull(prefab.GetComponent<Canvas>(), name + " 必须带 Canvas");
                Assert.IsNull(prefab.GetComponent<GraphicRaycaster>(), name + " 作为纯展示层不应截获鼠标射线");
                AssertAllLayers(prefab.transform, uiLayer, name);
            }
        }

        static GameObject LoadWindowPrefab(string name)
        {
            string path = "Assets/AssetRaw/UI/" + name + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, "缺少界面 Prefab：" + path);
            return prefab;
        }

        static void AssertAllLayers(Transform root, int uiLayer, string windowName)
        {
            Assert.AreEqual(uiLayer, root.gameObject.layer, windowName + " 节点 " + root.name + " 必须在 UI 层");
            for (int i = 0; i < root.childCount; i++)
                AssertAllLayers(root.GetChild(i), uiLayer, windowName);
        }
    }
}
