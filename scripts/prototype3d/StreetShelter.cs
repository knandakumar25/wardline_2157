using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>A civilian family that walks to its shelter once its route is safe.</summary>
public partial class StreetShelter : Node3D
{
    private const float ShelterDistance = 5.5f, WalkSpeed = 1.0f;

    /// <summary>Metres walked toward the shelter.</summary>
    private float _walked;

    private readonly Node3D _family = new();
    private readonly List<AnimationPlayer> _walkers = new();
    private StandardMaterial3D _lamp;

    /// <summary>True once the family is inside.</summary>
    public bool Arrived { get; private set; }

    /// <summary>Builds the family and the shelter with its status lamp.</summary>
    public override void _Ready()
    {
        AddChild(_family);
        string[] people = { "character-female-a", "character-male-b", "character-female-c" };
        for (int i = 0; i < people.Length; i++)
        {
            var person = new Node3D { Position = new Vector3(-i * 0.8f, 0, i % 2 * 0.6f), Rotation = new Vector3(0, Mathf.Pi / 2, 0), Scale = Vector3.One * 0.85f };
            _family.AddChild(person);
            _walkers.Add(CharacterModel.Add(person, people[i]));
            _walkers[i].Play("idle");
        }
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.4f, 2.4f, 1.6f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.14f, 0.24f, 0.32f) }, Position = new Vector3(ShelterDistance, 1.2f, -1.0f) });
        _lamp = NeonCity.Glow(new Color(1.0f, 0.75f, 0.35f));
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.25f, Height = 0.5f }, MaterialOverride = _lamp, Position = new Vector3(ShelterDistance, 2.8f, -1.0f) });
    }

    /// <summary>Metres the family has walked.</summary>
    public float Walked => _walked;

    /// <summary>Online, in a game: the family where the server has it.</summary>
    public void Show(float walked, bool arrived)
    {
        if (walked > _walked && !arrived)
            foreach (AnimationPlayer walker in _walkers)
                if (walker.CurrentAnimation != "walk")
                    walker.Play("walk");
        _walked = walked;
        _family.Position = new Vector3(Mathf.Min(_walked, ShelterDistance), 0, 0);
        if (arrived && !Arrived)
        {
            Arrived = true;
            _family.Visible = false;
            _lamp.AlbedoColor = _lamp.Emission = new Color(0.45f, 1.0f, 0.7f);
        }
    }

    /// <summary>Walks the family on; true on the step they arrive.</summary>
    public bool Walk(float delta)
    {
        if (Arrived)
            return false;
        foreach (AnimationPlayer walker in _walkers)
            if (walker.CurrentAnimation != "walk")
                walker.Play("walk");
        _walked += WalkSpeed * delta;
        _family.Position = new Vector3(Mathf.Min(_walked, ShelterDistance), 0, 0);
        if (_walked < ShelterDistance)
            return false;
        Arrived = true;
        _family.Visible = false;
        _lamp.AlbedoColor = _lamp.Emission = new Color(0.45f, 1.0f, 0.7f);
        return true;
    }
}
