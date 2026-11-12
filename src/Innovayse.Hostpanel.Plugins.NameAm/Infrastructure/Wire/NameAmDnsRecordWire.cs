using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;

/// <summary>One DNS record in the body that replaces the zone of a domain.</summary>
/// <param name="Type">The record type, for example <c>A</c> or <c>MX</c>.</param>
/// <param name="Name">The host the record is for.</param>
/// <param name="Content">The record value.</param>
/// <param name="Ttl">The time to live in seconds.</param>
/// <param name="Action">
/// What Name.am does with the record; every record of the complete set is sent as <c>CREATE</c>.
/// </param>
/// <param name="Priority">
/// The priority of an MX or SRV record; sent as <c>null</c> when the type has none, because the API expects the key.
/// </param>
internal sealed record NameAmDnsRecordWire(
    string Type,
    string Name,
    string Content,
    int Ttl,
    string Action,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? Priority);
