using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Small interface pieces: title art, subtitle layout, buttons, dropdown, bubble, artwork and scorecard.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class UiBasicsTests
{
    private string _locale = "";

    /// <summary>Uses English and remembers the language.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        _locale = TranslationServer.GetLocale();
        TranslationServer.SetLocale("en");
    }

    /// <summary>Restores the language and frees the pieces.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        TranslationServer.SetLocale(_locale);
        Cleanup();
    }

    /// <summary>The English title picture, and no texture for a missing file.</summary>
    [GdUnit4.TestCase]
    public void TitleLogoAndOptionalArt()
    {
        Assert.That(TitleLogo.GetLocalizedTitle2DPath(), Is.EqualTo("res://assets/images/axiom_force_title_2d.png"));
        Assert.That(OptionalArt.Texture("res://assets/images/does_not_exist.png"), Is.Null);
    }

    /// <summary>Subtitles sit in the lower band with a readable font size.</summary>
    [GdUnit4.TestCase]
    public void SubtitleLayout()
    {
        var panel = Own(new PanelContainer());
        CinematicOwnership.LayoutSubtitles(panel);
        Assert.That(panel.AnchorLeft, Is.EqualTo(0.08f).Within(0.0001f));
        Assert.That(panel.AnchorBottom, Is.EqualTo(0.96f).Within(0.0001f));
        Assert.That(CinematicOwnership.SubtitleFont(Add(new Control())), Is.InRange(22, 56));
    }

    /// <summary>Restoring ownership twice is harmless.</summary>
    [GdUnit4.TestCase]
    public void CinematicOwnershipRestoreIsIdempotent()
    {
        var node = Add(new Node());
        var ownership = new CinematicOwnership(node);
        ownership.Restore();
        ownership.Restore();
        Assert.That(GodotObject.IsInstanceValid(node), Is.True);
    }

    /// <summary>The stat bar takes its name and value.</summary>
    [GdUnit4.TestCase]
    public void StatBarSetStat()
    {
        var bar = Add(new SegmentedStatBar());
        bar.SetStat("POWER", 40f);
        Assert.That((bar.StatName, bar.Value), Is.EqualTo(("POWER", 40f)));
    }

    /// <summary>The button shows its text and ignores presses while disabled.</summary>
    [GdUnit4.TestCase]
    public async Task CyberButtonPress()
    {
        var button = Add(new CyberButton { MainText = "PLAY" });
        await Frames();
        Assert.That(button.GetNode<Label>("LabelOverlay/MainLabel").Text, Is.EqualTo("PLAY"));
        int presses = 0;
        button.Pressed += () => presses++;
        button.GrabFocus();
        var accept = new InputEventAction { Action = "ui_accept", Pressed = true };
        button._UnhandledInput(accept);
        Assert.That(presses, Is.EqualTo(1));
        button.IsDisabled = true;
        button._UnhandledInput(accept);
        Assert.That(presses, Is.EqualTo(1));
    }

    /// <summary>The dropdown selects by text, ignores a bad index and clears.</summary>
    [GdUnit4.TestCase]
    public void DropdownSelection()
    {
        var dropdown = Add(new CyberDropdown());
        dropdown.AddItem("English");
        dropdown.AddItem("Deutsch");
        Assert.That(dropdown.SelectedValue, Is.EqualTo("English"));
        dropdown.SelectItemByText("Deutsch");
        Assert.That(dropdown.SelectedIndex, Is.EqualTo(1));
        dropdown.SelectedIndex = 9;
        Assert.That(dropdown.SelectedIndex, Is.EqualTo(1));
        dropdown.Clear();
        Assert.That(dropdown.SelectedValue, Is.EqualTo(""));
    }

    /// <summary>A line types until completed.</summary>
    [GdUnit4.TestCase]
    public void DialogueBubbleWithoutSceneNodes()
    {
        var bubble = Add(new CyberDialogueBubble());
        bubble.SetDialogueLine("Hello", "Test");
        Assert.That(bubble.IsTyping, Is.True);
        bubble.CompleteTyping();
        Assert.That(bubble.IsTyping, Is.False);
    }

    /// <summary>Missing cues leave the authored focus; a real cue file moves it.</summary>
    [GdUnit4.TestCase]
    public void CampaignArtworkFocus()
    {
        const string none = "res://assets/audio/does_not_exist/", bastion = "res://assets/cutscenes/apex_bastion_intro/";
        Assert.That(CampaignArtwork.Focus(none, 3f, new Vector2(100, 200)), Is.EqualTo(new Vector2(100, 200)));
        Assert.That(CampaignArtwork.Available("no_such_family", none), Is.False);
        Assert.That(CampaignArtwork.FamilyPath("x"), Is.EqualTo("res://assets/environments/later_campaign/x/"));
        var cues = Json.ParseString(Godot.FileAccess.GetFileAsString(bastion + "cues.json")).AsGodotArray();
        bool moved = cues.Select(cue => cue.AsGodotDictionary())
            .Any(cue => CampaignArtwork.Focus(bastion, (float)((cue["start"].AsDouble() + cue["end"].AsDouble()) / 2 + 2), Vector2.One) != Vector2.One);
        Assert.That(moved, Is.True);
    }

    /// <summary>Five attributions and the credits cue.</summary>
    [GdUnit4.TestCase]
    public void CreditsAttributions()
    {
        Assert.That(CampaignCredits.Attributions.Length, Is.EqualTo(5));
        Assert.That(CampaignCredits.CuePath, Is.EqualTo("res://assets/music/wardline/credits.ogg"));
    }

    /// <summary>Score and combo give the S, A and B ranks.</summary>
    [GdUnit4.TestCase]
    public void ScorecardGrades()
    {
        var card = new CyberVictoryScorecard();
        var root = new Control { Name = "RootPanel" };
        var box = new VBoxContainer { Name = "MainVBox" };
        var rank = new Control { Name = "RankPanel" };
        var label = new Label { Name = "RankLabel" };
        card.AddChild(root);
        root.AddChild(box);
        box.AddChild(rank);
        rank.AddChild(label);
        Add(card);
        foreach (var (score, combo, grade) in new[] { (130, 3, "S RANK"), (60, 1, "A RANK"), (10, 0, "B RANK") })
        {
            card.ShowScorecard(score, combo);
            Assert.That(label.Text, Does.StartWith(grade));
        }
    }
}
