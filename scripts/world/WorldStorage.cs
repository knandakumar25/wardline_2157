using System;
using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>A city record, or why it could not be read.</summary>
public sealed record WorldReadResult(WorldSave State = null, string Error = "");

/// <summary>The outcome of travel: the record the scene should now use, or a player-safe error.</summary>
public sealed record TravelResult(WorldSave Arrival, string Error);

/// <summary>Los Angeles' record and every other city's (null when never visited).</summary>
public sealed record CityRecords(WorldSave Home, Dictionary<WorldDefinition, WorldSave> Records);

/// <summary>
/// World persistence on a save slot. Each city's record is one document: Los Angeles is "world", any
/// other city "world:&lt;id&gt;". Each action is one all-or-nothing commit, recomputed on conflict.
/// Methods returning a string give "" on success, else a message safe to show.
/// </summary>
public static class WorldStorage
{
    /// <summary>Document key of a city's record.</summary>
    public static string DocKey(WorldDefinition city) =>
        city == null || city == WorldCatalog.Definition ? "world" : $"world:{city.Id}";

    /// <summary>The old per-campaign key of a city's record.</summary>
    public static string StateKey(int session, WorldDefinition city) =>
        city == null || city == WorldCatalog.Definition ? $"world:{session}" : $"world:{session}:{city.Id}";

    /// <summary>
    /// A city's record from a snapshot. Missing is a success with a null state; a damaged or newer
    /// record is an error, so it is never overwritten with defaults.
    /// </summary>
    public static WorldReadResult ReadChecked(SaveStore.SlotSnapshot snapshot, WorldDefinition city = null)
    {
        if (!snapshot.Docs.TryGetValue(DocKey(city), out SaveStore.SlotDoc doc))
            return new WorldReadResult();
        if (doc.SchemaVersion != 1)
            return new WorldReadResult(null, "Unsupported world version.");
        Variant parsed = default;
        if (doc.Json.Length > 0)
        {
            var parser = new Json();
            if (parser.Parse(doc.Json) == Error.Ok)
                parsed = parser.Data;
        }
        WorldSave state = WorldSave.FromJson(parsed);
        return state == null || !state.Valid() ? new WorldReadResult(null, "Invalid world state.") : new WorldReadResult(state);
    }

    /// <summary>The record, or null when missing or unreadable.</summary>
    public static WorldSave Read(SaveStore.SlotSnapshot snapshot, WorldDefinition city = null) => ReadChecked(snapshot, city).State;

    /// <summary>The write for a record, or null when invalid. The record's identity picks the key.</summary>
    public static SaveStore.SlotDocWrite WriteDoc(WorldSave state) =>
        !state.Valid() ? null
            : new SaveStore.SlotDocWrite(DocKey(CityRegistry.ForIdentity(state.World)), Json.Stringify(state.ToJsonDictionary()));

    /// <summary>
    /// The safe post-mission arrival in Los Angeles merged into the existing record, so quests,
    /// choices, vehicles, waypoint and clock survive a mission.
    /// </summary>
    public static WorldSave SettleReturn(SaveStore.SlotSnapshot snapshot, int mission, string operative)
    {
        WorldSave fresh = WorldSave.AfterMission(mission, operative);
        WorldSave existing = Read(snapshot);
        if (existing == null)
            return fresh;
        WorldSave merged = existing.Copy();
        merged.World = fresh.World;
        merged.Position = fresh.Position;
        merged.LastExtraction = fresh.LastExtraction;
        merged.Resume = "world";
        merged.Mission = fresh.Mission;
        merged.Operative = fresh.Operative;
        merged.ActiveVehicle = "";
        merged.CurrentCity = "";
        return merged;
    }

    /// <summary>
    /// A campaign's Los Angeles record; an unvisited campaign starts at its latest safe terminal. Null
    /// when there is neither a record nor progress.
    /// </summary>
    public static WorldSave LoadRecord(int session, int progress, SaveStore store = null, string preferredOperative = "")
    {
        if (session <= 0)
            return null;
        SaveStore.SlotSnapshot snapshot = (store ?? SaveStore.Current).GetSlot(session);
        if (snapshot == null)
            return null;
        WorldSave record = Read(snapshot);
        if (record != null)
            return record;
        if (progress <= 1)
            return null;
        return WorldSave.AfterMission(progress - 1,
            string.IsNullOrEmpty(preferredOperative) ? OperativeRoster.Starter : preferredOperative);
    }

    /// <summary>The record of the city the player is in; a missing one falls back to Los Angeles.</summary>
    public static WorldSave LoadActive(int session, int progress, SaveStore store = null, string preferredOperative = "")
    {
        WorldSave home = LoadRecord(session, progress, store, preferredOperative);
        if (home == null || home.CurrentCity.Length == 0)
            return home;
        WorldDefinition city = CityRegistry.ById(home.CurrentCity);
        if (city == null || city == WorldCatalog.Definition)
            return home;
        SaveStore.SlotSnapshot snapshot = (store ?? SaveStore.Current).GetSlot(session);
        WorldSave visit = snapshot != null ? Read(snapshot, city) : null;
        if (visit != null)
            return visit;
        WorldSave fallback = home.Copy();
        fallback.CurrentCity = "";
        return fallback;
    }

    /// <summary>Saves a record and the slot's operative in one commit.</summary>
    public static string SaveRecord(int session, WorldSave state, SaveStore store = null)
    {
        if (session <= 0 || !state.Valid())
            return "An active campaign and valid world state are required.";
        SaveStore.SlotDocWrite write = WriteDoc(state);
        var result = SlotTransaction.Run(store ?? SaveStore.Current, session, snapshot => new SaveStore.SlotCommit(snapshot.Slot.Revision)
        {
            Character = state.Operative,
            Docs = new() { write },
        });
        return ErrorUnlessSaved(result);
    }

    /// <summary>
    /// Moves between cities as one commit: the departure, the arrival and Los Angeles' current city.
    /// A failed commit changes nothing.
    /// </summary>
    public static TravelResult Travel(int session, WorldSave departing, WorldDefinition destination, SaveStore store = null)
    {
        if (session <= 0 || !departing.Valid())
            return new TravelResult(null, "An active campaign and valid world state are required.");
        WorldSave arrival = null;
        string refused = "";
        var result = SlotTransaction.Run(store ?? SaveStore.Current, session, snapshot =>
        {
            bool leavingHome = CityRegistry.IsLosAngeles(departing.World);
            WorldSave home = leavingHome ? departing : Read(snapshot);
            if (home == null)
            {
                refused = "Campaign has no Los Angeles record.";
                return null;
            }
            arrival = TravelArrival(home, departing, destination, Read(snapshot, destination));
            var docs = new List<SaveStore.SlotDocWrite>();
            if (!leavingHome)
                docs.Add(WriteDoc(departing));
            if (destination != WorldCatalog.Definition)
            {
                WorldSave marked = home.Copy();
                marked.CurrentCity = destination.Id;
                docs.Add(WriteDoc(marked));
            }
            docs.Add(WriteDoc(arrival));
            return new SaveStore.SlotCommit(snapshot.Slot.Revision) { Character = departing.Operative, Docs = docs };
        });
        if (refused.Length > 0)
            return new TravelResult(null, refused);
        string error = ErrorUnlessSaved(result);
        return new TravelResult(error.Length == 0 ? arrival : null, error);
    }

    /// <summary>The record for arriving in a city, keeping that city's own quests. Pure.</summary>
    public static WorldSave TravelArrival(WorldSave home, WorldSave departing, WorldDefinition destination, WorldSave existing)
    {
        WorldSave arrival;
        if (destination == WorldCatalog.Definition)
        {
            arrival = home.Copy();
            arrival.CurrentCity = "";
        }
        else
        {
            arrival = existing != null ? existing.Copy() : WorldSave.ArrivalIn(destination, departing.Mission, departing.Operative);
        }
        // Mission is the last one cleared; a city keeps the highest it has seen. LastExtraction stays,
        // so a safehouse rested at remains the defeat return point.
        int cleared = Math.Max(arrival.Mission, Math.Max(home.Mission, departing.Mission));
        arrival.Position = destination.Skyport;
        arrival.Resume = "world";
        arrival.Operative = departing.Operative;
        arrival.WorldTimeMinutes = departing.WorldTimeMinutes;
        arrival.ActiveVehicle = "";
        arrival.Waypoint = null;
        arrival.Mission = cleared;
        return arrival;
    }

    /// <summary>Every city's record from one slot, for the side missions list.</summary>
    public static CityRecords LoadAllRecords(int session, SaveStore store = null)
    {
        var records = new Dictionary<WorldDefinition, WorldSave>();
        SaveStore.SlotSnapshot snapshot = session > 0 ? (store ?? SaveStore.Current).GetSlot(session) : null;
        if (snapshot == null)
            return new CityRecords(null, records);
        foreach (WorldDefinition city in CityRegistry.All)
        {
            if (city != WorldCatalog.Definition)
                records[city] = Read(snapshot, city);
        }
        return new CityRecords(Read(snapshot), records);
    }

    /// <summary>Makes a city the place the open world resumes in, changing only that field.</summary>
    public static string SelectCityForOperation(int session, WorldDefinition city, SaveStore store = null)
    {
        if (session <= 0)
            return "An active campaign is required.";
        string refused = "";
        var result = SlotTransaction.Run(store ?? SaveStore.Current, session, snapshot =>
        {
            WorldSave home = Read(snapshot);
            if (home == null)
            {
                refused = "Campaign has no Los Angeles record.";
                return null;
            }
            string wanted = city == WorldCatalog.Definition ? "" : city.Id;
            if (home.CurrentCity == wanted)
                return null;
            WorldSave changed = home.Copy();
            changed.CurrentCity = wanted;
            return new SaveStore.SlotCommit(snapshot.Slot.Revision) { Character = home.Operative, Docs = new() { WriteDoc(changed) } };
        });
        return refused.Length > 0 ? refused : ErrorUnlessSaved(result);
    }

    /// <summary>A failed commit as a player-safe message; "" means saved.</summary>
    private static string ErrorUnlessSaved(SaveStore.CommitResult result) => result.Outcome switch
    {
        SaveStore.CommitOutcome.Committed or SaveStore.CommitOutcome.AlreadyCommitted => "",
        SaveStore.CommitOutcome.NotFound => "Campaign no longer exists.",
        SaveStore.CommitOutcome.NotSignedIn => "Sign in to save.",
        SaveStore.CommitOutcome.SchemaNewer => "Unsupported world save version.",
        _ => string.IsNullOrEmpty(result.Error) ? "The campaign could not be saved. Retry." : result.Error,
    };
}
