using System.Net;
using System.Net.Mime;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Infrastructure;

/// <summary>
/// The one place a request leaves for Name.am: what a transport failure turns into, the deadline on an injected clock,
/// the size bound, the check of the address an answer came from, and the statuses that leave the result unknown.
/// </summary>
public sealed class NameAmHttpTests
{
    /// <summary>The address every request of these tests goes to.</summary>
    private const string Url = "https://api.name.am.test/client/domains";

    /// <summary>A host name that must never be repeated in an exception, a message or a log.</summary>
    private const string SecretHost = "internal-api.secret-host.example";

    /// <summary>How many bytes the reader takes from the answer at a time.</summary>
    private const int ChunkBytes = 8192;

    /// <summary>Builds the client over a handler.</summary>
    /// <param name="handler">The handler the transport sends to.</param>
    /// <param name="time">The clock the deadline runs on, or <see langword="null"/> for one never moved.</param>
    /// <returns>The client.</returns>
    private static NameAmHttp Http(HttpMessageHandler handler, FakeTimeProvider? time = null)
    {
        return new NameAmHttp(
            new StubNameAmTransport(handler),
            NameAmLimits.ResponseDeadline,
            time ?? new FakeTimeProvider());
    }

    /// <summary>Sends a read of the domain list.</summary>
    /// <param name="http">The client.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The task of the call.</returns>
    private static Task<NameAmReply> GetAsync(NameAmHttp http, CancellationToken ct = default)
    {
        return http.SendAsync(HttpMethod.Get, Url, null, null, ct);
    }

    /// <summary>
    /// A transport that fails with an exception naming the host becomes an unreachable failure that holds a fixed
    /// phrase: no host name, no inner exception, nothing of the cause.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheTransportFails_ThrowsUnreachableWithoutTheHostName()
    {
        var cause = new IOException($"{SecretHost} refused the connection");
        var failure = new HttpRequestException($"No route to {SecretHost}:443", cause);
        var handler = new ScriptedHandler((_, _) => throw failure);

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnavailableException>()).Which;
        thrown.Kind.Should().Be(NameAmUnavailableKind.Unreachable);
        thrown.Status.Should().BeNull();
        thrown.InnerException.Should().BeNull();
        thrown.Message.Should().Be("Name.am could not be reached.");
        thrown.ToString().Should().NotContain(SecretHost);
    }

    /// <summary>
    /// An answer that breaks off while its body is read is an <see cref="IOException"/> of the stream, and becomes the
    /// same fixed unreachable failure.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheBodyBreaksOff_ThrowsUnreachableWithoutTheHostName()
    {
        var handler = ScriptedHandler.Streaming(new FailingStream($"the stream from {SecretHost} was reset"));

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnavailableException>()).Which;
        thrown.Kind.Should().Be(NameAmUnavailableKind.Unreachable);
        thrown.InnerException.Should().BeNull();
        thrown.ToString().Should().NotContain(SecretHost);
    }

    /// <summary>
    /// A rate limit, a request timeout and a server error leave the result unknown, so each throws with its own kind
    /// and the status, and the body of the answer is neither read nor repeated.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="kind">The kind of failure the exception names.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, NameAmUnavailableKind.RateLimited)]
    [InlineData(HttpStatusCode.RequestTimeout, NameAmUnavailableKind.Timeout)]
    [InlineData(HttpStatusCode.InternalServerError, NameAmUnavailableKind.ServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable, NameAmUnavailableKind.ServerError)]
    public async Task SendAsync_WhenTheStatusSettlesNothing_ThrowsUnavailableWithTheStatus(
        HttpStatusCode status,
        NameAmUnavailableKind kind)
    {
        var handler = ScriptedHandler.Always(status, "secret-body-text");

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnavailableException>()).Which;
        thrown.Kind.Should().Be(kind);
        thrown.Status.Should().Be((int)status);
        thrown.Message.Should().NotContain("secret-body-text");
    }

    /// <summary>A call that does not answer before the deadline throws as a timeout, with no status.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenNothingAnswersBeforeTheDeadline_ThrowsTimeout()
    {
        var time = new FakeTimeProvider();
        var pending = GetAsync(Http(ScriptedHandler.Silent(), time));

        time.Advance(NameAmLimits.ResponseDeadline);
        var act = () => pending;

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnavailableException>()).Which;
        thrown.Kind.Should().Be(NameAmUnavailableKind.Timeout);
        thrown.Status.Should().BeNull();
    }

    /// <summary>The deadline also covers the body: a body that never arrives is cut off when the time is up.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheBodyStalls_ThrowsTimeoutAtTheDeadline()
    {
        var stalling = new StallingStream();
        var time = new FakeTimeProvider();
        var pending = GetAsync(Http(ScriptedHandler.Streaming(stalling), time));

        await stalling.ReadEntered;
        time.Advance(NameAmLimits.ResponseDeadline);
        var act = () => pending;

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnavailableException>()).Which;
        thrown.Kind.Should().Be(NameAmUnavailableKind.Timeout);
    }

    /// <summary>A clock that has not reached the deadline leaves the call waiting.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheClockIsShortOfTheDeadline_KeepsWaiting()
    {
        using var source = new CancellationTokenSource();
        var time = new FakeTimeProvider();
        var pending = GetAsync(Http(ScriptedHandler.Silent(), time), source.Token);

        time.Advance(NameAmLimits.ResponseDeadline - TimeSpan.FromSeconds(1));

        pending.IsCompleted.Should().BeFalse();
        await source.CancelAsync();
        var act = () => pending;
        await act.Should().ThrowExactlyAsync<TaskCanceledException>();
    }

    /// <summary>A caller that cancels gets a cancellation, never an unavailable Name.am.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheCallerCancels_ThrowsACancellation()
    {
        using var source = new CancellationTokenSource();
        var pending = GetAsync(Http(ScriptedHandler.Silent()), source.Token);

        await source.CancelAsync();
        var act = () => pending;

        await act.Should().ThrowExactlyAsync<TaskCanceledException>();
    }

    /// <summary>
    /// An answer that did not come from the host, the scheme and the port that were called, for example after a
    /// redirect, is not trusted, and the address it came from is not repeated.
    /// </summary>
    /// <param name="origin">The address the answer says it answers.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("https://other.example.test/client/domains")]
    [InlineData("http://api.name.am.test/client/domains")]
    [InlineData("https://api.name.am.test:8443/client/domains")]
    public async Task SendAsync_WhenTheAnswerCameFromAnotherAddress_Throws(string origin)
    {
        var handler = new ScriptedHandler((_, _) =>
        {
            var response = ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, origin);
            return Task.FromResult(response);
        });

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>()).Which;
        thrown.Kind.Should().Be(NameAmUnexpectedKind.WrongHost);
        thrown.Message.Should().NotContain("other.example.test");
    }

    /// <summary>An answer from another path of the same host, scheme and port is trusted.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheAnswerCameFromAnotherPathOfTheSameHost_IsRead()
    {
        var handler = new ScriptedHandler((_, _) =>
        {
            var response = ScriptedHandler.Reply(HttpStatusCode.OK, "{}");
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://API.name.am.test/moved");
            return Task.FromResult(response);
        });

        var reply = await GetAsync(Http(handler));

        reply.Status.Should().Be(HttpStatusCode.OK);
        reply.Body.Should().Be("{}");
    }

    /// <summary>
    /// An answer that announces more than the limit is refused from its header alone, without reading the body.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheLengthAnnouncedIsOverTheLimit_ThrowsWithoutReadingTheBody()
    {
        var stream = new FailingStream("the body must not be read");
        var content = new StreamContent(stream);
        content.Headers.ContentLength = NameAmLimits.MaxResponseBytes + 1L;
        var handler = new ScriptedHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = content,
        }));

        var act = () => GetAsync(Http(handler));

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>()).Which;
        thrown.Kind.Should().Be(NameAmUnexpectedKind.TooLarge);
        stream.WasRead.Should().BeFalse();
    }

    /// <summary>A body that never ends is not read to the end: the read stops at the limit.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_WhenTheBodyNeverEnds_StopsAtTheLimit()
    {
        var endless = new EndlessStream();

        var act = () => GetAsync(Http(ScriptedHandler.Streaming(endless)));

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>()).Which;
        thrown.Kind.Should().Be(NameAmUnexpectedKind.TooLarge);
        endless.BytesServed.Should().BeLessThanOrEqualTo(NameAmLimits.MaxResponseBytes + (long)ChunkBytes);
    }

    /// <summary>A body of exactly the limit is read whole, and one byte more is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_ReadsABodyAtTheLimit_AndRefusesOneByteMore()
    {
        var atLimit = ScriptedHandler.Always(HttpStatusCode.OK, new string('a', NameAmLimits.MaxResponseBytes));
        var overLimit = ScriptedHandler.Always(HttpStatusCode.OK, new string('a', NameAmLimits.MaxResponseBytes + 1));

        var reply = await GetAsync(Http(atLimit));
        var act = () => GetAsync(Http(overLimit));

        reply.Body.Should().HaveLength(NameAmLimits.MaxResponseBytes);
        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnexpectedReplyException>()).Which;
        thrown.Kind.Should().Be(NameAmUnexpectedKind.TooLarge);
    }

    /// <summary>The request carries the bearer token and a JSON body only when it has them.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SendAsync_SendsTheTokenAndTheBodyOnlyWhenGiven()
    {
        var seen = new List<(string? Authorization, string? MediaType)>();
        var handler = new ScriptedHandler((request, _) =>
        {
            seen.Add((request.Headers.Authorization?.ToString(), request.Content?.Headers.ContentType?.MediaType));
            return Task.FromResult(ScriptedHandler.Reply(HttpStatusCode.OK, "{}"));
        });
        var http = Http(handler);

        await http.SendAsync(HttpMethod.Post, Url, "{}", "token-1", CancellationToken.None);
        await http.SendAsync(HttpMethod.Get, Url, null, null, CancellationToken.None);

        seen.Should().Equal(("Bearer token-1", MediaTypeNames.Application.Json), ((string?)null, (string?)null));
    }

    /// <summary>
    /// The transport the plugin sends through does not follow a redirect, which is the rule of the SDK's contract, so
    /// a token is never sent on to the address an answer names.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Transport_RedirectAnswer_IsNotFollowed()
    {
        using var handler = new SocketsHttpHandler { AllowAutoRedirect = false };

        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(new StubNameAmTransport(handler).CreateClient);
    }
}
