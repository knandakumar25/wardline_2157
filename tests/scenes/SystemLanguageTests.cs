using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Starting in the system language: locale matching, the saved pick and saving settings. Uses an in-memory store.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class SystemLanguageTests
{
    private string _locale = "", _system = "";

    private static Global Game => Autoload<Global>("Global");
    private static SessionManager Sessions => Autoload<SessionManager>("SessionManager");

    /// <summary>Uses a throwaway store and remembers the language to restore.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        _locale = TranslationServer.GetLocale();
        _system = Game.SystemLocale;
        Sessions.UseInMemoryStoreForTests();
        Sessions.LoadAccount();
    }

    /// <summary>Restores the real store and the language.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Set(Game, "SystemLocale", _system);
        Autoload<LocaleService>("LocaleService").ApplyLocale(_locale);
        Sessions.UseServiceStore();
    }

    /// <summary>OS locale names map to the game's languages; anything else is English.</summary>
    [GdUnit4.TestCase]
    public void SystemLocalesMapToTheGameLanguages()
    {
        (string, string)[] expected = { ("es_MX", "spanish"), ("pt_PT", "brazilianportuguese"), ("zh_Hans_HK", "mandarin"),
            ("zh_HK", "traditionalchinese"), ("zh_Hant_CN", "traditionalchinese"), ("he_IL", "hebrew"), ("sv_SE", "english") };
        foreach (var (locale, key) in expected)
            Assert.That(LocaleCatalog.Resolve(locale).Key, Is.EqualTo(key), locale);
    }

    /// <summary>With no pick the system language applies; a pick wins over it.</summary>
    [GdUnit4.TestCase]
    public void SavedPickWinsOverTheSystemLanguage()
    {
        Set(Game, "SystemLocale", "ja_JP");
        Game.ApplySavedLanguage(new Godot.Collections.Dictionary());
        Assert.That(TranslationServer.GetLocale(), Is.EqualTo("ja"));
        Game.ApplySavedLanguage(new Godot.Collections.Dictionary { { "language", "german" } });
        Assert.That(TranslationServer.GetLocale(), Is.EqualTo("de"));
    }

    /// <summary>Saving the language keeps the display mode, and the other way round.</summary>
    [GdUnit4.TestCase]
    public void SettingsAreSavedTogether()
    {
        Game.SaveLanguage("french");
        Game.SaveUserSettings();
        Game.SaveLanguage("thai");
        var data = Sessions.ReadState("user_settings");
        Assert.That(data.TryGetValue("language", out var language) ? language.AsString() : "", Is.EqualTo("thai"));
        Assert.That(data.TryGetValue("display_mode", out var mode) ? mode.AsString() : "", Is.EqualTo(Game.CurrentDisplayMode));
    }
}
