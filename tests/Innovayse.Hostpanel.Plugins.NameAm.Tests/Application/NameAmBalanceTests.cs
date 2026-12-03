using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The balance of the account, against the stand-in Name.am: it is read from the profile of the account, with the
/// currency of the account, and is never guessed when the profile does not state it.
/// </summary>
public sealed class NameAmBalanceTests
{
    /// <summary>The path of the profile of the account.</summary>
    private const string UserPath = "/client/user";

    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>Builds the balance read of the sample account.</summary>
    /// <returns>The context.</returns>
    private static RegistrarBalanceContext Read()
    {
        return new RegistrarBalanceContext(NameAmSamples.Connection());
    }

    /// <summary>The balance and the currency of the profile are answered, from one read of the profile.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetBalance_AnswersTheBalanceAndTheCurrencyOfTheProfile()
    {
        var harness = new NameAmHarness();
        harness.Server.Balance = 1250.5m;
        harness.Server.Currency = "usd";

        var result = await harness.Plugin.GetBalanceAsync(Read(), Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value.Present().Should().Be(new RegistrarBalance("USD", 1250.5m));
        harness.Server.Requests.Count(request => request.Path == UserPath).Should().Be(1);
    }

    /// <summary>An API key reads the balance as the bearer, with no sign in.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetBalance_WithAnApiKey_MakesNoSignIn()
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.GetBalanceAsync(
            new RegistrarBalanceContext(NameAmSamples.ApiKeyConnection()),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        harness.Server.Requests.Should().NotContain(request => request.Path == "/auth/login");
    }

    /// <summary>A balance or a currency the profile does not state is never guessed: the call throws.</summary>
    /// <param name="hasBalance">Whether the profile states a balance.</param>
    /// <param name="currency">The currency the profile states, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(false, "AMD")]
    [InlineData(true, null)]
    [InlineData(true, "")]
    [InlineData(true, "AM")]
    [InlineData(true, "12D")]
    public async Task GetBalance_WithoutAReadableBalance_Throws(bool hasBalance, string? currency)
    {
        var harness = new NameAmHarness();
        harness.Server.Balance = hasBalance ? 10m : null;
        harness.Server.Currency = currency;

        var act = () => harness.Plugin.GetBalanceAsync(Read(), Ct);

        var thrown = await act.Should().ThrowAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.UnreadableBalance);
    }

    /// <summary>A negative balance is not reported as money the account can spend: the call throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetBalance_OfANegativeBalance_Throws()
    {
        var harness = new NameAmHarness();
        harness.Server.Balance = -1m;

        var act = () => harness.Plugin.GetBalanceAsync(Read(), Ct);

        var thrown = await act.Should().ThrowAsync<NameAmUnexpectedReplyException>();
        thrown.Which.Kind.Should().Be(NameAmUnexpectedKind.UnreadableBalance);
    }

    /// <summary>A key Name.am rejects is refused as access denied, and nothing throws.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetBalance_WithARejectedKey_IsAccessDenied()
    {
        var harness = new NameAmHarness();

        var result = await harness.Plugin.GetBalanceAsync(
            new RegistrarBalanceContext(new RegistrarConnection(null, "nk_live_wrong", NameAmSamples.ApiUrl, null, false)),
            Ct);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>A server error settles nothing, so the call throws and the host retries.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetBalance_OnAServerError_Throws()
    {
        var harness = new NameAmHarness();
        harness.Server.Script(HttpMethod.Get, UserPath, StubReply.Json(HttpStatusCode.InternalServerError, "{}"));

        var act = () => harness.Plugin.GetBalanceAsync(Read(), Ct);

        await act.Should().ThrowAsync<NameAmUnexpectedReplyException>();
    }
}
