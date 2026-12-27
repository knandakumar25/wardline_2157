using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The version shown on the menu comes from the project settings.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class VersionLabelTests
{
    /// <summary>Frees the menu.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>The main menu shows application/config/version, not a number typed into the scene.</summary>
    [GdUnit4.TestCase]
    public void MainMenuShowsTheProjectVersion()
    {
        string version = ProjectSettings.GetSetting("application/config/version", "").AsString();
        Assert.That(version, Is.Not.Empty);
        Node menu = Load("res://scenes/main_menu/main_menu.tscn");
        Assert.That(menu.GetNode<Label>("VersionLabel").Text, Is.EqualTo("v" + version));
    }
}
