using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

namespace Wardline;

/// <summary>
/// Signs a player in to Google, Amazon or the game's own email accounts in their own browser
/// (authorization code with PKCE) and returns the token EOS Connect wants. The browser comes back to a
/// one-off listener on this computer. Nothing is stored or logged: codes and tokens stay in memory.
/// <para>
/// Client ids come from the [google] and [amazon] sections of eos_config.cfg. Google desktop clients
/// also need their secret, which therefore ships with the game; PKCE is what protects the sign-in.
/// Email accounts are our own: the player signs in on the website, which sends the browser back with a
/// one-time code, and our AWS API swaps it for the token. The [email] section names the website (page)
/// and the API (api), both https.
/// </para>
/// </summary>
public class OAuthSignIn
{
    /// <summary>The port is part of the return address registered with Amazon, so it cannot be picked freely.</summary>
    public const int Port = 8765;

    private const double TimeoutSeconds = 300.0;

    /// <summary>A redirect request larger than this is not one of ours.</summary>
    private const int MaxRequestBytes = 8192;

    /// <summary>How one provider signs in.</summary>
    public sealed record Provider(string Authorize, string Token, string Scope, string Redirect, string Wanted,
        bool NeedsSecret, double Timeout = TimeoutSeconds);

    /// <summary>The three providers. The email token address is a path on the configured API.</summary>
    public static readonly IReadOnlyDictionary<string, Provider> Providers = new Dictionary<string, Provider>
    {
        ["google"] = new("https://accounts.google.com/o/oauth2/v2/auth", "https://oauth2.googleapis.com/token",
            "openid email", "http://127.0.0.1:8765/", "id_token", true),
        ["amazon"] = new("https://www.amazon.com/ap/oa", "https://api.amazon.com/auth/o2/token",
            "profile", "http://localhost:8765/", "access_token", false),
        // Signing up takes an emailed code, so wait longer.
        ["email"] = new("", "/auth/game", "", "http://localhost:8765/", "id_token", false, 900.0),
    };

    private bool _cancelled;

    /// <summary>
    /// Whether this system can sign in, and so keep cloud saves: the desktop systems only. The browser answers
    /// a listener on this computer, which Google does not allow for Android or iOS apps.
    /// </summary>
    public static bool Supports(System.Func<string, bool> hasFeature) =>
        hasFeature("windows") || hasFeature("macos") || hasFeature("linux");

    /// <summary><see cref="Supports"/> for the system the game is running on.</summary>
    public static bool Available => Supports(feature => OS.HasFeature(feature));

    /// <summary>
    /// client_id and client_secret (email adds page and api, with an empty id) for the provider from the
    /// first path that has what it needs, or an empty dictionary.
    /// </summary>
    public static Dictionary<string, string> ReadClient(string provider, IEnumerable<string> paths = null)
    {
        var none = new Dictionary<string, string>();
        if (!Providers.TryGetValue(provider, out Provider settings))
            return none;
        foreach (string path in paths ?? EosBackend.ConfigPaths)
        {
            var file = new ConfigFile();
            if (file.Load(path) != Error.Ok)
                continue;
            string Read(string key) => file.GetValue(provider, key, "").AsString().Trim();
            if (provider == "email")
            {
                string page = Read("page").TrimSuffix("/");
                string api = Read("api").TrimSuffix("/");
                if (page.StartsWith("https://") && api.StartsWith("https://"))
                    return new() { ["client_id"] = "", ["client_secret"] = "", ["page"] = page, ["api"] = api };
                continue;
            }
            string id = Read("client_id");
            string secret = Read("client_secret");
            if (id.Length > 0 && (secret.Length > 0 || !settings.NeedsSecret))
                return new() { ["client_id"] = id, ["client_secret"] = secret };
        }
        return none;
    }

    /// <summary>Base64 with the URL-safe alphabet and no padding, as PKCE requires.</summary>
    public static string Base64Url(byte[] bytes) =>
        System.Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').Replace("=", "");

    /// <summary>The S256 code challenge for the verifier.</summary>
    public static string ChallengeFor(string verifier) =>
        Base64Url(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(verifier)));

    /// <summary>Fields as a form or query string.</summary>
    public static string FormEncode(params (string Key, string Value)[] fields) =>
        string.Join("&", fields.Select(f => $"{f.Key.URIEncode()}={f.Value.URIEncode()}"));

    /// <summary>The sign-in page address; <paramref name="page"/> is our website, used for email only.</summary>
    public static string AuthorizeUrl(string provider, string clientId, string state, string verifier, string page = "")
    {
        // The website always returns to localhost:8765 itself, so no return address is sent to it.
        if (provider == "email")
            return $"{page}/?{FormEncode(("game", "1"), ("state", state), ("code_challenge", ChallengeFor(verifier)))}#account";
        Provider settings = Providers[provider];
        return settings.Authorize + "?" + FormEncode(("client_id", clientId), ("redirect_uri", settings.Redirect),
            ("response_type", "code"), ("scope", settings.Scope), ("state", state),
            ("code_challenge", ChallengeFor(verifier)), ("code_challenge_method", "S256"));
    }

    /// <summary>Where the code is swapped for a token; the client supplies the email API.</summary>
    public static string TokenAddress(string provider, IReadOnlyDictionary<string, string> client) =>
        client.GetValueOrDefault("api", "") + Providers[provider].Token;

    /// <summary>
    /// Reads the browser's request line. Returns an empty result for anything that is not the answer to
    /// this run (wrong or missing state), else one "code" or "error" entry.
    /// </summary>
    public static Dictionary<string, string> ParseRedirect(string request, string state)
    {
        var none = new Dictionary<string, string>();
        string[] words = request.Split("\r\n")[0].Split(' ');
        if (words.Length < 2 || words[0] != "GET" || !words[1].StartsWith("/?"))
            return none;
        var query = new Dictionary<string, string>();
        foreach (string pair in words[1][2..].Split('&', System.StringSplitOptions.RemoveEmptyEntries))
            query[pair.Split('=')[0].URIDecode()] = pair[(pair.IndexOf('=') + 1)..].URIDecode();
        if (query.GetValueOrDefault("state") != state)
            return none;
        return query.TryGetValue("code", out string code)
            ? new() { ["code"] = code }
            : new() { ["error"] = query.GetValueOrDefault("error", "no code") };
    }

    /// <summary>The website page that asks for the details behind a ticket, then returns to this computer.</summary>
    public static string DetailsUrl(string page, string state, string verifier, string ticket) =>
        $"{page}/?{FormEncode(("game", "1"), ("state", state), ("code_challenge", ChallengeFor(verifier)), ("details", ticket))}#account";

    /// <summary>Stops a sign-in that is waiting for the browser.</summary>
    public void Cancel() => _cancelled = true;

    /// <summary>A URL-safe random string from the given number of random bytes.</summary>
    private static string Random(int bytes) => Base64Url(System.Security.Cryptography.RandomNumberGenerator.GetBytes(bytes));

    /// <summary>A listener on the redirect port of this computer only, or null when the port is taken.</summary>
    private static TcpServer Listen()
    {
        var server = new TcpServer();
        if (server.Listen(Port, "127.0.0.1") == Error.Ok)
            return server;
        GD.PushWarning($"Sign-in: port {Port} is in use.");
        return null;
    }

    /// <summary>
    /// Opens the browser, waits for the player and returns the provider's token, or "" when it did not
    /// finish (cancelled, refused, timed out, port in use or no client configured).
    /// <paramref name="host"/> is a node in the tree that can carry the HTTP request.
    /// </summary>
    public virtual async Task<string> RequestTokenAsync(string provider, Node host)
    {
        _cancelled = false;
        Dictionary<string, string> client = ReadClient(provider);
        if (client.Count == 0)
            return "";
        TcpServer server = Listen();
        if (server == null)
            return "";
        string verifier = Random(48);
        string state = Random(16);
        OS.ShellOpen(AuthorizeUrl(provider, client["client_id"], state, verifier, client.GetValueOrDefault("page", "")));
        Provider settings = Providers[provider];
        Dictionary<string, string> answer = await WaitForRedirect(server, state, host.GetTree(), settings.Timeout);
        server.Stop();
        if (!answer.TryGetValue("code", out string code) || !GodotObject.IsInstanceValid(host))
            return "";
        var fields = new List<(string, string)>
        {
            ("grant_type", "authorization_code"), ("code", code), ("client_id", client["client_id"]),
            ("redirect_uri", settings.Redirect), ("code_verifier", verifier),
        };
        if (client["client_secret"].Length > 0)
            fields.Add(("client_secret", client["client_secret"]));
        Godot.Collections.Dictionary data = await Post(TokenAddress(provider, client), host, fields.ToArray());
        return data.TryGetValue(settings.Wanted, out Variant token) ? token.AsString() : "";
    }

    /// <summary>
    /// Tells our API about a Google or Amazon sign-in, so the player is listed for the site's owner. A
    /// player without a username, phone number and country is sent to the website to add them. Returns
    /// false only when they did not finish that; with no API configured or reachable it returns true.
    /// </summary>
    public async Task<bool> ReportAsync(string provider, string token, Node host)
    {
        Dictionary<string, string> client = ReadClient("email");
        if (client.Count == 0 || provider == "email")
            return true;
        var reply = await Post(client["api"] + "/auth/social", host, ("provider", provider), ("token", token));
        string ticket = reply.TryGetValue("ticket", out Variant value) ? value.AsString() : "";
        if (ticket.Length == 0 || !GodotObject.IsInstanceValid(host))
            return true;
        _cancelled = false;
        TcpServer server = Listen();
        if (server == null)
            return false;
        string state = Random(16);
        OS.ShellOpen(DetailsUrl(client["page"], state, Random(48), ticket));
        var answer = await WaitForRedirect(server, state, host.GetTree(), Providers["email"].Timeout);
        server.Stop();
        return answer.ContainsKey("code");
    }

    /// <summary>
    /// Asks for a Google or Amazon player's account to be deleted, proving who they are with the token of
    /// a fresh sign-in. True once our API has the request. Email accounts ask on the website.
    /// </summary>
    public virtual async Task<bool> AskDeletionAsync(string provider, string token, string player, Node host)
    {
        Dictionary<string, string> client = ReadClient("email");
        if (client.Count == 0 || provider == "email")
            return false;
        var reply = await Post(client["api"] + "/auth/social_deletion", host,
            ("provider", provider), ("token", token), ("playerId", player));
        return reply.TryGetValue("requested", out Variant requested) && requested.VariantType == Variant.Type.Bool && requested.AsBool();
    }

    /// <summary>Serves connections until one answers this run, the time runs out or <see cref="Cancel"/> is called.</summary>
    private async Task<Dictionary<string, string>> WaitForRedirect(TcpServer server, string state, SceneTree tree, double seconds)
    {
        ulong deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        var peers = new List<(StreamPeerTcp Peer, StringBuilder Received)>();
        while (!_cancelled && Time.GetTicksMsec() < deadline)
        {
            if (server.IsConnectionAvailable())
                peers.Add((server.TakeConnection(), new StringBuilder()));
            foreach (var (peer, received) in peers)
            {
                peer.Poll();
                if (peer.GetStatus() != StreamPeerTcp.Status.Connected || peer.GetAvailableBytes() <= 0
                    || received.Length > MaxRequestBytes)
                    continue;
                received.Append(peer.GetUtf8String(peer.GetAvailableBytes()));
                if (!received.ToString().Contains("\r\n"))
                    continue;
                var answer = ParseRedirect(received.ToString(), state);
                if (answer.Count == 0)
                    continue;
                const string body = "You can close this tab and return to the game.";
                peer.PutData(($"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {body.Length}\r\n"
                    + $"Connection: close\r\n\r\n{body}").ToUtf8Buffer());
                peer.DisconnectFromHost();
                return answer;
            }
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        return new Dictionary<string, string>();
    }

    /// <summary>Posts a form and returns the JSON reply, or an empty dictionary when the request failed.</summary>
    private static async Task<Godot.Collections.Dictionary> Post(string address, Node host, params (string, string)[] fields)
    {
        var http = new HttpRequest { Timeout = 30.0 };
        host.AddChild(http);
        var found = new Godot.Collections.Dictionary();
        if (http.Request(address, new[] { "Content-Type: application/x-www-form-urlencoded" }, HttpClient.Method.Post,
                FormEncode(fields)) == Error.Ok)
        {
            Variant[] reply = await http.ToSignal(http, HttpRequest.SignalName.RequestCompleted);
            if (reply[0].AsInt64() == (long)HttpRequest.Result.Success && reply[1].AsInt32() == 200)
            {
                Variant data = Json.ParseString(Encoding.UTF8.GetString(reply[3].AsByteArray()));
                if (data.VariantType == Variant.Type.Dictionary)
                    found = data.AsGodotDictionary();
            }
            else
            {
                // The body can name the client; the status is enough to find the cause.
                GD.PushWarning($"Sign-in: a request failed (result {reply[0].AsInt64()}, status {reply[1].AsInt32()}).");
            }
        }
        http.QueueFree();
        return found;
    }
}
