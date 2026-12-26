using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The menu's screens and helpers, built in code or from their scenes.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class MainMenuScreenTests
{
    /// <summary>Frees the screens.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    private static T Scene<T>(string name) where T : Node => GD.Load<PackedScene>($"res://scenes/main_menu/{name}.tscn").Instantiate<T>();

    /// <summary>Without a campaign there are no side missions, and the empty panel can be closed.</summary>
    [GdUnit4.TestCase]
    public void SideMissionsEmptyState()
    {
        Assert.That(SideMissionsPanel.LoadEntries(), Is.Empty);
        var panel = Add(new SideMissionsPanel());
        Call(panel, "Show", (IReadOnlyList<SideMissionEntry>)new List<SideMissionEntry>(), "");
        var overlay = panel.GetNode("SideMissionsPanel");
        Assert.That(overlay.FindChild("Close", true, false), Is.Not.Null);
        Call(panel, "Close");
    }

    /// <summary>Cancelling and closing hide the right popups.</summary>
    [GdUnit4.TestCase]
    public void SessionPopupVisibility()
    {
        var ui = Add(new MenuSessionUI());
        var panels = new[] { new Panel(), new Panel(), new Panel() };
        foreach (var panel in panels) ui.AddChild(panel);
        var (fresh, resume, confirm) = (panels[0], panels[1], panels[2]);
        var sessions = new VBoxContainer();
        ui.AddChild(sessions);
        var label = new Label();
        ui.AddChild(label);
        ui.Initialize(fresh, resume, sessions, null, confirm, label);
        foreach (var panel in panels) panel.Visible = true;
        ui.CancelNewGame();
        Assert.That((fresh.Visible, resume.Visible), Is.EqualTo((false, true)));
        ui.CloseAll();
        Assert.That(resume.Visible || confirm.Visible, Is.False);
        ui.CancelAction();
        Assert.That((confirm.Visible, resume.Visible), Is.EqualTo((false, true)));
    }

    /// <summary>The upgrade screen shows level 1 for a new operative and its back button closes it.</summary>
    [GdUnit4.TestCase]
    public void UpgradeScreenRefreshAndClose()
    {
        var screen = Add(Scene<OperativeUpgradeScreen>("operative_upgrade_screen"));
        screen.OpenForOperative("Cyber Shogun");
        Assert.That(screen.GetNode<Label>("MainVBox/TopCard/VBox/LevelRow/LevelBadge").Text, Does.Contain("LVL 01"));
        bool closed = false;
        screen.Closed += () => closed = true;
        screen.GetNode<Button>("Header/BackBtn").EmitSignal(BaseButton.SignalName.Pressed);
        Assert.That((closed, screen.Visible), Is.EqualTo((true, false)));
    }

    private static (MenuInputManager Manager, Panel Popup, Panel Modal, VBoxContainer Rows, Button Accept, Label Detected) InputManager()
    {
        var manager = Add(new MenuInputManager());
        T Child<T>() where T : Node, new()
        {
            var node = new T();
            manager.AddChild(node);
            return node;
        }
        var controls = Child<Button>();
        var reset = Child<Button>();
        var close = Child<Button>();
        var accept = Child<Button>();
        var cancel = Child<Button>();
        var popup = Child<Panel>();
        var modal = Child<Panel>();
        var rows = Child<VBoxContainer>();
        var prompt = Child<Label>();
        var detected = Child<Label>();
        manager.Initialize(controls, popup, rows, reset, close, modal, prompt, detected, accept, cancel, null);
        return (manager, popup, modal, rows, accept, detected);
    }

    /// <summary>The controls popup opens with its rows and shows the default binding.</summary>
    [GdUnit4.TestCase]
    public void InputManagerOpensAndCloses()
    {
        var menu = InputManager();
        menu.Manager.OpenControls();
        Assert.That(menu.Popup.Visible, Is.True);
        // Four action rows, four spacers and the style row.
        Assert.That(menu.Rows.GetChildCount(), Is.EqualTo(9));
        menu.Manager.CloseControls();
        Assert.That(menu.Popup.Visible, Is.False);
        Assert.That(menu.Manager.GetBoundKeysString("jump"), Does.Contain("Space"));
    }

    /// <summary>A pressed key is proposed before it can be accepted.</summary>
    [GdUnit4.TestCase]
    public void InputManagerProposesAKey()
    {
        var menu = InputManager();
        Call(menu.Manager, "OpenKeyDetectModal", "jump", "Jump");
        Assert.That((menu.Modal.Visible, menu.Accept.Disabled), Is.EqualTo((true, true)));
        menu.Manager.HandleInput(new InputEventKey { Keycode = Key.K, Pressed = true });
        Assert.That(menu.Accept.Disabled, Is.False);
        Assert.That(menu.Detected.Text, Does.Contain("PROPOSED KEY"));
        menu.Manager.CancelKey();
        Assert.That(menu.Modal.Visible, Is.False);
    }

    /// <summary>The briefing starts typing its first line.</summary>
    [GdUnit4.TestCase]
    public void StoryIntroStartsItsFirstLine()
    {
        var intro = Add(Scene<StoryIntro>("story_intro"));
        Assert.That(Get<List<string>>(intro, "dialogueLines").Count, Is.EqualTo(SpeechPaths.BriefingLineCount));
        Assert.That(Get<bool>(intro, "isTyping"), Is.True);
        Assert.That(Get<string>(intro, "currentText"), Is.Not.Empty);
        Get<AudioStreamPlayer>(intro, "voicePlayer").Stop();
    }

    /// <summary>Choosing a display mode records it as pending.</summary>
    [GdUnit4.TestCase]
    public void SettingsDisplayModes()
    {
        var manager = Add(new MenuSettingsManager());
        var dropdown = Add(new CyberDropdown());
        manager.Initialize(null, null, dropdown);
        manager.PopulateDisplayModeButtons();
        Assert.That(Get<string>(manager, "_pendingSelectedDisplayMode"), Is.Not.Empty);
        Call(manager, "OnDisplayDropdownSelected", 2, "Windowed");
        Assert.That(Get<string>(manager, "_pendingSelectedDisplayMode"), Is.EqualTo("Windowed"));
        Call(manager, "OnDisplayDropdownSelected", 0, "Fullscreen");
        Assert.That(Get<string>(manager, "_pendingSelectedDisplayMode"), Is.EqualTo("Fullscreen"));
    }

    /// <summary>Buttons get the hover style and the slider grabber keeps its size.</summary>
    [GdUnit4.TestCase]
    public void SettingsStyles()
    {
        var manager = Own(new MenuSettingsManager());
        var button = Own(new Button());
        MenuSettingsManager.StyleCyberButton(button, null, Colors.Red);
        Assert.That(button.HasThemeStyleboxOverride("hover"), Is.True);
        var grabber = (Texture2D)Call(manager, "CreateCyberGrabberTexture");
        Assert.That((grabber.GetWidth(), grabber.GetHeight()), Is.EqualTo((20, 28)));
    }

    /// <summary>The main menu builds its helpers and the quit popup opens and closes.</summary>
    [GdUnit4.TestCase]
    public void MainMenuBuildsAndQuitPopup()
    {
        var menu = Add(Scene<MainMenu>("main_menu"));
        foreach (string helper in new[] { "MenuBackgroundManager", "MenuSettingsManager", "MenuInputManager", "MenuSessionUI" })
            Assert.That(menu.GetNodeOrNull(helper), Is.Not.Null, helper);
        menu._on_quit_button_pressed();
        Assert.That(menu.GetNode<CanvasItem>("QuitPopup").Visible, Is.True);
        menu._on_no_pressed();
        Assert.That(menu.GetNode<CanvasItem>("QuitPopup").Visible, Is.False);
    }

    /// <summary>Every operative has four abilities, primary first and slam last.</summary>
    [GdUnit4.TestCase]
    public void CharacterAbilities()
    {
        foreach (string operative in new[] { "Cyber Shogun", "Oceanus", "Surya Prime", "Mirage Blade", "Apex Titan", "Aura Phoenicia" })
        {
            var abilities = (CharacterSelection.OperativeAbilityData[])Call(typeof(CharacterSelection), "GetOperativeAbilities", operative);
            Assert.That((abilities.Length, abilities[0].Category, abilities[3].Category), Is.EqualTo((4, "PRIMARY", "SLAM")), operative);
        }
        Assert.That((int)Call(typeof(CharacterSelection), "JoinMission", "Cyber Shogun"), Is.EqualTo(0));
    }

    /// <summary>A locked operative can be previewed but not deployed.</summary>
    [GdUnit4.TestCase]
    public void CharacterSelectionScene()
    {
        // The screen unlocks by the highest mission reached, which earlier suites raise.
        var global = Autoload<Global>("Global");
        int reached = global.UnlockedLevels;
        global.UnlockedLevels = 1;
        try
        {
            var screen = Add(Scene<CharacterSelection>("character_selection"));
            Assert.That(screen.GetNodeOrNull("MainLayout/RightShowcasePanel/VBox/ShogunArtStudy/ArtPreview"), Is.Not.Null);
            Assert.That(screen.GetNode<Label>("MainLayout/RightShowcasePanel/VBox/SelectedName").Text, Is.EqualTo("CYBER SHOGUN"));
            screen.SelectOperative("Apex Titan");
            var deploy = screen.GetNode<Button>("MainLayout/RightShowcasePanel/VBox/Footer/DeployButton");
            Assert.That(deploy.Disabled, Is.True);
            Assert.That(deploy.Text, Does.Contain("LOCKED"));
        }
        finally
        {
            global.UnlockedLevels = reached;
        }
    }
}
