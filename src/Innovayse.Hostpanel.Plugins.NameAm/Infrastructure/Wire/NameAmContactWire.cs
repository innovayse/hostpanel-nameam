using System.Text;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>
/// One contact block in the JSON of Name.am, as it is sent for a role of a domain. It is personal data: the generated
/// <c>ToString</c> prints every member except the country masked.
/// </summary>
/// <param name="FirstName">The first name.</param>
/// <param name="LastName">The last name.</param>
/// <param name="FullName">The first and last name joined.</param>
/// <param name="Organization">The organisation, empty when there is none.</param>
/// <param name="Email">The e-mail address.</param>
/// <param name="Phone">The phone number.</param>
/// <param name="Address1">The street address.</param>
/// <param name="Address2">The second address line, empty when there is none.</param>
/// <param name="City">The city.</param>
/// <param name="State">The state or province.</param>
/// <param name="Zip">The postal code.</param>
/// <param name="Country">The country code.</param>
internal sealed record NameAmContactWire(
    string FirstName,
    string LastName,
    string FullName,
    string Organization,
    string Email,
    string Phone,
    string Address1,
    string Address2,
    string City,
    string State,
    string Zip,
    string Country)
{
    /// <summary>
    /// Prints the record without its personal data, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Contact = ").Append(NameAmMask.Text);
        builder.Append(", Country = ").Append(Country);
        return true;
    }
}
