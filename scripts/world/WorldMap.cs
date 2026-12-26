using System;
using Godot;

namespace Wardline;

/// <summary>
/// Vector map drawn from the playable geography; the minimap and full map share one projection.
/// </summary>
public partial class WorldMap : Control
{
    /// <summary>The open-world scene.</summary>
    public NeoKyotoWorld World { get; set; }

    /// <summary>True for the minimap.</summary>
    public bool Mini { get; set; }

    /// <summary>View state.</summary>
    public int Layer;

    /// <summary>View zoom.</summary>
    public float Zoom = 1f;

    /// <summary>Map centre in metres.</summary>
    public WorldPoint Center = new(64000, 64000);

    private bool _drag;

    /// <summary>The city drawn.</summary>
    private WorldDefinition City => World?.Definition ?? WorldCatalog.Definition;

    /// <summary>Middle of the surface.</summary>
    private WorldPoint Middle => new(City.Size / 2.0, City.Size / 2.0);

    /// <summary>Metres to pixels; underground layers frame their two-kilometre network.</summary>
    private double MapScale() =>
        Mini ? 0.25 : Math.Min(Size.X, Size.Y) / (Layer == 0 ? (double)City.Size : 2400.0) * Zoom;

    /// <summary>A layer's elevator point.</summary>
    private WorldPoint ElevatorPoint(int layer) => City.Elevators[layer - 1].WithLayer(layer);

    /// <summary>Centres on a marker.</summary>
    public void FocusPoint(WorldPoint p)
    {
        if (Layer != p.Layer)
            Zoom = 1f;
        Layer = p.Layer;
        // At regional zoom keep everything framed.
        Center = Zoom <= 1f ? (Layer == 0 ? Middle : ElevatorPoint(Layer)) : p;
        QueueRedraw();
    }

    /// <summary>Zooms within limits.</summary>
    public void ChangeZoom(float factor)
    {
        Zoom = Mathf.Clamp(Zoom * factor, 0.75f, 128f);
        QueueRedraw();
    }

    /// <summary>Switches the visible layer.</summary>
    public void SelectLayer(int layer)
    {
        Layer = layer;
        Zoom = 1f;
        Center = layer == 0 ? Middle : ElevatorPoint(layer);
        QueueRedraw();
    }

    /// <summary>Frames the whole surface after arriving in a city.</summary>
    public void ResetView() => SelectLayer(0);

    /// <summary>Metres to control pixels.</summary>
    private Vector2 MapPoint(WorldPoint p)
    {
        double scale = MapScale();
        return Size / 2f + new Vector2((float)((p.X - Center.X) * scale), (float)((p.Y - Center.Y) * scale));
    }

    /// <summary>Pixels back to metres.</summary>
    private WorldPoint Logical(Vector2 p)
    {
        double scale = MapScale();
        return new WorldPoint(Center.X + (p.X - Size.X / 2f) / scale, Center.Y + (p.Y - Size.Y / 2f) / scale, Layer);
    }

    /// <summary>Follows the player (minimap) or pans with movement actions.</summary>
    public override void _Process(double delta)
    {
        if (World == null || !IsVisibleInTree())
            return;
        if (Mini)
        {
            Center = World.PositionMetres;
            Layer = Center.Layer;
        }
        else
        {
            Vector2 direction = Input.GetVector("world_left", "world_right", "world_up", "world_down");
            double scale = MapScale();
            Center = new WorldPoint(Center.X + direction.X * delta * 400.0 / scale, Center.Y + direction.Y * delta * 400.0 / scale, Center.Layer);
        }
        QueueRedraw();
    }

    /// <summary>Regions, roads, water, rail, destinations, locks and the waypoint.</summary>
    public override void _Draw()
    {
        if (World == null)
            return;
        WorldDefinition city = City;
        double scale = MapScale();
        var water = new Color("24657c");
        var grid = new Color("3d5262");
        Font font = ThemeDB.FallbackFont;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("0b1523"));
        ClipContents = true;
        double RegionX(int id) => id % city.RegionColumns * (double)city.RegionSize;
        double RegionY(int id) => id / city.RegionColumns * (double)city.RegionSize;
        if (Layer == 0)
        {
            foreach (Region region in city.Regions)
            {
                var rect = new Rect2(MapPoint(new WorldPoint(RegionX(region.Id), RegionY(region.Id))), Vector2.One * (float)(city.RegionSize * scale));
                var color = new Color(region.Biome switch
                {
                    "highland" or "forest" or "solar" or "wetland" => "1c403b",
                    "mountain" => "354151",
                    _ => "213349",
                });
                DrawRect(rect, color);
                DrawRect(rect, new Color("53717b"), false, 1f);
            }
            var road = new Color("426678");
            for (int i = 0; i < city.Size / WorldDefinition.ArterialSpacing; i++)
            {
                double at = WorldDefinition.ArterialOffset + i * (double)WorldDefinition.ArterialSpacing;
                DrawLine(MapPoint(new WorldPoint(at, 0)), MapPoint(new WorldPoint(at, city.Size)), road, Mini ? 2f : 1f);
                DrawLine(MapPoint(new WorldPoint(0, at)), MapPoint(new WorldPoint(city.Size, at)), road, Mini ? 2f : 1f);
            }
            for (int i = 1; i < city.River.Count; i++)
                DrawLine(MapPoint(city.River[i - 1]), MapPoint(city.River[i]), water, (float)Math.Max(2.0, city.RiverHalfWidth * 2.0 * scale));
            // Lake and coast footprints match the water rule.
            if (!Mini)
            {
                foreach (LakeFootprint lake in city.Lakes)
                    DrawEllipse(MapPoint(new WorldPoint(lake.CenterX, lake.CenterY)), new Vector2((float)(lake.RadiusX * scale), (float)(lake.RadiusY * scale)), water);
            }
            foreach (SeaEdge edge in city.SeaEdges)
            {
                float depth = (float)(edge.Depth * scale), full = (float)(city.Size * scale);
                WorldPoint start = edge.Side switch
                {
                    SeaSide.South => new WorldPoint(0, city.Size - edge.Depth),
                    SeaSide.East => new WorldPoint(city.Size - edge.Depth, 0),
                    _ => new WorldPoint(0, 0),
                };
                bool horizontal = edge.Side is SeaSide.North or SeaSide.South;
                DrawRect(new Rect2(MapPoint(start), horizontal ? new Vector2(full, depth) : new Vector2(depth, full)), water);
            }
            if (city.HasCoast)
                DrawRect(new Rect2(MapPoint(new WorldPoint(city.CoastStartX, 0)), new Vector2((float)((city.Size - city.CoastStartX) * scale), (float)(city.Size * scale))), water);
            if (Mini || Zoom >= 16f)
            {
                double spanX = Size.X / scale / 2.0, spanY = Size.Y / scale / 2.0;
                int startX = (int)Math.Floor((Center.X - spanX - 32.0) / 128.0), endX = (int)Math.Ceiling((Center.X + spanX - 32.0) / 128.0);
                int startY = (int)Math.Floor((Center.Y - spanY - 32.0) / 128.0), endY = (int)Math.Ceiling((Center.Y + spanY - 32.0) / 128.0);
                for (int x = startX; x <= endX; x++)
                    DrawLine(MapPoint(new WorldPoint(x * 128 + 32, Center.Y - spanY)), MapPoint(new WorldPoint(x * 128 + 32, Center.Y + spanY)), grid, 1f);
                for (int y = startY; y <= endY; y++)
                    DrawLine(MapPoint(new WorldPoint(Center.X - spanX, y * 128 + 32)), MapPoint(new WorldPoint(Center.X + spanX, y * 128 + 32)), grid, 1f);
            }
            if (city.RailY >= 0.0)
                DrawLine(MapPoint(new WorldPoint(4000, city.RailY)), MapPoint(new WorldPoint(city.Size - 4000, city.RailY)), new Color("b99060"), 2f);
            // Names last, stepped inside any sea strip.
            if (!Mini && city.RegionSize * scale > 100.0)
            {
                foreach (Region region in city.Regions)
                {
                    double west = RegionX(region.Id), north = RegionY(region.Id);
                    foreach (SeaEdge edge in city.SeaEdges)
                    {
                        if (edge.Side == SeaSide.West && west == 0.0)
                            west = edge.Depth;
                        if (edge.Side == SeaSide.North && north == 0.0)
                            north = edge.Depth;
                    }
                    DrawString(font, MapPoint(new WorldPoint(west, north)) + new Vector2(8, 24), WorldText.GetText(region.Name),
                        HorizontalAlignment.Left, -1, 14, new Color("c8e6eb"));
                }
            }
        }
        else
        {
            WorldPoint elevator = ElevatorPoint(Layer);
            var line = new Color("466275");
            DrawRect(new Rect2(MapPoint(new WorldPoint(elevator.X - 1024, elevator.Y - 1024, Layer)), Vector2.One * (float)(2048.0 * scale)), new Color("253349"));
            for (int i = -8; i <= 8; i++)
            {
                double d = i * 128.0;
                DrawLine(MapPoint(new WorldPoint(elevator.X + d, elevator.Y - 1024, Layer)), MapPoint(new WorldPoint(elevator.X + d, elevator.Y + 1024, Layer)), line, 1f);
                DrawLine(MapPoint(new WorldPoint(elevator.X - 1024, elevator.Y + d, Layer)), MapPoint(new WorldPoint(elevator.X + 1024, elevator.Y + d, Layer)), line, 1f);
            }
            DrawCircle(MapPoint(elevator), 6f, new Color("8edc9b"));
        }
        if (Layer == 0)
        {
            if (!Mini && Zoom < 2f)
            {
                int perSide = city.RegionSize / WorldDefinition.ArterialSpacing;
                foreach (Region region in city.Regions)
                {
                    var cluster = new WorldPoint(RegionX(region.Id) + city.RegionSize / 2.0, RegionY(region.Id) + city.RegionSize / 2.0);
                    DrawCircle(MapPoint(cluster), 9f, new Color("287b87"));
                    DrawString(font, MapPoint(cluster) + new Vector2(-7, 5), (perSide * perSide).ToString(), HorizontalAlignment.Left, -1, 12);
                }
            }
            else
            {
                foreach (Station station in city.Stations)
                    Marker(station.Position, new Color("58dfe5"), 4f);
            }
            foreach (Landmark landmark in city.Landmarks)
            {
                Marker(landmark.Position, new Color("e9be78"), 3f);
                if (!Mini && Zoom >= 8f)
                    DrawString(font, MapPoint(landmark.Position) + new Vector2(8, -8), WorldText.GetText(landmark.Name), HorizontalAlignment.Left, -1, 13);
            }
        }
        Marker(city.Skyport, new Color("9ad0ff"), 5f);
        foreach (Entrance entrance in city.Entrances)
        {
            if (entrance.Position.Layer != Layer)
                continue;
            var color = new Color(entrance.Mission <= World.Progress ? "f3b672" : "6b7482");
            Marker(entrance.Position, color, 6f);
            if (!Mini && Zoom >= 4f)
                DrawString(font, MapPoint(entrance.Position) + new Vector2(8, 18), entrance.Mission.ToString(), HorizontalAlignment.Left, -1, 14, color);
        }
        WorldPoint waypoint = World.State.Waypoint;
        if (waypoint != null && waypoint.Layer == Layer)
        {
            Vector2 p = MapPoint(waypoint);
            DrawLine(p - new Vector2(7, 0), p + new Vector2(7, 0), Colors.Gold, 2f);
            DrawLine(p - new Vector2(0, 7), p + new Vector2(0, 7), Colors.Gold, 2f);
        }
        if (World.PositionMetres.Layer == Layer)
            Marker(World.PositionMetres, Colors.White, 5f);
        if (!Mini)
        {
            DrawLine(Size / 2f - new Vector2(10, 0), Size / 2f + new Vector2(10, 0), Colors.White);
            DrawLine(Size / 2f - new Vector2(0, 10), Size / 2f + new Vector2(0, 10), Colors.White);
        }
        DrawRect(new Rect2(Vector2.One, Size - Vector2.One * 2f), new Color("458995"), false, 2f);
    }

    /// <summary>Draws a marker only when on screen.</summary>
    private void Marker(WorldPoint p, Color color, float radius)
    {
        Vector2 at = MapPoint(p);
        if (new Rect2(Vector2.Zero, Size).HasPoint(at))
            DrawCircle(at, radius, color);
    }

    /// <summary>A small vector ellipse.</summary>
    private void DrawEllipse(Vector2 center, Vector2 radius, Color color)
    {
        var points = new Vector2[48];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = i * Mathf.Tau / points.Length;
            points[i] = center + new Vector2(Mathf.Cos(angle) * radius.X, Mathf.Sin(angle) * radius.Y);
        }
        DrawColoredPolygon(points, color);
    }

    /// <summary>Wheel zoom, right-drag pan and left-click waypoint.</summary>
    public override void _GuiInput(InputEvent input)
    {
        if (Mini)
            return;
        if (input is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.WheelUp && mouse.Pressed)
                ChangeZoom(1.3f);
            if (mouse.ButtonIndex == MouseButton.WheelDown && mouse.Pressed)
                ChangeZoom(1f / 1.3f);
            if (mouse.ButtonIndex == MouseButton.Right)
                _drag = mouse.Pressed;
            if (mouse.ButtonIndex == MouseButton.Left && mouse.Pressed)
                World.SetWaypoint(Logical(mouse.Position));
            AcceptEvent();
        }
        if (input is InputEventMouseMotion move && _drag)
        {
            double scale = MapScale();
            Center = new WorldPoint(Center.X - move.Relative.X / scale, Center.Y - move.Relative.Y / scale, Center.Layer);
            AcceptEvent();
        }
    }

    /// <summary>Sets the crosshair destination for keyboard and pad.</summary>
    public void SetCrosshairWaypoint() => World.SetWaypoint(Logical(Size / 2f));
}
