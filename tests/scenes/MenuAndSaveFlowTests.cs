using System;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// Menus over the save system: the in-memory store round trip, the save-readiness gate, keyboard focus,
/// Level Select, and the results screen's settlement states. No real save file is written.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class MenuAndSaveFlowTests
{
    private int _unlocked;
    private string _character;

    /// <summary>Remembers the shared state a case may change.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        _unlocked = Game.UnlockedLevels;
        _character = Game.SelectedCharacter;
    }

    /// <summary>Restores it.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Cleanup();
        Game.UnlockedLevels = _unlocked;
        Game.SelectedCharacter = _character;
    }

    /// <summary>The Global autoload.</summary>
    private static Global Game => Autoload<Global>("Global");

    /// <summary>The main menu, one frame after loading.</summary>
    private static async Task<Node> MainMenu()
    {
        Node menu = Load("res://scenes/main_menu/main_menu.tscn");
        await Frames();
        return menu;
    }

    /// <summary>The control that holds keyboard focus.</summary>
    private static Control Focused(Node menu) => menu.GetViewport().GuiGetFocusOwner();

    /// <summary>A slot round-trips across manager instances, and progress adds up without lowering the level.</summary>
    [GdUnit4.TestCase]
    public void CampaignRoundTripsAcrossManagers()
    {
        var shared = Autoload<SessionManager>("SessionManager");
        int current = shared.CurrentSessionId;
        shared.UseInMemoryStoreForTests();
        try
        {
            var writer = Own(new SessionManager());
            var reader = Own(new SessionManager());
            int id = writer.CreateNewSession("store-integration");
            Assert.That(id, Is.GreaterThan(0));
            writer.UpdateSession(id, 2, 40, 3);
            writer.UpdateSession(id, 1, 10, 1);
            var saved = reader.GetSession(id);
            Assert.That(saved["current_level"].AsInt32(), Is.EqualTo(2));
            Assert.That(saved["total_score"].AsInt32(), Is.EqualTo(50));
            Assert.That(saved["collectables"].AsInt32(), Is.EqualTo(4));
            Assert.That(writer.GetAllSessions().Count, Is.EqualTo(1));
            writer.DeleteSession(id);
            Assert.That(reader.GetSession(id), Is.Empty);
        }
        finally
        {
            shared.CurrentSessionId = current;
            shared.UseServiceStore();
        }
    }

    /// <summary>Until the saves load, New Game and Squad are disabled and a hint says why.</summary>
    [GdUnit4.TestCase]
    public async Task MainMenuGateFollowsSaveReadiness()
    {
        Node menu = await MainMenu();
        bool ready = Autoload<SessionManager>("SessionManager").AccountReady;
        Assert.That(Get<bool>(menu.GetNode("ButtonContainer/Play"), "IsDisabled"), Is.EqualTo(!ready));
        Assert.That(Get<bool>(menu.GetNode("ButtonContainer/Roster"), "IsDisabled"), Is.EqualTo(!ready));
        var hint = menu.GetNode<Label>("ButtonContainer/SignInHint");
        Assert.That(hint.Visible, Is.EqualTo(!ready));
        Assert.That(hint.Text, Is.Not.Empty);
        if (!ready)
        {
            Call(menu, "_on_play_pressed");
            await Frames();
            Assert.That(menu.GetNode<CanvasItem>("NewGamePopup").Visible, Is.False);
        }
    }

    /// <summary>Closing an empty save history puts keyboard focus back on Play.</summary>
    [GdUnit4.TestCase]
    public async Task EmptyHistoryReturnsFocusToPlay()
    {
        Node menu = await MainMenu();
        var confirm = menu.GetNode<CanvasItem>("ConfirmPopup");
        confirm.Show();
        confirm.GetNode<Control>("VBoxContainer/ButtonContainer/YesButton").GrabFocus();
        // The shared completion path, without deleting any save.
        Call(menu.GetNode("MenuSessionUI"), "CloseEmptyHistory");
        await Frames();
        var play = menu.GetNode<Control>("ButtonContainer/Play");
        Assert.That(confirm.Visible, Is.False);
        Assert.That(menu.GetNode<CanvasItem>("ContinuePopup").Visible, Is.False);
        Assert.That(menu.GetNode<CanvasItem>("ButtonContainer/ContinueButton").Visible, Is.False);
        Assert.That(Focused(menu), Is.EqualTo(play));
        Assert.That(play.FindValidFocusNeighbor(Side.Bottom), Is.Not.Null);
    }

    /// <summary>Cancelling a deletion focuses the save row's button.</summary>
    [GdUnit4.TestCase]
    public async Task CancelDeletionFocusesTheSessionButton()
    {
        Node menu = await MainMenu();
        var row = new HBoxContainer();
        var button = new CyberButton();
        row.AddChild(button);
        menu.GetNode("ContinuePopup/VBoxContainer/ScrollContainer/SessionsContainer").AddChild(row);
        menu.GetNode<CanvasItem>("ConfirmPopup").Show();
        Call(menu.GetNode("MenuSessionUI"), "CancelAction");
        await Frames();
        Assert.That(Focused(menu), Is.EqualTo(button));
    }

    /// <summary>With no saves listed, focus goes to Back.</summary>
    [GdUnit4.TestCase]
    public async Task EmptySessionListFocusesBack()
    {
        Node menu = await MainMenu();
        Call(menu.GetNode("MenuSessionUI"), "CancelAction");
        await Frames();
        Assert.That(Focused(menu), Is.EqualTo(menu.GetNode<Control>("ContinuePopup/VBoxContainer/BackButton")));
    }

    /// <summary>The level-selection screen, outside the tree.</summary>
    private static Node LevelSelect() => Own(GD.Load<PackedScene>("res://scenes/main_menu/level_selection.tscn").Instantiate());

    /// <summary>A Level Select button by mission number.</summary>
    private static Button LevelButton(Node menu, int mission) => (Button)Call(menu, "FindLevelButton", "Level" + mission);

    /// <summary>There are twelve missions, and each scene contains the player; Missions 1 to 3 are 3D.</summary>
    [GdUnit4.TestCase]
    public async Task EveryMissionSceneHasAPlayer()
    {
        Assert.That(LevelCatalog.Count, Is.EqualTo(12));
        for (int mission = 1; mission <= 12; mission++)
        {
            string path = mission <= 3 ? $"res://scenes/prototype3d/mission{mission}.tscn" : $"res://scenes/gameplay/level{mission}.tscn";
            Assert.That(LevelCatalog.ScenePath(mission), Is.EqualTo(path));
            Node level = Load(path);
            await Frames();
            if (mission <= 3)
                Assert.That(level.GetNodeOrNull("Hero"), Is.InstanceOf<StreetHero>(), path);
            else
                Assert.That(level.FindChild("CyberShogun", true, false), Is.InstanceOf<CharacterBody2D>(), path);
            Cleanup();
        }
    }

    /// <summary>Each sector button launches its own mission, and there is no training mission.</summary>
    [GdUnit4.TestCase]
    public void SectorButtonsLaunchTheMatchingMission()
    {
        Node menu = LevelSelect();
        for (int mission = 1; mission <= 12; mission++)
        {
            Button button = LevelButton(menu, mission);
            Assert.That(button, Is.Not.Null, $"Level{mission}");
            Assert.That(button.IsConnected(BaseButton.SignalName.Pressed, new Callable(menu, $"_on_level_{mission}_pressed")), Is.True, $"Level{mission}");
        }
        Assert.That(LevelButton(menu, 0), Is.Null);
        Assert.That(ResourceLoader.Exists("res://scenes/gameplay/training_protocol.tscn"), Is.False);
    }

    /// <summary>Only unlocked missions are enabled.</summary>
    [GdUnit4.TestCase]
    public void ProgressionEnablesOnlyUnlockedMissions()
    {
        Node menu = LevelSelect();
        foreach (int unlocked in new[] { 1, 2, 4, 9 })
        {
            Game.UnlockedLevels = unlocked;
            Call(menu, "UpdateLevelButtons");
            for (int mission = 1; mission <= 12; mission++)
                Assert.That(LevelButton(menu, mission).Disabled, Is.EqualTo(mission > unlocked), $"{mission} with {unlocked} unlocked");
        }
    }

    /// <summary>Launching a mission rebuilds the squad for that point in the story.</summary>
    [GdUnit4.TestCase]
    public void PrepareMissionSetsTheSquad()
    {
        CampaignProgress.PrepareMission(1);
        Assert.That(Game.SelectedCharacter, Is.EqualTo("Cyber Shogun"));
        CampaignProgress.PrepareMission(3);
        Assert.That(Game.UnlockedLevels, Is.GreaterThanOrEqualTo(3));
        CampaignProgress.PrepareMission(7);
        Assert.That(Game.UnlockedLevels, Is.GreaterThanOrEqualTo(7));
    }

    /// <summary>Unlocking stops at twelve and a replay never lowers it.</summary>
    [GdUnit4.TestCase]
    public void UnlockHighWaterMark()
    {
        Game.UnlockedLevels = 9;
        foreach (var (finished, expected) in new[] { (9, 10), (10, 11), (11, 12), (5, 12), (12, 12) })
        {
            Game.UnlockNextLevel(finished);
            Assert.That(Game.UnlockedLevels, Is.EqualTo(expected), $"after mission {finished}");
        }
    }

    /// <summary>A results card showing a finished mission.</summary>
    private static Node Scorecard()
    {
        Node card = Load("res://scenes/ui/cyber_victory_scorecard.tscn");
        Call(card, "ShowMissionScorecard", 60, 2, "KAITO", 7);
        return card;
    }

    /// <summary>A settlement that cannot be saved offers retry and the menu, and nothing that advances.</summary>
    [GdUnit4.TestCase]
    public async Task InvalidSettlementKeepsRetryAndMenuWithoutAdvancing()
    {
        // Mission 13 fails before any save is read, so no campaign can be touched.
        Node card = Scorecard();
        Call(card, "ConfigureCompletion", 13, 60, "00000000-0000-0000-0000-000000000001", 1);
        Node box = card.GetNode("RootPanel/MainVBox");
        Assert.That(box.GetNode<BaseButton>("ContinueBtn").Disabled, Is.True);
        await Frames(8);
        Assert.That(box.GetNode<Label>("SaveStatus").Text, Does.Contain("SAVE NOT CONFIRMED"));
        Assert.That(box.GetNode<CanvasItem>("RetrySave").Visible, Is.True);
        foreach (string path in new[] { "ContinueBtn", "ButtonsHBox/ReplayBtn", "ButtonsHBox/LevelSelectBtn" })
            Assert.That(box.GetNode<BaseButton>(path).Disabled, Is.True, path);
        Assert.That(box.GetNode<BaseButton>("ButtonsHBox/MainMenuBtn").Disabled, Is.False);
        box.GetNode("RetrySave").EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(8);
        Assert.That(box.GetNode<CanvasItem>("RetrySave").Visible, Is.True);
        Assert.That(box.GetNode<BaseButton>("ContinueBtn").Disabled, Is.True);
    }

    /// <summary>Playing a level with no campaign saves nothing and lets the player continue.</summary>
    [GdUnit4.TestCase]
    public async Task DirectPlayEnablesContinueWithoutSaving()
    {
        Node card = Scorecard();
        Call(card, "ConfigureCompletion", 6, 60, "00000000-0000-0000-0000-000000000002", -1);
        await Frames(8);
        Node box = card.GetNode("RootPanel/MainVBox");
        Assert.That(box.GetNode<Label>("SaveStatus").Text, Does.Contain("NO ACTIVE CAMPAIGN"));
        Assert.That(box.GetNode<BaseButton>("ContinueBtn").Disabled, Is.False);
        Assert.That(box.GetNode<CanvasItem>("RetrySave").Visible, Is.False);
    }
}
