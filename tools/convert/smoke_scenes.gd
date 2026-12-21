extends SceneTree
## Loads, instantiates and runs every scene under res://scenes for a few frames, one after another, and
## prints "SMOKE ok/FAILED <path>". Script errors show up in the Godot output between those lines.
## Headless is enough to catch bad script paths, renamed exported properties and _ready failures; it does
## not prove play. Usage: Godot --headless --path . --script tools/convert/smoke_scenes.gd [-- <name filter>]


func _initialize() -> void:
	var filter := ""
	var args := OS.get_cmdline_user_args()
	if args.size() > 0:
		filter = args[0]
	var paths: Array[String] = []
	_collect("res://scenes", paths)
	paths.sort()
	_run(paths, filter)


## Recursively lists every .tscn under [dir].
func _collect(dir: String, into: Array[String]) -> void:
	for sub in DirAccess.get_directories_at(dir):
		_collect(dir + "/" + sub, into)
	for file in DirAccess.get_files_at(dir):
		if file.ends_with(".tscn"):
			into.append(dir + "/" + file)


func _run(paths: Array[String], filter: String) -> void:
	var failed := 0
	for path in paths:
		if filter != "" and not path.contains(filter):
			continue
		var packed := load(path) as PackedScene
		if packed == null:
			print("SMOKE FAILED (load) ", path)
			failed += 1
			continue
		var node := packed.instantiate()
		if node == null:
			print("SMOKE FAILED (instantiate) ", path)
			failed += 1
			continue
		root.add_child(node)
		for _i in 3:
			await process_frame
		if is_instance_valid(node):
			node.queue_free()
		await process_frame
		print("SMOKE ok ", path)
	print("SMOKE done, failed: ", failed)
	quit(0)
