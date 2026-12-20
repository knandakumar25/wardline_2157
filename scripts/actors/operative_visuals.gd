class_name OperativeVisuals
extends RefCounted
## Resources for the operative and enemy sprite animations in assets/characters/rendered.
## Port of OperativeVisuals.cs. Until a SpriteCook file exists the loaders return null or an
## invisible placeholder, so characters leave a gap instead of logging load errors; a regenerated
## .tres at the same path is picked up with no code change.

## Every animation name actor scripts play or assign. The placeholder defines all of them because
## AnimatedSprite2D.play reports an error for an unknown animation.
const ANIMATION_NAMES: Array[String] = ["default", "idle", "running", "jumping", "falling", "double_jump", "hit",
	"blade_dash", "sword_attack", "karate_attack", "finished"]
## Animations that play once, so callers waiting on animation_finished are released.
const ONE_SHOT: Array[String] = ["blade_dash", "sword_attack", "karate_attack", "hit"]

static var _placeholder: SpriteFrames


## Path of the SpriteFrames resource for the named operative.
static func resource_path(operative_name: String) -> String:
	return "res://assets/characters/rendered/%s.tres" % OperativeRegistry.get_profile(operative_name).id


## Path of the selection-card portrait for the named operative.
static func portrait_path(operative_name: String) -> String:
	return "res://assets/characters/rendered/%s_portrait.png" % OperativeRegistry.get_profile(operative_name).id


## The named operative's animations, or the invisible placeholder when the art is missing.
static func load_frames(operative_name: String) -> SpriteFrames:
	return load_frames_at(resource_path(operative_name))


## A SpriteFrames resource by path, or the placeholder when the file is missing.
static func load_frames_at(path: String) -> SpriteFrames:
	var frames := _try_load_at(path)
	return frames if frames != null else placeholder()


## The named operative's animations, or null when the art is missing.
static func try_load_frames(operative_name: String) -> SpriteFrames:
	return _try_load_at(resource_path(operative_name))


## Shared placeholder: every expected animation holds one frame with no texture, so the character is
## invisible while its collision, hit boxes and scripts keep working.
static func placeholder() -> SpriteFrames:
	if _placeholder == null:
		_placeholder = _build_placeholder()
	return _placeholder


## Loads a SpriteFrames resource if the file exists.
static func _try_load_at(path: String) -> SpriteFrames:
	return load(path) as SpriteFrames if ResourceLoader.exists(path) else null


## Builds the placeholder with every animation name.
static func _build_placeholder() -> SpriteFrames:
	var frames := SpriteFrames.new()
	for animation_name in ANIMATION_NAMES:
		if not frames.has_animation(animation_name):
			frames.add_animation(animation_name)
		frames.set_animation_loop(animation_name, not ONE_SHOT.has(animation_name))
		frames.add_frame(animation_name, null)
	return frames
