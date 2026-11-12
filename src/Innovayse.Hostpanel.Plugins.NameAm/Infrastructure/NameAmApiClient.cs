using Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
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
/// Logs carry the name of the call and the status number only: addresses, bodies, accounts and domains are never
/// written.
/// </remarks>
internal sealed class NameAmApiClient : INameAmApi
{
    /// <summary>Sends the requests over the transport of the host.</summary>
    private readonly NameAmHttp _http;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NameAmApiClient"/> class.</summary>
    /// <param name="http">Sends the requests over the transport of the host.</param>
    /// <param name="logger">Structured logger.</param>
    public NameAmApiClient(NameAmHttp http, ILogger logger)
    {
        _http = http;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<INameAmSession?> SignInAsync(NameAmConnection connection, CancellationToken ct)
    {
        var json = NameAmJson.Write(new NameAmLoginWire(connection.Email, connection.Password, string.Empty));
        var url = NameAmEndpoints.Url(connection, NameAmEndpoints.Login);
        var reply = await _http.SendAsync(HttpMethod.Post, url, json, null, ct);
        _logger.LogDebug("Name.am {Operation} answered {Status}.", NameAmOperation.SignIn, (int)reply.Status);

        // Only a refusal of the account is Name.am not accepting it. A wrong route (404, 405, 410, 415) says nothing
        // about the account, so it must not read as a wrong password.
        var accepted = reply.Class switch
        {
            NameAmStatusClass.Success => true,
            NameAmStatusClass.AccessDenied or NameAmStatusClass.Rejected => false,
            NameAmStatusClass.PaymentRequired
                or NameAmStatusClass.NotFound
                or NameAmStatusClass.Conflict
                or NameAmStatusClass.RateLimited
                or NameAmStatusClass.TimedOut
                or NameAmStatusClass.ServerError
                or NameAmStatusClass.NotUnderstood =>
                    throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.UnexpectedStatus, (int)reply.Status),
            _ => throw new ArgumentOutOfRangeException(nameof(reply), reply.Class, "The class is not known."),
        };
        if (!accepted)
        {
            return null;
        }

        using var document = NameAmJson.Parse(reply.Body);
        var token = NameAmSignInReader.ReadToken(document.RootElement);
        return token is null ? null : new NameAmSession(_http, _logger, connection, token);
    }
}
