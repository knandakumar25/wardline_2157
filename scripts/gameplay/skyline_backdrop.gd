class_name SkylineBackdrop
extends Node2D
## A procedural parallax skyline: gradient sky, breathing horizon glow and four building layers
## scrolled by the camera, with lit windows keyed to the building so they never flicker.

## Colour schemes.
enum Palette { NIGHT, WILDFIRE, NEON_RUST, CITADEL, DAWN, DUSK }

## Active colour scheme.
var palette: Palette = Palette.NIGHT
## Camera centre in world pixels; drives the parallax.
var camera_center: Vector2 = Vector2.ZERO
## Visible size in pixels.
var view_size: Vector2 = Vector2(1920.0, 1080.0)
var _time := 0.0


## Animates the horizon glow.
func _process(delta: float) -> void:
	_time += delta
	queue_redraw()


## Deterministic 0..1 hash of two numbers.
static func _hash(x: float, y: float) -> float:
	var v := sin(x * 12.9898 + y * 78.233) * 43758.5453
	return v - floorf(v)


## The seven scheme colours: top, bottom, far, mid, near, window, glow.
func _colours() -> Array[Color]:
	match palette:
		Palette.WILDFIRE: return [Color("#1b0a12"), Color("#7a2a1a"), Color("#3a1418"), Color("#2a0f14"), Color("#170a0e"), Color("#ffb34a"), Color("#ff7a2e")]
		Palette.NEON_RUST: return [Color("#08141c"), Color("#2c3e40"), Color("#1d3138"), Color("#15242b"), Color("#0d171c"), Color("#6ff3ff"), Color("#ff5fb8")]
		Palette.CITADEL: return [Color("#0b0a22"), Color("#3b2a68"), Color("#2a2152"), Color("#1d1840"), Color("#110e2a"), Color("#e6eeff"), Color("#8f7bff")]
		Palette.DAWN: return [Color("#123a4a"), Color("#c98f8a"), Color("#2b5866"), Color("#1e4453"), Color("#132f3b"), Color("#ffe2c0"), Color("#ff9fb0")]
		Palette.DUSK: return [Color("#2a1830"), Color("#c9713a"), Color("#5a2e3a"), Color("#40222f"), Color("#2a1722"), Color("#ffd98a"), Color("#ff9a4a")]
	return [Color("#080b1f"), Color("#2a3566"), Color("#1f2a55"), Color("#161e42"), Color("#0d1230"), Color("#ffd8a0"), Color("#7a8cff")]


## Draws the sky, the glow bands and the four layers.
func _draw() -> void:
	var c := _colours()
	var w := view_size.x
	var h := view_size.y
	draw_polygon(PackedVector2Array([Vector2(0, 0), Vector2(w, 0), Vector2(w, h), Vector2(0, h)]),
		PackedColorArray([c[0], c[0], c[1], c[1]]))
	var pulse := 0.85 + sin(_time * 1.3) * 0.15
	for i in 6:
		draw_rect(Rect2(0, h * 0.55 + i * h * 0.07, w, h * 0.07), Color(c[6], (0.05 + i * 0.025) * pulse))
	var colours: Array[Color] = [c[2], c[3], c[4], c[4].darkened(0.35)]
	var factors := [0.06, 0.12, 0.22, 0.38]
	var baseline := [0.74, 0.80, 0.88, 1.02]
	var max_height := [0.42, 0.5, 0.55, 0.5]
	for layer in 4:
		_draw_layer(layer, colours[layer], factors[layer], baseline[layer], max_height[layer], c[5])


## One parallax layer of towers, antennas and (on nearer layers) lit windows.
func _draw_layer(layer: int, colour: Color, factor: float, baseline_fraction: float, max_height_fraction: float, window: Color) -> void:
	var w := view_size.x
	var h := view_size.y
	var scroll := camera_center.x * factor
	var base_y := h * baseline_fraction - (camera_center.y + 250.0) * factor * 0.15
	var step := 150.0 + layer * 40.0
	var first := floori(scroll / step) - 1
	var last := ceili((scroll + w) / step) + 2
	for k in range(first, last + 1):
		var bw := step * (0.7 + _hash(k, layer) * 0.6)
		var bh := h * max_height_fraction * (0.25 + _hash(k, layer + 9.0) * 0.75)
		var x := k * step - scroll
		draw_rect(Rect2(x, base_y - bh, bw, bh + h), colour)
		if _hash(k, layer + 3.0) > 0.7:
			draw_line(Vector2(x + bw * 0.5, base_y - bh), Vector2(x + bw * 0.5, base_y - bh - 40.0 - layer * 10.0), colour, 3.0)
		if layer < 1:
			continue
		# Window lighting is keyed on (building, row, column), not screen position, so it never flickers.
		var row := 0
		var wy := base_y - bh + 14.0
		while wy < base_y - 8.0:
			var col := 0
			var wx := x + 10.0
			while wx < x + bw - 12.0:
				if _hash(k * 31 + col, row + layer * 97) > 0.72:
					draw_rect(Rect2(wx, wy, 8.0, 12.0), Color(window, 0.35 + 0.35 * _hash(col + k, row)))
				wx += 24.0
				col += 1
			wy += 26.0
			row += 1
