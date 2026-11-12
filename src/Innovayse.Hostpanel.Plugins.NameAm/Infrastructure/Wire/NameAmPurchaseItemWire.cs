using System.Text;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>One item of the cart that <c>POST /client/carts/purchase</c> of Name.am buys.</summary>
/// <param name="Name">The suffix the item is bought under.</param>
/// <param name="Type">
/// The kind of purchase: <c>domain_registration</c>, <c>domain_transfer</c> or <c>domain_renew</c>.
/// </param>
/// <param name="Domain">The fully qualified domain name.</param>
/// <param name="Plan">The plan the item is bought on.</param>
/// <param name="TransferCode">The authorization code of a transfer; absent for the other kinds. Secret.</param>
/// <param name="RegistrantContacts">The registrant contact; absent for a renewal.</param>
/// <param name="AdministrativeContacts">The administrative contact; absent for a renewal.</param>
/// <param name="TechnicalContacts">The technical contact; absent for a renewal.</param>
/// <param name="BillingContacts">The billing contact; absent for a renewal.</param>
/// <param name="NameServers">The nameservers of a registration; absent when the defaults of Name.am apply.</param>
internal sealed record NameAmPurchaseItemWire(
    string Name,
    string Type,
    string Domain,
    NameAmPlanWire Plan,
    string? TransferCode,
    NameAmContactWire? RegistrantContacts,
    NameAmContactWire? AdministrativeContacts,
    NameAmContactWire? TechnicalContacts,
    NameAmContactWire? BillingContacts,
    IReadOnlyList<NameAmNameServerWire>? NameServers)
{
    /// <summary>
    /// Prints the record without its authorization code, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Name = ").Append(Name);
        builder.Append(", Type = ").Append(Type);
        builder.Append(", Domain = ").Append(Domain);
        builder.Append(", Plan = ").Append(Plan);
        builder.Append(", TransferCode = ").Append(TransferCode is null ? "null" : NameAmMask.Text);
        builder.Append(", RegistrantContacts = ").Append(RegistrantContacts);
        return true;
    }
}
