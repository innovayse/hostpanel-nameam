using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;

/// <summary>
/// The one place a request leaves for Name.am, always on a client from the transport of the host. The answer is read
/// within limits, so a service that never stops sending cannot exhaust the memory of the host.
/// </summary>
/// <remarks>
/// The whole call, from the first byte sent to the last byte read, runs under one deadline on an injected clock. An
/// answer longer than <see cref="NameAmLimits.MaxResponseBytes"/>, announced or read, is not read to the end, and an
/// answer that did not come from the host, scheme and port of the request, for example after a redirect, is not
/// trusted. Rate limiting, a request timeout, a server error, a missed deadline and a transport failure, before or
/// while the body is read, leave the result unknown, so they throw a typed exception with a fixed phrase. The exception
/// of the transport is not kept, because its text and its inner exceptions can name the address that was called.
/// Nothing here retries, because the host retries an operation and every operation is idempotent.
/// </remarks>
internal sealed class NameAmHttp
{
    /// <summary>How many bytes are read from the answer at a time.</summary>
    private const int ChunkBytes = 8192;

    /// <summary>The host's transport, the only way the plugin reaches Name.am.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The longest a whole call may take.</summary>
    private readonly TimeSpan _deadline;

    /// <summary>The clock the deadline runs on, so a test can move it.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="NameAmHttp"/> class.</summary>
    /// <param name="transport">The host's transport; its address guard and no retry rule apply.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    /// <param name="time">The clock the deadline runs on.</param>
    public NameAmHttp(IPanelTransport transport, TimeSpan deadline, TimeProvider time)
    {
        _transport = transport;
        _deadline = deadline;
        _time = time;
    }

    /// <summary>Sends one request and reads the whole answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="url">The absolute address; it is never logged.</param>
    /// <param name="json">The body, or <see langword="null"/> for a request without one. It can hold a secret.</param>
    /// <param name="token">The access token, or <see langword="null"/> for the sign in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status and the body of an answer that leaves the result known.</returns>
    /// <exception cref="NameAmUnavailableException">
    /// Name.am limited the rate, timed the request out, failed, could not be reached, broke off the answer, or did not
    /// finish the answer before the deadline.
    /// </exception>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// The answer is longer than the limit, or did not come from the address that was called.
    /// </exception>
    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    public async Task<NameAmReply> SendAsync(
        HttpMethod method,
        string url,
        string? json,
        string? token,
        CancellationToken ct)
    {
        using var deadline = new CancellationTokenSource(_deadline, _time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        try
        {
            // The client is not disposed: the host owns the connection pool behind it.
            var client = _transport.CreateClient();
            using var request = Build(method, url, json, token);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            RequireSameHost(request, response);

            var unsettled = NameAmStatuses.UnavailableKind(NameAmStatuses.Classify(response.StatusCode));
            if (unsettled is { } kind)
            {
                throw new NameAmUnavailableException(kind, (int)response.StatusCode);
            }

            var body = await ReadBodyAsync(response.Content, limit.Token);
            return new NameAmReply(response.StatusCode, body);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            // An answer that breaks off while its body is read is an IOException, not an HttpRequestException.
            throw new NameAmUnavailableException(NameAmUnavailableKind.Unreachable);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new NameAmUnavailableException(NameAmUnavailableKind.Timeout);
        }
    }

    /// <summary>
    /// Refuses an answer that did not come from the host, scheme and port that was called. The transport may follow a
    /// redirect, and the body of another host, or of the same host over a plain connection, is not Name.am's.
    /// </summary>
    /// <param name="request">The request that was sent.</param>
    /// <param name="response">The answer.</param>
    /// <exception cref="NameAmUnexpectedReplyException">The answer came from another address.</exception>
    private static void RequireSameHost(HttpRequestMessage request, HttpResponseMessage response)
    {
        var origin = response.RequestMessage?.RequestUri;
        var expected = request.RequestUri;
        if (origin is null
            || expected is null
            || !string.Equals(origin.Host, expected.Host, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(origin.Scheme, expected.Scheme, StringComparison.OrdinalIgnoreCase)
            || origin.Port != expected.Port)
        {
            throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.WrongHost);
        }
    }

    /// <summary>Builds the request of a call.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="url">The absolute address.</param>
    /// <param name="json">The body, or <see langword="null"/>.</param>
    /// <param name="token">The access token, or <see langword="null"/>.</param>
    /// <returns>The request, which the caller disposes.</returns>
    private static HttpRequestMessage Build(HttpMethod method, string url, string? json, string? token)
    {
        var request = new HttpRequestMessage(method, url);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(NameAmSignInReader.BearerScheme, token);
        }

        return request;
    }

    /// <summary>Reads the body of an answer, and stops as soon as it is longer than the limit.</summary>
    /// <param name="content">The content of the answer.</param>
    /// <param name="ct">The token that carries the deadline.</param>
    /// <returns>The body as text.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// The body is longer than the limit, or is announced to be longer.
    /// </exception>
    private static async Task<string> ReadBodyAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > NameAmLimits.MaxResponseBytes)
        {
            throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.TooLarge);
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ChunkBytes];
        while (true)
        {
            var read = await stream.ReadAsync(chunk.AsMemory(), ct);
            if (read == 0)
            {
                return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            }

            if (buffer.Length + read > NameAmLimits.MaxResponseBytes)
            {
                throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.TooLarge);
            }

            buffer.Write(chunk, 0, read);
        }
    }
}
