using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// Builds the connection from what the administrator saved. The address rule lives here and not in the domain, because
/// reading an address is a transport concern.
/// </summary>
internal static class NameAmConnectionFactory
{
    /// <summary>The public address of the Name.am API, used when the administrator saved none.</summary>
    public const string DefaultApiUrl = "https://api.name.am";

    /// <summary>
    /// Builds the connection. The result is <see langword="null"/> when the account is not complete or the address is
    /// not one a password may be sent to, so nothing is ever sent for such a connection.
    /// </summary>
    /// <param name="email">The saved account e-mail, or <see langword="null"/>.</param>
    /// <param name="password">The saved account password, or <see langword="null"/>.</param>
    /// <param name="apiUrl">The saved address of the API, or <see langword="null"/> for the public one.</param>
    /// <param name="testMode">Whether the administrator asked for test mode.</param>
    /// <returns>The connection, or <see langword="null"/> when it cannot be used.</returns>
    public static NameAmConnection? Create(string? email, string? password, string? apiUrl, bool testMode)
    {
        var account = email?.Trim();
        var secret = password?.Trim();
        if (string.IsNullOrEmpty(account) || string.IsNullOrEmpty(secret))
        {
            return null;
        }

        var address = string.IsNullOrWhiteSpace(apiUrl) ? DefaultApiUrl : apiUrl.Trim();

        // The password travels to this address, so only a plain https address is accepted: no http, no embedded login.
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return null;
        }

        return new NameAmConnection(account, secret, address.TrimEnd('/'), testMode);
    }
}
