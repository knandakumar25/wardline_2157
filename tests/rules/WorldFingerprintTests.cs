using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace AxiomForce.Tests;

/// <summary>
/// Guards the Los Angeles world against change while worlds become data. The expected value was
/// recorded from the code as it stood before the multi-city refactor, so any difference in
/// geography, terrain or generated props fails here instead of silently moving a player's world.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldFingerprintTests
{
    /// <summary>SHA-256 of the Los Angeles fingerprint text. Recorded again when the walk-in buildings cleared props from their doors.</summary>
    private const string Expected = "619B239AC2650B19E3C85394C8110747ABF65E69C1BEFF7D8855A52749FA21ED";

    /// <summary>Spread of surface and underground chunks: corners, river, reservoir, cities, elevators, rail.</summary>
    private static readonly ChunkAddress[] Samples =
    {
        new(0, 0), new(999, 999), new(375, 125), new(343, 343), new(250, 250), new(343, 593),
        new(468, 500), new(600, 843), new(990, 400), new(500, 843), new(343, 345, 1), new(593, 843, 2)
    };

    /// <summary>
    /// A point printed the way the original point type printed itself (it listed its chunk), so the
    /// recorded hashes still compare the same map data.
    /// </summary>
    private static string Old(WorldPoint p) =>
        $"WorldPoint {{ X = {p.X}, Y = {p.Y}, Layer = {p.Layer}, Chunk = {new ChunkAddress((int)Math.Floor(p.X / 128), (int)Math.Floor(p.Y / 128), p.Layer)} }}";

    /// <summary>Builds a stable text description of the catalog and the sampled generated chunks.</summary>
    private static string Describe()
    {
        var text = new StringBuilder();
        text.AppendLine($"{WorldCatalog.Identity}|{WorldCatalog.Size}|{WorldCatalog.RegionSize}|{WorldCatalog.ChunkSize}");
        foreach (var r in WorldCatalog.Regions) text.AppendLine($"R{r.Id}|{r.Name}|{r.Biome}");
        foreach (var s in WorldCatalog.Stations) text.AppendLine($"S{s.Id}|{Old(s.Position)}");
        foreach (var e in WorldCatalog.Entrances) text.AppendLine($"E{e.Mission}|{Old(e.Position)}");
        foreach (var l in WorldCatalog.Landmarks) text.AppendLine($"L{l.Id}|{l.Name}|{l.Kind}|{Old(l.Position)}");
        foreach (var e in WorldCatalog.Elevators) text.AppendLine($"V{Old(e)}");
        foreach (var a in Samples)
        {
            var chunk = WorldGeneration.Generate(a);
            text.AppendLine($"C{a}|{Convert.ToHexString(chunk.Terrain)}");
            foreach (var p in chunk.Props) text.AppendLine($"P{p}");
        }
        return text.ToString().Replace("\r", "");
    }

    /// <summary>SHA-256 of Kyoto's fingerprint text. Recorded again when the city was fenced to 10 × 10 km.</summary>
    private const string ExpectedKyoto = "0AE19C75C47F257C6930A362E3848323D863BC7DF495CDA4C6F0C5009A464387";

    /// <summary>Describes Kyoto's geography, authored positions, written lines and sampled generated chunks.</summary>
    private static string DescribeKyoto()
    {
        var kyoto = KyotoCity.Definition;
        var text = new StringBuilder($"{kyoto.Identity}|{kyoto.Size}|{Old(kyoto.Skyport)}\n");
        foreach (var r in kyoto.Regions) text.AppendLine($"R{r.Id}|{r.Name}|{r.Biome}");
        foreach (var s in kyoto.Stations) text.AppendLine($"S{s.Id}|{Old(s.Position)}");
        foreach (var l in kyoto.Landmarks) text.AppendLine($"L{l.Id}|{l.Name}|{l.Kind}|{Old(l.Position)}");
        foreach (var r in kyoto.Content.Residents) text.AppendLine($"N{r.Id}|{Old(r.DayLocation)}|{Old(r.EveningLocation)}|{r.GreetingDialogue}");
        foreach (var q in kyoto.Content.Quests)
            foreach (var o in q.Objectives)
            {
                var talk = WorldDialogueCatalog.ForObjective(o);
                text.AppendLine($"O{q.Id}|{o.Id}|{o.Type}|{Old(o.TargetLocation)}|{talk.Speaker}|{string.Join("/", talk.Lines)}");
            }
        for (int x = 0; x < 250; x += 37)
            for (int y = 0; y < 250; y += 37)
            {
                var chunk = WorldGeneration.Generate(new ChunkAddress(x, y), kyoto);
                text.AppendLine($"C{x},{y}|{Convert.ToHexString(chunk.Terrain)}");
                foreach (var p in chunk.Props) text.AppendLine($"P{p}");
            }
        return text.ToString().Replace("\r", "");
    }

    /// <summary>Kyoto must be unchanged by later shared-city work.</summary>
    [GdUnit4.TestCase]
    public void KyotoMatchesRecordedFingerprint() =>
        Assert.That(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(DescribeKyoto()))), Is.EqualTo(ExpectedKyoto));

    /// <summary>Los Angeles geography and generation must stay byte-for-byte identical.</summary>
    [GdUnit4.TestCase]
    public void LosAngelesMatchesPreRefactorFingerprint()
    {
        string actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Describe())));
        Assert.That(actual, Is.EqualTo(Expected));
    }
}
