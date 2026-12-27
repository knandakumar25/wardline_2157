using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// The outdoors shared by the 3D scenes: a sky with sun, moon, stars and clouds, moving water, cloud shadows,
/// rain and the plants of Kenney's Nature Kit (CC0, in <c>assets/3d/kenney/nature</c>).
/// </summary>
public static class Nature
{
    private const string Kit = "res://assets/3d/kenney/nature/";
    private static readonly Dictionary<string, (Mesh Mesh, Transform3D Local)[]> Meshes = new();

    /// <summary>Shader noise shared by the clouds, their shadows and the water.</summary>
    private const string Noise = """
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
        }
        float fbm(vec2 p) { return noise(p) * 0.55 + noise(p * 2.1) * 0.3 + noise(p * 4.3) * 0.15; }
        """;

    /// <summary>A sky that runs from night (moon and stars) at <c>day</c> 0 to day (sun) at 1, with drifting clouds.</summary>
    public static Sky MakeSky()
    {
        var shader = new Shader
        {
            Code = "shader_type sky;\nuniform float day = 0.0;\n" + Noise + """
                void sky() {
                    float up = max(EYEDIR.y, 0.0);
                    vec3 night = mix(vec3(0.16, 0.07, 0.26), vec3(0.01, 0.015, 0.07), smoothstep(0.0, 0.35, up));
                    vec3 noon = mix(vec3(0.62, 0.76, 0.93), vec3(0.16, 0.38, 0.78), smoothstep(0.0, 0.5, up));
                    vec3 colour = mix(night, noon, day);
                    // The sun or moon sits low ahead of the cameras, which look slightly down.
                    float facing = dot(EYEDIR, normalize(vec3(-0.3, 0.07, -1.0)));
                    vec3 disc = mix(vec3(0.85, 0.9, 1.0), vec3(1.0, 0.9, 0.55), day);
                    colour += disc * (smoothstep(0.99955, 0.9997, facing) + pow(max(facing, 0.0), 300.0) * 0.35);
                    float star = step(0.9965, hash(floor(EYEDIR.xy * 260.0) + floor(EYEDIR.z * 260.0)));
                    colour += vec3(star * (1.0 - day) * smoothstep(0.01, 0.08, EYEDIR.y));
                    float cloud = smoothstep(0.5, 0.78, fbm(EYEDIR.xz / (up + 0.12) * 1.3 + vec2(TIME * 0.02, 0.0)));
                    vec3 cloud_colour = mix(vec3(0.2, 0.14, 0.34), vec3(0.97, 0.98, 1.0), day);
                    COLOR = mix(colour, cloud_colour, cloud * 0.8 * smoothstep(-0.02, 0.04, EYEDIR.y));
                }
                """,
        };
        return new Sky { SkyMaterial = new ShaderMaterial { Shader = shader } };
    }

    /// <summary>Water with travelling waves that catch the light.</summary>
    public static ShaderMaterial Water() => new()
    {
        Shader = new Shader
        {
            Code = "shader_type spatial;\nvarying vec3 at;\n" + Noise + """
                void vertex() { at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
                void fragment() {
                    vec2 p = at.xz * 0.35;
                    float a = fbm(p + vec2(TIME * 0.35, TIME * 0.2));
                    float b = fbm(p * 1.7 - vec2(TIME * 0.25, TIME * 0.3));
                    ALBEDO = mix(vec3(0.015, 0.1, 0.19), vec3(0.06, 0.3, 0.42), a);
                    EMISSION = vec3(0.25, 0.55, 0.65) * smoothstep(0.66, 0.8, b) * 0.35;
                    ROUGHNESS = 0.12;
                    METALLIC = 0.2;
                    NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4((a - 0.5) * 0.6, 0.0, (b - 0.5) * 0.6, 0.0)).xyz);
                }
                """,
        },
    };

    /// <summary>A large see-through sheet that darkens the ground where a cloud passes over.</summary>
    public static MeshInstance3D CloudShadows() => new()
    {
        Mesh = new PlaneMesh { Size = new Vector2(140, 110) },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        MaterialOverride = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = "shader_type spatial;\nrender_mode unshaded, blend_mix, depth_draw_never;\nvarying vec3 at;\n" + Noise + """
                    void vertex() { at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
                    void fragment() {
                        ALBEDO = vec3(0.0, 0.0, 0.03);
                        ALPHA = smoothstep(0.52, 0.75, fbm(at.xz * 0.035 + vec2(TIME * 0.09, TIME * 0.03))) * 0.32;
                    }
                    """,
            },
        },
    };

    /// <summary>Rain falling in a box; move it above whoever is watched.</summary>
    public static CpuParticles3D Rain() => new()
    {
        Amount = 900, Lifetime = 1.0, Emitting = false, LocalCoords = false,
        EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(34, 0.5f, 30),
        Direction = new Vector3(0.1f, -1, 0), Spread = 2, Gravity = Vector3.Zero, InitialVelocityMin = 22, InitialVelocityMax = 28,
        Mesh = new BoxMesh { Size = new Vector3(0.03f, 0.8f, 0.03f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0.6f, 0.75f, 1.0f, 0.35f) } },
    };

    /// <summary>
    /// Adds many copies of the plants and rocks given, one MultiMesh per model so that a forest stays cheap.
    /// They have no collision.
    /// </summary>
    public static void Scatter(Node parent, IEnumerable<(string Model, Transform3D At)> plants)
    {
        foreach (var group in plants.GroupBy(p => p.Model))
            foreach ((Mesh mesh, Transform3D local) in Parts(group.Key))
            {
                var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = group.Count() };
                int i = 0;
                foreach (var plant in group)
                    many.SetInstanceTransform(i++, plant.At * local);
                parent.AddChild(new MultiMeshInstance3D { Multimesh = many });
            }
    }

    /// <summary>A plant's placement: where, how large and which way round.</summary>
    public static Transform3D At(Vector3 position, float size, float yaw) =>
        new(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * size), position);

    /// <summary>The meshes of a kit model and where each sits inside it, loaded once.</summary>
    private static (Mesh, Transform3D)[] Parts(string model)
    {
        if (Meshes.TryGetValue(model, out var parts))
            return parts;
        var root = GD.Load<PackedScene>(Kit + model + ".glb").Instantiate<Node3D>();
        var found = new List<(Mesh, Transform3D)>();
        foreach (MeshInstance3D part in root.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().Prepend(root as MeshInstance3D).Where(m => m != null))
        {
            Transform3D local = Transform3D.Identity;
            for (Node3D node = part; node != root; node = node.GetParent<Node3D>())
                local = node.Transform * local;
            found.Add((part.Mesh, local));
        }
        root.Free();
        return Meshes[model] = found.ToArray();
    }
}
