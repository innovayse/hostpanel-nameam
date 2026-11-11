namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// One record of the DNS zone Name.am hosts for a domain. Name.am has no call for a single record, so the plugin reads
/// the whole zone and writes it back as a whole; the type stays text so a record of a type the plugin does not offer is
/// written back as it was.
/// </summary>
/// <param name="Type">The record type as Name.am spells it, for example <c>A</c> or <c>MX</c>.</param>
/// <param name="Host">The host name relative to the zone, <c>@</c> for the zone itself.</param>
/// <param name="Value">The address, name or text the record holds.</param>
/// <param name="Ttl">The time to live in seconds.</param>
/// <param name="Priority">The priority of an MX or SRV record, or <see langword="null"/> for any other type.</param>
public sealed record NameAmZoneRecord(string Type, string Host, string Value, int Ttl, int? Priority)
{
    /// <summary>The time to live written for a record that came without one.</summary>
    public const int DefaultTtl = 1800;

    /// <summary>The host Name.am shows for the zone itself.</summary>
    public const string ApexHost = "@";

    /// <summary>
    /// Tells whether another record is the same one: the same type, host and value. The time to live and the priority
    /// do not identify a record.
    /// </summary>
    /// <param name="other">The record to compare with.</param>
    /// <returns><see langword="true"/> when both name the same record.</returns>
    public bool IsSameRecord(NameAmZoneRecord other)
    {
        return string.Equals(Type, other.Type, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Host, other.Host, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Value, other.Value, StringComparison.Ordinal);
    }

    /// <summary>Tells whether another record is the same one with the same time to live and priority.</summary>
    /// <param name="other">The record to compare with.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public bool HasSameContent(NameAmZoneRecord other)
    {
        return IsSameRecord(other) && Ttl == other.Ttl && Priority == other.Priority;
    }

    /// <summary>
    /// Tells whether the record is complete enough to be written: it has a type, host and value, a time to live of zero
    /// or more, and a priority when its type has one.
    /// </summary>
    /// <returns><see langword="true"/> when the record can be sent.</returns>
    public bool IsValid()
    {
        var complete = !string.IsNullOrWhiteSpace(Type)
            && !string.IsNullOrWhiteSpace(Host)
            && !string.IsNullOrWhiteSpace(Value);
        if (!complete || Ttl < 0)
        {
            return false;
        }

        if (Priority is < 0)
        {
            return false;
        }

        var hasPriority = string.Equals(Type, NameAmRecordTypes.Mx, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Type, NameAmRecordTypes.Srv, StringComparison.OrdinalIgnoreCase);
        return !hasPriority || Priority is not null;
    }
}
