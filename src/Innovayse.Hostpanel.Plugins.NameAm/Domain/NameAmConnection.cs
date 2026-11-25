using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// Where and how the plugin reaches Name.am for one call: the credential of the reseller account and the address of
/// the API. The credential is either an API key, which is sent as the bearer of every request, or the password of the
/// account, which is exchanged for a short lived token at sign in.
/// </summary>
/// <param name="Email">
/// The reseller account e-mail, or an empty text when the credential is an API key, which needs no e-mail. It is
/// personal data, so it prints masked.
/// </param>
/// <param name="Credential">The API key or the password of the reseller account. Secret.</param>
/// <param name="ApiUrl">
/// The base address of the API: absolute, <c>https</c>, with no user information, query or trailing slash. The
/// application layer checks this before it builds the connection.
/// </param>
public sealed record NameAmConnection(string Email, string Credential, string ApiUrl)
{
    /// <summary>
    /// The start of every API key Name.am issues (<c>nk_live_</c>): a credential that begins with it is a key, any other
    /// credential is the password of the account.
    /// </summary>
    public const string ApiKeyPrefix = "nk_live_";

    /// <summary>
    /// Gets a value indicating whether the credential is an API key. A key is sent as the bearer of every request
    /// as it stands; a password is exchanged for a token first.
    /// </summary>
    public bool UsesApiKey => IsApiKey(Credential);

    /// <summary>
    /// Tells whether a saved credential is an API key. It is the one place the prefix is compared, so the connection and
    /// the code that has no connection yet agree on what a key is.
    /// </summary>
    /// <param name="credential">The saved credential, or <see langword="null"/> when none is saved.</param>
    /// <returns>
    /// <see langword="true"/> when the credential, ignoring spaces around it, starts with <see cref="ApiKeyPrefix"/>.
    /// </returns>
    public static bool IsApiKey(string? credential)
    {
        return credential?.Trim().StartsWith(ApiKeyPrefix, StringComparison.Ordinal) == true;
    }

    /// <summary>
    /// Prints the record without its account and credential, so the generated <c>ToString</c> never reveals them.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Email = ").Append(SecretMask.Text);
        builder.Append(", Credential = ").Append(SecretMask.Text);
        builder.Append(", ApiUrl = ").Append(ApiUrl);
        return true;
    }
}
