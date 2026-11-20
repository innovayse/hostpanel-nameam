using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using ActionResult = Hostpanel.Sdk.Plugins.Results.OperationResult<Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// The operations on a domain the account holds: the nameservers, the WHOIS privacy and transfer lock switches, the
/// authorization code, the contact and the WHOIS lookup. Name.am changes a domain with one call that sets the wanted
/// state, so a repeat of a change ends in the same state and is answered as a success.
/// </summary>
internal sealed class NameAmDomainOperations
{
    /// <summary>The name shown as the registrar that holds every domain of the account.</summary>
    public const string RegistrarName = "Name.am";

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

    /// <summary>Replaces the contact of every role of a domain.</summary>
    /// <param name="context">The account, the domain and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal; an incomplete contact is refused without a request.</returns>
    public async Task<ActionResult> SetContactAsync(RegistrarContactContext context, CancellationToken ct)
    {
        var contact = context.Contact;
        if (!contact.IsCompleteForPurchase())
        {
            return ActionResult.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var change = NameAmDomainChange.ForContact(contact);
        return await ChangeAsync(
            context.Connection,
            context.Domain.Name,
            change,
            RegistrarRefusalReason.ContactInvalid,
            ct);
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
