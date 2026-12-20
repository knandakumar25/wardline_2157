# class_name is added at the final switch: the C# class of the same name is a [GlobalClass] and would clash until it is deleted.
extends Control
## Shows a 0-100 value as a row of glowing LED segments, an "inspection panel" look in place of a
## continuous progress bar.

@export var stat_name: String = "SPEED"
## Value range 0 to 100.
@export var value: float = 85.0
@export var segment_count: int = 10

static var _rajdhani: FontFile


## Reserves the bar's height and lets it fill the row.
func _ready() -> void:
	custom_minimum_size = Vector2(0, 42)
	size_flags_horizontal = Control.SIZE_EXPAND_FILL


## Updates the label and value, then redraws the segments.
func set_stat(label: String, new_value: float) -> void:
	stat_name = label
	value = new_value
	queue_redraw()


## The Rajdhani font used for the numbers.
static func _base_font() -> FontFile:
	if _rajdhani == null:
		_rajdhani = load("res://assets/fonts/Rajdhani-Bold.ttf") as FontFile
	return _rajdhani


## The locale's font so non-Latin glyphs draw, or the default font.
static func _active_font(default_font: Font) -> Font:
	var font := load("res://assets/fonts/" + LocaleCatalog.resolve(TranslationServer.get_locale()).font) as Font
	return font if font != null else default_font


## Draws the label, the "n / 100" readout and the LED segments.
func _draw() -> void:
	if size.x <= 0 or size.y <= 0:
		return
	var base := _base_font()
	var text_color := Color(0.85, 0.92, 1.0, 0.95)
	var cyan := Color(0.0, 0.94, 1.0, 1.0)
	# Authored casing is kept (Turkish dotted I and caseless scripts), so no upper-casing here.
	draw_string(_active_font(base), Vector2(0, 16), TranslationServer.translate(stat_name), HORIZONTAL_ALIGNMENT_LEFT, size.x, 16, text_color)
	# The fraction stays value/maximum in right-to-left menus; automatic bidi would reverse its operands.
	draw_string(base, Vector2(0, 16), "%d / 100" % int(value), HORIZONTAL_ALIGNMENT_RIGHT, size.x, 16, cyan,
		TextServer.JUSTIFICATION_NONE, TextServer.DIRECTION_LTR)
	var start_y := 22.0
	var bar_height := 14.0
	var spacing := 4.0
	var segment_width := (size.x - spacing * (segment_count - 1)) / segment_count
	var filled := clampi(roundi(value / 100.0 * segment_count), 0, segment_count)
	var filled_color := Color(0.0, 0.94, 1.0, 0.9)
	var unfilled_color := Color(0.06, 0.09, 0.2, 0.8)
	var border_color := Color(0.12, 0.2, 0.4, 0.6)
	for i in segment_count:
		var x := i * (segment_width + spacing)
		var rect := Rect2(x, start_y, segment_width, bar_height)
		draw_rect(rect, filled_color if i < filled else unfilled_color)
		draw_rect(rect, border_color, false, 1.0)
		if i < filled:
			# A white line along the top of lit segments gives the LED effect.
			draw_line(Vector2(x, start_y), Vector2(x + segment_width, start_y), Color(1, 1, 1, 0.8), 1.5)
