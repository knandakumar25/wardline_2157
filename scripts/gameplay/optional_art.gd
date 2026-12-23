class_name OptionalArt
extends RefCounted
## Loads art that may be absent. The Blender-made images were deleted on 2026-11-11 and are being
## remade with SpriteCook (see docs/ART_REGENERATION.md); until each file comes back, callers get
## null and leave a gap instead of logging a load error. A regenerated file at the same path is
## used with no code change.


## The texture at [param path], or null when the file does not exist.
static func texture(path: String) -> Texture2D:
	return load(path) as Texture2D if ResourceLoader.exists(path) else null
