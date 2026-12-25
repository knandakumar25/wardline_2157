## Tests for the parts of OAuthSignIn that need no browser or network: PKCE, the sign-in address, reading the
## redirect and reading client ids. Nothing here proves that Google, Amazon or EOS accept a sign-in.
extends GdUnitTestSuite


## The challenge matches the worked example in RFC 7636, appendix B.
func test_challenge_matches_rfc_example() -> void:
	assert_str(OAuthSignIn.challenge_for("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")) \
			.is_equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM")


## The address carries PKCE and the registered return address, and never the verifier.
func test_authorize_url() -> void:
	var url := OAuthSignIn.authorize_url("google", "my id", "the-state", "the-verifier")
	assert_str(url).contains("client_id=my%20id")
	assert_str(url).contains("code_challenge_method=S256")
	assert_str(url).contains("redirect_uri=http%3A%2F%2F127.0.0.1%3A8765%2F")
	assert_str(url).not_contains("the-verifier")


## Only a GET carrying this run's state is an answer.
func test_parse_redirect() -> void:
	assert_dict(OAuthSignIn.parse_redirect("GET /?state=s&code=a%2Fb HTTP/1.1\r\n", "s")).is_equal({"code": "a/b"})
	assert_dict(OAuthSignIn.parse_redirect("GET /?state=s&error=access_denied HTTP/1.1\r\n", "s")) \
			.is_equal({"error": "access_denied"})
	assert_dict(OAuthSignIn.parse_redirect("GET /?state=other&code=x HTTP/1.1\r\n", "s")).is_empty()
	assert_dict(OAuthSignIn.parse_redirect("GET /favicon.ico HTTP/1.1\r\n", "s")).is_empty()
	assert_dict(OAuthSignIn.parse_redirect("POST /?state=s&code=x HTTP/1.1\r\n", "s")).is_empty()


## Google needs an id and a secret; Amazon only an id.
func test_read_client() -> void:
	var path := "user://test_oauth_clients.cfg"
	var file := ConfigFile.new()
	file.set_value("google", "client_id", "g")
	file.set_value("amazon", "client_id", "a")
	file.save(path)
	var paths: Array[String] = [path]
	assert_dict(OAuthSignIn.read_client("google", paths)).is_empty()
	assert_dict(OAuthSignIn.read_client("amazon", paths)).is_equal({"client_id": "a", "client_secret": ""})
	assert_dict(OAuthSignIn.read_client("other", paths)).is_empty()
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))


## Email sign-in opens the website's page and swaps the code at our API; both addresses come from the settings.
func test_email_client_and_address() -> void:
	var path := "user://test_oauth_email.cfg"
	var file := ConfigFile.new()
	file.set_value("email", "page", "https://site.example/")
	file.save(path)
	var paths: Array[String] = [path]
	assert_dict(OAuthSignIn.read_client("email", paths)).is_empty()
	file.set_value("email", "api", "http://api.example")
	file.save(path)
	assert_dict(OAuthSignIn.read_client("email", paths)).is_empty()
	file.set_value("email", "api", "https://api.example/")
	file.save(path)
	var client := OAuthSignIn.read_client("email", paths)
	assert_dict(client).is_equal({"client_id": "", "client_secret": "",
			"page": "https://site.example", "api": "https://api.example"})
	var url := OAuthSignIn.authorize_url("email", "", "the-state", "the-verifier", client["page"])
	assert_str(url).starts_with("https://site.example/?game=1&")
	assert_str(url).contains("state=the-state")
	assert_str(url).contains("code_challenge=" + OAuthSignIn.challenge_for("the-verifier"))
	assert_str(url).ends_with("#account")
	assert_str(url).not_contains("the-verifier")
	assert_str(OAuthSignIn.token_address("email", client)).is_equal("https://api.example/auth/game")
	assert_str(OAuthSignIn.token_address("amazon", {})).is_equal("https://api.amazon.com/auth/o2/token")
	DirAccess.remove_absolute(ProjectSettings.globalize_path(path))


## The details page gets the ticket and this run's state, on our own website.
func test_details_url() -> void:
	var url := OAuthSignIn.details_url("https://site.test", "the-state", "the-verifier", "a b")
	assert_str(url).starts_with("https://site.test/?game=1&state=the-state&code_challenge=")
	assert_str(url).ends_with("&details=a%20b#account")
	assert_str(url).not_contains("the-verifier")


## With no API configured there is nothing to report to, and sign-in carries on.
func test_report_is_skipped_for_email() -> void:
	var host: Node = auto_free(Node.new())
	add_child(host)
	assert_bool(await OAuthSignIn.new().report_async("email", "t", host)).is_true()


## An email account asks on the website, so nothing is sent for it from the game.
func test_no_deletion_request_for_email() -> void:
	var host: Node = auto_free(Node.new())
	assert_bool(await OAuthSignIn.new().ask_deletion_async("email", "token", "player", host)).is_false()
