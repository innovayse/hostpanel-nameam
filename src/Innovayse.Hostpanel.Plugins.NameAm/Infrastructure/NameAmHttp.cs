using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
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
    /// <summary>The host's transport, the only way the plugin reaches Name.am.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The bounded send and read the SDK provides, on the clock the deadline runs on.</summary>
    private readonly PluginHttp _http;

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
        _http = new PluginHttp(time);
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
        var address = new Uri(url);
        var started = _time.GetTimestamp();
        try
        {
            // The client is not disposed: the host owns the connection pool behind it.
            var client = _transport.CreateClient();
            using var request = Build(method, address, json, token);
            using var response = await _http.SendAsync(client, request, Remaining(started), ct);
            PluginHttp.EnsureFinalHost(response, address);

            var unsettled = NameAmStatuses.UnavailableKind(NameAmStatuses.Classify(response.StatusCode));
            if (unsettled is { } kind)
            {
                throw new NameAmUnavailableException(kind, (int)response.StatusCode);
            }

            var bytes = await _http.ReadBoundedAsync(response, NameAmLimits.MaxResponseBytes, Remaining(started), ct);
            return new NameAmReply(response.StatusCode, Encoding.UTF8.GetString(bytes));
        }
        catch (PluginHttpException exception)
        {
            throw Translate(exception);
        }
    }

    /// <summary>Works out how much of the deadline of the call is left.</summary>
    /// <param name="started">The timestamp of the clock when the call began.</param>
    /// <returns>The time left, never less than one tick, so a spent deadline fails the next step as a timeout.</returns>
    private TimeSpan Remaining(long started)
    {
        var left = _deadline - _time.GetElapsedTime(started);
        return left > TimeSpan.Zero ? left : TimeSpan.FromTicks(1);
    }

    /// <summary>Maps the fault of the SDK's HTTP helper to the plugin's own error, in this one place.</summary>
    /// <param name="exception">The fault; its message has no address, query or header.</param>
    /// <returns>The exception to throw, without the fault as its cause.</returns>
    private static Exception Translate(PluginHttpException exception)
    {
        return exception.Fault switch
        {
            PluginHttpFault.TooLarge => new NameAmUnexpectedReplyException(NameAmUnexpectedKind.TooLarge),
            PluginHttpFault.UnexpectedHost => new NameAmUnexpectedReplyException(NameAmUnexpectedKind.WrongHost),
            PluginHttpFault.TimedOut => new NameAmUnavailableException(NameAmUnavailableKind.Timeout),
            _ => new NameAmUnavailableException(NameAmUnavailableKind.Unreachable),
        };
    }

    /// <summary>Builds the request of a call.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="address">The absolute address.</param>
    /// <param name="json">The body, or <see langword="null"/>.</param>
    /// <param name="token">The access token, or <see langword="null"/>.</param>
    /// <returns>The request, which the caller disposes.</returns>
    private static HttpRequestMessage Build(HttpMethod method, Uri address, string? json, string? token)
    {
        var request = new HttpRequestMessage(method, address);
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
}
