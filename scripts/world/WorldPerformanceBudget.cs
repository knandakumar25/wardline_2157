namespace Wardline;

/// <summary>Simulation budgets and frame intervals of the streamed world.</summary>
public static class WorldPerformanceBudget
{
    /// <summary>Population and chunk limits.</summary>
    public const int MaxNearbyCivilians = 16, MaxHostileCombatants = 8, MaxMovingTrafficVehicles = 4,
        ActiveResidentChunkCount = 9, MaxCachedChunkCount = 25;

    /// <summary>Frame interval targets in milliseconds.</summary>
    public const double TargetFrameIntervalMs = 16.6667, MaxP95FrameIntervalMs = 18.0, MaxStreamingStallThresholdMs = 33.333;

    /// <summary>True when the counts fit the budget.</summary>
    public static bool IsWithinBudget(int civilians, int hostiles, int vehicles) =>
        civilians <= MaxNearbyCivilians && hostiles <= MaxHostileCombatants && vehicles <= MaxMovingTrafficVehicles;

    /// <summary>True when a frame interval is within the stall limit.</summary>
    public static bool IsAcceptableFrameInterval(double frameIntervalMs) => frameIntervalMs <= MaxStreamingStallThresholdMs;
}
