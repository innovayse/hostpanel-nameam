using System.Net;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>
/// Turns the answer to a purchase or to a change into a <see cref="NameAmWriteOutcome"/>. Only an answer that settles
/// the matter becomes an outcome. A failure whose result is not known (a server error, a timeout, an answer that is not
/// the API) raises an exception instead, because the host must not refuse an order that Name.am may have placed.
/// </summary>
internal static class NameAmWriteReader
{
    /// <summary>
    /// The fixed phrase for an answer that does not prove the purchase; the answer itself is never repeated.
    /// </summary>
    private const string NoProofOfPurchase = "Name.am did not confirm the purchase.";

    /// <summary>The word in a message that says the account has too little balance.</summary>
    private const string InsufficientMarker = "insufficient";

    /// <summary>
    /// Wording in a refusal message that says the name cannot be bought. Name.am sends no error code, so the message
    /// text is the only signal besides the HTTP status. It is matched and never returned or logged.
    /// </summary>
    private static readonly string[] UnavailableMarkers = ["not available", "unavailable", "already registered",
        "taken"];

    /// <summary>Reads the answer to <c>POST /client/carts/purchase</c>.</summary>
    /// <param name="reply">What Name.am answered.</param>
    /// <returns>Accepted when the answer lists the purchased item, otherwise the refusal.</returns>
    /// <exception cref="HttpRequestException">
    /// The status settles nothing: a server error, a timeout or a rate limit.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The answer is not the API, or is an answer that proves no purchase.
    /// </exception>
    public static NameAmWriteOutcome ReadPurchase(NameAmReply reply)
    {
        if (reply.IsDefiniteRefusal)
        {
            return reply.Status switch
            {
                HttpStatusCode.PaymentRequired => NameAmWriteOutcome.InsufficientFunds,
                HttpStatusCode.Conflict => NameAmWriteOutcome.DomainUnavailable,
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => NameAmWriteOutcome.NotAuthorised,
                _ => NameAmWriteOutcome.Declined,
            };
        }

        reply.EnsureSuccess();
        using var document = NameAmJson.Parse(reply.Body);

        // Name.am can answer HTTP 200 with an error object when a business rule is violated.
        var message = ErrorMessage(document.RootElement);
        if (message is not null)
        {
            return OutcomeOfMessage(message);
        }

        // Only a list of purchased items counts as bought: any other body, whatever the status says, is no proof.
        if (document.RootElement.ValueKind == JsonValueKind.Array && document.RootElement.GetArrayLength() > 0)
        {
            return NameAmWriteOutcome.Accepted;
        }

        throw new InvalidOperationException(NoProofOfPurchase);
    }

    /// <summary>Reads the answer to <c>PUT /client/domains/{name}</c>.</summary>
    /// <param name="reply">What Name.am answered.</param>
    /// <returns>Accepted for a success that is JSON, not found for an unknown domain, otherwise the refusal.</returns>
    /// <exception cref="HttpRequestException">
    /// The status settles nothing: a server error, a timeout or a rate limit.
    /// </exception>
    /// <exception cref="InvalidOperationException">The answer is not the API.</exception>
    public static NameAmWriteOutcome ReadUpdate(NameAmReply reply)
    {
        if (reply.Status == HttpStatusCode.NotFound)
        {
            return NameAmWriteOutcome.NotFound;
        }

        if (reply.IsDefiniteRefusal)
        {
            return reply.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? NameAmWriteOutcome.NotAuthorised
                : NameAmWriteOutcome.Declined;
        }

        reply.EnsureSuccess();

        // A change that answers something other than JSON is a page of some other service, so it proves nothing.
        NameAmJson.Parse(reply.Body).Dispose();
        return NameAmWriteOutcome.Accepted;
    }

    /// <summary>Finds the error message of an answer, if it has one.</summary>
    /// <param name="root">The root element of the answer.</param>
    /// <returns>
    /// The message, or <see langword="null"/> when the answer holds no error. A list is a purchase, never an error.
    /// </returns>
    private static string? ErrorMessage(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var message = NameAmJson.ReadString(root, "message") ?? NameAmJson.ReadString(root, "error");
        if (message is not null)
        {
            return message;
        }

        // Some errors nest the message: { "error": { "message": "text" } }.
        return root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object
            ? NameAmJson.ReadString(error, "message")
            : null;
    }

    /// <summary>Picks the outcome from the wording of a refusal message.</summary>
    /// <param name="message">The message of Name.am.</param>
    /// <returns>Insufficient funds, an unavailable name, or declined when the wording is not recognised.</returns>
    private static NameAmWriteOutcome OutcomeOfMessage(string message)
    {
        if (message.Contains(InsufficientMarker, StringComparison.OrdinalIgnoreCase))
        {
            return NameAmWriteOutcome.InsufficientFunds;
        }

        return UnavailableMarkers.Any(marker => message.Contains(marker, StringComparison.OrdinalIgnoreCase))
            ? NameAmWriteOutcome.DomainUnavailable
            : NameAmWriteOutcome.Declined;
    }
}
