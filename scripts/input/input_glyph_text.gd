class_name InputGlyphText
extends RefCounted
## Carries controller button images through ordinary prompt strings and draws them in
## [RichTextLabel]s.
##
## Prompt text is built by joining translated words with bindings, so an image has to travel inside
## a plain string. [method mark] wraps an image path and its text label in three private-use
## characters. A marked string must only reach a label through [method set_label], which turns each
## marker into an inline [code][img][/code] and escapes everything else, or through [method
## to_plain], which keeps the text label. Writing a marked string straight into a [Label] would show
## the marker characters, so callers ask for marked bindings only where the destination is a rich
## label set up here.

## Private-use characters that open, split and close one image marker.
const OPEN := "\ue000"
const SPLIT := "\ue001"
const CLOSE := "\ue002"

## Meta key holding the plain (image-free) text of a rich prompt label, for tests and accessibility.
const PLAIN_META := "input_prompt_plain"


## Builds one image marker. [param label] is the text shown when images are not drawn.
static func mark(path: String, label: String) -> String:
	return OPEN + path + SPLIT + label + CLOSE


## True when the text holds at least one image marker.
static func has_image(text: String) -> bool:
	return text.contains(OPEN)


## Replaces every marker with its text label; text without markers is returned unchanged.
static func to_plain(text: String) -> String:
	return _convert(text, 0, false)


## Converts marked text to BBCode: markers become [code][img height=H]path[/img][/code] and every
## other character is escaped, so translated text containing brackets is never read as a tag.
## [param height] is the image height in pixels, usually a little above the font size.
static func to_bbcode(text: String, height: int) -> String:
	return _convert(text, height, true)


## Walks the string once, copying text and expanding markers either to images or to labels.
static func _convert(text: String, height: int, rich: bool) -> String:
	if text.is_empty():
		return ""
	var output := ""
	var i := 0
	while i < text.length():
		var c := text[i]
		var split := text.find(SPLIT, i + 1) if c == OPEN else -1
		var close := text.find(CLOSE, split + 1) if split > 0 else -1
		if close > 0:
			var path := text.substr(i + 1, split - i - 1)
			var label := text.substr(split + 1, close - split - 1)
			output += "[img height=%d]%s[/img]" % [height, path] if rich else label
			i = close + 1
			continue
		# A stray marker character (never produced by mark) is dropped rather than shown.
		if c == OPEN or c == SPLIT or c == CLOSE:
			i += 1
			continue
		if rich and c == "[":
			output += "[lb]"
		elif rich and c == "]":
			output += "[rb]"
		else:
			output += c
		i += 1
	return output


## Creates a prompt label that can show button images: BBCode on, sized to its content, no
## scrolling, word wrapping and mouse-transparent, with the given font size, colour and optional
## font.
static func create_label(font_size: int, color: Color, font: Font = null) -> RichTextLabel:
	var label := RichTextLabel.new()
	label.bbcode_enabled = true
	label.fit_content = true
	label.scroll_active = false
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
	# The 128 px button images are shrunk to text height; mipmaps keep them smooth.
	label.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	label.add_theme_font_size_override("normal_font_size", font_size)
	label.add_theme_color_override("default_color", color)
	if font != null:
		label.add_theme_font_override("normal_font", font)
	return label


## Shows marked text in a rich label. Images are sized from the label's font size, and the plain
## version is kept in the [constant PLAIN_META] meta for [method plain].
static func set_label(label: RichTextLabel, text: String) -> void:
	if not is_instance_valid(label):
		return
	var height := roundi(maxf(12.0, label.get_theme_font_size("normal_font_size")) * 1.35)
	label.set_meta(PLAIN_META, to_plain(text))
	label.text = to_bbcode(text, height)


## Reads what a prompt control says, without images: a rich label's saved plain text or a Label's
## text.
static func plain(control: Control) -> String:
	if control is RichTextLabel:
		return control.get_meta(PLAIN_META) if control.has_meta(PLAIN_META) else control.get_parsed_text()
	if control is Label:
		return control.text
	if control is Button:
		if control.has_meta(PLAIN_META) and control.text.length() == 0:
			return control.get_meta(PLAIN_META)
		return control.text
	return ""


## Replaces a scene-authored [Label] with an equivalent rich label in the same place: same name,
## parent position, anchors, offsets, size flags, minimum size, visibility, alignment, wrapping,
## font, font size, colour and outline. The old label is freed, so callers must keep the returned
## node instead. A new rich label is always created.
static func upgrade(label: Label) -> RichTextLabel:
	var rich := create_label(label.get_theme_font_size("font_size"), label.get_theme_color("font_color"), label.get_theme_font("font"))
	rich.name = label.name
	rich.visible = label.visible
	rich.modulate = label.modulate
	rich.self_modulate = label.self_modulate
	rich.z_index = label.z_index
	rich.horizontal_alignment = label.horizontal_alignment
	rich.vertical_alignment = label.vertical_alignment
	rich.autowrap_mode = TextServer.AUTOWRAP_OFF if label.autowrap_mode == TextServer.AUTOWRAP_OFF else TextServer.AUTOWRAP_WORD_SMART
	rich.size_flags_horizontal = label.size_flags_horizontal
	rich.size_flags_vertical = label.size_flags_vertical
	rich.size_flags_stretch_ratio = label.size_flags_stretch_ratio
	rich.custom_minimum_size = label.custom_minimum_size
	rich.anchor_left = label.anchor_left
	rich.anchor_top = label.anchor_top
	rich.anchor_right = label.anchor_right
	rich.anchor_bottom = label.anchor_bottom
	rich.offset_left = label.offset_left
	rich.offset_top = label.offset_top
	rich.offset_right = label.offset_right
	rich.offset_bottom = label.offset_bottom
	rich.grow_horizontal = label.grow_horizontal
	rich.grow_vertical = label.grow_vertical
	if label.has_theme_color_override("font_outline_color"):
		rich.add_theme_color_override("font_outline_color", label.get_theme_color("font_outline_color"))
	if label.has_theme_constant_override("outline_size"):
		rich.add_theme_constant_override("outline_size", label.get_theme_constant("outline_size"))
	if label.has_theme_color_override("font_shadow_color"):
		rich.add_theme_color_override("font_shadow_color", label.get_theme_color("font_shadow_color"))
	set_label(rich, label.text)
	var parent := label.get_parent()
	if parent != null:
		var index := label.get_index()
		parent.remove_child(label)
		parent.add_child(rich)
		parent.move_child(rich, index)
	label.queue_free()
	return rich


## Shows marked text on a [Button]. Buttons cannot draw BBCode, so when the text has an image the
## button text is cleared and a centred, mouse-transparent rich label child draws it; clicks, focus
## and the button's size stay with the button. Text without images is set normally.
static func set_button(button: Button, text: String) -> void:
	if not is_instance_valid(button):
		return
	var overlay := button.get_node_or_null("PromptGlyphs") as RichTextLabel
	if not has_image(text):
		if overlay != null:
			overlay.visible = false
		button.text = text
		# The tooltip and saved plain text only exist for the image overlay; drop them with it.
		if button.has_meta(PLAIN_META):
			button.remove_meta(PLAIN_META)
			button.tooltip_text = ""
		return
	if overlay == null:
		var font := button.get_theme_font("font")
		overlay = create_label(button.get_theme_font_size("font_size"), button.get_theme_color("font_color"), font)
		overlay.name = "PromptGlyphs"
		overlay.fit_content = false
		overlay.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		overlay.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		overlay.offset_left = 8
		overlay.offset_right = -8
		button.add_child(overlay)
	# With its text cleared, a button inside a container would shrink to nothing. Keep at least the
	# width the plain text needed, which is wider than the same prompt drawn with images.
	var plain_text := to_plain(text)
	var width := button.get_theme_font("font").get_string_size(plain_text, HORIZONTAL_ALIGNMENT_LEFT, -1, button.get_theme_font_size("font_size")).x + 24.0
	button.custom_minimum_size = Vector2(maxf(button.custom_minimum_size.x, width), button.custom_minimum_size.y)
	button.text = ""
	overlay.visible = true
	set_label(overlay, text)
	button.set_meta(PLAIN_META, plain_text)
	button.tooltip_text = plain_text
