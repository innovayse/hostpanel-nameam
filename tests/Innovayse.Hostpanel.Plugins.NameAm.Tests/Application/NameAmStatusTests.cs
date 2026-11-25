using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.NameAm.Application;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// The status the Integrations page shows (<see cref="IPluginStatus"/>): the connection test run with the saved
/// settings, worded without a credential, an account or a word of Name.am.
/// </summary>
public sealed class NameAmStatusTests
{
    /// <summary>The cancellation token every call of these tests uses.</summary>
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>The plugin reports its status to the host.</summary>
    [Fact]
    public void Plugin_ImplementsThePluginStatusContract()
    {
        typeof(IPluginStatus).IsAssignableFrom(typeof(NameAmRegistrarPlugin)).Should().BeTrue();
    }

    /// <summary>An API key Name.am accepts is healthy, and the report says a key was used.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ApiKeyNameAmAccepts_IsHealthy()
    {
        var harness = NameAmHarness.Saved(null, StubNameAmServer.ApiKey, NameAmSamples.ApiUrl);

        var report = await harness.Plugin.GetStatusAsync(Ct);

        report.Should().Be(new PluginStatusReport(PluginHealth.Healthy, NameAmStatusReports.ConnectedWithApiKey));
    }

    /// <summary>An e-mail and a password Name.am accepts are healthy, and the report says a password was used.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PasswordNameAmAccepts_IsHealthy()
    {
        var harness = NameAmHarness.Saved(StubNameAmServer.Email, StubNameAmServer.Password, NameAmSamples.ApiUrl);

        var report = await harness.Plugin.GetStatusAsync(Ct);

        report.Should().Be(new PluginStatusReport(PluginHealth.Healthy, NameAmStatusReports.ConnectedWithPassword));
    }

    /// <summary>An empty address is the public API, so a saved account without an address is still tested.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AccountWithoutAnAddress_IsTestedAgainstThePublicApi()
    {
        var harness = NameAmHarness.Saved(StubNameAmServer.Email, StubNameAmServer.Password, null);

        var report = await harness.Plugin.GetStatusAsync(Ct);

        report.Health.Should().Be(PluginHealth.Healthy);
        harness.Server.Requests.Should().OnlyContain(request => request.Url.StartsWith("https://api.name.am/"));
    }

    /// <summary>
    /// Settings that are not saved, a password without an e-mail and an address that is not https are unavailable as
    /// not configured, and nothing is sent.
    /// </summary>
    /// <param name="email">The saved e-mail.</param>
    /// <param name="credential">The saved key or password.</param>
    /// <param name="address">The saved address.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, "secret", null)]
    [InlineData("reseller@example.test", " ", null)]
    [InlineData("reseller@example.test", "secret", "http://api.name.am.test")]
    [InlineData(null, "nk_live_abc", "http://api.name.am.test")]
    public async Task SettingsThatCannotBeUsed_AreUnavailableAsNotConfigured(
        string? email,
        string? credential,
        string? address)
    {
        var harness = NameAmHarness.Saved(email, credential, address);

        var report = await harness.Plugin.GetStatusAsync(Ct);

        report.Should().Be(new PluginStatusReport(PluginHealth.Unavailable, NameAmStatusReports.NotConfigured));
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A password and a key that Name.am rejects are unavailable as refused.</summary>
    /// <param name="email">The saved e-mail.</param>
    /// <param name="credential">The saved key or password.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("reseller@example.test", "wrong-password")]
    [InlineData(null, "nk_live_wrong")]
    public async Task CredentialNameAmRejects_IsUnavailableAsRefused(string? email, string credential)
    {
        var harness = NameAmHarness.Saved(email, credential, NameAmSamples.ApiUrl);

        var report = await harness.Plugin.GetStatusAsync(Ct);

        report.Should().Be(new PluginStatusReport(PluginHealth.Unavailable, NameAmStatusReports.AccessDenied));
    }

    /// <summary>A Name.am that cannot be reached is unavailable as unreachable, and the check does not throw.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NameAmThatIsDown_IsUnavailableAsUnreachable()
    {
        var harness = NameAmHarness.Saved(StubNameAmServer.Email, StubNameAmServer.Password, NameAmSamples.ApiUrl);
        harness.Server.Script(HttpMethod.Post, "/auth/login", StubReply.Down());

        var report = await harness.Plugin.GetStatusAsync(Ct);

        report.Should().Be(new PluginStatusReport(PluginHealth.Unavailable, NameAmStatusReports.Unreachable));
    }

    /// <summary>The report never carries the key, the password or the account.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Report_NeverCarriesACredentialOrTheAccount()
    {
        var withKey = NameAmHarness.Saved(null, StubNameAmServer.ApiKey, NameAmSamples.ApiUrl);
        var withPassword = NameAmHarness.Saved(StubNameAmServer.Email, StubNameAmServer.Password, NameAmSamples.ApiUrl);
        var rejected = NameAmHarness.Saved(StubNameAmServer.Email, "wrong-password-3", NameAmSamples.ApiUrl);

        var reports = new[]
        {
            await withKey.Plugin.GetStatusAsync(Ct),
            await withPassword.Plugin.GetStatusAsync(Ct),
            await rejected.Plugin.GetStatusAsync(Ct),
        };

        foreach (var report in reports)
        {
            report.Detail.Present().Should()
                .NotContain(StubNameAmServer.ApiKey)
                .And.NotContain(StubNameAmServer.Password)
                .And.NotContain("wrong-password-3")
                .And.NotContain(StubNameAmServer.Email);
        }
    }
}
