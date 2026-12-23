extends SceneTree
## Renders a cutscene stage (C# or GDScript) at fixed timestamps to PNG files, for the side-by-side
## comparison in compare_renders.py. Needs a real window (not --headless), because the headless
## renderer draws nothing.
##
## Usage (from the repo root, normal window):
##   Godot --path . --script tools/convert/render_stage.gd -- <script path> <output prefix> <seconds,seconds,...> [width] [height]
## Example:
##   Godot --path . --script tools/convert/render_stage.gd -- res://scripts/ui/WildfireStage.cs out/wf_cs 0.5,12,25
## Each image is written to "<output prefix>_<seconds>.png". The stage is any Control with a
## `Seconds` (C#) or `seconds` (GDScript) property; the time is set before every frame is drawn.

const DEFAULT_SIZE := Vector2i(1920, 1080)


func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 3:
		push_error("usage: -- <script path> <output prefix> <seconds,...> [width] [height]")
		quit(2)
		return
	var size := DEFAULT_SIZE
	if args.size() >= 5:
		size = Vector2i(int(args[3]), int(args[4]))
	root.size = size
	root.content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	var script := load(args[0]) as Script
	if script == null:
		push_error("cannot load " + args[0])
		quit(2)
		return
	var stage := script.new() as Node
	AudioServer.set_bus_mute(0, true)  # the overlays start their own sound; keep the comparison silent
	if stage is Control:
		(stage as Control).size = Vector2(size)
	root.add_child(stage)
	_render(stage, args[1], args[2].split(","), size)


## Draws the stage at each timestamp and saves the frame; quits when done.
## A node with `seek`/`Seek` is a full overlay (stage + subtitles + buttons): its own clock is switched off and
## the timeline is set by seeking. Otherwise it is a bare stage with a `seconds`/`Seconds` property, and a
## node with neither is a static screen that is only drawn.
func _render(stage: Node, prefix: String, times: PackedStringArray, size: Vector2i) -> void:
	DirAccess.make_dir_recursive_absolute(prefix.get_base_dir())
	var seek_name := "seek" if stage.has_method("seek") else ("Seek" if stage.has_method("Seek") else "")
	if seek_name != "":
		stage.set_process(false)
		stage.set_process_input(false)
	for _warm_up in 5:  # let the first frame settle (textures, focus, layout) before anything is captured
		await process_frame
	for text in times:
		var seconds := float(text)
		if not is_instance_valid(stage):
			push_error("overlay freed itself before %s s" % text)
			quit(3)
			return
		if seek_name != "":
			stage.call(seek_name, seconds)
		elif "seconds" in stage:
			stage.set("seconds", seconds)
		elif "Seconds" in stage:
			stage.set("Seconds", seconds)
		if stage is Control:
			(stage as Control).size = Vector2(size)
			(stage as Control).queue_redraw()
		await process_frame
		await process_frame
		var image := root.get_texture().get_image()
		image.save_png("%s_%s.png" % [prefix, text])
	quit(0)
