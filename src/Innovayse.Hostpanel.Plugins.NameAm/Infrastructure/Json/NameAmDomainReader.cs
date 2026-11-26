using System.Text.Json;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;

/// <summary>
/// Reads the domain list of the account and the availability answer. A body that is not the shape Name.am documents
/// raises an exception instead of reading as "no such domain": a domain wrongly reported missing would be bought a
/// second time.
/// </summary>
internal static class NameAmDomainReader
{
    /// <summary>The status Name.am reports for a domain that is live.</summary>
    private const string ActiveStatus = "active";

    /// <summary>Finds a domain on one page of the domain list.</summary>
    /// <param name="root">The root element of the page.</param>
    /// <param name="domainName">The fully qualified domain name.</param>
    /// <returns>The domain, or <see langword="null"/> when this page does not list it.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">The page is not a list of domains.</exception>
    public static NameAmDomain? Find(JsonElement root, string domainName)
    {
        var expected = NameAmDomainName.Normalize(domainName);
        foreach (var item in Entries(root))
        {
            if (IsSameName(NameOf(item), expected))
            {
                return Read(item);
            }
        }

        return null;
    }

    /// <summary>Reads the names and expiry dates of one page of the domain list.</summary>
    /// <param name="root">The root element of the page.</param>
    /// <param name="page">The number of the page that was read.</param>
    /// <returns>The domains of the page, and whether another page follows.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">
    /// The page is not a list of domains, or an entry has no name or a name that is not a valid domain name: the list is
    /// not read in part, because a domain left out would read as a domain the account does not hold.
    /// </exception>
    public static NameAmDomainPage ReadPage(JsonElement root, int page)
    {
        List<NameAmListedDomain> domains = [];
        foreach (var item in Entries(root))
        {
            var name = NameAmDomainName.Normalize(NameOf(item));
            if (name is null)
            {
                throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.NotApi);
            }

            var expiresAt = NameAmDate.Parse(NameAmJson.ReadString(item, NameAmMembers.Expiration));
            domains.Add(new NameAmListedDomain(name, expiresAt));
        }

        return new NameAmDomainPage(domains, HasNextPage(root, page));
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
        var flag = NameAmJson.ReadBool(root, NameAmMembers.HasNextPage);
        if (flag is not null)
        {
            return flag.Value;
        }

        var pages = NameAmJson.ReadInt(root, NameAmMembers.TotalPages);
        return pages is not null && page < pages.Value;
    }

    /// <summary>Reads the answer to the availability check.</summary>
    /// <param name="root">The root element of the answer.</param>
    /// <param name="domainName">The fully qualified domain name that was asked about.</param>
    /// <returns>
    /// What the answer says about the name; a name the answer does not mention is not available. The premium flag and
    /// the validity flag are read only when the entry states them: a premium flag that is absent reads as not premium
    /// and a validity flag that is absent as valid, because Name.am states a fact only when it has one.
    /// </returns>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is neither a list nor a map of entries.</exception>
    public static NameAmAvailability ReadAvailability(JsonElement root, string domainName)
    {
        var expected = NameAmDomainName.Normalize(domainName);
        foreach (var (key, item) in AvailabilityEntries(root))
        {
            var available = NameAmJson.ReadBool(item, NameAmMembers.Available);

            // An entry of the map form may leave out the name it states, because its key is the name asked about.
            var name = NameAmJson.ReadString(item, NameAmMembers.Domain) ?? key;
            if (available is not null && IsSameName(name, expected))
            {
                return new NameAmAvailability(
                    available.Value,
                    NameAmJson.ReadBool(item, NameAmMembers.Premium) ?? false,
                    NameAmJson.ReadBool(item, NameAmMembers.Valid) ?? true);
            }
        }

        return NameAmAvailability.NotOffered;
    }

    /// <summary>
    /// Opens the entries of the availability answer. The documentation of Name.am shows a map keyed by the name asked
    /// about, and the first versions of this plugin read a list of the same entries, so both are read until the
    /// registrar's answer is known for certain.
    /// </summary>
    /// <param name="root">The root element of the answer.</param>
    /// <returns>
    /// The entries, each with the key it is stored under in the map form and <see langword="null"/> in the list form.
    /// </returns>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is neither a list nor a map of entries.</exception>
    private static IEnumerable<(string? Key, JsonElement Item)> AvailabilityEntries(JsonElement root)
    {
        return root.ValueKind switch
        {
            JsonValueKind.Array => root.EnumerateArray().Select(item => ((string?)null, item)),
            JsonValueKind.Object => root.EnumerateObject().Select(member => ((string?)member.Name, member.Value)),
            _ => throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.NotApi),
        };
    }

    /// <summary>
    /// Tells whether a name Name.am lists is the name asked about. The listed name is written in the normalized form, as
    /// the wanted one already is, so an Armenian name Name.am lists in its own script matches the <c>xn--</c> form the
    /// plugin works with.
    /// </summary>
    /// <param name="listed">The name as Name.am gave it; may be absent.</param>
    /// <param name="expected">
    /// The name the plugin asks about, already normalized; absent when it is not a valid name, which matches nothing.
    /// </param>
    /// <returns><see langword="true"/> when both name the same domain.</returns>
    private static bool IsSameName(string? listed, string? expected)
    {
        var normalized = NameAmDomainName.Normalize(listed);
        return normalized is not null && string.Equals(normalized, expected, StringComparison.Ordinal);
    }

    /// <summary>Opens the entries of one page of the domain list.</summary>
    /// <param name="root">The root element of the page.</param>
    /// <returns>The entries.</returns>
    /// <exception cref="NameAmUnexpectedReplyException">The page is not a list of domains.</exception>
    private static JsonElement.ArrayEnumerator Entries(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(NameAmMembers.Docs, out var docs)
            || docs.ValueKind != JsonValueKind.Array)
        {
            throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.NotApi);
        }

        return docs.EnumerateArray();
    }

    /// <summary>
    /// Reads the name of an entry. Name.am sends the full name in "domain" and repeats the suffix in "tld"; the suffix
    /// is joined on only when "domain" carries a single label, so a full name is never given its suffix twice.
    /// </summary>
    /// <param name="item">The entry.</param>
    /// <returns>The name as Name.am gave it, or <see langword="null"/> when the entry names none.</returns>
    private static string? NameOf(JsonElement item)
    {
        var label = NameAmJson.ReadString(item, NameAmMembers.Domain);
        if (label is null)
        {
            return null;
        }

        var suffix = NameAmJson.ReadString(item, NameAmMembers.Tld);
        if (suffix is null || label.Contains('.', StringComparison.Ordinal))
        {
            return label;
        }

        return $"{label}.{suffix}";
    }

    /// <summary>Reads one entry of the domain list.</summary>
    /// <param name="item">The entry.</param>
    /// <returns>The domain.</returns>
    private static NameAmDomain Read(JsonElement item)
    {
        var status = NameAmJson.ReadString(item, NameAmMembers.Status);
        var (zone, unreadable) = ReadZone(item);
        var (dnsSec, unreadableDnssec) = ReadDnsSec(item);
        return new NameAmDomain(
            string.Equals(status, ActiveStatus, StringComparison.OrdinalIgnoreCase),
            NameAmDate.Parse(NameAmJson.ReadString(item, NameAmMembers.Registered)),
            NameAmDate.Parse(NameAmJson.ReadString(item, NameAmMembers.Expiration)),
            ReadContact(item),
            zone,
            unreadable,
            dnsSec,
            unreadableDnssec);
    }

    /// <summary>
    /// Reads the DNSSEC records of a domain. A domain that lists none, or lists <c>null</c>, has DNSSEC off; a list
    /// that is not a list, or a record that lacks a number or the digest, is reported as unreadable instead of being
    /// left out, because a record left out would read as DNSSEC being off.
    /// </summary>
    /// <param name="item">The domain entry.</param>
    /// <returns>The records that could be read, and whether any record or the list itself could not.</returns>
    private static (IReadOnlyList<RegistrarDsRecord> Records, bool Unreadable) ReadDnsSec(JsonElement item)
    {
        if (!item.TryGetProperty(NameAmMembers.DnsSec, out var records) || records.ValueKind == JsonValueKind.Null)
        {
            return (Array.Empty<RegistrarDsRecord>(), false);
        }

        if (records.ValueKind != JsonValueKind.Array)
        {
            return (Array.Empty<RegistrarDsRecord>(), true);
        }

        List<RegistrarDsRecord> readable = [];
        var unreadable = false;
        foreach (var element in records.EnumerateArray())
        {
            var record = ReadDsRecord(element);
            if (record is null)
            {
                unreadable = true;
            }
            else
            {
                readable.Add(record);
            }
        }

        return (readable, unreadable);
    }

    /// <summary>Reads one DNSSEC record: the key tag, the algorithm, the digest type and the digest.</summary>
    /// <param name="element">The record.</param>
    /// <returns>The record, or <see langword="null"/> when a member is absent or is not what it must be.</returns>
    private static RegistrarDsRecord? ReadDsRecord(JsonElement element)
    {
        var digest = NameAmJson.ReadString(element, NameAmMembers.Digest);
        if (string.IsNullOrWhiteSpace(digest)
            || NameAmJson.ReadInt(element, NameAmMembers.Tag) is not { } tag
            || NameAmJson.ReadInt(element, NameAmMembers.Algorithm) is not { } algorithm
            || NameAmJson.ReadInt(element, NameAmMembers.DigestType) is not { } digestType)
        {
            return null;
        }

        return new RegistrarDsRecord(tag, algorithm, digestType, digest);
    }

    /// <summary>Reads an optional text, treating an empty one as absent, as the host does for an optional line.</summary>
    /// <param name="text">The text; may be absent.</param>
    /// <returns>The text, or <see langword="null"/> when it is absent or empty.</returns>
    private static string? NullIfEmpty(string? text)
    {
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>Reads the registrant contact of a domain.</summary>
    /// <param name="item">The domain entry.</param>
    /// <returns>The contact, or <see langword="null"/> when the entry shows none.</returns>
    private static RegistrarContact? ReadContact(JsonElement item)
    {
        if (!item.TryGetProperty(NameAmMembers.RegistrantContacts, out var contact)
            || contact.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new RegistrarContact(
            NameAmJson.ReadString(contact, NameAmMembers.FirstName) ?? string.Empty,
            NameAmJson.ReadString(contact, NameAmMembers.LastName) ?? string.Empty,
            NullIfEmpty(NameAmJson.ReadString(contact, NameAmMembers.Organization)),
            NameAmJson.ReadString(contact, NameAmMembers.Email) ?? string.Empty,
            NameAmJson.ReadString(contact, NameAmMembers.Phone) ?? string.Empty,
            NameAmJson.ReadString(contact, NameAmMembers.Address1) ?? string.Empty,
            NullIfEmpty(NameAmJson.ReadString(contact, NameAmMembers.Address2)),
            NameAmJson.ReadString(contact, NameAmMembers.City) ?? string.Empty,
            NameAmJson.ReadString(contact, NameAmMembers.State) ?? string.Empty,
            NameAmJson.ReadString(contact, NameAmMembers.Zip) ?? string.Empty,
            NameAmJson.ReadString(contact, NameAmMembers.Country) ?? string.Empty);
    }

    /// <summary>
    /// Reads the zone of a domain. A zone cannot be told from one the list leaves out, so an entry without a record
    /// list counts as unreadable too: writing the zone back from it would drop every record.
    /// </summary>
    /// <param name="item">The domain entry.</param>
    /// <returns>The records that could be read, and whether any record or the list itself could not.</returns>
    private static (NameAmZone Zone, bool Unreadable) ReadZone(JsonElement item)
    {
        if (!item.TryGetProperty(NameAmMembers.Records, out var records) || records.ValueKind != JsonValueKind.Array)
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
        var type = NameAmJson.ReadString(element, NameAmMembers.Type);
        var content = NameAmJson.ReadString(element, NameAmMembers.Content);
        if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        if (!NameAmJson.TryReadInt(element, NameAmMembers.Ttl, out var ttl))
        {
            return null;
        }

        if (!NameAmJson.TryReadInt(element, NameAmMembers.Priority, out var priority))
        {
            return null;
        }

        var name = NameAmJson.ReadString(element, NameAmMembers.Name);
        var host = string.IsNullOrWhiteSpace(name) ? NameAmZoneRecord.ApexHost : name;
        return new NameAmZoneRecord(type, host, content, ttl ?? NameAmZoneRecord.DefaultTtl, priority);
    }
}
