using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// The camera "filter": soft bloom plus a warm, cosy colour grade and vignette.
    /// Every number is exposed so the look can be tuned in the Inspector while the game runs.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [ExecuteAlways]
    public class SoftGlow : MonoBehaviour
    {
        public Shader shader;

        [Header("Glow")]
        [Range(0f, 1.5f)] public float threshold = 0.86f;
        [Range(0.01f, 1f)] public float knee = 0.3f;
        [Range(0f, 2f)] public float intensity = 0.42f;
        [Range(1, 6)] public int iterations = 5;

        [Header("Cosy grade")]
        public Color whiteBalance = new Color(1.04f, 1.0f, 0.92f);
        public Color shadowTint = new Color(0.9f, 0.78f, 1.0f, 0.45f);
        public Color highlightTint = new Color(1.06f, 0.97f, 0.84f, 0.6f);
        [Range(0.5f, 1.2f)] public float contrast = 0.9f;
        public Color lift = new Color(0.16f, 0.1f, 0.14f, 0.07f);
        [Range(0f, 1.5f)] public float saturation = 1.04f;
        public Color vignette = new Color(0.55f, 0.36f, 0.4f, 0.5f);

        Material mat;
        readonly RenderTexture[] levels = new RenderTexture[8];

        static readonly int ThresholdId = Shader.PropertyToID("_Threshold");
        static readonly int KneeId = Shader.PropertyToID("_Knee");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int BloomTexId = Shader.PropertyToID("_BloomTex");

        void OnDisable()
        {
            if (mat != null) DestroyImmediate(mat);
            mat = null;
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (shader == null || !shader.isSupported)
            {
                Graphics.Blit(src, dst);
                return;
            }
            if (mat == null) mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            mat.SetFloat(ThresholdId, threshold);
            mat.SetFloat(KneeId, knee);
            mat.SetFloat(IntensityId, intensity);
            mat.SetColor("_WhiteBalance", whiteBalance);
            mat.SetColor("_ShadowTint", shadowTint);
            mat.SetColor("_HighlightTint", highlightTint);
            mat.SetFloat("_Contrast", contrast);
            mat.SetColor("_Lift", lift);
            mat.SetFloat("_Saturation", saturation);
            mat.SetColor("_VignetteColor", vignette);

            int w = src.width / 2, h = src.height / 2;
            var format = src.format;
            var current = RenderTexture.GetTemporary(w, h, 0, format);
            current.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, current, mat, 0);
            levels[0] = current;

            int count = 1;
            for (; count < iterations && count < levels.Length; count++)
            {
                w /= 2;
                h /= 2;
                if (w < 2 || h < 2) break;
                var next = RenderTexture.GetTemporary(w, h, 0, format);
                next.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, next, mat, 1);
                levels[count] = next;
                current = next;
            }
            for (int i = count - 2; i >= 0; i--)
            {
                Graphics.Blit(current, levels[i], mat, 2);
                current = levels[i];
            }

            mat.SetTexture(BloomTexId, current);
            Graphics.Blit(src, dst, mat, 3);

            for (int i = 0; i < count; i++)
            {
                RenderTexture.ReleaseTemporary(levels[i]);
                levels[i] = null;
            }
        }
    }
}
