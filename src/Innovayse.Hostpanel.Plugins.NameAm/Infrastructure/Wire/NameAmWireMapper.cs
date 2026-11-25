using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>
/// The one place the plugin's own values are turned into the spelling of Name.am, and the plan words of Name.am are
/// turned back.
/// </summary>
internal static class NameAmWireMapper
{
    /// <summary>The behaviour Name.am gives a registration plan.</summary>
    public const string RegisterBehavior = "register";

    /// <summary>The behaviour Name.am gives a transfer plan.</summary>
    public const string TransferBehavior = "transfer";

    /// <summary>The behaviour Name.am gives a renewal plan.</summary>
    public const string RenewBehavior = "renew";

    /// <summary>The cart item type that buys a new registration.</summary>
    private const string RegistrationItemType = "domain_registration";

    /// <summary>The cart item type that buys an incoming transfer.</summary>
    private const string TransferItemType = "domain_transfer";

    /// <summary>The cart item type that buys a renewal.</summary>
    private const string RenewalItemType = "domain_renew";

    /// <summary>The write action Name.am expects on each record of a zone that is replaced as a whole.</summary>
    private const string CreateRecordAction = "CREATE";

    /// <summary>Reads the behaviour of a plan as listed in the product list.</summary>
    /// <param name="behavior">The text Name.am gave; may be absent.</param>
    /// <returns>
    /// The kind of purchase the plan is for, or <see langword="null"/> for a behaviour the plugin does not buy.
    /// </returns>
    public static NameAmPurchaseKind? KindOfBehavior(string? behavior)
    {
        if (string.Equals(behavior, RegisterBehavior, StringComparison.OrdinalIgnoreCase))
        {
            return NameAmPurchaseKind.Registration;
        }

        if (string.Equals(behavior, TransferBehavior, StringComparison.OrdinalIgnoreCase))
        {
            return NameAmPurchaseKind.Transfer;
        }

        if (string.Equals(behavior, RenewBehavior, StringComparison.OrdinalIgnoreCase))
        {
            return NameAmPurchaseKind.Renewal;
        }

        return null;
    }

    /// <summary>
    /// Builds the cart item of a purchase. A renewal is bought on the renew plan, not on the register plan of the same
    /// term.
    /// </summary>
    /// <param name="purchase">The purchase.</param>
    /// <returns>The item for the cart.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind of the purchase is not known.</exception>
    public static NameAmPurchaseItemWire ToItem(NameAmPurchase purchase)
    {
        var (itemType, behavior) = purchase.Kind switch
        {
            NameAmPurchaseKind.Registration => (RegistrationItemType, RegisterBehavior),
            NameAmPurchaseKind.Transfer => (TransferItemType, TransferBehavior),
            NameAmPurchaseKind.Renewal => (RenewalItemType, RenewBehavior),
            _ => throw new ArgumentOutOfRangeException(nameof(purchase), purchase.Kind, "The kind is not known."),
        };

        var (registrant, administrative, technical, billing) = ToRoleBlocks(purchase.Contact, purchase.Roles);
        var nameServers = purchase.Nameservers.Count == 0 ? null : ToNameServers(purchase.Nameservers);

        return new NameAmPurchaseItemWire(
            purchase.Domain.Tld,
            itemType,
            purchase.Domain.Full,
            new NameAmPlanWire($"{purchase.Years}_year_{behavior}"),
            purchase.TransferCode,
            registrant,
            administrative,
            technical,
            billing,
            nameServers);
    }

    /// <summary>Builds the body of a change of a domain.</summary>
    /// <param name="change">The change; see <see cref="NameAmDomainChange"/> for the members it sets together.</param>
    /// <returns>The body, which carries only the members that change.</returns>
    public static NameAmDomainUpdateWire ToUpdate(NameAmDomainChange change)
    {
        var (registrant, administrative, technical, billing) = ToRoleBlocks(change.Contact, change.Roles);
        var nameServers = change.Nameservers is null ? null : ToNameServers(change.Nameservers);
        var records = change.Zone?.Select(ToRecord).ToList();
        var dnsSec = change.DnsSec?.Select(ToDsRecord).ToList();

        return new NameAmDomainUpdateWire(
            change.WhoisPrivacy,
            change.TransferLock,
            change.AutoRenew,
            nameServers,
            records,
            registrant,
            administrative,
            technical,
            billing,
            dnsSec);
    }

    /// <summary>Builds the contact block of a role.</summary>
    /// <param name="contact">The contact.</param>
    /// <returns>
    /// The block; an absent organisation or second address line is an empty text, as Name.am expects.
    /// </returns>
    public static NameAmContactWire ToContact(RegistrarContact contact)
    {
        return new NameAmContactWire(
            contact.FirstName,
            contact.LastName,
            $"{contact.FirstName} {contact.LastName}".Trim(),
            contact.Organization ?? string.Empty,
            contact.Email,
            contact.Phone,
            contact.Address1,
            contact.Address2 ?? string.Empty,
            contact.City,
            contact.State,
            contact.PostalCode,
            contact.Country);
    }

    /// <summary>
    /// Builds the contact blocks of the four roles of a domain. A role the host gave no contact for takes the
    /// registrant, which is what Name.am has always been sent for every role.
    /// </summary>
    /// <param name="registrant">The registrant contact, or <see langword="null"/> when the call carries no contact.</param>
    /// <param name="roles">The contacts of the other roles, or <see langword="null"/> when there are none.</param>
    /// <returns>The four blocks, all absent when there is no registrant.</returns>
    private static (
        NameAmContactWire? Registrant,
        NameAmContactWire? Administrative,
        NameAmContactWire? Technical,
        NameAmContactWire? Billing) ToRoleBlocks(RegistrarContact? registrant, RegistrarRoleContacts? roles)
    {
        if (registrant is null)
        {
            return (null, null, null, null);
        }

        var others = roles ?? RegistrarRoleContacts.None;
        return (
            ToContact(registrant),
            ToContact(others.AdminOr(registrant)),
            ToContact(others.TechnicalOr(registrant)),
            ToContact(others.BillingOr(registrant)));
    }

    /// <summary>Builds the record of a DNSSEC write.</summary>
    /// <param name="record">The delegation signer record.</param>
    /// <returns>The record, in force.</returns>
    private static NameAmDsRecordWire ToDsRecord(RegistrarDsRecord record)
    {
        return new NameAmDsRecordWire(true, record.KeyTag, record.Algorithm, record.DigestType, record.Digest);
    }

    /// <summary>Builds the record of a zone write.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The record, as a create of the complete set.</returns>
    private static NameAmDnsRecordWire ToRecord(NameAmZoneRecord record)
    {
        return new NameAmDnsRecordWire(
            record.Type,
            record.Host,
            record.Value,
            record.Ttl,
            CreateRecordAction,
            record.Priority);
    }

    /// <summary>Builds the nameserver list.</summary>
    /// <param name="nameservers">The host names, in order.</param>
    /// <returns>The list in the shape Name.am expects.</returns>
    private static List<NameAmNameServerWire> ToNameServers(IReadOnlyList<string> nameservers)
    {
        return nameservers.Select(hostname => new NameAmNameServerWire(hostname)).ToList();
    }
}
