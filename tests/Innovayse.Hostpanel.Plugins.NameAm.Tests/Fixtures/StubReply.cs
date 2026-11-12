using System.Net;
using System.Net.Mime;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>One answer the stand-in Name.am gives to a request: a status, a body, or a connection that fails.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The response body.</param>
/// <param name="MediaType">The content type of the body.</param>
/// <param name="Unreachable">
/// <see langword="true"/> when the request fails before any answer, as an unreachable server does.
/// </param>
public sealed record StubReply(HttpStatusCode Status, string Body, string MediaType, bool Unreachable)
{
    /// <summary>Builds a JSON answer.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The reply.</returns>
    public static StubReply Json(HttpStatusCode status, string body)
    {
        return new StubReply(status, body, MediaTypeNames.Application.Json, false);
    }

    /// <summary>Builds a JSON answer with status 200.</summary>
    /// <param name="body">The JSON body.</param>
    /// <returns>The reply.</returns>
    public static StubReply Ok(string body)
    {
        return Json(HttpStatusCode.OK, body);
    }

    /// <summary>
    /// Builds an HTML page with status 200, as a service in front of the API answers during maintenance.
    /// </summary>
    /// <param name="body">The HTML body.</param>
    /// <returns>The reply.</returns>
    public static StubReply Html(string body)
    {
        return new StubReply(HttpStatusCode.OK, body, MediaTypeNames.Text.Html, false);
    }

    /// <summary>Builds the failure of a server that cannot be reached.</summary>
    /// <returns>The reply.</returns>
    public static StubReply Down()
    {
        return new StubReply(HttpStatusCode.OK, string.Empty, MediaTypeNames.Text.Plain, true);
    }
}
