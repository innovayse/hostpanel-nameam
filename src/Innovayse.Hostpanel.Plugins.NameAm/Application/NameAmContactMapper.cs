using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>The one place a contact is turned from the shape of the host into the shape of Name.am and back.</summary>
internal static class NameAmContactMapper
{
    /// <summary>Converts the contact of the host.</summary>
    /// <param name="contact">The registrant contact as the host sends it.</param>
    /// <returns>The contact Name.am is given for every role of the domain.</returns>
    public static NameAmContact From(RegistrarContact contact)
    {
        return new NameAmContact(
            contact.FirstName,
            contact.LastName,
            contact.Organization,
            contact.Email,
            contact.Phone,
            contact.Address1,
            contact.Address2,
            contact.City,
            contact.State,
            contact.PostalCode,
            contact.Country);
    }

    /// <summary>Converts the contact Name.am holds.</summary>
    /// <param name="contact">The registrant contact as Name.am shows it.</param>
    /// <returns>The contact in the shape of the host; an empty organisation or second address line is none.</returns>
    public static RegistrarContact ToRegistrar(NameAmContact contact)
    {
        return new RegistrarContact(
            contact.FirstName,
            contact.LastName,
            string.IsNullOrEmpty(contact.Organization) ? null : contact.Organization,
            contact.Email,
            contact.Phone,
            contact.Address1,
            string.IsNullOrEmpty(contact.Address2) ? null : contact.Address2,
            contact.City,
            contact.State,
            contact.PostalCode,
            contact.Country);
    }
}
