#nullable enable
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>What the player chose when asked whether to upload the progress saved while the cloud was out of reach.</summary>
public enum UploadDecision
{
    /// <summary>Send the saves from this computer to the cloud.</summary>
    Upload,
    /// <summary>Keep the saves on this computer and ask again at the next start. Nothing is sent or changed.</summary>
    NotNow,
    /// <summary>Drop the changes made while offline; the cloud's copies replace them on this computer.</summary>
    Discard,
}

/// <summary>What would be uploaded, in plain words, one line per save or setting.</summary>
/// <param name="Lines">Human-readable descriptions, such as "Campaign 2 (cyber_shogun): mission 4, score 18,400".</param>
public sealed record UploadSummary(IReadOnlyList<string> Lines);

/// <summary>
/// Asks the player for permission before saves made while offline are sent to the cloud. The game's
/// implementation shows a dialog. Without an implementation (headless runs, tests) the store treats
/// the answer as <see cref="UploadDecision.NotNow"/>: nothing is ever uploaded without a yes.
/// </summary>
public interface IUploadConsent
{
    /// <summary>Shows the summary and completes with the player's choice.</summary>
    Task<UploadDecision> AskAsync(UploadSummary summary);
}

/// <summary>One local save that differs from the cloud in a way that would send data to the cloud.</summary>
/// <param name="Name">The document name, such as <c>slot_2.json</c> or <c>account.json</c>.</param>
/// <param name="Label">The line shown to the player.</param>
public sealed record PendingChange(string Name, string Label);
