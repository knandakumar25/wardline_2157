using System.Collections.Generic;

namespace Wardline;

/// <summary>
/// The account's documents (settings, key bindings, prompt style, operative progression), cached in
/// memory after start-up so synchronous callers can read them. Needs no engine state.
/// </summary>
public static class AccountDocs
{
    private static readonly Dictionary<string, string> Docs = new();

    /// <summary>True once the account's documents have been loaded.</summary>
    public static bool Loaded { get; private set; }

    /// <summary>The JSON of one document, or "" when the account has none (see <see cref="Has"/>).</summary>
    public static string GetDoc(string key) => Docs.GetValueOrDefault(key, "");

    /// <summary>True when the cache holds a document under <paramref name="key"/>.</summary>
    public static bool Has(string key) => Docs.ContainsKey(key);

    /// <summary>Stores one document in the cache (the caller sends it to the store).</summary>
    public static void SetDoc(string key, string json) => Docs[key] = json;

    /// <summary>Replaces the whole cache with a freshly loaded account and marks it loaded.</summary>
    public static void ReplaceAll(IReadOnlyDictionary<string, string> docs)
    {
        Docs.Clear();
        foreach (var (key, json) in docs)
            Docs[key] = json;
        Loaded = true;
    }

    /// <summary>Forgets everything (sign-out).</summary>
    public static void Clear()
    {
        Docs.Clear();
        Loaded = false;
    }
}
