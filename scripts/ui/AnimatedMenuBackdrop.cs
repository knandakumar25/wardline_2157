using Godot;

namespace Wardline;

/// <summary>
/// Three layered menu illustrations composited and animated in 2D. A layer left empty is loaded from
/// assets/images/menu_backdrops/{prefix}_{base,structure,lights}.png when the file exists; a missing
/// layer is skipped and only the background and procedural motion are drawn.
/// </summary>
[Tool]
public partial class AnimatedMenuBackdrop : Control
{
    private static readonly Vector2 ArtSize = new(1920, 1080);
    private const string LayerFolder = "res://assets/images/menu_backdrops/";

    /// <summary>Which illustration set to show.</summary>
    [Export(PropertyHint.Enum, "City,Command Bay")] public int Setting { get; set; }

    /// <summary>Back layer.</summary>
    [Export] public Texture2D Foundation { get; set; }

    /// <summary>Drifting middle layer.</summary>
    [Export] public Texture2D Architecture { get; set; }

    /// <summary>Pulsing light layer.</summary>
    [Export] public Texture2D Illumination { get; set; }

    private bool _motionEnabled = true;

    /// <summary>Turns the animation on or off.</summary>
    [Export]
    public bool MotionEnabled
    {
        get => _motionEnabled;
        set
        {
            _motionEnabled = value;
            SetProcess(value);
            QueueRedraw();
        }
    }

    /// <summary>Seconds of animation shown.</summary>
    public double Elapsed { get; set; }

    /// <summary>The default file name prefix for the setting.</summary>
    public string LayerPrefix() => Setting == 0 ? "city" : "command_bay";

    /// <summary>One default layer, or null when the file is absent.</summary>
    private Texture2D LoadLayer(string suffix)
    {
        string path = $"{LayerFolder}{LayerPrefix()}_{suffix}.png";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    /// <summary>Fills empty layers and starts the animation.</summary>
    public override void _Ready()
    {
        // Skipped in the editor, so saving the scene never writes the paths back into it.
        if (!Engine.IsEditorHint())
        {
            Foundation ??= LoadLayer("base");
            Architecture ??= LoadLayer("structure");
            Illumination ??= LoadLayer("lights");
        }
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        Resized += QueueRedraw;
        SetProcess(MotionEnabled && !Engine.IsEditorHint());
        QueueRedraw();
    }

    /// <summary>Advances while visible.</summary>
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || !MotionEnabled)
            return;
        Elapsed += delta;
        QueueRedraw();
    }

    /// <summary>The middle layer's drift at a time.</summary>
    public Vector2 ParallaxAt(double seconds) =>
        new((float)(Mathf.Sin(seconds * Mathf.Tau / 24.0) * 7.0), (float)(Mathf.Sin(seconds * Mathf.Tau / 16.0) * 3.0));

    /// <summary>Layers, then the setting's procedural motion.</summary>
    public override void _Draw()
    {
        if (Size.X <= 0.0f || Size.Y <= 0.0f)
            return;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("070d17"));
        // Overscan prevents exposed edges while the architecture drifts.
        float cover = Mathf.Max(Size.X / ArtSize.X, Size.Y / ArtSize.Y) * 1.025f;
        DrawSetTransform((Size - ArtSize * cover) * 0.5f, 0.0f, Vector2.One * cover);
        float t = MotionEnabled ? (float)Elapsed : 0f;
        Vector2 drift = ParallaxAt(t);
        var bounds = new Rect2(Vector2.Zero, ArtSize);
        if (Foundation != null)
            DrawTextureRect(Foundation, bounds, false);
        bounds.Position = drift;
        if (Architecture != null)
            DrawTextureRect(Architecture, bounds, false);
        if (Illumination != null)
            DrawTextureRect(Illumination, bounds, false, new Color(1, 1, 1, 0.82f + 0.12f * Mathf.Sin(t * Mathf.Tau / 6.0f)));
        if (Setting == 0)
            DrawCityMotion(t, drift);
        else
            DrawBayMotion(t);
        DrawSetTransform(Vector2.Zero);
    }

    /// <summary>Rain, two transit lights and the scrim behind the menu text.</summary>
    private void DrawCityMotion(float t, Vector2 drift)
    {
        for (int i = 0; i < 72; i++)
        {
            float x = 630.0f + Mathf.PosMod(i * 173.0f - t * 28.0f, 1340.0f);
            float y = Mathf.PosMod(i * 113.0f + t * (110.0f + (i % 4) * 25.0f), 1130.0f) - 25.0f;
            float length = 12.0f + (i % 4) * 5.0f;
            DrawLine(new Vector2(x, y), new Vector2(x - 4, y + length), new Color(0.37f, 0.63f, 0.70f, 0.12f), 1.0f, true);
        }
        for (int i = 0; i < 2; i++)
        {
            float x = 650.0f + Mathf.PosMod(t * 48.0f + i * 635.0f, 1270.0f);
            float y = 905.0f - (x - 650.0f) * 93.0f / 1270.0f;
            for (int trail = 0; trail < 10; trail++)
            {
                Vector2 at = new Vector2(x - trail * 6.0f, y + trail * 0.44f) + drift;
                DrawLine(at, at + new Vector2(5, -0.37f), new Color(0.50f, 0.91f, 0.91f, (1.0f - trail / 10.0f) * 0.7f), 2.0f, true);
            }
        }
        for (int i = 0; i < 40; i++)
        {
            float alpha = 0.65f * Mathf.Pow(1.0f - i / 40.0f, 1.4f);
            DrawRect(new Rect2(i * 25.0f, 0, 26, 1080), new Color(0.015f, 0.025f, 0.045f, alpha));
        }
    }

    /// <summary>Rotating arcs, a slow scan and data motes.</summary>
    private void DrawBayMotion(float t)
    {
        var center = new Vector2(960, 580);
        float angle = t * Mathf.Tau / 32.0f;
        for (int i = 0; i < 3; i++)
        {
            float start = angle + i * Mathf.Tau / 3.0f;
            DrawArc(center, 391.0f, start, start + 0.36f, 28, new Color(0.18f, 0.65f, 0.72f, 0.38f), 2.0f, true);
        }
        float scan = Mathf.PosMod(t * 22.0f, 1080.0f);
        for (int i = 0; i < 10; i++)
            DrawLine(new Vector2(230, scan - i * 2), new Vector2(1690, scan - i * 2), new Color(0.20f, 0.69f, 0.74f, 0.025f * (1.0f - i / 10.0f)), 1.0f);
        foreach (float side in new[] { 58.0f, 1862.0f })
        {
            for (int i = 0; i < 7; i++)
                DrawCircle(new Vector2(side, 180.0f + Mathf.PosMod(i * 113.0f + t * 24.0f, 720.0f)), 1.6f, new Color(0.45f, 0.84f, 0.83f, 0.5f));
        }
    }
}
