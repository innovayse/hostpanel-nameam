namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>One name in the body of <c>POST /client/domains/check</c> of Name.am.</summary>
/// <param name="Tld">The suffix after the first label.</param>
/// <param name="Domain">The fully qualified domain name asked about.</param>
internal sealed record NameAmDomainCheckWire(string Tld, string Domain);
