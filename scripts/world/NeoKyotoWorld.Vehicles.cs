using Godot;

namespace Wardline;

/// <summary>Taking, leaving and naming the cars and motorbikes of the streets.</summary>
public partial class NeoKyotoWorld
{
    /// <summary>The vehicles standing along the streets.</summary>
    public ParkedVehicles Parking { get; } = new();

    /// <summary>The roadside vehicle being ridden; null on foot or on the player's own bike.</summary>
    private ParkedVehicle _borrowed;

    /// <summary>Where a point of the city lies on the 2D world, whose origin moves with the player.</summary>
    public Vector2 CanvasOf(WorldPoint p) => ExplorationPlayer.Project(p.X - _origin.X * 128.0, p.Y - _origin.Y * 128.0);

    /// <summary>Gets out, or takes the vehicle alongside, or else brings out the player's own bike.</summary>
    public void UseVehicle()
    {
        if (_player.IsRidingBike)
        {
            LeaveVehicle();
            return;
        }
        ParkedVehicle near = Parking.Near(Definition, PositionMetres);
        _borrowed = null;
        if (near == null)
        {
            _player.ToggleBikeAt(PositionMetres);
            return;
        }
        if (!_player.Mount(near.Car, near.Paint, near.Facing, near.At))
            return;
        Parking.Take(near);
        _borrowed = near;
        _player.Position = CanvasOf(near.At);
    }

    /// <summary>Gets off; a roadside vehicle stays beside where its rider got down.</summary>
    private void LeaveVehicle()
    {
        if (_borrowed?.City == Definition.Id)
        {
            float turn = _player.Facing * Mathf.Pi / 4;
            WorldPoint p = PositionMetres;
            // A step to the rider's side, so the two do not stand in one another.
            Parking.Leave(_borrowed with { At = new WorldPoint(p.X + 1.8 * Mathf.Cos(turn), p.Y + 1.8 * Mathf.Sin(turn), 0), Facing = _player.Facing });
        }
        _borrowed = null;
        _player.ToggleBikeAt(PositionMetres);
    }

    /// <summary>Puts a returning player back in the car they saved in.</summary>
    private void RestoreCar(WorldPoint at)
    {
        if (_player.Mount(true, 1, _player.Facing, at))
            _borrowed = new ParkedVehicle(Definition.Id, at, true, 1, _player.Facing);
    }

    /// <summary>What the vehicle button would do here.</summary>
    private string VehicleHint(WorldPoint p)
    {
        if (_player.IsDriving)
            return $"{WorldText.GetText("Get out of the car")}: V";
        if (_player.IsRidingBike)
            return WorldText.GetText("Dismount bike: V");
        ParkedVehicle near = Parking.Near(Definition, p);
        return near == null ? WorldText.GetText("Electric bike: V")
            : $"{WorldText.GetText(near.Car ? "Drive the car" : "Ride the motorbike")}: V";
    }
}
