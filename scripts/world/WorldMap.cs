using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>Something on the map that can be chosen. Color is set when the map would not otherwise mark it.</summary>
public sealed record MapPlace(string Name, WorldPoint Position, Station Station = null, Color? Color = null);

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

    private const float HoverPixels = 18f, PointerSpeed = 600f;

    private bool _drag;

    /// <summary>The pointer's offset from the middle of the map.</summary>
    private Vector2 _pointer;

    /// <summary>The city drawn.</summary>
    private WorldDefinition City => World?.Definition ?? WorldCatalog.Definition;

    /// <summary>Middle of the surface.</summary>
    private WorldPoint Middle => new(City.Size / 2.0, City.Size / 2.0);

    /// <summary>Metres to pixels; underground layers frame their two-kilometre network.</summary>
    private double MapScale() =>
        Mini ? 0.25 : Math.Min(Size.X, Size.Y) / (Layer == 0 ? (double)City.PlaySize : 2400.0) * Zoom;

    /// <summary>A layer's elevator point.</summary>
    private WorldPoint ElevatorPoint(int layer) => City.Elevators[layer - 1].WithLayer(layer);

    /// <summary>Zooms within limits, keeping what is under the pointer where it is.</summary>
    public void ChangeZoom(float factor)
    {
        WorldPoint under = Logical(Cursor);
        Zoom = Mathf.Clamp(Zoom * factor, 0.75f, 128f);
        double scale = MapScale();
        if (scale > 0)
            Center = new WorldPoint(under.X - _pointer.X / scale, under.Y - _pointer.Y / scale, Layer);
        QueueRedraw();
    }

    /// <summary>Opens close around the player, where neighbouring places are apart, pointer on the player.</summary>
    public void OpenAround(WorldPoint player)
    {
        SelectLayer(player.Layer);
        if (player.Layer == 0)
        {
            // The same ground on screen in a small city as in Los Angeles.
            Zoom = 64f * City.PlaySize / 128000f;
            Center = player;
        }
    }

    /// <summary>Everything that can be chosen, set by the world.</summary>
    public IReadOnlyList<MapPlace> Places = Array.Empty<MapPlace>();

    /// <summary>The pointer, in control pixels.</summary>
    public Vector2 Cursor => Size / 2f + _pointer;

    /// <summary>The closest place under the pointer, or null. Far out, stations are not drawn or chosen.</summary>
    public MapPlace Hovered
    {
        get
        {
            MapPlace best = null;
            float closest = HoverPixels;
            foreach (MapPlace place in Places)
            {
                if (place.Position.Layer != Layer || (place.Station != null && Layer == 0 && Zoom < 2f))
                    continue;
                float away = MapPoint(place.Position).DistanceTo(Cursor);
                if (away < closest)
                    (best, closest) = (place, away);
            }
            return best;
        }
    }

    /// <summary>Moves the pointer by pixels; at an edge the map scrolls instead.</summary>
    public void MovePointer(Vector2 by)
    {
        Vector2 wanted = _pointer + by;
        Vector2 limit = (Size / 2f - Vector2.One * 40f).Max(Vector2.Zero);
        _pointer = wanted.Clamp(-limit, limit);
        Vector2 over = wanted - _pointer;
        double scale = MapScale();
        if (over != Vector2.Zero && scale > 0)
            Center = new WorldPoint(Center.X + over.X / scale, Center.Y + over.Y / scale, Center.Layer);
        QueueRedraw();
    }

    /// <summary>Puts the pointer over a point of the world.</summary>
    public void PointAt(WorldPoint p)
    {
        Center = p;
        _pointer = Vector2.Zero;
        QueueRedraw();
    }

    /// <summary>Chooses what the pointer is over: a place, or else that spot of ground.</summary>
    public void Choose() => World.ChoosePlace(Hovered, Logical(Cursor));

    /// <summary>Switches the visible layer.</summary>
    public void SelectLayer(int layer)
    {
        Layer = layer;
        Zoom = 1f;
        _pointer = Vector2.Zero;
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
        if (scale <= 0)
            return Center;
        return new WorldPoint(Center.X + (p.X - Size.X / 2f) / scale, Center.Y + (p.Y - Size.Y / 2f) / scale, Layer);
    }

    /// <summary>Follows the player (minimap), or moves the pointer while the map itself has focus.</summary>
    public override void _Process(double delta)
    {
        if (World == null || !IsVisibleInTree())
            return;
        if (Mini)
        {
            Center = World.PositionMetres;
            Layer = Center.Layer;
            QueueRedraw();
            return;
        }
        // While a button has focus the same stick moves between buttons, so nothing moves here.
        if (HasFocus())
            MovePointer(Input.GetVector("world_left", "world_right", "world_up", "world_down") * PointerSpeed * (float)delta);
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
            // A map with no size yet has no scale, and the lines to draw would be endless.
            if (scale > 0 && (Mini || Zoom >= 16f))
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
                foreach (Station station in city.Stations.Where(s => city.Playable(s.Position)))
                    Marker(station.Position, new Color("58dfe5"), 4f);
            }
            foreach (Landmark landmark in city.Landmarks)
            {
                Marker(landmark.Position, new Color("e9be78"), 3f);
                if (!Mini && Zoom >= 8f)
                    DrawString(font, MapPoint(landmark.Position) + new Vector2(8, -8), WorldText.GetText(landmark.Name), HorizontalAlignment.Left, -1, 13);
            }
        }
        foreach (Venue venue in VenueCatalog.In(city.Id))
        {
            if (venue.Door.Layer != Layer)
                continue;
            Marker(venue.Door, venue.Accent, 7f);
            if (!Mini && Zoom >= 32f)
                DrawString(font, MapPoint(venue.Door) + new Vector2(10, 5), WorldText.GetText(venue.Name), HorizontalAlignment.Left, -1, 14, venue.Accent);
        }
        if (Layer == 0 && city.PlayMax > city.PlayMin)
            ShadeOutside(city);
        foreach (MapPlace place in Places)
        {
            if (place.Color is { } shade && place.Position.Layer == Layer)
                Marker(place.Position, shade, 4f);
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
            DrawPointer(font);
        DrawRect(new Rect2(Vector2.One, Size - Vector2.One * 2f), new Color("458995"), false, 2f);
    }

    /// <summary>Draws a marker only when on screen.</summary>
    private void Marker(WorldPoint p, Color color, float radius)
    {
        Vector2 at = MapPoint(p);
        if (new Rect2(Vector2.Zero, Size).HasPoint(at))
            DrawCircle(at, radius, color);
    }

    /// <summary>Darkens the ground the player cannot reach and outlines what they can.</summary>
    private void ShadeOutside(WorldDefinition city)
    {
        Vector2 from = MapPoint(new WorldPoint(city.PlayMin, city.PlayMin));
        Vector2 to = MapPoint(new WorldPoint(city.PlayMax, city.PlayMax));
        var dark = new Color("060a10");
        DrawRect(new Rect2(0, 0, Size.X, Math.Max(0, from.Y)), dark);
        DrawRect(new Rect2(0, to.Y, Size.X, Math.Max(0, Size.Y - to.Y)), dark);
        DrawRect(new Rect2(0, from.Y, Math.Max(0, from.X), to.Y - from.Y), dark);
        DrawRect(new Rect2(to.X, from.Y, Math.Max(0, Size.X - to.X), to.Y - from.Y), dark);
        DrawRect(new Rect2(from, to - from), new Color("d6455a"), false, 2f);
    }

    /// <summary>The pointer, with the name of the place under it.</summary>
    private void DrawPointer(Font font)
    {
        Vector2 at = Cursor;
        MapPlace place = Hovered;
        Color colour = place == null ? Colors.White : Colors.Gold;
        DrawArc(at, 12f, 0, Mathf.Tau, 24, colour, 2f, true);
        DrawLine(at - new Vector2(18, 0), at - new Vector2(6, 0), colour, 2f);
        DrawLine(at + new Vector2(6, 0), at + new Vector2(18, 0), colour, 2f);
        DrawLine(at - new Vector2(0, 18), at - new Vector2(0, 6), colour, 2f);
        DrawLine(at + new Vector2(0, 6), at + new Vector2(0, 18), colour, 2f);
        if (place == null)
            return;
        Vector2 size = font.GetStringSize(place.Name, HorizontalAlignment.Left, -1, 20);
        var text = new Vector2(Mathf.Clamp(at.X - size.X / 2f, 8f, Math.Max(8f, Size.X - size.X - 8f)), at.Y > 70f ? at.Y - 28f : at.Y + 46f);
        DrawRect(new Rect2(text + new Vector2(-6, -22), new Vector2(size.X + 12, 30)), new Color("08111c"));
        DrawString(font, text, place.Name, HorizontalAlignment.Left, -1, 20, Colors.Gold);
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

    /// <summary>The mouse points; wheel zooms, right-drag pans, left click (or a tap) chooses.</summary>
    public override void _GuiInput(InputEvent input)
    {
        if (Mini)
            return;
        if (input is InputEventMouseButton mouse)
        {
            _pointer = mouse.Position - Size / 2f;
            if (mouse.ButtonIndex == MouseButton.WheelUp && mouse.Pressed)
                ChangeZoom(1.3f);
            if (mouse.ButtonIndex == MouseButton.WheelDown && mouse.Pressed)
                ChangeZoom(1f / 1.3f);
            if (mouse.ButtonIndex == MouseButton.Right)
                _drag = mouse.Pressed;
            if (mouse.ButtonIndex == MouseButton.Left && mouse.Pressed)
            {
                GrabFocus();
                Choose();
            }
            AcceptEvent();
        }
        if (input is InputEventMouseMotion move && !_drag)
            _pointer = move.Position - Size / 2f;
        else if (input is InputEventMouseMotion drag && _drag)
        {
            double scale = MapScale();
            Center = new WorldPoint(Center.X - drag.Relative.X / scale, Center.Y - drag.Relative.Y / scale, Center.Layer);
            AcceptEvent();
        }
    }
}
