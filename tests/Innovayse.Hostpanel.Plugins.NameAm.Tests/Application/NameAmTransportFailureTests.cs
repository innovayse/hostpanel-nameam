using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Application;

/// <summary>
/// A transport that fails with an exception that names the API host: the operation throws a fixed phrase, and neither
/// the exception nor the log repeats the host name, whatever operation was running.
/// </summary>
public sealed class NameAmTransportFailureTests
{
    /// <summary>A host name that must never appear in an exception, a message or a log line.</summary>
    private const string SecretHost = "internal-api.secret-host.example";

    /// <summary>Builds a harness whose transport fails the way an unreachable host does.</summary>
    /// <returns>The harness.</returns>
    private static NameAmHarness FailingHarness()
    {
        var cause = new IOException($"{SecretHost} closed the connection");
        var failure = new HttpRequestException($"Name or service not known ({SecretHost}:443)", cause);
        return NameAmHarness.Over(new ScriptedHandler((_, _) => throw failure));
    }

    /// <summary>The sign in of a registration fails with a fixed phrase that does not name the host.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Register_WhenTheTransportNamesTheHost_ThrowsAFixedPhrase()
    {
        var harness = FailingHarness();

        var act = () => harness.Plugin.RegisterAsync(NameAmSamples.Register(), CancellationToken.None);

        var thrown = (await act.Should().ThrowExactlyAsync<NameAmUnavailableException>()).Which;
        thrown.Kind.Should().Be(NameAmUnavailableKind.Unreachable);
        thrown.InnerException.Should().BeNull();
        thrown.ToString().Should().NotContain(SecretHost);
        harness.Log.Messages.Should().NotContain(line => line.Contains(SecretHost));
    }

    /// <summary>The connection test reports unreachable and neither returns nor logs the host name.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TestConnection_WhenTheTransportNamesTheHost_LogsOnlyTheTypeOfTheFailure()
    {
        var harness = FailingHarness();
        var context = new RegistrarTestConnectionContext(NameAmSamples.Connection());

        var result = await harness.Plugin.TestConnectionAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
        harness.Log.Messages.Should().Contain(line => line.Contains(nameof(NameAmUnavailableException)));
        harness.Log.Messages.Should().NotContain(line => line.Contains(SecretHost));
    }
}
