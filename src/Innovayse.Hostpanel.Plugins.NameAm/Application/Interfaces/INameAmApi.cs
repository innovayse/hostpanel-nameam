using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;

/// <summary>
/// The door to the Name.am API. Name.am issues a short lived access token for the account, and the plugin keeps no
/// state between calls, so each operation opens one session, uses it for all of its requests and lets it go.
/// </summary>
public interface INameAmApi
{
    /// <summary>Signs in to Name.am with the account.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session, or <see langword="null"/> when Name.am rejected the account.</returns>
    /// <exception cref="HttpRequestException">
    /// The request failed or Name.am answered an error status that does not settle the account.
    /// </exception>
    /// <exception cref="InvalidOperationException">The answer was not the API of Name.am.</exception>
    Task<INameAmSession?> SignInAsync(NameAmConnection connection, CancellationToken ct);
}
