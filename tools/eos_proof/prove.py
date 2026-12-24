"""Step 1 proof for Google and Amazon sign-in through EOS. Temporary, standard library only.

Usage, from the game root, with the Godot editor closed:

    python tools/eos_proof/prove.py storage
    python tools/eos_proof/prove.py google
    python tools/eos_proof/prove.py amazon

``google`` and ``amazon`` open the browser to sign in, offer the token to EOS from the game
(tools/eos_proof/proof.gd) and, if a website EOS client is typed in, to the EOS Connect Web API too.
Ids and secrets are asked for at the prompt and never written to disk or printed.
Set GODOT to the Godot console executable if it is not found.
"""

import base64
import getpass
import hashlib
import http.server
import json
import os
import pathlib
import secrets
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
import webbrowser

ROOT = pathlib.Path(__file__).resolve().parents[2]
PORT = 8765
EOS_TOKEN_URL = "https://api.epicgames.dev/auth/v1/oauth/token"

# Per provider: sign-in page, token endpoint, scope, return address, which token EOS wants and its web name.
PROVIDERS = {
    "google": {
        "authorize": "https://accounts.google.com/o/oauth2/v2/auth",
        "token": "https://oauth2.googleapis.com/token",
        "scope": "openid",
        "redirect": f"http://127.0.0.1:{PORT}/",
        "wanted": "id_token",
        "eos_type": "google_id_token",
    },
    "amazon": {
        "authorize": "https://www.amazon.com/ap/oa",
        "token": "https://api.amazon.com/auth/o2/token",
        "scope": "profile:user_id",
        # Amazon documents HTTPS return addresses only; this run shows whether localhost is accepted.
        "redirect": f"http://localhost:{PORT}/",
        "wanted": "access_token",
        "eos_type": "amazon_access_token",
    },
}


def post_form(url, fields, headers=None):
    """POSTs a form and returns the parsed JSON; on an HTTP error, exits showing the server's reason."""
    request = urllib.request.Request(url, urllib.parse.urlencode(fields).encode(), headers or {})
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            return json.load(response)
    except urllib.error.HTTPError as error:
        sys.exit(f"{url} answered {error.code}: {error.read().decode(errors='replace')[:500]}")


def wait_for_code(state):
    """Serves one-off requests on the loopback port until the provider returns; gives the code."""
    answer = {}

    class Handler(http.server.BaseHTTPRequestHandler):
        """Reads the provider's redirect."""

        def do_GET(self):
            """Keeps the query only when its state matches this run."""
            query = dict(urllib.parse.parse_qsl(urllib.parse.urlparse(self.path).query))
            if query.get("state") == state:
                answer.update(query)
            self.send_response(200)
            self.end_headers()
            self.wfile.write(b"You can close this tab.")

        def log_message(self, *args):
            """Silences request logging, which would print the code."""

    with http.server.HTTPServer(("127.0.0.1", PORT), Handler) as server:
        server.timeout = 300
        while not answer:
            server.handle_request()
            if not answer:
                print("Still waiting for the sign-in (Ctrl+C to stop).")
    if "code" not in answer:
        sys.exit(f"Sign-in failed: {answer.get('error', 'no code returned')}")
    return answer["code"]


def downloaded_google_client():
    """Returns (id, secret) from the newest Desktop client file in Downloads, or two empty strings.

    Google names the download client_secret_*.json and puts a Desktop client under "installed";
    a Web client's file has no such key and is passed over.
    """
    files = (pathlib.Path.home() / "Downloads").glob("client_secret*.json")
    for file in sorted(files, key=lambda path: path.stat().st_mtime, reverse=True):
        client = json.loads(file.read_text(encoding="utf-8")).get("installed")
        if client:
            print("Using the Desktop client file in Downloads.")
            return client["client_id"], client["client_secret"]
    return "", ""


def sign_in(name):
    """Runs the authorization-code flow with PKCE and returns the token EOS should be given."""
    provider = PROVIDERS[name]
    client_id, secret = downloaded_google_client() if name == "google" else ("", "")
    if not client_id:
        client_id = input(f"{name} client ID: ").strip()
        # Google's desktop clients need their secret at the token endpoint; Amazon PKCE does not.
        secret = getpass.getpass("google client secret (hidden): ").strip() if name == "google" else ""
    verifier = secrets.token_urlsafe(48)
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).rstrip(b"=").decode()
    state = secrets.token_urlsafe(16)
    query = urllib.parse.urlencode({
        "client_id": client_id, "redirect_uri": provider["redirect"], "response_type": "code",
        "scope": provider["scope"], "state": state, "code_challenge": challenge,
        "code_challenge_method": "S256",
    })
    webbrowser.open(f"{provider['authorize']}?{query}")
    fields = {
        "grant_type": "authorization_code", "code": wait_for_code(state), "client_id": client_id,
        "redirect_uri": provider["redirect"], "code_verifier": verifier,
    }
    if secret:
        fields["client_secret"] = secret
    return post_form(provider["token"], fields)[provider["wanted"]]


def web_check(name, token):
    """Asks the EOS Connect Web API to accept the same token, as the website would."""
    try:
        client_id = input("Website EOS client ID (Enter to skip the website check): ").strip()
    except EOFError:
        # Nothing to type into (run by an agent; Windows reports NUL as a terminal).
        client_id = ""
    if not client_id:
        print("WEBSITE: skipped.")
        return
    secret = getpass.getpass("Website EOS client secret (hidden): ").strip()
    deployment = input("EOS deployment ID: ").strip()
    basic = base64.b64encode(f"{client_id}:{secret}".encode()).decode()
    reply = post_form(EOS_TOKEN_URL, {
        "grant_type": "external_auth", "external_auth_type": PROVIDERS[name]["eos_type"],
        "external_auth_token": token, "deployment_id": deployment, "nonce": secrets.token_urlsafe(16),
    }, {"Authorization": f"Basic {basic}"})
    print(f"WEBSITE: accepted; reply fields: {sorted(reply)}")


def find_godot():
    """Returns the Godot console executable from GODOT or the Epic install folder."""
    if os.environ.get("GODOT"):
        return os.environ["GODOT"]
    folder = pathlib.Path.home() / "Epic Games" / "GodotEngine"
    found = sorted(folder.rglob("*console*.exe"))
    if not found:
        sys.exit("Godot console executable not found; set the GODOT environment variable.")
    return str(found[-1])


def main():
    """Signs in if the mode needs it, then runs the game-side proof headless."""
    mode = sys.argv[1] if len(sys.argv) == 2 else ""
    if mode not in ("storage", *PROVIDERS):
        sys.exit("Usage: prove.py storage|google|amazon")
    env = dict(os.environ, EOS_PROOF_MODE=mode)
    if mode in PROVIDERS:
        env["EOS_PROOF_TOKEN"] = sign_in(mode)
    run = subprocess.run(
        [find_godot(), "--headless", "--path", str(ROOT), "res://tools/eos_proof/proof.tscn", "--quit-after", "3600"],
        env=env, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=180,
    )
    output = run.stdout + run.stderr
    if env.get("EOS_PROOF_TOKEN"):
        output = output.replace(env["EOS_PROOF_TOKEN"], "<token>")
    # Only proof lines and problems: the SDK's full log can carry ids.
    for line in output.splitlines():
        if line.startswith("PROOF") or "ERROR" in line or "WARNING" in line:
            print(line)
    if "PROOF RESULT:" not in output:
        print("The proof did not finish (is the Godot editor open?).")
    if mode in PROVIDERS:
        web_check(mode, env["EOS_PROOF_TOKEN"])


if __name__ == "__main__":
    main()
