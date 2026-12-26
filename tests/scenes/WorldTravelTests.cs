using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The open world in unsaved preview mode: vehicles, top-down combat, rest, the inspection fields, flights to
/// every city, a Kyoto quest, and the side-scrolling operations. No campaign is selected, so no save is touched.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldTravelTests
{
    private static readonly string[] Cities = { "kyoto", "mumbai", "honolulu", "dubai", "luanda", "beirut" };

    private static readonly string[] Operations =
    {
        "res://scenes/gameplay/mumbai_viaduct_grid.tscn",
        "res://scenes/gameplay/honolulu_pumping_station.tscn",
        "res://scenes/gameplay/dubai_salt_plant.tscn",
        "res://scenes/gameplay/luanda_power_station.tscn",
        "res://scenes/gameplay/beirut_broadcast_tower.tscn",
    };

    private int _session, _unlocked;
    private string _character;

    /// <summary>The Global autoload.</summary>
    private static Global Game => Autoload<Global>("Global");

    /// <summary>The session autoload.</summary>
    private static SessionManager Sessions => Autoload<SessionManager>("SessionManager");

    /// <summary>Clears any level an earlier suite left loaded, whose floor would push the player, and selects no campaign.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        Node current = SceneTest.Tree.CurrentScene;
        if (current != null && current.SceneFilePath.StartsWith("res://scenes/gameplay/"))
            current.Free();
        Cleanup();
        _session = Sessions.CurrentSessionId;
        _unlocked = Game.UnlockedLevels;
        _character = Game.SelectedCharacter;
        Sessions.CurrentSessionId = -1;
    }

    /// <summary>Restores the selection for the next suite.</summary>
    [GdUnit4.AfterTest]
    public async Task After()
    {
        Cleanup();
        await Frames();
        Sessions.CurrentSessionId = _session;
        CampaignProgress.PrepareMission(_unlocked);
        Game.UnlockedLevels = _unlocked;
        Game.SelectedCharacter = _character;
    }

    /// <summary>A player on foot in an empty tree.</summary>
    private static ExplorationPlayer Player() => Add(new ExplorationPlayer());

    /// <summary>A position in metres.</summary>
    private static WorldPoint At(double x, double y) => new(x, y, 0);

    /// <summary>The world scene after one frame.</summary>
    private static async Task<NeoKyotoWorld> World()
    {
        var world = Load<NeoKyotoWorld>("res://scenes/world/neo_kyoto.tscn");
        await Frames();
        return world;
    }

    /// <summary>Waits until the nine chunks around the player exist and movement is enabled.</summary>
    private static async Task Ready(NeoKyotoWorld world)
    {
        for (int frame = 0; frame < 240; frame++)
        {
            await Frames();
            if (Get<int>(world, "ResidentChunks") == 9 && world.GetNode<ExplorationPlayer>("ExplorationPlayer").MovementEnabled)
                return;
        }
    }

    /// <summary>A new player rides the bike on open ground, and not indoors or on water.</summary>
    [GdUnit4.TestCase]
    public void BikeMountingAndRestrictions()
    {
        var player = Player();
        Assert.That(player.IsRidingBike, Is.False);
        Assert.That(player.ToggleBikeAt(At(44000, 44000)), Is.True);
        Assert.That(player.IsRidingBike, Is.True);
        player.ToggleBikeAt(At(0, 0));
        Assert.That(player.IsRidingBike, Is.False);
        player.InInterior = true;
        Assert.That(player.ToggleBikeAt(At(44000, 44000)), Is.False);
        Assert.That(player.IsRidingBike, Is.False);
        player.InInterior = false;
        // The river spine.
        Assert.That(player.ToggleBikeAt(At(62000, 64000)), Is.False);
        Assert.That(player.IsRidingBike, Is.False);
    }

    /// <summary>The boat mounts only on water, excludes the bike and returns the player to foot.</summary>
    [GdUnit4.TestCase]
    public void BoatMountingAndRestrictions()
    {
        var player = Player();
        Assert.That(player.IsRidingBoat, Is.False);
        Assert.That(player.ToggleBoatAt(At(44000, 44000)), Is.False, "dry land");
        player.InInterior = true;
        Assert.That(player.ToggleBoatAt(At(126000, 50000)), Is.False, "indoors");
        player.InInterior = false;
        Assert.That(player.ToggleBoatAt(At(126000, 50000)), Is.True, "east coastal water");
        Assert.That(player.IsRidingBoat, Is.True);
        Assert.That(player.ToggleBikeAt(At(126000, 50000)), Is.False);
        Assert.That(player.IsRidingBike, Is.False);
        Assert.That(player.ToggleBoatAt(At(0, 0)), Is.True);
        Assert.That(player.IsRidingBoat, Is.False);
    }

    /// <summary>Cloudstep Reservoir takes the boat.</summary>
    [GdUnit4.TestCase]
    public void ReservoirBoatTraversal()
    {
        var player = Player();
        Assert.That(player.ToggleBoatAt(At(48000, 16000)), Is.True);
        Assert.That(player.IsRidingBoat, Is.True);
        Assert.That(player.ToggleBoatAt(At(0, 0)), Is.True);
        Assert.That(player.IsRidingBoat, Is.False);
    }

    /// <summary>Attack, dodge, shield-first damage and a safehouse rest.</summary>
    [GdUnit4.TestCase]
    public async Task CombatActionsAndMitigation()
    {
        var player = Player();
        Assert.That((player.CurrentHealth, player.CurrentShield), Is.EqualTo((100.0, 50.0)));
        Assert.That(player.ExecuteAttack(), Is.True);
        Assert.That(Get<bool>(player, "IsAttacking"), Is.True);
        Assert.That(player.ExecuteDodge(), Is.True);
        Assert.That(player.DodgeCooldown, Is.GreaterThan(0.0));
        // The dodge burst ignores damage, then ends after 0.2 seconds.
        player.TakeDamage(30);
        Assert.That(player.CurrentShield, Is.EqualTo(50.0));
        await Seconds(0.3);
        Assert.That(Get<bool>(player, "IsDodging"), Is.False);
        player.TakeDamage(30);
        Assert.That((player.CurrentHealth, player.CurrentShield), Is.EqualTo((100.0, 20.0)));
        player.TakeDamage(40);
        Assert.That(player.CurrentShield, Is.EqualTo(0.0));
        Assert.That(player.CurrentHealth, Is.LessThan(100.0));
        player.RestoreFullVitals();
        Assert.That((player.CurrentHealth, player.CurrentShield), Is.EqualTo((100.0, 50.0)));
    }

    /// <summary>A safehouse restores a badly hurt player.</summary>
    [GdUnit4.TestCase(75.0)]
    [GdUnit4.TestCase(85.0)]
    public void SafehouseRestoresVitals(double damage)
    {
        var player = Player();
        player.TakeDamage(damage);
        Assert.That(player.CurrentShield, Is.EqualTo(0.0));
        Assert.That(player.CurrentHealth, Is.LessThan(100.0));
        player.RestoreFullVitals();
        Assert.That((player.CurrentHealth, player.CurrentShield), Is.EqualTo((100.0, 50.0)));
    }

    /// <summary>The inspection state reports residents, vehicles, weather, accessibility and the endgame counts.</summary>
    [GdUnit4.TestCase]
    public async Task InspectionStateFields()
    {
        var state = (await World()).InspectionState();
        foreach (string key in new[]
        {
            "resident", "alert_state", "riding_bike", "riding_boat", "world_time", "weather",
            "accessibility_high_contrast", "accessibility_parry_scale", "accessibility_puzzle_assist",
        })
            Assert.That(state.ContainsKey(key), Is.True, key);
        Assert.That(new[] { "Clear", "Rain", "Fog", "RegionalStorm" }, Does.Contain(state["weather"].ToString()));
        Assert.That(state["accessibility_parry_scale"].AsDouble(), Is.GreaterThanOrEqualTo(1.0));
        Assert.That(state["reconstruction_tasks_count"].AsInt32(), Is.EqualTo(16));
        Assert.That(state["remnant_incidents_count"].AsInt32(), Is.EqualTo(8));
        Assert.That(state["archive_simulations_count"].AsInt32(), Is.EqualTo(6));
        Assert.That(state["operation_modifiers_count"].AsInt32(), Is.EqualTo(5));
    }

    /// <summary>The parry setting widens the window and leaves screen shake alone.</summary>
    [GdUnit4.TestCase]
    public async Task AccessibilityScaling()
    {
        var world = await World();
        world.SetParryTimingScale(2.0);
        Assert.That(world.CalculateParryWindow(0.2), Is.EqualTo(0.4).Within(0.01));
        Assert.That(world.CalculateScreenShake(15.0), Is.EqualTo(15.0).Within(0.01));
    }

    /// <summary>A fast, modified, undamaged clear earns Platinum.</summary>
    [GdUnit4.TestCase]
    public async Task OperationMastery()
    {
        var world = await World();
        var result = (Godot.Collections.Dictionary)Call(world, "EvaluateOperationMastery", "side_op_harbor_slipway", 95.0, 120.0,
            new Godot.Collections.Array<string> { "op_mod_ironman", "op_mod_glass_vanguard" }, false);
        // Ranks run None=0 to Platinum=4.
        Assert.That(result["rank"].AsInt32(), Is.EqualTo(4));
        Assert.That(result["credits"].AsInt32(), Is.EqualTo(1200));
        Assert.That(result["unlocked_cosmetic"].AsString(), Does.StartWith("skin_platinum_"));
    }

    /// <summary>Every city can be flown to and streams its chunks.</summary>
    [GdUnit4.TestCase]
    public async Task EveryCityLoadsAndStreams()
    {
        Game.UnlockedLevels = 5;
        var world = await World();
        await Ready(world);
        foreach (string city in Cities)
        {
            Assert.That(world.PreviewTravel(city), Is.True, city);
            await Ready(world);
            var state = world.InspectionState();
            Assert.That(state["city"].AsString(), Is.EqualTo(city));
            Assert.That(state["resident"].AsInt32(), Is.EqualTo(9), city);
            Assert.That(world.GetNode<ExplorationPlayer>("ExplorationPlayer").MovementEnabled, Is.True, city);
        }
    }

    /// <summary>Sends one interact press through the handler real input uses.</summary>
    private static async Task Interact(NeoKyotoWorld world)
    {
        world._UnhandledInput(new InputEventAction { Action = "world_interact", Pressed = true });
        await Frames();
    }

    /// <summary>A live conversation button by its stable name.</summary>
    private static Button ConversationButton(Node world, string name) =>
        world.FindChildren(name, "Button", true, false).Cast<Button>().FirstOrDefault();

    /// <summary>The Skyport flies to Kyoto and the player can fly back.</summary>
    [GdUnit4.TestCase]
    public async Task SkyportFliesToKyotoAndBack()
    {
        Game.UnlockedLevels = 3;
        var world = await World();
        await Ready(world);
        world.PreviewPlace(44000, 44060);
        await Ready(world);
        await Interact(world);
        Assert.That(world.InspectionState()["conversation_open"].AsBool(), Is.True);
        ConversationButton(world, "ConversationContinue").EmitSignal(BaseButton.SignalName.Pressed);
        await Frames();
        Button choice = ConversationButton(world, "Choice_kyoto");
        Assert.That(choice, Is.Not.Null);
        choice.EmitSignal(BaseButton.SignalName.Pressed);
        await Ready(world);
        var state = world.InspectionState();
        Assert.That(state["city"].AsString(), Is.EqualTo("kyoto"));
        Assert.That(state["x"].AsDouble(), Is.EqualTo(20000.0).Within(1.0));
        Assert.That(state["y"].AsDouble(), Is.EqualTo(20060.0).Within(1.0));
        Assert.That(state["resident"].AsInt32(), Is.EqualTo(9));
        Assert.That(world.PreviewTravel("los-angeles"), Is.True);
        await Ready(world);
        Assert.That(world.InspectionState()["city"].AsString(), Is.EqualTo("los-angeles"));
    }

    /// <summary>A Kyoto quest advances, and its progress survives leaving the city.</summary>
    [GdUnit4.TestCase]
    public async Task KyotoQuestProgressSurvivesARoundTrip()
    {
        Game.UnlockedLevels = 3;
        var world = await World();
        await Ready(world);
        world.PreviewTravel("kyoto");
        await Ready(world);
        world.PreviewPlace(20140, 20110);
        await Ready(world);
        await Interact(world);
        for (int step = 0; step < 12; step++)
        {
            Button next = ConversationButton(world, "ConversationContinue");
            if (next == null || !world.InspectionState()["conversation_open"].AsBool())
                break;
            next.EmitSignal(BaseButton.SignalName.Pressed);
            await Frames();
        }
        await Frames();
        Assert.That(world.ObjectiveIndex("kq_gion_01"), Is.EqualTo(1));
        world.PreviewTravel("los-angeles");
        await Ready(world);
        Assert.That(world.ObjectiveIndex("kq_gion_01"), Is.EqualTo(0));
        world.PreviewTravel("kyoto");
        await Ready(world);
        Assert.That(world.ObjectiveIndex("kq_gion_01"), Is.EqualTo(1));
    }

    /// <summary>A city has its full set of eight modules and eight landmarks, or none.</summary>
    [GdUnit4.TestCase]
    public void CityArtIsCompleteOrAbsent()
    {
        foreach (string city in Cities)
        {
            int present = Enumerable.Range(0, 8).Sum(index =>
                (ResourceLoader.Exists($"res://assets/world/{city}/module_{index}.png") ? 1 : 0)
                + (ResourceLoader.Exists($"res://assets/world/{city}/landmark_{index}.png") ? 1 : 0));
            Assert.That(present, Is.EqualTo(0).Or.EqualTo(16), city);
        }
    }

    /// <summary>Each operation builds its beacon, gates and exit, and unlocks nothing on its own.</summary>
    [GdUnit4.TestCase("res://scenes/gameplay/mumbai_viaduct_grid.tscn", "OperationBeacon", "OperationGate")]
    [GdUnit4.TestCase("res://scenes/gameplay/honolulu_pumping_station.tscn", "OperationBeacon", "OperationGate")]
    [GdUnit4.TestCase("res://scenes/gameplay/dubai_salt_plant.tscn", "OperationBeacon", "OperationGate")]
    [GdUnit4.TestCase("res://scenes/gameplay/luanda_power_station.tscn", "OperationBeacon", "OperationGate")]
    [GdUnit4.TestCase("res://scenes/gameplay/beirut_broadcast_tower.tscn", "OperationBeacon", "OperationGate")]
    [GdUnit4.TestCase("res://scenes/gameplay/kyoto_kamo_locks.tscn", "LockBeacon", "SluiceGate")]
    public async Task OperationBuildsWithBeaconGateAndExit(string path, string beacon, string gate)
    {
        int before = Game.UnlockedLevels;
        Node mission = Load(path);
        await Frames(5);
        foreach (string name in new[] { beacon, gate, "ExtractionGate" })
            Assert.That(mission.FindChild(name, true, false), Is.Not.Null, name);
        Assert.That(Get<bool>(mission, "BeaconDestroyed"), Is.False);
        Assert.That(Game.UnlockedLevels, Is.EqualTo(before));
    }

    /// <summary>Destroying a beacon and reaching the exit shows the results panel.</summary>
    [GdUnit4.TestCase]
    public async Task DestroyingEachBeaconOpensTheWayToResults()
    {
        foreach (string path in Operations)
        {
            Node mission = Load(path);
            await Frames();
            Call(mission.FindChild("OperationBeacon", true, false), "TakeDamage", 9999f);
            Assert.That(Get<bool>(mission, "BeaconDestroyed"), Is.True, path);
            var exit = (Node2D)mission.FindChild("ExtractionGate", true, false);
            Node2D player = mission.FindChildren("*", "CharacterBody2D", true, false).OfType<CyberShogun>().Last();
            player.GlobalPosition = exit.GlobalPosition + new Vector2(-30, -60);
            await Physics(12);
            Assert.That(mission.FindChild("ResultsPanel", true, false), Is.Not.Null, path);
            Cleanup();
            await Frames();
        }
    }
}
