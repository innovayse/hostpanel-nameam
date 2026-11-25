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
/// The door to Name.am over the host's transport. An API key is the bearer of every request as it stands. A password is
/// signed in, and the token it issues is kept in the <see cref="INameAmTokenStore"/>, so an operation resumes on the
/// token the last one obtained, and a token Name.am rejects is replaced by one sign in.
/// </summary>
/// <remarks>
/// Logs carry the name of the call and the status number only: addresses, bodies, accounts, tokens and domains are never
/// written. Two operations that find the token rejected at the same moment may each sign in; Name.am accepts both
/// tokens and the last one saved is the one kept.
/// </remarks>
internal sealed class NameAmApiClient : INameAmApi
{
    /// <summary>Sends the requests over the transport of the host.</summary>
    private readonly NameAmHttp _http;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Keeps the token of each connection between operations.</summary>
    private readonly INameAmTokenStore _tokens;

    /// <summary>Initializes a new instance of the <see cref="NameAmApiClient"/> class.</summary>
    /// <param name="http">Sends the requests over the transport of the host.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="tokens">Keeps the token of each connection between operations.</param>
    public NameAmApiClient(NameAmHttp http, ILogger logger, INameAmTokenStore tokens)
    {
        _http = http;
        _logger = logger;
        _tokens = tokens;
    }

    /// <inheritdoc/>
    public async Task<INameAmSession?> OpenSessionAsync(NameAmConnection connection, CancellationToken ct)
    {
        if (connection.UsesApiKey)
        {
            return SessionOnApiKey(connection);
        }

        var kept = await _tokens.FindAsync(connection, ct);
        if (kept is not null)
        {
            return SessionOn(connection, kept);
        }

        return await SignInAsync(connection, ct);
    }

    /// <inheritdoc/>
    public async Task<INameAmSession?> SignInAsync(NameAmConnection connection, CancellationToken ct)
    {
        if (connection.UsesApiKey)
        {
            var session = SessionOnApiKey(connection);
            return await session.IsAcceptedAsync(ct) ? session : null;
        }

        var token = await LoginAsync(connection, ct);
        return token is null ? null : SessionOn(connection, token);
    }

    /// <summary>
    /// Replaces a token Name.am rejected. When another operation has already kept a different token, that one is used
    /// and nothing is sent.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="rejected">The token Name.am answered with 401.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A token that is not the rejected one, or <see langword="null"/> when Name.am rejected the account.</returns>
    private async Task<string?> RenewAsync(NameAmConnection connection, string rejected, CancellationToken ct)
    {
        var kept = await _tokens.FindAsync(connection, ct);
        if (kept is not null && !string.Equals(kept, rejected, StringComparison.Ordinal))
        {
            return kept;
        }

        return await LoginAsync(connection, ct);
    }

    /// <summary>Builds the session of an operation on an API key.</summary>
    /// <param name="connection">The account and the address of the API; its credential is the key.</param>
    /// <returns>
    /// The session. Nothing can replace a key Name.am rejects, so the session never renews and the rejection is the
    /// answer.
    /// </returns>
    private NameAmSession SessionOnApiKey(NameAmConnection connection)
    {
        return new NameAmSession(
            _http,
            _logger,
            connection,
            connection.Credential,
            static (_, _) => Task.FromResult<string?>(null));
    }

    /// <summary>Builds the session of an operation on a token.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="token">The access token the session starts with.</param>
    /// <returns>The session, which renews the token through this client when Name.am rejects it.</returns>
    private NameAmSession SessionOn(NameAmConnection connection, string token)
    {
        return new NameAmSession(
            _http,
            _logger,
            connection,
            token,
            (rejected, ct) => RenewAsync(connection, rejected, ct));
    }

    /// <summary>Signs in and keeps the token; drops the kept token when Name.am rejects the account.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The token, or <see langword="null"/> when Name.am rejected the account.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer settles nothing about the account.</exception>
    private async Task<string?> LoginAsync(NameAmConnection connection, CancellationToken ct)
    {
        var json = NameAmJson.Write(new NameAmLoginWire(connection.Email, connection.Credential, string.Empty));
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

        string? token = null;
        if (accepted)
        {
            using var document = NameAmJson.Parse(reply.Body);
            token = NameAmSignInReader.ReadToken(document.RootElement);
        }

        if (token is null)
        {
            await _tokens.ForgetAsync(connection, ct);
            return null;
        }

        await _tokens.SaveAsync(connection, token, ct);
        return token;
    }
}
