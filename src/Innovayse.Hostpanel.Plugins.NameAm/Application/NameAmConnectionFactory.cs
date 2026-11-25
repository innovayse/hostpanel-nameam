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
    /// not one a credential may be sent to, so nothing is ever sent for such a connection.
    /// </summary>
    /// <param name="email">
    /// The saved account e-mail, or <see langword="null"/>. It is required for a password and ignored for an API key,
    /// which stands for the whole account.
    /// </param>
    /// <param name="credential">The saved API key or account password, or <see langword="null"/>.</param>
    /// <param name="apiUrl">The saved address of the API, or <see langword="null"/> for the public one.</param>
    /// <returns>The connection, or <see langword="null"/> when it cannot be used.</returns>
    public static NameAmConnection? Create(string? email, string? credential, string? apiUrl)
    {
        var secret = credential?.Trim();
        if (string.IsNullOrEmpty(secret))
        {
            return null;
        }

        var usesApiKey = secret.StartsWith(NameAmConnection.ApiKeyPrefix, StringComparison.Ordinal);
        var account = usesApiKey ? string.Empty : (email?.Trim() ?? string.Empty);
        if (!usesApiKey && account.Length == 0)
        {
            return null;
        }

        var address = string.IsNullOrWhiteSpace(apiUrl) ? DefaultApiUrl : apiUrl.Trim();

        // The credential travels to this address, so only a plain https address is accepted: no http, no embedded login.
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return null;
        }

        return new NameAmConnection(account, secret, address.TrimEnd('/'));
    }
}
