using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using System.Collections.Generic;
using System.Linq;

namespace AxiomForce.Tests;

/// <summary>Pure locale identities and placeholder contracts, independent of Godot's native runtime.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class LocaleCatalogTests
{
    /// <summary>Legacy catalog columns and all ISO names resolve to the same stable identities.</summary>
    [GdUnit4.TestCase]
    public void AllSeventeenLanguagesRoundTripWithoutDuplicateSelectors()
    {
        Assert.That(LocaleCatalog.All, Has.Count.EqualTo(17));
        Assert.That(LocaleCatalog.All.Select(x => x.DisplayName).Distinct().Count(), Is.EqualTo(17));
        foreach (var language in LocaleCatalog.All)
        {
            Assert.That(LocaleCatalog.Resolve(language.Key), Is.EqualTo(language));
            Assert.That(LocaleCatalog.Resolve(language.Iso.Replace('_', '-')), Is.EqualTo(language));
        }
    }

    /// <summary>Region/script aliases preserve the two Chinese scripts and historical language codes.</summary>
    [GdUnit4.TestCase("zh-Hant-HK", "traditionalchinese")]
    [GdUnit4.TestCase("zh-Hans-SG", "mandarin")]
    [GdUnit4.TestCase("zh-HK", "traditionalchinese")]
    [GdUnit4.TestCase("zh-CN", "mandarin")]
    [GdUnit4.TestCase("zh", "mandarin")]
    [GdUnit4.TestCase("iw-IL", "hebrew")]
    [GdUnit4.TestCase("in-ID", "indonesian")]
    [GdUnit4.TestCase("fr-CA", "eurofrench")]
    [GdUnit4.TestCase("pt-PT", "brazilianportuguese")]
    [GdUnit4.TestCase("tr-TR", "turkish")]
    [GdUnit4.TestCase("unsupported", "english")]
    public void AliasesUseExplicitLanguageIdentity(string alias, string expected) =>
        Assert.That(LocaleCatalog.Resolve(alias).Key, Is.EqualTo(expected));

    /// <summary>Mandarin must never accidentally select Arabic through a substring match.</summary>
    [GdUnit4.TestCase]
    public void ScriptFontAndDirectionAreExplicit()
    {
        Assert.That(LocaleCatalog.Resolve("mandarin").Font, Is.EqualTo("NotoSansCJKsc-Regular.otf"));
        Assert.That(LocaleCatalog.Resolve("traditionalchinese").Font, Is.EqualTo("NotoSansCJKtc-Regular.otf"));
        Assert.That(LocaleCatalog.All.Where(x => x.Rtl).Select(x => x.Key), Is.EquivalentTo(new[] { "arabic", "hebrew" }));
    }

    /// <summary>Named fields can reorder and repeat while user-supplied braces remain literal.</summary>
    [GdUnit4.TestCase]
    public void PlaceholderValuesAreInsertedOnlyOnce()
    {
        var values = new Dictionary<string, object> { ["name"] = "User {count}", ["count"] = 3 };
        Assert.That(LocalizedTemplate.Fill("{count}: {name} / {count}", values), Is.EqualTo("3: User {count} / 3"));
        Assert.That(LocalizedTemplate.Fill("{unknown}", values), Is.EqualTo("{unknown}"));
    }
}
