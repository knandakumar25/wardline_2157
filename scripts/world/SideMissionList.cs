using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One line of the "Side missions" list: the place, its operation and how many times it has been cleared.</summary>
/// <param name="City">The place that owns the operation.</param>
/// <param name="Operation">The operation to launch.</param>
/// <param name="Clears">Times the player has cleared it, from that place's save record.</param>
public sealed record SideMissionEntry(WorldDefinition City, SideOperationDefinition Operation, int Clears);

/// <summary>
/// Decides which side missions the "Side missions" list on the mission select screen offers. Pure rules with no
/// engine or save access, so tests can prove them; the screen supplies the saved records.
/// </summary>
public static class SideMissionList
{
    /// <summary>
    /// Lists every operation the player can start now, in registry order.
    /// A place is listed when it is open (Los Angeles once Mission 1 is cleared; other places by their unlock rule)
    /// and the player has been there, meaning its save record exists. That keeps the list from launching a level in
    /// a place with no record to settle the clear into.
    /// </summary>
    /// <param name="homeRecord">The Los Angeles record, or null when the campaign has none yet.</param>
    /// <param name="isRecruited">Tells whether a named operative is on the squad.</param>
    /// <param name="recordOf">Returns a place's own save record, or null when the player has never been there.</param>
    /// <returns>One entry per startable operation.</returns>
    public static IReadOnlyList<SideMissionEntry> Entries(WorldSave? homeRecord, Func<string, bool> isRecruited, Func<WorldDefinition, WorldSave?> recordOf)
    {
        var list = new List<SideMissionEntry>();
        if (homeRecord == null) return list;
        foreach (var city in CityRegistry.All)
        {
            bool isHome = city == WorldCatalog.Definition;
            // Los Angeles needs at least one finished mission; every other place also needs its own unlock rule.
            if (!isHome && !CityRegistry.IsOpen(city, isRecruited, homeRecord.Mission)) continue;
            var record = isHome ? homeRecord : recordOf(city);
            if (record == null || (isHome && homeRecord.Mission < 1)) continue;
            foreach (var operation in city.Content.Operations)
            {
                int clears = 0;
                record.OperationClears?.TryGetValue(operation.Id, out clears);
                list.Add(new SideMissionEntry(city, operation, clears));
            }
        }
        return list;
    }
}
