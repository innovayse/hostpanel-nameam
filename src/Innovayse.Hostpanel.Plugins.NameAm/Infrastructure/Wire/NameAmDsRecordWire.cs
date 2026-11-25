namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>One DNSSEC delegation signer record in the body that replaces the DNSSEC records of a domain.</summary>
/// <param name="Validity">Whether the record is in force; every record of the complete set is sent as <see langword="true"/>.</param>
/// <param name="Tag">The key tag.</param>
/// <param name="Algorithm">The algorithm number.</param>
/// <param name="DigestType">The digest type number.</param>
/// <param name="Digest">The digest, in hexadecimal.</param>
internal sealed record NameAmDsRecordWire(bool Validity, int Tag, int Algorithm, int DigestType, string Digest);
