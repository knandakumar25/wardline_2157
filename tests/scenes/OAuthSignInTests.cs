using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The parts of sign-in that need no browser or network. Nothing here proves a provider accepts a sign-in.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class OAuthSignInTests
{
    /// <summary>Frees the host nodes.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>Sign-in and cloud saves are offered on the three desktop systems, not yet on phones.</summary>
    [GdUnit4.TestCase]
    public void SupportedOnDesktopSystems()
    {
        foreach (string system in new[] { "windows", "macos", "linux" })
            Assert.That(OAuthSignIn.Supports(feature => feature == system), Is.True, system);
        foreach (string system in new[] { "android", "ios", "web" })
            Assert.That(OAuthSignIn.Supports(feature => feature == system), Is.False, system);
    }

    /// <summary>The challenge matches the worked example in RFC 7636, appendix B.</summary>
    [GdUnit4.TestCase]
    public void ChallengeMatchesRfcExample() => Assert.That(OAuthSignIn.ChallengeFor("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"),
        Is.EqualTo("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM"));

    /// <summary>The address carries PKCE and the registered return address, and never the verifier.</summary>
    [GdUnit4.TestCase]
    public void AuthorizeUrl()
    {
        string url = OAuthSignIn.AuthorizeUrl("google", "my id", "the-state", "the-verifier");
        Assert.That(url, Does.Contain("client_id=my%20id").And.Contain("code_challenge_method=S256")
            .And.Contain("redirect_uri=http%3A%2F%2F127.0.0.1%3A8765%2F").And.Not.Contain("the-verifier"));
    }

    /// <summary>Only a GET carrying this run's state is an answer.</summary>
    [GdUnit4.TestCase]
    public void ParseRedirect()
    {
        Assert.That(OAuthSignIn.ParseRedirect("GET /?state=s&code=a%2Fb HTTP/1.1\r\n", "s"), Is.EquivalentTo(new Dictionary<string, string> { ["code"] = "a/b" }));
        Assert.That(OAuthSignIn.ParseRedirect("GET /?state=s&error=access_denied HTTP/1.1\r\n", "s"), Is.EquivalentTo(new Dictionary<string, string> { ["error"] = "access_denied" }));
        foreach (string request in new[] { "GET /?state=other&code=x", "GET /favicon.ico", "POST /?state=s&code=x" })
            Assert.That(OAuthSignIn.ParseRedirect(request + " HTTP/1.1\r\n", "s"), Is.Empty, request);
    }

    /// <summary>Saves a settings file and reads one provider's client back from it.</summary>
    private static Dictionary<string, string> Read(ConfigFile file, string provider)
    {
        const string path = "user://test_oauth_clients.cfg";
        file.Save(path);
        var client = OAuthSignIn.ReadClient(provider, new[] { path });
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        return client;
    }

    /// <summary>Google needs an id and a secret; Amazon only an id.</summary>
    [GdUnit4.TestCase]
    public void ReadClient()
    {
        var file = new ConfigFile();
        file.SetValue("google", "client_id", "g");
        file.SetValue("amazon", "client_id", "a");
        Assert.That(Read(file, "google"), Is.Empty);
        Assert.That(Read(file, "amazon"), Is.EquivalentTo(new Dictionary<string, string> { ["client_id"] = "a", ["client_secret"] = "" }));
        Assert.That(Read(file, "other"), Is.Empty);
    }

    /// <summary>Email sign-in opens the website's page and swaps the code at our API; both come from the settings.</summary>
    [GdUnit4.TestCase]
    public void EmailClientAndAddress()
    {
        var file = new ConfigFile();
        file.SetValue("email", "page", "https://site.example/");
        Assert.That(Read(file, "email"), Is.Empty);
        file.SetValue("email", "api", "http://api.example");
        Assert.That(Read(file, "email"), Is.Empty);
        file.SetValue("email", "api", "https://api.example/");
        var client = Read(file, "email");
        Assert.That(client, Is.EquivalentTo(new Dictionary<string, string> { ["client_id"] = "", ["client_secret"] = "",
            ["page"] = "https://site.example", ["api"] = "https://api.example" }));
        string url = OAuthSignIn.AuthorizeUrl("email", "", "the-state", "the-verifier", client["page"]);
        Assert.That(url, Does.StartWith("https://site.example/?game=1&").And.Contain("state=the-state")
            .And.Contain("code_challenge=" + OAuthSignIn.ChallengeFor("the-verifier")).And.EndWith("#account").And.Not.Contain("the-verifier"));
        Assert.That(OAuthSignIn.TokenAddress("email", client), Is.EqualTo("https://api.example/auth/game"));
        Assert.That(OAuthSignIn.TokenAddress("amazon", new Dictionary<string, string>()), Is.EqualTo("https://api.amazon.com/auth/o2/token"));
    }

    /// <summary>The details page gets the ticket and this run's state, on our own website.</summary>
    [GdUnit4.TestCase]
    public void DetailsUrl()
    {
        string url = OAuthSignIn.DetailsUrl("https://site.test", "the-state", "the-verifier", "a b");
        Assert.That(url, Does.StartWith("https://site.test/?game=1&state=the-state&code_challenge=")
            .And.EndWith("&details=a%20b#account").And.Not.Contain("the-verifier"));
    }

    /// <summary>Email has nothing to report, and sign-in carries on.</summary>
    [GdUnit4.TestCase]
    public async Task ReportIsSkippedForEmail() =>
        Assert.That(await new OAuthSignIn().ReportAsync("email", "t", Add(new Node())), Is.True);

    /// <summary>An email account asks on the website, so nothing is sent for it from the game.</summary>
    [GdUnit4.TestCase]
    public async Task NoDeletionRequestForEmail() =>
        Assert.That(await new OAuthSignIn().AskDeletionAsync("email", "token", "player", Own(new Node())), Is.False);
}
