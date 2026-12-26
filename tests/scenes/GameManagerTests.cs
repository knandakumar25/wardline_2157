using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The game state holder.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class GameManagerTests
{
    private GameManager _manager;

    /// <summary>A fresh manager in the tree.</summary>
    [GdUnit4.BeforeTest]
    public void Before() => _manager = Add(new GameManager());

    /// <summary>Frees it.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A new manager is at the main menu with no player.</summary>
    [GdUnit4.TestCase]
    public void InitialState()
    {
        Assert.That(_manager.CurrentState, Is.EqualTo(GameManager.State.MainMenu));
        Assert.That(_manager.PlayerUsername, Is.EqualTo(""));
        Assert.That(_manager.PlayerLevel, Is.EqualTo(1));
    }

    /// <summary>Every state can be entered.</summary>
    [GdUnit4.TestCase]
    public void ValidStateTransitions()
    {
        foreach (var state in new[] { GameManager.State.StoryIntro, GameManager.State.Gameplay, GameManager.State.Paused, GameManager.State.GameOver })
        {
            _manager.SetGameState(state);
            Assert.That(_manager.CurrentState, Is.EqualTo(state));
        }
    }

    /// <summary>The player's name and level survive state changes.</summary>
    [GdUnit4.TestCase]
    public void PlayerDataPersistsAcrossStates()
    {
        _manager.PlayerUsername = "CyberShogun";
        _manager.PlayerLevel = 9;
        foreach (var state in new[] { GameManager.State.Gameplay, GameManager.State.Paused })
        {
            _manager.SetGameState(state);
            Assert.That((_manager.PlayerUsername, _manager.PlayerLevel), Is.EqualTo(("CyberShogun", 9)));
        }
    }

    /// <summary>A number outside the states is refused.</summary>
    [GdUnit4.TestCase]
    public void InvalidStateTransitionIsRejected()
    {
        var initial = _manager.CurrentState;
        _manager.SetGameState((GameManager.State)(-1));
        _manager.SetGameState((GameManager.State)999);
        Assert.That(_manager.CurrentState, Is.EqualTo(initial));
    }

    /// <summary>Each change raises one signal, in order, and repeating a state raises none, even while paused.</summary>
    [GdUnit4.TestCase]
    public void TransitionsSignalOnceEvenWhilePaused()
    {
        var emitted = new List<GameManager.State>();
        _manager.Connect("StateChanged", Callable.From((int state) =>
        {
            Assert.That((int)_manager.CurrentState, Is.EqualTo(state), "state must change before the signal");
            emitted.Add((GameManager.State)state);
        }));
        _manager.SetGameState(GameManager.State.MainMenu);
        Assert.That(emitted, Is.Empty);
        GameManager.State[] states =
        {
            GameManager.State.StoryIntro, GameManager.State.Gameplay, GameManager.State.Paused,
            GameManager.State.Gameplay, GameManager.State.GameOver, GameManager.State.MainMenu,
        };
        foreach (var state in states)
        {
            _manager.SetGameState(state);
            _manager.SetGameState(state);
        }
        Assert.That(emitted, Is.EqualTo(states));
        SceneTest.Tree.Paused = true;
        Assert.That(_manager.CanProcess(), Is.True);
        _manager.SetGameState(GameManager.State.Paused);
        Assert.That(_manager.CurrentState, Is.EqualTo(GameManager.State.Paused));
    }
}
