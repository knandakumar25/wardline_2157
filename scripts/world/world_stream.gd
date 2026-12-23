class_name WorldStream
extends RefCounted
## Bounded 5x5 data/prefetch window. At most one 25-chunk worker batch exists; stale results are
## discarded. Chunk addresses are [Vector3i] (x, y, layer).

var _task_id: int = -1
var _results: Array = []
var _requested: Vector3i = Vector3i.ZERO
var _cache: Dictionary = {}
var _world: WorldDefinition


## Creates a stream for one city (Los Angeles when null). Changing city replaces the stream, so a
## late batch cannot land in the wrong world.
func _init(world: WorldDefinition = null) -> void:
	_world = world if world != null else WorldCatalog.definition()


## Chunk address -> [WorldGeneration.WorldChunkData] for the chunks currently held.
func cache() -> Dictionary:
	return _cache


## True while a worker batch is running or waiting to be collected.
func busy() -> bool:
	return _task_id >= 0


## Starts a worker batch without any scene-tree calls; repeated requests wait for the previous bounded batch.
func request(center: Vector3i) -> void:
	if _task_id >= 0:
		return
	_requested = center
	var missing: Array = []
	for address in window(center, 2):
		if not _cache.has(address):
			missing.append(address)
	# Build the city's lazy content here, on the calling thread, so workers only read it.
	_world.content()
	_world.clear_areas()
	var world := _world
	_results = []
	_results.resize(missing.size())
	_task_id = WorkerThreadPool.add_task(func() -> void:
		for i in missing.size():
			_results[i] = WorldGeneration.generate(missing[i], world))


## Accepts completed data on the main thread, evicts outside the current window and bounds the
## cache at 25. Returns true when the batch finished and was for [param center].
func pump(center: Vector3i) -> bool:
	if _task_id < 0 or not WorkerThreadPool.is_task_completed(_task_id):
		return false
	WorkerThreadPool.wait_for_task_completion(_task_id)
	_task_id = -1
	var wanted := {}
	for address in window(center, 2):
		wanted[address] = true
	for key in _cache.keys():
		if not wanted.has(key):
			_cache.erase(key)
	for data: WorldGeneration.WorldChunkData in _results:
		if wanted.has(data.address):
			_cache[data.address] = data
	_results = []
	return _requested == center


## Enumerates a fixed square ordered by distance so active centre chunks apply before their
## neighbours. Chunks at equal distance stay in row-major order (a stable sort).
static func window(center: Vector3i, radius: int) -> Array:
	var buckets: Array = []
	for i in range(2 * radius + 1):
		buckets.append([])
	for y in range(-radius, radius + 1):
		for x in range(-radius, radius + 1):
			buckets[absi(x) + absi(y)].append(Vector3i(center.x + x, center.y + y, center.z))
	var ordered: Array = []
	for bucket in buckets:
		ordered.append_array(bucket)
	return ordered
