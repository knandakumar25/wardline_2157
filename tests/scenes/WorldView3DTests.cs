using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The open world's 3D picture follows the 2D simulation, in unsaved preview.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldView3DTests
{
    private int _session;

    /// <summary>Selects no campaign, so nothing is saved.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        Cleanup();
        _session = Autoload<SessionManager>("SessionManager").CurrentSessionId;
        Autoload<SessionManager>("SessionManager").CurrentSessionId = -1;
    }

    /// <summary>Frees the world and restores the selection.</summary>
    [GdUnit4.AfterTest]
    public async Task After()
    {
        Cleanup();
        await Frames();
        Autoload<SessionManager>("SessionManager").CurrentSessionId = _session;
    }

    /// <summary>Chunks, markers, the hero and a drone all appear, and follow a move and a flight.</summary>
    [GdUnit4.TestCase]
    public async Task MirrorsChunksMarkersHeroAndDrones()
    {
        var world = (NeoKyotoWorld)Load("res://scenes/world/neo_kyoto.tscn");
        var view = world.GetNode<WorldView3D>("WorldView3D");
        foreach (string city in new[] { "", "kyoto" })
        {
            if (city.Length > 0)
                Assert.That(world.PreviewTravel(city), Is.True);
            await Frames(90);
            view.Sync();
            Assert.That(world.ResidentChunks, Is.GreaterThan(0));
            Assert.That(view.ChunkCount, Is.EqualTo(world.ResidentChunks), city);
            Assert.That(view.MarkerCount, Is.EqualTo(world.Markers.Count), city);
            Vector2 player = world.GetNode<ExplorationPlayer>("ExplorationPlayer").Position;
            Assert.That(view.HeroPosition, Is.EqualTo(WorldView3D.Ground(player)), city);
        }
        WorldPoint at = world.PositionMetres;
        Assert.That(world.PreviewSpawnHostile(at.X + 20, at.Y), Is.True);
        view.Sync();
        Assert.That(view.DroneCount, Is.EqualTo(1));
    }

    /// <summary>The world clock's weather is drawn, and the covered 2D picture is not.</summary>
    [GdUnit4.TestCase]
    public async Task DrawsWeatherAndHidesTheFlatPicture()
    {
        var world = (NeoKyotoWorld)Load("res://scenes/world/neo_kyoto.tscn");
        var view = world.GetNode<WorldView3D>("WorldView3D");
        await Frames(30);
        Assert.That(world.Visible, Is.False);
        foreach ((double minutes, WeatherState weather) in new[] { (28.0, WeatherState.Rain), (36.0, WeatherState.Fog) })
        {
            world.PreviewSetWorldMinutes(minutes);
            view.Sync();
            Assert.That(view.Weather, Is.EqualTo(weather));
        }
        Assert.That(WorldView3D.EraColour(DistrictEra.Liberated), Is.Not.EqualTo(WorldView3D.EraColour(DistrictEra.PreMission)));
    }

    /// <summary>Each city has its own landscape, and Los Angeles goes by district.</summary>
    [GdUnit4.TestCase]
    public void CitiesHaveTheirOwnLandscape()
    {
        Assert.That(WorldView3D.Landscape("mothership", "forest"), Is.EqualTo("deck"));
        Assert.That(WorldView3D.Landscape("dubai", "coast"), Is.EqualTo("desert"));
        Assert.That(WorldView3D.Landscape("los_angeles", "highland"), Is.EqualTo("highland"));
        Assert.That(WorldView3D.GroundColour("tundra"), Is.Not.EqualTo(WorldView3D.GroundColour("tropical")));
    }
}
