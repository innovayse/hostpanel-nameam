using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using ActionResult = Hostpanel.Sdk.Plugins.Results.OperationResult<Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// The one place an answer of Name.am is turned into the refusal reason or the result the host understands.
/// </summary>
internal static class NameAmOutcomes
{
    /// <summary>Picks the reason for a purchase that was not accepted.</summary>
    /// <param name="outcome">How Name.am answered.</param>
    /// <param name="unavailable">
    /// The reason for a name that cannot be bought: unavailable for a registration or a renewal, not allowed for a
    /// transfer.
    /// </param>
    /// <returns>
    /// The reason; a refusal Name.am gave no recognised cause for is <see cref="RegistrarRefusalReason.Other"/>.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is not a refusal of a purchase.</exception>
    public static RegistrarRefusalReason ReasonForPurchase(
        NameAmWriteOutcome outcome,
        RegistrarRefusalReason unavailable)
    {
        return outcome switch
        {
            NameAmWriteOutcome.InsufficientFunds => RegistrarRefusalReason.InsufficientFunds,
            NameAmWriteOutcome.DomainUnavailable => unavailable,
            NameAmWriteOutcome.NotAuthorised => RegistrarRefusalReason.AccessDenied,
            NameAmWriteOutcome.Declined => RegistrarRefusalReason.Other,
            NameAmWriteOutcome.Accepted or NameAmWriteOutcome.NotFound => throw new ArgumentOutOfRangeException(
                nameof(outcome),
                outcome,
                "A purchase that was accepted or not found has no refusal reason."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "The outcome is not known."),
        };
    }

    /// <summary>Builds the result of a change of a domain.</summary>
    /// <param name="outcome">How Name.am answered.</param>
    /// <param name="declined">
    /// The reason when Name.am turned the change down: the one that fits the thing changed.
    /// </param>
    /// <returns>Done, not found or a refusal.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is not known.</exception>
    public static ActionResult ResultForChange(NameAmWriteOutcome outcome, RegistrarRefusalReason declined)
    {
        return outcome switch
        {
            NameAmWriteOutcome.Accepted => ActionResult.Done(),
            NameAmWriteOutcome.NotFound => ActionResult.NotFound(),
            NameAmWriteOutcome.NotAuthorised => ActionResult.Refused(RegistrarRefusalReason.AccessDenied),
            NameAmWriteOutcome.InsufficientFunds
                or NameAmWriteOutcome.DomainUnavailable
                or NameAmWriteOutcome.Declined => ActionResult.Refused(declined),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "The outcome is not known."),
        };
    }
}
