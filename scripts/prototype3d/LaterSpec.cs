using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>The questions <see cref="LaterStreet"/> asks a mission's 2D progress record.</summary>
/// <param name="Has">Whether an objective or encounter is done.</param>
/// <param name="CanComplete">Whether it is due.</param>
/// <param name="Complete">Records it; false when not due.</param>
/// <param name="CanStartFormation">Whether a sentry group may appear.</param>
/// <param name="Reward">True the first time a sentry slot is rewarded.</param>
/// <param name="ResetArena">Forgets an unfinished boss fight.</param>
/// <param name="CanExtract">Whether the exit is open.</param>
/// <param name="Objectives">Every objective in order.</param>
/// <param name="Formations">Every sentry group.</param>
public sealed record LaterRules(
    System.Func<string, bool> Has, System.Func<string, bool> CanComplete, System.Func<string, bool> Complete,
    System.Func<string, bool> CanStartFormation, System.Func<string, bool> Reward, System.Action<string, string[]> ResetArena,
    System.Func<bool> CanExtract, IReadOnlyList<string> Objectives, IReadOnlyList<string> Formations);

/// <summary>A mission boss's numbers, from its 2D class; distances are in 2D pixels and times in seconds.</summary>
/// <param name="Name">The 2D node name.</param>
/// <param name="Health">Full health.</param>
/// <param name="FirstFloor">Share of health that ends the first phase.</param>
/// <param name="SecondFloor">Share of health that ends the second phase.</param>
/// <param name="Patrol">How far it sweeps either side.</param>
/// <param name="First">Seconds between volleys in phase 1.</param>
/// <param name="Second">Seconds between volleys in phase 2.</param>
/// <param name="Third">Seconds between volleys in phase 3.</param>
public sealed record GuardianStats(string Name, float Health, float FirstFloor, float SecondFloor, float Patrol, float First, float Second, float Third);

/// <summary>One of Missions 7 to 12: its layout, text and rules. Positions are in 2D pixels.</summary>
public sealed class LaterSpec
{
    /// <summary>Campaign number and street length.</summary>
    public int Number, Width;

    /// <summary>Fresh progress.</summary>
    public LaterRules Rules;

    /// <summary>Opening line, with its translation key if it has one.</summary>
    public (string Key, string English) Intro;

    /// <summary>Closing line, fragment translation key, boss objective prefix and terminal objective (or null).</summary>
    public string Completion, FragmentKey, BossPrefix, TerminalObjective;

    /// <summary>Data fragments.</summary>
    public (int X, string Text)[] Fragments;

    /// <summary>Checkpoints with the objective each needs, and sector signs.</summary>
    public (float X, string Text)[] Shrines, Sectors;

    /// <summary>Colour of the sector signs.</summary>
    public Color SectorColour;

    /// <summary>Barriers opened by abilities.</summary>
    public (string Name, StreetGate.Kinds Kind, float X, string Event)[] Gates;

    /// <summary>The vent only the Bulwark crosses.</summary>
    public (float X, string Event) Heat;

    /// <summary>Cycling vents with their time offsets.</summary>
    public (float X, float Offset)[] Vents;

    /// <summary>The laser grid only Phase Blink crosses.</summary>
    public (float X, float Damage, string Event) Laser;

    /// <summary>Sentry pairs.</summary>
    public (string Id, float First, float Second, bool FirstGunner, bool SecondGunner)[] Groups;

    /// <summary>The groups that back up the boss.</summary>
    public string[] Waves;

    /// <summary>The boss.</summary>
    public GuardianStats Boss;

    /// <summary>Terminals to visit after the boss, and the exit.</summary>
    public float[] Terminals;

    /// <summary>Position of the exit.</summary>
    public float Exit;

    /// <summary>Objective lines by objective id.</summary>
    public Dictionary<string, string> Texts;
}
