class_name StandInAssets
extends RefCounted
## Optional legacy sound and motorcycle lookups, which stay silent or empty when their files are
## absent. Character and enemy bodies use SpriteCook resources, not this helper. Port of
## StandInAssets.cs; see docs/STAND_IN_ASSETS.md for the sources and licences.

const _SOUNDS := "res://assets/stand_in/kenney_scifi_sounds/"
## Top-down motorcycle facing up the image (Kenney Racing Pack).
const BIKE_TEXTURE := "res://assets/stand_in/kenney_racing/motorcycle_blue.png"
## Low engine hum, looped while the electric bike is ridden.
const BIKE_ENGINE := _SOUNDS + "spaceEngineLow_000.ogg"
## Heavy shot for the sentry's locked beam.
const BEAM_SHOT := _SOUNDS + "laserLarge_000.ogg"
## Short shot for each round of the gunner's burst.
const ROUND_SHOT := _SOUNDS + "laserRetro_000.ogg"
## Metal hit for an open-world drone's landed strike.
const STRIKE := _SOUNDS + "impactMetal_000.ogg"
## Explosion played when one of these enemies is destroyed.
const EXPLOSION := _SOUNDS + "explosionCrunch_000.ogg"


## The texture at [param path], or null when it has been removed.
static func texture(path: String) -> Texture2D:
	return load(path) as Texture2D if ResourceLoader.exists(path) else null


## Adds a positional player on the SFX bus as a child of [param owner]; call from _ready. Returns null
## when the sound has been removed. [param looped] sets the loop flag on the shared cached stream, so
## use one file per purpose.
static func add_player(owner: Node, path: String, volume_db: float, looped: bool = false) -> AudioStreamPlayer2D:
	if not ResourceLoader.exists(path):
		return null
	var stream := load(path) as AudioStream
	if stream == null:
		return null
	if looped and stream is AudioStreamOggVorbis:
		(stream as AudioStreamOggVorbis).loop = true
	var player := AudioStreamPlayer2D.new()
	player.stream = stream
	player.volume_db = volume_db
	player.max_distance = 1200.0
	player.bus = "SFX"
	owner.add_child(player)
	return player


## Starts a player if it exists and is in the scene tree; standalone tests stay silent.
static func play(player: AudioStreamPlayer2D) -> void:
	if player != null and player.is_inside_tree():
		player.play()


## Plays a one-shot sound at [param anchor]'s position so it survives the anchor being freed in the
## same frame. The player frees itself when finished and is added to the scene root, not the anchor's
## parent, because encounter code iterates its children and treats each as an enemy.
static func play_detached(anchor: Node2D, path: String, volume_db: float) -> void:
	if not anchor.is_inside_tree() or not ResourceLoader.exists(path):
		return
	var stream := load(path) as AudioStream
	if stream == null:
		return
	var player := AudioStreamPlayer2D.new()
	player.stream = stream
	player.volume_db = volume_db
	player.max_distance = 1200.0
	player.bus = "SFX"
	anchor.get_tree().root.add_child(player)
	player.global_position = anchor.global_position
	player.finished.connect(player.queue_free)
	player.play()
