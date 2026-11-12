using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// The answer to a read of the authorization code of a domain. Whoever holds the code can move the domain, so it is a
/// secret: the generated <c>ToString</c> prints it masked.
/// </summary>
/// <param name="Outcome">Whether Name.am holds the domain.</param>
/// <param name="Code">
/// The code, or <see langword="null"/> when the domain is not held or Name.am gave none. Secret.
/// </param>
public sealed record NameAmTransferCode(NameAmLookupOutcome Outcome, string? Code)
{
    /// <summary>Prints the record without its code, so the generated <c>ToString</c> never reveals it.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Outcome = ").Append(Outcome);
        builder.Append(", Code = ").Append(Code is null ? "null" : SecretMask.Text);
        return true;
    }
}
