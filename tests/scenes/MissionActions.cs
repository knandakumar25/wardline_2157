using System;
using Godot;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Short names for the mission and actor members the integration suites drive over and over.</summary>
public static class MissionActions
{
    private const float Step = 0.016f;

    /// <summary>A numeric member as a double, whatever its declared type.</summary>
    public static double Number(object target, string name) => Convert.ToDouble(Get<object>(target, name));

    public static bool Flag(object target, string name) => Get<bool>(target, name);

    public static string Text(object target, string name) => Get<object>(target, name)?.ToString() ?? "";

    /// <summary>Sets a float or double timer back to zero.</summary>
    public static void Zero(object target, string name) =>
        Set(target, name, Convert.ChangeType(0, Get<object>(target, name).GetType()));

    /// <summary>Records objective or combat events as accepted.</summary>
    public static void Seed(Node mission, params string[] events)
    {
        foreach (string id in events)
            Call(mission, "TryCompleteCombatEvent", id);
    }

    public static bool HasEvent(Node mission, string id) => (bool)Call(mission, "HasCombatEvent", id);

    /// <summary>One physics step run by hand.</summary>
    public static void Tick(Node node, double delta = Step) => node._PhysicsProcess(delta);

    public static void Ability(Node player) => Call(player, "TriggerSignatureAbility");

    public static void Become(Node player, string operative) => Call(player, "ApplyOperativeProfile", operative);

    public static void Checkpoint(Node player, Vector2 at) => Call(player, "ResetAtCheckpoint", at);

    public static void Damage(Node target, float amount) => Call(target, "TakeDamage", amount);

    public static bool Receive(Node gate, string tag, Vector2 origin) => (bool)Call(gate, "ReceiveAbility", tag, origin, 1f);

    /// <summary>Health plus shield.</summary>
    public static double Vitals(Node player) => Number(player, "CurrentHealth") + Number(player, "CurrentShield");
}
