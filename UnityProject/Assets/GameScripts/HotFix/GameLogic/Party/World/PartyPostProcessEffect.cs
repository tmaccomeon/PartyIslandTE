using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 轻量自研全屏奶油粉彩后处理：双级柔光 Bloom + 温柔亮部柔和滚降 + 浅粉彩提鲜 + 柔边暗角。
    /// 附着于 Party Camera，在 ScreenSpaceOverlay UI 之前执行，不影响 UI 清晰度与射线检测。
    /// </summary>
    public sealed class PartyPostProcessEffect : MonoBehaviour
    {
        static readonly int BloomTexId = Shader.PropertyToID("_BloomTex");
        static readonly int BloomThresholdId = Shader.PropertyToID("_BloomThreshold");
        static readonly int BloomKneeId = Shader.PropertyToID("_BloomKnee");
        static readonly int BloomIntensityId = Shader.PropertyToID("_BloomIntensity");
        static readonly int VibranceId = Shader.PropertyToID("_Vibrance");
        static readonly int WarmLiftId = Shader.PropertyToID("_WarmLift");
        static readonly int ShadowGradeId = Shader.PropertyToID("_ShadowGrade");
        static readonly int VignetteId = Shader.PropertyToID("_Vignette");
        static readonly int PhotoWarmthId = Shader.PropertyToID("_PhotoWarmth");

        Material _mat;
        public bool Enabled = true;
        public int QualityLevel = 2;
        public float BloomThreshold = 0.96f;
        public float BloomKnee = 0.24f;
        public float BloomIntensity = 0.34f;
        public float Vibrance = 0.14f;
        public Color WarmLift = new Color(1.03f, 1.01f, 0.98f, 1f);
        public Color ShadowGrade = new Color(0.96f, 0.97f, 1.03f, 1f);
        public float Vignette = 0.14f;
        public float PhotoWarmth = 0f;

        public void Init(Material sourceMat)
        {
            if (_mat != null) Destroy(_mat);
            _mat = sourceMat != null ? new Material(sourceMat) : null;
        }

        void OnDestroy()
        {
            if (_mat != null)
            {
                Destroy(_mat);
                _mat = null;
            }
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!Enabled || _mat == null || src == null)
            {
                Graphics.Blit(src, dst);
                return;
            }

            _mat.SetFloat(BloomThresholdId, BloomThreshold);
            _mat.SetFloat(BloomKneeId, BloomKnee);
            _mat.SetFloat(VibranceId, Vibrance);
            _mat.SetColor(WarmLiftId, WarmLift);
            _mat.SetColor(ShadowGradeId, ShadowGrade);
            _mat.SetFloat(VignetteId, Vignette);
            _mat.SetFloat(PhotoWarmthId, PhotoWarmth);

            if (QualityLevel <= 0 || BloomIntensity <= 0.005f)
            {
                _mat.SetTexture(BloomTexId, Texture2D.blackTexture);
                _mat.SetFloat(BloomIntensityId, 0f);
                Graphics.Blit(src, dst, _mat, 3);
                return;
            }

            int w = Mathf.Max(64, src.width / 2);
            int h = Mathf.Max(64, src.height / 2);
            RenderTextureFormat fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR)
                ? RenderTextureFormat.DefaultHDR
                : RenderTextureFormat.Default;

            RenderTexture pre = RenderTexture.GetTemporary(w, h, 0, fmt);
            RenderTexture down1 = RenderTexture.GetTemporary(Mathf.Max(32, w / 2), Mathf.Max(32, h / 2), 0, fmt);
            RenderTexture down2 = RenderTexture.GetTemporary(Mathf.Max(16, w / 4), Mathf.Max(16, h / 4), 0, fmt);
            RenderTexture up1 = RenderTexture.GetTemporary(Mathf.Max(32, w / 2), Mathf.Max(32, h / 2), 0, fmt);
            RenderTexture up2 = RenderTexture.GetTemporary(w, h, 0, fmt);

            try
            {
                Graphics.Blit(src, pre, _mat, 0);
                Graphics.Blit(pre, down1, _mat, 1);
                Graphics.Blit(down1, down2, _mat, 1);
                Graphics.Blit(down2, up1, _mat, 2);
                Graphics.Blit(up1, up2, _mat, 2);

                _mat.SetTexture(BloomTexId, up2);
                _mat.SetFloat(BloomIntensityId, BloomIntensity);
                Graphics.Blit(src, dst, _mat, 3);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(pre);
                RenderTexture.ReleaseTemporary(down1);
                RenderTexture.ReleaseTemporary(down2);
                RenderTexture.ReleaseTemporary(up1);
                RenderTexture.ReleaseTemporary(up2);
            }
        }
    }
}
