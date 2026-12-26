using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The music and voice gain tables.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class GainTableTests
{
    /// <summary>Gains are clamped to the voice limit; malformed entries and wrong shapes give no gain.</summary>
    [GdUnit4.TestCase]
    public void VoiceParseClampsGainsAndToleratesWrongShapes()
    {
        var gains = VoiceGain.Parse("{\"files\": {\"res://a.mp3\": {\"gain_db\": 30}, \"res://b.mp3\": {\"gain_db\": -2.5}, \"res://c.mp3\": {}, \"res://d.mp3\": 4}}");
        Assert.That(gains["res://a.mp3"], Is.EqualTo(VoiceGain.MaxGainDb));
        Assert.That(gains["res://b.mp3"], Is.EqualTo(-2.5f));
        Assert.That(gains.ContainsKey("res://c.mp3") || gains.ContainsKey("res://d.mp3"), Is.False);
        foreach (string json in new[] { "{}", "{\"files\": []}", "[]" })
            Assert.That(VoiceGain.Parse(json), Is.Empty, json);
    }

    /// <summary>The music limit is wider than the voice limit.</summary>
    [GdUnit4.TestCase]
    public void MusicParseUsesTheMusicLimit()
    {
        var gains = MusicGain.Parse("{\"files\": {\"res://a.mp3\": {\"gain_db\": -40}, \"res://b.ogg\": {\"gain_db\": -17.7}}}");
        Assert.That(gains["res://a.mp3"], Is.EqualTo(-MusicGain.MaxGainDb));
        Assert.That(gains["res://b.ogg"], Is.EqualTo(-17.7f).Within(0.001f));
    }

    /// <summary>The limits match the generators.</summary>
    [GdUnit4.TestCase]
    public void LimitsMatchTheGenerators()
    {
        Assert.That(VoiceGain.MaxGainDb, Is.EqualTo(12f));
        Assert.That(MusicGain.MaxGainDb, Is.EqualTo(30f));
    }

    /// <summary>Invalid JSON gives an empty table instead of an error.</summary>
    [GdUnit4.TestCase]
    public void InvalidJsonGivesAnEmptyTable() => Assert.That(GainTable.Parse("{not json"), Is.Empty);

    /// <summary>A missing table file gives 0 dB and no entries.</summary>
    [GdUnit4.TestCase]
    public void MissingTableGivesZeroDb()
    {
        var table = new GainTable("res://does_not_exist.json");
        Assert.That(table.GainDb("res://x.ogg"), Is.EqualTo(0f));
        Assert.That(table.Contains("res://x.ogg"), Is.False);
    }

    /// <summary>Real shipped entries load through the lazy table.</summary>
    [GdUnit4.TestCase]
    public void ShippedMusicTableLoads()
    {
        var table = new GainTable(MusicGain.TablePath, MusicGain.MaxGainDb);
        string first = MusicGain.Parse(Godot.FileAccess.GetFileAsString(MusicGain.TablePath)).Keys.First();
        Assert.That(table.Contains(first), Is.True);
    }

    /// <summary>
    /// Each of the twelve campaign missions names its own score as a literal (docs/agents/godot.md), and every
    /// score has a gain row, so nothing plays at the raw file level.
    /// </summary>
    [GdUnit4.TestCase]
    public void EveryCampaignScoreIsLiteralAndHasAGain()
    {
        var literal = new Regex("MusicPath => \"(res://assets/music/wardline/mission-\\d\\d\\.ogg)\"");
        var scores = DirAccess.GetFilesAt("res://scripts/gameplay")
            .Where(file => file.EndsWith(".cs"))
            .SelectMany(file => literal.Matches(Godot.FileAccess.GetFileAsString("res://scripts/gameplay/" + file)))
            .Select(match => match.Groups[1].Value)
            .ToList();
        var expected = Enumerable.Range(1, 12).Select(number => $"res://assets/music/wardline/mission-{number:00}.ogg").ToList();
        Assert.That(scores, Is.EquivalentTo(expected));
        var gains = MusicGain.Parse(Godot.FileAccess.GetFileAsString(MusicGain.TablePath));
        Assert.That(expected.Where(score => !gains.ContainsKey(score)), Is.Empty);
    }
}
