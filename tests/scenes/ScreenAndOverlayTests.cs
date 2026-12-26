using System;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Act transition screens, the rules every timed overlay shares, and the speech bubble's scene.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ScreenAndOverlayTests
{
    /// <summary>Every overlay that has a timeline, a Finished signal and Seek.</summary>
    private static readonly string[] Overlays =
    {
        "ConcreteWildfireIntro", "NeonRustIntro", "ShatteredAegisIntro", "ApexBastionIntro", "CyberGraveIntro",
        "CyberNexusIntro", "FoundryForgeIntro", "JudgmentDayIntro", "SpireOuterHullIntro", "StratosDocksIntro",
        "WildfireAftermath", "NeonRustAftermath", "NamesWithoutNumbersAftermath", "ApexBastionAftermath",
        "CyberGraveAftermath", "CyberNexusAftermath", "FoundryForgeAftermath", "JudgmentDayAftermath",
        "SpireOuterHullAftermath", "StratosDocksAftermath", "TokyoRemembers", "ActIIOpening",
    };

    /// <summary>Frees the screens.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>An overlay built by class name and added to the tree.</summary>
    private static Node Overlay(string name)
    {
        var overlay = Add((Node)Activator.CreateInstance(typeof(ScreenAndOverlayTests).Assembly.GetType("Wardline." + name, true)));
        overlay.SetProcess(false);
        return overlay;
    }

    /// <summary>A transition screen that will not change scene.</summary>
    private static async Task<Node> Screen(string path)
    {
        Node screen = GD.Load<PackedScene>(path).Instantiate();
        Set(screen, "AutoNavigate", false);
        Add(screen);
        await Frames();
        return screen;
    }

    /// <summary>Presses a button and checks that the screen raised its signal.</summary>
    private static void AssertPressRaises(Node screen, string button, string signal)
    {
        bool raised = false;
        screen.Connect(signal, Callable.From(() => raised = true));
        screen.GetNode<Button>(button).EmitSignal(BaseButton.SignalName.Pressed);
        Assert.That(raised, Is.True, signal);
    }

    /// <summary>The Act II end screen has its debrief and three working buttons.</summary>
    [GdUnit4.TestCase]
    public async Task ActIIEndScreen()
    {
        Node screen = await Screen("res://scenes/ui/act_ii_end_screen.tscn");
        const string Main = "RootControl/MainMargin/VBoxMain/";
        foreach (string node in new[] { "HeaderTitle", "SectorCardsRow", "TelemetryPanel" })
            Assert.That(screen.GetNodeOrNull(Main + node), Is.Not.Null, node);
        AssertPressRaises(screen, Main + "ButtonRow/ProceedButton", "ProceedToActIII");
        AssertPressRaises(screen, Main + "ButtonRow/LevelSelectButton", "LevelSelectRequested");
        AssertPressRaises(screen, Main + "ButtonRow/MainMenuButton", "MainMenuRequested");
    }

    /// <summary>The Act III start screen has its briefing, six squad badges and two working buttons.</summary>
    [GdUnit4.TestCase]
    public async Task ActIIIStartScreen()
    {
        Node screen = await Screen("res://scenes/ui/act_iii_start_screen.tscn");
        const string Main = "RootControl/ContentMargin/MainVBox/";
        foreach (string node in new[] { "ActTitle", "ActSubtitle", "BriefingPanel/BriefingText" })
            Assert.That(screen.GetNodeOrNull(Main + node), Is.Not.Null, node);
        Assert.That(screen.GetNode(Main + "SquadRow").GetChildCount(), Is.EqualTo(6));
        AssertPressRaises(screen, Main + "ButtonRow/StartButton", "OperationStarted");
        AssertPressRaises(screen, Main + "ButtonRow/SelectButton", "MissionSelectRequested");
    }

    /// <summary>Seeking moves every overlay's timeline without finishing it.</summary>
    [GdUnit4.TestCase]
    public void SeekSetsTheTimelineWithoutFinishing()
    {
        foreach (string name in Overlays)
        {
            Node overlay = Overlay(name);
            Call(overlay, "Seek", 2.0);
            Assert.That(Get<double>(overlay, "Elapsed"), Is.EqualTo(2.0).Within(0.001), name);
            Assert.That(Get<bool>(overlay, "HasFinished"), Is.False, name);
            Cleanup();
        }
    }

    /// <summary>Finishing twice, as a doubled skip press would, hands over exactly once.</summary>
    [GdUnit4.TestCase]
    public async Task FinishEmitsOnce()
    {
        foreach (string name in Overlays)
        {
            Node overlay = Overlay(name);
            int count = 0;
            overlay.Connect("Finished", Callable.From(() => count++));
            Call(overlay, "Finish");
            Call(overlay, "Finish");
            Assert.That(Get<bool>(overlay, "HasFinished"), Is.True, name);
            // Most overlays hand over a frame later, after the skip press has left GUI dispatch.
            await Frames(2);
            Assert.That(count, Is.EqualTo(1), name);
            Cleanup();
        }
    }

    /// <summary>Seeking backwards is allowed for review and stops at zero.</summary>
    [GdUnit4.TestCase]
    public void SeekBackwardsAndClamp()
    {
        Node overlay = Overlay("ConcreteWildfireIntro");
        Call(overlay, "Seek", 30.0);
        Call(overlay, "Seek", 5.0);
        Assert.That(Get<double>(overlay, "Elapsed"), Is.EqualTo(5.0).Within(0.001));
        Call(overlay, "Seek", -3.0);
        Assert.That(Get<double>(overlay, "Elapsed"), Is.EqualTo(0.0).Within(0.001));
    }

    /// <summary>The bubble scene has every slot and names no missing frame or pointer image.</summary>
    [GdUnit4.TestCase]
    public void DialogueBubbleScene()
    {
        Assert.That(Godot.FileAccess.FileExists("res://assets/shaders/cyber_dialogue_bubble.gdshader"), Is.True);
        string text = Godot.FileAccess.GetFileAsString("res://scenes/ui/CyberDialogueBubble.tscn");
        Assert.That(text, Does.Not.Contain("cyber_speech_frame.png"));
        Assert.That(text, Does.Not.Contain("cyber_speech_pointer.png"));
        var bubble = Own(GD.Load<PackedScene>("res://scenes/ui/CyberDialogueBubble.tscn").Instantiate<Control>());
        foreach (string node in new[]
        {
            "HoloPointer", "FrameBackground", "ContentMargin/VBoxContainer/DialogueLabel",
            "ContentMargin/VBoxContainer/HeaderBar/AvatarIcon", "ContentMargin/VBoxContainer/HeaderBar/AudioVisualizer",
            "ContentMargin/VBoxContainer/FooterBar/PromptIndicator",
        })
            Assert.That(bubble.GetNodeOrNull(node), Is.Not.Null, node);
    }
}
