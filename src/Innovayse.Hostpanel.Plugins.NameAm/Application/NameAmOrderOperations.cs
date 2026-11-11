using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Microsoft.Extensions.Logging;
using AvailabilityResult = Hostpanel.Sdk.Plugins.Results.ValueResult<
    Hostpanel.Sdk.Plugins.Registrar.RegistrarAvailability,
    Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;
using OrderResult = Hostpanel.Sdk.Plugins.Results.ValueResult<
    Hostpanel.Sdk.Plugins.Registrar.RegistrarOrder,
    Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;
using PricingResult = Hostpanel.Sdk.Plugins.Results.ValueResult<
    System.Collections.Generic.IReadOnlyList<Hostpanel.Sdk.Plugins.Registrar.RegistrarTldPricing>,
    Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;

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
    public async Task<AvailabilityResult> CheckAvailabilityAsync(RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return AvailabilityResult.Refused(RegistrarRefusalReason.TldNotSupported);
        }

        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var available = await session.CheckAvailabilityAsync(name, ct);
                return AvailabilityResult.Done(new RegistrarAvailability(available));
            },
            AvailabilityResult.Refused,
            ct);
    }

    /// <summary>Registers a domain, or answers the one the account already holds.</summary>
    /// <param name="context">The account, the name, the term, the nameservers and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, already applied for a domain the account holds, or a refusal.</returns>
    public async Task<OrderResult> RegisterAsync(RegistrarRegisterContext context, CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return OrderResult.Refused(RegistrarRefusalReason.TldNotSupported);
        }

        var contact = NameAmContactMapper.From(context.Contact);
        if (!contact.IsCompleteForPurchase())
        {
            _logger.LogWarning("The registrant contact of a registration is incomplete; nothing was ordered.");
            return OrderResult.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        if (context.Years < 1)
        {
            return OrderResult.Refused(RegistrarRefusalReason.Other);
        }

        var purchase = new NameAmPurchase(NameAmPurchaseKind.Registration, name, context.Years, contact, null,
            [.. context.Nameservers]);

        // In test mode Name.am never activates the domain, so there is nothing to poll for.
        return await _runner.RunAsync(
            context.Connection,
            session => PlaceAsync(session, purchase, !context.Connection.TestMode,
                RegistrarRefusalReason.DomainUnavailable, ct),
            OrderResult.Refused,
            ct);
    }

    /// <summary>Starts an incoming transfer, or answers the one the account already holds.</summary>
    /// <param name="context">The account, the name, the authorization code and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, already applied for a domain the account holds, or a refusal.</returns>
    public async Task<OrderResult> TransferAsync(RegistrarTransferContext context, CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.DomainName);
        if (name is null)
        {
            return OrderResult.Refused(RegistrarRefusalReason.TldNotSupported);
        }

        if (string.IsNullOrWhiteSpace(context.EppCode))
        {
            return OrderResult.Refused(RegistrarRefusalReason.EppCodeInvalid);
        }

        var contact = NameAmContactMapper.From(context.Contact);
        if (!contact.IsCompleteForPurchase())
        {
            _logger.LogWarning("The registrant contact of a transfer is incomplete; nothing was ordered.");
            return OrderResult.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var purchase = new NameAmPurchase(
            NameAmPurchaseKind.Transfer, name, NameAmPurchase.TransferTermYears, contact, context.EppCode, []);

        // A transfer takes days at the registrars, in test mode too, so the host always polls for it.
        return await _runner.RunAsync(
            context.Connection,
            session => PlaceAsync(session, purchase, true, RegistrarRefusalReason.TransferNotAllowed, ct),
            OrderResult.Refused,
            ct);
    }

    /// <summary>
    /// Renews a domain. The answer of Name.am carries no expiry, so a repeat after a lost answer is told apart by the
    /// expiry the domain list shows against the one the host held before the first call.
    /// </summary>
    /// <param name="context">The account, the domain, the years and the expiry the host held.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, already applied for a domain that was renewed, not found for a domain the account does not hold, or a
    /// refusal.
    /// </returns>
    public async Task<OrderResult> RenewAsync(RegistrarRenewContext context, CancellationToken ct)
    {
        var name = NameAmDomainName.Parse(context.Domain.Name);
        if (name is null)
        {
            return OrderResult.NotFound();
        }

        if (context.Years < 1)
        {
            return OrderResult.Refused(RegistrarRefusalReason.Other);
        }

        var purchase = new NameAmPurchase(NameAmPurchaseKind.Renewal, name, context.Years, null, null, []);
        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var domain = await session.FindDomainAsync(name.Full, ct);
                if (domain is null)
                {
                    return OrderResult.NotFound();
                }

                if (context.CurrentExpiresAt is { } before && domain.ExpiresAt is { } expires
                    && expires >= before.AddYears(context.Years))
                {
                    return OrderResult.AlreadyDone(new RegistrarOrder(name.Full, expires, false));
                }

                var outcome = await session.PurchaseAsync(purchase, ct);

                // Holding the domain says nothing about whether it was renewed, so a refusal is never turned into a
                // success here.
                // The answer carries no expiry: reporting none lets the host extend the one it holds, where now plus
                // the years would cost an early renewal its remaining days.
                return outcome == NameAmWriteOutcome.Accepted
                    ? OrderResult.Done(new RegistrarOrder(name.Full, null, false))
                    : OrderResult.Refused(NameAmOutcomes.ReasonForPurchase(outcome,
                        RegistrarRefusalReason.DomainUnavailable));
            },
            OrderResult.Refused,
            ct);
    }

    /// <summary>Asks whether a registration or a transfer that was accepted is live now.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The order, still polling until Name.am reports the domain active, or not found while the account does not list
    /// it.
    /// </returns>
    public async Task<OrderResult> CheckDomainActiveAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var domain = await session.FindDomainAsync(context.Domain.Name, ct);
                return domain is null
                    ? OrderResult.NotFound()
                    : OrderResult.Done(new RegistrarOrder(context.Domain.Name, domain.ExpiresAt, !domain.IsActive));
            },
            OrderResult.Refused,
            ct);
    }

    /// <summary>Reads the price list of Name.am.</summary>
    /// <param name="context">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per top level domain that has a usable price.</returns>
    public async Task<PricingResult> GetTldPricingAsync(RegistrarPricingContext context, CancellationToken ct)
    {
        return await _runner.RunAsync(
            context.Connection,
            async session =>
            {
                var products = await session.GetProductsAsync(ct);
                IReadOnlyList<RegistrarTldPricing> pricing =
                [
                    .. products
                        .Select(product => product.ToPrices())
                        .OfType<NameAmTldPrices>()
                        .Select(prices => new RegistrarTldPricing(prices.Tld, NameAmTldPrices.Currency, prices.Register,
                            prices.Transfer, prices.Renew)),
                ];
                return PricingResult.Done(pricing);
            },
            PricingResult.Refused,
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
    private async Task<OrderResult> PlaceAsync(
        INameAmSession session,
        NameAmPurchase purchase,
        bool polls,
        RegistrarRefusalReason unavailable,
        CancellationToken ct)
    {
        var name = purchase.Domain.Full;
        var held = await session.FindDomainAsync(name, ct);
        if (held is not null)
        {
            return OrderResult.AlreadyDone(HeldOrder(name, held, polls));
        }

        var outcome = await session.PurchaseAsync(purchase, ct);
        if (outcome == NameAmWriteOutcome.Accepted)
        {
            // The answer carries no expiry; the check on the pending order reports it once the domain is live.
            return OrderResult.Done(new RegistrarOrder(name, null, polls));
        }

        // Out of funds or not allowed says nothing about an earlier attempt; any other refusal might be one.
        if (outcome is not (NameAmWriteOutcome.InsufficientFunds or NameAmWriteOutcome.NotAuthorised))
        {
            held = await session.FindDomainAsync(name, ct);
            if (held is not null)
            {
                _logger.LogWarning(
                    "Name.am refused an order but the account already holds the domain; it counts as placed.");
                return OrderResult.AlreadyDone(HeldOrder(name, held, polls));
            }
        }

        return OrderResult.Refused(NameAmOutcomes.ReasonForPurchase(outcome, unavailable));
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
}
