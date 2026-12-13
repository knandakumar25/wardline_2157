using AxiomForce;
using System.Text.Json;
using UnityEditor;
using UnityEngine;

/// <summary>Checks the soundtrack catalog, imported streams and the decoded-file gain table.</summary>
public class MusicGainTests
{
    /// <summary>Checks that the shared parser applies the wider score gain limit.</summary>
    [Test]
    public void ParseUsesTheMusicLimit()
    {
        var gains = MusicGain.Parse("""{"files": {"app://a.mp3": {"gain_db": -40}, "app://b.ogg": {"gain_db": -17.7}}}""");
        Assert.That(gains["app://a.mp3"], Is.EqualTo(-MusicGain.MaxGainDb));
        Assert.That(gains["app://b.ogg"], Is.EqualTo(-17.7f));
    }

    /// <summary>Verifies every stable ID resolves to a distinct stereo Vorbis stream of the approved duration.</summary>
    [Test]
    public void ScoreCatalogResolvesDistinctStreamingClipsAndCurrentGains()
    {
        string root = ProjectFiles.Resources;
        var ids = WardlineScore.CueIds().ToArray();
        Assert.That(ids.Distinct().Count(), Is.EqualTo(21));
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "assets/audio/music_gain.json")));
        var files = table.RootElement.GetProperty("files");
        Assert.That(files.EnumerateObject().Select(entry => entry.Name), Is.EquivalentTo(ids.Select(WardlineScore.PathFor)));
        var hashes = new System.Collections.Generic.HashSet<string>();
        foreach (string id in ids)
        {
            string path = WardlineScore.PathFor(id);
            var clip = AssetPaths.Load<AudioClip>(path);
            Assert.That(clip, Is.Not.Null, path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
            Assert.That(clip.channels, Is.EqualTo(2), path);
            Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming), path);
            Assert.That(importer.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis), path);
            if (id == WardlineScore.Credits) Assert.That(clip.length, Is.EqualTo(45f).Within(.15f), path);
            else if (id.StartsWith("mission-")) Assert.That(clip.length, Is.InRange(100f, 120f), path);
            else Assert.That(clip.length, Is.InRange(60f, 90f), path);
            string hash = TestCompat.ToHexStringLower(TestCompat.Sha256(File.ReadAllBytes(Path.Combine(root, path["app://".Length..]))));
            Assert.That(hashes.Add(hash), Is.True, "duplicate score audio " + path);
            Assert.That(files.GetProperty(path).GetProperty("sha256").GetString(), Is.EqualTo(hash), "stale gain " + path);
        }
    }

    /// <summary>Checks the gain correction against the two loudness targets and a shared true-peak ceiling.</summary>
    [Test]
    public void GainsFollowTheTargetAndPeakCeiling()
    {
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(ProjectFiles.Resources, "assets/audio/music_gain.json")));
        var root = table.RootElement;
        double target = root.GetProperty("target_lufs").GetDouble();
        double ceiling = root.GetProperty("ceiling_dbtp").GetDouble();
        Assert.That(target, Is.EqualTo(-29.0));
        Assert.That(ceiling, Is.EqualTo(-1.0));
        Assert.That(root.GetProperty("max_gain_db").GetDouble(), Is.EqualTo(MusicGain.MaxGainDb));
        foreach (var entry in root.GetProperty("files").EnumerateObject())
        {
            double gain = entry.Value.GetProperty("gain_db").GetDouble();
            double loudness = entry.Value.GetProperty("loudness_lufs").GetDouble();
            double peak = entry.Value.GetProperty("true_peak_dbtp").GetDouble();
            double cueTarget = entry.Value.GetProperty("target_lufs").GetDouble();
            Assert.That(cueTarget, Is.EqualTo(entry.Name.Contains("/cinematic-act-") ? -36 : target), entry.Name);
            double expected = Math.Min(Math.Clamp(cueTarget - loudness, -MusicGain.MaxGainDb, MusicGain.MaxGainDb), ceiling - peak);
            Assert.That(gain, Is.EqualTo(expected).Within(.02), entry.Name);
            Assert.That(peak + gain, Is.LessThanOrEqualTo(ceiling + .01), entry.Name);
        }
    }
}