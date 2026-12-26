using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The speech queue inside real missions: order, duplicates, pause, missing audio, cancellation on a fall,
/// and the gain each line and music track is played at.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class MissionSpeechIntegrationTests
{
    /// <summary>Frees the mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A fresh mission with its arrival overlay finished and the queue emptied.</summary>
    private static (Node Mission, Node Queue) Mission(int number = 5)
    {
        Node mission = Load($"res://scenes/gameplay/level{number}.tscn");
        foreach (Node child in mission.GetChildren())
            if (child.HasMethod("Finish") && child.Name != "CyberVictoryScorecard")
                child.Call("Finish");
        Node queue = mission.GetNode("MissionSpeechQueue");
        Call(queue, "Cancel");
        return (mission, queue);
    }

    private static string Current(Node queue) => Get<string>(queue, "CurrentCueId") ?? "";
    private static int Pending(Node queue) => Get<int>(queue, "PendingCount");
    private static AudioStreamPlayer Speech(Node queue) => queue.GetNode<AudioStreamPlayer>("EnglishSpeech");
    private static void Cue(Node mission, string id) => Call(mission, "PlayStoryCue", id);

    /// <summary>A gain table from the audio folder.</summary>
    private static Godot.Collections.Dictionary Gains(string table) =>
        Json.ParseString(Godot.FileAccess.GetFileAsString($"res://assets/audio/{table}.json")).AsGodotDictionary()["files"].AsGodotDictionary();

    /// <summary>Lines play in trigger order, and duplicates and status text do not replace them.</summary>
    [GdUnit4.TestCase]
    public void FifoDuplicatesAndStatus()
    {
        var (mission, queue) = Mission();
        foreach (string id in new[] { "m05.fragment1", "m05.fragment2", "m05.fragment3", "m05.fragment2" })
            Cue(mission, id);
        Assert.That(Pending(queue), Is.EqualTo(3));
        queue._Process(0);
        Assert.That(Current(queue), Is.EqualTo("m05.fragment1"));
        Call(mission, "ShowDialogue", "Ordinary status", 1f);
        Assert.That(Current(queue), Is.EqualTo("m05.fragment1"));
        Speech(queue).Stop();
        Speech(queue).EmitSignal(AudioStreamPlayer.SignalName.Finished);
        queue._Process(0);
        Assert.That(Current(queue), Is.EqualTo("m05.fragment2"));
    }

    /// <summary>Pause freezes the line, and Cancel clears everything.</summary>
    [GdUnit4.TestCase]
    public void PauseAndCancel()
    {
        var (mission, queue) = Mission();
        Cue(mission, "m05.fragment1");
        Cue(mission, "m05.fragment2");
        queue._Process(0);
        SceneTest.Tree.Paused = true;
        queue._Process(0.1);
        Assert.That(Speech(queue).StreamPaused, Is.True);
        Assert.That(Current(queue), Is.EqualTo("m05.fragment1"));
        SceneTest.Tree.Paused = false;
        queue._Process(0);
        Assert.That(Speech(queue).StreamPaused, Is.False);
        Call(queue, "Cancel");
        Assert.That(Speech(queue).Playing, Is.False);
        Assert.That(Pending(queue), Is.EqualTo(0));
        Assert.That(Current(queue), Is.Empty);
    }

    /// <summary>With no clip, the subtitle gets reading time and the queue still moves on.</summary>
    [GdUnit4.TestCase]
    public void MissingAudioStillProgresses()
    {
        var (mission, queue) = Mission();
        Set(queue, "AudioDirectoryOverride", "res://missing-speech");
        Cue(mission, "m05.fragment1");
        Cue(mission, "m05.fragment2");
        queue._Process(0);
        Assert.That(Speech(queue).Playing, Is.False);
        Assert.That(Current(queue), Is.EqualTo("m05.fragment1"));
        queue._Process(60);
        Assert.That(Current(queue), Is.EqualTo("m05.fragment2"));
    }

    /// <summary>Missions 4 and 5 speak through the shared player only.</summary>
    [GdUnit4.TestCase(4, "AegisDialogue", "practice")]
    [GdUnit4.TestCase(5, "NamesDialogue", "sector0")]
    public void SchedulersUseTheSharedPlayer(int number, string adapter, string line)
    {
        var (mission, queue) = Mission(number);
        Node scheduler = mission.GetNode(adapter);
        Assert.That(scheduler.HasNode("Speech"), Is.False);
        Call(scheduler, "Enqueue", line);
        Assert.That(Get<bool>(queue, "Busy"), Is.True);
    }

    /// <summary>Picking up a fragment speaks that mission's first log.</summary>
    [GdUnit4.TestCase(6)]
    [GdUnit4.TestCase(7)]
    [GdUnit4.TestCase(8)]
    [GdUnit4.TestCase(9)]
    [GdUnit4.TestCase(10)]
    [GdUnit4.TestCase(11)]
    [GdUnit4.TestCase(12)]
    public void CollectibleSpeaks(int number)
    {
        var (mission, queue) = Mission(number);
        Node actors = mission.GetNode("Actors");
        var player = actors.GetNode<Node2D>("CyberShogun");
        var fragment = (Node2D)(mission.FindChild("MemoryFragment*", true, false)
            ?? actors.GetChildren().FirstOrDefault(child => child.Name.ToString().Contains("Fragment")));
        Assert.That(fragment, Is.Not.Null);
        player.GlobalPosition = fragment.GlobalPosition + new Vector2(0, -40);
        Call(mission, "CollectFragments");
        queue._Process(0);
        Assert.That(Current(queue), Is.EqualTo($"m{number:00}.fragment1"));
    }

    /// <summary>A chasm recovery silences the active and pending lines, and the queue dies with the mission.</summary>
    [GdUnit4.TestCase]
    public void FallRecoveryCancelsSpeech()
    {
        var (mission, queue) = Mission();
        Cue(mission, "m05.fragment1");
        Cue(mission, "m05.fragment2");
        queue._Process(0);
        var player = mission.GetNode<Node2D>("Actors/CyberShogun");
        player.Position = new Vector2(player.Position.X, 3000);
        mission._PhysicsProcess(0.016);
        Assert.That(Get<bool>(queue, "Busy"), Is.False);
        Assert.That(Speech(queue).Playing, Is.False);
        Assert.That(player.Position.Y, Is.LessThan(3000));
        Cleanup();
        Assert.That(GodotObject.IsInstanceValid(queue), Is.False);
    }

    /// <summary>A real line plays on the Voice bus at its table gain.</summary>
    [GdUnit4.TestCase]
    public void LinePlaysAtItsTableGain()
    {
        var (mission, queue) = Mission();
        Cue(mission, "m05.fragment1");
        queue._Process(0);
        double gain = Gains("voice_gain")["res://assets/audio/english/m05.fragment1.mp3"].AsGodotDictionary()["gain_db"].AsDouble();
        // A zero gain could not be told from the fallback.
        Assert.That(System.Math.Abs(gain), Is.GreaterThan(0.01));
        Assert.That(Speech(queue).Bus.ToString(), Is.EqualTo("Voice"));
        Assert.That(Speech(queue).VolumeDb, Is.EqualTo(-2.0 + gain).Within(0.01));
        Call(queue, "Cancel");
    }

    /// <summary>Missions 4 and 5 play their music on the Music bus at the table gain.</summary>
    [GdUnit4.TestCase(4)]
    [GdUnit4.TestCase(5)]
    public void MusicPlaysAtItsTableGain(int number)
    {
        var (mission, _) = Mission(number);
        var music = mission.GetNode<AudioStreamPlayer>("AudioStreamPlayer");
        double gain = Gains("music_gain")[music.Stream.ResourcePath].AsGodotDictionary()["gain_db"].AsDouble();
        Assert.That(music.Bus.ToString(), Is.EqualTo("Music"));
        Assert.That(music.VolumeDb, Is.EqualTo(gain).Within(0.01));
        // Far below the old +24 dB on Master; the masters are already at the gameplay loudness.
        Assert.That(music.VolumeDb, Is.LessThan(1.0f));
    }

    /// <summary>Every mission scene's track is in the music table.</summary>
    [GdUnit4.TestCase]
    public void EveryMissionTrackHasAGain()
    {
        var table = Gains("music_gain");
        var cities = new[] { "beirut_broadcast_tower", "dubai_salt_plant", "honolulu_pumping_station", "kyoto_kamo_locks", "luanda_power_station", "mumbai_viaduct_grid" };
        foreach (string name in Enumerable.Range(1, 12).Select(number => "level" + number).Concat(cities))
        {
            var scene = Own(GD.Load<PackedScene>($"res://scenes/gameplay/{name}.tscn").Instantiate());
            string track = Get<object>(scene, "MusicPath").ToString();
            Assert.That(track, Is.Not.Empty, name);
            Assert.That(table.ContainsKey(track), Is.True, $"{name}: {track} has no gain");
        }
    }
}
