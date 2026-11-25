using System.Net;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;

/// <summary>What Name.am answered to one request: the status and the body. The body is never logged.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The response body, possibly empty.</param>
internal sealed record NameAmReply(HttpStatusCode Status, string Body)
{
    /// <summary>Gets what the status means; every reader decides from this and from nothing else.</summary>
    public NameAmStatusClass Class => NameAmStatuses.Classify(Status);

    /// <summary>
    /// Throws unless the status is a success, with a fixed phrase that holds the status number and nothing Name.am
    /// said.
    /// </summary>
    /// <exception cref="NameAmUnexpectedReplyException">The status is not a success.</exception>
    public void RequireSuccess()
    {
        if (Class == NameAmStatusClass.AccessDenied)
        {
            throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.AccessRefused, (int)Status);
        }

        if (Class != NameAmStatusClass.Success)
        {
            throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.UnexpectedStatus, (int)Status);
        }
    }
}
