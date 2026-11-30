using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland.EditorTools
{
    public static class UIProbe
    {
        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var uiRoot = PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/TEngine/Settings/Prefab/UIRoot.prefab")) as GameObject;
            var parent = uiRoot.GetComponentInChildren<Canvas>().transform;
            foreach (string name in new[] { "LoginUI", "BattleMainUI", "TestUI" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetRaw/UI/" + name + ".prefab");
                var win = Object.Instantiate(prefab, parent);
                win.name = name;
            }
            Canvas.ForceUpdateCanvases();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>(true))
            {
                var r = c.transform as RectTransform;
                Debug.Log("[探针] canvas=" + c.transform.name + " root=" + c.isRootCanvas + " mode=" + c.renderMode +
                          " scale=" + r.lossyScale + " rect=" + r.rect + " local=" + r.localScale + " sizeDelta=" + r.sizeDelta + " anchor=" + r.anchorMin + "-" + r.anchorMax);
            }
        }
    }
}
