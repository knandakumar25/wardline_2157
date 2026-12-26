using Godot;

namespace Wardline;

/// <summary>
/// Cinematic staging in which all motion follows the narrator's single clock: no timers, physics,
/// particle emitters or per-frame node allocations.
/// </summary>
public partial class DeploymentStage : Node2D
{
    private static readonly Color Cyan = new(0.23f, 0.82f, 0.91f);

    private const string Live = "res://assets/cutscenes/deployment/live/";

    /// <summary>Child sprite to texture, loaded in code so a regenerated file needs no scene edit.</summary>
    private static readonly (string Node, string Path)[] Layers =
    {
        ("FarCity", Live + "city_base.png"), ("MidCity", Live + "city_structure.png"), ("CityLights", Live + "city_lights.png"),
        ("Roof/Structure", Live + "roof_structure.png"), ("Roof/Lights", Live + "roof_lights.png"),
        ("Afterimage", Live + "shogun.png"), ("Shogun", Live + "shogun.png"), ("Drone", Live + "drone_structure.png"),
        ("DroneLights", Live + "drone_lights.png"), ("Transmission/AXIOM7", "res://assets/characters/rendered/axiom7_portrait.png"),
    };

    /// <summary>The time last sampled.</summary>
    public double Seconds { get; private set; }

    private Node2D _effects, _transmission;
    private Camera2D _camera;
    private Sprite2D _hero, _ghost, _portrait;

    /// <summary>True only when every layer file exists.</summary>
    public static bool ArtAvailable()
    {
        foreach (var (_, path) in Layers)
        {
            if (!ResourceLoader.Exists(path))
                return false;
        }
        return true;
    }

    /// <summary>Assigns the textures that exist and draws effects from the Effects child.</summary>
    public override void _Ready()
    {
        _effects = GetNode<Node2D>("Effects");
        _camera = GetNode<Camera2D>("CameraRig");
        _hero = GetNode<Sprite2D>("Shogun");
        _ghost = GetNode<Sprite2D>("Afterimage");
        _portrait = GetNode<Sprite2D>("Transmission/AXIOM7");
        _transmission = GetNode<Node2D>("Transmission");
        foreach (var (node, path) in Layers)
        {
            if (GetNodeOrNull<Sprite2D>(node) is { } sprite && ResourceLoader.Exists(path))
                sprite.Texture = GD.Load<Texture2D>(path);
        }
        _effects.Draw += DrawEffects;
    }

    /// <summary>Sets every visual to its state at a time.</summary>
    public void Sample(double time)
    {
        Seconds = Mathf.Clamp(time, 0.0, 40.0);
        if (!IsInsideTree() || !IsInstanceValid(_hero))
            return;
        float t = (float)Seconds;
        float reveal = Mathf.Clamp((t - 10.0f) / 10.0f, 0f, 1f);
        float action = Mathf.Clamp(t - 20.0f, 0f, 12f);
        _hero.Visible = t >= 10.0f && t < 32.0f;
        GetNode<CanvasItem>("Roof").Visible = t >= 10.0f;
        _transmission.Visible = t >= 32.0f;
        _ghost.Visible = t >= 28.1f && t < 29.15f;
        _camera.Offset = Vector2.Zero;
        _camera.Position = new Vector2(960 + Mathf.Sin(t * 0.09f) * 65, 540);
        _camera.Zoom = Vector2.One;
        _hero.Position = new Vector2(530, 765);
        _hero.Scale = Vector2.One;
        int row = 0;
        int frame = (int)(t * 5.0f) % 8;
        if (t >= 10.0f && t < 20.0f)
        {
            _camera.Zoom = Vector2.One * Mathf.Lerp(1.05f, 1.48f, Mathf.SmoothStep(0f, 1f, reveal));
            _camera.Position = new Vector2(Mathf.Lerp(870f, 710f, reveal), Mathf.Lerp(520f, 500f, reveal));
            // The final idle pose settles the sword hand before deployment.
            if (t > 17.0f)
            {
                row = 4;
                frame = Mathf.Min((int)((t - 17.0f) * 2.6f), 7);
            }
        }
        else if (t >= 20.0f && t < 32.0f)
        {
            _camera.Zoom = Vector2.One * 1.08f;
            _camera.Position = new Vector2(960 + Mathf.Clamp(action - 4, 0f, 6f) * 13, 515);
            row = 1;
            frame = (int)(action * 12) % 8;
            var position = _hero.Position;
            if (action < 1.0f)
            {
                // Compression and forward lean give the run an anticipation.
                _hero.Scale = new Vector2(1.0f + Mathf.Sin(action * Mathf.Pi) * 0.05f, 1.0f - Mathf.Sin(action * Mathf.Pi) * 0.09f);
                position.X = Mathf.Lerp(530f, 570f, action);
            }
            else if (action < 4.0f)
            {
                position.X = Mathf.Lerp(570f, 690f, (action - 1.0f) / 3.0f);
            }
            else if (action < 6.8f)
            {
                row = 2;
                float jump = (action - 4.0f) / 2.8f;
                position = new Vector2(Mathf.Lerp(690f, 1120f, jump), 765 - Mathf.Sin(jump * Mathf.Pi) * 225);
            }
            else if (action < 7.6f)
            {
                row = 0;
                position.X = 1120;
                float weight = Mathf.Sin((action - 6.8f) / 0.8f * Mathf.Pi);
                _hero.Scale = new Vector2(1.0f + weight * 0.12f, 1.0f - weight * 0.16f);
                _camera.Offset = new Vector2(0, weight * 5);
            }
            else if (action < 9.2f)
            {
                row = 3;
                position.X = Mathf.Lerp(1120f, 1520f, Mathf.SmoothStep(0f, 1f, (action - 7.6f) / 1.6f));
            }
            else
            {
                row = 0;
                position.X = 1520;
            }
            _hero.Position = position;
            _ghost.Position = position - new Vector2(100, 0);
            _ghost.Frame = row * 8 + frame;
            _ghost.Modulate = new Color(0.25f, 0.85f, 1.0f, 0.22f);
        }
        _camera.Zoom *= GetViewportRect().Size / new Vector2(1920, 1080);
        _hero.Frame = row * 8 + frame;
        // Three scene layers keep camera travel readable at different depths.
        SetX("FarCity", -300 - Mathf.PosMod(t * 3.0f, 80.0f));
        SetX("MidCity", -300 - Mathf.PosMod(t * 7.0f, 100.0f));
        SetX("CityLights", GetNode<Node2D>("MidCity").Position.X);
        Color modulate = _transmission.Modulate;
        modulate.A = Mathf.SmoothStep(32.0f, 33.0f, t);
        _transmission.Modulate = modulate;
        _portrait.Scale = Vector2.One * (0.62f + Mathf.Sin(t * 1.8f) * 0.006f);
        _effects.QueueRedraw();
    }

    /// <summary>Moves a child layer horizontally.</summary>
    private void SetX(string name, float x)
    {
        var node = GetNode<Node2D>(name);
        node.Position = new Vector2(x, node.Position.Y);
    }

    /// <summary>Rain, drone sweeps, transit, sparks and communication graphics, all computed from the time.</summary>
    private void DrawEffects()
    {
        float t = (float)Seconds;
        // Analytic rain at three depths: seeking never resets an emitter.
        for (int depth = 0; depth < 3; depth++)
        {
            for (int index = 0; index < 70; index++)
            {
                float x = Mathf.PosMod(index * 173.7f + depth * 63 - t * (65 + depth * 25), 2600.0f) - 350;
                float y = Mathf.PosMod(index * 97.3f + t * (280 + depth * 170), 1300.0f) - 100;
                _effects.DrawLine(new Vector2(x, y), new Vector2(x - 5 - depth * 3, y + 14 + depth * 8), new Color(0.36f, 0.66f, 0.78f, 0.10f + depth * 0.07f), 1 + depth * 0.4f);
            }
        }
        var droneArt = GetNodeOrNull<Sprite2D>("Drone")?.Texture;
        var droneLights = GetNodeOrNull<Sprite2D>("DroneLights")?.Texture;
        for (int index = 0; index < 3; index++)
        {
            var drone = new Vector2(300 + index * 570 + Mathf.Sin(t * 0.27f + index) * 140, 190 + index * 58 + Mathf.Sin(t * 0.9f + index) * 12);
            float aim = Mathf.Sin(t * 0.5f + index) * 180;
            _effects.DrawColoredPolygon(new[] { drone, drone + new Vector2(aim - 90, 590), drone + new Vector2(aim + 130, 590) }, new Color(0.40f, 0.75f, 0.85f, 0.055f));
            var target = new Rect2(drone - new Vector2(70, 20), new Vector2(140, 40));
            var source = new Rect2(840, 440, 240, 60);
            if (droneArt != null)
                _effects.DrawTextureRectRegion(droneArt, target, source);
            if (droneLights != null)
                _effects.DrawTextureRectRegion(droneLights, target, source);
            _effects.DrawCircle(drone + new Vector2(0, 8), 3, new Color(0.9f, 0.2f, 0.22f));
        }
        for (int index = 0; index < 8; index++)
        {
            float x = Mathf.PosMod(index * 230.0f + t * 240, 2300.0f) - 200;
            _effects.DrawLine(new Vector2(x, 875), new Vector2(x + 45, 871), new Color(0.16f, 0.76f, 0.85f, 0.6f), 3);
        }
        if (t >= 20.0f && t < 32.0f)
        {
            float scan = 1390 + Mathf.Sin(t * 0.7f) * 90;
            _effects.DrawColoredPolygon(new[] { new Vector2(scan, 250), new Vector2(scan - 60, 760), new Vector2(scan + 90, 760) }, new Color(0.95f, 0.16f, 0.22f, 0.13f));
            // Landing sparks spread and decay; dash streaks stay behind the operative.
            float burst = t - 26.8f;
            if (burst >= 0 && burst < 0.7f)
            {
                for (int index = 0; index < 14; index++)
                {
                    var p = new Vector2(1120 + (index - 7) * burst * 65, 765 - Mathf.Sin(burst * Mathf.Pi) * (30 + index * 8));
                    _effects.DrawLine(p, p + new Vector2(8, 5), new Color(1f, 0.68f, 0.3f, 1.0f - burst / 0.7f), 2);
                }
            }
            if (t >= 27.8f && t < 29.3f)
            {
                for (int index = 0; index < 5; index++)
                    _effects.DrawLine(_hero.Position + new Vector2(-250, -80 - index * 24), _hero.Position + new Vector2(-70, -90 - index * 24), new Color(0.3f, 0.85f, 1f, 0.5f), 3);
            }
        }
        if (t > 17.2f && t < 17.7f)
        {
            Vector2 blade = _hero.Position + new Vector2(155, -220);
            _effects.DrawLine(blade - new Vector2(26, 0), blade + new Vector2(26, 0), new Color(0.9f, 1f, 1f), 2);
            _effects.DrawLine(blade - new Vector2(0, 18), blade + new Vector2(0, 18), new Color(0.9f, 1f, 1f), 2);
        }
        if (t >= 32)
        {
            float assembly = Mathf.SmoothStep(32.0f, 34.0f, t);
            _effects.DrawRect(new Rect2(240, 180, 1440 * assembly, 650), new Color(0.015f, 0.045f, 0.075f, 0.96f));
            _effects.DrawArc(new Vector2(1270, 465), 255, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * assembly, 100, Cyan, 2, true);
            for (int index = 0; index < 22; index++)
            {
                float y = 230 + index * 25;
                _effects.DrawLine(new Vector2(280, y), new Vector2(280 + (140 + index % 5 * 45) * assembly, y), new Color(0.1f, 0.48f, 0.58f, 0.35f), 2);
            }
        }
    }
}
