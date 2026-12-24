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
