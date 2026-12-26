using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The account panel's deletion request, with sign-in and the API faked. Nothing is sent or deleted.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class AccountDeletionTests
{
    /// <summary>Sign-in and the API, in memory.</summary>
    private sealed class FakeSignIn : OAuthSignIn
    {
        /// <summary>Providers whose browser sign-in does not finish.</summary>
        public List<string> Cancelled = new();
        public readonly List<string> Asked = new();
        public readonly List<string> Sent = new();

        /// <summary>A token, unless this provider is cancelled.</summary>
        public override Task<string> RequestTokenAsync(string provider, Node host)
        {
            Asked.Add(provider);
            return Task.FromResult(Cancelled.Contains(provider) ? "" : "token-" + provider);
        }

        /// <summary>Records the request.</summary>
        public override Task<bool> AskDeletionAsync(string provider, string token, string player, Node host)
        {
            Sent.Add($"{provider} {token} {player}");
            return Task.FromResult(true);
        }
    }

    /// <summary>Frees the panel.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A panel in the tree that signs in through the fake.</summary>
    private static async Task<bool> Ask(FakeSignIn oauth, params string[] linked)
    {
        var panel = new AccountPanel();
        Set(panel, "_oauth", oauth);
        Add(panel);
        return await (Task<bool>)Call(panel, "AskDeletion", new List<string>(linked), "player-1");
    }

    /// <summary>Each Google or Amazon account signs in again; email is left to the website.</summary>
    [GdUnit4.TestCase]
    public async Task RequestsAreSentAfterSigningInAgain()
    {
        var oauth = new FakeSignIn();
        Assert.That(await Ask(oauth, "google", "amazon", "email"), Is.True);
        Assert.That(oauth.Asked, Is.EqualTo(new[] { "google", "amazon" }));
        Assert.That(oauth.Sent, Is.EqualTo(new[] { "google token-google player-1", "amazon token-amazon player-1" }));
    }

    /// <summary>Cancelling any sign-in sends nothing at all.</summary>
    [GdUnit4.TestCase]
    public async Task CancelledSignInSendsNothing()
    {
        var oauth = new FakeSignIn { Cancelled = new() { "amazon" } };
        Assert.That(await Ask(oauth, "google", "amazon"), Is.False);
        Assert.That(oauth.Sent, Is.Empty);
    }
}
