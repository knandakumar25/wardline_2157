using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AxiomForce.Tests;

/// <summary>
/// Checks the mission music gain table (assets/audio/music_gain.json) against the MusicPath tracks in
/// scripts/gameplay and the shipped files, without initializing Godot. Parsing tests moved to tests/test_gain_tables.gd (GdUnit4).
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class MusicGainTests
{
    /// <summary>Music gain limit in dB; the GDScript constant <c>MusicGain.MAX_GAIN_DB</c> is asserted equal in tests/test_gain_tables.gd.</summary>
    private const double MaxGainDb = 30;

    /// <summary>Finds the repository root from the test output directory.</summary>
    private static string Root()
    {
        var directory = new DirectoryInfo(Godot.ProjectSettings.GlobalizePath("res://"));
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "project.godot"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Project root is required for music gain checks.");
    }

    /// <summary>
    /// Every MusicPath in scripts/gameplay has a gain, and the table is exactly those tracks plus the 21 Wardline
    /// score cues (menu, exploration, results, credits and the rest, which scripts start by cue name). Every
    /// entry's hash must match the shipped file. A new or changed track fails here until
    /// tools/assets/music_gain.py is re-run.
    /// </summary>
    [GdUnit4.TestCase]
    public void TableCoversTheMissionTracksAndTheWholeScoreAndMatchesShippedFiles()
    {
        string root = Root();
        var pattern = new Regex("MusicPath\\s*=>\\s*\"(res://[^\"]+)\"");
        var tracks = Directory.GetFiles(Path.Combine(root, "scripts/gameplay"), "*.cs")
            .SelectMany(file => pattern.Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))
            .ToHashSet();
        Assert.That(tracks, Has.Count.GreaterThan(1));
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "assets/audio/music_gain.json")));
        var files = table.RootElement.GetProperty("files");
        var listed = files.EnumerateObject().Select(entry => entry.Name).ToHashSet();
        Assert.That(listed, Is.SupersetOf(tracks));
        var score = Directory.GetFiles(Path.Combine(root, "assets/music/wardline"), "*.ogg")
            .Select(file => "res://assets/music/wardline/" + Path.GetFileName(file)).ToHashSet();
        Assert.That(score, Has.Count.EqualTo(21));
        Assert.That(listed, Is.EquivalentTo(score), "the table lists exactly the shipped score files");
        foreach (string resPath in listed)
        {
            string hash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(root, resPath["res://".Length..]))));
            Assert.That(files.GetProperty(resPath).GetProperty("sha256").GetString(), Is.EqualTo(hash), "stale gain for " + resPath);
        }
    }

    /// <summary>Each gain brings its track to the target, capped so its true peak stays at or below the ceiling.</summary>
    [GdUnit4.TestCase]
    public void GainsFollowTheTargetAndPeakCeiling()
    {
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "assets/audio/music_gain.json")));
        var root = table.RootElement;
        double target = root.GetProperty("target_lufs").GetDouble();
        double ceiling = root.GetProperty("ceiling_dbtp").GetDouble();
        // Pinned so a regenerated table with a wrong target, ceiling or limit fails here.
        Assert.That(target, Is.EqualTo(-29.0), "music_gain.py MUSIC_LUFS");
        Assert.That(ceiling, Is.EqualTo(-1.0), "music_gain.py CEILING_DBTP");
        Assert.That(root.GetProperty("max_gain_db").GetDouble(), Is.EqualTo(MaxGainDb), "music_gain.py MAX_GAIN_DB");
        foreach (var entry in root.GetProperty("files").EnumerateObject())
        {
            double gain = entry.Value.GetProperty("gain_db").GetDouble();
            double loudness = entry.Value.GetProperty("loudness_lufs").GetDouble();
            double peak = entry.Value.GetProperty("true_peak_dbtp").GetDouble();
            // Spoken-scene beds (cinematic-act-*) aim 7 LU lower than the other cues.
            double cueTarget = entry.Value.GetProperty("target_lufs").GetDouble();
            Assert.That(cueTarget, Is.EqualTo(entry.Name.Contains("/cinematic-act-") ? -36 : target), entry.Name);
            double expected = Math.Min(Math.Clamp(cueTarget - loudness, -MaxGainDb, MaxGainDb), ceiling - peak);
            Assert.That(gain, Is.EqualTo(expected).Within(.02), entry.Name);
            Assert.That(peak + gain, Is.LessThanOrEqualTo(ceiling + .01), entry.Name);
        }
    }
}
