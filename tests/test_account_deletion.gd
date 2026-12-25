## Tests for the account panel's deletion request, with sign-in and the API faked. Nothing is sent or deleted.
extends GdUnitTestSuite


## Sign-in and the API, in memory.
class FakeSignIn:
	extends OAuthSignIn
	## Providers whose browser sign-in does not finish.
	var cancelled: Array[String] = []
	var asked: Array[String] = []
	var sent: Array[Array] = []

	## A token, unless this provider is cancelled.
	func request_token_async(provider: String, _host: Node) -> String:
		asked.append(provider)
		return "" if cancelled.has(provider) else "token-" + provider

	## Records the request.
	func ask_deletion_async(provider: String, token: String, player: String, _host: Node) -> bool:
		sent.append([provider, token, player])
		return true


## A panel in the tree that signs in through [param oauth].
func _panel(oauth: FakeSignIn) -> AccountPanel:
	var panel: AccountPanel = auto_free(AccountPanel.new())
	panel._oauth = oauth
	add_child(panel)
	return panel


## Each Google or Amazon account signs in again and its request carries the player; email is left to the website.
func test_requests_are_sent_after_signing_in_again() -> void:
	var oauth := FakeSignIn.new()
	var linked: Array[String] = ["google", "amazon", "email"]
	assert_bool(await _panel(oauth)._ask_deletion_async(linked, "player-1")).is_true()
	assert_array(oauth.asked).is_equal(["google", "amazon"])
	assert_array(oauth.sent).is_equal([["google", "token-google", "player-1"], ["amazon", "token-amazon", "player-1"]])


## Cancelling any sign-in sends nothing at all.
func test_cancelled_sign_in_sends_nothing() -> void:
	var oauth := FakeSignIn.new()
	oauth.cancelled = ["amazon"]
	var linked: Array[String] = ["google", "amazon"]
	assert_bool(await _panel(oauth)._ask_deletion_async(linked, "player-1")).is_false()
	assert_array(oauth.sent).is_empty()
