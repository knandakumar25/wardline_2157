using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// Language coverage and live locale changes: the picker, a speaking cutscene, results, bundled glyphs, the
/// roster, the loading screen and Turkish casing. Layout and wording still need a native reader.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WrittenLocalizationTests
{
    private const string Results = "res://scenes/ui/cyber_victory_scorecard.tscn";
    private const string Stats = "RootPanel/MainVBox/StatsGrid/";
    private const string ScoreKey = "UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_EF1F4E5A";

    private string _locale;
    private Input.MouseModeEnum _mouse;

    /// <summary>The locale service autoload.</summary>
    private static Node Service => Autoload<Node>("LocaleService");

    /// <summary>Remembers the locale and cursor.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        _locale = TranslationServer.GetLocale();
        _mouse = Input.MouseMode;
    }

    /// <summary>Frees scenes and restores them.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Cleanup();
        Apply(_locale);
        Input.MouseMode = _mouse;
    }

    private static void Apply(string language) => Call(Service, "ApplyLocale", language);
    private static string Tr(string key) => TranslationServer.Translate(key);
    private static string[] Languages() =>
        ((Godot.Collections.Dictionary)Call(typeof(LocaleService), "GetLanguages")).Values.Select(value => value.AsString()).ToArray();
    private static string FontPath(string language) => (string)Call(typeof(LocaleService), "FontPath", language);

    /// <summary>Settings offers all seventeen languages.</summary>
    [GdUnit4.TestCase]
    public void SettingsExposesSeventeenLanguages()
    {
        var settings = Add(new AudioOptions());
        Assert.That(((Godot.Collections.Dictionary)Get<object>(settings, "Languages")).Count, Is.EqualTo(17));
        Assert.That(Languages(), Has.Length.EqualTo(17));
    }

    /// <summary>Changing language mid-speech changes subtitles without restarting the timeline or the stream.</summary>
    [GdUnit4.TestCase]
    public void LiveSpeechRetranslatesWithoutRestarting()
    {
        var overlay = Add(new TokyoRemembers());
        overlay.SetProcess(false);
        Call(overlay, "Seek", 16.0);
        var player = overlay.GetNode<AudioStreamPlayer>("Speech");
        AudioStream stream = player.Stream;
        var subtitle = overlay.GetNode<Label>("UI/SubtitlePanel/Subtitle");
        var narrative = Autoload<Node>("NarrativeManager");
        foreach (string language in Languages())
        {
            float position = player.GetPlaybackPosition();
            Apply(language);
            Call(overlay, "Seek", 16.0);
            Assert.That(Get<double>(overlay, "Elapsed"), Is.EqualTo(16.0), language);
            Assert.That(player.Stream, Is.SameAs(stream));
            Assert.That(player.Playing, Is.True, language);
            Assert.That(player.GetPlaybackPosition(), Is.GreaterThanOrEqualTo(position), language);
            Assert.That(subtitle.Text, Is.EqualTo(Tr("TOKYO_CUE_3")), language);
            Assert.That(subtitle.IsLayoutRtl(), Is.EqualTo(language is "arabic" or "hebrew"), language);
            Assert.That(Get<object>(narrative, "LoadedLocale").ToString(), Is.EqualTo(language));
            Assert.That(Call(narrative, "GetLevelTitle", 12).ToString(), Is.EqualTo(Tr("MISSION_12_TITLE")), language);
        }
    }

    /// <summary>Results retranslate the score, keep a name with braces, and do not replay the fanfare.</summary>
    [GdUnit4.TestCase]
    public void ResultsRetranslateWithoutReplaying()
    {
        Apply("english");
        Node card = Load(Results);
        Call(card, "ShowScorecard", 350, 4, "User {0}");
        var fanfare = card.GetNode<AudioStreamPlayer>("JinglePlayer");
        AudioStream stream = fanfare.Stream;
        var score = card.GetNode<Label>(Stats + "ScoreLabel");
        Apply("eurofrench");
        Assert.That(score.Text, Is.EqualTo(Tr(ScoreKey).Replace("{0}", "350")));
        Assert.That(card.GetNode<Label>(Stats + "OperativeLabel").Text, Does.Contain("User {0}"));
        float position = fanfare.GetPlaybackPosition();
        Apply("german");
        Assert.That(score.Text, Is.EqualTo(Tr(ScoreKey).Replace("{0}", "350")));
        Assert.That(fanfare.Stream, Is.SameAs(stream));
        Assert.That(fanfare.GetPlaybackPosition(), Is.GreaterThanOrEqualTo(position));
    }

    /// <summary>The script fonts, and the picker's font, have sample glyphs.</summary>
    [GdUnit4.TestCase]
    public void ScriptFontsHaveGlyphs()
    {
        var samples = new[]
        {
            ("arabic", "مرحبا"), ("hebrew", "שלום"), ("thai", "ภาษาไทย"), ("japanese", "東京記憶"),
            ("korean", "기억"), ("mandarin", "记忆"), ("traditionalchinese", "記憶"),
        };
        foreach (var (language, text) in samples)
        {
            var font = GD.Load<Font>(FontPath(language));
            Assert.That(font, Is.Not.Null, language);
            foreach (char character in text)
                Assert.That(font.HasChar(character), Is.True, $"{language} {character}");
        }
        // The picker shows every script at once, even in English.
        var selector = GD.Load<Font>("res://assets/fonts/LocaleSelectorFont.tres");
        foreach (char character in string.Concat(samples.Select(sample => sample.Item2)))
            Assert.That(selector.HasChar(character), Is.True, character.ToString());
    }

    /// <summary>Roster captions and ability fields refresh, and translated buttons still send English animation ids.</summary>
    [GdUnit4.TestCase]
    public void RosterRefreshesAcrossLanguages()
    {
        const string Box = "MainLayout/RightShowcasePanel/VBox/";
        Apply("english");
        Node roster = Load("res://scenes/main_menu/character_selection.tscn");
        Call(roster, "SelectOperative", "Oceanus");
        var badge = roster.GetNode<Label>(Box + "AbilitiesBox/AbilityDescPanel/DescVBox/AbilityBadgeLabel");
        var button = roster.GetNode<Button>(Box + "AbilitiesBox/AbilityButtonsGrid/PrimaryAbilityBtn");
        var status = roster.GetNode(Box + "ShogunArtStudy").GetChild<Label>(1);
        Assert.That(badge.Text, Does.Contain("[PRIMARY]").And.Contain("DMG: 28"));
        Apply("eurofrench");
        Assert.That(badge.Text, Does.Contain(Tr("ABILITY_CATEGORY_PRIMARY")).And.Contain(Tr("Tidal Torrent")));
        Assert.That(badge.Text, Does.Not.Contain("DMG:"));
        Assert.That(button.Text, Does.Contain(Tr("Tidal Torrent")));
        roster.GetNode(Box + "ShogunArtStudy/Actions").GetChild<Button>(1).EmitSignal(BaseButton.SignalName.Pressed);
        Assert.That(status.Text, Does.Contain(Tr("PREVIEW_WALK")));
        Apply("german");
        Assert.That(status.Text, Does.Contain(Tr("PREVIEW_WALK")));
        Assert.That(badge.Text, Does.Contain(Tr("ABILITY_CATEGORY_PRIMARY")));
        Apply("english");
        Assert.That(status.Text, Is.EqualTo("Walk • character preview"));
        Assert.That(badge.Text, Does.Contain("DMG: 28"));
    }

    /// <summary>A language change during loading swaps the title art and keeps the target.</summary>
    [GdUnit4.TestCase]
    public async Task LoadingScreenFollowsTheLanguage()
    {
        const string Target = "res://scenes/main_menu/main_menu.tscn";
        const string Panel = "CenterContainer/MainPanel/VBoxContainer/";
        Apply("japanese");
        Node loading = GD.Load<PackedScene>("res://scenes/main_menu/loading_screen.tscn").Instantiate();
        Set(loading, "TargetScenePath", Target);
        Add(loading);
        loading.SetProcess(false);
        await Seconds(0.35);
        var label = loading.GetNode<Label>(Panel + "LoadingLabel");
        Assert.That(label.Text, Is.EqualTo("INITIALIZING SYSTEM..."));
        Apply("thai");
        var banner = loading.GetNode<TextureRect>(Panel + "TitleLogoBanner");
        string expected = "res://assets/images/axiom_force_title_2d_thai.png";
        if (!ResourceLoader.Exists(expected))
            expected = "res://assets/images/axiom_force_title_2d.png";
        // With no title art at all the banner stays empty.
        if (ResourceLoader.Exists(expected))
            Assert.That(banner.Texture.ResourcePath, Is.EqualTo(expected));
        else
            Assert.That(banner.Texture, Is.Null);
        Assert.That(label.Tr(label.Text).ToString(), Is.EqualTo(Tr("INITIALIZING SYSTEM...")));
        Assert.That(Get<string>(loading, "TargetScenePath"), Is.EqualTo(Target));
        // Polling is off, so the threaded request is consumed here.
        Assert.That(ResourceLoader.LoadThreadedGet(Target), Is.Not.Null);
    }

    /// <summary>English is upper-cased on screen; authored Turkish keeps its dotted and dotless i.</summary>
    [GdUnit4.TestCase]
    public void EnglishUppercasingLeavesTurkishAlone()
    {
        var turkish = new Translation { Locale = "tr" };
        // Made-up keys, so the real roster translations do not compete.
        turkish.AddMessage("Case Probe", "ince");
        turkish.AddMessage("Identity Probe", "Şogun");
        TranslationServer.AddTranslation(turkish);
        try
        {
            Apply("english");
            Node card = Load(Results);
            Call(card, "ShowScorecard", 350, 4, "Case Probe // Identity Probe");
            var label = card.GetNode<Label>(Stats + "OperativeLabel");
            Assert.That(label.Text, Does.Contain("CASE PROBE // IDENTITY PROBE"));
            Apply("turkish");
            Assert.That(label.Text, Does.Contain("ince // Şogun"));
            Apply("english");
            Assert.That(label.Text, Does.Contain("CASE PROBE // IDENTITY PROBE"));
        }
        finally
        {
            Cleanup();
            TranslationServer.RemoveTranslation(turkish);
        }
    }
}
