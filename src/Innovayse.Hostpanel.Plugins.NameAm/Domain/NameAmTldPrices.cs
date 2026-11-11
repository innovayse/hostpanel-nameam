namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// What Name.am charges for one top level domain, by number of years. A term Name.am does not sell, or states twice
/// with different prices, is missing.
/// </summary>
/// <param name="Tld">The top level domain without a leading dot, in lower case.</param>
/// <param name="Register">The price of a registration by years.</param>
/// <param name="Transfer">The price of a transfer by years.</param>
/// <param name="Renew">The price of a renewal by years.</param>
public sealed record NameAmTldPrices(
    string Tld,
    IReadOnlyDictionary<int, decimal> Register,
    IReadOnlyDictionary<int, decimal> Transfer,
    IReadOnlyDictionary<int, decimal> Renew)
{
    /// <summary>The currency Name.am prices in, whatever its answer says.</summary>
    public const string Currency = "AMD";
}
