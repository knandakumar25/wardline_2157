class_name AccountPanel
extends ColorRect
## The account window over the settings popup: who is signed in, Google and Amazon sign-in, sign-out.
## Signing in is optional. It also shows the state of cloud saves and asks which to keep when the cloud and
## this computer differ. Built in code; it frees itself on Close and emits [signal closed].

## The window is closing.
signal closed

const NAMES := {"google": "Google", "amazon": "Amazon"}

var _status: Label
var _buttons := {}
var _sign_out: Button
var _keep_local: Button
var _keep_cloud: Button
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
	_keep_local = _button(column, tr("Keep this computer's saves"), _choose.bind(false))
	_keep_cloud = _button(column, tr("Use the cloud saves"), _choose.bind(true))
	_keep_local.visible = false
	_keep_cloud.visible = false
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
	if message.is_empty() and not linked.is_empty():
		await _show_cloud()
	else:
		_keep_local.visible = false
		_keep_cloud.visible = false


## Syncs, then adds the cloud line under the account line, with the choice when there is one to make.
func _show_cloud() -> void:
	var result: int = await GameAchievements.sync_cloud_async()
	if not is_inside_tree():
		return
	var asked: Dictionary = GameAchievements.conflict()
	_keep_local.visible = not asked.is_empty()
	_keep_cloud.visible = not asked.is_empty()
	if not asked.is_empty():
		_status.text += "\n\n%s\n%s\n%s" % [
			tr("The cloud and this computer have different saves. Which do you want to keep?"),
			_describe(tr("This computer: %d campaigns, last played %s"), asked["local"]),
			_describe(tr("Cloud: %d campaigns, last played %s"), asked["cloud"])]
	elif result == CloudSync.Result.FAILED:
		_status.text += "\n" + tr("Cloud saves could not be reached.")
	elif result != -1 and result != CloudSync.Result.WAITING:
		_status.text += "\n" + tr("Cloud saves are up to date.")


## One side of the choice, with the time to the minute.
func _describe(template: String, side: Dictionary) -> String:
	var played := str(side["last_played"]).left(16).replace("T", " ")
	return template % [side["campaigns"], played if not played.is_empty() else "-"]


## Applies the player's choice.
func _choose(keep_cloud: bool) -> void:
	_set_busy(true)
	_close.grab_focus()
	var result: int = await GameAchievements.resolve_conflict_async(keep_cloud)
	if is_inside_tree():
		_set_busy(false)
		_refresh(tr("Cloud saves could not be reached.") if result == CloudSync.Result.FAILED else "")


## Locks or unlocks the actions while one is running.
func _set_busy(busy: bool) -> void:
	_busy = busy
	for button: Button in _buttons.values():
		button.disabled = busy
	_sign_out.disabled = busy
	_keep_local.disabled = busy
	_keep_cloud.disabled = busy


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
