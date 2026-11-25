using System.Globalization;
using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.NameAm.Tests.Fixtures;

/// <summary>A domain the stand-in Name.am holds for the account, with the state a change of it leaves behind.</summary>
public sealed class StubDomain
{
    /// <summary>The date format of the dates the stand-in lists: no offset, which the plugin reads as UTC.</summary>
    private const string DateFormat = "s";

    /// <summary>Gets or sets the first label of the name.</summary>
    public required string Label { get; set; }

    /// <summary>Gets or sets the suffix after the first label.</summary>
    public required string Tld { get; set; }

    /// <summary>Gets or sets the status the list shows.</summary>
    public string Status { get; set; } = "active";

    /// <summary>Gets or sets when the domain was registered.</summary>
    public DateTime? Registered { get; set; } = new DateTime(2024, 3, 15, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Gets or sets when the registration ends; <see langword="null"/> leaves the member out of the list.
    /// </summary>
    public DateTime? Expiration { get; set; } = new DateTime(2027, 3, 15, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Gets or sets the registrant contact the list shows; <see langword="null"/> leaves the member out.
    /// </summary>
    public JsonObject? Contact { get; set; }

    /// <summary>Gets or sets the administrative contact last written, or <see langword="null"/> when none was.</summary>
    public JsonObject? AdministrativeContact { get; set; }

    /// <summary>Gets or sets the technical contact last written, or <see langword="null"/> when none was.</summary>
    public JsonObject? TechnicalContact { get; set; }

    /// <summary>Gets or sets the billing contact last written, or <see langword="null"/> when none was.</summary>
    public JsonObject? BillingContact { get; set; }

    /// <summary>
    /// Gets or sets the DNSSEC records exactly as the list shows them; <see langword="null"/> leaves the member out of
    /// the list.
    /// </summary>
    public JsonArray? DnsSec { get; set; }

    /// <summary>
    /// Gets or sets the records of the zone, exactly as the list shows them; <see langword="null"/> leaves the member
    /// out of the list.
    /// </summary>
    public List<JsonObject>? Records { get; set; } = [];

    /// <summary>Gets the nameservers last written.</summary>
    public List<string> NameServers { get; } = [];

    /// <summary>Gets or sets a value indicating whether the transfer lock is on.</summary>
    public bool TransferLock { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether WHOIS privacy is on.</summary>
    public bool WhoisPrivacy { get; set; }

    /// <summary>Gets or sets a value indicating whether the automatic renewal is on.</summary>
    public bool AutoRenew { get; set; }

    /// <summary>Gets or sets the authorization code the stand-in gives for the domain.</summary>
    public string? TransferCode { get; set; }

    /// <summary>Gets the whole name.</summary>
    public string Name => $"{Label}.{Tld}";

    /// <summary>Builds the entry the domain list shows.</summary>
    /// <returns>The entry.</returns>
    public JsonObject ToListEntry()
    {
        var entry = new JsonObject { ["domain"] = Label, ["tld"] = Tld, ["status"] = Status };
        if (Registered is not null)
        {
            entry["registered"] = Registered.Value.ToString(DateFormat, CultureInfo.InvariantCulture);
        }

        if (Expiration is not null)
        {
            entry["expiration"] = Expiration.Value.ToString(DateFormat, CultureInfo.InvariantCulture);
        }

        if (Contact is not null)
        {
            entry["registrantContacts"] = Contact.DeepClone();
        }

        if (DnsSec is not null)
        {
            entry["dnsSec"] = DnsSec.DeepClone();
        }

        if (Records is not null)
        {
            var records = new JsonArray();
            foreach (var record in Records)
            {
                records.Add(record.DeepClone());
            }

            entry["records"] = records;
        }

        return entry;
    }

    /// <summary>Builds a zone record the way the list shows it.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="host">The host.</param>
    /// <param name="content">The value.</param>
    /// <param name="ttl">The time to live.</param>
    /// <param name="priority">The priority, or <see langword="null"/>.</param>
    /// <returns>The record.</returns>
    public static JsonObject Record(string type, string host, string content, int ttl, int? priority)
    {
        return new JsonObject
        {
            ["type"] = type,
            ["name"] = host,
            ["content"] = content,
            ["ttl"] = ttl,
            ["priority"] = priority,
        };
    }
}
