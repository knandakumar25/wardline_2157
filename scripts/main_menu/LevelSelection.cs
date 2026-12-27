using Godot;

namespace Wardline;

/// <summary>
/// The mission cards. There is no training level: abilities are taught in-mission. Picking a card marks
/// its world entrance; story introductions play when entering the terminal.
/// </summary>
public partial class LevelSelection : Control
{
    /// <summary>Locks unreached missions, adds the side missions button and focuses the first card.</summary>
    public override void _Ready()
    {
        Cutscene3D.Backdrop(this, GetNodeOrNull<Control>("DarkOverlay"), 0.2f);
        Global.Instance?.StopMenuMusic();
        UpdateLevelButtons();
        AddChild(new SideMissionsPanel());
        GetNodeOrNull<Control>("MainLayout/SectorGrid/Sector1/VBox/Level1")?.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>Greys out missions the player has not reached.</summary>
    private void UpdateLevelButtons()
    {
        int unlocked = Global.Instance?.UnlockedLevels ?? 1;
        for (int number = 1; number <= LevelCatalog.Count; number++)
        {
            if (FindLevelButton("Level" + number) is not Button button)
                continue;
            button.Disabled = number > unlocked;
            button.Modulate = button.Disabled ? new Color(0.5f, 0.5f, 0.5f, 0.6f) : new Color(1, 1, 1, 1);
        }
    }

    /// <summary>A campaign card button by name, or null.</summary>
    public Node FindLevelButton(string name) =>
        GetNodeOrNull("MainLayout/SectorGrid") is { } grid ? grid.FindChild(name, true, false) : null;

    /// <summary>Marks the mission's world entrance.</summary>
    private void StartLevel(int number)
    {
        if (number < 1 || number > LevelCatalog.Count)
        {
            GD.PrintErr($"Level {number} not defined in catalog!");
            return;
        }
        WorldNavigation.SelectEntrance(this, number);
    }

    /// <summary>Scene-connected: mission 1.</summary>
    public void _on_level_1_pressed() => StartLevel(1);

    /// <summary>Scene-connected: mission 2.</summary>
    public void _on_level_2_pressed() => StartLevel(2);

    /// <summary>Scene-connected: mission 3.</summary>
    public void _on_level_3_pressed() => StartLevel(3);

    /// <summary>Scene-connected: mission 4.</summary>
    public void _on_level_4_pressed() => StartLevel(4);

    /// <summary>Scene-connected: mission 5.</summary>
    public void _on_level_5_pressed() => StartLevel(5);

    /// <summary>Scene-connected: mission 6.</summary>
    public void _on_level_6_pressed() => StartLevel(6);

    /// <summary>Scene-connected: mission 7.</summary>
    public void _on_level_7_pressed() => StartLevel(7);

    /// <summary>Scene-connected: mission 8.</summary>
    public void _on_level_8_pressed() => StartLevel(8);

    /// <summary>Scene-connected: mission 9.</summary>
    public void _on_level_9_pressed() => StartLevel(9);

    /// <summary>Scene-connected: mission 10.</summary>
    public void _on_level_10_pressed() => StartLevel(10);

    /// <summary>Scene-connected: mission 11.</summary>
    public void _on_level_11_pressed() => StartLevel(11);

    /// <summary>Scene-connected: mission 12.</summary>
    public void _on_level_12_pressed() => StartLevel(12);

    /// <summary>Scene-connected: back to the main menu.</summary>
    public void _on_back_button_pressed()
    {
        GameManager.Instance?.SetGameState(GameManager.State.MainMenu);
        if (Global.Instance != null)
            Global.Instance.ReachedFinish = false;
        LoadingScreen.LoadScene(GetTree(), "res://scenes/main_menu/main_menu.tscn");
    }
}
