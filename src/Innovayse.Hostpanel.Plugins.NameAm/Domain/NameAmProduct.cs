using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// One top level domain in the product list of Name.am, with the prices of the plans that could be read.
/// </summary>
/// <param name="Tld">The top level domain as written by <see cref="NormalizeTld"/>.</param>
/// <param name="Plans">The plans whose term and price were readable.</param>
public sealed record NameAmProduct(string Tld, IReadOnlyList<NameAmPlanPrice> Plans)
{
    /// <summary>Writes a top level domain the way the host stores it: without a leading dot, in lower case.</summary>
    /// <param name="raw">The name Name.am gave the product; may be absent.</param>
    /// <returns>The normalized name, or <see langword="null"/> when nothing is left of it.</returns>
    public static string? NormalizeTld(string? raw)
    {
        var tld = raw?.Trim().TrimStart('.').ToLowerInvariant();
        return string.IsNullOrEmpty(tld) ? null : tld;
    }

    /// <summary>
    /// Collects the prices by kind and term. A term that Name.am states twice with different prices is left out,
    /// because choosing one would be a guess about money.
    /// </summary>
    /// <returns>The prices, or <see langword="null"/> when no plan has a usable price.</returns>
    public NameAmTldPrices? ToPrices()
    {
        var register = Collect(NameAmPurchaseKind.Registration);
        var transfer = Collect(NameAmPurchaseKind.Transfer);
        var renew = Collect(NameAmPurchaseKind.Renewal);
        if (register.Count == 0 && transfer.Count == 0 && renew.Count == 0)
        {
            return null;
        }

        return new NameAmTldPrices(Tld, register, transfer, renew);
    }

    /// <summary>Collects the prices of one kind by term.</summary>
    /// <param name="kind">The kind of plan.</param>
    /// <returns>The price of each term that has exactly one price.</returns>
    private Dictionary<int, decimal> Collect(NameAmPurchaseKind kind)
    {
        Dictionary<int, decimal> prices = [];
        HashSet<int> conflicting = [];
        foreach (var plan in Plans.Where(candidate => candidate.Kind == kind))
        {
            if (!prices.TryAdd(plan.Years, plan.Price) && prices[plan.Years] != plan.Price)
            {
                conflicting.Add(plan.Years);
            }
        }

        foreach (var years in conflicting)
        {
            prices.Remove(years);
        }

        return prices;
    }
}
