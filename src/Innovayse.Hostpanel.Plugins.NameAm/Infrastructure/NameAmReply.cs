using System.Net;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;

/// <summary>What Name.am answered to one request: the status and the body. The body is never logged.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The response body, possibly empty.</param>
internal sealed record NameAmReply(HttpStatusCode Status, string Body)
{
    /// <summary>Gets a value indicating whether the status is a success (2xx).</summary>
    public bool IsSuccess => Status >= HttpStatusCode.OK && Status < HttpStatusCode.MultipleChoices;

    /// <summary>
    /// Gets a value indicating whether Name.am turned the request down outright: a 4xx other than a request timeout or
    /// a rate limit. Nothing was processed then. Any other failure leaves the outcome unknown.
    /// </summary>
    public bool IsDefiniteRefusal =>
        Status >= HttpStatusCode.BadRequest
        && Status < HttpStatusCode.InternalServerError
        && Status != HttpStatusCode.RequestTimeout
        && Status != HttpStatusCode.TooManyRequests;

    /// <summary>
    /// Throws unless the status is a success, with a fixed phrase that holds the status number and nothing Name.am
    /// said.
    /// </summary>
    /// <exception cref="HttpRequestException">The status is not a success.</exception>
    public void EnsureSuccess()
    {
        if (!IsSuccess)
        {
            throw new HttpRequestException($"Name.am answered HTTP {(int)Status}.", null, Status);
        }
    }
}
