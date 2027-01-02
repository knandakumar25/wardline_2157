using Godot;

namespace Wardline;

/// <summary>Loads a character at human height: the game's own hero models, or a Kenney Mini Character.</summary>
public static class CharacterModel
{
    /// <summary>The models are 0.67 units tall; this makes them about 1.8 metres.</summary>
    private const float Scale = 2.7f;

    /// <summary>
    /// Kaito's own model, built by tools/art/blender/kaito.py. It is already full size and carries its own
    /// blade, with the same animation names as the Kenney characters.
    /// </summary>
    public const string Kaito = "kaito";

    /// <summary>How far Kaito's dark outline stands off the surface, in metres.</summary>
    private const float OutlineWidth = 0.012f;

    /// <summary>Kaito is drawn a little over life size so that he reads from the overhead camera.</summary>
    private const float KaitoScale = 1.15f;

    /// <summary>A cyan light added where a surface turns away from the camera, so the edges stand out at night.</summary>
    private const string RimShader = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never;
        uniform vec3 colour : source_color = vec3(0.1, 0.85, 1.0);
        void fragment() {
            ALBEDO = colour;
            ALPHA = smoothstep(0.7, 0.9, 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0)) * 0.55;
        }
        """;

    /// <summary>
    /// Gives a model the anime look: banded toon lighting without highlights, a dark outline drawn as a
    /// slightly larger copy showing only its back faces, and a cyan edge light. The dark armour is lifted
    /// towards grey and the cyan strips glow harder; the face keeps its own colours and gets a faint
    /// glow so it stays readable. The imported materials are copied, not changed.
    /// </summary>
    private static void CelShade(Node3D model)
    {
        var outline = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.02f, 0.02f, 0.04f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Front,
            Grow = true,
            GrowAmount = OutlineWidth,
        };
        outline.NextPass = new ShaderMaterial { Shader = new Shader { Code = RimShader } };
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var mesh = (MeshInstance3D)node;
            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                if (mesh.Mesh.SurfaceGetMaterial(surface) is not StandardMaterial3D source)
                    continue;
                var toon = (StandardMaterial3D)source.Duplicate();
                toon.DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon;
                toon.SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled;
                toon.Metallic = 0;
                toon.NextPass = outline;
                if (source.ResourceName == "body")
                {
                    // Above 1 brightens the texture; slightly warm, because the night lighting is already blue.
                    toon.AlbedoColor = new Color(1.6f, 1.5f, 1.45f);
                    toon.EmissionEnergyMultiplier = source.EmissionEnergyMultiplier * 3;
                }
                else if (source.ResourceName == "face")
                {
                    toon.EmissionEnabled = true;
                    toon.Emission = Colors.Black;
                    toon.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Add;
                    toon.EmissionTexture = source.AlbedoTexture;
                    toon.EmissionEnergyMultiplier = 0.3f;
                }
                mesh.SetSurfaceOverrideMaterial(surface, toon);
            }
        }
    }

    /// <summary>The scene file of a character name.</summary>
    public static string PathOf(string name) => name == Kaito
        ? "res://assets/3d/wardline/heroes/kaito.glb"
        : $"res://assets/3d/kenney/mini_characters/{name}.glb";

    /// <summary>Adds the named character under a node and returns its animation player, loops set.</summary>
    public static AnimationPlayer Add(Node3D parent, string name)
    {
        var model = GD.Load<PackedScene>(PathOf(name)).Instantiate<Node3D>();
        model.Scale = Vector3.One * (name == Kaito ? KaitoScale : Scale);
        parent.AddChild(model);
        if (name == Kaito)
            CelShade(model);
        var animation = (AnimationPlayer)model.FindChildren("*", nameof(AnimationPlayer), true, false)[0];
        foreach (string loop in new[] { "idle", "walk", "sprint" })
            animation.GetAnimation(loop).LoopMode = Animation.LoopModeEnum.Linear;
        return animation;
    }
}
