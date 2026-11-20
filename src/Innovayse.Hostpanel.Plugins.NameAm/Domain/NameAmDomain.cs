using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.NameAm.Domain;

/// <summary>A domain as the list of the account shows it.</summary>
/// <param name="IsActive">Whether Name.am reports the domain live.</param>
/// <param name="RegisteredAt">
/// When the domain was first registered, or <see langword="null"/> when Name.am did not say or the date could not be
/// read.
/// </param>
/// <param name="ExpiresAt">
/// When the registration ends, or <see langword="null"/> when Name.am did not say or the date could not be read.
/// </param>
/// <param name="Registrant">The registrant contact, or <see langword="null"/> when Name.am shows none.</param>
/// <param name="Zone">The records of the domain's DNS zone that could be read.</param>
/// <param name="HasUnreadableRecords">
/// <see langword="true"/> when the zone holds a record the plugin could not read. Such a zone is never written back,
/// because the write would lose that record.
/// </param>
public sealed record NameAmDomain(
    bool IsActive,
    DateTimeOffset? RegisteredAt,
    DateTimeOffset? ExpiresAt,
    RegistrarContact? Registrant,
    NameAmZone Zone,
    bool HasUnreadableRecords);
