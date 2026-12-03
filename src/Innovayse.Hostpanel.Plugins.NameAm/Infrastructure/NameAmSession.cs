using System.Net;
using System.Text.Json;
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
/// One signed in session with Name.am: the requests of a single operation, each carrying the access token. A request
/// Name.am answers with 401 is sent once more on a renewed token, which is safe even for a purchase, because Name.am
/// rejects an expired or revoked token before it looks at the request, so the first attempt did nothing. Logs carry the
/// name of the call and the status number only.
/// </summary>
internal sealed class NameAmSession : INameAmSession
{
    /// <summary>Sends the requests of the session over the transport of the host.</summary>
    private readonly NameAmHttp _http;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>The account and the address of the API.</summary>
    private readonly NameAmConnection _connection;

    /// <summary>Replaces a token Name.am rejected; answers <see langword="null"/> when Name.am rejects the account.</summary>
    private readonly Func<string, CancellationToken, Task<string?>> _renew;

    /// <summary>The access token of this session, replaced when Name.am rejects it. Secret.</summary>
    private string _token;

    /// <summary>Initializes a new instance of the <see cref="NameAmSession"/> class.</summary>
    /// <param name="http">Sends the requests of the session.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="token">The access token the session starts with.</param>
    /// <param name="renew">Replaces a token Name.am rejected, given that token.</param>
    public NameAmSession(
        NameAmHttp http,
        ILogger logger,
        NameAmConnection connection,
        string token,
        Func<string, CancellationToken, Task<string?>> renew)
    {
        _http = http;
        _logger = logger;
        _connection = connection;
        _token = token;
        _renew = renew;
    }

    /// <inheritdoc/>
    public async Task<NameAmAvailability> CheckAvailabilityAsync(NameAmDomainName domain, CancellationToken ct)
    {
        var json = NameAmJson.Write(new[] { new NameAmDomainCheckWire(domain.Tld, domain.Full) });
        var path = NameAmEndpoints.DomainCheck;
        var reply = await SendAsync(HttpMethod.Post, path, json, NameAmOperation.CheckAvailability, ct);
        reply.RequireSuccess();

        using var document = NameAmJson.Parse(reply.Body);
        return NameAmDomainReader.ReadAvailability(document.RootElement, domain.Full);
    }

    /// <summary>
    /// Asks Name.am for the profile of the account, which proves that the credential is accepted. Read only. It is the
    /// connection test of an API key, which has no sign in to prove it.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when Name.am answers; <see langword="false"/> when it rejects the credential.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    public async Task<bool> IsAcceptedAsync(CancellationToken ct)
    {
        var reply = await SendAsync(HttpMethod.Get, NameAmEndpoints.User, null, NameAmOperation.ReadAccount, ct);
        if (reply.Class == NameAmStatusClass.AccessDenied)
        {
            return false;
        }

        reply.RequireSuccess();
        return true;
    }

    /// <inheritdoc/>
    public async Task<NameAmDomain?> FindDomainAsync(NameAmDomainName domain, CancellationToken ct)
    {
        for (var page = 1; page <= NameAmLimits.MaxListPages; page++)
        {
            using var document = await ReadDomainPageAsync(page, ct);
            var found = NameAmDomainReader.Find(document.RootElement, domain.Full);
            if (found is not null)
            {
                return found;
            }

            if (!NameAmDomainReader.HasNextPage(document.RootElement, page))
            {
                return null;
            }
        }

        throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.ListNeverEnds);
    }

    /// <inheritdoc/>
    public async Task<NameAmDomainPage> ListDomainsPageAsync(int page, CancellationToken ct)
    {
        using var document = await ReadDomainPageAsync(page, ct);
        return NameAmDomainReader.ReadPage(document.RootElement, page);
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
        NameAmDomainName domain,
        NameAmDomainChange change,
        CancellationToken ct)
    {
        var json = NameAmJson.Write(NameAmWireMapper.ToUpdate(change));
        var path = NameAmEndpoints.DomainPath(domain.Full);
        var reply = await SendAsync(HttpMethod.Put, path, json, NameAmOperation.UpdateDomain, ct);
        return NameAmWriteReader.ReadUpdate(reply);
    }

    /// <inheritdoc/>
    public async Task<NameAmTransferCode> GetTransferCodeAsync(NameAmDomainName domain, CancellationToken ct)
    {
        var path = NameAmEndpoints.DomainPath(domain.Full) + NameAmEndpoints.TransferSuffix;
        var reply = await SendAsync(HttpMethod.Get, path, null, NameAmOperation.ReadTransferCode, ct);
        if (reply.Class == NameAmStatusClass.NotFound)
        {
            return new NameAmTransferCode(NameAmLookupOutcome.NotFound, null);
        }

        reply.RequireSuccess();
        using var document = NameAmJson.Parse(reply.Body);
        var code = NameAmJson.ReadString(document.RootElement, NameAmMembers.TransferCode);
        return new NameAmTransferCode(NameAmLookupOutcome.Found, string.IsNullOrWhiteSpace(code) ? null : code);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<NameAmProduct>> GetProductsAsync(CancellationToken ct)
    {
        var path = NameAmEndpoints.Products;
        var reply = await SendAsync(HttpMethod.Get, path, null, NameAmOperation.ReadProducts, ct);
        reply.RequireSuccess();

        using var document = NameAmJson.Parse(reply.Body);
        return NameAmProductReader.Read(document.RootElement);
    }

    /// <inheritdoc/>
    public async Task<NameAmBalance> GetBalanceAsync(CancellationToken ct)
    {
        var reply = await SendAsync(HttpMethod.Get, NameAmEndpoints.User, null, NameAmOperation.ReadBalance, ct);
        reply.RequireSuccess();

        using var document = NameAmJson.Parse(reply.Body);
        return NameAmAccountReader.ReadBalance(document.RootElement)
            ?? throw new NameAmUnexpectedReplyException(NameAmUnexpectedKind.UnreadableBalance);
    }

    /// <summary>Reads one page of the domain list of the account; the one path to the list.</summary>
    /// <param name="page">The number of the page, starting at 1.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The parsed page; the caller disposes it.</returns>
    /// <exception cref="NameAmUnavailableException">Name.am gave no answer the plugin can use.</exception>
    /// <exception cref="NameAmUnexpectedReplyException">The answer is not the API or proves nothing.</exception>
    private async Task<JsonDocument> ReadDomainPageAsync(int page, CancellationToken ct)
    {
        var path = $"{NameAmEndpoints.Domains}?{NameAmEndpoints.PageParameter}={page}";
        var reply = await SendAsync(HttpMethod.Get, path, null, NameAmOperation.ListDomains, ct);
        reply.RequireSuccess();
        return NameAmJson.Parse(reply.Body);
    }

    /// <summary>
    /// Sends one request of the session and logs which call answered with which status. A 401 renews the token and sends
    /// the request once more; when Name.am rejects the account, the 401 is the answer.
    /// </summary>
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
        var reply = await _http.SendAsync(method, url, json, _token, ct);
        _logger.LogDebug("Name.am {Operation} answered {Status}.", operation, (int)reply.Status);
        if (reply.Status != HttpStatusCode.Unauthorized)
        {
            return reply;
        }

        var renewed = await _renew(_token, ct);
        if (renewed is null)
        {
            return reply;
        }

        _token = renewed;
        var repeat = await _http.SendAsync(method, url, json, _token, ct);
        _logger.LogDebug("Name.am {Operation} answered {Status} on a renewed token.", operation, (int)repeat.Status);
        return repeat;
    }
}
