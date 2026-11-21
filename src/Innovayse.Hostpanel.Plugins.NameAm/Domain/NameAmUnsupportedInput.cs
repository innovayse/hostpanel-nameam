using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// The input of a registration, a transfer or a contact change that Name.am has no field for, so it is refused and
/// never dropped: a domain registered without what the registry asked for, or with a contact other than the one the
/// customer gave, is not what was ordered. One check for all three operations.
/// </summary>
public static class NameAmUnsupportedInput
{
    /// <summary>
    /// Tells whether the host asks for something Name.am cannot carry: an extended attribute, because no field of
    /// Name.am that carries them is known, or a contact of another role that differs from the registrant, because the
    /// roles Name.am supports are unverified and only the registrant is sent.
    /// </summary>
    /// <param name="registrant">The registrant contact of the same context.</param>
    /// <param name="roles">
    /// The contacts of the other roles; a role the host has no contact for falls back to the registrant.
    /// </param>
    /// <param name="extendedAttributes">The extended attributes of the context.</param>
    /// <returns><see langword="true"/> when the context must be refused.</returns>
    public static bool IsAsked(
        RegistrarContact registrant,
        RegistrarRoleContacts roles,
        IReadOnlyDictionary<string, string> extendedAttributes)
    {
        return extendedAttributes.Count > 0
            || roles.AdminOr(registrant) != registrant
            || roles.TechnicalOr(registrant) != registrant
            || roles.BillingOr(registrant) != registrant;
    }
}
