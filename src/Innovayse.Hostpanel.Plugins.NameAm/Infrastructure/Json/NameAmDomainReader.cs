using System.Text.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>
/// Reads the domain list of the account and the availability answer. A body that is
/// not the shape Name.am documents raises an exception instead of reading as "no
/// such domain": a domain wrongly reported missing would be bought a second time.
/// </summary>
internal static class NameAmDomainReader
{
    /// <summary>The status Name.am reports for a domain that is live.</summary>
    private const string ActiveStatus = "active";

    /// <summary>The member of a list page that holds the domains.</summary>
    private const string DocsMember = "docs";

    /// <summary>The member of a domain that holds its zone.</summary>
    private const string RecordsMember = "records";

    /// <summary>The member of a domain that holds the registrant contact.</summary>
    private const string RegistrantMember = "registrantContacts";

    /// <summary>The member of a list page that says whether another page follows.</summary>
    private const string HasNextPageMember = "hasNextPage";

    /// <summary>The member of a list page that counts the pages.</summary>
    private const string TotalPagesMember = "totalPages";

    /// <summary>Finds a domain on one page of the domain list.</summary>
    /// <param name="root">The root element of the page.</param>
    /// <param name="domainName">The fully qualified domain name.</param>
    /// <returns>The domain, or <see langword="null"/> when this page does not list it.</returns>
    /// <exception cref="InvalidOperationException">The page is not a list of domains.</exception>
    public static NameAmDomain? Find(JsonElement root, string domainName)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(DocsMember, out var docs)
            || docs.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(NameAmJson.NotApi);
        }

        foreach (var item in docs.EnumerateArray())
        {
            // The list may name just the first label in "domain" and the suffix in "tld".
            var label = NameAmJson.ReadString(item, "domain");
            if (label is null)
            {
                continue;
            }

            var suffix = NameAmJson.ReadString(item, "tld");
            var name = suffix is null ? label : $"{label}.{suffix}";
            if (string.Equals(name, domainName, StringComparison.OrdinalIgnoreCase))
            {
                return Read(item);
            }
        }

        return null;
    }

    /// <summary>
    /// Reads whether the list has a page after the one just read: the <c>hasNextPage</c> flag when the page carries
    /// one, otherwise the <c>totalPages</c> count.
    /// </summary>
    /// <param name="root">The root element of the page.</param>
    /// <param name="page">The number of the page that was read.</param>
    /// <returns>
    /// <see langword="true"/> when another page follows; a list that reports no paging is a single page.
    /// </returns>
    public static bool HasNextPage(JsonElement root, int page)
    {
        var flag = NameAmJson.ReadBool(root, HasNextPageMember);
        if (flag is not null)
        {
            return flag.Value;
        }

        var pages = NameAmJson.ReadInt(root, TotalPagesMember);
        return pages is not null && page < pages.Value;
    }

    /// <summary>Reads the answer to the availability check.</summary>
    /// <param name="root">The root element of the answer.</param>
    /// <param name="domainName">The fully qualified domain name that was asked about.</param>
    /// <returns>
    /// <see langword="true"/> when the answer says the name is available; <see langword="false"/> when it says it is
    /// not or does not mention it.
    /// </returns>
    /// <exception cref="InvalidOperationException">The answer is not a list.</exception>
    public static bool ReadAvailability(JsonElement root, string domainName)
    {
        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(NameAmJson.NotApi);
        }

        foreach (var item in root.EnumerateArray())
        {
            var available = NameAmJson.ReadBool(item, "available");
            var name = NameAmJson.ReadString(item, "domain");
            if (available is not null && string.Equals(name, domainName, StringComparison.OrdinalIgnoreCase))
            {
                return available.Value;
            }
        }

        return false;
    }

    /// <summary>Reads one entry of the domain list.</summary>
    /// <param name="item">The entry.</param>
    /// <returns>The domain.</returns>
    private static NameAmDomain Read(JsonElement item)
    {
        var status = NameAmJson.ReadString(item, "status");
        var (zone, unreadable) = ReadZone(item);
        return new NameAmDomain(
            string.Equals(status, ActiveStatus, StringComparison.OrdinalIgnoreCase),
            NameAmDate.Parse(NameAmJson.ReadString(item, "registered")),
            NameAmDate.Parse(NameAmJson.ReadString(item, "expiration")),
            ReadContact(item),
            zone,
            unreadable);
    }

    /// <summary>Reads the registrant contact of a domain.</summary>
    /// <param name="item">The domain entry.</param>
    /// <returns>The contact, or <see langword="null"/> when the entry shows none.</returns>
    private static NameAmContact? ReadContact(JsonElement item)
    {
        if (!item.TryGetProperty(RegistrantMember, out var contact) || contact.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new NameAmContact(
            NameAmJson.ReadString(contact, "firstName") ?? string.Empty,
            NameAmJson.ReadString(contact, "lastName") ?? string.Empty,
            NameAmJson.ReadString(contact, "organization"),
            NameAmJson.ReadString(contact, "email") ?? string.Empty,
            NameAmJson.ReadString(contact, "phone") ?? string.Empty,
            NameAmJson.ReadString(contact, "address1") ?? string.Empty,
            NameAmJson.ReadString(contact, "address2"),
            NameAmJson.ReadString(contact, "city") ?? string.Empty,
            NameAmJson.ReadString(contact, "state") ?? string.Empty,
            NameAmJson.ReadString(contact, "zip") ?? string.Empty,
            NameAmJson.ReadString(contact, "country") ?? string.Empty);
    }

    /// <summary>
    /// Reads the zone of a domain. A zone cannot be told from one the list leaves out, so an entry without a record
    /// list counts as unreadable too: writing the zone back from it would drop every record.
    /// </summary>
    /// <param name="item">The domain entry.</param>
    /// <returns>The records that could be read, and whether any record or the list itself could not.</returns>
    private static (NameAmZone Zone, bool Unreadable) ReadZone(JsonElement item)
    {
        if (!item.TryGetProperty(RecordsMember, out var records) || records.ValueKind != JsonValueKind.Array)
        {
            return (new NameAmZone([]), true);
        }

        List<NameAmZoneRecord> readable = [];
        var unreadable = false;
        foreach (var element in records.EnumerateArray())
        {
            var record = ReadRecord(element);
            if (record is null)
            {
                unreadable = true;
            }
            else
            {
                readable.Add(record);
            }
        }

        return (new NameAmZone(readable), unreadable);
    }

    /// <summary>
    /// Reads one record of a zone. The type and the content are required; a missing host is the zone itself and a
    /// missing time to live is the default.
    /// </summary>
    /// <param name="element">The record.</param>
    /// <returns>The record, or <see langword="null"/> when it cannot be read as it stands.</returns>
    private static NameAmZoneRecord? ReadRecord(JsonElement element)
    {
        var type = NameAmJson.ReadString(element, "type");
        var content = NameAmJson.ReadString(element, "content");
        if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        if (!TryReadNumber(element, "ttl", NameAmZoneRecord.DefaultTtl, out var ttl))
        {
            return null;
        }

        if (!TryReadNumber(element, "priority", null, out var priority))
        {
            return null;
        }

        var name = NameAmJson.ReadString(element, "name");
        var host = string.IsNullOrWhiteSpace(name) ? NameAmZoneRecord.ApexHost : name;
        return new NameAmZoneRecord(type, host, content, ttl ?? NameAmZoneRecord.DefaultTtl, priority);
    }

    /// <summary>
    /// Reads an optional whole-number member: absent or null reads
    /// as the fallback, anything else must be a whole number.
    /// </summary>
    /// <param name="element">The record.</param>
    /// <param name="name">The member name.</param>
    /// <param name="fallback">The value for an absent or null member.</param>
    /// <param name="value">The number that was read.</param>
    /// <returns><see langword="false"/> when the member is present but is not a whole number.</returns>
    private static bool TryReadNumber(JsonElement element, string name, int? fallback, out int? value)
    {
        if (!element.TryGetProperty(name, out var member) || member.ValueKind == JsonValueKind.Null)
        {
            value = fallback;
            return true;
        }

        if (member.ValueKind == JsonValueKind.Number && member.TryGetInt32(out var number))
        {
            value = number;
            return true;
        }

        value = null;
        return false;
    }
}
