using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// Opens the session every operation needs: it builds the connection from the account the host sent and resumes on the
/// kept token, or signs in when none is kept. An account that is not complete, or that Name.am rejects, is a refusal
/// with no request sent for the operation itself,
/// and a purchase or a change is never answered as done without Name.am doing it.
/// </summary>
internal sealed class NameAmSessionRunner
{
    /// <summary>The door to the Name.am API.</summary>
    private readonly INameAmApi _api;

    /// <summary>Structured logger; it is given no account, address or domain.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NameAmSessionRunner"/> class.</summary>
    /// <param name="api">The door to the Name.am API.</param>
    /// <param name="logger">Structured logger.</param>
    public NameAmSessionRunner(INameAmApi api, ILogger logger)
    {
        _api = api;
        _logger = logger;
    }

    /// <summary>Signs in and runs the requests of one operation.</summary>
    /// <typeparam name="TResult">The result type of the operation.</typeparam>
    /// <param name="registrar">The account the host sent with the operation.</param>
    /// <param name="work">The requests of the operation, run only with a signed in session.</param>
    /// <param name="refuse">Builds the result of a refusal from its reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The result of <paramref name="work"/>, or the refusal built by <paramref name="refuse"/> with
    /// <see cref="RegistrarRefusalReason.AccessDenied"/> when the account is incomplete or rejected, at sign in or on
    /// a read in the middle of the operation.
    /// </returns>
    public async Task<TResult> RunAsync<TResult>(
        RegistrarConnection registrar,
        Func<INameAmSession, Task<TResult>> work,
        Func<RegistrarRefusalReason, TResult> refuse,
        CancellationToken ct)
    {
        var connection = Connect(registrar);
        if (connection is null)
        {
            _logger.LogWarning("The Name.am account is not configured; nothing was sent.");
            return refuse(RegistrarRefusalReason.AccessDenied);
        }

        var session = await _api.OpenSessionAsync(connection, ct);
        if (session is null)
        {
            _logger.LogWarning("Name.am rejected the account.");
            return refuse(RegistrarRefusalReason.AccessDenied);
        }

        try
        {
            return await work(session);
        }
        catch (NameAmUnexpectedReplyException ex) when (ex.Kind == NameAmUnexpectedKind.AccessRefused)
        {
            // An API key cannot be tried when the session opens, and a token can be revoked after it was found, so a read
            // can meet the refusal in the middle of an operation. It is the same answer as a credential refused at sign in.
            _logger.LogWarning("Name.am refused the credential.");
            return refuse(RegistrarRefusalReason.AccessDenied);
        }
    }

    /// <summary>
    /// Signs in and runs the requests of one operation on a domain the host names. The name is normalized first, once,
    /// so every request of the operation uses the one form Name.am is given and its lists are compared with.
    /// </summary>
    /// <typeparam name="TResult">The result type of the operation.</typeparam>
    /// <param name="registrar">The account the host sent with the operation.</param>
    /// <param name="domainName">The domain name as the host stores it.</param>
    /// <param name="work">The requests of the operation, run only with a signed in session and a valid name.</param>
    /// <param name="refuse">Builds the result of a refusal from its reason.</param>
    /// <param name="notFound">Builds the result for a name that is not a domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The result of <paramref name="work"/>, <paramref name="notFound"/> without a request for a name that is not valid,
    /// or the refusal of <see cref="RunAsync{TResult}"/> for an account that is incomplete or rejected.
    /// </returns>
    public Task<TResult> RunOnDomainAsync<TResult>(
        RegistrarConnection registrar,
        string domainName,
        Func<INameAmSession, NameAmDomainName, Task<TResult>> work,
        Func<RegistrarRefusalReason, TResult> refuse,
        Func<TResult> notFound,
        CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(domainName);
        if (name is null)
        {
            return Task.FromResult(notFound());
        }

        return RunAsync(registrar, session => work(session, name), refuse, ct);
    }

    /// <summary>
    /// Checks that the host can sign in to Name.am with the saved account. It always signs in, whatever token is kept,
    /// so it reflects what Name.am accepts now. Unlike every other operation it answers instead of throwing when
    /// Name.am cannot be reached.
    /// </summary>
    /// <param name="registrar">The account to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome of the test; Name.am states no version and no count, so the result has neither.</returns>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarConnection registrar,
        CancellationToken ct)
    {
        var connection = Connect(registrar);
        if (connection is null)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var session = await _api.SignInAsync(connection, ct);
            if (session is not null)
            {
                return PanelConnectionTestResult.Connected(null, null);
            }

            _logger.LogWarning("Name.am rejected the account in the connection test.");
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (Exception ex) when (ex is NameAmUnavailableException or NameAmUnexpectedReplyException)
        {
            // Only the typed failures of Name.am read as unreachable, so a bug of the plugin is not hidden behind them.
            // The type is logged and never the text.
            _logger.LogWarning("The Name.am connection test failed ({ErrorType}).", ex.GetType().Name);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <summary>Builds the connection from the account of the host.</summary>
    /// <param name="registrar">The account the host sent: the e-mail, and the API key or password.</param>
    /// <returns>
    /// The connection, or <see langword="null"/> when the account is not complete or its address is not an https
    /// address.
    /// </returns>
    private static NameAmConnection? Connect(RegistrarConnection registrar)
    {
        return NameAmConnectionFactory.Create(
            registrar.AccountName,
            registrar.ApiKey,
            registrar.ApiUrl);
    }
}
