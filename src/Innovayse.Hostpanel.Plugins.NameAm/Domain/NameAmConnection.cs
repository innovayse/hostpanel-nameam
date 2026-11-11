using System.Text;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// Where and how the plugin reaches Name.am for one call: the reseller account and the address of the API.
/// </summary>
/// <param name="Email">The reseller account e-mail. It is personal data, so it prints masked.</param>
/// <param name="Password">The reseller account password. Secret.</param>
/// <param name="ApiUrl">
/// The base address of the API: absolute, <c>https</c>, with no user information, query or trailing slash.
/// </param>
/// <param name="TestMode">
/// Whether every request is sent in the test mode of Name.am, where no real domain is bought.
/// </param>
public sealed record NameAmConnection(string Email, string Password, string ApiUrl, bool TestMode)
{
    /// <summary>The public address of the Name.am API, used when the administrator saved none.</summary>
    public const string DefaultApiUrl = "https://api.name.am";

    /// <summary>
    /// Builds the connection from what the administrator saved. The result is
    /// <see langword="null"/> when the account is not complete or the address is not
    /// one a password may be sent to, so nothing is ever sent for such a connection.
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

    /// <summary>
    /// Prints the record without its account and password, so the generated <c>ToString</c> never reveals them.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Email = ").Append(NameAmMask.Text);
        builder.Append(", Password = ").Append(NameAmMask.Text);
        builder.Append(", ApiUrl = ").Append(ApiUrl);
        builder.Append(", TestMode = ").Append(TestMode);
        return true;
    }
}
