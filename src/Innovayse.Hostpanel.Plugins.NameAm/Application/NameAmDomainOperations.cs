using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using ActionResult = Hostpanel.Sdk.Plugins.Results.OperationResult<Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// The operations on a domain the account holds: the nameservers, the WHOIS privacy, automatic renewal and transfer
/// lock switches, the authorization code, the contacts, the DNSSEC records, the WHOIS lookup and the list of the
/// domains. Name.am changes a domain with one call that sets the wanted state, so a repeat of a change ends in the same
/// state and is answered as a success.
/// </summary>
internal sealed class NameAmDomainOperations
{
    /// <summary>The name shown as the registrar that holds every domain of the account.</summary>
    public const string RegistrarName = "Name.am";

    /// <summary>The number of the first page of the domain list.</summary>
    private const int FirstPage = 1;

    /// <summary>Opens the session every operation needs.</summary>
    private readonly NameAmSessionRunner _runner;

    /// <summary>Initializes a new instance of the <see cref="NameAmDomainOperations"/> class.</summary>
    /// <param name="runner">Opens the session every operation needs.</param>
    public NameAmDomainOperations(NameAmSessionRunner runner)
    {
        _runner = runner;
    }

    /// <summary>Replaces the nameservers of a domain.</summary>
    /// <param name="context">The account, the domain and the complete list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, not found, or a refusal; an empty list or a blank nameserver is refused without a request, because it
    /// would leave the domain without a delegation.
    /// </returns>
    public async Task<ActionResult> SetNameserversAsync(RegistrarNameserversContext context, CancellationToken ct)
    {
        if (context.Nameservers.Count == 0 || context.Nameservers.Any(string.IsNullOrWhiteSpace))
        {
            return ActionResult.Refused(RegistrarRefusalReason.NameserverInvalid);
        }

        IReadOnlyList<string> nameservers = [.. context.Nameservers.Select(nameserver => nameserver.Trim())];
        var change = NameAmDomainChange.ForNameservers(nameservers);
        return await ChangeAsync(
            context.Connection,
            context.Domain.Name,
            change,
            RegistrarRefusalReason.NameserverInvalid,
            ct);
    }

    /// <summary>Switches the WHOIS privacy of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    public async Task<ActionResult> SetWhoisPrivacyAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        var change = NameAmDomainChange.ForWhoisPrivacy(context.Enabled);
        return await ChangeAsync(context.Connection, context.Domain.Name, change, RegistrarRefusalReason.Other, ct);
    }

    /// <summary>Switches the automatic renewal of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    public async Task<ActionResult> SetAutoRenewAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        var change = NameAmDomainChange.ForAutoRenew(context.Enabled);
        return await ChangeAsync(context.Connection, context.Domain.Name, change, RegistrarRefusalReason.Other, ct);
    }

    /// <summary>Switches the transfer lock of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    public async Task<ActionResult> SetRegistrarLockAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        var change = NameAmDomainChange.ForTransferLock(context.Enabled);
        return await ChangeAsync(context.Connection, context.Domain.Name, change, RegistrarRefusalReason.Other, ct);
    }

    /// <summary>
    /// Prepares an outgoing transfer by unlocking the domain; the code is then read with <see cref="GetEppCodeAsync"/>.
    /// </summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    public async Task<ActionResult> InitiateOutgoingTransferAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        var change = NameAmDomainChange.ForTransferLock(false);
        return await ChangeAsync(
            context.Connection,
            context.Domain.Name,
            change,
            RegistrarRefusalReason.TransferNotAllowed,
            ct);
    }

    /// <summary>Reads the authorization code of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The code, not found, or a refusal when Name.am gave no code for a domain it holds.</returns>
    public async Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (session, name) =>
            {
                var answer = await session.GetTransferCodeAsync(name, ct);
                if (answer.Outcome == NameAmLookupOutcome.NotFound)
                {
                    return ValueResult<RegistrarEppCode, RegistrarRefusalReason>.NotFound();
                }

                if (string.IsNullOrWhiteSpace(answer.Code))
                {
                    return ValueResult<RegistrarEppCode, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
                }

                return ValueResult<RegistrarEppCode, RegistrarRefusalReason>.Done(new RegistrarEppCode(answer.Code));
            },
            ValueResult<RegistrarEppCode, RegistrarRefusalReason>.Refused,
            ValueResult<RegistrarEppCode, RegistrarRefusalReason>.NotFound,
            ct);
    }

    /// <summary>Reads the registrant contact of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The contact, or not found when the account does not hold the domain or Name.am shows no contact.
    /// </returns>
    public async Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (session, name) =>
            {
                var domain = await session.FindDomainAsync(name, ct);
                var registrant = domain?.Registrant;
                return registrant is null
                    ? ValueResult<RegistrarContact, RegistrarRefusalReason>.NotFound()
                    : ValueResult<RegistrarContact, RegistrarRefusalReason>.Done(registrant);
            },
            ValueResult<RegistrarContact, RegistrarRefusalReason>.Refused,
            ValueResult<RegistrarContact, RegistrarRefusalReason>.NotFound,
            ct);
    }

    /// <summary>
    /// Replaces the contacts of a domain: the registrant, and the administrative, technical and billing contacts the
    /// host gives, each role without one taking the registrant.
    /// </summary>
    /// <param name="context">The account, the domain and the contacts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, not found, or a refusal; an incomplete contact or an extended attribute is refused without a request (see
    /// <see cref="NameAmUnsupportedInput"/>).
    /// </returns>
    public async Task<ActionResult> SetContactAsync(RegistrarContactContext context, CancellationToken ct)
    {
        if (NameAmUnsupportedInput.AsksForExtendedAttributes(context.ExtendedAttributes))
        {
            return ActionResult.Refused(RegistrarRefusalReason.Other);
        }

        var contact = context.Contact;
        if (!contact.IsCompleteForPurchase() || !context.RoleContacts.AreCompleteForPurchase())
        {
            return ActionResult.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var change = NameAmDomainChange.ForContact(contact, context.RoleContacts);
        return await ChangeAsync(
            context.Connection,
            context.Domain.Name,
            change,
            RegistrarRefusalReason.ContactInvalid,
            ct);
    }

    /// <summary>Reads the DNSSEC records of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, empty when DNSSEC is off, or not found when the account does not hold the domain.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// The domain lists a DNSSEC record the plugin cannot read: the set is never reported in part, because a record left
    /// out would read as DNSSEC being off.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>> GetDnssecAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (session, name) =>
            {
                var domain = await session.FindDomainAsync(name, ct);
                if (domain is null)
                {
                    return ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.NotFound();
                }

                if (domain.HasUnreadableDnssec)
                {
                    throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.UnreadableDnssec);
                }

                return ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.Done(domain.DnsSec);
            },
            ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.Refused,
            ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>.NotFound,
            ct);
    }

    /// <summary>Replaces the DNSSEC records of a domain.</summary>
    /// <param name="context">The account, the domain and the complete set; an empty set turns DNSSEC off.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    public async Task<ActionResult> SetDnssecAsync(RegistrarDnssecContext context, CancellationToken ct)
    {
        var change = NameAmDomainChange.ForDnsSec(context.Records);
        return await ChangeAsync(context.Connection, context.Domain.Name, change, RegistrarRefusalReason.Other, ct);
    }

    /// <summary>Looks a domain name up in the list of the account.</summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The WHOIS data, or not found when the account does not hold the name.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// Name.am listed the domain without the dates a WHOIS record needs.
    /// </exception>
    public async Task<ValueResult<RegistrarWhois, RegistrarRefusalReason>> GetWhoisAsync(
        RegistrarWhoisContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.DomainName,
            async (session, name) =>
            {
                var domain = await session.FindDomainAsync(name, ct);
                if (domain is null)
                {
                    return ValueResult<RegistrarWhois, RegistrarRefusalReason>.NotFound();
                }

                // No invented dates: a record without them is not a WHOIS answer.
                var createdAt = domain.RegisteredAt;
                var expiresAt = domain.ExpiresAt;
                if (createdAt is null || expiresAt is null)
                {
                    throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.UnreadableWhois);
                }

                var registrant = RegistrantOf(domain.Registrant);
                var whois = new RegistrarWhois(RegistrarName, registrant, createdAt.Value, expiresAt.Value);
                return ValueResult<RegistrarWhois, RegistrarRefusalReason>.Done(whois);
            },
            ValueResult<RegistrarWhois, RegistrarRefusalReason>.Refused,
            ValueResult<RegistrarWhois, RegistrarRefusalReason>.NotFound,
            ct);
    }

    /// <summary>Lists the domains of the account one page at a time.</summary>
    /// <param name="context">The account and the cursor.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The page, with the number of the next page as the cursor and no cursor on the last page. A cursor that is not a
    /// positive whole number is refused as <see cref="RegistrarRefusalReason.Other"/>: the host only sends back a cursor
    /// this plugin gave it, so such a value is a defect, not a path.
    /// </returns>
    public async Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        var page = FirstPage;
        if (context.Cursor is not null
            && (!int.TryParse(context.Cursor, NumberStyles.None, CultureInfo.InvariantCulture, out page)
                || page < FirstPage))
        {
            return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var answer = await session.ListDomainsPageAsync(page, ct);
                IReadOnlyList<RegistrarListedDomain> domains =
                [
                    .. answer.Domains.Select(domain => new RegistrarListedDomain(
                        new RegistrarDomain(domain.Name, domain.Name),
                        domain.ExpiresAt)),
                ];
                var next = answer.HasNext ? (page + 1).ToString(CultureInfo.InvariantCulture) : null;
                return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Done(
                    new RegistrarDomainPage(domains, next));
            },
            ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>Reads the balance of the account from its profile.</summary>
    /// <param name="context">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The balance and its currency, or a refusal when the account is not accepted.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">The profile states no balance the plugin can read.</exception>
    public async Task<ValueResult<RegistrarBalance, RegistrarRefusalReason>> GetBalanceAsync(
        RegistrarBalanceContext context,
        CancellationToken ct)
    {
        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var balance = await session.GetBalanceAsync(ct);
                return ValueResult<RegistrarBalance, RegistrarRefusalReason>.Done(
                    new RegistrarBalance(balance.Currency, balance.Amount));
            },
            ValueResult<RegistrarBalance, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>Sends one change of a domain.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="domainName">The domain name as the host stores it.</param>
    /// <param name="change">What to change.</param>
    /// <param name="declined">The reason when Name.am turns the change down.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    private async Task<ActionResult> ChangeAsync(
        RegistrarConnection connection,
        string domainName,
        NameAmDomainChange change,
        RegistrarRefusalReason declined,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            connection,
            domainName,
            async (session, name) =>
            {
                var outcome = await session.UpdateDomainAsync(name, change, ct);
                return NameAmOutcomes.ResultForChange(outcome, declined);
            },
            ActionResult.Refused,
            ActionResult.NotFound,
            ct);
    }

    /// <summary>Names the registrant the way a WHOIS record shows it: the organisation, or else the person.</summary>
    /// <param name="registrant">The registrant contact, or <see langword="null"/> when Name.am shows none.</param>
    /// <returns>The name; empty when there is no contact.</returns>
    private static string RegistrantOf(RegistrarContact? registrant)
    {
        if (registrant is null)
        {
            return string.Empty;
        }

        return string.IsNullOrWhiteSpace(registrant.Organization)
            ? $"{registrant.FirstName} {registrant.LastName}".Trim()
            : registrant.Organization;
    }
}
