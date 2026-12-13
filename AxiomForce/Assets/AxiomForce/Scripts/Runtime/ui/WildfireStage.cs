#nullable enable
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 2 arrival ("Concrete Wildfire").</summary>
    public sealed class WildfireStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/wildfire/";
        public override bool ResourcesAvailable => _checkpoint != null && _poses != null && _civilians != null && _siege != null && _blade != null;

        private string? _checkpoint, _poses, _civilians, _siege, _blade;
        private static readonly float[] Starts = { 0f, 10f, 20f, 30f, 40f, 50f, 57.5f, 60f };

        /// <summary>Loads the shipped checkpoint layers and the square blade sprite.</summary>
        protected override void LoadResources()
        {
            _checkpoint = LoadTexturePath(ArtPath + "checkpoint_structure.png");
            _poses = LoadTexturePath(ArtPath + "poses.png");
            _civilians = LoadTexturePath(ArtPath + "civilians_structure.png");
            _siege = LoadTexturePath(ArtPath + "siege_structure.png");
            _blade = LoadTexturePath(ArtPath + "blade.png");
        }

        /// <summary>Composes the scene-sized layers and samples one pose cell at a time.</summary>
        protected override void DrawStage(AxCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("080d14"));
            if (!ResourcesAvailable) return;

            float t = Mathf.Clamp(Seconds, 0f, 60f);
            int shot = 0;
            while (shot < 6 && t >= Starts[shot + 1]) shot++;
            float u = (t - Starts[shot]) / (Starts[shot + 1] - Starts[shot]);

            float zoom = Mathf.Lerp(1.06f, 1.18f, SmoothStep(0f, 1f, u));
            Vector2 focus = shot switch
            {
                0 => new Vector2(880f, 540f),
                2 => new Vector2(1240f, 520f),
                3 => new Vector2(1060f, 500f),
                _ => new Vector2(960f, 540f)
            };
            DrawSetFitTransform(canvas, focus, zoom);

            if (_checkpoint != null) canvas.DrawTextureRect(_checkpoint, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_civilians != null) canvas.DrawTextureRect(_civilians, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_siege != null && shot >= 2) canvas.DrawTextureRect(_siege, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            float x = t < 10 ? Mathf.Lerp(370, 530, u) : t < 40 ? 530 : t < 50 ? Mathf.Lerp(530, 760, u) : Mathf.Lerp(760, 1090, u);
            float feet = t < 40 ? 590 : t < 50 ? Mathf.Lerp(590, 820, u) : 820;
            float bob = t < 10 || t >= 40 ? Mathf.Sin(t * 10) * 3 : 0;
            int pose = t < 10 || t >= 50 ? 0 : t < 40 ? 1 : 2;
            if (_poses != null)
                canvas.DrawTextureRectRegion(_poses, x - 205, feet - 358 + bob, 410, 410, pose * .25f, 0, (pose + 1) * .25f, 1,
                    CanvasColor.FromFloat(1, 1, 1, 1));
            if (_blade != null && shot == 1 && u < .5f)
                canvas.DrawTextureRect(_blade, x - 15, feet - 155, 46, 46, CanvasColor.FromFloat(1, 1, 1, Mathf.Sin(u * 2 * Mathf.PI)));
        }
    }
}
