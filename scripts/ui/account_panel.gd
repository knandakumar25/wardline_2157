class_name AccountPanel
extends ColorRect
## The account window over the settings popup: who is signed in, Google, Amazon and email sign-in, sign-out.
## Signing in is optional. It also shows the state of cloud saves and asks which to keep when the cloud and
## this computer differ. It also asks for the account to be deleted and links the privacy policy. Built in code; it frees itself on Close and emits [signal closed].

## The window is closing.
signal closed

const NAMES := {"google": "Google", "amazon": "Amazon", "email": "Email"}
const PRIVACY_URL := "https://wardline-2157-web.vercel.app/privacy"
## Where an email account asks to be deleted, and where any request is cancelled.
const ACCOUNT_URL := "https://wardline-2157-web.vercel.app/account"

var _status: Label
var _buttons := {}
var _sign_out: Button
var _keep_local: Button
var _keep_cloud: Button
var _close: Button
var _delete: Button
var _send: Button
var _cancel_delete: Button
var _privacy: Button
## True while the panel asks to confirm a deletion request.
var _confirming := false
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
	_delete = _button(column, tr("Delete account"), _show_confirmation)
	_send = _button(column, tr("Send deletion request"), _request_deletion)
	_cancel_delete = _button(column, tr("Cancel"), _leave_confirmation)
	_privacy = _button(column, tr("Privacy policy"), OS.shell_open.bind(PRIVACY_URL))
	for button: Button in [_delete, _send, _cancel_delete]:
		button.visible = false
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
	_delete.visible = not linked.is_empty()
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


## Asks before sending a request. Only Cancel has the focus, so one press cannot delete.
func _show_confirmation() -> void:
	_confirming = true
	for button: Button in _buttons.values() + [_sign_out, _delete, _keep_local, _keep_cloud, _privacy, _close]:
		button.visible = false
	for button: Button in [_send, _cancel_delete]:
		button.visible = true
	_status.text = tr("Ask for your account to be deleted? Nothing is deleted now. We delete your account and game data within 30 days, and you can cancel until then on the website.")
	_cancel_delete.grab_focus()


## Back to the account view. [param message] replaces the status line.
func _leave_confirmation(message: String = "") -> void:
	_confirming = false
	for button: Button in [_send, _cancel_delete]:
		button.visible = false
	_privacy.visible = true
	_close.visible = true
	_close.grab_focus()
	_refresh(message)


## Has each Google or Amazon account sign in again and sends its request. Every sign-in comes first, so that
## cancelling one sends nothing. Email accounts are left to the website. False when a request was not sent.
func _ask_deletion_async(linked: Array[String], player: String) -> bool:
	var tokens := {}
	for provider in linked:
		if provider == "email":
			continue
		_status.text = tr("Sign in to %s again, with the account you use here, so that we know it is you.") % NAMES[provider]
		var token: String = await _oauth.request_token_async(provider, self)
		if token.is_empty() or not is_inside_tree():
			return false
		tokens[provider] = token
	for provider: String in tokens:
		if not await _oauth.ask_deletion_async(provider, tokens[provider], player, self) or not is_inside_tree():
			return false
	return true


## Sends the deletion request. Nothing is deleted and the player stays signed in.
func _request_deletion() -> void:
	_set_busy(true)
	# While the browser is waited for, Close is the way to cancel.
	for button: Button in [_send, _cancel_delete]:
		button.visible = false
	_close.visible = true
	_close.grab_focus()
	var linked: Array[String] = await GameAchievements.linked_providers_async()
	var sent := is_inside_tree() and await _ask_deletion_async(linked, GameAchievements.player_id())
	if not is_inside_tree():
		return
	_set_busy(false)
	if not sent:
		_leave_confirmation(tr("The request was not sent. Try again."))
		return
	var message := ""
	if linked.any(func(provider: String) -> bool: return provider != "email"):
		message = tr("Your deletion request is sent. We will delete your account within 30 days. To cancel it, sign in on the website's Account page.")
	if linked.has("email"):
		message += ("\n\n" if not message.is_empty() else "") + tr("To finish, sign in on the Account page that opens and use \"Delete account\".")
		OS.shell_open(ACCOUNT_URL)
	_leave_confirmation(message)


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
	for button: Button in [_delete, _send, _cancel_delete]:
		button.disabled = busy


## Browser sign-in, then EOS.
func _sign_in(provider: String) -> void:
	_set_busy(true)
	_status.text = tr("Finish signing in in your browser.")
	_close.grab_focus()
	var token: String = await _oauth.request_token_async(provider, self)
	var message := tr("Sign-in did not finish. Try again.")
	if not token.is_empty() and await _oauth.report_async(provider, token, self):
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
	if _confirming:
		_leave_confirmation()
		return
	closed.emit()
	queue_free()
