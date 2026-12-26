namespace Wardline;

/// <summary>The story entry scene of each mission.</summary>
public static class WorldMissionRouting
{
    /// <summary>Act III end and start screens continue into their own introductions.</summary>
    public static string LaunchPath(int mission) => mission switch
    {
        5 => "res://scenes/cutscenes/act_ii_opening.tscn",
        6 => "res://scenes/cutscenes/cyber_grave_intro.tscn",
        7 => "res://scenes/cutscenes/foundry_forge_intro.tscn",
        8 => "res://scenes/ui/act_ii_end_screen.tscn",
        9 => "res://scenes/cutscenes/spire_outer_hull_intro.tscn",
        10 => "res://scenes/cutscenes/cyber_nexus_intro.tscn",
        11 => "res://scenes/cutscenes/apex_bastion_intro.tscn",
        12 => "res://scenes/cutscenes/judgment_day_intro.tscn",
        _ => LevelCatalog.ScenePath(mission),
    };
}
