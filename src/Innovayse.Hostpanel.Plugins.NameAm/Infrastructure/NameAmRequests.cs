using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;

/// <summary>The one place a request leaves for Name.am, always on a client from the host's transport.</summary>
internal static class NameAmRequests
{
    /// <summary>Sends one request and reads the whole answer.</summary>
    /// <param name="transport">The host's transport; its address guard, timeouts and no retry rule apply.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="url">The absolute address; it is never logged.</param>
    /// <param name="json">
    /// The body, or <see langword="null"/> for a request without one. It can hold a secret and is never logged.
    /// </param>
    /// <param name="token">The access token, or <see langword="null"/> for the sign in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status and the body.</returns>
    /// <exception cref="HttpRequestException">The request failed before any answer.</exception>
    public static async Task<NameAmReply> SendAsync(
        IPanelTransport transport,
        HttpMethod method,
        string url,
        string? json,
        string? token,
        CancellationToken ct)
    {
        // The client is not disposed: the host owns the connection pool behind it.
        var client = transport.CreateClient();
        using var request = new HttpRequestMessage(method, url);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(NameAmSignInReader.BearerScheme, token);
        }

        using var response = await client.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return new NameAmReply(response.StatusCode, body);
    }
}
