using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Microsoft.Extensions.Logging;
using ActionResult = Hostpanel.Sdk.Plugins.Results.OperationResult<Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// The operations on the DNS zone of a domain. Name.am has no call for a single record: a change reads the whole zone,
/// edits it and writes it back as a whole. A zone with a record the plugin cannot read is never written back, because
/// the write would drop that record, and records of a type the host has no value for are written back untouched.
/// </summary>
internal sealed class NameAmZoneOperations
{
    /// <summary>Opens the session every operation needs.</summary>
    private readonly NameAmSessionRunner _runner;

    /// <summary>Structured logger; it is given no account, address or domain.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="NameAmZoneOperations"/> class.</summary>
    /// <param name="runner">Opens the session every operation needs.</param>
    /// <param name="logger">Structured logger.</param>
    public NameAmZoneOperations(NameAmSessionRunner runner, ILogger logger)
    {
        _runner = runner;
        _logger = logger;
    }

    /// <summary>Reads the records of the zone.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records of a type the host knows, or not found when the account does not hold the domain.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (session, name) =>
            {
                var domain = await session.FindDomainAsync(name, ct);
                if (domain is null)
                {
                    return ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.NotFound();
                }

                if (domain.HasUnreadableRecords)
                {
                    _logger.LogWarning("The DNS zone holds records that could not be read; they are not listed.");
                }

                var known = domain.Zone.Records.Select(NameAmRecordMapper.ToRegistrar).OfType<RegistrarDnsRecord>();
                IReadOnlyList<RegistrarDnsRecord> records = [.. known];
                return ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Done(records);
            },
            ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Refused,
            ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.NotFound,
            ct);
    }

    /// <summary>Adds a record to the zone.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already applied when the zone holds a record with the same type, host and value, not found, or a refusal
    /// for a record that is not complete.
    /// </returns>
    public async Task<ActionResult> AddDnsRecordAsync(RegistrarDnsRecordContext context, CancellationToken ct)
    {
        var record = NameAmRecordMapper.ToZone(context.Record);
        if (!record.IsValid())
        {
            return ActionResult.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (session, name) =>
            {
                var domain = await session.FindDomainAsync(name, ct);
                if (domain is null)
                {
                    return ActionResult.NotFound();
                }

                RequireReadableZone(domain);
                return domain.Zone.Contains(record)
                    ? ActionResult.AlreadyDone()
                    : await WriteAsync(session, name, domain.Zone.Adding(record), ct);
            },
            ActionResult.Refused,
            ActionResult.NotFound,
            ct);
    }

    /// <summary>Changes a record of the zone.</summary>
    /// <param name="context">The account, the domain, the record as it is now and the content it should have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already applied when the record already has the updated content, not found when neither the current nor
    /// the updated record is in the zone, or a refusal for a record that is not complete.
    /// </returns>
    public async Task<ActionResult> UpdateDnsRecordAsync(RegistrarDnsRecordUpdateContext context, CancellationToken ct)
    {
        var current = NameAmRecordMapper.ToZone(context.Current);
        var updated = NameAmRecordMapper.ToZone(context.Updated);
        if (!updated.IsValid())
        {
            return ActionResult.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (session, name) =>
            {
                var domain = await session.FindDomainAsync(name, ct);
                if (domain is null)
                {
                    return ActionResult.NotFound();
                }

                RequireReadableZone(domain);
                var zone = domain.Zone;
                if (!zone.Contains(current))
                {
                    // An earlier attempt that changed the record leaves the updated content and no current one.
                    return zone.ContainsContent(updated) ? ActionResult.AlreadyDone() : ActionResult.NotFound();
                }

                return zone.ContainsContent(updated) && current.IsSameRecord(updated)
                    ? ActionResult.AlreadyDone()
                    : await WriteAsync(session, name, zone.Replacing(current, updated), ct);
            },
            ActionResult.Refused,
            ActionResult.NotFound,
            ct);
    }

    /// <summary>Removes a record from the zone.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already applied when the record is gone, or not found when the account does not hold the domain.
    /// </returns>
    public async Task<ActionResult> DeleteDnsRecordAsync(RegistrarDnsRecordRemovalContext context, CancellationToken ct)
    {
        var record = NameAmRecordMapper.ToZone(context.Record);
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (session, name) =>
            {
                var domain = await session.FindDomainAsync(name, ct);
                if (domain is null)
                {
                    return ActionResult.NotFound();
                }

                RequireReadableZone(domain);
                return domain.Zone.Contains(record)
                    ? await WriteAsync(session, name, domain.Zone.Removing(record), ct)
                    : ActionResult.AlreadyDone();
            },
            ActionResult.Refused,
            ActionResult.NotFound,
            ct);
    }

    /// <summary>Stops a change of the zone when the zone holds a record that a write would lose.</summary>
    /// <param name="domain">The domain as the account lists it.</param>
    /// <exception cref="NameAmUnexpectedReplyException">The zone holds a record that could not be read.</exception>
    private static void RequireReadableZone(NameAmDomain domain)
    {
        if (domain.HasUnreadableRecords)
        {
            throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.UnreadableZone);
        }
    }

    /// <summary>Writes the edited zone.</summary>
    /// <param name="session">The signed in session.</param>
    /// <param name="domain">The domain name.</param>
    /// <param name="zone">The complete zone to write.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    private static async Task<ActionResult> WriteAsync(
        INameAmSession session,
        NameAmDomainName domain,
        NameAmZone zone,
        CancellationToken ct)
    {
        var outcome = await session.UpdateDomainAsync(domain, NameAmDomainChange.ForZone(zone), ct);
        return NameAmOutcomes.ResultForChange(outcome, RegistrarRefusalReason.DnsRecordInvalid);
    }
}
