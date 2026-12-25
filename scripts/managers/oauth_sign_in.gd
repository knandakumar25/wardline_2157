class_name OAuthSignIn
extends RefCounted
## Signs a player in to Google, Amazon or the game's own email accounts in their own browser (authorization code with PKCE) and returns the
## token EOS Connect wants. The browser comes back to a one-off listener on this computer. Nothing is stored
## and nothing is logged: the code and tokens stay in memory.
##
## Client ids come from the [code][google][/code] and [code][amazon][/code] sections of eos_config.cfg. Google
## desktop clients also need their secret, which therefore ships with the game; Google treats desktop apps as
## unable to keep one, and PKCE is what protects the sign-in. Amazon needs none. Email accounts are our own: the
## player signs in on the website, which sends the browser back here with a one-time code, and our AWS API
## swaps it for the token. The [code][email][/code] section names the website ([code]page[/code]) and the API
## ([code]api[/code]), both https.

## The port is part of the return address registered with Amazon, so it cannot be picked freely.
const PORT := 8765
const TIMEOUT_SECONDS := 300.0
## A redirect request larger than this is not one of ours.
const MAX_REQUEST_BYTES := 8192
const PROVIDERS := {
	"google": {
		"authorize": "https://accounts.google.com/o/oauth2/v2/auth",
		"token": "https://oauth2.googleapis.com/token",
		"scope": "openid email",
		"redirect": "http://127.0.0.1:8765/",
		"wanted": "id_token",
		"needs_secret": true,
	},
	"amazon": {
		"authorize": "https://www.amazon.com/ap/oa",
		"token": "https://api.amazon.com/auth/o2/token",
		"scope": "profile",
		"redirect": "http://localhost:8765/",
		"wanted": "access_token",
		"needs_secret": false,
	},
	# The token address is a path on the API the settings name. Signing up takes an emailed code, so wait longer.
	"email": {
		"token": "/auth/game",
		"redirect": "http://localhost:8765/",
		"wanted": "id_token",
		"needs_secret": false,
		"timeout": 900.0,
	},
}

## Set by [method cancel]; the wait for the browser stops at the next frame.
var _cancelled := false


## Returns [code]{client_id, client_secret}[/code] (email adds [code]page[/code] and [code]api[/code], with an empty id)
## for [param provider] from the first of [param paths] that has what it needs, or an empty dictionary.
static func read_client(provider: String, paths: Array[String] = EosBackend.CONFIG_PATHS) -> Dictionary:
	if not PROVIDERS.has(provider):
		return {}
	for path in paths:
		var file := ConfigFile.new()
		if file.load(path) != OK:
			continue
		if provider == "email":
			var page := str(file.get_value(provider, "page", "")).strip_edges().trim_suffix("/")
			var api := str(file.get_value(provider, "api", "")).strip_edges().trim_suffix("/")
			if page.begins_with("https://") and api.begins_with("https://"):
				return {"client_id": "", "client_secret": "", "page": page, "api": api}
			continue
		var client_id := str(file.get_value(provider, "client_id", "")).strip_edges()
		var secret := str(file.get_value(provider, "client_secret", "")).strip_edges()
		if not client_id.is_empty() and (not secret.is_empty() or not PROVIDERS[provider]["needs_secret"]):
			return {"client_id": client_id, "client_secret": secret}
	return {}


## Base64 with the URL-safe alphabet and no padding, as PKCE requires.
static func base64_url(bytes: PackedByteArray) -> String:
	return Marshalls.raw_to_base64(bytes).replace("+", "-").replace("/", "_").replace("=", "")


## The S256 code challenge for [param verifier].
static func challenge_for(verifier: String) -> String:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	context.update(verifier.to_utf8_buffer())
	return base64_url(context.finish())


## The sign-in page address for [param provider]; [param page] is our website, used for email only.
static func authorize_url(provider: String, client_id: String, state: String, verifier: String,
		page: String = "") -> String:
	var settings: Dictionary = PROVIDERS[provider]
	# The website always returns to localhost:8765 itself, so no return address is sent to it.
	if provider == "email":
		return "%s/?%s#account" % [page, form_encode({"game": "1", "state": state,
				"code_challenge": challenge_for(verifier)})]
	return "%s?%s" % [settings["authorize"], form_encode({
		"client_id": client_id, "redirect_uri": settings["redirect"], "response_type": "code",
		"scope": settings["scope"], "state": state, "code_challenge": challenge_for(verifier),
		"code_challenge_method": "S256",
	})]


## Where [param provider]'s code is swapped for a token; [param client] supplies the email API.
static func token_address(provider: String, client: Dictionary) -> String:
	return str(client.get("api", "")) + str(PROVIDERS[provider]["token"])


## [param fields] as a form or query string.
static func form_encode(fields: Dictionary) -> String:
	var parts := PackedStringArray()
	for key: String in fields:
		parts.append("%s=%s" % [key.uri_encode(), str(fields[key]).uri_encode()])
	return "&".join(parts)


## Reads the browser's request line. Returns [code]{}[/code] for anything that is not the answer to this run
## (wrong or missing [param state]), else [code]{code}[/code] or [code]{error}[/code].
static func parse_redirect(request: String, state: String) -> Dictionary:
	var words := request.get_slice("\r\n", 0).split(" ")
	if words.size() < 2 or words[0] != "GET" or not words[1].begins_with("/?"):
		return {}
	var query := {}
	for pair in words[1].substr(2).split("&", false):
		query[pair.get_slice("=", 0).uri_decode()] = pair.substr(pair.find("=") + 1).uri_decode()
	if query.get("state") != state:
		return {}
	if query.has("code"):
		return {"code": query["code"]}
	return {"error": str(query.get("error", "no code"))}


## Stops a sign-in that is waiting for the browser.
func cancel() -> void:
	_cancelled = true


## Opens the browser, waits for the player and returns the provider's token, or "" when it did not finish
## (cancelled, refused, timed out, port in use or no client configured). [param host] is a node in the tree
## that can carry the HTTP request.
func request_token_async(provider: String, host: Node) -> String:
	_cancelled = false
	var client := read_client(provider)
	if client.is_empty():
		return ""
	var server := TCPServer.new()
	if server.listen(PORT, "127.0.0.1") != OK:
		push_warning("Sign-in: port %d is in use." % PORT)
		return ""
	var crypto := Crypto.new()
	var verifier := base64_url(crypto.generate_random_bytes(48))
	var state := base64_url(crypto.generate_random_bytes(16))
	OS.shell_open(authorize_url(provider, client["client_id"], state, verifier, client.get("page", "")))
	var seconds: float = PROVIDERS[provider].get("timeout", TIMEOUT_SECONDS)
	var answer: Dictionary = await _wait_for_redirect(server, state, host.get_tree(), seconds)
	server.stop()
	if not answer.has("code") or not is_instance_valid(host):
		return ""
	var fields := {
		"grant_type": "authorization_code", "code": answer["code"], "client_id": client["client_id"],
		"redirect_uri": PROVIDERS[provider]["redirect"], "code_verifier": verifier,
	}
	if not str(client["client_secret"]).is_empty():
		fields["client_secret"] = client["client_secret"]
	return await _exchange(PROVIDERS[provider], token_address(provider, client), fields, host)


## Tells our API about a Google or Amazon sign-in, so the player is listed for the site's owner. A player who
## has not yet given a username, phone number and country is sent to the website to do so. Returns false only
## when they did not finish that; with no API configured or reachable it returns true and they are asked next time.
func report_async(provider: String, token: String, host: Node) -> bool:
	var client := read_client("email")
	if client.is_empty() or provider == "email":
		return true
	var reply := await _post_async(str(client["api"]) + "/auth/social", {"provider": provider, "token": token}, host)
	var ticket := str(reply.get("ticket", ""))
	if ticket.is_empty() or not is_instance_valid(host):
		return true
	_cancelled = false
	var server := TCPServer.new()
	if server.listen(PORT, "127.0.0.1") != OK:
		push_warning("Sign-in: port %d is in use." % PORT)
		return false
	var crypto := Crypto.new()
	var state := base64_url(crypto.generate_random_bytes(16))
	var challenge := base64_url(crypto.generate_random_bytes(48))
	OS.shell_open(details_url(client["page"], state, challenge, ticket))
	var answer: Dictionary = await _wait_for_redirect(server, state, host.get_tree(), PROVIDERS["email"]["timeout"])
	server.stop()
	return answer.has("code")


## Asks for a Google or Amazon player's account to be deleted, proving who they are with [param token] from a
## fresh sign-in. The owner deletes it later. True once our API has the request. Email accounts ask on the website.
func ask_deletion_async(provider: String, token: String, player: String, host: Node) -> bool:
	var client := read_client("email")
	if client.is_empty() or provider == "email":
		return false
	var reply := await _post_async(str(client["api"]) + "/auth/social_deletion",
			{"provider": provider, "token": token, "playerId": player}, host)
	return reply.get("requested", false) == true


## The website page that asks for the details behind [param ticket] and then returns to this computer.
static func details_url(page: String, state: String, verifier: String, ticket: String) -> String:
	return "%s/?%s#account" % [page, form_encode({"game": "1", "state": state,
			"code_challenge": challenge_for(verifier), "details": ticket})]


## Serves connections until one answers this run, or the time runs out or [method cancel] is called.
func _wait_for_redirect(server: TCPServer, state: String, tree: SceneTree, seconds: float) -> Dictionary:
	var deadline := Time.get_ticks_msec() + int(seconds * 1000)
	var peers: Array[StreamPeerTCP] = []
	var received: Array[String] = []
	while not _cancelled and Time.get_ticks_msec() < deadline:
		if server.is_connection_available():
			peers.append(server.take_connection())
			received.append("")
		for i in peers.size():
			var peer := peers[i]
			peer.poll()
			if peer.get_status() != StreamPeerTCP.STATUS_CONNECTED or peer.get_available_bytes() <= 0:
				continue
			if received[i].length() > MAX_REQUEST_BYTES:
				continue
			received[i] += peer.get_utf8_string(peer.get_available_bytes())
			if not received[i].contains("\r\n"):
				continue
			var answer := parse_redirect(received[i], state)
			if answer.is_empty():
				continue
			var body := "You can close this tab and return to the game."
			peer.put_data(("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: %d\r\nConnection: close\r\n\r\n%s"
					% [body.length(), body]).to_utf8_buffer())
			peer.disconnect_from_host()
			return answer
		await tree.process_frame
	return {}


## Swaps the code for tokens and returns the one EOS wants, or "".
func _exchange(settings: Dictionary, address: String, fields: Dictionary, host: Node) -> String:
	var data := await _post_async(address, fields, host)
	return str(data.get(settings["wanted"], ""))


## Posts a form and returns the JSON reply, or an empty dictionary when the request failed.
func _post_async(address: String, fields: Dictionary, host: Node) -> Dictionary:
	var http := HTTPRequest.new()
	http.timeout = 30.0
	host.add_child(http)
	var found := {}
	if http.request(address, ["Content-Type: application/x-www-form-urlencoded"], HTTPClient.METHOD_POST,
			form_encode(fields)) == OK:
		var reply: Array = await http.request_completed
		if reply[0] == HTTPRequest.RESULT_SUCCESS and reply[1] == 200:
			var data: Variant = JSON.parse_string((reply[3] as PackedByteArray).get_string_from_utf8())
			if data is Dictionary:
				found = data
		else:
			# The body can name the client; the status is enough to find the cause.
			push_warning("Sign-in: a request failed (result %d, status %d)." % [reply[0], reply[1]])
	http.queue_free()
	return found
