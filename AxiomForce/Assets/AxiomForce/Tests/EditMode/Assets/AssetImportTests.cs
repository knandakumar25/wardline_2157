using System.Buffers.Binary;
using System.Text.Json;
using System.Text.RegularExpressions;
using AxiomForce;
using AxiomForce.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Every shipped asset under <c>Resources/assets</c> imports with the project's rules, keeps its pixel size and
/// can be found by its asset path.
/// </summary>
[TestFixture]
public class AssetImportTests
{
    /// <summary>File extensions that count as game assets.</summary>
    private static readonly string[] Included = { ".png", ".mp3", ".ogg", ".wav", ".ttf", ".otf", ".json", ".csv", ".txt", ".md" };

    private static string UnityAssets => Path.GetFullPath(Path.Combine(Application.dataPath, "AxiomForce", "Resources", "assets"));
    private static string RepoDocs => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs"));
    private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    /// <summary>Relative paths (forward slashes) of every shipped asset file.</summary>
    private static List<string> SourceFiles() =>
        Directory.EnumerateFiles(UnityAssets, "*", SearchOption.AllDirectories)
            .Where(f => Included.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Select(f => f.Substring(UnityAssets.Length + 1).Replace('\\', '/'))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();

    /// <summary>Reads width and height from a PNG header (IHDR holds them big-endian at bytes 16 to 23).</summary>
    private static (int w, int h) PngSize(string file)
    {
        byte[] header = new byte[24];
        using (var s = File.OpenRead(file)) TestCompat.ReadExactly(s, header);
        return (BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }

    /// <summary>The path index lists every copied file, plus each converted SpriteFrames file as its <c>.frames</c> path, and is up to date.</summary>
    [Test]
    public void PathIndexListsEveryAssetAndIsCurrent()
    {
        AssetPaths.Invalidate();
        var expected = SourceFiles().Select(p => "app://assets/" + p)
            .Concat(Directory.GetFiles(Path.Combine(UnityAssets, "characters", "rendered"), "*.asset").Select(f => "app://assets/characters/rendered/" + Path.GetFileNameWithoutExtension(f) + ".frames"))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();
        Assert.That(AssetPaths.Paths.OrderBy(p => p, StringComparer.Ordinal).ToList(), Is.EqualTo(expected), "AssetIndex.txt");
        Assert.That(AssetIndexBuilder.CollectPaths(), Is.EqualTo(expected), "files on disk");
    }

    /// <summary>Unity imported each file as the right kind of asset.</summary>
    [Test]
    public void EveryFileImportsAsTheRightType()
    {
        var wrong = new List<string>();
        foreach (string p in SourceFiles())
        {
            string ext = Path.GetExtension(p).ToLowerInvariant();
            Type expected = ext switch
            {
                ".png" => typeof(Texture2D),
                ".mp3" or ".ogg" or ".wav" => typeof(AudioClip),
                ".ttf" or ".otf" => typeof(Font),
                _ => typeof(TextAsset),
            };
            Type? actual = AssetDatabase.GetMainAssetTypeAtPath(AxAssetImport.ResourcesAssetsRoot + p);
            if (actual != expected) wrong.Add($"{p}: {actual?.Name ?? "none"} (expected {expected.Name})");
        }
        Assert.That(wrong, Is.Empty);
    }

    /// <summary>
    /// Every image keeps its source pixel size: the importer reads the same size as the PNG header, never
    /// scales, allows at least that size, and uses the rules in <see cref="AxAssetImport"/>.
    /// </summary>
    [Test]
    public void EveryImageKeepsItsSizeAndTheReferenceImportRules()
    {
        var problems = new List<string>();
        int checkedCount = 0;
        foreach (string p in SourceFiles().Where(p => p.EndsWith(".png")))
        {
            string assetPath = AxAssetImport.ResourcesAssetsRoot + p;
            var imp = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            var (w, h) = PngSize(Path.Combine(UnityAssets, p));
            imp.GetSourceTextureWidthAndHeight(out int sw, out int sh);
            var platform = imp.GetDefaultPlatformTextureSettings();
            bool sliced = imp.userData == AxAssetImport.SlicedMarker;
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);

            if ((sw, sh) != (w, h)) problems.Add($"{p}: source {sw}x{sh} != png {w}x{h}");
            if (platform.maxTextureSize < Math.Max(w, h)) problems.Add($"{p}: max size {platform.maxTextureSize} < {Math.Max(w, h)}");
            if (imp.npotScale != TextureImporterNPOTScale.None) problems.Add($"{p}: npotScale {imp.npotScale}");
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) problems.Add($"{p}: compressed");
            bool glyph = AxAssetImport.IsInputGlyph(p);
            if (imp.mipmapEnabled != glyph) problems.Add($"{p}: mipmaps {imp.mipmapEnabled}, expected {glyph}");
            if (!imp.alphaIsTransparency) problems.Add($"{p}: alphaIsTransparency off");
            if (imp.spritePixelsPerUnit != 100f) problems.Add($"{p}: ppu {imp.spritePixelsPerUnit}");
            if (imp.textureType != TextureImporterType.Sprite) problems.Add($"{p}: type {imp.textureType}");
            if (imp.spriteImportMode != (sliced ? SpriteImportMode.Multiple : SpriteImportMode.Single)) problems.Add($"{p}: sprite mode {imp.spriteImportMode}");
            if (s.spriteMeshType != SpriteMeshType.FullRect) problems.Add($"{p}: mesh {s.spriteMeshType}");
            var expectedFilter = glyph ? FilterMode.Trilinear :
                AxAssetImport.PointFilteredPaths.Contains(p.ToLowerInvariant()) ? FilterMode.Point : FilterMode.Bilinear;
            if (imp.filterMode != expectedFilter) problems.Add($"{p}: filter {imp.filterMode}");
            checkedCount++;
        }
        // 449 earlier PNGs plus the 64 world images of Rio, Reykjavik, Sydney and the Mothership (added 2026-12-18).
        Assert.That(checkedCount, Is.EqualTo(513), "PNG count");
        Assert.That(problems, Is.Empty);
    }

    /// <summary>The six images wider or taller than 2048 px load at their full size (Unity's default cap would shrink them).</summary>
    [Test]
    public void ImagesLargerThan2048LoadAtFullSize()
    {
        var big = SourceFiles().Where(p => p.EndsWith(".png")).Select(p => (p, size: PngSize(Path.Combine(UnityAssets, p))))
            .Where(x => Math.Max(x.size.w, x.size.h) > 2048).ToList();
        Assert.That(big.Count, Is.EqualTo(5));
        foreach (var (p, size) in big)
        {
            var tex = AssetPaths.Load<Texture2D>("app://assets/" + p);
            Assert.That(tex, Is.Not.Null, p);
            Assert.That((tex!.width, tex.height), Is.EqualTo(size), p);
            Resources.UnloadAsset(tex);
        }
    }

    /// <summary>All images listed in <c>docs/art_regeneration.json</c> that exist on disk have the listed size in the Unity copy.</summary>
    [Test]
    public void ArtManifestSizesMatchTheUnityCopy()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoDocs, "art_regeneration.json")));
        var entries = doc.RootElement.GetProperty("groups").EnumerateArray()
            .SelectMany(g => g.GetProperty("images").EnumerateArray())
            .Select(i => (path: i.GetProperty("path").GetString()!, w: i.GetProperty("width").GetInt32(), h: i.GetProperty("height").GetInt32()))
            .Where(e => e.path.StartsWith("assets/") && e.path.EndsWith(".png") && File.Exists(Path.Combine(ProjectFiles.Resources, e.path))).ToList();
        // 324 listed images exist on disk: 323 PNGs and the application icon (.ico, copied in Phase 15).
        Assert.That(entries.Count, Is.EqualTo(323));
        var mismatches = new List<string>();
        foreach (var (path, w, h) in entries)
        {
            string copy = Path.Combine(UnityAssets, path.Substring("assets/".Length));
            if (!File.Exists(copy)) { mismatches.Add(path + ": no Unity copy"); continue; }
            if (PngSize(copy) != (w, h)) mismatches.Add($"{path}: {PngSize(copy)} != {w}x{h}");
        }
        Assert.That(mismatches, Is.Empty);
    }

    /// <summary>Every image listed in the SpriteCook manifest matches its recorded sha12.</summary>
    [Test]
    public void SpriteCookManifestMatchesTheUnityCopies()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "spritecook-assets.json")));
        var files = doc.RootElement.GetProperty("files").EnumerateArray()
            .Select(f => (path: f.GetProperty("path").GetString()!, sha12: f.GetProperty("sha12").GetString()!)).ToList();
        Assert.That(files.Count, Is.EqualTo(324));
        var bad = new List<string>();
        foreach (var (path, sha12) in files)
        {
            string copy = Path.Combine(UnityAssets, path.Substring("assets/".Length));
            if (!File.Exists(copy)) { if (!path.EndsWith(".ico")) bad.Add(path + ": missing"); continue; }   // the .ico belongs to Phase 15
            string actual = TestCompat.ToHexStringLower(TestCompat.Sha256(File.ReadAllBytes(copy))).Substring(0, 12);
            if (actual != sha12) bad.Add($"{path}: {actual} != {sha12}");
        }
        Assert.That(bad, Is.Empty);
    }

    /// <summary>The same Cyber Shogun sprite is shared by the animations that reuse a frame (idle, default, finished, hit).</summary>
    [Test]
    public void ReusedFramesShareOneSprite()
    {
        var d = AssetPaths.Load<SpriteFramesData>("app://assets/characters/rendered/cyber_shogun.frames")!;
        Assert.That(d.Find("hit")!.frames[3].sprite, Is.SameAs(d.Find("idle")!.frames[3].sprite));
        Assert.That(d.Find("falling")!.frames[0].sprite, Is.SameAs(d.Find("jumping")!.frames[0].sprite));
    }

    /// <summary><see cref="AssetPaths"/> returns the right type for each kind of asset and null for the wrong type or an unknown path.</summary>
    [Test]
    public void AssetPathsLoadsEachKindOfAsset()
    {
        Assert.That(AssetPaths.Exists("app://assets/images/level1/ghost_gridlock.png"), Is.True);
        Assert.That(AssetPaths.Exists("app://assets/images/level1/does_not_exist.png"), Is.False);
        Assert.That(AssetPaths.Exists("assets/images/level1/ghost_gridlock.png"), Is.False, "needs the app:// prefix");
        Assert.That(AssetPaths.Exists("app://assets/IMAGES/level1/ghost_gridlock.png"), Is.False, "case sensitive, like an original export");

        Assert.That(AssetPaths.Load<Sprite>("app://assets/images/level1/ghost_gridlock.png"), Is.Not.Null);
        Assert.That(AssetPaths.Load<Texture2D>("app://assets/images/level1/ghost_gridlock.png"), Is.Not.Null);
        Assert.That(AssetPaths.Load<AudioClip>("app://assets/images/level1/ghost_gridlock.png"), Is.Null, "wrong type");
        Assert.That(AssetPaths.Load<Texture2D>("app://assets/nope.png"), Is.Null);
        Assert.That(AssetPaths.Load<AudioClip>("app://assets/audio/sfx/blade_clash.wav"), Is.Not.Null);
        Assert.That(AssetPaths.Load<AudioClip>("app://assets/music/Dystopian_Dawn_FULL_SONG_MusicGPT (2).mp3"), Is.Not.Null, "name with space and parentheses");
        Assert.That(AssetPaths.Load<Font>("app://assets/fonts/Cairo.ttf"), Is.Not.Null);
        Assert.That(AssetPaths.LoadText("app://assets/translations/Translations - Sheet1.csv"), Does.Contain(","));
        Assert.That(AssetPaths.LoadText("app://assets/nope.json"), Is.Null);

        Assert.That(AssetPaths.ToResourcesPath("app://assets/a/b.png"), Is.EqualTo("assets/a/b"));
        Assert.That(AssetPaths.ToResourcesPath("app://assets/a.b/c.d.png"), Is.EqualTo("assets/a.b/c.d"));
        Assert.That(AssetPaths.ToResourcesPath("app://assets/a.b/noext"), Is.EqualTo("assets/a.b/noext"));
        Assert.Throws<ArgumentException>(() => AssetPaths.ToResourcesPath("assets/a.png"));
    }

    /// <summary>Every font has a dynamic TMP asset, and the locale selector font has the original's fallback chain in the original's order.</summary>
    [Test]
    public void FontAssetsExistAndLocaleSelectorChainMatchesReference()
    {
        var fonts = SourceFiles().Where(p => p.StartsWith("fonts/") && (p.EndsWith(".ttf") || p.EndsWith(".otf"))).ToList();
        Assert.That(fonts.Count, Is.EqualTo(21));
        foreach (string f in fonts)
        {
            var asset = Resources.Load<TMP_FontAsset>("assets/fonts/" + Path.GetFileNameWithoutExtension(f) + " SDF");
            Assert.That(asset, Is.Not.Null, f);
            Assert.That(asset!.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Dynamic), f);
        }
        var selector = Resources.Load<TMP_FontAsset>("assets/fonts/LocaleSelectorFont SDF");
        Assert.That(selector, Is.Not.Null);
        Assert.That(selector!.fallbackFontAssetTable.Select(a => a.name),
            Is.EqualTo(AxFontAssets.LocaleSelectorChain.fallbacks.Select(n => Path.GetFileNameWithoutExtension(n) + " SDF")));

    }
}
