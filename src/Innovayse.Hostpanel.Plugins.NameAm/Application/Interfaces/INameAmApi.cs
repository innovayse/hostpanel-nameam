using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;

/// <summary>
/// The door to the Name.am API. An account is reached with an API key, which is the bearer of every request as it
/// stands, or with its password, which Name.am exchanges for a short lived access token. The plugin keeps that token in
/// the plugin data store of the host, so an operation opens one session on the token the last operation obtained, uses
/// it for all of its requests and lets the session go. A token Name.am rejects is replaced once, inside the session; an
/// API key that Name.am rejects is the answer, because there is nothing to renew it with.
/// </summary>
public interface INameAmApi
{
    /// <summary>
    /// Opens a session on the API key of the connection, or on the token kept for its password, and signs in only when
    /// none is kept.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session, or <see langword="null"/> when Name.am rejected the account.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer settles nothing about the account.</exception>
    Task<INameAmSession?> OpenSessionAsync(NameAmConnection connection, CancellationToken ct);

    /// <summary>
    /// Signs in to Name.am with the account whatever token is kept, and keeps the token it issues, so a check of the
    /// account reflects what Name.am accepts now. An API key has no sign in, so it is proved by reading the profile of
    /// the account with it.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session, or <see langword="null"/> when Name.am rejected the account.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer settles nothing about the account.</exception>
    Task<INameAmSession?> SignInAsync(NameAmConnection connection, CancellationToken ct);
}
