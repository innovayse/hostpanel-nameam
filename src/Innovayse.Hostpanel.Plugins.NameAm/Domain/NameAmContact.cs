using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// The contact Name.am holds for the roles of a domain. It is personal data: the generated <c>ToString</c> prints every
/// member except the country masked.
/// </summary>
/// <param name="FirstName">The first name.</param>
/// <param name="LastName">The last name.</param>
/// <param name="Organization">The organisation, or <see langword="null"/> for a private person.</param>
/// <param name="Email">The e-mail address.</param>
/// <param name="Phone">The phone number, as the host stores it.</param>
/// <param name="Address1">The first address line.</param>
/// <param name="Address2">The second address line, or <see langword="null"/>.</param>
/// <param name="City">The city.</param>
/// <param name="State">The state or province; not every country has one.</param>
/// <param name="PostalCode">The postal code.</param>
/// <param name="Country">The country code.</param>
public sealed record NameAmContact(
    string FirstName,
    string LastName,
    string? Organization,
    string Email,
    string Phone,
    string Address1,
    string? Address2,
    string City,
    string State,
    string PostalCode,
    string Country)
{
    /// <summary>
    /// Tells whether every detail Name.am requires of a registrant is present. The state and the second address line
    /// are optional, because not every country has them.
    /// </summary>
    /// <returns><see langword="true"/> when the contact can be sent in an order.</returns>
    public bool IsCompleteForPurchase()
    {
        return !string.IsNullOrWhiteSpace(FirstName)
            && !string.IsNullOrWhiteSpace(LastName)
            && !string.IsNullOrWhiteSpace(Email)
            && !string.IsNullOrWhiteSpace(Phone)
            && !string.IsNullOrWhiteSpace(Address1)
            && !string.IsNullOrWhiteSpace(City)
            && !string.IsNullOrWhiteSpace(PostalCode)
            && !string.IsNullOrWhiteSpace(Country);
    }

    /// <summary>
    /// Prints the record without its personal data, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("FirstName = ").Append(SecretMask.Text);
        builder.Append(", LastName = ").Append(SecretMask.Text);
        builder.Append(", Organization = ").Append(Organization is null ? "null" : SecretMask.Text);
        builder.Append(", Email = ").Append(SecretMask.Text);
        builder.Append(", Phone = ").Append(SecretMask.Text);
        builder.Append(", Address1 = ").Append(SecretMask.Text);
        builder.Append(", Address2 = ").Append(Address2 is null ? "null" : SecretMask.Text);
        builder.Append(", City = ").Append(SecretMask.Text);
        builder.Append(", State = ").Append(SecretMask.Text);
        builder.Append(", PostalCode = ").Append(SecretMask.Text);
        builder.Append(", Country = ").Append(Country);
        return true;
    }
}
