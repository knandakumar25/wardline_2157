using System;
using Godot;

namespace Wardline;

/// <summary>
/// Campaign menu and world handoff. Every transition is stored before leaving; errors keep the
/// current screen open.
/// </summary>
public static class WorldNavigation
{
    /// <summary>Loads a scene behind the loading screen (still GDScript during the port).</summary>
    public static void LoadScene(SceneTree tree, string path) =>
        GD.Load<GDScript>("res://scripts/ui/loading_screen.gd").Call("load_scene", tree, path);

    /// <summary>
    /// The scene to resume: an interrupted mission through its story entry, else the world. "" with an
    /// error when the re-save failed.
    /// </summary>
    public static string ResumePath(int session, int progress, string operative, out string error)
    {
        error = "";
        WorldSave state = WorldStorage.LoadActive(session, progress, null, operative);
        if (state == null)
            return LevelCatalog.ScenePath(1);
        if (state.Resume == "mission")
        {
            CampaignProgress.PrepareMission(state.Mission, state.Operative);
            return WorldMissionRouting.LaunchPath(state.Mission);
        }
        error = WorldStorage.SaveRecord(session, state);
        return error.Length > 0 ? "" : WorldCatalog.Scene;
    }

    /// <summary>
    /// Sets a waypoint at a mission's entrance; launching still requires walking there. "" on success or
    /// when ignored, else the error text.
    /// </summary>
    public static string SelectEntrance(Node owner, int mission)
    {
        if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
            return "";
        int progress = Global.Instance?.UnlockedLevels ?? 1;
        if (mission < 1 || mission > progress || mission > LevelCatalog.Count)
            return "";
        if (progress == 1 && mission == 1)
        {
            CampaignProgress.PrepareMission(1);
            LoadScene(owner.GetTree(), WorldMissionRouting.LaunchPath(1));
            return "";
        }
        int session = SessionManager.Instance?.CurrentSessionId ?? -1;
        WorldSave state = (session > 0 ? WorldStorage.LoadActive(session, progress) : null)
            ?? WorldSave.AfterMission(Math.Max(1, progress - 1));
        WorldSave next = state.Copy();
        // Terminals are all in Los Angeles, so choosing one brings the player back from any city.
        next.Resume = "world";
        next.Waypoint = WorldCatalog.Entrances[mission - 1].Position;
        next.CurrentCity = "";
        if (session > 0)
        {
            string error = WorldStorage.SaveRecord(session, next);
            if (error.Length > 0)
                return error;
        }
        if (GodotObject.IsInstanceValid(owner) && owner.IsInsideTree())
            LoadScene(owner.GetTree(), WorldCatalog.Scene);
        return "";
    }

    /// <summary>A dismissible error; repeating the selection retries.</summary>
    public static void ShowSaveError(Node owner)
    {
        if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
            return;
        var dialog = new AcceptDialog { DialogText = WorldText.GetText("Save failed. Retry to continue.") };
        owner.AddChild(dialog);
        dialog.Confirmed += dialog.QueueFree;
        dialog.Canceled += dialog.QueueFree;
        dialog.PopupCentered();
    }
}
