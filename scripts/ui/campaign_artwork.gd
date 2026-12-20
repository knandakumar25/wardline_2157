class_name CampaignArtwork
extends RefCounted
## Shared rendering of the original later-campaign plates and the established illustrated operative
## sheets. Environment layers are decorative; gameplay hurtboxes and platforms stay authoritative.
## Port of CampaignArtwork.cs. Every draw_* method takes the CanvasItem that is currently inside its
## _draw callback.

static var _textures: Dictionary = {}
## cues.json path -> Array of {"start", "end", "speaker"}.
static var _cues: Dictionary = {}

const _IDS: Array[String] = ["surya_prime", "oceanus", "cyber_shogun", "phoenicia", "mirage_blade", "apex_titan"]
const _NAMES: Array[String] = ["SURYA", "OCEANUS", "KAITO", "AURA", "MIRAGE", "TITAN"]
const _COLORS: Array[Color] = [Color("ffe29a"), Color("66d9e8"), Color("f87171"), Color("f472b6"), Color("34d399"), Color("c084fc")]
const _POSITIONS: Array[float] = [470.0, 665.0, 860.0, 1055.0, 1250.0, 1450.0]


## Resource root for one of the seven reviewed environment families.
static func family_path(family: String) -> String:
	return "res://assets/environments/later_campaign/%s/" % family


## Checks essential art before presentation; missing speech remains a separate timed-subtitle fallback.
static func available(family: String, art_path: String) -> bool:
	return FileAccess.file_exists(art_path.trim_suffix("/") + "/cues.json") \
		and ResourceLoader.exists(family_path(family) + "environment_structure.png") \
		and ResourceLoader.exists(family_path(family) + "aftermath_structure.png")


## Loads each validated texture once; null when the file is absent.
static func _texture(path: String) -> Texture2D:
	if _textures.has(path):
		return _textures[path]
	if not ResourceLoader.exists(path):
		return null
	var texture := load(path) as Texture2D
	if texture != null:
		_textures[path] = texture
	return texture


## Draws independent base/architecture/emissive plates in the caller's existing camera transform.
static func draw_environment(canvas: CanvasItem, family: String, seconds: float, aftermath: bool = false, draw_base: bool = true) -> void:
	var prefix := "aftermath" if aftermath else "environment"
	for layer in ["base", "structure", "lights"]:
		if layer == "base" and not draw_base:
			continue
		var texture := _texture(family_path(family) + prefix + "_" + layer + ".png")
		if texture == null:
			continue
		var alpha := 0.86 + sin(seconds * 1.4) * 0.12 if layer == "lights" else 1.0
		canvas.draw_texture_rect(texture, Rect2(0, 0, 1920, 1080), false, Color(1, 1, 1, alpha))


## The authored speaker (upper case) and how long ago their cue began; ("", 0) when nobody speaks.
## Reads cues.json once per folder.
static func _speaker_at(art_path: String, seconds: float) -> Dictionary:
	var path := art_path.trim_suffix("/") + "/cues.json"
	if not _cues.has(path):
		var list: Array = []
		if FileAccess.file_exists(path):
			var parser := JSON.new()
			if parser.parse(FileAccess.get_file_as_string(path)) == OK and parser.data is Array:
				for cue: Dictionary in parser.data:
					list.append({"start": float(cue["start"]), "end": float(cue["end"]), "speaker": str(cue.get("speaker", "")).to_upper()})
		_cues[path] = list
	for cue: Dictionary in _cues[path]:
		if seconds >= cue["start"] and seconds < cue["end"]:
			return {"speaker": cue["speaker"], "age": seconds - cue["start"]}
	return {"speaker": "", "age": 0.0}


## Moves dialogue shots toward the recognizable speaker, keeping a smooth transition from the authored camera.
static func focus(art_path: String, seconds: float, authored: Vector2) -> Vector2:
	var cue := _speaker_at(art_path, seconds)
	var speaker_name: String = cue["speaker"]
	var speaker := -1
	for i in _NAMES.size():
		if speaker_name.begins_with(_NAMES[i]):
			speaker = i
			break
	var blend := smoothstep(0.0, 1.0, clampf(float(cue["age"]) / 1.2, 0.0, 1.0))
	# Off-screen command narration shows the whole setting and squad, avoiding low cropped feet.
	if speaker_name.begins_with("AXIOM"):
		return authored.lerp(Vector2(960, 560), blend)
	if speaker_name.begins_with("VOID COMMANDER"):
		return authored.lerp(Vector2(960, 450), blend)
	if speaker < 0:
		return authored
	return authored.lerp(Vector2(_POSITIONS[speaker], 575), blend)


## Draws the six-operative squad at readable scale, with equipment and speaker beacons.
static func draw_squad(canvas: CanvasItem, art_path: String, seconds: float) -> void:
	var speaker_name: String = _speaker_at(art_path, seconds)["speaker"]
	for i in _IDS.size():
		var speaking := speaker_name.begins_with(_NAMES[i])
		var feet := Vector2(_POSITIONS[i], 765.0 + sin(seconds * 1.6 + i) * 1.2)
		var height := 255.0 if (i == 0 or i == 5) else 235.0
		draw_operative(canvas, _IDS[i], feet, height, speaking)
		canvas.draw_arc(feet + Vector2(0, 6), 51.0 if speaking else 32.0, 0.0, TAU, 32,
			Color(_COLORS[i], 0.85 if speaking else 0.25), 3.0 if speaking else 1.0, true)
		if speaking:
			canvas.draw_string(ThemeDB.fallback_font, feet + Vector2(-60, -height - 24), _NAMES[i],
				HORIZONTAL_ALIGNMENT_LEFT, -1, 20, _COLORS[i])


## Draws one squad member from their SpriteCook atlas (assets/characters/rendered/<id>_atlas.png),
## or nothing while that atlas is not made yet (an intentional gap). Each 256x256 cell puts the feet
## on y=224 and centres the body, so the cell is scaled to [param height] over that baseline and
## placed with its baseline on [param feet]. A speaker uses the second idle frame.
static func draw_operative(canvas: CanvasItem, id: String, feet: Vector2, height: float, speaking: bool) -> void:
	var texture := _texture("res://assets/characters/rendered/%s_atlas.png" % id)
	if texture == null:
		return
	const CELL := 256.0
	const BASELINE := 224.0
	var scale := height / BASELINE
	var region := Rect2(CELL if speaking else 0.0, 0, CELL, CELL)
	canvas.draw_texture_rect_region(texture, Rect2(feet.x - CELL / 2.0 * scale, feet.y - BASELINE * scale, CELL * scale, CELL * scale), region)


## Draws one SpriteCook civilian at the requested foot position; false (and nothing drawn) when the art is absent.
static func draw_civilian(canvas: CanvasItem, feet: Vector2, height: float, variant: int = 0) -> bool:
	var texture := _texture("res://assets/environment/names/civilians.png")
	if texture == null:
		return false
	variant = clampi(variant, 0, 2)
	# Measured alpha bounds of the three separated figures in the approved 512x512 sheet.
	var left := 0 if variant == 0 else (171 if variant == 1 else 341)
	var width := 170 if variant == 1 else 171
	var baseline := 443 if variant == 1 else 453
	var centre := 74.5 if variant == 0 else (85.0 if variant == 1 else 100.0)
	var scale := height / 394.0
	canvas.draw_texture_rect_region(texture,
		Rect2(feet.x - centre * scale, feet.y - baseline * scale, width * scale, baseline * scale),
		Rect2(left, 0, width, baseline))
	return true


## Reuses the deployment drone's authored region without stretching its proportions.
static func draw_drone(canvas: CanvasItem, centre: Vector2, width: float) -> void:
	var size := Vector2(width, width / 4.0)
	for layer in ["structure", "lights"]:
		var texture := _texture("res://assets/cutscenes/deployment/live/drone_%s.png" % layer)
		if texture != null:
			canvas.draw_texture_rect_region(texture, Rect2(centre - size / 2.0, size), Rect2(840, 440, 240, 60))


## Attaches the SpriteCook boss body to its shared visual transform as two unshaded sprites. Missing
## art leaves a gap rather than bringing back a different character design.
static func attach_boss(boss: Node2D, family: String) -> void:
	var body: Node2D = boss.get_node_or_null("VisualRoot")
	if body == null:
		body = boss
	for layer in ["structure", "lights"]:
		var texture := _texture(family_path(family) + "boss_" + layer + ".png")
		if texture == null:
			continue
		var sprite := Sprite2D.new()
		sprite.name = "Armor_" + layer
		sprite.texture = texture
		sprite.scale = Vector2.ONE * 0.45
		sprite.position = Vector2(0, -7)
		sprite.z_index = 2
		sprite.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		var material := CanvasItemMaterial.new()
		material.light_mode = CanvasItemMaterial.LIGHT_MODE_UNSHADED
		sprite.material = material
		body.add_child(sprite)


## Fits the boss plates into a staging box without stretching their aspect ratio.
static func draw_boss(canvas: CanvasItem, family: String, destination: Rect2, tint: Color = Color.WHITE) -> void:
	for layer in ["structure", "lights"]:
		var texture := _texture(family_path(family) + "boss_" + layer + ".png")
		if texture == null:
			continue
		var native := texture.get_size()
		var fit := minf(destination.size.x / native.x, destination.size.y / native.y)
		var size := native * fit
		canvas.draw_texture_rect(texture, Rect2(destination.position + (destination.size - size) * 0.5, size), false, tint)


## Uses the same armor plate for a cinematic commander and its gameplay encounter.
static func draw_commander(canvas: CanvasItem, feet: Vector2) -> void:
	draw_boss(canvas, "judgment_day", Rect2(feet + Vector2(-130, -225), Vector2(260, 260)))
