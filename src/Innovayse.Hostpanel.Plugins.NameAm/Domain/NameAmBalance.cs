namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>What the Name.am account can still spend, as its profile states it.</summary>
/// <param name="Currency">The ISO 4217 code of the currency of the account, in upper case.</param>
/// <param name="Amount">The balance; zero or more.</param>
public sealed record NameAmBalance(string Currency, decimal Amount);
