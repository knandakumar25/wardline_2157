class_name AccountPanel
extends ColorRect
## The account window over the settings popup: who is signed in, Google and Amazon sign-in, sign-out.
## Signing in is optional. Built in code; it frees itself on Close and emits [signal closed].

## The window is closing.
signal closed

const NAMES := {"google": "Google", "amazon": "Amazon"}

var _status: Label
var _buttons := {}
var _sign_out: Button
var _close: Button
var _oauth := OAuthSignIn.new()
## True while a sign-in or sign-out runs; Close then cancels the browser wait instead of closing.
var _busy := false


## Builds the window and reads the current account.
func _ready() -> void:
	color = Color(0, 0, 0, 0.75)
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	z_index = 102
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(center)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", MenuSettingsManager._panel_style())
	panel.custom_minimum_size = Vector2(620, 0)
	center.add_child(panel)
	var column := VBoxContainer.new()
	column.add_theme_constant_override("separation", 16)
	panel.add_child(column)
	_status = Label.new()
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_status.custom_minimum_size = Vector2(560, 90)
	_status.add_theme_font_size_override("font_size", 22)
	column.add_child(_status)
	for provider: String in NAMES:
		_buttons[provider] = _button(column, tr("Sign in with %s" % NAMES[provider]), _sign_in.bind(provider))
	_sign_out = _button(column, tr("Sign out"), _on_sign_out)
	_close = _button(column, tr("Close"), _on_close)
	_close.grab_focus()
	_refresh()


## Escape or the controller's cancel closes the window and goes no further.
func _input(event: InputEvent) -> void:
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		_on_close()


## One styled button.
func _button(parent: Node, text: String, pressed: Callable) -> Button:
	var button := Button.new()
	button.text = text
	button.custom_minimum_size = Vector2(0, 56)
	var style := MenuSettingsManager.new()
	style.style_cyber_button(button, load(MenuSettingsManager.ORBITRON) as Font, MenuSettingsManager.CYAN)
	style.free()
	button.pressed.connect(pressed)
	parent.add_child(button)
	return button


## Shows the signed-in accounts and which actions apply. [param message] replaces the status line.
func _refresh(message: String = "") -> void:
	var online: bool = GameAchievements.online()
	var linked: Array[String] = await GameAchievements.linked_providers_async()
	if not is_inside_tree():
		return
	for provider: String in _buttons:
		var button: Button = _buttons[provider]
		button.visible = not linked.has(provider)
		button.disabled = not online or OAuthSignIn.read_client(provider).is_empty()
	_sign_out.visible = not linked.is_empty()
	if not message.is_empty():
		_status.text = message
	elif not online:
		_status.text = tr("Online services are not available.")
	elif linked.is_empty():
		_status.text = tr("Playing as a guest.")
	else:
		var names := linked.map(func(provider: String) -> String: return NAMES[provider])
		_status.text = tr("Signed in with: %s") % ", ".join(names)


## Locks or unlocks the actions while one is running.
func _set_busy(busy: bool) -> void:
	_busy = busy
	for button: Button in _buttons.values():
		button.disabled = busy
	_sign_out.disabled = busy


## Browser sign-in, then EOS.
func _sign_in(provider: String) -> void:
	_set_busy(true)
	_status.text = tr("Finish signing in in your browser.")
	_close.grab_focus()
	var token: String = await _oauth.request_token_async(provider, self)
	var message := tr("Sign-in did not finish. Try again.")
	if not token.is_empty():
		var outcome: int = await GameAchievements.sign_in_async(provider, token)
		if outcome == EosBackend.SignIn.OTHER_PLAYER:
			message = tr("That account belongs to another player. Sign out first.")
		elif outcome != EosBackend.SignIn.FAILED:
			message = ""
	if is_inside_tree():
		_set_busy(false)
		_refresh(message)


## Signs out to a new guest.
func _on_sign_out() -> void:
	_set_busy(true)
	_close.grab_focus()
	var worked: bool = await GameAchievements.sign_out_async()
	if is_inside_tree():
		_set_busy(false)
		_refresh("" if worked else tr("Online services are not available."))


## Cancels a browser wait, or closes the window when nothing is running.
func _on_close() -> void:
	if _busy:
		_oauth.cancel()
		return
	closed.emit()
	queue_free()
