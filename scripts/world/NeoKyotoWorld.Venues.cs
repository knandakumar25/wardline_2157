using System.Linq;

namespace Wardline;

/// <summary>Going into the city's buildings, using what is inside, and coming out again.</summary>
public partial class NeoKyotoWorld
{
    private VenueInterior _venue;
    private WorldView3D _view;

    /// <summary>The inside of the building the player is in, or null out in the city.</summary>
    public VenueInterior Interior => _venue;

    /// <summary>True while the full map covers the street.</summary>
    public bool MapOpen => _mapOpen;

    /// <summary>The venue whose door is in reach, or null.</summary>
    private Venue VenueAt(WorldPoint p) => VenueCatalog.In(Definition.Id).FirstOrDefault(v => v.Door.Distance(p) < 8.0);

    /// <summary>Saves the visit, then shows the inside. Doors stay shut during a pursuit.</summary>
    public void EnterVenue(Venue venue)
    {
        if (CurrentAlert == AlertState.Pursuit)
        {
            ShowToast(WorldText.GetText("Doors are locked during pursuit"));
            return;
        }
        if (_player.IsRidingBike)
            _player.ToggleBikeAt(PositionMetres);
        WorldSave snapshot = BuildSnapshot();
        snapshot.VisitedVenues = State.VisitedVenues.Duplicate();
        snapshot.VisitedVenues[venue.Id] = true;
        RunOperation(() => Commit(snapshot));
        if (_busy)
            return;
        _venue = new VenueInterior { Venue = venue };
        AddChild(_venue);
        _player.MovementEnabled = false;
        SetOutdoorsShown(false);
    }

    /// <summary>Back out of the door the player went in by.</summary>
    private void LeaveVenue()
    {
        RemoveChild(_venue);
        _venue.QueueFree();
        _venue = null;
        SetOutdoorsShown(true);
    }

    /// <summary>Hides the city's picture and its map and combat readouts while indoors.</summary>
    private void SetOutdoorsShown(bool shown)
    {
        _view.Visible = shown;
        _mini.Visible = shown;
        _combatLabel.Visible = shown;
        _questLabel.Visible = shown;
        _movementHelp.Visible = shown;
        _combatHelp.Visible = shown;
        _indoorHelp.Visible = !shown;
    }

    /// <summary>Keeps the header and hint right while indoors; the city and its clock wait.</summary>
    private void UpdateIndoors(double delta)
    {
        _venue.Paused = _conversation.IsOpen || _busy;
        _heading.Text = WorldText.GetText(_venue.Venue.Name);
        if (_toastSeconds > 0.0)
            _toastSeconds -= delta;
        VenueSpot spot = _venue.Nearest();
        string name = spot == null ? "" : WorldText.GetText(spot.Kind == SpotKind.Find ? "Look closer" : spot.Name);
        _hint.Text = _toastSeconds > 0.0 ? _toast : spot == null ? "" : $"{name} / {WorldText.GetText("Interact")}";
    }

    /// <summary>Uses the spot in reach: talk, read, pick up or leave.</summary>
    public void UseSpot()
    {
        VenueSpot spot = _venue?.Nearest();
        if (spot == null || _busy)
            return;
        if (spot.Kind == SpotKind.Exit)
        {
            LeaveVenue();
            return;
        }
        if (spot.Kind == SpotKind.Find && !State.VenueFinds.ContainsKey(_venue.Venue.Id))
        {
            WorldSave snapshot = BuildSnapshot();
            snapshot.VenueFinds = State.VenueFinds.Duplicate();
            snapshot.VenueFinds[_venue.Venue.Id] = true;
            RunOperation(() => Commit(snapshot));
        }
        _conversation.Open(spot.Name, new[] { spot.Line }, null, _ => { });
    }
}
