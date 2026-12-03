using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NameAm.Application;

/// <summary>
/// The Name.am domain registrar plugin: the entry point named in <c>plugin.json</c>. It implements the domain
/// operations of <see cref="IRegistrarOperationsPlugin"/>, the WHOIS lookup of <see cref="IRegistrarWhoisPlugin"/>, the
/// domain list of <see cref="IRegistrarDomainListPlugin"/> and the DNSSEC records of
/// <see cref="IRegistrarDnssecPlugin"/> and the account balance of <see cref="IRegistrarBalancePlugin"/>, and reports its connection state through <see cref="IPluginStatus"/>. It is
/// the one place that composes the Infrastructure client, since the host builds the plugin from its configuration and
/// its transport.
/// </summary>
/// <remarks>
/// The plugin keeps no state in memory. The account arrives with each call, and the access token of Name.am is kept in
/// the plugin data store of the host, so an operation resumes on the token the last one obtained and signs in only when
/// none is kept or Name.am rejects it. An API key needs no token: it is the bearer of every request. A refusal, a domain
/// the account does not hold and an operation Name.am does not have are outcomes; the plugin throws only when it does
/// not know what happened. Name.am has no e-mail forwarding and no switch for DNS management, so the plugin does not
/// implement <see cref="IRegistrarEmailForwardingPlugin"/> or <see cref="IRegistrarDnsManagementPlugin"/>, and it
/// answers not supported for cancelling a transfer. A secret, a contact detail and the text of Name.am never reach a
/// result, a log line or an exception message.
/// </remarks>
public sealed class NameAmRegistrarPlugin : RegistrarProviderBase,
    IRegistrarOperationsPlugin,
    IRegistrarWhoisPlugin,
    IRegistrarDomainListPlugin,
    IRegistrarDnssecPlugin,
    IRegistrarBalancePlugin,
    IPluginStatus
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "nameam";

    /// <summary>The sales and renewal operations.</summary>
    private readonly NameAmOrderOperations _orders;

    /// <summary>The operations on a domain the account holds.</summary>
    private readonly NameAmDomainOperations _domains;

    /// <summary>The operations on the DNS zone.</summary>
    private readonly NameAmZoneOperations _zones;

    /// <summary>Signs in for the connection test.</summary>
    private readonly NameAmSessionRunner _runner;

    /// <summary>Initializes the plugin; the host builds it from its configuration, its transport and its data store.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the Name.am client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches Name.am.</param>
    /// <param name="store">The plugin-wide data store of the host, where the access token is kept.</param>
    public NameAmRegistrarPlugin(
        IConfiguration configuration,
        ILogger<NameAmRegistrarPlugin> logger,
        IPanelTransport transport,
        IPluginStore store)
        : this(configuration, logger, transport, store, NameAmLimits.ResponseDeadline, TimeProvider.System)
    {
    }

    /// <summary>Initializes the plugin with the deadline and the clock chosen by the caller.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the Name.am client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches Name.am.</param>
    /// <param name="store">The plugin-wide data store of the host, where the access token is kept.</param>
    /// <param name="deadline">The longest a whole call may take.</param>
    /// <param name="time">The clock the deadline of a call runs on.</param>
    internal NameAmRegistrarPlugin(
        IConfiguration configuration,
        ILogger<NameAmRegistrarPlugin> logger,
        IPanelTransport transport,
        IPluginStore store,
        TimeSpan deadline,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        var http = new NameAmHttp(transport, deadline, time);
        var api = new NameAmApiClient(http, logger, new NameAmPluginTokenStore(store));
        _runner = new NameAmSessionRunner(api, logger);
        _orders = new NameAmOrderOperations(_runner, logger);
        _domains = new NameAmDomainOperations(_runner);
        _zones = new NameAmZoneOperations(_runner, logger);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        return _orders.CheckAvailabilityAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        return _orders.RegisterAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        return _orders.TransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        return _orders.RenewAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _orders.CheckDomainActiveAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>Name.am has no call to cancel a transfer; the registrar's support does it.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> CancelTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    /// <remarks>Unlocks the domain, which is what Name.am requires before another registrar may take it over.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _domains.InitiateOutgoingTransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _domains.GetEppCodeAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        return _domains.SetNameserversAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _domains.SetAutoRenewAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _domains.SetWhoisPrivacyAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _domains.SetRegistrarLockAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _domains.GetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        return _domains.SetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _zones.GetDnsRecordsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        return _zones.AddDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        return _zones.UpdateDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        return _zones.DeleteDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        return _orders.GetTldPricingAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        return _domains.ListDomainsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarBalance, RegistrarRefusalReason>> GetBalanceAsync(
        RegistrarBalanceContext context,
        CancellationToken ct)
    {
        return _domains.GetBalanceAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        return _runner.TestConnectionAsync(context.Connection, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarWhois, RegistrarRefusalReason>> GetWhoisAsync(
        RegistrarWhoisContext context,
        CancellationToken ct)
    {
        return _domains.GetWhoisAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarDsRecord>, RegistrarRefusalReason>> GetDnssecAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _domains.GetDnssecAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetDnssecAsync(
        RegistrarDnssecContext context,
        CancellationToken ct)
    {
        return _domains.SetDnssecAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads the saved settings, because the status check has no connection to take them from, and runs the connection
    /// test with them. The detail never carries the key, the password or a word Name.am wrote.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        var connection = new RegistrarConnection(
            GetConfig(NameAmConfigKeys.Email),
            GetConfig(NameAmConfigKeys.Credential),
            GetConfig(NameAmConfigKeys.ApiUrl),
            null,
            false);
        var test = await TestConnectionAsync(new RegistrarTestConnectionContext(connection), ct);
        return NameAmStatusReports.From(test, connection);
    }
}
