namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>
/// The records of one DNS zone as Name.am holds them, with the edits the plugin makes before it writes the zone back.
/// </summary>
/// <param name="Records">The records in the order Name.am lists them.</param>
public sealed record NameAmZone(IReadOnlyList<NameAmZoneRecord> Records)
{
    /// <summary>Tells whether the zone holds a record with the same type, host and value.</summary>
    /// <param name="record">The record to look for.</param>
    /// <returns><see langword="true"/> when the zone holds it.</returns>
    public bool Contains(NameAmZoneRecord record)
    {
        return Records.Any(candidate => candidate.IsSameRecord(record));
    }

    /// <summary>
    /// Tells whether the zone holds a record with the same type, host, value, time to live and priority.
    /// </summary>
    /// <param name="record">The record to look for.</param>
    /// <returns><see langword="true"/> when the zone holds exactly this content.</returns>
    public bool ContainsContent(NameAmZoneRecord record)
    {
        return Records.Any(candidate => candidate.HasSameContent(record));
    }

    /// <summary>Gets the zone with a record added at the end.</summary>
    /// <param name="record">The record to add.</param>
    /// <returns>The new zone; this one is unchanged.</returns>
    public NameAmZone Adding(NameAmZoneRecord record)
    {
        return new NameAmZone([.. Records, record]);
    }

    /// <summary>
    /// Gets the zone with the record that has the type, host and value of <paramref name="current"/> replaced.
    /// </summary>
    /// <param name="current">The record as it is now.</param>
    /// <param name="updated">The content it should have.</param>
    /// <returns>
    /// The new zone: the first match is replaced in place and any repeat of the old record is dropped.
    /// </returns>
    public NameAmZone Replacing(NameAmZoneRecord current, NameAmZoneRecord updated)
    {
        List<NameAmZoneRecord> records = [];
        var replaced = false;
        foreach (var record in Records)
        {
            if (!record.IsSameRecord(current))
            {
                records.Add(record);
            }
            else if (!replaced)
            {
                records.Add(updated);
                replaced = true;
            }
        }

        return new NameAmZone(records);
    }

    /// <summary>
    /// Gets the zone without any record that has the type, host and value of <paramref name="record"/>.
    /// </summary>
    /// <param name="record">The record to remove.</param>
    /// <returns>The new zone; this one is unchanged.</returns>
    public NameAmZone Removing(NameAmZoneRecord record)
    {
        return new NameAmZone([.. Records.Where(candidate => !candidate.IsSameRecord(record))]);
    }
}
