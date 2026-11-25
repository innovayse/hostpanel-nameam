using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// An API key as the credential, against the stand-in Name.am: it is the bearer of every request as it stands, so no
/// sign in is made and no token is kept, and a key Name.am rejects is the answer.
/// </summary>
public sealed class NameAmApiKeyTests
{
    /// <summary>The path of the sign in.</summary>
    private const string LoginPath = "/auth/login";

    /// <summary>The path of the profile of the account.</summary>
    private const string UserPath = "/client/user";

    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>Builds a harness whose account holds the sample domain.</summary>
    /// <returns>The harness.</returns>
    private static NameAmHarness HarnessWithDomain()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);
        return harness;
    }

    /// <summary>Builds the sample domain as the account of an API key sees it.</summary>
    /// <param name="key">The API key.</param>
    /// <returns>The context.</returns>
    private static RegistrarDomainContext DomainOf(string key)
    {
        var connection = new RegistrarConnection(null, key, NameAmSamples.ApiUrl, null, false);
        return new RegistrarDomainContext(connection, NameAmSamples.Domain);
    }

    /// <summary>
    /// An operation with an API key sends the key as the bearer of every request, makes no sign in and keeps no token.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Operation_SendsTheKeyAsTheBearer_WithoutASignInOrAKeptToken()
    {
        var harness = HarnessWithDomain();
        var context = DomainOf(StubNameAmServer.ApiKey);

        var result = await harness.Plugin.CheckDomainActiveAsync(context, Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Should().NotBeEmpty();
        harness.Server.Requests.Should().NotContain(request => request.Path == LoginPath);
        var expected = $"Bearer {StubNameAmServer.ApiKey}";
        harness.Server.Requests.Should().OnlyContain(request => request.Authorization == expected);
        var kept = await harness.Store.ListKeysAsync(string.Empty, 10, Ct);
        kept.Should().BeEmpty();
    }

    /// <summary>An e-mail saved beside a key is ignored: the key alone is the account.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Operation_IgnoresAnEmailSavedBesideTheKey()
    {
        var harness = HarnessWithDomain();
        var connection = new RegistrarConnection(
            "someone@example.test",
            StubNameAmServer.ApiKey,
            NameAmSamples.ApiUrl,
            null,
            false);

        var result = await harness.Plugin.SetRegistrarLockAsync(
            new RegistrarFlagContext(connection, NameAmSamples.Domain, true),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Should().NotContain(request => request.Path == LoginPath);
    }

    /// <summary>
    /// A key Name.am rejects is refused as access denied after one request: there is nothing to sign in with, so the
    /// request is not repeated.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RejectedKey_IsAccessDenied_AfterOneRequest()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.SetRegistrarLockAsync(
            new RegistrarFlagContext(
                new RegistrarConnection(null, "nk_live_wrong", NameAmSamples.ApiUrl, null, false),
                NameAmSamples.Domain,
                true),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().ContainSingle();
        harness.Server.Requests.Should().NotContain(request => request.Path == LoginPath);
    }

    /// <summary>
    /// A key Name.am rejects is refused as access denied on a read too, after one request, and nothing throws.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RejectedKey_OnARead_IsAccessDenied_AfterOneRequest()
    {
        var harness = HarnessWithDomain();

        var result = await harness.Plugin.CheckDomainActiveAsync(DomainOf("nk_live_wrong"), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        harness.Server.Requests.Should().ContainSingle();
    }

    /// <summary>The connection test of a key reads the profile of the account and makes no sign in.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_OfAKey_ReadsTheProfileOnly()
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(NameAmSamples.ApiKeyConnection()),
            Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        var request = harness.Server.Requests.Should().ContainSingle().Which;
        request.Method.Should().Be("GET");
        request.Path.Should().Be(UserPath);
        request.Authorization.Should().Be($"Bearer {StubNameAmServer.ApiKey}");
    }

    /// <summary>A key Name.am rejects fails authentication in the connection test.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_OfARejectedKey_FailsAuthentication()
    {
        var harness = new NameAmHarness();
        var connection = new RegistrarConnection(null, "nk_live_wrong", NameAmSamples.ApiUrl, null, false);

        var result = await harness.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(connection), Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
        harness.Server.Requests.Should().ContainSingle();
    }

    /// <summary>
    /// A server that is down, errors or answers a page that is not its API is unreachable for a key too, and the test
    /// does not throw.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_OfAKey_WhenNameAmIsNotTheApi_IsUnreachable()
    {
        StubReply[] replies = [StubReply.Down(), StubReply.Json(HttpStatusCode.BadGateway, "{}")];
        foreach (var reply in replies)
        {
            var harness = new NameAmHarness();
            harness.Server.Script(HttpMethod.Get, UserPath, reply);

            var result = await harness.Plugin.TestConnectionAsync(
                new RegistrarTestConnectionContext(NameAmSamples.ApiKeyConnection()),
                Ct);

            result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <summary>A key is sent only to an https address, like a password.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_OfAKeyForAnUnsafeAddress_IsNotConfigured_AndSendsNothing()
    {
        var harness = new NameAmHarness();
        var connection = new RegistrarConnection(null, StubNameAmServer.ApiKey, "http://api.name.am.test", null, false);

        var result = await harness.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(connection), Ct);

        result.Outcome.Should().Be(PanelConnectionOutcome.NotConfigured);
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>
    /// The key never appears in a result, a context or the log, whether the call is accepted, rejected or fails.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Key_NeverAppearsInAResultOrTheLog()
    {
        var harness = HarnessWithDomain();
        var context = DomainOf(StubNameAmServer.ApiKey);
        var rejected = DomainOf("nk_live_wrong-key-1");

        var accepted = await harness.Plugin.CheckDomainActiveAsync(context, Ct);
        var refused = await harness.Plugin.CheckDomainActiveAsync(rejected, Ct);
        var tested = await harness.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(rejected.Connection), Ct);

        object[] printed = [context, rejected, accepted, refused, tested];
        foreach (var value in printed)
        {
            RegistrarContract.AssertHidesSecrets(value, StubNameAmServer.ApiKey, "nk_live_wrong-key-1");
        }

        harness.Log.Messages.Should().NotBeEmpty();
        harness.Log.Messages.Should().NotContain(message => message.Contains("nk_live_"));
    }
}
