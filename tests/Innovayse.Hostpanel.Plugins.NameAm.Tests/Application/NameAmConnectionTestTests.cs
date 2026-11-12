using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The connection test: it signs in and nothing else, and unlike every other operation it answers instead of throwing
/// when Name.am cannot be reached.
/// </summary>
public sealed class NameAmConnectionTestTests
{
    /// <summary>Runs the connection test for an account.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="connection">The account.</param>
    /// <returns>The result.</returns>
    private static Task<PanelConnectionTestResult> TestAsync(NameAmHarness harness, RegistrarConnection connection)
    {
        var context = new RegistrarTestConnectionContext(connection);
        return harness.Plugin.TestConnectionAsync(context, CancellationToken.None);
    }

    /// <summary>An account Name.am accepts is connected, and only the sign in is sent.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AcceptedAccount_IsConnected()
    {
        var harness = new NameAmHarness();

        var result = await TestAsync(harness, NameAmSamples.Connection());

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.Version.Should().BeNull();
        result.AccountCount.Should().BeNull();
        harness.Server.Requests.Should().ContainSingle().Which.Path.Should().Be("/auth/login");
    }

    /// <summary>
    /// The sign in sends the account in the body and the empty second factor field, never in the address.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SignIn_SendsTheAccountInTheBodyOnly()
    {
        var harness = new NameAmHarness();

        await TestAsync(harness, NameAmSamples.Connection());

        var request = harness.Server.Requests.Single();
        request.Method.Should().Be("POST");
        request.Url.Should().NotContain(StubNameAmServer.Password).And.NotContain("reseller");
        ((string?)request.Json.Present()["email"]).Should().Be(StubNameAmServer.Email);
        ((string?)request.Json.Present()["token"]).Should().BeEmpty();
    }

    /// <summary>
    /// An account that is not saved, or whose address is not https, is reported as not configured and nothing is sent.
    /// </summary>
    /// <param name="email">The e-mail, or <see langword="null"/>.</param>
    /// <param name="password">The password, or <see langword="null"/>.</param>
    /// <param name="address">The address.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null, null, NameAmSamples.ApiUrl)]
    [InlineData("reseller@example.test", " ", NameAmSamples.ApiUrl)]
    [InlineData("reseller@example.test", "secret", "http://api.name.am.test")]
    [InlineData("reseller@example.test", "secret", "https://user:pass@api.name.am.test")]
    public async Task IncompleteAccount_IsNotConfigured(string? email, string? password, string address)
    {
        var harness = new NameAmHarness();

        var result = await TestAsync(harness, NameAmSamples.Account(email, password, address));

        result.Outcome.Should().Be(PanelConnectionOutcome.NotConfigured);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// A password Name.am does not accept fails authentication, whether it answers 401 or an answer without a token.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RejectedAccount_FailsAuthentication()
    {
        var wrong = new NameAmHarness();
        var wrongResult = await TestAsync(wrong, NameAmSamples.Account(StubNameAmServer.Email, "wrong"));

        var tokenless = new NameAmHarness();
        tokenless.Server.Script(HttpMethod.Post, "/auth/login", StubReply.Ok("""{"message":"Invalid credentials"}"""));
        var tokenlessResult = await TestAsync(tokenless, NameAmSamples.Connection());

        wrongResult.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
        tokenlessResult.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
    }

    /// <summary>
    /// A server that is down, errors, or answers a page that is not its API is unreachable, and the test does not
    /// throw.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnreachableName_IsReportedAsUnreachable()
    {
        StubReply[] replies =
        [
            StubReply.Down(),
            StubReply.Json(HttpStatusCode.BadGateway, "{}"),
            StubReply.Html("<html>maintenance</html>"),
        ];
        foreach (var reply in replies)
        {
            var harness = new NameAmHarness();
            harness.Server.Script(HttpMethod.Post, "/auth/login", reply);

            var result = await TestAsync(harness, NameAmSamples.Connection());

            result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <summary>A test the caller cancels is cancelled, not reported as unreachable.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CancelledTest_Throws()
    {
        var harness = NameAmHarness.Over(ScriptedHandler.Silent());
        using var source = new CancellationTokenSource();
        var context = new RegistrarTestConnectionContext(NameAmSamples.Connection());
        var pending = harness.Plugin.TestConnectionAsync(context, source.Token);

        await source.CancelAsync();
        var act = () => pending;

        await act.Should().ThrowExactlyAsync<TaskCanceledException>();
    }

    /// <summary>A sign in that does not answer before the deadline is reported as unreachable.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SignInPastTheDeadline_IsReportedAsUnreachable()
    {
        var harness = NameAmHarness.Over(ScriptedHandler.Silent());
        var pending = TestAsync(harness, NameAmSamples.Connection());

        harness.Time.Advance(NameAmLimits.ResponseDeadline);
        var result = await pending;

        result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
        harness.Log.Messages.Should().Contain(line => line.Contains(nameof(NameAmUnavailableException)));
    }

    /// <summary>
    /// A fault of the plugin itself is not reported as an unreachable Name.am: only the typed failures of the transport
    /// and of the answer are.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AFaultOfThePlugin_IsNotReportedAsUnreachable()
    {
        var fault = new FormatException("not a transport fault");
        var harness = NameAmHarness.Over(new ScriptedHandler((_, _) => throw fault));

        var act = () => TestAsync(harness, NameAmSamples.Connection());

        await act.Should().ThrowExactlyAsync<FormatException>();
    }

    /// <summary>
    /// The token Name.am issues is sent as a bearer token on every later request, without the scheme word it came with.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task IssuedToken_IsSentAsABearerToken()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);

        await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        harness.Server.Requests[0].Authorization.Should().BeNull();
        var expected = $"Bearer {StubNameAmServer.Token}";
        harness.Server.Requests.Skip(1).Should().OnlyContain(request => request.Authorization == expected);
    }
}
