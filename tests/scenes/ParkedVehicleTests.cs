using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;
using static Wardline.SceneTest;
using Assert = NUnit.Framework.Assert;

namespace Wardline;

/// <summary>The cars and motorbikes along the streets.</summary>
[TestSuite, RequireGodotRuntime]
public class ParkedVehicleTests
{
    /// <summary>Removes the world after each test.</summary>
    [AfterTest]
    public void After() => Cleanup();

    /// <summary>Every stretch of street in every city has a vehicle close by.</summary>
    [TestCase]
    public void EveryStreetHasVehicles()
    {
        var parking = new ParkedVehicles();
        foreach (string id in new[] { "los-angeles", "kyoto", "mumbai", "honolulu", "dubai", "luanda", "beirut", "rio", "reykjavik", "sydney" })
        {
            WorldDefinition city = CityRegistry.ById(id);
            double low = city.PlayMax > city.PlayMin ? city.PlayMin : 40000, high = city.PlayMax > city.PlayMin ? city.PlayMax : 48000;
            int chunks = 0, served = 0;
            for (int x = (int)(low / 128) + 1; x < (int)(high / 128) - 1; x += 3)
                for (int y = (int)(low / 128) + 1; y < (int)(high / 128) - 1; y += 3)
                {
                    if (city.Water(new WorldPoint(x * 128 + 64, y * 128 + 64, 0)))
                        continue;
                    chunks++;
                    served += parking.In(city, new Vector3I(x, y, 0)).Any() ? 1 : 0;
                }
            Assert.That(served, NUnit.Framework.Is.GreaterThanOrEqualTo(chunks * 9 / 10), $"{id}: {served} of {chunks}");
        }
    }

    /// <summary>Taking one empties its place; getting out leaves it where the driver stopped.</summary>
    [TestCase]
    public async Task TakeAndLeave()
    {
        NeoKyotoWorld world = Add(new NeoKyotoWorld());
        await Frames(60);
        var player = (ExplorationPlayer)world.FindChild("ExplorationPlayer", true, false);
        WorldDefinition city = world.Definition;
        ParkedVehicle car = world.Parking.In(city, new Vector3I(343, 343, 0)).First(v => v.Car);
        world.PreviewPlace(car.At.X - 3, car.At.Y);
        await Frames(10);
        world.UseVehicle();
        AssertThat(player.IsDriving).IsTrue();
        Assert.That(world.Parking.In(city, new Vector3I(343, 343, 0)), NUnit.Framework.Has.None.EqualTo(car));
        world.UseVehicle();
        AssertThat(player.IsRidingBike).IsFalse();
        ParkedVehicle left = world.Parking.Near(city, world.PositionMetres);
        Assert.That(left, NUnit.Framework.Is.Not.Null);
        AssertThat(left.Car).IsTrue();
    }
}
