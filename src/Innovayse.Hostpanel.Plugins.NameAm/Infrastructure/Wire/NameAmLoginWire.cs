using System.Text;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>The body of <c>POST /auth/login</c> of Name.am.</summary>
/// <param name="Email">The reseller account e-mail. Personal data.</param>
/// <param name="Password">The reseller account password. Secret.</param>
/// <param name="Token">The second factor field the API expects; always empty, because the account has none.</param>
internal sealed record NameAmLoginWire(string Email, string Password, string Token)
{
    /// <summary>
    /// Prints the record without its account and password, so the generated <c>ToString</c> never reveals them.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Email = ").Append(NameAmMask.Text);
        builder.Append(", Password = ").Append(NameAmMask.Text);
        builder.Append(", Token = ").Append(Token.Length == 0 ? "empty" : NameAmMask.Text);
        return true;
    }
}
