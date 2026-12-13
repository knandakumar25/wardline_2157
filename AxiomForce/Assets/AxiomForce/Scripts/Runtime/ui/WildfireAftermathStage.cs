#nullable enable
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Seekable 2D stage for Mission 2 aftermath ("Wildfire Aftermath").</summary>
    public sealed class WildfireAftermathStage : CutsceneStageBase
    {
        public override string ArtPath { get; set; } = "app://assets/cutscenes/wildfire_aftermath/";
        public override bool ResourcesAvailable => _reunion != null && _poses != null && _terminal != null && _city != null && _checkpoint != null && _battery != null;

        private string? _reunion, _poses, _terminal, _city, _checkpoint, _battery;
        private static readonly float[] Starts = { 0, 8, 17, 26, 34, 43, 54, 64, 72, 75 };

        /// <summary>Loads the shipped reunion structure and checkpoint so the aftermath can play.</summary>
        protected override void LoadResources()
        {
            _reunion = LoadTexturePath(ArtPath + "reunion_structure.png");
            _poses = LoadTexturePath(ArtPath + "poses.png");
            _terminal = LoadTexturePath(ArtPath + "terminal_structure.png");
            _city = LoadTexturePath("app://assets/cutscenes/deployment/live/city_base.png");
            _checkpoint = LoadTexturePath("app://assets/cutscenes/wildfire/checkpoint_structure.png");
            _battery = LoadTexturePath("app://assets/cutscenes/wildfire/siege_structure.png");
        }

        /// <summary>Composites the reunion and samples each operative from their atlas row.</summary>
        protected override void DrawStage(AxCanvas canvas)
        {
            DrawBackdrop(canvas, Hex("070c14"));
            if (!ResourcesAvailable) return;
            float t = Mathf.Clamp(Seconds, 0f, 75f);
            float zoom = Mathf.Lerp(1.04f, 1.12f, t / 75f);
            DrawSetFitTransform(canvas, new Vector2(960f, 540f), zoom);

            if (_city != null) canvas.DrawTextureRect(_city, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.85f));
            if (_checkpoint != null) canvas.DrawTextureRect(_checkpoint, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.9f));
            if (_reunion != null) canvas.DrawTextureRect(_reunion, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 1f));
            if (_terminal != null) canvas.DrawTextureRect(_terminal, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(1f, 1f, 1f, 0.95f));
            if (_poses != null) DrawOperatives(canvas, t);
            if (_battery != null && t < 17f) canvas.DrawTextureRect(_battery, 0f, 0f, 1920f, 1080f, CanvasColor.FromFloat(0.6f, 0.6f, 0.65f, 0.5f));
        }

        /// <summary>Places the original three actors on the road and selects their pose for the shot.</summary>
        private void DrawOperatives(AxCanvas canvas, float time)
        {
            int shot = 0;
            while (shot < 8 && time >= Starts[shot + 1]) shot++;
            float u = Mathf.InverseLerp(Starts[shot], Starts[shot + 1], time);
            for (int actor = 0; actor < 3; actor++)
            {
                float x = actor == 0 ? 630 : actor == 1 ? 890 : 1210;
                float y = 837;
                bool titanGestures = actor == 2 && (shot is >= 2 and <= 5 || shot == 6 && u < .45f);
                bool oceanusGestures = actor == 1 && shot is 1 or 4;
                int pose = titanGestures || oceanusGestures ? 1 : 0;
                float bob = Mathf.Sin(time * 1.7f + actor) * 1.2f;
                if (shot == 7)
                {
                    pose = 2 + (int)(time * 7 + actor) % 4;
                    x += u * 780;
                    y -= Mathf.Max(0, x - 1550) * .38f;
                    bob = Mathf.Sin(time * 8 + actor) * 3;
                }
                canvas.DrawTextureRectRegion(_poses!, x - 180, y - 315 + bob, 360, 360,
                    pose / 6f, actor / 3f, (pose + 1) / 6f, (actor + 1) / 3f, CanvasColor.FromFloat(1, 1, 1, 1));
            }
        }
    }
}
