namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>One nameserver in the JSON of Name.am.</summary>
/// <param name="Hostname">The nameserver host name.</param>
internal sealed record NameAmNameServerWire(string Hostname);
