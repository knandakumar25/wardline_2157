using System.Collections.Generic;

namespace Wardline;

/// <summary>
/// One city operation's layout and text. Positions are the 2D scene's X values in pixels; its platforms,
/// ferries and drops have no counterpart on the flat street. The English text doubles as the translation key,
/// so it must stay identical to the 2D mission's.
/// </summary>
public sealed record StreetOperation(string Id, string Title, string Intro, string Completion, string Approach, string Near, string Leave)
{
    /// <summary>Where the hero starts, the beacon, the exit, the gate and the east wall.</summary>
    public float Start, Beacon, Exit, Gate, End;

    /// <summary>Past this X the objective points at the beacon.</summary>
    public float Zone;

    /// <summary>Checkpoints and cycling lasers.</summary>
    public float[] Shrines = [], Lasers = [];

    /// <summary>Pulsing floor plates as position and width.</summary>
    public (float X, float Width)[] Surges = [];

    /// <summary>Sentries from west to east; those from index <see cref="Strong"/> on are tougher.</summary>
    public float[] Sentries = [];

    /// <summary>Index of the first tough sentry.</summary>
    public int Strong;
}

/// <summary>Every city operation in 3D, by operation id.</summary>
public static class StreetOperations
{
    /// <summary>The operations, keyed by <see cref="StreetOperation.Id"/>.</summary>
    public static readonly IReadOnlyDictionary<string, StreetOperation> All = Build();

    /// <summary>Builds the table.</summary>
    private static Dictionary<string, StreetOperation> Build()
    {
        StreetOperation[] list =
        [
            new("op_beirut", "The Broadcast Tower",
                "AXIOM-7: This tower is jamming every free station in the city. Take out its beacon and we get the airwaves back.",
                "OPERATION COMPLETE  /  THE BROADCAST TOWER", "Climb the broadcast tower", "Destroy the jamming beacon", "Reach the exit")
            { Start = 200, Beacon = 4300, Exit = 5050, Gate = 4700, End = 5320, Zone = 3100, Shrines = [1500, 3200], Lasers = [1050], Surges = [(3700, 140)], Sentries = [700, 1600, 2850, 3500, 4100, 4500], Strong = 3 },
            new("op_beirut_2", "The Cedar Depot",
                "AXIOM-7: They are hiding stolen supplies in this depot. Work through the yard and cut the control beacon.",
                "OPERATION COMPLETE  /  THE CEDAR DEPOT", "Cross the cedar depot", "Destroy the depot's control beacon", "Reach the exit")
            { Start = 220, Beacon = 4800, Exit = 5650, Gate = 5280, End = 5940, Zone = 3700, Sentries = [1000, 2200, 3700, 4400], Strong = 2 },
            new("op_dubai", "The Salt Plant",
                "AXIOM-7: This plant is rationing the city's water. Get onto the roof and cut the control beacon.",
                "OPERATION COMPLETE  /  THE SALT PLANT", "Climb the desalination plant", "Destroy the plant's control beacon", "Reach the exit")
            { Start = 200, Beacon = 4900, Exit = 5650, Gate = 5300, End = 5940, Zone = 3800, Shrines = [2200, 3900], Lasers = [2400], Surges = [(3080, 120)], Sentries = [1250, 2100, 3000, 4200, 4700, 5100], Strong = 3 },
            new("op_honolulu", "The Pumping Station",
                "AXIOM-7: They've locked the pumps, and the rains are coming. Get down to the control floor.",
                "OPERATION COMPLETE  /  THE PUMPING STATION", "Descend through the pump tiers", "Destroy the pump control beacon", "Reach the exit")
            { Start = 200, Beacon = 4700, Exit = 5500, Gate = 5100, End = 5780, Zone = 3600, Shrines = [2050, 3700], Lasers = [2300], Surges = [(4100, 160)], Sentries = [1100, 1980, 2900, 3800, 4400, 4900], Strong = 3 },
            new("op_luanda", "The Power Station",
                "AXIOM-7: Luanda's lights are going to the occupation's port. Shut down the station's control beacon.",
                "OPERATION COMPLETE  /  THE POWER STATION", "Cross the container stacks", "Destroy the station's control beacon", "Reach the exit")
            { Start = 200, Beacon = 5050, Exit = 5800, Gate = 5500, End = 6020, Zone = 4100, Shrines = [2300, 4350], Surges = [(4500, 140), (4800, 100)], Sentries = [1100, 1900, 2700, 4200, 4700, 5200], Strong = 3 },
            new("op_mothership", "The Singularity Engine",
                "AXIOM-7: The core is the Collective's heart. Cross the gantry and cut the control beacon before it collapses.",
                "OPERATION COMPLETE  /  THE SINGULARITY ENGINE", "Cross the engine gantry", "Destroy the engine's control beacon", "Reach the exit")
            { Start = 220, Beacon = 4900, Exit = 5650, Gate = 5280, End = 5940, Zone = 3600, Sentries = [1100, 2500, 3900, 4500], Strong = 2 },
            new("op_mothership_2", "The Growth Spire Core",
                "AXIOM-7: The spire feeds the Collective's engines. Climb through the garden decks and cut the control beacon.",
                "OPERATION COMPLETE  /  THE GROWTH SPIRE CORE", "Climb the growth spire", "Destroy the spire's control beacon", "Reach the exit")
            { Start = 220, Beacon = 4850, Exit = 5650, Gate = 5280, End = 5940, Zone = 3750, Lasers = [4200], Sentries = [800, 2200, 3600, 4500], Strong = 2 },
            new("op_mumbai", "The Viaduct Grid",
                "AXIOM-7: The occupation is draining Mumbai's solar grid through the viaducts. Break the beacon.",
                "OPERATION COMPLETE  /  THE VIADUCT GRID", "Cross the broken viaducts", "Destroy the grid beacon", "Reach the exit")
            { Start = 200, Beacon = 5000, Exit = 5750, Gate = 5400, End = 5980, Zone = 3900, Shrines = [2500, 4000], Lasers = [2660], Surges = [(3500, 120)], Sentries = [1200, 2400, 3480, 4300, 4800, 5200], Strong = 3 },
            new("side_op_palace_vault", "Palace Vault Reclamation",
                "AXIOM-7: The vault holds what they took from the old palace. Work through the galleries and cut the control beacon.",
                "OPERATION COMPLETE  /  PALACE VAULT RECLAMATION", "Descend into the vault", "Destroy the vault's control beacon", "Reach the exit")
            { Start = 220, Beacon = 4750, Exit = 5650, Gate = 5280, End = 5940, Zone = 3600, Sentries = [800, 2300, 3800, 4400], Strong = 2 },
            new("side_op_floodgate_sluice", "Reservoir Sluice Defense",
                "AXIOM-7: The occupation is draining the reservoir through this sluice. Cross the walkway and cut the control beacon.",
                "OPERATION COMPLETE  /  RESERVOIR SLUICE DEFENSE", "Cross the sluice walkway", "Destroy the sluice control beacon", "Reach the exit")
            { Start = 220, Beacon = 4850, Exit = 5650, Gate = 5280, End = 5940, Zone = 3700, Sentries = [900, 2300, 3700, 4300], Strong = 2 },
            new("op_reykjavik", "The Steam Works",
                "AXIOM-7: They are bleeding the field's heat into something we cannot see. Reach the control tower and cut the beacon.",
                "OPERATION COMPLETE  /  THE STEAM WORKS", "Cross the steam works", "Destroy the works' control beacon", "Reach the exit")
            { Start = 220, Beacon = 4850, Exit = 5650, Gate = 5280, End = 5940, Zone = 3750, Sentries = [1000, 2300, 3700, 4500], Strong = 2 },
            new("op_rio", "The Cable Car Station",
                "AXIOM-7: The occupation is running the hill's cable cars from this station. Get to the top and cut the control beacon.",
                "OPERATION COMPLETE  /  THE CABLE CAR STATION", "Climb the cable car station", "Destroy the station's control beacon", "Reach the exit")
            { Start = 220, Beacon = 4800, Exit = 5650, Gate = 5280, End = 5940, Zone = 3700, Sentries = [900, 2000, 3500, 4400], Strong = 2 },
            new("side_op_solar_station_purge", "Solar Substation Purge",
                "AXIOM-7: Drones are taking over the substation. Cross the panel field and cut the control beacon.",
                "OPERATION COMPLETE  /  SOLAR SUBSTATION PURGE", "Cross the solar field", "Destroy the substation's control beacon", "Reach the exit")
            { Start = 220, Beacon = 4950, Exit = 5650, Gate = 5280, End = 5940, Zone = 3900, Lasers = [2900], Sentries = [900, 2000, 3400, 4400], Strong = 2 },
            new("side_op_storm_observatory", "Storm Observatory Raid",
                "AXIOM-7: The dome is aiming a weather weapon at the city. Climb to the roof and cut the control beacon.",
                "OPERATION COMPLETE  /  STORM OBSERVATORY RAID", "Climb to the observatory", "Destroy the observatory's control beacon", "Reach the exit")
            { Start = 220, Beacon = 4900, Exit = 5650, Gate = 5280, End = 5940, Zone = 3800, Lasers = [4300], Sentries = [800, 2400, 3700, 4600], Strong = 2 },
            new("op_sydney", "The Botany Terminal",
                "AXIOM-7: Every drone cradle in the city ships through this terminal. Get onto the gantry and cut the control beacon.",
                "OPERATION COMPLETE  /  THE BOTANY TERMINAL", "Cross the container terminal", "Destroy the terminal's control beacon", "Reach the exit")
            { Start = 220, Beacon = 4900, Exit = 5650, Gate = 5280, End = 5940, Zone = 3600, Sentries = [1100, 2500, 3900, 4500], Strong = 2 },
            new("op_kyoto_kamo_locks", "The Kamo Locks",
                "AXIOM-7: The occupation is holding the flood locks shut. Break their control beacon and the river runs free.",
                "OPERATION COMPLETE  /  THE KAMO LOCKS", "Follow the locks upstream", "Destroy the lock control beacon", "Leave through the sluice gate")
            { Start = 200, Beacon = 4800, Exit = 5500, Gate = 5200, End = 5800, Zone = 3500, Shrines = [2400, 3700], Lasers = [2600], Surges = [(3300, 120)], Sentries = [1150, 2450, 3300, 4200, 4600, 4950], Strong = 3 },
        ];
        var table = new Dictionary<string, StreetOperation>();
        foreach (StreetOperation operation in list)
            table.Add(operation.Id, operation);
        return table;
    }
}
