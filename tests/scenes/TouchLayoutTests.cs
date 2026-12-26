using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The touch layouts press only registered actions, the stick splits correctly and the show rule holds.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class TouchLayoutTests
{
    /// <summary>Frees the touch layer.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    private static TouchLayout[] Layouts => new[] { TouchLayout.Platformer(), TouchLayout.Isometric(), TouchLayout.World() };

    /// <summary>Every action a layout presses is registered in project.godot or the input defaults.</summary>
    [GdUnit4.TestCase]
    public void EveryTouchActionIsRegistered()
    {
        string sources = Godot.FileAccess.GetFileAsString("res://project.godot")
            + Godot.FileAccess.GetFileAsString("res://scripts/input/InputActionDefaults.cs");
        foreach (var layout in Layouts)
            foreach (string action in layout.Actions())
                Assert.That(sources.Contains($"\"{action}\"") || sources.Contains($"\n{action}="), Is.True, $"{layout.Name}: {action}");
    }

    /// <summary>Each layout has its main buttons and no duplicate actions.</summary>
    [GdUnit4.TestCase]
    public void LayoutsHaveTheirMainButtons()
    {
        string[] Buttons(TouchLayout layout) => layout.Buttons.Select(button => button.Action).ToArray();
        Assert.That(Buttons(TouchLayout.Platformer()), Is.SupersetOf(new[] { "jump", "attack", "karate", "dash", "escape", "squad_next" }));
        Assert.That(Buttons(TouchLayout.Isometric()), Is.SupersetOf(new[] { "iso_primary_attack", "iso_special_ability", "iso_dash", "iso_interact", "iso_pause" }));
        Assert.That(Buttons(TouchLayout.World()), Is.SupersetOf(new[] { "world_attack", "world_dodge", "world_defend", "world_interact", "world_run", "world_bike", "world_map", "world_swap" }));
        foreach (var layout in Layouts)
            Assert.That(layout.Actions(), Is.Unique, layout.Name);
    }

    /// <summary>The platformer stick never presses up, so a drifting thumb cannot jump.</summary>
    [GdUnit4.TestCase]
    public void PlatformerStickOnlyMovesSideways()
    {
        var strengths = TouchLayout.Platformer().StickStrengths(new Vector2(-0.6f, -0.8f));
        Assert.That(strengths.Keys, Is.EquivalentTo(new[] { "left", "right" }));
        Assert.That(strengths["left"], Is.EqualTo(0.6f).Within(0.0001f));
        Assert.That(strengths["right"], Is.EqualTo(0f));
    }

    /// <summary>A diagonal mixes two directions; Godot's Y axis grows downward.</summary>
    [GdUnit4.TestCase]
    public void DiagonalStickMixesTwoDirections()
    {
        var strengths = TouchLayout.World().StickStrengths(new Vector2(0.6f, -0.8f));
        Assert.That(strengths["world_right"], Is.EqualTo(0.6f).Within(0.0001f));
        Assert.That(strengths["world_up"], Is.EqualTo(0.8f).Within(0.0001f));
        Assert.That(strengths["world_left"] + strengths["world_down"], Is.EqualTo(0f));
    }

    /// <summary>Inside the dead zone, and on release, every direction is zero.</summary>
    [GdUnit4.TestCase]
    public void DeadZoneAndReleaseClearEveryDirection()
    {
        foreach (var stick in new[] { new Vector2(0.05f, 0.05f), Vector2.Zero })
            Assert.That(TouchLayout.Isometric().StickStrengths(stick).Values, Is.All.EqualTo(0f));
    }

    /// <summary>Mobile starts shown, desktop hidden; a touch shows; a key, pad or mouse press hides.</summary>
    [GdUnit4.TestCase]
    public void VisibilityFollowsTheLastDeliberateInput()
    {
        Assert.That(TouchVisibility.Initial(true), Is.True);
        Assert.That(TouchVisibility.Initial(false), Is.False);
        Assert.That(TouchVisibility.Next(false, TouchInputKind.Touch), Is.True);
        Assert.That(TouchVisibility.Next(true, TouchInputKind.KeyOrPadOrMouse), Is.False);
        Assert.That(TouchVisibility.Next(true, TouchInputKind.None), Is.True);
        Assert.That(TouchVisibility.Next(false, TouchInputKind.None), Is.False);
        Assert.That(TouchVisibility.Classify(new InputEventScreenTouch { Pressed = true }), Is.EqualTo(TouchInputKind.Touch));
    }

    /// <summary>A world touch layer creates its buttons and can be shown, suppressed and trimmed.</summary>
    [GdUnit4.TestCase]
    public async Task TouchControlsBuildAndSuppress()
    {
        var controls = Add(TouchControls.Create(TouchLayout.World()));
        await Frames();
        Assert.That(controls.IsShown, Is.False, "hidden on desktop until a touch");
        Assert.That(controls.ButtonFor("world_attack"), Is.Not.Null);
        controls.SetWanted(true);
        Assert.That(controls.IsShown, Is.True);
        controls.SetSuppressed(true);
        Assert.That(controls.IsShown, Is.False);
        controls.SetSuppressed(false);
        controls.SetButtonVisible("world_swap", false);
        Assert.That(controls.ButtonFor("world_swap").Visible, Is.False);
    }
}
