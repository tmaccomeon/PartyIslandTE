#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland.EditorTools
{
    /// <summary>
    /// 在导出 Android Gradle 工程后自动补齐局域网 UDP 广播/KCP 联机所需权限（INTERNET / ACCESS_NETWORK_STATE / ACCESS_WIFI_STATE / CHANGE_WIFI_MULTICAST_STATE）。
    /// 只增量追加缺失的 &lt;uses-permission&gt; 节点，不动 &lt;application&gt; 或 &lt;activity&gt;。
    /// </summary>
    public sealed class PartyAndroidManifestPostprocessor : IPostGenerateGradleAndroidProject
    {
        const string AndroidNs = "http://schemas.android.com/apk/res/android";

        static readonly string[] RequiredPermissions =
        {
            "android.permission.INTERNET",
            "android.permission.ACCESS_NETWORK_STATE",
            "android.permission.ACCESS_WIFI_STATE",
            "android.permission.CHANGE_WIFI_MULTICAST_STATE"
        };

        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning("[派对小岛] 未找到 AndroidManifest.xml：" + manifestPath);
                return;
            }

            var doc = new XmlDocument();
            doc.Load(manifestPath);
            XmlElement root = doc.DocumentElement;
            if (root == null) return;

            int added = 0;
            for (int i = 0; i < RequiredPermissions.Length; i++)
            {
                string perm = RequiredPermissions[i];
                if (HasPermission(root, perm)) continue;

                XmlElement node = doc.CreateElement("uses-permission");
                XmlAttribute attr = doc.CreateAttribute("android", "name", AndroidNs);
                attr.Value = perm;
                node.Attributes.Append(attr);
                root.InsertBefore(node, root.FirstChild);
                added++;
            }

            if (added > 0) doc.Save(manifestPath);
            Debug.Log("[派对小岛] AndroidManifest 局域网联机权限已校验/补齐（新增 " + added + " 项）");
        }

        static bool HasPermission(XmlElement root, string permissionName)
        {
            XmlNodeList list = root.GetElementsByTagName("uses-permission");
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is XmlElement el)
                {
                    string val = el.GetAttribute("name", AndroidNs);
                    if (string.IsNullOrEmpty(val)) val = el.GetAttribute("android:name");
                    if (val == permissionName) return true;
                }
            }
            return false;
        }
    }
}
#endif
