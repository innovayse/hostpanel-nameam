using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// One change of a domain. Name.am takes each change as one call, so one thing is set and the others are
/// <see langword="null"/>; the factories build the valid shapes. The exceptions are the two switches that a purchase
/// asks for together, and the contact, which comes with the contacts of its other roles.
/// </summary>
/// <param name="WhoisPrivacy">Switches WHOIS privacy on or off.</param>
/// <param name="TransferLock">Locks or unlocks the domain against transfer.</param>
/// <param name="AutoRenew">Switches the automatic renewal of Name.am on or off.</param>
/// <param name="Nameservers">Replaces the nameservers.</param>
/// <param name="Zone">Replaces the whole DNS zone.</param>
/// <param name="Contact">Replaces the registrant contact, and the contact of every role without a contact of its own.</param>
/// <param name="Roles">
/// The contacts of the administrative, technical and billing roles that differ from the registrant; a role without one
/// takes the registrant. Only read together with <paramref name="Contact"/>.
/// </param>
/// <param name="DnsSec">Replaces the DNSSEC delegation signer records; an empty list turns DNSSEC off.</param>
public sealed record NameAmDomainChange(
    bool? WhoisPrivacy,
    bool? TransferLock,
    bool? AutoRenew,
    IReadOnlyList<string>? Nameservers,
    IReadOnlyList<NameAmZoneRecord>? Zone,
    RegistrarContact? Contact,
    RegistrarRoleContacts? Roles,
    IReadOnlyList<RegistrarDsRecord>? DnsSec)
{
    /// <summary>Builds the change of the WHOIS privacy switch.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForWhoisPrivacy(bool enabled)
    {
        return new NameAmDomainChange(enabled, null, null, null, null, null, null, null);
    }

    /// <summary>Builds the change of the transfer lock.</summary>
    /// <param name="locked">The wanted state.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForTransferLock(bool locked)
    {
        return new NameAmDomainChange(null, locked, null, null, null, null, null, null);
    }

    /// <summary>Builds the change of the automatic renewal switch.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForAutoRenew(bool enabled)
    {
        return new NameAmDomainChange(null, null, enabled, null, null, null, null, null);
    }

    /// <summary>
    /// Builds the change that applies what a registration asked for once Name.am has accepted it: the cart has no
    /// field for either switch, so the ones that are asked for are turned on in one call. A switch that is not asked
    /// for is left out, so it stays as Name.am has it.
    /// </summary>
    /// <param name="whoisPrivacy">Whether WHOIS privacy is asked for.</param>
    /// <param name="autoRenew">Whether the automatic renewal is asked for.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForPurchaseSettings(bool whoisPrivacy, bool autoRenew)
    {
        return new NameAmDomainChange(
            whoisPrivacy ? true : null,
            null,
            autoRenew ? true : null,
            null,
            null,
            null,
            null,
            null);
    }

    /// <summary>Builds the change of the nameservers.</summary>
    /// <param name="nameservers">The complete list, in order.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForNameservers(IReadOnlyList<string> nameservers)
    {
        return new NameAmDomainChange(null, null, null, nameservers, null, null, null, null);
    }

    /// <summary>Builds the change that replaces the DNS zone.</summary>
    /// <param name="zone">The complete zone to write.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForZone(NameAmZone zone)
    {
        return new NameAmDomainChange(null, null, null, null, zone.Records, null, null, null);
    }

    /// <summary>Builds the change of the contacts.</summary>
    /// <param name="contact">The registrant contact.</param>
    /// <param name="roles">
    /// The contacts of the other roles; a role the host has no contact for takes the registrant.
    /// </param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForContact(RegistrarContact contact, RegistrarRoleContacts roles)
    {
        return new NameAmDomainChange(null, null, null, null, null, contact, roles, null);
    }

    /// <summary>Builds the change that replaces the DNSSEC records.</summary>
    /// <param name="records">The complete set; empty turns DNSSEC off.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForDnsSec(IReadOnlyList<RegistrarDsRecord> records)
    {
        return new NameAmDomainChange(null, null, null, null, null, null, null, records);
    }
}
