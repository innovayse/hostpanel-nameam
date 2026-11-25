using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>One item of an order at Name.am: a registration, an incoming transfer or a renewal of a domain.</summary>
/// <param name="Kind">What is bought.</param>
/// <param name="Domain">The domain.</param>
/// <param name="Years">The term in years, at least 1.</param>
/// <param name="Contact">
/// The registrant contact of a registration or transfer, or <see langword="null"/> for a renewal.
/// </param>
/// <param name="Roles">
/// The contacts of the administrative, technical and billing roles that differ from the registrant; a role without one
/// takes the registrant. Not read for a renewal.
/// </param>
/// <param name="TransferCode">
/// The authorization code of a transfer, or <see langword="null"/> for any other kind. Secret.
/// </param>
/// <param name="Nameservers">The nameservers of a registration, or an empty list for the defaults of Name.am.</param>
public sealed record NameAmPurchase(
    NameAmPurchaseKind Kind,
    NameAmDomainName Domain,
    int Years,
    RegistrarContact? Contact,
    RegistrarRoleContacts Roles,
    string? TransferCode,
    IReadOnlyList<string> Nameservers)
{
    /// <summary>
    /// The term of the plan an incoming transfer is bought on. A transfer carries a one year extension, so it is bought
    /// on the one year plan whatever period the host records.
    /// </summary>
    public const int TransferTermYears = 1;

    /// <summary>
    /// Prints the record without its authorization code, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Kind = ").Append(Kind);
        builder.Append(", Domain = ").Append(Domain);
        builder.Append(", Years = ").Append(Years);
        builder.Append(", Contact = ").Append(Contact);
        builder.Append(", TransferCode = ").Append(TransferCode is null ? "null" : SecretMask.Text);
        builder.Append(", Nameservers = ").Append(Nameservers.Count);
        return true;
    }
}
