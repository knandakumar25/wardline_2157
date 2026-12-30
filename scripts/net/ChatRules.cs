using System.Text;
using System.Text.RegularExpressions;

namespace Wardline;

/// <summary>
/// What online chat allows: the quick messages, the age for chat and the check every typed message must pass.
/// The check is a word and pattern list in English. It catches common abuse, not all of it: it cannot read
/// meaning, and a determined sender can get round it, so mute, block and report stay necessary.
/// </summary>
public static class ChatRules
{
    /// <summary>The quick messages, sent as their place in this list so nothing else can travel that way.</summary>
    public static readonly string[] Presets =
        { "Follow me", "Wait here", "Help!", "On my way", "Watch out!", "Nice one", "Thanks", "Sorry" };

    /// <summary>
    /// The youngest age that gets any chat, quick messages included (owner, 2026-12-29). Change it only with legal
    /// advice.
    /// </summary>
    public const int ChatAge = 18;

    /// <summary>The longest typed message.</summary>
    public const int MaxLength = 120;

    /// <summary>
    /// True when someone born in this year is surely old enough to chat. Only the year is asked, so the birthday
    /// is taken not to have come yet. 0 means no answer.
    /// </summary>
    public static bool MayChat(int birthYear, int thisYear) =>
        birthYear >= 1900 && thisYear - birthYear - 1 >= ChatAge;

    /// <summary>Contact details, links and requests that could single a player out or lead them elsewhere.</summary>
    private static readonly Regex Personal = new(
        @"@|https?:|www\.|\b[a-z0-9-]+(\.|\s+dot\s+)(com|net|org|gg|io|me|tv)\b|(\d[\s\-().]*){7,}|"
        + @"\b(discord|snap ?chat|insta(gram)?|whats ?app|telegram|tik ?tok|kik|facebook|skype)\b|"
        + @"\bhow old\b|\bwhere (do )?(you|u|ya) live\b|\b(your|ur) (address|number|phone|school|age|name)\b|"
        + @"(\b(zero|oh|one|two|three|four|five|six|seven|eight|nine)\b\W*){7,}|"
        + @"\bwhat school\b|\bmeet (me|up)\b|\bsend (me )?(a |ur |your )?(pic|photo|selfie|nude)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Insults, slurs, threats and sexual words, matched as whole words after <see cref="Normalize"/>.</summary>
    private static readonly Regex Abuse = new(
        @"\b(f+u*c*k+(er|ing|ed)?|sh[i1]t(ty)?|bitch(es)?|bastard|asshole|cunt|dick(head)?|cock|pussy|whore|slut|"
        + @"wank(er)?|twat|prick|nigg(er|a)s?|fag(got)?s?|retard(ed)?|tranny|kike|spic|chink|rape[ds]?|rapist|"
        + @"sex(y)?|porn|nude?s|naked|penis|vagina|boobs?|tits|horny|blowjob|kys|stfu|idiot|moron|loser|"
        + @"kill (yourself|urself|you|u)|go die|hope (you|u) die|i will (find|hurt|kill) (you|u)|"
        + @"(hate|hurt) (you|u)|nobody likes (you|u)|(you|u) suck)\b",
        RegexOptions.Compiled);

    /// <summary>Why a typed message is refused, or null when it may be delivered.</summary>
    public static string Refusal(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "Nothing to send.";
        if (text.Length > MaxLength)
            return $"Messages can be {MaxLength} characters.";
        // Look-alike letters from other alphabets would slip past an English list.
        foreach (char letter in text)
            if (letter < ' ' || letter > '~')
                return "Only plain English letters, numbers and punctuation can be sent.";
        return Broken(text);
    }

    /// <summary>Why these words break the rules, or null. Shared by typed messages and transcribed speech.</summary>
    public static string Broken(string text)
    {
        if (Personal.IsMatch(text))
            return "Messages cannot ask for or share contact or personal details.";
        string plain = Normalize(text);
        if (Abuse.IsMatch(plain) || Abuse.IsMatch(Regex.Replace(plain, @"(.)\1+", "$1")))
            return "That message breaks the chat rules.";
        return null;
    }

    /// <summary>
    /// Lower case words with common disguises undone: digits standing for letters, punctuation inside a word and
    /// letters typed one at a time.
    /// </summary>
    private static string Normalize(string text)
    {
        var plain = new StringBuilder();
        // "!" stands for "i" only inside a word; at the end it is just punctuation.
        foreach (char letter in Regex.Replace(text.ToLowerInvariant(), "!(?![a-z])", " "))
            plain.Append(letter switch
            {
                '0' => 'o', '1' => 'i', '3' => 'e', '4' => 'a', '5' => 's', '7' => 't', '$' => 's', '!' => 'i', _ => letter
            });
        string words = Regex.Replace(plain.ToString(), @"(?<=[a-z])[*._\-']+(?=[a-z])", "");
        words = Regex.Replace(words, @"[^a-z]+", " ").Trim();
        // "f u c k" becomes one word.
        return Regex.Replace(words, @"\b([a-z]) (?=[a-z]\b)", "$1");
    }
}
