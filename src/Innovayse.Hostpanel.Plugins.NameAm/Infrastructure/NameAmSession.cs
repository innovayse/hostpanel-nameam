using System.Net;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.NameAm.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NameAm.Domain;
using Innovayse.Hostpanel.Plugins.NameAm.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Enums;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.NameAm.Infrastructure.Wire;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NameAm.Infrastructure;

/// <summary>
/// One signed in session with Name.am: the requests of a single operation, each carrying the token the sign in issued.
/// Logs carry the name of the call and the status number only.
/// </summary>
internal sealed class NameAmSession : INameAmSession
{
    /// <summary>
    /// The most pages of the domain list one lookup reads before it
    /// gives up, so a list that never ends cannot hold a call forever.
    /// </summary>
    private const int MaxListPages = 500;

    /// <summary>The fixed phrase for a list that never ended.</summary>
    private const string ListNeverEnds = "The domain list of Name.am did not end.";

    /// <summary>The host's transport; it hands out a fresh client for each call.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>The account and the address of the API.</summary>
    private readonly NameAmConnection _connection;

    /// <summary>The access token of this session. Secret.</summary>
    private readonly string _token;

    /// <summary>Initializes a new instance of the <see cref="NameAmSession"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="token">The access token the sign in issued.</param>
    public NameAmSession(IPanelTransport transport, ILogger logger, NameAmConnection connection, string token)
    {
        _transport = transport;
        _logger = logger;
        _connection = connection;
        _token = token;
    }

    /// <inheritdoc/>
    public async Task<bool> CheckAvailabilityAsync(NameAmDomainName domain, CancellationToken ct)
    {
        var json = NameAmJson.Write(new[] { new NameAmDomainCheckWire(domain.Tld, domain.Full) });
        var path = NameAmEndpoints.DomainCheck;
        var reply = await SendAsync(HttpMethod.Post, path, json, NameAmOperation.CheckAvailability, ct);
        reply.EnsureSuccess();

        using var document = NameAmJson.Parse(reply.Body);
        return NameAmDomainReader.ReadAvailability(document.RootElement, domain.Full);
    }

    /// <inheritdoc/>
    public async Task<NameAmDomain?> FindDomainAsync(string domainName, CancellationToken ct)
    {
        for (var page = 1; page <= MaxListPages; page++)
        {
            var path = $"{NameAmEndpoints.Domains}?{NameAmEndpoints.PageParameter}={page}";
            var reply = await SendAsync(HttpMethod.Get, path, null, NameAmOperation.ListDomains, ct);
            reply.EnsureSuccess();

            using var document = NameAmJson.Parse(reply.Body);
            var found = NameAmDomainReader.Find(document.RootElement, domainName);
            if (found is not null)
            {
                return found;
            }

            if (!NameAmDomainReader.HasNextPage(document.RootElement, page))
            {
                return null;
            }
        }

        throw new InvalidOperationException(ListNeverEnds);
    }

    /// <inheritdoc/>
    public async Task<NameAmWriteOutcome> PurchaseAsync(NameAmPurchase purchase, CancellationToken ct)
    {
        var json = NameAmJson.Write(new[] { NameAmWireMapper.ToItem(purchase) });
        var reply = await SendAsync(HttpMethod.Post, NameAmEndpoints.Purchase, json, NameAmOperation.Purchase, ct);
        return NameAmWriteReader.ReadPurchase(reply);
    }

    /// <inheritdoc/>
    public async Task<NameAmWriteOutcome> UpdateDomainAsync(
        string domainName,
        NameAmDomainChange change,
        CancellationToken ct)
    {
        var json = NameAmJson.Write(NameAmWireMapper.ToUpdate(change));
        var path = NameAmEndpoints.DomainPath(domainName);
        var reply = await SendAsync(HttpMethod.Put, path, json, NameAmOperation.UpdateDomain, ct);
        return NameAmWriteReader.ReadUpdate(reply);
    }

    /// <inheritdoc/>
    public async Task<NameAmTransferCode> GetTransferCodeAsync(string domainName, CancellationToken ct)
    {
        var path = NameAmEndpoints.DomainPath(domainName) + NameAmEndpoints.TransferSuffix;
        var reply = await SendAsync(HttpMethod.Get, path, null, NameAmOperation.ReadTransferCode, ct);
        if (reply.Status == HttpStatusCode.NotFound)
        {
            return new NameAmTransferCode(NameAmLookupOutcome.NotFound, null);
        }

        reply.EnsureSuccess();
        using var document = NameAmJson.Parse(reply.Body);
        var code = NameAmJson.ReadString(document.RootElement, "transferCode");
        return new NameAmTransferCode(NameAmLookupOutcome.Found, string.IsNullOrWhiteSpace(code) ? null : code);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<NameAmProduct>> GetProductsAsync(CancellationToken ct)
    {
        var path = NameAmEndpoints.Products;
        var reply = await SendAsync(HttpMethod.Get, path, null, NameAmOperation.ReadProducts, ct);
        reply.EnsureSuccess();

        using var document = NameAmJson.Parse(reply.Body);
        return NameAmProductReader.Read(document.RootElement);
    }

    /// <summary>Sends one request of the session and logs which call answered with which status.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The path, with its query when it has one.</param>
    /// <param name="json">The body, or <see langword="null"/>.</param>
    /// <param name="operation">The call, for the log.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status and the body.</returns>
    private async Task<NameAmReply> SendAsync(
        HttpMethod method,
        string pathAndQuery,
        string? json,
        NameAmOperation operation,
        CancellationToken ct)
    {
        var url = NameAmEndpoints.Url(_connection, pathAndQuery);
        var reply = await NameAmHttp.SendAsync(_transport, method, url, json, _token, ct);
        _logger.LogDebug("Name.am {Operation} answered {Status}.", operation, (int)reply.Status);
        return reply;
    }
}
