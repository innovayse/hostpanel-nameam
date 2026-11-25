using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// What Name.am requires of the contact it is given, checked on the contact type of the SDK. The plugin carries no
/// contact model of its own: the SDK type is the one shape of a contact, in and out.
/// </summary>
public static class NameAmContactChecks
{
    /// <summary>
    /// Tells whether every detail Name.am requires of a registrant is present. The state and the second address line
    /// are optional, because not every country has them.
    /// </summary>
    /// <param name="contact">The contact to check.</param>
    /// <returns><see langword="true"/> when the contact can be sent in an order.</returns>
    public static bool IsCompleteForPurchase(this RegistrarContact contact)
    {
        return !string.IsNullOrWhiteSpace(contact.FirstName)
            && !string.IsNullOrWhiteSpace(contact.LastName)
            && !string.IsNullOrWhiteSpace(contact.Email)
            && !string.IsNullOrWhiteSpace(contact.Phone)
            && !string.IsNullOrWhiteSpace(contact.Address1)
            && !string.IsNullOrWhiteSpace(contact.City)
            && !string.IsNullOrWhiteSpace(contact.PostalCode)
            && !string.IsNullOrWhiteSpace(contact.Country);
    }

    /// <summary>
    /// Tells whether every contact the host gave for a role other than the registrant is complete. A role the host gave
    /// no contact for takes the registrant, which is checked on its own.
    /// </summary>
    /// <param name="roles">The contacts of the other roles.</param>
    /// <returns><see langword="true"/> when each contact that is present can be sent in an order.</returns>
    public static bool AreCompleteForPurchase(this RegistrarRoleContacts roles)
    {
        return (roles.Admin?.IsCompleteForPurchase() ?? true)
            && (roles.Technical?.IsCompleteForPurchase() ?? true)
            && (roles.Billing?.IsCompleteForPurchase() ?? true);
    }
}
