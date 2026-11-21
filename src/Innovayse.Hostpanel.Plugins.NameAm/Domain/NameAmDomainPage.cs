namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>One page of the domain list of the account.</summary>
/// <param name="Domains">The domains the page names, in the order Name.am lists them.</param>
/// <param name="HasNext">Whether another page follows this one.</param>
public sealed record NameAmDomainPage(IReadOnlyList<NameAmListedDomain> Domains, bool HasNext);
