using Godot;

namespace Wardline;

/// <summary>Pauses the tree and offers resume, restart, level selection and main menu.</summary>
public partial class PauseMenu : Control
{
    private string _previousContext = "platformer";
    private Godot.Collections.Array<string> _previousActions = new();

    /// <summary>The pause panel, or null.</summary>
    private Control Panel => GetNodeOrNull<Control>("ColorRect2");

    /// <summary>Keeps running while paused, hides the panel and translates it.</summary>
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        GetTree().Paused = false;
        BlockInput(false);
        if (Panel != null)
            Panel.Visible = false;
        SetText("Title", "SYSTEM PAUSED");
        SetText("Resume", "Resume Mission");
        SetText("Restart", "Restart Level");
        SetText("LevelSelection", "Return to Level Selection");
        SetText("MainMenu", "Return to Main Menu");
        if (GetNodeOrNull("ColorRect2/VBoxContainer") is { } box)
            box.AddChild(new Label { Name = "CoOpHint", Text = "Second controller: hold Start to join or leave", HorizontalAlignment = HorizontalAlignment.Center });
    }

    /// <summary>Translates one label or button of the panel.</summary>
    private void SetText(string name, string source)
    {
        Node node = GetNodeOrNull("ColorRect2/VBoxContainer/" + name);
        if (node is Label label)
            label.Text = Tr(source);
        else if (node is Button button)
            button.Text = Tr(source);
    }

    /// <summary>
    /// The menu and its backdrop cover the whole screen even while the panel is hidden, so they take touches and
    /// clicks only while paused. Otherwise they swallow every press on the on-screen controls beneath.
    /// </summary>
    private void BlockInput(bool block)
    {
        MouseFilterEnum filter = block ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        MouseFilter = filter;
        if (GetNodeOrNull<Control>("ColorRect") is { } backdrop)
            backdrop.MouseFilter = filter;
    }

    /// <summary>Unfreezes the game, hides the menu and releases its focus.</summary>
    public void Resume()
    {
        InputPromptService.Instance?.SetContext(_previousContext, _previousActions);
        GameManager.Instance?.SetGameState(GameManager.State.Gameplay);
        Global.Instance?.ClearScoreDuck("pause");
        GetTree().Paused = false;
        BlockInput(false);
        if (Panel != null)
            Panel.Visible = false;
        GetViewport()?.GuiReleaseFocus();
    }

    /// <summary>Freezes the game, shows the menu and focuses Resume.</summary>
    public void Pause()
    {
        if (InputPromptService.Instance is { } prompts)
        {
            _previousContext = prompts.Context;
            _previousActions = prompts.ContextActions;
            prompts.SetContext("menu", "ui_up", "ui_down", "ui_accept", "escape");
        }
        GameManager.Instance?.SetGameState(GameManager.State.Paused);
        // The score sits 9 dB lower behind the pause menu.
        Global.Instance?.SetScoreDuck("pause", -9.0f);
        GetTree().Paused = true;
        BlockInput(true);
        if (Panel != null)
            Panel.Visible = true;
        GetNodeOrNull<Control>("ColorRect2/VBoxContainer/Resume")?.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>
    /// Escape or Start toggles the pause. Cancel (which includes pad B, an attack button in play) only closes it.
    /// </summary>
    public override void _UnhandledInput(InputEvent input)
    {
        if (!input.IsActionPressed("escape") && !(GetTree().Paused && input.IsActionPressed("ui_cancel")))
            return;
        if (GetTree().Paused)
            Resume();
        else
            Pause();
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Never leaves the pause duck behind when the menu goes away.</summary>
    public override void _ExitTree() => Global.Instance?.ClearScoreDuck("pause");

    /// <summary>Scene-connected.</summary>
    public void _on_resume_pressed() => Resume();

    /// <summary>Scene-connected: reloads the level.</summary>
    public void _on_restart_pressed()
    {
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }

    /// <summary>Scene-connected: back to level selection.</summary>
    public void _on_level_selection_pressed()
    {
        GameManager.Instance?.SetGameState(GameManager.State.MainMenu);
        Global.Instance?.StopMenuMusic();
        GetTree().Paused = false;
        LoadingScreen.LoadScene(GetTree(), "res://scenes/main_menu/level_selection.tscn");
    }

    /// <summary>Scene-connected: back to the main menu.</summary>
    public void _on_main_menu_pressed()
    {
        GameManager.Instance?.SetGameState(GameManager.State.MainMenu);
        GetTree().Paused = false;
        LoadingScreen.LoadScene(GetTree(), "res://scenes/main_menu/main_menu.tscn");
    }
}
