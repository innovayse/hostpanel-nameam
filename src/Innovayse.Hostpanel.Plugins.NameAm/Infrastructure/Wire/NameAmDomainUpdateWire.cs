namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>
/// The body of <c>PUT /client/domains/{name}</c> of Name.am. Each call changes one thing, so every member is optional
/// and only the one being changed is sent.
/// </summary>
/// <param name="WhoIsPrivacyStatus">Switches WHOIS privacy on or off.</param>
/// <param name="TransferLock">Locks or unlocks the domain against transfer.</param>
/// <param name="AutoRenew">Switches the automatic renewal on or off.</param>
/// <param name="NameServers">Replaces the nameservers.</param>
/// <param name="Records">Replaces the zone with the complete record set.</param>
/// <param name="RegistrantContacts">Replaces the registrant contact.</param>
/// <param name="AdministrativeContacts">Replaces the administrative contact.</param>
/// <param name="TechnicalContacts">Replaces the technical contact.</param>
/// <param name="BillingContacts">Replaces the billing contact.</param>
/// <param name="DnsSec">Replaces the DNSSEC records; an empty list turns DNSSEC off.</param>
internal sealed record NameAmDomainUpdateWire(
    bool? WhoIsPrivacyStatus,
    bool? TransferLock,
    bool? AutoRenew,
    IReadOnlyList<NameAmNameServerWire>? NameServers,
    IReadOnlyList<NameAmDnsRecordWire>? Records,
    NameAmContactWire? RegistrantContacts,
    NameAmContactWire? AdministrativeContacts,
    NameAmContactWire? TechnicalContacts,
    NameAmContactWire? BillingContacts,
    IReadOnlyList<NameAmDsRecordWire>? DnsSec);
