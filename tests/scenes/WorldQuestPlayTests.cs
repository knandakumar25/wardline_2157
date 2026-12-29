using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;
using Dict = Godot.Collections.Dictionary;

namespace Wardline;

/// <summary>
/// The open-world quest slice through the real scene and input handler. No campaign session is selected,
/// so no player save can be written.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldQuestPlayTests
{
    private int _session, _progress;
    private string _operative;
    private NeoKyotoWorld _world;

    /// <summary>Remembers the global selection.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        // An earlier suite's level would push this player with its floor and walls.
        Cleanup();
        _session = Autoload<SessionManager>("SessionManager").CurrentSessionId;
        _progress = Autoload<Global>("Global").UnlockedLevels;
        _operative = Autoload<Global>("Global").SelectedCharacter;
    }

    /// <summary>Frees the world and restores the selection.</summary>
    [GdUnit4.AfterTest]
    public async Task After()
    {
        Cleanup();
        await Frames();
        Set(Autoload<SessionManager>("SessionManager"), "CurrentSessionId", _session);
        Set(Autoload<Global>("Global"), "UnlockedLevels", _progress);
        Set(Autoload<Global>("Global"), "SelectedCharacter", _operative);
        CampaignProgress.PrepareMission(_progress);
    }

    /// <summary>Opens the world with no save selected.</summary>
    private async Task Open(int progress = 12)
    {
        Set(Autoload<SessionManager>("SessionManager"), "CurrentSessionId", -1);
        Set(Autoload<Global>("Global"), "UnlockedLevels", progress);
        _world = Load<NeoKyotoWorld>("res://scenes/world/neo_kyoto.tscn");
        await Ready();
    }

    /// <summary>Waits for the nine chunks around the player and for movement to be enabled.</summary>
    private async Task Ready()
    {
        for (int frame = 0; frame < 240; frame++)
        {
            await Frames();
            if (_world.ResidentChunks == 9 && Get<bool>(_world.GetNode("ExplorationPlayer"), "MovementEnabled"))
                return;
        }
    }

    /// <summary>Moves with the preview hook and lets the area stream in.</summary>
    private async Task Place(double x, double y)
    {
        _world.PreviewPlace(x, y);
        await Ready();
    }

    /// <summary>One press through the real input handler.</summary>
    private async Task Press(string action)
    {
        _world._UnhandledInput(new InputEventAction { Action = action, Pressed = true });
        await Frames();
    }

    private Button FindButton(string name) => _world.FindChildren(name, "Button", true, false).Cast<Button>().FirstOrDefault();

    private async Task Click(string name)
    {
        Button button = FindButton(name);
        Assert.That(button, Is.Not.Null, name);
        button.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames();
    }

    private Dict State => _world.InspectionState();
    private bool Talking => State["conversation_open"].AsBool();
    private int Hostiles => State["live_hostiles"].AsInt32();
    private double At(string key) => State[key].AsDouble();
    private int Objective(string quest = "quest_ok_01") => _world.ObjectiveIndex(quest);

    /// <summary>Clicks Continue until the conversation ends.</summary>
    private async Task ReadConversation()
    {
        for (int step = 0; step < 12 && FindButton("ConversationContinue") != null && Talking; step++)
            await Click("ConversationContinue");
    }

    private async Task Talk()
    {
        await Press("world_interact");
        await ReadConversation();
    }

    /// <summary>Turns toward a point with a real movement action; four directions cover the attack arc.</summary>
    private async Task Face(double x, double y)
    {
        double dx = x - At("x"), dy = y - At("y");
        string action = Math.Abs(dx) > Math.Abs(dy) ? (dx > 0 ? "world_right" : "world_left") : (dy > 0 ? "world_down" : "world_up");
        Input.ActionPress(action);
        await Physics();
        await Frames();
        Input.ActionRelease(action);
    }

    /// <summary>Attacks the nearest drone with real input until none remain.</summary>
    private async Task FightWave()
    {
        Node encounters = _world.GetNode("WorldEncounters");
        for (int swing = 0; swing < 900; swing++)
        {
            double px = At("x"), py = At("y");
            var nearest = encounters.GetChildren().OfType<WorldHostile>().Where(drone => !drone.IsQueuedForDeletion())
                .OrderBy(drone => (drone.XMetres - px) * (drone.XMetres - px) + (drone.YMetres - py) * (drone.YMetres - py))
                .FirstOrDefault();
            if (nearest == null)
                return;
            await Face(nearest.XMetres, nearest.YMetres);
            await Press("world_attack");
            await Physics();
        }
    }

    /// <summary>Talking to the resident by day advances the quest.</summary>
    [GdUnit4.TestCase]
    public async Task ResidentStepByDay()
    {
        await Open();
        await Place(43820, 44210);
        await Press("world_interact");
        Assert.That(Talking, Is.True);
        await ReadConversation();
        Assert.That(Objective(), Is.EqualTo(1));
    }

    /// <summary>The objective follows the resident to the evening position.</summary>
    [GdUnit4.TestCase]
    public async Task ResidentIsFoundInTheEvening()
    {
        await Open();
        _world.PreviewSetWorldMinutes(30);
        await Place(44025, 44018);
        await Talk();
        Assert.That(Objective(), Is.EqualTo(1));
    }

    /// <summary>Cancelling a conversation keeps the objective.</summary>
    [GdUnit4.TestCase]
    public async Task LeavingAConversationChangesNothing()
    {
        await Open();
        await Place(43820, 44210);
        await Press("world_interact");
        await Click("ConversationCancel");
        Assert.That(Talking, Is.False);
        Assert.That(Objective(), Is.EqualTo(0));
    }

    /// <summary>With no open quest, a resident at a door still offers the building.</summary>
    [GdUnit4.TestCase]
    public async Task ResidentAndSafehouseAreBothReachable()
    {
        await Open(1);
        _world.PreviewSetWorldMinutes(30);
        await Place(44025, 44018);
        await Press("world_interact");
        Assert.That(Talking, Is.True);
        await Click("ConversationExtra");
        Assert.That(Talking, Is.False);
        Assert.That(State["last_toast"].AsString(), Does.Contain("Lantern Hearth"));
    }

    /// <summary>The real choice buttons set the outcome, and the quest finishes on the last step.</summary>
    [GdUnit4.TestCase]
    public async Task BranchChoiceCompletesTheQuest()
    {
        await Open();
        _world.PreviewCompleteQuest("quest_ok_01");
        _world.PreviewCompleteQuest("quest_ok_02");
        await Place(44150, 44350);
        await Talk();
        Assert.That(Objective("quest_ok_03"), Is.EqualTo(1));
        await Press("world_interact");
        await Click("ConversationContinue");
        Assert.That(FindButton("Choice_choice_wall_defenses"), Is.Not.Null);
        await Click("Choice_choice_artisan_guild");
        Assert.That(Objective("quest_ok_03"), Is.EqualTo(2));
        await Talk();
        Assert.That(_world.IsQuestComplete("quest_ok_03"), Is.True);
    }

    /// <summary>Each of the six operatives destroys a drone with real input.</summary>
    [GdUnit4.TestCase]
    public async Task AllSixOperativesDestroyADrone()
    {
        await Open();
        await Place(43600, 44000);
        for (int operative = 0; operative < 6; operative++)
        {
            Assert.That(_world.PreviewSpawnHostile(At("x"), At("y") + 2), Is.True);
            await Frames();
            for (int swing = 0; swing < 8 && Hostiles > 0; swing++)
            {
                await Press("world_attack");
                await Physics(32);
            }
            Assert.That(Hostiles, Is.EqualTo(0), $"operative {operative}");
            await Press("world_swap");
        }
    }

    /// <summary>Entering the area starts a wave, and clearing it completes the quest.</summary>
    [GdUnit4.TestCase]
    public async Task CombatObjectiveCountsRealKills()
    {
        await Open();
        await Place(43820, 44210);
        await Talk();
        await Place(43860, 44240);
        await Talk();
        Assert.That(Objective(), Is.EqualTo(2));
        await Place(44200, 43950);
        await Frames(5);
        Assert.That(Hostiles, Is.EqualTo(3));
        await FightWave();
        Assert.That(_world.IsQuestComplete("quest_ok_01"), Is.True);
    }

    /// <summary>Defeat ends the encounter and moves the player, keeping quest steps.</summary>
    [GdUnit4.TestCase]
    public async Task DefeatKeepsProgress()
    {
        await Open();
        await Place(43820, 44210);
        await Talk();
        await Place(44200, 43950);
        Call(_world.GetNode("ExplorationPlayer"), "TakeDamage", 99999f);
        await Ready();
        Assert.That(new Vector2((float)(At("x") - 44200), (float)(At("y") - 43950)).Length(), Is.GreaterThan(50));
        Assert.That(Hostiles, Is.EqualTo(0));
        Assert.That(At("health"), Is.GreaterThan(0));
        Assert.That(Objective(), Is.EqualTo(1));
    }

    /// <summary>An engaged drone disables transit until the player leaves.</summary>
    [GdUnit4.TestCase]
    public async Task PursuitBlocksTransit()
    {
        await Open();
        var map = (WorldMap)_world.FindChild("WorldMapViewport", true, false);
        MapPlace station = map.Places[map.Places.Count - 1];
        _world.ChoosePlace(station, station.Position);
        Button transit = _world.FindChildren("*", "Button", true, false).Cast<Button>()
            .LastOrDefault(button => button.Text == _world.Tr("Free transit").ToString());
        await Place(43600, 44000);
        await Frames();
        Assert.That(transit.Disabled, Is.False);
        _world.PreviewSpawnHostile(At("x") + 3, At("y"));
        await Frames(2);
        Assert.That(State["alert_state"].AsString(), Is.EqualTo("Pursuit"));
        Assert.That(transit.Disabled, Is.True);
        await Place(43400, 44000);
        Assert.That(State["alert_state"].AsString(), Is.EqualTo("None"));
        Assert.That(transit.Disabled, Is.False);
    }

    /// <summary>The shared budget caps live drones at eight.</summary>
    [GdUnit4.TestCase]
    public async Task NinthHostileIsRefused()
    {
        await Open();
        for (int index = 0; index < 8; index++)
            Assert.That(_world.PreviewSpawnHostile(43000 + index, 43000), Is.True);
        Assert.That(_world.PreviewSpawnHostile(43010, 43000), Is.False);
    }
}
