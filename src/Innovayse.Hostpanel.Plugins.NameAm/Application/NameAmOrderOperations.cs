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
/// <remarks>
/// The cart of Name.am has no field for WHOIS privacy, so a registration that asks for it buys the domain first and
/// then sets the switch on it. When that change is not accepted the operation throws, because the domain is bought but
/// the host creates no row for a refusal: the host repeats the call, which finds the domain, buys nothing and sets the
/// switch again. The automatic renewal of Name.am is never switched on by a registration, because the host renews its
/// domains itself (see <see cref="RegisterAsync"/>).
/// </remarks>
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
    /// <returns>
    /// The availability, with the reason Name.am states for a name it does not accept or one that is premium, or a
    /// refusal for a name that has no top level domain.
    /// </returns>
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
                var availability = await session.CheckAvailabilityAsync(name, ct);
                return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(ToRegistrar(availability));
            },
            ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>
    /// Registers a domain, or answers the one the account already holds. The contacts of the administrative, technical
    /// and billing roles are sent as the host gives them. WHOIS privacy is turned on after the purchase when it is asked
    /// for, because the cart has no field for it. The automatic renewal of Name.am is not switched on here: the host
    /// raises the renewal invoice of a domain with automatic renewal and renews it through <see cref="RenewAsync"/>
    /// once it is paid, so a renewal by Name.am as well would charge the account twice. Only an explicit
    /// <c>SetAutoRenewAsync</c> call changes that switch. Extended attributes are refused, not dropped, because no field
    /// of Name.am that carries them is documented (<see cref="NameAmUnsupportedInput"/>): a domain registered without
    /// what the registry asked for is not what was ordered.
    /// </summary>
    /// <param name="context">The account, the name, the term, the choices, the nameservers and the contacts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, already applied for a domain the account holds, or a refusal; the reason is
    /// <see cref="RegistrarRefusalReason.Other"/> when an extended attribute is asked for, and
    /// <see cref="RegistrarRefusalReason.ContactInvalid"/> when a contact is incomplete.
    /// </returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// The domain is bought or held but Name.am did not take the WHOIS privacy switch, so the order is not known to be
    /// complete; the host repeats the call.
    /// </exception>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.TldNotSupported);
        }

        if (NameAmUnsupportedInput.AsksForExtendedAttributes(context.ExtendedAttributes))
        {
            _logger.LogWarning("A registration carries extended attributes; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var contact = context.Contact;
        if (!contact.IsCompleteForPurchase() || !context.RoleContacts.AreCompleteForPurchase())
        {
            _logger.LogWarning("A contact of a registration is incomplete; nothing was ordered.");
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
            context.RoleContacts,
            null,
            nameservers);
        var settings = context.WhoisPrivacy ? NameAmDomainChange.ForWhoisPrivacy(true) : null;

        return await _runner.RunAsync(
            context.Connection,
            session => PlaceAsync(session, purchase, RegistrarRefusalReason.DomainUnavailable, settings, ct),
            ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused,
            ct);
    }

    /// <summary>
    /// Starts an incoming transfer, or answers the one the account already holds. The contacts of the other roles are
    /// sent as the host gives them. The WHOIS privacy choice is refused, not dropped: a transfer takes days, and while
    /// it runs the domain is not yet one the account can change, so the switch cannot be set after the purchase, and a
    /// domain moved without the privacy the customer paid for would expose the registrant. Extended attributes are
    /// refused for the reason given at <see cref="RegisterAsync"/>. A transfer context carries no automatic renewal
    /// choice.
    /// </summary>
    /// <param name="context">The account, the name, the authorization code, the choice and the contacts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, already applied for a domain the account holds, or a refusal; the reason is
    /// <see cref="RegistrarRefusalReason.Other"/> when WHOIS privacy or an extended attribute is asked for, and
    /// <see cref="RegistrarRefusalReason.ContactInvalid"/> when a contact is incomplete.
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

        if (NameAmUnsupportedInput.AsksForExtendedAttributes(context.ExtendedAttributes))
        {
            _logger.LogWarning("A transfer carries extended attributes; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var contact = context.Contact;
        if (!contact.IsCompleteForPurchase() || !context.RoleContacts.AreCompleteForPurchase())
        {
            _logger.LogWarning("A contact of a transfer is incomplete; nothing was ordered.");
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var purchase = new NameAmPurchase(
            NameAmPurchaseKind.Transfer,
            name,
            NameAmPurchase.TransferTermYears,
            contact,
            context.RoleContacts,
            context.EppCode,
            []);

        // A transfer takes days at the registrars, so the host always polls for it.
        return await _runner.RunAsync(
            context.Connection,
            session => PlaceAsync(session, purchase, RegistrarRefusalReason.TransferNotAllowed, null, ct),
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

        var purchase = new NameAmPurchase(
            NameAmPurchaseKind.Renewal,
            name,
            context.Years,
            null,
            RegistrarRoleContacts.None,
            null,
            []);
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
    /// Buys a registration or a transfer unless the account already holds the domain, then sets the switches that were
    /// asked for. A refusal can be an earlier attempt of the same order whose answer was lost, so after one the account
    /// is read again before the order is refused. The host polls until the domain is active for every order placed
    /// here, because Name.am answers a purchase before the domain is live.
    /// </summary>
    /// <param name="session">The signed in session.</param>
    /// <param name="purchase">The item to buy.</param>
    /// <param name="unavailable">The reason for a name that cannot be bought.</param>
    /// <param name="settings">
    /// The switches to set on the domain once it is bought or found held, or <see langword="null"/> when none was
    /// asked for.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order or the refusal.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// The switches were asked for and Name.am did not take them.
    /// </exception>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> PlaceAsync(
        INameAmSession session,
        NameAmPurchase purchase,
        RegistrarRefusalReason unavailable,
        NameAmDomainChange? settings,
        CancellationToken ct)
    {
        var name = purchase.Domain.Full;
        var held = await session.FindDomainAsync(purchase.Domain, ct);
        if (held is not null)
        {
            var heldOrder = ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                HeldOrder(name, held));
            return await ApplySettingsAsync(session, purchase.Domain, settings, heldOrder, ct);
        }

        var outcome = await session.PurchaseAsync(purchase, ct);
        if (outcome == NameAmWriteOutcome.Accepted)
        {
            // The answer carries no expiry; the check on the pending order reports it once the domain is live.
            var order = new RegistrarOrder(name, null, true);
            var placed = ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(order);
            return await ApplySettingsAsync(session, purchase.Domain, settings, placed, ct);
        }

        // Out of funds or not allowed says nothing about an earlier attempt; any other refusal might be one.
        if (outcome is not (NameAmWriteOutcome.InsufficientFunds or NameAmWriteOutcome.NotAuthorised))
        {
            held = await session.FindDomainAsync(purchase.Domain, ct);
            if (held is not null)
            {
                _logger.LogWarning(
                    "Name.am refused an order but the account already holds the domain; it counts as placed.");
                var heldOrder = ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                    HeldOrder(name, held));
                return await ApplySettingsAsync(session, purchase.Domain, settings, heldOrder, ct);
            }
        }

        var reason = NameAmOutcomes.ReasonForPurchase(outcome, unavailable);
        return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Sets the switches an order asked for on the domain it placed. Name.am takes them in the same change that every
    /// other switch uses, so a repeat of the order ends in the same state. When Name.am does not take the change, for
    /// example while a new domain is still pending, the call throws and does not refuse: the domain is bought, and the
    /// host creates no row for a refusal, so the repeat that finds the domain and sets the switch is the only way the
    /// order can end complete.
    /// </summary>
    /// <param name="session">The signed in session.</param>
    /// <param name="domain">The domain that was bought or is held.</param>
    /// <param name="settings">The switches to set, or <see langword="null"/> when none was asked for.</param>
    /// <param name="placed">The answer of the order when the switches are set, or when there are none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <paramref name="placed"/> when the switches are set or none was asked for.
    /// </returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// Name.am did not take the change, so the order is not reported as done while the privacy the customer paid for is
    /// off.
    /// </exception>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> ApplySettingsAsync(
        INameAmSession session,
        NameAmDomainName domain,
        NameAmDomainChange? settings,
        ValueResult<RegistrarOrder, RegistrarRefusalReason> placed,
        CancellationToken ct)
    {
        if (settings is null)
        {
            return placed;
        }

        var outcome = await session.UpdateDomainAsync(domain, settings, ct);
        if (outcome == NameAmWriteOutcome.Accepted)
        {
            return placed;
        }

        _logger.LogWarning("Name.am took the order but not the switches that came with it; the host repeats the call.");
        throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.SettingsNotApplied);
    }

    /// <summary>Builds the order for a domain the account already holds.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="held">The domain as the account lists it.</param>
    /// <returns>The order; it still polls while the domain is not live.</returns>
    private static RegistrarOrder HeldOrder(string name, NameAmDomain held)
    {
        return new RegistrarOrder(name, held.ExpiresAt, !held.IsActive);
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

    /// <summary>Converts what the availability check says about a name to the shape of the host.</summary>
    /// <param name="availability">What Name.am said.</param>
    /// <returns>
    /// The availability. A name Name.am does not accept as valid carries the reason invalid. An available premium name
    /// is reported as not available, with the reason premium: it costs more than the standard price of its suffix, and
    /// the check answer states no currency for that price, so the plugin cannot sell it at a price it can name.
    /// </returns>
    private static RegistrarAvailability ToRegistrar(NameAmAvailability availability)
    {
        if (!availability.IsValid)
        {
            return new RegistrarAvailability(false) { Reason = RegistrarAvailabilityReason.InvalidName };
        }

        if (availability.IsAvailable && availability.IsPremium)
        {
            return new RegistrarAvailability(false) { Reason = RegistrarAvailabilityReason.Premium };
        }

        return new RegistrarAvailability(availability.IsAvailable);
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
