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

    /// <summary>
    /// The members that mark an answer as an error object; only their presence is read, never their text.
    /// </summary>
    private static readonly string[] ErrorMembers = ["message", "error"];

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

        // Name.am can answer HTTP 200 with an error object when a business rule is violated. It names the cause only in
        // words, and the wording is not a contract, so the order is declined without reading it.
        if (IsErrorObject(document.RootElement))
        {
            return NameAmWriteOutcome.Declined;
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

    /// <summary>Tells whether an answer is an error object: an object with a message or an error member.</summary>
    /// <param name="root">The root element of the answer.</param>
    /// <returns><see langword="true"/> for an error object; a list is a purchase, never an error.</returns>
    private static bool IsErrorObject(JsonElement root)
    {
        return root.ValueKind == JsonValueKind.Object
            && ErrorMembers.Any(member => root.TryGetProperty(member, out _));
    }
}
