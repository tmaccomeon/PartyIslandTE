using UnityEngine;
using UnityEngine.Rendering;

namespace LobbySync.Samples.LobbyDemo
{
    /// <summary>
    /// 示例用的纯色材质。不依赖具体渲染管线：用了 URP/HDRP 就拿管线的默认材质，
    /// 内置管线就用一个打包时一定会带上的着色器，避免打包后变成洋红色。
    /// </summary>
    public static class DemoMaterials
    {
        public static void Paint(GameObject target, Color color)
        {
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            Material material;
            if (pipeline != null && pipeline.defaultMaterial != null) material = new Material(pipeline.defaultMaterial);
            else material = new Material(Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Sprites/Default"));
            material.color = color;
            target.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
