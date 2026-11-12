using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// Where and how the plugin reaches Name.am for one call: the reseller account and the address of the API.
/// </summary>
/// <param name="Email">The reseller account e-mail. It is personal data, so it prints masked.</param>
/// <param name="Password">The reseller account password. Secret.</param>
/// <param name="ApiUrl">
/// The base address of the API: absolute, <c>https</c>, with no user information, query or trailing slash. The
/// application layer checks this before it builds the connection.
/// </param>
/// <param name="TestMode">
/// Whether every request is sent in the test mode of Name.am, where no real domain is bought.
/// </param>
public sealed record NameAmConnection(string Email, string Password, string ApiUrl, bool TestMode)
{
    /// <summary>
    /// Prints the record without its account and password, so the generated <c>ToString</c> never reveals them.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Email = ").Append(SecretMask.Text);
        builder.Append(", Password = ").Append(SecretMask.Text);
        builder.Append(", ApiUrl = ").Append(ApiUrl);
        builder.Append(", TestMode = ").Append(TestMode);
        return true;
    }
}
