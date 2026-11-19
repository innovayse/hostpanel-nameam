using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;

/// <summary>
/// Where the access token of a Name.am connection is kept between operations, so an operation reuses the token the
/// last one obtained instead of signing in again. A token belongs to one connection (address, account and test mode)
/// and is never offered for another.
/// </summary>
public interface INameAmTokenStore
{
    /// <summary>Reads the token kept for a connection.</summary>
    /// <param name="connection">The connection the token was issued for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The token, or <see langword="null"/> when none is kept.</returns>
    Task<string?> FindAsync(NameAmConnection connection, CancellationToken ct);

    /// <summary>Keeps a token for a connection, replacing the one kept before.</summary>
    /// <param name="connection">The connection the token was issued for.</param>
    /// <param name="token">The access token. Secret.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the token is kept.</returns>
    Task SaveAsync(NameAmConnection connection, string token, CancellationToken ct);

    /// <summary>Drops the token kept for a connection, for instance after Name.am stopped accepting the account.</summary>
    /// <param name="connection">The connection the token was issued for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when no token is kept for the connection.</returns>
    Task ForgetAsync(NameAmConnection connection, CancellationToken ct);
}
