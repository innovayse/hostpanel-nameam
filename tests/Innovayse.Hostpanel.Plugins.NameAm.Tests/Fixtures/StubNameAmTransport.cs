using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>
/// The host's transport as the plugin sees it: a client with no base address, here backed by the stand-in Name.am.
/// </summary>
public sealed class StubNameAmTransport : IPanelTransport
{
    /// <summary>The stand-in Name.am every client sends to.</summary>
    private readonly StubNameAmServer _server;

    /// <summary>Initializes a new instance of the <see cref="StubNameAmTransport"/> class.</summary>
    /// <param name="server">The stand-in Name.am every client sends to.</param>
    public StubNameAmTransport(StubNameAmServer server)
    {
        _server = server;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        return new HttpClient(_server, disposeHandler: false);
    }
}
