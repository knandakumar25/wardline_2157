extends RefCounted
## Google and Amazon accounts on EOS Connect. Kept apart from [EosBackend], which loads this script only when
## the EOSG plugin is present, because it names the plugin's classes (and so has no class_name).
##
## The game always starts with the silent device login. Signing in ties an account to that player:
## [br]- an account EOS has never seen is linked to the current player, so their achievements stay with it;
## [br]- an account that already has its own player takes over this device (the guest's EOS player is given up;
## the local achievement file still holds what they earned and is sent again);
## [br]- an account belonging to someone else is refused while another account is signed in here.
## [br]Because the device id then points at the account, later starts are signed in with no browser.

## What [method sign_in_async] returns. Keep in step with [constant EosBackend.SignIn].
enum Outcome { LINKED, SWITCHED, OTHER_PLAYER, FAILED }

const DISPLAY_NAME := "Player"


## The names ("google", "amazon") linked to the logged-in EOS player.
func linked_providers_async() -> Array[String]:
	var names: Array[String] = []
	if not HAuth.is_logged_in():
		return names
	# Device logins skip this lookup, and the list is empty without it.
	await HAuth.get_product_user_info_async()
	for account in await HAuth.get_external_accounts_async():
		if account.account_id_type == EOS.ExternalAccountType.Google:
			names.append("google")
		elif account.account_id_type == EOS.ExternalAccountType.Amazon:
			names.append("amazon")
	return names


## Offers [param token] from [param provider] to EOS for the current player.
func sign_in_async(provider: String, token: String) -> Outcome:
	if not HAuth.is_logged_in():
		return Outcome.FAILED
	# Read before the login below: the plugin's product_user_id follows direct SDK logins.
	var current: String = HAuth.product_user_id
	var linked := await linked_providers_async()
	var options := EOS.Connect.LoginOptions.new()
	options.credentials = EOS.Connect.Credentials.new()
	options.credentials.type = EOS.ExternalCredentialType.GoogleIdToken if provider == "google" \
			else EOS.ExternalCredentialType.AmazonAccessToken
	options.credentials.token = token
	options.user_login_info = EOS.Connect.UserLoginInfo.new()
	options.user_login_info.display_name = DISPLAY_NAME
	# Called directly: HAuth's login would create a new EOS player for a new account.
	var result: Dictionary = await EOS.Connect.ConnectInterface.login(options).completed
	if result.result_code == EOS.Result.InvalidUser and result.continuance_token:
		var link := EOS.Connect.LinkAccountOptions.new()
		link.local_user_id = current
		link.continuance_token = result.continuance_token
		var link_result: Dictionary = await EOS.Connect.ConnectInterface.link_account(link).completed
		if EOS.is_success(link_result):
			return Outcome.LINKED
		push_warning("EOS: linking the account failed (%s)." % EOS.result_str(link_result))
		return Outcome.FAILED
	if not EOS.is_success(result):
		push_warning("EOS: sign-in failed (%s)." % EOS.result_str(result))
		return Outcome.FAILED
	if result.local_user_id == current:
		return Outcome.LINKED
	if not linked.is_empty():
		# Giving up this player would orphan the account already linked to it.
		var logout := EOS.Connect.LogoutOptions.new()
		logout.local_user_id = result.local_user_id
		await EOS.Connect.ConnectInterface.logout(logout).completed
		return Outcome.OTHER_PLAYER
	var transfer := EOS.Connect.TransferDeviceIdAccountOptions.new()
	transfer.primary_local_user_id = result.local_user_id
	transfer.local_device_user_id = current
	transfer.product_user_id_to_preserve = result.local_user_id
	var moved: Dictionary = await EOS.Connect.ConnectInterface.transfer_device_id_account(transfer).completed
	if not EOS.is_success(moved):
		push_warning("EOS: moving this device to the account failed (%s)." % EOS.result_str(moved))
	# Log in afresh by device id so the plugin and the SDK agree on who is playing.
	await HAuth.logout_async()
	if not await HAuth.login_anonymous_async(DISPLAY_NAME) or not EOS.is_success(moved):
		return Outcome.FAILED
	return Outcome.SWITCHED


## Removes this device from the signed-in player and starts a new guest. The account keeps its player.
func sign_out_async() -> bool:
	if not await HAuth.delete_device_id_async():
		return false
	await HAuth.logout_async()
	return await HAuth.login_anonymous_async(DISPLAY_NAME)
