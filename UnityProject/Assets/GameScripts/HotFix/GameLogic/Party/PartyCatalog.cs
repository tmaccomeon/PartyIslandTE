using System;
using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 美术资源目录：派对小岛用到的所有模型、材质、图片、音效都登记在这里，代码按名字取。
    /// 由编辑器工具 PartyIslandBuilder 自动生成到 AssetRaw/Configs/PartyCatalog.asset，
    /// 运行时经 GameModule.Resource.LoadAssetAsync 载入（随包打进 AssetBundle）。
    /// </summary>
    public class PartyCatalog : ScriptableObject
    {
        [Serializable] public class Model { public string name; public GameObject prefab; }
        [Serializable] public class Sound { public string name; public AudioClip[] clips; }
        [Serializable] public class NamedSprite { public string name; public Sprite sprite; }
        [Serializable] public class NamedMaterial { public string name; public Material material; }

        public GameObject[] characters;
        public List<Model> models = new List<Model>();
        public List<Sound> sounds = new List<Sound>();
        public List<NamedSprite> sprites = new List<NamedSprite>();
        public List<NamedMaterial> materials = new List<NamedMaterial>();
        /// <summary>内置中文界面字体（站酷快乐体），不依赖操作系统字体；缺失时平台层回退到动态字体。</summary>
        public Font uiFont;
        /// <summary>数字/倒计时字体（Acme，拉丁数字清晰圆润）。</summary>
        public Font numberFont;

        public GameObject GetModel(string name)
        {
            for (int i = 0; i < models.Count; i++)
                if (models[i].name == name) return models[i].prefab;
            return null;
        }

        public Material GetMaterial(string name)
        {
            for (int i = 0; i < materials.Count; i++)
                if (materials[i].name == name) return materials[i].material;
            return null;
        }

        public Sprite GetSprite(string name)
        {
            for (int i = 0; i < sprites.Count; i++)
                if (sprites[i].name == name) return sprites[i].sprite;
            return null;
        }

        public AudioClip GetSound(string name, int variant)
        {
            for (int i = 0; i < sounds.Count; i++)
            {
                if (sounds[i].name != name || sounds[i].clips == null || sounds[i].clips.Length == 0) continue;
                return sounds[i].clips[Mathf.Abs(variant) % sounds[i].clips.Length];
            }
            return null;
        }
    }
}
