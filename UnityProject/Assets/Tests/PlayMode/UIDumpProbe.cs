using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LobbySync.Tests
{
    /// <summary>调试探针（不是回归用例）：把 UIRoot 和一个窗口 Prefab 放进场景，打印每个 Canvas 的渲染参数，
    /// 用于排查"界面不显示"类问题（曾用它定位 Prefab 根 RectTransform 被根 Canvas 驱动归零）。
    /// 只打印不断言，[Explicit] 不进常规测试运行，需要时在 Test Runner 里手动右键运行。</summary>
    [NUnit.Framework.Explicit("调试探针：只打印 Canvas 参数不断言，不参与常规测试运行")]
    public class UIDumpProbe
    {
        [UnityTest]
        public IEnumerator DumpCanvasTree()
        {
            var uiRoot = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/TEngine/Settings/Prefab/UIRoot.prefab"));
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetRaw/UI/LoginUI.prefab");
            var win = Object.Instantiate(prefab, uiRoot.GetComponentInChildren<Canvas>().transform);
            yield return null;
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>(true))
            {
                RectTransform r = c.transform as RectTransform;
                Debug.Log($"[探针] canvas={Path(c.transform)} root={c.isRootCanvas} mode={c.renderMode} cam={(c.worldCamera ? c.worldCamera.name : "null")} order={c.sortingOrder} layer={c.gameObject.layer} scale={(r ? r.lossyScale : Vector3.one)} rect={(r ? r.rect.ToString() : "-")} active={c.gameObject.activeInHierarchy} enabled={c.enabled}");
            }
            foreach (RectTransform r in win.GetComponentsInChildren<RectTransform>(true))
                if (r.GetComponent<UnityEngine.UI.Graphic>())
                    Debug.Log($"[探针] graphic={Path(r)} rect={r.rect} lossy={r.lossyScale} active={r.gameObject.activeInHierarchy}");
            string Path(Transform t) { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
            yield return null;
        }
    }
}
