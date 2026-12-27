using Godot;

namespace Wardline;

/// <summary>Shared building pieces for the 3D scenes: kit models, neon light, signs and one-shot sounds.</summary>
public static class NeonCity
{
    private const string Kit = "res://assets/3d/kenney/";

    /// <summary>Metres per Kenney city unit.</summary>
    public const float Tile = 8.0f;

    /// <summary>A self-lit material in one colour.</summary>
    public static StandardMaterial3D Glow(Color colour) => new()
    {
        AlbedoColor = colour,
        EmissionEnabled = true,
        Emission = colour,
        EmissionEnergyMultiplier = 2.0f,
    };

    /// <summary>Adds a kit model at city scale.</summary>
    public static Node3D Place(Node parent, string model, Vector3 position, float yawDegrees = 0)
    {
        var node = GD.Load<PackedScene>(Kit + model + ".glb").Instantiate<Node3D>();
        node.Position = position;
        node.RotationDegrees = new Vector3(0, yawDegrees, 0);
        node.Scale = Vector3.One * Tile;
        parent.AddChild(node);
        return node;
    }

    /// <summary>A glowing tube.</summary>
    public static void Strip(Node parent, Vector3 position, Vector3 size, Color colour) =>
        parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = Glow(colour), Position = position });

    /// <summary>A standing neon sign that always faces the camera's side of the street.</summary>
    public static Label3D Sign(Node parent, Vector3 position, string text, Color colour)
    {
        var sign = new Label3D
        {
            Position = position,
            Text = text,
            Font = GD.Load<Font>(LocaleService.FontPath(TranslationServer.GetLocale())),
            Modulate = colour,
            OutlineModulate = new Color(colour.R * 0.25f, colour.G * 0.25f, colour.B * 0.25f),
            OutlineSize = 24,
            FontSize = 96,
            PixelSize = 0.008f,
            RotationDegrees = new Vector3(-20, 0, 0),
        };
        parent.AddChild(sign);
        return sign;
    }

    /// <summary>Plays a sound once on the effects bus and frees the player.</summary>
    public static void PlayOnce(Node parent, string path, float volumeDb)
    {
        var player = new AudioStreamPlayer { Stream = GD.Load<AudioStream>(path), VolumeDb = volumeDb };
        if (AudioServer.GetBusIndex("SFX") >= 0)
            player.Bus = "SFX";
        parent.AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    /// <summary>A dim night with a cool moon and glow, so the neon stands out.</summary>
    public static void Night(Node parent)
    {
        parent.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-55, -35, 0),
            LightColor = new Color(0.65f, 0.7f, 1.0f),
            LightEnergy = 0.45f,
            ShadowEnabled = true,
        });
        parent.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = Nature.MakeSky(),
                // The sky is only a backdrop: light and reflections stay as set here.
                ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
                FogSkyAffect = 0.15f,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.45f, 0.45f, 0.75f),
                AmbientLightEnergy = 0.3f,
                GlowEnabled = true,
                GlowIntensity = 0.9f,
                GlowBloom = 0.1f,
                FogEnabled = true,
                FogLightColor = new Color(0.12f, 0.05f, 0.2f),
                FogDensity = 0.006f,
            },
        });
    }
}
