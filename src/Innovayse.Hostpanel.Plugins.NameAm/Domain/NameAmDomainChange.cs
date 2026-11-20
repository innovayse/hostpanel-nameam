using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// One change of a domain. Name.am takes each change as one call, so exactly one member is set and the others are
/// <see langword="null"/>; the factories build the valid shapes.
/// </summary>
/// <param name="WhoisPrivacy">Switches WHOIS privacy on or off.</param>
/// <param name="TransferLock">Locks or unlocks the domain against transfer.</param>
/// <param name="Nameservers">Replaces the nameservers.</param>
/// <param name="Zone">Replaces the whole DNS zone.</param>
/// <param name="Contact">Replaces the contact of every role.</param>
public sealed record NameAmDomainChange(
    bool? WhoisPrivacy,
    bool? TransferLock,
    IReadOnlyList<string>? Nameservers,
    IReadOnlyList<NameAmZoneRecord>? Zone,
    RegistrarContact? Contact)
{
    /// <summary>Builds the change of the WHOIS privacy switch.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForWhoisPrivacy(bool enabled)
    {
        return new NameAmDomainChange(enabled, null, null, null, null);
    }

    /// <summary>Builds the change of the transfer lock.</summary>
    /// <param name="locked">The wanted state.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForTransferLock(bool locked)
    {
        return new NameAmDomainChange(null, locked, null, null, null);
    }

    /// <summary>Builds the change of the nameservers.</summary>
    /// <param name="nameservers">The complete list, in order.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForNameservers(IReadOnlyList<string> nameservers)
    {
        return new NameAmDomainChange(null, null, nameservers, null, null);
    }

    /// <summary>Builds the change that replaces the DNS zone.</summary>
    /// <param name="zone">The complete zone to write.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForZone(NameAmZone zone)
    {
        return new NameAmDomainChange(null, null, null, zone.Records, null);
    }

    /// <summary>Builds the change of the contact.</summary>
    /// <param name="contact">The contact for every role.</param>
    /// <returns>The change.</returns>
    public static NameAmDomainChange ForContact(RegistrarContact contact)
    {
        return new NameAmDomainChange(null, null, null, null, contact);
    }
}
