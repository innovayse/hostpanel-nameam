using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// The one place a DNS record is turned from the shape of the host into the shape of Name.am and back.
/// </summary>
internal static class NameAmRecordMapper
{
    /// <summary>
    /// Converts a record of the host. The registrar side id is not used: Name.am has none the host could know.
    /// </summary>
    /// <param name="record">The record as the host sends it.</param>
    /// <returns>The record for the zone.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The record type is not one of the types of the host.</exception>
    public static NameAmZoneRecord ToZone(RegistrarDnsRecord record)
    {
        var type = record.Type switch
        {
            RegistrarDnsRecordType.A => NameAmRecordTypes.A,
            RegistrarDnsRecordType.Aaaa => NameAmRecordTypes.Aaaa,
            RegistrarDnsRecordType.Cname => NameAmRecordTypes.Cname,
            RegistrarDnsRecordType.Mx => NameAmRecordTypes.Mx,
            RegistrarDnsRecordType.Txt => NameAmRecordTypes.Txt,
            RegistrarDnsRecordType.Ns => NameAmRecordTypes.Ns,
            RegistrarDnsRecordType.Srv => NameAmRecordTypes.Srv,
            _ => throw new ArgumentOutOfRangeException(nameof(record), record.Type, "The record type is not known."),
        };

        return new NameAmZoneRecord(type, record.Host, record.Value, record.Ttl, record.Priority);
    }

    /// <summary>Converts a record of the zone.</summary>
    /// <param name="record">The record as Name.am lists it.</param>
    /// <returns>
    /// The record for the host, or <see langword="null"/> when its type is one the host has no value for (the record
    /// stays in the zone).
    /// </returns>
    public static RegistrarDnsRecord? ToRegistrar(NameAmZoneRecord record)
    {
        RegistrarDnsRecordType? type = record.Type.ToUpperInvariant() switch
        {
            NameAmRecordTypes.A => RegistrarDnsRecordType.A,
            NameAmRecordTypes.Aaaa => RegistrarDnsRecordType.Aaaa,
            NameAmRecordTypes.Cname => RegistrarDnsRecordType.Cname,
            NameAmRecordTypes.Mx => RegistrarDnsRecordType.Mx,
            NameAmRecordTypes.Txt => RegistrarDnsRecordType.Txt,
            NameAmRecordTypes.Ns => RegistrarDnsRecordType.Ns,
            NameAmRecordTypes.Srv => RegistrarDnsRecordType.Srv,
            _ => null,
        };

        return type is null
            ? null
            : new RegistrarDnsRecord(null, type.Value, record.Host, record.Value, record.Ttl, record.Priority);
    }
}
