class_name AegisDialogue
extends Node
## Compatibility adapter forwarding mission events to the single shared English speech owner.

## Mission owning subtitle presentation and speech cancellation.
var mission: Node
## Retained scene API; recording paths now come from the verified shared catalog.
var voice_directory: String = "res://assets/audio/aegis/"


## Keeps the gameplay pause contract: only the shared owner processes during pause.
func _ready() -> void:
	process_mode = Node.PROCESS_MODE_PAUSABLE


## Queues an authored mission event in trigger order, without a competing audio player.
func enqueue(id: String) -> void:
	mission.play_story_cue("aegis." + id)


## Recovery and results cancel the shared owner immediately.
func cancel() -> void:
	if mission.speech != null:
		mission.speech.cancel()


## Boss phase lines belong to the current attempt and may replay after recovery.
func reset_boss_attempt() -> void:
	for id in ["arena", "phase2", "phase3"]:
		mission.speech.forget("aegis." + id)
