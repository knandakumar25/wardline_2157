using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The catalog sizes stated in the design documents hold.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldCatalogSizeTests
{
    /// <summary>The counts of quests, residents, places and cities.</summary>
    [GdUnit4.TestCase]
    public void CatalogSizes()
    {
        Assert.That(WorldContentCatalog.Quests.Count, Is.EqualTo(72));
        Assert.That(WorldContentCatalog.Residents.Count, Is.EqualTo(48));
        Assert.That(WorldContentCatalog.Interiors.Count, Is.EqualTo(18));
        Assert.That(WorldContentCatalog.Pockets.Count, Is.EqualTo(64));
        Assert.That(WorldContentCatalog.Challenges.Count, Is.EqualTo(48));
        Assert.That(WorldContentCatalog.SideOperations.Count, Is.EqualTo(16));
        Assert.That(WorldQuestRules.PlayableQuests.Count, Is.EqualTo(8));
        Assert.That(CityRegistry.All.Count, Is.EqualTo(11));
    }
}
