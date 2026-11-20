using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The access token of Name.am is kept in the plugin data store of the host: an operation resumes on the token the last
/// one obtained, a token Name.am rejects is replaced once, and the connection test always signs in.
/// </summary>
public sealed class NameAmTokenTests
{
    /// <summary>The prefix of the keys the token store writes.</summary>
    private const string KeyPrefix = "nameam:token:";

    /// <summary>A token Name.am no longer accepts. Invented.</summary>
    private const string StaleToken = "stale-token-2208";

    /// <summary>Builds a harness whose account holds the sample domain.</summary>
    /// <returns>The harness.</returns>
    private static NameAmHarness HarnessWithDomain()
    {
        var harness = new NameAmHarness();
        harness.Server.AddDomain(NameAmSamples.DomainName);
        return harness;
    }

    /// <summary>Finds the one key the token store wrote.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The key.</returns>
    private static async Task<string> TokenKeyAsync(NameAmHarness harness)
    {
        var keys = await harness.Store.ListKeysAsync(KeyPrefix, PluginStoreLimits.MaxListLimit, CancellationToken.None);
        return keys.Should().ContainSingle().Which;
    }

    /// <summary>Counts the sign ins the stand-in received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The number of requests to the sign in.</returns>
    private static int SignIns(NameAmHarness harness)
    {
        return harness.Server.Requests.Count(request => request.Path == "/auth/login");
    }

    /// <summary>Asks whether the sample name is available, which is one authorised read.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The result.</returns>
    private static Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>>
        CheckAsync(NameAmHarness harness)
    {
        var context = new RegistrarAvailabilityContext(NameAmSamples.Connection(), NameAmSamples.DomainName);
        return harness.Plugin.CheckAvailabilityAsync(context, CancellationToken.None);
    }

    /// <summary>The first operation signs in and keeps the token it got in the plugin data store.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task FirstOperation_KeepsTheTokenInThePluginStore()
    {
        var harness = new NameAmHarness();

        await CheckAsync(harness);

        var stored = await harness.Store.GetAsync(await TokenKeyAsync(harness), CancellationToken.None);
        stored.Should().Be(StubNameAmServer.Token);
        SignIns(harness).Should().Be(1);
    }

    /// <summary>The next operation resumes on the kept token and does not sign in again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NextOperation_ReusesTheKeptToken()
    {
        var harness = new NameAmHarness();
        await CheckAsync(harness);

        await CheckAsync(harness);

        SignIns(harness).Should().Be(1);
        harness.Server.Requests.Last().Authorization.Should().Be($"Bearer {StubNameAmServer.Token}");
    }

    /// <summary>
    /// A token left in the store by an earlier process is used as it is, so a restart or a second instance of the host
    /// does not sign in again.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TokenLeftByAnotherInstance_IsUsedWithoutASignIn()
    {
        var first = new NameAmHarness();
        await CheckAsync(first);
        var second = new NameAmHarness();
        await second.Store.SetAsync(await TokenKeyAsync(first), StubNameAmServer.Token, CancellationToken.None);

        var result = await CheckAsync(second);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        SignIns(second).Should().Be(0);
    }

    /// <summary>
    /// A kept token Name.am rejects is replaced by one sign in, the request is sent again once, and the new token is
    /// kept.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RejectedToken_IsReplacedOnce_AndTheRequestRepeated()
    {
        var harness = HarnessWithDomain();
        await CheckAsync(harness);
        var key = await TokenKeyAsync(harness);
        await harness.Store.SetAsync(key, StaleToken, CancellationToken.None);

        var result = await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Skip(2).Select(request => request.Path).Should()
            .Equal("/client/domains", "/auth/login", "/client/domains");
        harness.Server.Requests[2].Authorization.Should().Be($"Bearer {StaleToken}");
        harness.Server.Requests[4].Authorization.Should().Be($"Bearer {StubNameAmServer.Token}");
        (await harness.Store.GetAsync(key, CancellationToken.None)).Should().Be(StubNameAmServer.Token);
    }

    /// <summary>
    /// A change is applied once when the kept token is rejected: Name.am turned the first attempt away before it looked
    /// at it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RejectedToken_OnAChange_AppliesItOnce()
    {
        var harness = HarnessWithDomain();
        await CheckAsync(harness);
        await harness.Store.SetAsync(await TokenKeyAsync(harness), StaleToken, CancellationToken.None);

        var result = await harness.Plugin.SetRegistrarLockAsync(NameAmSamples.Flag(false), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Find(NameAmSamples.DomainName).Present().TransferLock.Should().BeFalse();
        harness.Server.Requests.Count(request => request.Method == "PUT").Should().Be(2);
        SignIns(harness).Should().Be(2);
    }

    /// <summary>
    /// When another operation has already replaced the rejected token, its token is used and no second sign in is made.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TokenAnotherOperationAlreadyReplaced_IsUsedWithoutASignIn()
    {
        var harness = HarnessWithDomain();
        var connection = new NameAmConnection(
            StubNameAmServer.Email,
            StubNameAmServer.Password,
            NameAmSamples.ApiUrl,
            false);
        var tokens = new NameAmPluginTokenStore(harness.Store);
        await tokens.SaveAsync(connection, StaleToken, CancellationToken.None);
        var http = new NameAmHttp(new StubNameAmTransport(harness.Server), NameAmLimits.ResponseDeadline, TimeProvider.System);
        var api = new NameAmApiClient(http, new TypedLogger(harness.Log), tokens);
        var session = (await api.OpenSessionAsync(connection, CancellationToken.None)).Present();
        await tokens.SaveAsync(connection, StubNameAmServer.Token, CancellationToken.None);

        var name = NameAmDomainName.Parse(NameAmSamples.DomainName).Present();
        var found = await session.FindDomainAsync(name, CancellationToken.None);

        found.Should().NotBeNull();
        SignIns(harness).Should().Be(0);
    }

    /// <summary>
    /// Two operations that find the token rejected at the same moment both succeed: Name.am accepts every token it
    /// issued, so the sign ins are not serialised, and the last token saved is the one kept. This is the behaviour the
    /// README states, pinned so a change to it is deliberate.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TwoOperationsOnARejectedToken_BothSucceed_AndOneTokenIsKept()
    {
        var harness = HarnessWithDomain();
        await CheckAsync(harness);
        await harness.Store.SetAsync(await TokenKeyAsync(harness), StaleToken, CancellationToken.None);

        var results = await Task.WhenAll(CheckAsync(harness), CheckAsync(harness));

        results.Should().OnlyContain(result => result.Outcome == PanelOperationOutcome.Succeeded);
        SignIns(harness).Should().BeInRange(2, 3);
        (await harness.Store.GetAsync(await TokenKeyAsync(harness), CancellationToken.None))
            .Should().Be(StubNameAmServer.Token);
    }

    /// <summary>
    /// When Name.am rejects the account too, the first answer stands (a refusal of the right to change), and the dead
    /// token is dropped so the next operation signs in from the start.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RejectedToken_AndRejectedAccount_IsRefused_AndTheTokenDropped()
    {
        var harness = HarnessWithDomain();
        var wrong = NameAmSamples.Account(StubNameAmServer.Email, "wrong");
        await new NameAmPluginTokenStore(harness.Store).SaveAsync(
            new NameAmConnection(StubNameAmServer.Email, "wrong", NameAmSamples.ApiUrl, false),
            StaleToken,
            CancellationToken.None);
        var context = new RegistrarFlagContext(wrong, NameAmSamples.Domain, true);

        var result = await harness.Plugin.SetRegistrarLockAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        (await harness.Store.ListKeysAsync(KeyPrefix, PluginStoreLimits.MaxListLimit, CancellationToken.None))
            .Should().BeEmpty();
    }

    /// <summary>The connection test signs in whatever token is kept, and keeps the token it got.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_AlwaysSignsIn()
    {
        var harness = new NameAmHarness();
        await CheckAsync(harness);

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(NameAmSamples.Connection()),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        SignIns(harness).Should().Be(2);
        (await harness.Store.GetAsync(await TokenKeyAsync(harness), CancellationToken.None))
            .Should().Be(StubNameAmServer.Token);
    }

    /// <summary>
    /// A connection test Name.am rejects drops the kept token, so a changed password is not hidden behind a token that
    /// still works.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConnectionTest_OfARejectedAccount_DropsTheKeptToken()
    {
        var harness = new NameAmHarness();
        var wrong = NameAmSamples.Account(StubNameAmServer.Email, "wrong");
        await new NameAmPluginTokenStore(harness.Store).SaveAsync(
            new NameAmConnection(StubNameAmServer.Email, "wrong", NameAmSamples.ApiUrl, false),
            StubNameAmServer.Token,
            CancellationToken.None);

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(wrong),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
        (await harness.Store.ListKeysAsync(KeyPrefix, PluginStoreLimits.MaxListLimit, CancellationToken.None))
            .Should().BeEmpty();
    }

    /// <summary>The token is never written to a log line.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Token_NeverReachesTheLog()
    {
        var harness = HarnessWithDomain();
        await CheckAsync(harness);
        await harness.Store.SetAsync(await TokenKeyAsync(harness), StaleToken, CancellationToken.None);
        await harness.Plugin.CheckDomainActiveAsync(NameAmSamples.DomainContext(), CancellationToken.None);

        var logged = string.Join(Environment.NewLine, harness.Log.Messages);
        logged.Should().NotContain(StubNameAmServer.Token).And.NotContain(StaleToken);
    }

    /// <summary>
    /// A domain the host stored before the move works whatever reference it holds: the plugin addresses a domain by
    /// its name only, as the host's own provider did, so a reference an older row carries is never read.
    /// </summary>
    /// <param name="registrarRef">The reference the host sends back for the domain.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(NameAmSamples.DomainName)]
    [InlineData("")]
    [InlineData("a reference of another shape")]
    public async Task StoredDomain_WorksWhateverItsReference(string registrarRef)
    {
        var harness = HarnessWithDomain();
        var domain = new RegistrarDomain(NameAmSamples.DomainName, registrarRef);

        var result = await harness.Plugin.SetRegistrarLockAsync(
            new RegistrarFlagContext(NameAmSamples.Connection(), domain, true),
            CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Single(request => request.Method == "PUT").Path
            .Should().Be($"/client/domains/{NameAmSamples.DomainName}");
    }
}
