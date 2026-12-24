extends Node
## Step 1 proof for Google and Amazon sign-in with cloud saves. Temporary: delete once the real code exists.
##
## Run through tools/eos_proof/prove.py, always headless (so GameAchievements does not start EOS as well).
## The mode is the environment variable EOS_PROOF_MODE:
## "storage" logs in with the device id, writes, reads back and deletes one cloud file;
## "google" or "amazon" offers EOS_PROOF_TOKEN to EOS Connect. It never creates an EOS user, because a
## Google or Amazon account that already has its own user can no longer be linked to the guest's.

const FILE_NAME := "eos_proof.txt"
const CONFIG_KEYS: Array[String] = ["product_id", "sandbox_id", "deployment_id", "client_id",
		"client_secret", "encryption_key"]


## Runs the chosen check and quits with 0 on success, 1 on failure.
func _ready() -> void:
	var passed: bool = await _run(OS.get_environment("EOS_PROOF_MODE"))
	print("PROOF RESULT: %s" % ("PASS" if passed else "FAIL"))
	get_tree().quit(0 if passed else 1)


## Sets up the EOS platform from eos_config.cfg, then runs [param mode].
func _run(mode: String) -> bool:
	var file := ConfigFile.new()
	if file.load("res://eos_config.cfg") != OK:
		print("PROOF: eos_config.cfg is missing.")
		return false
	var credentials := HCredentials.new()
	credentials.product_name = "Wardline 2157"
	credentials.product_version = "1.0"
	for key in CONFIG_KEYS:
		var value := str(file.get_value("eos", key, ""))
		if value.is_empty():
			print("PROOF: eos_config.cfg has no %s." % key)
			return false
		credentials.set(key, value)
	if not await HPlatform.setup_eos_async(credentials):
		print("PROOF: the EOS platform did not start.")
		return false
	match mode:
		"storage":
			return await _storage()
		"google":
			return await _external(EOS.ExternalCredentialType.GoogleIdToken, true)
		"amazon":
			return await _external(EOS.ExternalCredentialType.AmazonAccessToken, true)
	print("PROOF: unknown mode '%s'." % mode)
	return false


## Writes a cloud file, reads it back, compares and deletes it.
func _storage() -> bool:
	if not await HAuth.login_anonymous_async("Player"):
		print("PROOF: device login failed.")
		return false
	var written := {"time": Time.get_unix_time_from_system()}
	if not await HStorage.save_async(FILE_NAME, written):
		print("PROOF: save failed: %s" % EOS.result_str(HStorage.last_result))
		return false
	var read: Variant = await HStorage.load_async(FILE_NAME)
	var same: bool = read == written
	print("PROOF: file saved; read back %s." % ("matches" if same else "DIFFERS"))
	if not await HStorage.delete_async(FILE_NAME):
		print("PROOF: the test file could not be deleted.")
	return same


## Offers the provider token to EOS Connect. Passes when EOS accepts it, whether or not a user exists.
func _external(type: int, needs_name: bool) -> bool:
	var options := EOS.Connect.LoginOptions.new()
	options.credentials = EOS.Connect.Credentials.new()
	options.credentials.type = type
	options.credentials.token = OS.get_environment("EOS_PROOF_TOKEN")
	if needs_name:
		options.user_login_info = EOS.Connect.UserLoginInfo.new()
		options.user_login_info.display_name = "Player"
	var result: Dictionary = await EOS.Connect.ConnectInterface.login(options).completed
	if result.result_code == EOS.Result.InvalidUser and result.continuance_token:
		print("PROOF: EOS accepted the token. No EOS user was created.")
		return true
	print("PROOF: EOS answered %s." % EOS.result_str(result))
	return EOS.is_success(result)
