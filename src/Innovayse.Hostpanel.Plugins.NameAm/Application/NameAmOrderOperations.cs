using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// The operations that sell and renew domains: the availability check, a registration, an incoming transfer, a renewal,
/// the check on a domain that is not live yet and the price list. A purchase is repeated by the host after a lost
/// answer, so each one first asks Name.am whether the account already holds the domain and never buys twice.
/// </summary>
internal sealed class NameAmOrderOperations
{
    /// <summary>Opens the session every operation needs.</summary>
    private readonly NameAmSessionRunner _runner;

    /// <summary>Structured logger; it is given no account, address, contact or domain.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NameAmOrderOperations"/> class.</summary>
    /// <param name="runner">Opens the session every operation needs.</param>
    /// <param name="logger">Structured logger.</param>
    public NameAmOrderOperations(NameAmSessionRunner runner, ILogger logger)
    {
        _runner = runner;
        _logger = logger;
    }

    /// <summary>Checks whether a domain name can be registered.</summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The availability, or a refusal for a name that has no top level domain.</returns>
    public async Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.TldNotSupported);
        }

        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var available = await session.CheckAvailabilityAsync(name, ct);
                return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(
                    new RegistrarAvailability(available));
            },
            ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>
    /// Registers a domain, or answers the one the account already holds. The WHOIS privacy choice is refused, not
    /// dropped: no cart field of Name.am that carries it is known, and a domain bought without the privacy the customer
    /// paid for would expose the registrant. Extended attributes and role contacts that differ from the registrant are
    /// refused for the same reason (<see cref="NameAmUnsupportedInput"/>): a domain registered without what the
    /// registry asked for is not what was ordered. The automatic renewal choice is not refused: Name.am has no automatic
    /// renewal, and the host renews the domain by itself with its own renewals, so the choice needs nothing from the
    /// registrar.
    /// </summary>
    /// <param name="context">The account, the name, the term, the choices, the nameservers and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, already applied for a domain the account holds, or a refusal; the reason is
    /// <see cref="RegistrarRefusalReason.Other"/> when WHOIS privacy, an extended attribute or a role contact is asked
    /// for.
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.TldNotSupported);
        }

        if (context.WhoisPrivacy)
        {
            _logger.LogWarning("A registration asks for WHOIS privacy; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        if (NameAmUnsupportedInput.IsAsked(context.Contact, context.RoleContacts, context.ExtendedAttributes))
        {
            _logger.LogWarning("A registration carries extended attributes or role contacts; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var contact = context.Contact;
        if (!contact.IsCompleteForPurchase())
        {
            _logger.LogWarning("The registrant contact of a registration is incomplete; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        if (context.Years < 1)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        IReadOnlyList<string> nameservers = [.. context.Nameservers];
        var purchase = new NameAmPurchase(
            NameAmPurchaseKind.Registration,
            name,
            context.Years,
            contact,
            null,
            nameservers);

        // In test mode Name.am never activates the domain, so there is nothing to poll for.
        var polls = !context.Connection.TestMode;
        return await _runner.RunAsync(
            context.Connection,
            session => PlaceAsync(session, purchase, polls, RegistrarRefusalReason.DomainUnavailable, ct),
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>
    /// Starts an incoming transfer, or answers the one the account already holds. The WHOIS privacy choice is refused,
    /// not dropped, and so are extended attributes, for the reason given at <see cref="RegisterAsync"/>. A transfer
    /// context carries no automatic renewal choice.
    /// </summary>
    /// <param name="context">The account, the name, the authorization code, the choice and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, already applied for a domain the account holds, or a refusal; the reason is
    /// <see cref="RegistrarRefusalReason.Other"/> when WHOIS privacy, an extended attribute or a role contact is asked
    /// for.
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.TldNotSupported);
        }

        if (string.IsNullOrWhiteSpace(context.EppCode))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.EppCodeInvalid);
        }

        if (context.WhoisPrivacy)
        {
            _logger.LogWarning("A transfer asks for WHOIS privacy; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        if (NameAmUnsupportedInput.IsAsked(context.Contact, context.RoleContacts, context.ExtendedAttributes))
        {
            _logger.LogWarning("A transfer carries extended attributes or role contacts; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var contact = context.Contact;
        if (!contact.IsCompleteForPurchase())
        {
            _logger.LogWarning("The registrant contact of a transfer is incomplete; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var purchase = new NameAmPurchase(
            NameAmPurchaseKind.Transfer,
            name,
            NameAmPurchase.TransferTermYears,
            contact,
            context.EppCode,
            []);

        // A transfer takes days at the registrars, in test mode too, so the host always polls for it.
        return await _runner.RunAsync(
            context.Connection,
            session => PlaceAsync(session, purchase, true, RegistrarRefusalReason.TransferNotAllowed, ct),
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>
    /// Renews a domain. The answer of Name.am carries no expiry, so a repeat after a lost answer is told apart by the
    /// expiry the domain list shows against the one the host held before the first call. When the host holds an expiry
    /// and Name.am lists the domain without one, the two cannot be compared: nothing is bought and the renewal is
    /// refused as <see cref="RegistrarRefusalReason.Other"/>, so the host reports it instead of retrying for ever.
    /// </summary>
    /// <remarks>
    /// The SDK lets the host call without the expiry it held (<see cref="RegistrarRenewContext.CurrentExpiresAt"/> is
    /// <see langword="null"/>). There is then nothing to compare, so the domain is renewed at once, and a repeat of
    /// that call after an answer that was lost renews and charges again. Only a host that sends the expiry it held gets
    /// the protection against a repeated charge.
    /// </remarks>
    /// <param name="context">The account, the domain, the years and the expiry the host held.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, already applied for a domain that was renewed, not found for a domain the account does not hold, or a
    /// refusal.
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.Domain.Name);
        if (name is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
        }

        if (context.Years < 1)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var purchase = new NameAmPurchase(NameAmPurchaseKind.Renewal, name, context.Years, null, null, []);
        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var domain = await session.FindDomainAsync(name, ct);
                if (domain is null)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
                }

                if (HoldsExpiryTheListLacks(context, domain))
                {
                    _logger.LogWarning("A renewal cannot be checked against a list with no expiry; nothing was bought.");
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
                }

                if (IsAlreadyRenewed(context, domain))
                {
                    return AlreadyRenewed(name.Full, domain);
                }

                var outcome = await session.PurchaseAsync(purchase, ct);
                if (outcome == NameAmWriteOutcome.Accepted)
                {
                    // The answer carries no expiry: reporting none lets the host extend the one it holds, where now
                    // plus the years would cost an early renewal its remaining days.
                    var order = new RegistrarOrder(name.Full, null, false);
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(order);
                }

                // A refusal can be an earlier attempt of the same renewal whose answer was lost, so the account is read
                // again before the renewal is refused. Out of funds or not allowed says nothing about an earlier
                // attempt.
                if (outcome is NameAmWriteOutcome.Declined or NameAmWriteOutcome.DomainUnavailable)
                {
                    var listed = await session.FindDomainAsync(name, ct);
                    if (listed is not null && IsAlreadyRenewed(context, listed))
                    {
                        _logger.LogWarning(
                            "Name.am refused a renewal but the listed expiry shows it went through; it is done.");
                        return AlreadyRenewed(name.Full, listed);
                    }
                }

                // Holding the domain says nothing about whether it was renewed, so a refusal is never turned into a
                // success without the expiry showing it.
                var reason = NameAmOutcomes.ReasonForPurchase(outcome, RegistrarRefusalReason.DomainUnavailable);
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
            },
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>Asks whether a registration or a transfer that was accepted is live now.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, still polling until Name.am reports the domain active, or not found while the account does not list
    /// it.
    /// </returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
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
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
                }

                var order = new RegistrarOrder(context.Domain.Name, domain.ExpiresAt, !domain.IsActive);
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(order);
            },
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused,
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound,
            ct);
    }

    /// <summary>Reads the price list of Name.am.</summary>
    /// <param name="context">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per top level domain that has a usable price.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var products = await session.GetProductsAsync(ct);
                var priced = products.Select(product => product.ToPrices()).OfType<NameAmTldPrices>();
                IReadOnlyList<RegistrarTldPricing> pricing = [.. priced.Select(ToRegistrar)];
                return ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Done(pricing);
            },
            ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>
    /// Buys a registration or a transfer unless the account already holds the domain. A refusal can be an earlier
    /// attempt of the same order whose answer was lost, so after one the account is read again before the order is
    /// refused.
    /// </summary>
    /// <param name="session">The signed in session.</param>
    /// <param name="purchase">The item to buy.</param>
    /// <param name="polls">Whether the host must poll until the domain is active.</param>
    /// <param name="unavailable">The reason for a name that cannot be bought.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order or the refusal.</returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> PlaceAsync(
        INameAmSession session,
        NameAmPurchase purchase,
        bool polls,
        RegistrarRefusalReason unavailable,
        CancellationToken ct)
    {
        var name = purchase.Domain.Full;
        var held = await session.FindDomainAsync(purchase.Domain, ct);
        if (held is not null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(HeldOrder(name, held, polls));
        }

        var outcome = await session.PurchaseAsync(purchase, ct);
        if (outcome == NameAmWriteOutcome.Accepted)
        {
            // The answer carries no expiry; the check on the pending order reports it once the domain is live.
            var order = new RegistrarOrder(name, null, polls);
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(order);
        }

        // Out of funds or not allowed says nothing about an earlier attempt; any other refusal might be one.
        if (outcome is not (NameAmWriteOutcome.InsufficientFunds or NameAmWriteOutcome.NotAuthorised))
        {
            held = await session.FindDomainAsync(purchase.Domain, ct);
            if (held is not null)
            {
                _logger.LogWarning(
                    "Name.am refused an order but the account already holds the domain; it counts as placed.");
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(HeldOrder(name, held, polls));
            }
        }

        var reason = NameAmOutcomes.ReasonForPurchase(outcome, unavailable);
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
    }

    /// <summary>Builds the order for a domain the account already holds.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="held">The domain as the account lists it.</param>
    /// <param name="polls">Whether the host polls for this kind of order.</param>
    /// <returns>The order; it still polls while the domain is not live.</returns>
    private static RegistrarOrder HeldOrder(string name, NameAmDomain held, bool polls)
    {
        return new RegistrarOrder(name, held.ExpiresAt, polls && !held.IsActive);
    }

    /// <summary>
    /// Tells whether the host holds an expiry that the domain list cannot be compared with, because it lists the domain
    /// without one. Renewing blind could charge twice, so such a renewal is not bought.
    /// </summary>
    /// <param name="context">The renewal.</param>
    /// <param name="domain">The domain as the account lists it.</param>
    /// <returns><see langword="true"/> when the host holds an expiry and the list shows none.</returns>
    private static bool HoldsExpiryTheListLacks(RegistrarRenewContext context, NameAmDomain domain)
    {
        return context.CurrentExpiresAt is not null && domain.ExpiresAt is null;
    }

    /// <summary>
    /// Tells whether the listed expiry already covers the years of a renewal on top of the expiry the host held.
    /// </summary>
    /// <param name="context">The renewal.</param>
    /// <param name="domain">The domain as the account lists it.</param>
    /// <returns>
    /// <see langword="true"/> when an earlier call of this renewal evidently went through; <see langword="false"/> when
    /// it did not, and also when the host held no expiry or the list shows none, because then there is nothing to
    /// compare.
    /// </returns>
    private static bool IsAlreadyRenewed(RegistrarRenewContext context, NameAmDomain domain)
    {
        return context.CurrentExpiresAt is { } before
            && domain.ExpiresAt is { } listed
            && listed >= before.AddYears(context.Years);
    }

    /// <summary>Builds the order for a domain whose renewal already went through.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="domain">The domain as the account lists it.</param>
    /// <returns>The order, already applied, with the expiry the account lists.</returns>
    private static ValueResult<RegistrarOrder, RegistrarRefusalReason> AlreadyRenewed(string name, NameAmDomain domain)
    {
        var renewed = new RegistrarOrder(name, domain.ExpiresAt, false);
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(renewed);
    }

    /// <summary>Converts the prices of one top level domain to the shape of the host.</summary>
    /// <param name="prices">The prices.</param>
    /// <returns>The pricing entry.</returns>
    private static RegistrarTldPricing ToRegistrar(NameAmTldPrices prices)
    {
        return new RegistrarTldPricing(
            prices.Tld,
            NameAmTldPrices.Currency,
            prices.Register,
            prices.Transfer,
            prices.Renew);
    }
}
