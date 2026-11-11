using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;

/// <summary>
/// The one place a request leaves for Name.am, always on a client from the transport of the host. The answer is read
/// with a size limit, so a service that never stops sending cannot exhaust the memory of the host.
/// </summary>
/// <remarks>
/// A request that fails before any answer raises the exception of the transport.
/// That exception can carry the address that was called, which names the API host
/// and a domain; the plugin never logs it and never copies its text into a result.
/// </remarks>
internal static class NameAmHttp
{
    /// <summary>The most bytes of an answer that are read; a page of the domain list is far below it.</summary>
    private const int MaxBodyBytes = 16 * 1024 * 1024;

    /// <summary>How many bytes are read from the answer at a time.</summary>
    private const int ChunkBytes = 8192;

    /// <summary>The fixed phrase for an answer above the limit; nothing of the answer is repeated.</summary>
    private const string TooLarge = "Name.am answered more than the plugin reads.";

    /// <summary>Sends one request and reads the whole answer.</summary>
    /// <param name="transport">The host's transport; its address guard, timeouts and no retry rule apply.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="url">The absolute address; it is never logged.</param>
    /// <param name="json">The body, or <see langword="null"/> for a request without one. It can hold a secret.</param>
    /// <param name="token">The access token, or <see langword="null"/> for the sign in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status and the body.</returns>
    /// <exception cref="HttpRequestException">The request failed before any answer.</exception>
    /// <exception cref="InvalidOperationException">The answer is larger than the limit.</exception>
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

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        var body = await ReadBodyAsync(response.Content, ct);
        return new NameAmReply(response.StatusCode, body);
    }

    /// <summary>Reads the body of an answer up to the limit.</summary>
    /// <param name="content">The content of the answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The body as text.</returns>
    /// <exception cref="InvalidOperationException">The body is larger than the limit.</exception>
    private static async Task<string> ReadBodyAsync(HttpContent content, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ChunkBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
            {
                throw new InvalidOperationException(TooLarge);
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}
