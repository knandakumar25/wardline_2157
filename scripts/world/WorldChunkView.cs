using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>A chunk on screen: terrain, foot-based solid props and fading roofs.</summary>
public partial class WorldChunkView : Node2D
{
    private WorldChunkData _data;
    private readonly List<Sprite2D> _roofs = new();
    private Color _ground;
    private Color _route;
    private WorldDefinition _world;

    /// <summary>The payload shown.</summary>
    public WorldChunkData Data => _data;

    /// <summary>The city the chunk belongs to.</summary>
    public WorldDefinition City => _world;

    /// <summary>The colour of a terrain cell: ground, route, water or outside.</summary>
    public Color CellColour(int cell) => cell switch { 1 => _route, 2 => new Color("17384e"), 3 => new Color("0b1320"), _ => _ground };

    /// <summary>Applies one worker payload.</summary>
    public void Initialize(WorldChunkData data, WorldDefinition world)
    {
        _data = data;
        _world = world;
        var origin = new WorldPoint(data.Address.X * 128, data.Address.Y * 128);
        _ground = data.Address.Z > 0 ? new Color("171d2b") : new Color(world.RegionAt(origin).Biome switch
        {
            "desert" => "4f4331",
            "forest" => "18392f",
            "highland" => "34443b",
            "mountain" => "3e4654",
            "wetland" => "254c45",
            "coast" => "3e585b",
            "solar" => "41463d",
            "palace" => "273a42",
            "foundry" or "rail" => "3c3038",
            _ => "202d3c",
        });
        _route = new Color(world.Urban(origin.WithLayer(data.Address.Z)) ? "465867" : "657266");
        ZIndex = -10;
        var props = new Node2D { YSortEnabled = true, ZIndex = 10 };
        AddChild(props);
        foreach (WorldProp prop in data.Props)
        {
            var body = new StaticBody2D
            {
                Position = ExplorationPlayer.Project(prop.X, prop.Y), CollisionLayer = 1, CollisionMask = 2,
            };
            props.AddChild(body);
            if (prop.Solid)
                body.AddChild(Box(ExplorationPlayer.Project(prop.Width, prop.Depth)));
            string path = $"{world.ArtFolder}module_{prop.Kind}.png";
            if (ResourceLoader.Exists(path))
            {
                var roof = new Sprite2D { Texture = GD.Load<Texture2D>(path) };
                body.AddChild(roof);
                _roofs.Add(roof);
            }
        }
        // Water and outer bounds use the cells drawn below; routes through water are bridge decks.
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                if (data.Terrain[y * 16 + x] < 2)
                    continue;
                var body = new StaticBody2D
                {
                    Position = ExplorationPlayer.Project(x * 8 + 4, y * 8 + 4), CollisionLayer = 1, CollisionMask = 2,
                };
                body.AddChild(Box(ExplorationPlayer.Project(8, 8)));
                AddChild(body);
            }
        }
        QueueRedraw();
    }

    /// <summary>A rectangle collision shape.</summary>
    public static CollisionShape2D Box(Vector2 size) => new() { Shape = new RectangleShape2D { Size = size } };

    /// <summary>Draws the cells, path trim and the rail corridor.</summary>
    public override void _Draw()
    {
        if (_data == null)
            return;
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                int cell = _data.Terrain[y * 16 + x];
                var rect = new Rect2(ExplorationPlayer.Project(x * 8, y * 8), ExplorationPlayer.Project(8, 8));
                DrawRect(rect, CellColour(cell));
                if (cell == 1)
                    DrawLine(rect.Position, rect.Position + new Vector2(rect.Size.X, 0), new Color(0.4f, 0.7f, 0.75f, 0.2f), 1f);
                else if (cell == 0 && WorldGeneration.HashCell(_data.Address.X * 16 + x, _data.Address.Y * 16 + y, 0) % 3 == 0)
                    DrawLine(rect.Position + new Vector2(12, 13), rect.Position + new Vector2(17, 13), new Color(0.5f, 0.65f, 0.65f, 0.12f), 1f);
            }
        }
        // The rail is physical geography shared with the map; a city without one has a negative RailY.
        double railY = _world.RailY >= 0.0 ? _world.RailY - _data.Address.Y * 128 : double.NegativeInfinity;
        if (_data.Address.Z == 0 && railY >= 0.0 && railY < 128.0)
        {
            for (int x = 0; x < 128; x += 4)
                DrawLine(ExplorationPlayer.Project(x, railY - 2), ExplorationPlayer.Project(x, railY + 2), new Color("866d52"), 3f);
            foreach (double offset in new[] { -1.2, 1.2 })
                DrawLine(ExplorationPlayer.Project(0, railY + offset), ExplorationPlayer.Project(128, railY + offset), new Color("b0b8bd"), 2f);
        }
    }

    /// <summary>Fades upper sprites near the player's feet.</summary>
    public void UpdateRoofs(Vector2 player)
    {
        foreach (Sprite2D roof in _roofs)
        {
            Vector2 relative = player - roof.GlobalPosition;
            float target = Mathf.Abs(relative.X) < 130f && relative.Y < 40f && relative.Y > -170f ? 0.3f : 1f;
            roof.Modulate = new Color(1f, 1f, 1f, Mathf.Lerp(roof.Modulate.A, target, 0.18f));
        }
    }
}
