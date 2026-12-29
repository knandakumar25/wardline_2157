using System.Linq;
using Godot;

namespace Wardline;

/// <summary>Loads kit models and stands them on the ground, for venue interiors and exteriors.</summary>
public static class VenueModels
{
    /// <summary>
    /// A model turned by degrees, its footprint centred on at and its lowest point at height lift.
    /// size is a scale factor, or with fit the longest horizontal side in metres. footprint is the ground
    /// it covers.
    /// </summary>
    public static Node3D Add(Node3D parent, string model, Vector3 at, float size, float degrees, bool fit, out Rect2 footprint)
    {
        var node = GD.Load<PackedScene>($"res://assets/3d/kenney/{model}.glb").Instantiate<Node3D>();
        var turned = new Node3D { RotationDegrees = new Vector3(0, degrees, 0) };
        turned.AddChild(node);
        Aabb bounds = default;
        bool first = true;
        foreach (MeshInstance3D mesh in node.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>()
                     .Prepend(node as MeshInstance3D).Where(m => m != null))
        {
            Transform3D local = Transform3D.Identity;
            for (Node3D part = mesh; part != turned; part = part.GetParent<Node3D>())
                local = part.Transform * local;
            Aabb box = turned.Transform * local * mesh.GetAabb();
            bounds = first ? box : bounds.Merge(box);
            first = false;
        }
        float scale = fit ? size / Mathf.Max(bounds.Size.X, bounds.Size.Z) : size;
        turned.Scale = Vector3.One * scale;
        Vector3 centre = bounds.GetCenter() * scale;
        turned.Position = new Vector3(at.X - centre.X, at.Y - bounds.Position.Y * scale, at.Z - centre.Z);
        parent.AddChild(turned);
        footprint = new Rect2(at.X - bounds.Size.X * scale / 2, at.Z - bounds.Size.Z * scale / 2, bounds.Size.X * scale, bounds.Size.Z * scale);
        return turned;
    }
}
