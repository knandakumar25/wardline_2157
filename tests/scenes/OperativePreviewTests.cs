using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The character dossier's preview stage: it follows the selected operative and its ability buttons.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class OperativePreviewTests
{
    private const string Box = "MainLayout/RightShowcasePanel/VBox/";
    private const string Study = Box + "ShogunArtStudy";

    /// <summary>Name, art id and the four ability names of each operative.</summary>
    private static readonly (string Name, string Id, string[] Abilities)[] Roster =
    {
        ("Cyber Shogun", "cyber_shogun", new[] { "Shogun's Flash", "Kinetic Parry", "Cyber Dash", "Ground Slam" }),
        ("Surya Prime", "surya_prime", new[] { "Solar Shield Bash", "Aegis of the Sun", "Vanguard Dash", "Cosmic Slam" }),
        ("Oceanus", "oceanus", new[] { "Tidal Torrent", "Maelstrom Vortex", "Aqua Jet", "Tidal Crash" }),
        ("Mirage Blade", "mirage_blade", new[] { "Phase Blink", "Holographic Decoy", "Phase Dash", "Mirage Drop" }),
        ("Apex Titan", "apex_titan", new[] { "Tectonic Slam", "Magnetic Tether", "Titan Surge", "Seismic Drop" }),
        ("Aura Phoenicia", "phoenicia", new[] { "Harmonic Pulse", "Prism Reverberation", "Wave Glide", "Cedars' Echo" }),
    };

    /// <summary>Frees the menu.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>The selection screen and its preview.</summary>
    private static (Node Menu, Node Preview) Selection()
    {
        Node menu = Load("res://scenes/main_menu/character_selection.tscn");
        return (menu, menu.GetNode(Study + "/ArtPreview"));
    }

    /// <summary>The preview's current action.</summary>
    private static string Action(Node preview) => Get<object>(preview, "CurrentAction").ToString();

    /// <summary>Each selection switches the preview, which uses the operative's SpriteCook frames when present.</summary>
    [GdUnit4.TestCase]
    public void SelectionSwitchesThePreview()
    {
        var (menu, preview) = Selection();
        foreach (var (name, id, _) in Roster)
        {
            Call(menu, "SelectOperative", name);
            Assert.That(Get<object>(preview, "ActiveOperativeId").ToString(), Is.EqualTo(id));
            Assert.That(menu.GetNode<CanvasItem>(Study).Visible, Is.True);
            Assert.That(menu.GetNode<CanvasItem>(Box + "CardImage").Visible, Is.False);
            Assert.That(Get<bool>(preview, "HasArt"), Is.EqualTo(ResourceLoader.Exists($"res://assets/characters/rendered/{id}.tres")), id);
            Assert.That(Action(preview), Is.EqualTo("Idle"));
        }
        // The hand-drawn study folders stay deleted.
        Assert.That(DirAccess.DirExistsAbsolute("res://assets/characters/hand_drawn"), Is.False);
        Assert.That(DirAccess.DirExistsAbsolute("res://assets/characters/shogun_study"), Is.False);
    }

    /// <summary>Each ability button drives the matching preview slot.</summary>
    [GdUnit4.TestCase]
    public void EveryLoadoutButtonDrivesItsSlot()
    {
        var (menu, preview) = Selection();
        Node buttons = menu.GetNode(Box + "AbilitiesBox/AbilityButtonsGrid");
        Assert.That(menu.GetNode(Study + "/Actions").GetChildCount(), Is.EqualTo(7));
        foreach (var (name, _, abilities) in Roster)
        {
            Call(menu, "SelectOperative", name);
            for (int slot = 0; slot < 4; slot++)
            {
                var button = buttons.GetChild<Button>(slot);
                Assert.That(button.Text, Does.Contain(abilities[slot].ToUpper()));
                button.EmitSignal(BaseButton.SignalName.Pressed);
                Assert.That(Action(preview), Is.EqualTo(abilities[slot]));
                Assert.That(Get<int>(preview, "CurrentAbilitySlot"), Is.EqualTo(slot));
                Call(menu, "PreviewStudyAction", "Idle");
                Call(menu, "PreviewAbility", slot);
                Assert.That(Action(preview), Is.EqualTo(abilities[slot]));
                Assert.That(Get<int>(preview, "CurrentAbilitySlot"), Is.EqualTo(slot));
            }
        }
    }

    /// <summary>Movement cancels the ability, and a new selection does not keep the old action.</summary>
    [GdUnit4.TestCase]
    public void MovementAndSelectionResetThePreview()
    {
        var (menu, preview) = Selection();
        foreach (var (name, _, _) in Roster)
        {
            Call(menu, "SelectOperative", name);
            foreach (string action in new[] { "Idle", "Walk", "Run", "Jump", "Double jump" })
            {
                Call(menu, "PreviewAbility", 0);
                Call(menu, "PreviewStudyAction", action);
                Assert.That(Action(preview), Is.EqualTo(action));
                Assert.That(Get<int>(preview, "CurrentAbilitySlot"), Is.EqualTo(-1));
            }
            Call(menu, "SelectOperative", "Cyber Shogun");
            Assert.That(Action(preview), Is.EqualTo("Idle"));
        }
    }

    /// <summary>Shogun's melee actions remain.</summary>
    [GdUnit4.TestCase]
    public void ShogunMeleeActionsRemain()
    {
        var (menu, preview) = Selection();
        foreach (string action in new[] { "Katana", "Martial strike" })
        {
            Call(menu, "PreviewStudyAction", action);
            Assert.That(Action(preview), Is.EqualTo(action));
        }
    }

    /// <summary>The dossier is one of two panels and contains the preview and Deploy.</summary>
    [GdUnit4.TestCase]
    public async Task DossierContainsPreviewAndDeploy()
    {
        var (menu, preview) = Selection();
        await Frames(2);
        Assert.That(menu.GetNode("MainLayout").GetChildCount(), Is.EqualTo(2));
        Assert.That(menu.HasNode("MainLayout/CenterShowcasePanel"), Is.False);
        Rect2 dossier = menu.GetNode<Control>("MainLayout/RightShowcasePanel").GetGlobalRect();
        Assert.That(dossier.Encloses(((Control)preview).GetGlobalRect()), Is.True);
        Assert.That(dossier.Encloses(menu.GetNode<Control>(Box + "Footer/DeployButton").GetGlobalRect()), Is.True);
    }

    /// <summary>Every focus link from a visible button leads to a visible control.</summary>
    [GdUnit4.TestCase]
    public void FocusLinksStayOnVisibleControls()
    {
        var (menu, _) = Selection();
        Node dossier = menu.GetNode("MainLayout/RightShowcasePanel");
        var primary = menu.GetNode<Control>(Box + "AbilitiesBox/AbilityButtonsGrid/PrimaryAbilityBtn");
        foreach (var (name, _, _) in Roster)
        {
            Call(menu, "SelectOperative", name);
            var roster = primary.GetNode<Button>(primary.FocusNeighborLeft);
            Assert.That(roster.Text, Does.Contain(name));
            Assert.That(roster.GetNode<Button>(roster.FocusNeighborRight).Text, Is.EqualTo("Idle"));
            foreach (var button in dossier.FindChildren("*", "Button", true, false).Cast<Button>().Where(b => b.IsVisibleInTree()))
                foreach (NodePath path in new[]
                {
                    button.FocusNeighborLeft, button.FocusNeighborRight, button.FocusNeighborTop,
                    button.FocusNeighborBottom, button.FocusNext, button.FocusPrevious,
                })
                    Assert.That(button.GetNode<Control>(path).IsVisibleInTree(), Is.True, $"{button.Name} -> {path}");
        }
    }
}
