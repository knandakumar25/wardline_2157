using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>A minimal finite-combat host: records events and rewards and limits how many may wake.</summary>
public partial class CombatHost : Node2D, IFiniteCombatHost
{
    /// <summary>The player the encounters fight.</summary>
    public CyberShogun CombatPlayer { get; } = new();

    /// <summary>Never suspended.</summary>
    public bool GameplaySuspended => false;

    /// <summary>The completed events.</summary>
    public readonly HashSet<string> Events = new();

    /// <summary>The reward slots paid.</summary>
    public readonly List<string> Rewards = new();

    /// <summary>How many enemies may be active.</summary>
    public int Budget = 10;

    /// <summary>Adds the player with the children it needs.</summary>
    public override void _Ready()
    {
        CombatPlayer.AddChild(new AnimatedSprite2D { Name = "Sprite2D" });
        CombatPlayer.AddChild(new AudioStreamPlayer { Name = "JumpSound" });
        AddChild(CombatPlayer);
    }

    /// <summary>Whether the event was completed.</summary>
    public bool HasCombatEvent(string id) => Events.Contains(id);

    /// <summary>Completes the event.</summary>
    public void CompleteCombatEvent(string id) => Events.Add(id);

    /// <summary>Allows groups up to the budget.</summary>
    public bool CanActivateEncounter(int members) => members <= Budget;

    /// <summary>Records the reward.</summary>
    public void RewardMember(string id) => Rewards.Add(id);

    /// <summary>No rounds are fired.</summary>
    public void LaunchRound(Vector2 origin, Vector2 heading, WildfireGunner source) { }
}
