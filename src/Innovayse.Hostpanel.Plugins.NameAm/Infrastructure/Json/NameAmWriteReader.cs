using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>
/// Turns the answer to a purchase or to a change into a <see cref="NameAmWriteOutcome"/>. Only an answer that settles
/// the matter becomes an outcome. A failure whose result is not known (a server error, a timeout, a wrong route, an
/// answer that is not the API) raises an exception instead, because the host must not refuse an order that Name.am may
/// have placed.
/// </summary>
internal static class NameAmWriteReader
{
    /// <summary>
    /// The members that mark an answer as an error object; only their presence is read, never their text.
    /// </summary>
    private static readonly string[] ErrorMembers = [NameAmMembers.Message, NameAmMembers.Error];

    /// <summary>Reads the answer to <c>POST /client/carts/purchase</c>.</summary>
    /// <param name="reply">What Name.am answered.</param>
    /// <returns>Accepted when the answer lists the purchased item, otherwise the refusal.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// The status settles nothing (a wrong route or an unknown status), the answer is not the API, or it proves no
    /// purchase.
    /// </exception>
    public static NameAmWriteOutcome ReadPurchase(NameAmReply reply)
    {
        if (Refusal(reply) is { } refusal)
        {
            // A purchase gives a 402 and a 409 a meaning of its own. A 404 never gets here: nothing is looked up by
            // path on a purchase, so it is a wrong route and Refusal throws for it.
            return reply.Class switch
            {
                NameAmStatusClass.PaymentRequired => NameAmWriteOutcome.InsufficientFunds,
                NameAmStatusClass.Conflict => NameAmWriteOutcome.DomainUnavailable,
                _ => refusal,
            };
        }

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

        throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.NoProofOfPurchase);
    }

    /// <summary>Reads the answer to <c>PUT /client/domains/{name}</c>.</summary>
    /// <param name="reply">What Name.am answered.</param>
    /// <returns>Accepted for an object that is no error, not found for an unknown domain, else the refusal.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// The status settles nothing (a wrong route or an unknown status), or the answer is not an object of the API.
    /// </exception>
    public static NameAmWriteOutcome ReadUpdate(NameAmReply reply)
    {
        if (reply.Class == NameAmStatusClass.NotFound)
        {
            return NameAmWriteOutcome.NotFound;
        }

        if (Refusal(reply) is { } refusal)
        {
            return refusal;
        }

        using var document = NameAmJson.Parse(reply.Body);

        // The domain comes back as an object. A list, a string, a number or null is a page of some other service, so it
        // proves nothing, and an error object is a refusal whatever the status says.
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.NotApi);
        }

        return IsErrorObject(document.RootElement) ? NameAmWriteOutcome.Declined : NameAmWriteOutcome.Accepted;
    }

    /// <summary>Reads the status that purchases and changes share.</summary>
    /// <param name="reply">What Name.am answered.</param>
    /// <returns>
    /// <see langword="null"/> for a success, whose body is still to be read; the refusal for a status that settles the
    /// matter. Only 400 and 422 are a plain refusal; 401 and 403 are a refusal of the right to do this.
    /// </returns>
    /// <exception cref="NameAmUnexpectedReplyException">The status settles nothing for this call.</exception>
    private static NameAmWriteOutcome? Refusal(NameAmReply reply)
    {
        return reply.Class switch
        {
            NameAmStatusClass.Success => null,
            NameAmStatusClass.AccessDenied => NameAmWriteOutcome.NotAuthorised,
            NameAmStatusClass.PaymentRequired or NameAmStatusClass.Conflict or NameAmStatusClass.Rejected =>
                NameAmWriteOutcome.Declined,
            NameAmStatusClass.NotFound
                or NameAmStatusClass.RateLimited
                or NameAmStatusClass.TimedOut
                or NameAmStatusClass.ServerError
                or NameAmStatusClass.NotUnderstood =>
                    throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.UnexpectedStatus, (int)reply.Status),
            _ => throw new ArgumentOutOfRangeException(nameof(reply), reply.Class, "The class is not known."),
        };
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
