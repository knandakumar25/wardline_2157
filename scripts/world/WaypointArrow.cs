using Godot;

namespace Wardline;

/// <summary>
/// The pointer on the street view: an arrow circling the operative towards the waypoint, with the
/// distance. It hides without a waypoint, on another layer, on arrival, indoors and behind the map.
/// </summary>
public partial class WaypointArrow : Control
{
    /// <summary>Within this many metres the player has arrived.</summary>
    public const double Arrived = 8.0;

    /// <summary>How much the camera's tilt shortens north-south distances on screen.</summary>
    private const float Foreshortening = 0.79f;

    /// <summary>The world pointed across.</summary>
    public NeoKyotoWorld World;

    private Vector2 _direction;
    private double _metres;

    /// <summary>True while there is somewhere to point.</summary>
    public bool Pointing { get; private set; }

    /// <summary>Fills the screen and lets the mouse through.</summary>
    public override void _Ready()
    {
        Name = "WaypointArrow";
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Follows the player and the waypoint.</summary>
    public override void _Process(double delta)
    {
        WorldPoint target = World?.State.Waypoint;
        Pointing = false;
        if (target != null && World.Interior == null && !World.MapOpen && target.Layer == World.PositionMetres.Layer)
        {
            WorldPoint from = World.PositionMetres;
            _metres = from.Distance(target);
            _direction = new Vector2((float)(target.X - from.X), (float)(target.Y - from.Y) * Foreshortening).Normalized();
            Pointing = _metres > Arrived;
        }
        QueueRedraw();
    }

    /// <summary>A gold arrowhead with a dark edge, and the distance beneath it.</summary>
    public override void _Draw()
    {
        if (!Pointing)
            return;
        Vector2 at = Size / 2f + _direction * Size.Y * 0.17f;
        Vector2 side = _direction.Orthogonal();
        Vector2[] head =
        {
            at + _direction * 30, at - _direction * 16 + side * 22, at - _direction * 4, at - _direction * 16 - side * 22,
        };
        DrawColoredPolygon(head, Colors.Gold);
        DrawPolyline(new[] { head[0], head[1], head[2], head[3], head[0] }, new Color("20180a"), 3f, true);
        string text = $"{_metres:0} m";
        var place = at + new Vector2(-60, 52);
        Font font = ThemeDB.FallbackFont;
        DrawStringOutline(font, place, text, HorizontalAlignment.Center, 120, 22, 6, new Color("20180a"));
        DrawString(font, place, text, HorizontalAlignment.Center, 120, 22, Colors.Gold);
    }
}
