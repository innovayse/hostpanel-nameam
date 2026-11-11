using Innovayse.Hostpanel.Plugins.NameAm.Application;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// The real plugin wired to the real Name.am client, with the host's transport replaced by the stand-in Name.am: the
/// only thing faked is the HTTP boundary. It also holds the recorded log so a test can prove what never reaches it.
/// </summary>
public sealed class NameAmHarness
{
    /// <summary>Initializes a new instance of the <see cref="NameAmHarness"/> class.</summary>
    public NameAmHarness()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        Plugin = new NameAmRegistrarPlugin(configuration, new TypedLogger(Log), new StubNameAmTransport(Server));
    }

    /// <summary>
    /// Gets the stand-in Name.am: arrange the account's domains, script its failures and read the requests it received.
    /// </summary>
    public StubNameAmServer Server { get; } = new();

    /// <summary>Gets the log the plugin wrote.</summary>
    public CapturingLogger Log { get; } = new();

    /// <summary>Gets the plugin under test.</summary>
    public NameAmRegistrarPlugin Plugin { get; }
}
