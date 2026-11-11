using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;

/// <summary>
/// The sign in to Name.am over the host's transport. Name.am issues a token for the account; the plugin keeps none
/// between calls, so each operation signs in once and its session carries the token for that operation only.
/// </summary>
/// <remarks>
/// Logs carry the name of the call and the status number only:
/// addresses, bodies, accounts and domains are never written.
/// </remarks>
internal sealed class NameAmApiClient : INameAmApi
{
    /// <summary>The host's transport; it hands out a fresh client for each call.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NameAmApiClient"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="logger">Structured logger.</param>
    public NameAmApiClient(IPanelTransport transport, ILogger logger)
    {
        _transport = transport;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<INameAmSession?> SignInAsync(NameAmConnection connection, CancellationToken ct)
    {
        var json = NameAmJson.Write(new NameAmLoginWire(connection.Email, connection.Password, string.Empty));
        var url = NameAmEndpoints.Url(connection, NameAmEndpoints.Login);
        var reply = await NameAmHttp.SendAsync(_transport, HttpMethod.Post, url, json, null, ct);
        _logger.LogDebug("Name.am {Operation} answered {Status}.", NameAmOperation.SignIn, (int)reply.Status);

        // A 4xx on the sign in is Name.am not accepting the account; nothing else about it is known.
        if (reply.IsDefiniteRefusal)
        {
            return null;
        }

        reply.EnsureSuccess();
        using var document = NameAmJson.Parse(reply.Body);
        var token = NameAmSignInReader.ReadToken(document.RootElement);
        return token is null ? null : new NameAmSession(_transport, _logger, connection, token);
    }
}
