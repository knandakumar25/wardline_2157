class_name WorldPerformanceBudget
extends RefCounted
## Enforces and monitors runtime simulation budgets, memory footprints and frame intervals for the
## streamed open world.

## Maximum simultaneous active civilian NPCs in the nearby simulation radius.
const MAX_NEARBY_CIVILIANS := 16
## Maximum simultaneous active hostile combatants in an active combat pocket.
const MAX_HOSTILE_COMBATANTS := 8
## Maximum simultaneous moving road/waterway traffic vehicles.
const MAX_MOVING_TRAFFIC_VEHICLES := 4
## Number of active resident spatial chunks held in live simulation (3x3 grid around the player).
const ACTIVE_RESIDENT_CHUNK_COUNT := 9
## Total number of cached chunks maintained in memory (5x5 grid around the player).
const MAX_CACHED_CHUNK_COUNT := 25
## Target frame time interval in milliseconds for sustained 1080p/60fps playback (16.67 ms).
const TARGET_FRAME_INTERVAL_MS := 16.6667
## Maximum allowable 95th percentile frame time interval in milliseconds.
const MAX_P95_FRAME_INTERVAL_MS := 18.0
## Maximum allowable single-frame streaming stall in milliseconds before logging a degradation.
const MAX_STREAMING_STALL_THRESHOLD_MS := 33.333


## True when a candidate population count fits within the authored simulation budget.
static func is_within_budget(civilians: int, hostiles: int, vehicles: int) -> bool:
	return civilians <= MAX_NEARBY_CIVILIANS and hostiles <= MAX_HOSTILE_COMBATANTS and vehicles <= MAX_MOVING_TRAFFIC_VEHICLES


## True when a frame interval conforms to the smooth 60fps performance budget.
static func is_acceptable_frame_interval(frame_interval_ms: float) -> bool:
	return frame_interval_ms <= MAX_STREAMING_STALL_THRESHOLD_MS
