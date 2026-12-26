using Godot;

namespace Wardline;

/// <summary>
/// Per-level scoring and the water kill-plane: the scene node named "GameManager", which is not the
/// <see cref="GameManager"/> autoload.
/// </summary>
public partial class LevelScoreManager : Node
{
    /// <summary>Score for the active level.</summary>
    [Export] public int Points { get; set; }

    private Label _pointsLabel;
    private bool _isReloading;

    /// <summary>Finds the points label (unique name %PointsLabel) and shows the score.</summary>
    public override void _Ready()
    {
        _pointsLabel = GetNodeOrNull<Label>("%PointsLabel");
        ShowPoints();
    }

    /// <summary>Stores the current points in the active session; <paramref name="levelName"/> is "level3" style.</summary>
    public void SaveScore(string levelName)
    {
        SessionManager sessions = SessionManager.Instance;
        if (sessions == null || sessions.CurrentSessionId <= 0)
            return;
        int number = levelName.StartsWith("level") && int.TryParse(levelName[5..], out int parsed) ? parsed : 1;
        sessions.UpdateSession(sessions.CurrentSessionId, number, Points, 0);
    }

    /// <summary>Adds a point and updates the label.</summary>
    public void AddPoint()
    {
        Points++;
        ShowPoints();
    }

    /// <summary>Receiver for the water hazard: reloads the scene once when a character falls in.</summary>
    public void OnWaterBodyEntered(Node2D body)
    {
        if (_isReloading || body is not CharacterBody2D)
            return;
        _isReloading = true;
        // Deferred so the tree is not changed during a physics callback.
        Callable.From(() => { GetTree().ReloadCurrentScene(); }).CallDeferred();
    }

    /// <summary>Writes the score to the label, when there is one.</summary>
    private void ShowPoints()
    {
        if (_pointsLabel != null)
            _pointsLabel.Text = $"{Tr("Points")}: {Points}";
    }
}
