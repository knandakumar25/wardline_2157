using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using System;
using System.Buffers.Binary;
using System.IO;

namespace AxiomForce.Tests;

/// <summary>
/// Guards the art of the open-world expansion places (Rio de Janeiro, Reykjavik, Sydney and the Xelthara
/// Mothership). Their images were not made through SpriteCook, so they are not listed in <c>docs/art_regeneration.json</c>;
/// this fixture holds them to the same rule instead: every image is a PNG at 384x384.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ExpansionArtTests
{
    /// <summary>The art folder names of the expansion places, matching <see cref="WorldDefinition.Id"/>.</summary>
    public static string[] Places => new[] { "rio", "reykjavik", "sydney", "mothership" };

    /// <summary>The game folder (the one that holds project.godot), found by walking up from the test output.</summary>
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        return dir!.FullName;
    }

    /// <summary>Each place needs 8 landmark images (two per district, in map order) and 8 prop module images.</summary>
    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(Places))]
    public void EveryPlaceHasItsSixteenImagesAtTheStandardSize(string place)
    {
        for (int i = 0; i < 8; i++)
            foreach (var kind in new[] { "module", "landmark" })
            {
                string file = Path.Combine(Root(), "assets", "world", place, $"{kind}_{i}.png");
                Assert.That(File.Exists(file), Is.True, $"{place}/{kind}_{i}.png is missing");
                byte[] header = new byte[24];
                using (var stream = File.OpenRead(file)) stream.ReadExactly(header);
                // PNG signature, then the IHDR chunk holding big-endian width and height at bytes 16-23.
                Assert.That(header.AsSpan(1, 3).SequenceEqual("PNG"u8), Is.True, file + " is not a PNG");
                Assert.That(BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)), Is.EqualTo(384), file + " width");
                Assert.That(BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)), Is.EqualTo(384), file + " height");
            }
    }

    /// <summary>The art folder a city definition points at must be the folder this fixture checks.</summary>
    [GdUnit4.TestCase]
    [GdUnit4.DataPoint(nameof(Places))]
    public void EveryPlaceDefinitionPointsAtItsArtFolder(string place)
    {
        var city = CityRegistry.ById(place);
        Assert.That(city, Is.Not.Null, place);
        Assert.That(city!.ArtFolder, Is.EqualTo($"res://assets/world/{place}/"));
    }
}
