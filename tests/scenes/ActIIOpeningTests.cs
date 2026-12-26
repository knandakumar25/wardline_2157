using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The Act II opening: subtitle windows, every skip route, stall and missing-art fallbacks, and no progress writes.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ActIIOpeningTests
{
    private const string Scene = "res://scenes/cutscenes/act_ii_opening.tscn";
    private const string Folder = "res://assets/cutscenes/act_ii_opening/";

    /// <summary>Frees the preview.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>The production scene, driven by hand and never starting a mission.</summary>
    private static Node Preview(string speech = "")
    {
        Node preview = GD.Load<PackedScene>(Scene).Instantiate();
        Set(preview, "EnterMissionOnFinish", false);
        Set(preview, "SpeechPath", speech);
        Add(preview);
        preview.SetProcess(false);
        return preview;
    }

    /// <summary>The campaign, session and operative state, read without writing.</summary>
    private static (int, int, string, int, string, int) Snapshot() => (
        LevelCatalog.Count, OperativeRoster.Current.Unlocked().Count, OperativeRoster.Current.Active,
        Autoload<Global>("Global").UnlockedLevels, Autoload<Global>("Global").SelectedCharacter,
        Autoload<SessionManager>("SessionManager").CurrentSessionId);

    private static bool Finished(Node preview) => Get<bool>(preview, "HasFinished");

    /// <summary>Every authored cue shows at its time, and watching changes no progress.</summary>
    [GdUnit4.TestCase]
    public async Task EveryCueShowsAndProgressIsUnchanged()
    {
        var before = Snapshot();
        Node preview = Preview();
        var subtitle = preview.GetNode<Label>("UI/SubtitlePanel/Subtitle");
        foreach (Variant entry in Json.ParseString(Godot.FileAccess.GetFileAsString(Folder + "cues.json")).AsGodotArray())
        {
            var cue = entry.AsGodotDictionary();
            Call(preview, "Seek", cue["start"].AsDouble() + 0.1);
            Assert.That(subtitle.Text, Is.EqualTo(cue["speaker"].AsString() + ": " + cue["text"].AsString()));
        }
        foreach (double seconds in new[] { 0.0, 7.9, 114.0, 119.9 })
        {
            Call(preview, "Seek", seconds);
            Assert.That(preview.GetNode<CanvasItem>("UI/SubtitlePanel").Visible, Is.False, $"at {seconds}");
        }
        Call(preview, "Seek", 120.0);
        preview._Process(0.1);
        await Frames();
        Assert.That(Finished(preview), Is.True);
        Assert.That(Snapshot(), Is.EqualTo(before));
        Assert.That(before.Item1, Is.EqualTo(12));
    }

    /// <summary>Escape, controller Start, the mouse and the button each finish once and silence the audio.</summary>
    [GdUnit4.TestCase(0, 0.0)]
    [GdUnit4.TestCase(1, 60.0)]
    [GdUnit4.TestCase(2, 119.0)]
    [GdUnit4.TestCase(3, 30.0)]
    public async Task SkipRoutesCompleteOnce(int route, double at)
    {
        Node preview = Preview(Folder + "dialogue.ogg");
        Call(preview, "Seek", at);
        int completed = 0;
        preview.Connect("Finished", Callable.From(() => completed++));
        var skip = preview.GetNode<Control>("UI/Skip");
        InputEvent input = route switch
        {
            0 => new InputEventKey { Pressed = true, Keycode = Key.Escape },
            1 => new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.Start },
            2 => new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left, Position = skip.GetGlobalRect().GetCenter() },
            _ => null,
        };
        if (input == null)
            skip.EmitSignal(BaseButton.SignalName.Pressed);
        else
        {
            preview._Input(input);
            preview._Input(input);
        }
        Call(preview, "Finish");
        await Frames(2);
        Assert.That(completed, Is.EqualTo(1));
        Assert.That(preview.GetNode<AudioStreamPlayer>("Speech").Playing, Is.False);
        Assert.That(preview.GetNode<AudioStreamPlayer>("Atmosphere").Playing, Is.False);
        Assert.That(preview.GetNode<CanvasItem>("UI").Visible, Is.False);
    }

    /// <summary>Missing or paused speech still reaches the end after the bounded stall fallback.</summary>
    [GdUnit4.TestCase("res://missing-preview.ogg")]
    [GdUnit4.TestCase(Folder + "dialogue.ogg")]
    public void StalledAudioCannotBlockCompletion(string speech)
    {
        Node preview = Preview(speech);
        var player = preview.GetNode<AudioStreamPlayer>("Speech");
        if (player.Stream != null)
            player.StreamPaused = true;
        for (int frame = 0; frame < 1250; frame++)
            preview._Process(0.1);
        Assert.That(Finished(preview), Is.True);
    }

    /// <summary>Missing scenery ends the preview safely with no progress change.</summary>
    [GdUnit4.TestCase]
    public async Task MissingArtCompletesSafely()
    {
        var before = Snapshot();
        Node preview = GD.Load<PackedScene>(Scene).Instantiate();
        Set(preview, "EnterMissionOnFinish", false);
        Set(preview, "ArtPath", "res://missing-preview/");
        Add(preview);
        await Frames(2);
        Assert.That(Finished(preview), Is.True);
        Assert.That(Snapshot(), Is.EqualTo(before));
    }

    /// <summary>Finishing and removing the preview restores the cursor mode.</summary>
    [GdUnit4.TestCase]
    public void TeardownRestoresTheCursor()
    {
        var mode = Input.MouseMode;
        Node preview = Preview();
        Call(preview, "Finish");
        Assert.That(Finished(preview), Is.True);
        preview.Free();
        Assert.That(Input.MouseMode, Is.EqualTo(mode));
    }

    /// <summary>Ordinary and Act I results lead back to the city with the same score; the opening belongs to the world.</summary>
    [GdUnit4.TestCase]
    public void ActCompletionReturnsToTheWorld()
    {
        Node card = Load("res://scenes/ui/cyber_victory_scorecard.tscn");
        CanvasItem Item(string name) => card.GetNode<CanvasItem>("RootPanel/MainVBox/" + name);
        Call(card, "ShowMissionScorecard", 150, 4, "KAITO", 4);
        Assert.That(Item("PreviewBtn").Visible, Is.False);
        Assert.That(Item("ContinueBtn").Visible, Is.True);
        string score = ((Label)Item("StatsGrid/ScoreLabel")).Text;
        Call(card, "ShowActScorecard", 150, 4, "KAITO");
        Assert.That(Item("PreviewBtn").Visible, Is.False);
        Assert.That(((Button)Item("ContinueBtn")).Text, Is.EqualTo(card.Tr("Return to Neo-Los Angeles")));
        Assert.That(Item("ContinueBtn").Visible, Is.True);
        Assert.That(((Label)Item("StatsGrid/ScoreLabel")).Text, Is.EqualTo(score));
    }
}
