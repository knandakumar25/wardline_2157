#nullable enable
using UnityEngine;
using UnityEngine.Rendering;

namespace AxiomForce
{
    /// <summary>Applies the shared the original cyber environment to a camera rendering a menu into a texture.</summary>
    [RequireComponent(typeof(Camera))]
    internal sealed class FrontEndGlow : MonoBehaviour
    {
        private static readonly int BlendTexture = Shader.PropertyToID("_BlendTex");
        private static readonly int LevelWeights = Shader.PropertyToID("_GlowWeights");
        private const int LevelCount = 4;
        private const float LevelSum = .8f + .4f + .1f;
        // Default the original levels 1–4, normalized by cyber_glow.frames. Levels 5–7 have zero weight.
        private static readonly float[] Weights = { 0, .8f / LevelSum, .4f / LevelSum, .1f / LevelSum };

        private Camera _camera = null!;
        private Material? _material;
        private readonly RenderTexture[] _down = new RenderTexture[LevelCount];

        internal bool Available => _material != null;

        /// <summary>Routes whose reference scene has a WorldEnvironment using cyber_glow.frames.</summary>
        internal static bool UsesEnvironment(string route) =>
            route is "main_menu" or "character_selection" or "level_selection" or
            "story_intro" or "loading_screen" or "pause_menu";

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            var shader = Resources.Load<Shader>("Shaders/FrontEndGlow");
            if (shader != null && shader.isSupported) _material = new Material(shader);
        }

        private void OnEnable() => RenderPipelineManager.endCameraRendering += Render;

        private void OnDisable() => RenderPipelineManager.endCameraRendering -= Render;

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }

        private void Render(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || camera.targetTexture == null || _material == null) return;
            var previous = RenderTexture.active;
            try
            {
                Apply(camera.targetTexture);
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private void Apply(RenderTexture source)
        {
            // The original Mobile gathers directly at quarter resolution, then blurs down and back up.
            RenderTexture? glow = null;
            RenderTexture? result = null;
            try
            {
                for (int level = 0; level < LevelCount; level++)
                {
                    int shift = level + 2;
                    _down[level] = Temporary(source.width >> shift, source.height >> shift);
                    Graphics.Blit(level == 0 ? source : _down[level - 1], _down[level], _material, level == 0 ? 0 : 1);
                }

                glow = _down[LevelCount - 1];
                for (int level = LevelCount - 2; level >= 0; level--)
                {
                    var previousGlow = glow;
                    glow = Temporary(_down[level].width, _down[level].height);
                    _material!.SetTexture(BlendTexture, _down[level]);
                    _material.SetVector(LevelWeights, new Vector4(level == LevelCount - 2 ? Weights[level + 1] : 1, Weights[level], 0, 0));
                    try
                    {
                        Graphics.Blit(previousGlow, glow, _material, 2);
                    }
                    finally
                    {
                        if (previousGlow != _down[LevelCount - 1]) RenderTexture.ReleaseTemporary(previousGlow);
                    }
                }

                result = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
                _material!.SetTexture(BlendTexture, glow);
                Graphics.Blit(source, result, _material, 3);
                Graphics.Blit(result, source);
            }
            finally
            {
                _material!.SetTexture(BlendTexture, null);
                if (result != null) RenderTexture.ReleaseTemporary(result);
                if (glow != null && glow != _down[LevelCount - 1]) RenderTexture.ReleaseTemporary(glow);
                for (int level = 0; level < _down.Length; level++)
                {
                    if (_down[level] != null) RenderTexture.ReleaseTemporary(_down[level]);
                    _down[level] = null!;
                }
            }
        }

        private static RenderTexture Temporary(int width, int height)
        {
            var texture = RenderTexture.GetTemporary(Mathf.Max(1, width), Mathf.Max(1, height), 0,
                RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }
    }
}
