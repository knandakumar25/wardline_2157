using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The film, the act screens and the credits have a 3D picture behind their text.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class StoryScreens3DTests
{
    /// <summary>Frees the screens.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>The film's 3D picture follows its clock through the four shots.</summary>
    [GdUnit4.TestCase]
    public void FilmShotsFollowTheClock()
    {
        var film = GD.Load<PackedScene>("res://scenes/main_menu/deployment_cutscene.tscn").Instantiate<DeploymentCutscene>();
        film.TransitionToBriefing = false;
        film.NarrationPath = "";
        Add(film);
        film.SetProcess(false);
        var picture = film.GetNode<DeploymentStage3D>("Frame/Stage3D");
        foreach ((double time, int shot) in new[] { (1.0, 0), (12.0, 1), (25.0, 2), (35.0, 3) })
        {
            film.SeekVisuals(time);
            Assert.That(picture.Shot, Is.EqualTo(shot), $"at {time}");
        }
    }

    /// <summary>Each text screen puts the 3D set and its veil inside the painted background.</summary>
    [GdUnit4.TestCase("res://scenes/ui/act_ii_end_screen.tscn", "RootControl/BackgroundDim/Stage3D")]
    [GdUnit4.TestCase("res://scenes/ui/act_iii_start_screen.tscn", "RootControl/Background/Stage3D")]
    public void ActScreensHaveABackdrop(string path, string node)
    {
        Node screen = Load(path);
        Assert.That(screen.GetNodeOrNull<Cutscene3D>(node), Is.Not.Null);
    }

    /// <summary>The credits have one too.</summary>
    [GdUnit4.TestCase]
    public void CreditsHaveABackdrop()
    {
        Node credits = Load(CampaignCredits.ScenePath);
        Assert.That(credits.FindChild("Stage3D", true, false), Is.Not.Null);
    }

    /// <summary>Every menu has a 3D set behind it.</summary>
    [GdUnit4.TestCase("res://scenes/main_menu/main_menu.tscn")]
    [GdUnit4.TestCase("res://scenes/main_menu/game_home.tscn")]
    [GdUnit4.TestCase("res://scenes/main_menu/level_selection.tscn")]
    [GdUnit4.TestCase("res://scenes/main_menu/character_selection.tscn")]
    [GdUnit4.TestCase("res://scenes/main_menu/operative_upgrade_screen.tscn")]
    [GdUnit4.TestCase("res://scenes/main_menu/story_intro.tscn")]
    public void MenusHaveABackdrop(string path)
    {
        Node screen = Load(path);
        Assert.That(screen.FindChild("Stage3D", true, false), Is.Not.Null);
    }
}
