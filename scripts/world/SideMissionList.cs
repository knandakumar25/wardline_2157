using System;
using System.Collections.Generic;

namespace Wardline;

/// <summary>One line: the place, its operation and times cleared.</summary>
public sealed record SideMissionEntry(WorldDefinition City, SideOperationDefinition Operation, int Clears);

/// <summary>Which side missions the mission select screen offers. Pure rules.</summary>
public static class SideMissionList
{
    /// <summary>
    /// Every operation playable now, in registry order: the place is open and has a save record to settle
    /// the clear into.
    /// </summary>
    public static List<SideMissionEntry> Entries(WorldSave homeRecord, Func<string, bool> isRecruited,
        Func<WorldDefinition, WorldSave> recordOf)
    {
        var list = new List<SideMissionEntry>();
        if (homeRecord == null)
            return list;
        foreach (WorldDefinition city in CityRegistry.All)
        {
            bool isHome = city == WorldCatalog.Definition;
            if (!isHome && !CityRegistry.IsOpen(city, isRecruited, homeRecord.Mission))
                continue;
            WorldSave record = isHome ? homeRecord : recordOf(city);
            if (record == null || (isHome && homeRecord.Mission < 1))
                continue;
            foreach (SideOperationDefinition operation in city.Content.Operations)
            {
                int clears = record.OperationClears.TryGetValue(operation.Id, out Godot.Variant count) ? count.AsInt32() : 0;
                list.Add(new SideMissionEntry(city, operation, clears));
            }
        }
        return list;
    }
}
