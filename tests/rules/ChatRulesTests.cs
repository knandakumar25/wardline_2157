using NUnit.Framework;

namespace Wardline;

/// <summary>What the chat check lets through and refuses, and who may chat.</summary>
[GdUnit4.TestSuite]
public class ChatRulesTests
{
    /// <summary>Ordinary play talk is delivered.</summary>
    [GdUnit4.TestCase]
    public void PlayTalkPasses()
    {
        foreach (string text in new[] { "cover me at the gate", "I have 40 health left", "nice shot!", "go left, then up",
            "that boss hits hard", "assist me on the beacon", "wait. me too", "i have forty health left", "three two one go" })
            Assert.That(ChatRules.Refusal(text), Is.Null, text);
    }

    /// <summary>Abuse, threats and sexual words are refused, plainly written or disguised.</summary>
    [GdUnit4.TestCase]
    public void AbuseIsRefused()
    {
        foreach (string text in new[] { "you idiot", "KYS", "kill yourself", "f u c k off", "sh1t", "fu.ck", "fuuuuck",
            "send nudes", "i will find you", "you suck", "you idiot!", "kys!!", "b!tch" })
            Assert.That(ChatRules.Refusal(text), Is.Not.Null, text);
    }

    /// <summary>Contact details and requests for personal details are refused.</summary>
    [GdUnit4.TestCase]
    public void PersonalDetailsAreRefused()
    {
        foreach (string text in new[] { "call five five five one two three four", "add me on discord", "mail me a@b.co", "call 555 123 4567", "see www.x.y",
            "go to example dot com", "how old are you", "where do you live", "what is your address", "lets meet up" })
            Assert.That(ChatRules.Refusal(text), Is.Not.Null, text);
    }

    /// <summary>Empty, over-long and non-English text is refused.</summary>
    [GdUnit4.TestCase]
    public void OddTextIsRefused()
    {
        Assert.That(ChatRules.Refusal("  "), Is.Not.Null);
        Assert.That(ChatRules.Refusal(new string('a', ChatRules.MaxLength + 1)), Is.Not.Null);
        Assert.That(ChatRules.Refusal("y\u043eu"), Is.Not.Null);
    }

    /// <summary>Chat needs an answer that makes the player surely old enough.</summary>
    [GdUnit4.TestCase]
    public void OnlyAKnownAdultMayChat()
    {
        Assert.That(ChatRules.MayChat(0, 2027), Is.False);
        Assert.That(ChatRules.MayChat(2009, 2027), Is.False, "may still be 17");
        Assert.That(ChatRules.MayChat(2008, 2027), Is.True);
    }
}
