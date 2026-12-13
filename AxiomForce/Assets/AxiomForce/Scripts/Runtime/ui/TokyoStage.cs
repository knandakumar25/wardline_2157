#nullable enable
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 1 epilogue ("Tokyo Remembers").</summary>
    public sealed class TokyoStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/tokyo/";
        public override bool ResourcesAvailable => _dojo != null && _poses != null && _blade != null;

        private string? _dojo, _poses, _blade;

        /// <summary>Loads the shipped dojo structure, pose atlas, and data-blade sprite.</summary>
        protected override void LoadResources()
        {
            _dojo = LoadTexturePath(ArtPath + "dojo_structure.png");
            _poses = LoadTexturePath(ArtPath + "poses.png");
            _blade = LoadTexturePath(ArtPath + "blade.png");
        }

        /// <summary>Draws the current pose and aligns the blade to its documented hand position.</summary>
        protected override void DrawStage(AxCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("04070e"));
            if (!ResourcesAvailable) return;
            float t = Mathf.Clamp(Seconds, 0f, 40f);
            DrawSetFitTransform(canvas, new Vector2(960f, 540f), Mathf.Lerp(1.02f, 1.12f, t / 40f));

            if (_dojo != null) canvas.DrawTextureRect(_dojo, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_poses == null || t >= 39.6f) return;
            float x = t < 8 ? Mathf.Lerp(860, 1120, t / 8) : t < 37 ? 1120 : Mathf.Lerp(1120, 2100, (t - 37) / 3);
            int pose = t < 8 || t >= 37 ? 0 : t < 23 ? 1 : t < 26 ? 2 : 3;
            float bob = t < 8 || t >= 37 ? Mathf.Sin(t * 12) * 5 : Mathf.Sin(t * 1.8f) * 1.5f;
            canvas.DrawTextureRectRegion(_poses, x - 256, 372 + bob, 512, 512, pose * .25f, 0, (pose + 1) * .25f, 1,
                CanvasColor.FromFloat(1, 1, 1, 1));
            if (_blade != null && t < 23)
                canvas.DrawTextureRect(_blade, x + (t < 8 ? 72 : 35), (t < 8 ? 516 : 501) + bob, 205, 205, CanvasColor.FromFloat(1, 1, 1, .95f));
        }
    }
}
