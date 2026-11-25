using Innovayse.Hostpanel.Plugins.NameAm.Application;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// The real plugin wired to the real Name.am client, with the host's transport replaced by the stand-in Name.am or a
/// handler a test scripts: the only thing faked is the HTTP boundary. It also holds the recorded log so a test can
/// prove what never reaches it, and the clock the deadline of a call runs on.
/// </summary>
public sealed class NameAmHarness
{
    /// <summary>Initializes a new instance of the <see cref="NameAmHarness"/> class over the stand-in.</summary>
    public NameAmHarness()
        : this(null, new Dictionary<string, string?>())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="NameAmHarness"/> class.</summary>
    /// <param name="handler">The handler the transport sends to, or <see langword="null"/> for the stand-in.</param>
    /// <param name="settings">The configuration the host would give the plugin, by its full key.</param>
    private NameAmHarness(HttpMessageHandler? handler, IReadOnlyDictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Plugin = new NameAmRegistrarPlugin(
            configuration,
            new TypedLogger(Log),
            new StubNameAmTransport(handler ?? Server),
            Store,
            NameAmLimits.ResponseDeadline,
            Time);
    }

    /// <summary>
    /// Gets the stand-in Name.am: arrange the account's domains, script its failures and read the requests it received.
    /// </summary>
    public StubNameAmServer Server { get; } = new();

    /// <summary>
    /// Gets the plugin data store of the host the plugin keeps its access token in; a test reads it to see what was kept
    /// and writes it to play a token left by an earlier run.
    /// </summary>
    public InMemoryPluginStore Store { get; } = new();

    /// <summary>Gets the clock of the call deadline; a test that never moves it never times out.</summary>
    public FakeTimeProvider Time { get; } = new();

    /// <summary>Gets the log the plugin wrote.</summary>
    public CapturingLogger Log { get; } = new();

    /// <summary>Gets the plugin under test.</summary>
    public NameAmRegistrarPlugin Plugin { get; }

    /// <summary>Builds a harness whose transport sends to a handler a test scripts, not to the stand-in.</summary>
    /// <param name="handler">The handler the transport sends to.</param>
    /// <returns>The harness.</returns>
    public static NameAmHarness Over(HttpMessageHandler handler)
    {
        return new NameAmHarness(handler, new Dictionary<string, string?>());
    }

    /// <summary>
    /// Builds a harness over the stand-in whose configuration holds the settings an administrator saved, as the host
    /// gives them to the plugin, so a status check reads them.
    /// </summary>
    /// <param name="email">The saved account e-mail, or <see langword="null"/> when none is saved.</param>
    /// <param name="credential">The saved API key or password, or <see langword="null"/> when none is saved.</param>
    /// <param name="apiUrl">The saved address of the API, or <see langword="null"/> when none is saved.</param>
    /// <returns>The harness.</returns>
    public static NameAmHarness Saved(string? email, string? credential, string? apiUrl)
    {
        var settings = new Dictionary<string, string?>
        {
            ["integration:nameam:email"] = email,
            ["integration:nameam:password"] = credential,
            ["integration:nameam:api_url"] = apiUrl,
        };
        return new NameAmHarness(null, settings);
    }
}
