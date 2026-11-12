using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>The price of one plan of a product: what a purchase of a kind costs for a number of years.</summary>
/// <param name="Kind">What the plan buys.</param>
/// <param name="Years">The term in years, at least 1.</param>
/// <param name="Price">The price in the currency of Name.am, exactly as Name.am states it.</param>
public sealed record NameAmPlanPrice(NameAmPurchaseKind Kind, int Years, decimal Price);
